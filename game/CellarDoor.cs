using Godot;

// A passable oak door from cellar lab 1. The source image includes the surrounding
// masonry, lintel and jambs. Only the planked rectangle turns on the hinge.
internal sealed class CellarDoor
{
    // Keep the leaf and both jambs registered to their columns in wall 03.
    private const float U0 = 45f / 128, U1 = 85f / 128, V0 = 28f / 80;
    private const float Left = U0 - .5f, Right = U1 - .5f;
    // Original DoorOpen cells admit off-centre passage. Give the first-person
    // eye clearance from the shallow frame; surrounding walls use the full body.
    private const float JambClearance = .025f;
    private const float JambDepth = .025f;
    private readonly Vector2 _center, _across;
    private readonly MeshInstance3D _leaf;

    public CellarDoor(Node3D labyrinth, Vector2I cell, bool eastWest, ArrayMesh frame, ArrayMesh leaf)
    {
        _center = new Vector2(cell.X + .5f, cell.Y + .5f);
        _across = eastWest ? Vector2.Up : Vector2.Right;
        var door = new Node3D {
            Name = $"Door_{cell.X}_{cell.Y}", Position = new Vector3(_center.X, 0, _center.Y),
            Rotation = new Vector3(0, eastWest ? Mathf.Pi / 2 : 0, 0),
        };
        labyrinth.AddChild(door);
        door.AddChild(new MeshInstance3D { Name = "Frame", Mesh = frame });
        _leaf = new MeshInstance3D { Name = "Leaf", Mesh = leaf, Position = new Vector3(Left, 0, 0) };
        door.AddChild(_leaf);
    }

    public void Approach(Vector2 feet)
    {
        // The released map allows walking straight through these cells. Ease one
        // leaf fully clear before the eye reaches it, also when backing or strafing.
        float distance = feet.DistanceTo(_center);
        float angle = -.5f * Mathf.Pi * (1 - Mathf.SmoothStep(.61f, 1.24f, distance));
        if (!Mathf.IsEqualApprox(_leaf.Rotation.Y, angle)) _leaf.Rotation = new Vector3(0, angle, 0);
    }

    public bool HitsJamb(Vector2 feet, float radius)
    {
        var local = feet - _center;
        float along = Mathf.Abs(local.Cross(_across));
        float offset = local.Dot(_across);
        float fromOpening = Mathf.Max(0, Mathf.Min(offset - Left, Right - offset));
        float fromPlane = Mathf.Max(0, along - JambDepth);
        float clearance = Mathf.Min(radius, JambClearance);
        return fromOpening * fromOpening + fromPlane * fromPlane < clearance * clearance;
    }

    public Vector2 FitSavedPose(Vector2 feet, float radius)
    {
        if (!HitsJamb(feet, radius)) return feet;
        // An older build admitted saves inside the painted masonry beside the leaf.
        float offset = (feet - _center).Dot(_across);
        if (Mathf.Abs(offset) > .5f - radius) return feet; // inside an existing solid wall
        float clearance = Mathf.Min(radius, JambClearance) + .001f;
        return feet + _across * (Mathf.Clamp(offset, Left + clearance, Right - clearance) - offset);
    }

    public static (ArrayMesh Frame, ArrayMesh Leaf) BuildMeshes(float height, Material artwork)
    {
        // Wall 03's oak panel occupies the same part of both registered textures.
        const float u0 = U0, u1 = U1, v0 = V0;
        float top = height * (1 - v0);
        const float left = Left, right = Right;
        using var surface = new SurfaceTool();
        void Start()
        {
            surface.Begin(Mesh.PrimitiveType.Triangles);
            surface.SetMaterial(artwork);
        }
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u, float v, float endU, float endV, Vector3? outward = null)
        {
            var n = outward?.Normalized() ?? (c-a).Cross(b-a).Normalized();
            bool flip = (b-a).Cross(c-a).Dot(n) > 0f;
            void Vertex(Vector3 p, float x, float y)
            {
                surface.SetColor(Colors.White);
                surface.SetNormal(n);
                surface.SetUV(new Vector2(x, y));
                surface.AddVertex(p);
            }
            if (flip)
            {
                Vertex(a,u,v); Vertex(c,endU,endV); Vertex(b,endU,v);
                Vertex(a,u,v); Vertex(d,u,endV); Vertex(c,endU,endV);
            }
            else
            {
                Vertex(a,u,v); Vertex(b,endU,v); Vertex(c,endU,endV);
                Vertex(a,u,v); Vertex(c,endU,endV); Vertex(d,u,endV);
            }
        }
        void Panel(float x0, float x1, float y0, float y1, float z, float u, float v, float endU, float endV, Vector3 outward) =>
            Quad(new(x0,y1,z), new(x1,y1,z), new(x1,y0,z), new(x0,y0,z), u,v,endU,endV, outward);

        Start();
        // A single continuous casing, with short reveals into the open passage.
        foreach (float z in new[] { -JambDepth, JambDepth })
        {
            var n = z < 0 ? Vector3.Forward : Vector3.Back;
            Panel(-.5f,left,0,height,z, 0,0,u0,1, n);
            Panel(right,.5f,0,height,z, u1,0,1,1, n);
            Panel(left,right,top,height,z, u0,0,u1,v0, n);
        }
        Quad(new(left,top,-JambDepth),new(left,top,JambDepth),new(left,0,JambDepth),new(left,0,-JambDepth),
            u0-.02f,v0,u0,1, Vector3.Right);
        Quad(new(right,top,JambDepth),new(right,top,-JambDepth),new(right,0,-JambDepth),new(right,0,JambDepth),
            u1,v0,u1+.02f,1, Vector3.Left);
        Quad(new(left,top,-JambDepth),new(right,top,-JambDepth),new(right,top,JambDepth),new(left,top,JambDepth),
            u0,v0-.02f,u1,v0, Vector3.Down);
        surface.GenerateTangents();
        var frame = surface.Commit();

        surface.Clear();
        Start();
        const float thickness = .009f;
        const float width = Right - Left;
        Panel(0,width,0,top,0, u0,v0,u1,1, Vector3.Back);
        Panel(0,width,0,top,-thickness, u0,v0,u1,1, Vector3.Forward);
        Quad(new(width,top,0),new(width,top,-thickness),new(width,0,-thickness),new(width,0,0),
            u1-.01f,v0,u1,1, Vector3.Right);
        surface.GenerateTangents();
        return (frame, surface.Commit());
    }
}
