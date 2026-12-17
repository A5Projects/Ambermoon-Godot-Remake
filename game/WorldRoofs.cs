using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

internal partial class WorldLabyrinth
{
    void BuildRoofs()
    {
        if (_map.Labdata is not (3 or 8 or 13 or 31 or 34)) return;
        var built=new HashSet<Vector2I>();
        var limbo=new HashSet<Vector2I>();
        for (int z=0;z<_map.Height;z++)
        for (int x=0;x<_map.Width;x++)
        {
            var p=new Vector2I(x,z);
            if (_map.Kind[_map.Index(p)]==3) limbo.Add(p);
            if (Wall(p) is not {Transparent:false} wall || wall.TextureIndex is 37 or 38 or 39 or 140 or 141 or 169 or 170) continue;
            if (_map.Labdata==34 && wall.TextureIndex is >=65 and <=68) continue;
            built.Add(p);
        }
        // Fill only sealed interior voids touching a facade. The unpainted rim
        // belongs outside the city and open court cells retain their sky.
        while (limbo.Count>0)
        {
            var q=new Queue<Vector2I>(); var group=new List<Vector2I>();
            var seed=limbo.First(); q.Enqueue(seed); limbo.Remove(seed);
            bool interior=true, touches=false;
            while (q.TryDequeue(out var p))
            {
                group.Add(p);
                foreach (var dir in Cardinal)
                {
                    var n=p+dir;
                    if (!_map.Contains(n)) interior=false;
                    else if (limbo.Remove(n)) q.Enqueue(n);
                    else if (built.Contains(n)) touches=true;
                    else if (_map.Kind[_map.Index(n)]!=3) interior=false;
                }
            }
            if (interior && touches) built.UnionWith(group);
        }
        if (built.Count==0) return;
        const float overhang = .112f, timberDepth = .038f;
        var tiles=Batch("res://art/town/redrawn/roof.png");
        var eaves=Batch("res://art/town/redrawn/bargeboard.png");
        var edges=(from cell in built from dir in Cardinal where !built.Contains(cell+dir)
            select (cell,dir,mid:(Vector2)cell+Vector2.One*.5f+(Vector2)dir*.5f)).ToArray();
        var insets=new Dictionary<Vector2,float>();
        float Inset(Vector2 p)
        {
            if (insets.TryGetValue(p,out float depth)) return depth;
            depth=float.MaxValue;
            foreach (var (_,d,mid) in edges)
            {
                var delta=(p-mid).Abs();
                depth=Math.Min(depth,Math.Max(delta.X-.5f*Math.Abs(d.Y),delta.Y-.5f*Math.Abs(d.X)));
            }
            return insets[p]=depth;
        }
        float RoofY(float inset)=>Height+timberDepth+.54f*Math.Min(inset,1.5f)+.27f*Math.Max(0,inset-1.5f);
        Vector3 Roof(Vector2 p)=>new(p.X,RoofY(Inset(p)),p.Y);
        void Triangle(Vector3 a,Vector3 b,Vector3 c)
        {
            var n=(b-a).Cross(c-a).Normalized(); if (n.Y<0) n=-n;
            Vector2 Uv(Vector3 v)=>new(
                (Math.Abs(n.X)>Math.Abs(n.Z) ? v.Z*Math.Sign(n.X) : -v.X*Math.Sign(n.Z))*.70f,
                -(v.Y-Height)*1.95f);
            Vertex(tiles,a,Uv(a),n); Vertex(tiles,b,Uv(b),n); Vertex(tiles,c,Uv(c),n);
        }
        foreach (var p in built)
        for (int row=0;row<2;row++)
        for (int col=0;col<2;col++)
        {
            Vector2 a=(Vector2)p+new Vector2(col,row)*.5f;
            var center=Roof(a+Vector2.One*.25f);
            var b=Roof(a+Vector2.Right*.5f); var c=Roof(a+Vector2.One*.5f); var d=Roof(a+Vector2.Down*.5f);
            var v=Roof(a);
            Triangle(v,b,center); Triangle(b,c,center); Triangle(c,d,center); Triangle(d,v,center);
        }
        foreach (var (cell,dir,mid) in edges)
        {
            var tangent=new Vector2I(dir.Y,-dir.X);
            // Mitre convex corners cleanly outward and inset inward corners so bargeboards never detach or gap.
            Vector2 End(Vector2I along)
            {
                float extension=!built.Contains(cell+along) ? overhang :
                    built.Contains(cell+along+dir) ? -overhang : 0;
                return mid+(Vector2)along*(.5f+extension)+(Vector2)dir*overhang;
            }
            float innerY=RoofY(0), outerY=RoofY(-overhang);
            var innerA=new Vector3(mid.X-tangent.X*.5f,innerY,mid.Y-tangent.Y*.5f);
            var innerB=new Vector3(mid.X+tangent.X*.5f,innerY,mid.Y+tangent.Y*.5f);
            var endA=End(-tangent); var endB=End(tangent);
            var outerA=new Vector3(endA.X,outerY,endA.Y);
            var outerB=new Vector3(endB.X,outerY,endB.Y);
            Triangle(innerA,innerB,outerB);
            Triangle(outerB,outerA,innerA);
            var down=Vector3.Down*timberDepth;
            var n=new Vector3(dir.X,0,dir.Y);
            float length=outerA.DistanceTo(outerB);
            Quad(eaves,outerA,outerB,outerB+down,outerA+down,n,new Vector2(length,1));
            Quad(eaves,outerA+down,outerB+down,innerB+down,innerA+down,Vector3.Down,new Vector2(length,.55f));
        }
    }
}
