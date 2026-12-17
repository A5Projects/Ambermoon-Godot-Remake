using System;
using System.Collections.Generic;
using Godot;

internal sealed partial class TownEnvironment
{
    // Building blocks on map 263, inclusive. Recesses, passages and entrance
    // courts inside these bounds still come from the original map.
    static readonly (int Left, int Top, int Right, int Bottom)[] TownBlocks = {
        (10,3,20,8), (22,3,28,6), (22,8,28,10), (3,6,8,12), (3,14,8,22),
        (2,24,10,28), (12,23,18,26), (22,13,27,19), (23,21,27,27)
    };

    void Roofs()
    {
        const float overhang = .112f, timberDepth = .035f;
        var tiles = Batch("roof.png");
        var timber = Batch("bargeboard.png");
        var footprint = new HashSet<Vector2I>();
        foreach (var (left,top,right,bottom) in TownBlocks)
        for (int z=top; z<=bottom; z++)
        for (int x=left; x<=right; x++)
        {
            int i = z*_width + x;
            if (_border[i] || _walls[i] is >= 4 and <= 10 or 15 or 16)
                footprint.Add(new(x,z));
        }

        var edges = new List<(Vector2I Cell, Vector2I Outward, Vector2 Middle)>();
        foreach (var cell in footprint)
        foreach (var outward in Directions)
            if (!footprint.Contains(cell + outward))
                edges.Add((cell,outward,(Vector2)cell + Vector2.One*.5f + (Vector2)outward*.5f));

        // The equal-pitch roof rises from its nearest exposed eave. Distance in
        // the square metric forms straight hips at corners and valleys at returns.
        // The quarter-tile sample lattice shares points across adjacent faces.
        var insets = new Dictionary<Vector2,float>();
        float Inset(Vector2 pos)
        {
            if (insets.TryGetValue(pos,out var result)) return result;
            result = float.MaxValue;
            foreach (var (_,outward,mid) in edges)
            {
                var delta = (pos-mid).Abs();
                float dx = delta.X - Math.Abs(outward.Y)*.5f;
                float dz = delta.Y - Math.Abs(outward.X)*.5f;
                result = Math.Min(result,Math.Max(dx,dz));
            }
            insets[pos] = result;
            return result;
        }

        float Height(float inset) => _height + timberDepth +
            .54f * Math.Min(inset,1.5f) + .27f * Math.Max(0,inset-1.5f);
        Vector3 Sample(float x,float z) => new(x,Inset(new(x,z)),z);
        Vector3 Position(Vector3 sample) => new(sample.X,Height(sample.Y),sample.Z);
        void RoofTriangle(Vector3 sa,Vector3 sb,Vector3 sc)
        {
            var a = Position(sa); var b = Position(sb); var c = Position(sc);
            var normal = (b-a).Cross(c-a).Normalized();
            if (normal.Y < 0) normal = -normal;
            // A course runs along its own eave. The tile tips face downslope
            // even where two planes turn through a right angle.
            Vector2 TileUv(Vector3 s) => new(
                (Math.Abs(normal.X)>Math.Abs(normal.Z) ? s.Z * Math.Sign(normal.X) : -s.X * Math.Sign(normal.Z))*.70f,
                -s.Y*1.04f);
            Triangle(tiles,a,b,c,normal,TileUv(sa),TileUv(sb),TileUv(sc));
        }

        foreach (var cell in footprint)
        for (int row=0; row<2; row++)
        for (int column=0; column<2; column++)
        {
            float x = cell.X+column*.5f, z = cell.Y+row*.5f;
            var a = Sample(x,z); var b = Sample(x+.5f,z);
            var c = Sample(x+.5f,z+.5f); var d = Sample(x,z+.5f);
            var center = Sample(x+.25f,z+.25f);
            RoofTriangle(a,b,center); RoofTriangle(b,c,center);
            RoofTriangle(c,d,center); RoofTriangle(d,a,center);
        }

        foreach (var (cell,outward,mid) in edges)
        {
            var tangent = new Vector2I(outward.Y,-outward.X);
            // At a convex corner both fascia ends extend to one common mitre.
            // At an inward corner the visible ends stop at the same intersection.
            Vector2 End(Vector2I along)
            {
                float extension = !footprint.Contains(cell+along) ? overhang :
                    footprint.Contains(cell+along+outward) ? -overhang : 0;
                return mid + (Vector2)along*(.5f+extension) + (Vector2)outward*overhang;
            }
            static Vector3 Point(Vector2 p,float inset) => new(p.X,inset,p.Y);
            var a = Point(mid-(Vector2)tangent*.5f,0); var b = Point(mid+(Vector2)tangent*.5f,0);
            var c = Point(End(tangent),-overhang); var d = Point(End(-tangent),-overhang);
            RoofTriangle(a,b,c); RoofTriangle(c,d,a);
            var outerA = Position(d); var outerB = Position(c);
            var down = Vector3.Down*timberDepth;
            var normal = new Vector3(outward.X,0,outward.Y);
            float length = outerA.DistanceTo(outerB);
            Quad(timber,outerA,outerB,outerB+down,outerA+down,normal,
                Vector2.Zero,new(length,0),new(length,1),Vector2.Down);
            Quad(timber,outerA+down,outerB+down,Position(b)+down,Position(a)+down,Vector3.Down,
                Vector2.Zero,new(length,0),new(length,.55f),new(0,.55f));
        }

        foreach (var flue in new Vector2[]{new(13.45f,24.85f),new(18.9f,5.25f),new(24.2f,9.3f),new(4.3f,20.75f)})
            Chimney(flue,Height(Inset(flue)));
    }
}
