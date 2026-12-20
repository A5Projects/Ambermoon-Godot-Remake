using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>Street, skyline and building exteriors of Original 1.22 map 263.</summary>
internal sealed partial class TownEnvironment
{
    const string Art = "res://art/town/";
    readonly Node3D _geometry;
    readonly Godot.Environment _sky;
    SceneLighting _lighting=null!;
    DirectionalLight3D? _sun, _skyFill;
    readonly Shader _surface;
    readonly bool _redrawn;
    readonly int _width, _depth;
    readonly float _height;
    readonly int[] _walls;
    readonly bool[] _border;
    readonly HashSet<int> _cutouts = new();
    readonly HashSet<int> _openWalls = new();
    readonly Dictionary<string, SurfaceTool> _batches = new();
    readonly List<(ShaderMaterial Material, Texture2D Native, Texture2D Twice)> _classicMaterials = new();
    float _heading = float.NaN, _pitch;

    public static TownEnvironment Build(Node3D world, JsonElement map, bool redrawn)
        => new(world, map, redrawn);

    TownEnvironment(Node3D world, JsonElement map, bool redrawn)
    {
        _redrawn = redrawn;
        _width = map.GetProperty("width").GetInt32();
        _depth = map.GetProperty("height").GetInt32();
        _height = map.GetProperty("wallHeight").GetSingle() / 512f;
        var cells = map.GetProperty("cells").EnumerateArray().ToArray();
        _walls = cells.Select(c => c.GetProperty("wall").GetInt32()).ToArray();
        _border = cells.Select(c => c.GetProperty("border").GetBoolean()).ToArray();
        var names = new Dictionary<int,string>();
        var passableWalls = new HashSet<int>();
        foreach (var wall in map.GetProperty("walls").EnumerateArray())
        {
            int id = wall.GetProperty("id").GetInt32();
            names[id] = wall.GetProperty("texture").GetString()!;
            bool alpha = wall.GetProperty("alpha").GetBoolean();
            bool solid = wall.GetProperty("solid").GetBoolean();
            if (alpha)
            {
                _cutouts.Add(id);
                // A few transparent sky pixels on the solid hedge do not expose
                // the shared internal faces between adjacent classic hedge cells.
                if (redrawn || !solid) _openWalls.Add(id);
            }
            if (!solid) passableWalls.Add(id);
        }
        // Passable gates and hedge openings with passable opposite sides (e.g. Spannenberg's
        // cemetery gate at 2,6, cemetery hedge opening at 7,2, and park hedge openings)
        // are rendered as one centered plane so adjacent walls form solid jambs without a double-door void.
        bool CellPassable(int cx, int cz)
        {
            if (cx<0 || cx>=_width || cz<0 || cz>=_depth) return false;
            int idx = cx + cz*_width;
            return !_border[idx] && (_walls[idx]==0 || passableWalls.Contains(_walls[idx]));
        }
        var centeredGates = new Dictionary<int, Vector2I>();
        for (int z=0; z<_depth; z++)
        for (int x=0; x<_width; x++)
        {
            int idx = x + z*_width;
            if (!passableWalls.Contains(_walls[idx])) continue;
            bool ns = CellPassable(x, z-1) && CellPassable(x, z+1);
            bool ew = CellPassable(x-1, z) && CellPassable(x+1, z);
            if (ns || ew) centeredGates[idx] = ns ? Vector2I.Up : Vector2I.Left;
        }
        _geometry = new Node3D { Name = redrawn ? "PaintedTown" : "OriginalTown", Visible = false };
        world.AddChild(_geometry);
        _surface = GD.Load<Shader>(redrawn ? Art+"daylight.gdshader" : "res://assets/cellar/pixel_surface.gdshader");
        _sky = Daylight(redrawn);
        if (redrawn)
        {
            var sun = _sun = new DirectionalLight3D {
                Name = "LateMorningSun", RotationDegrees = new Vector3(-48,-34,0),
                LightColor = new Color("#fff4df"), LightEnergy = .90f, ShadowEnabled = true,
                DirectionalShadowMaxDistance = 58, DirectionalShadowBlendSplits = true,
                DirectionalShadowSplit1 = .08f, DirectionalShadowSplit2 = .22f, DirectionalShadowSplit3 = .48f,
                ShadowBias = .015f, ShadowNormalBias = .14f, ShadowBlur = 1.6f,
            };
            _geometry.AddChild(sun);
            var fill = _skyFill = new DirectionalLight3D {
                Name = "SkyFill", RotationDegrees = new Vector3(-32,146,0),
                LightColor = new Color("#cfe2ff"), LightEnergy = .26f, ShadowEnabled = false,
            };
            _geometry.AddChild(fill);
        }
        float repeat = redrawn ? 4 : 1;
        string groundName = redrawn ? "street.png" : map.GetProperty("floor").GetString()!;
        var ground = Batch(groundName);
        Quad(ground, new(0,0,0), new(_width,0,0), new(_width,0,_depth), new(0,0,_depth),
            Vector3.Up, new(0,0), new(_width/repeat,0), new(_width/repeat,-_depth/repeat), new(0,-_depth/repeat));
        for (int z=0; z<_depth; z++)
        for (int x=0; x<_width; x++)
        {
            int idx = x+z*_width;
            int id = _walls[idx];
            if (id == 0) continue;
            var facade = Batch(names[id], _cutouts.Contains(id));
            if (centeredGates.TryGetValue(idx, out var gateDir))
            {
                var outward = new Vector3(gateDir.X,0,gateDir.Y);
                var middle = new Vector3(x+.5f,0,z+.5f);
                var edge = Vector3.Up.Cross(outward)*.5f;
                Quad(facade,middle-edge+Vector3.Up*_height,middle+edge+Vector3.Up*_height,
                    middle+edge,middle-edge,outward,Vector2.Zero,Vector2.Right,Vector2.One,Vector2.Down,
                    aoTop:1.0f,aoBot:0.85f);
                continue;
            }
            foreach (var dir in Directions)
            {
                int nx=x+dir.X, nz=z+dir.Y;
                if (nx<0 || nx>=_width || nz<0 || nz>=_depth) continue;
                int neighbor = nx+nz*_width;
                if (_border[neighbor] || (_walls[neighbor]!=0 && !_openWalls.Contains(_walls[neighbor]) && !centeredGates.ContainsKey(neighbor))) continue;
                var outward = new Vector3(dir.X,0,dir.Y);
                var middle = new Vector3(x+.5f,0,z+.5f)+outward*.5f;
                var edge = Vector3.Up.Cross(outward)*.5f;
                Quad(facade,middle-edge+Vector3.Up*_height,middle+edge+Vector3.Up*_height,
                    middle+edge,middle-edge,outward,Vector2.Zero,Vector2.Right,Vector2.One,Vector2.Down,
                    aoTop:1.0f,aoBot:0.85f);
            }
            if (redrawn && id == 13)
            {
                // Tuck the horizontal crown below the silhouetted leaves at its rim.
                float y = _height-.023f;
                Quad(Batch("hedge-top.png"),new(x,y,z),new(x+1,y,z),new(x+1,y,z+1),new(x,y,z+1),
                    Vector3.Up,Vector2.Zero,Vector2.Right,Vector2.One,Vector2.Down);
            }
        }
        if (redrawn) Roofs();
        foreach (var (name, batch) in _batches)
        {
            batch.GenerateTangents();
            bool isGround = name == groundName;
            _geometry.AddChild(new MeshInstance3D {
                Name = name.Replace(".png",""), Mesh = batch.Commit(),
                CastShadow = redrawn && !isGround ? GeometryInstance3D.ShadowCastingSetting.DoubleSided
                                                  : GeometryInstance3D.ShadowCastingSetting.Off,
            });
            batch.Dispose();
        }
        _batches.Clear();
    }

    static readonly Vector2I[] Directions = { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down };

    static Godot.Environment Daylight(bool redrawn)
    {
        var paint = new ShaderMaterial { Shader = GD.Load<Shader>(Art + "skyline.gdshader") };
        paint.SetShaderParameter("panorama",GD.Load<Texture2D>(Art+"redrawn/"+(redrawn ? "summer-sky.png" : "noon-reference.png")));
        if (redrawn)
        {
            paint.SetShaderParameter("ridge_painted",GD.Load<Texture2D>("res://art/world/sky/horizon0_hd.png"));
            paint.SetShaderParameter("ground_color",new Color("#566654"));
            paint.SetShaderParameter("has_ridge",true);
        }
        else
        {
            paint.SetShaderParameter("ridge",WorldAtlas.Texture("textures/p05/horizon0.png",false));
            paint.SetShaderParameter("ground_color",new Color("#337700"));
            paint.SetShaderParameter("has_ridge",true);
        }
        paint.SetShaderParameter("original",!redrawn);
        return new Godot.Environment {
            BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = paint, ProcessMode = redrawn ? Sky.ProcessModeEnum.Quality : Sky.ProcessModeEnum.Automatic },
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(redrawn ? "#dce3e3" : "#ffffff"),
            AmbientLightEnergy = redrawn ? .78f : 1f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
            FogEnabled = true, FogMode = Godot.Environment.FogModeEnum.Depth,
            FogDepthBegin = redrawn ? 9f : 7f, FogDepthEnd = redrawn ? 32f : 22f,
            FogDensity = redrawn ? .48f : .91f, FogLightColor = new Color(redrawn ? "#aaa99d" : "#aab5aa"),
            FogSkyAffect = 0f, FogAerialPerspective = 0f,
        };
    }

    internal void AttachLights(Camera3D eye) => _lighting=new SceneLighting(eye,_sky,_sun,"Outdoor",_redrawn,"SPANNENBERG",_skyFill);
    internal void Light(JourneyLight state,double seconds) => _lighting.Update(state,seconds);
    internal void SetFieldOfView(float halfFovTangent) =>
        ((ShaderMaterial)_sky.Sky.SkyMaterial).SetShaderParameter("fov_tan",halfFovTangent);

    public void SetCameraAngles(float heading,float pitch)
    {
        if (Mathf.IsEqualApprox(heading,_heading) && Mathf.IsEqualApprox(pitch,_pitch)) return;
        _heading = heading;
        _pitch = pitch;
        var straight = new Vector3(Mathf.Sin(heading),0,-Mathf.Cos(heading));
        var material = (ShaderMaterial)_sky.Sky.SkyMaterial;
        material.SetShaderParameter("camera_axis",straight*Mathf.Cos(pitch)+Vector3.Up*Mathf.Sin(pitch));
        material.SetShaderParameter("camera_up",Vector3.Up*Mathf.Cos(pitch)-straight*Mathf.Sin(pitch));
        material.SetShaderParameter("pitch_tan",Mathf.Tan(pitch));
    }

    public void SetActive(bool active)
    {
        _geometry.Visible = active;
        if(!active) _lighting.HideCarried();
        var world = _geometry.GetWorld3D();
        if (active) world.Environment = _sky;
        else if (world.Environment == _sky) world.Environment = null;
    }

    public void SetClassicPixels(bool twice)
    {
        foreach (var wallOrGround in _classicMaterials)
            wallOrGround.Material.SetShaderParameter("artwork",twice ? wallOrGround.Twice : wallOrGround.Native);
    }

    SurfaceTool Batch(string path, bool cutout = false)
    {
        if (_batches.TryGetValue(path,out var batch)) return batch;
        // A masked wall is a single image. Its opaque bottom must never wrap
        // into the transparent leaves along the upper edge when sampling mips.
        var ink = new ShaderMaterial { Shader = !_redrawn && cutout
            ? GD.Load<Shader>(Art + "hedge_cutout.gdshader") : _surface };
        var texture = GD.Load<Texture2D>(Art + (_redrawn ? "redrawn/" : "original/") + path);
        ink.SetShaderParameter("artwork",texture);
        if (!_redrawn) _classicMaterials.Add((ink,texture,ClassicPixels.Texture("town",path)));
        ink.SetShaderParameter("cutout",cutout);
        if (_redrawn && path == "street.png")
        {
            ink.SetShaderParameter("planted_ground",true);
            ink.SetShaderParameter("planting_mask",GD.Load<Texture2D>(Art+"redrawn/planting.png"));
            ink.SetShaderParameter("mossy_street",GD.Load<Texture2D>(Art+"redrawn/garden-street.png"));
            ink.SetShaderParameter("ground_size",new Vector2(_width,_depth));
        }
        batch = new SurfaceTool();
        batch.Begin(Mesh.PrimitiveType.Triangles);
        batch.SetMaterial(ink);
        _batches.Add(path,batch);
        return batch;
    }

    static void Triangle(SurfaceTool batch, Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Vector2 u, Vector2 v, Vector2 w,
        float aoA = 1f, float aoB = 1f, float aoC = 1f)
    {
        if ((b-a).Cross(c-a).Dot(normal)>0) { (b,c)=(c,b); (v,w)=(w,v); (aoB,aoC)=(aoC,aoB); }
        batch.SetColor(new Color(aoA,aoA,aoA,1f)); batch.SetNormal(normal); batch.SetUV(u); batch.AddVertex(a);
        batch.SetColor(new Color(aoB,aoB,aoB,1f)); batch.SetNormal(normal); batch.SetUV(v); batch.AddVertex(b);
        batch.SetColor(new Color(aoC,aoC,aoC,1f)); batch.SetNormal(normal); batch.SetUV(w); batch.AddVertex(c);
    }

    static void Quad(SurfaceTool batch, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
        Vector2 u, Vector2 v, Vector2 w, Vector2 t, float aoTop = 1f, float aoBot = 1f)
    {
        Triangle(batch,a,b,c,normal,u,v,w,aoTop,aoTop,aoBot);
        Triangle(batch,a,c,d,normal,u,w,t,aoTop,aoBot,aoBot);
    }

    void Chimney(Vector2 center,float surface)
    {
        var shaft = Batch("chimney.png");
        void Stack(float radius,float low,float high)
        {
            foreach (var direction in Directions)
            {
                var outward = new Vector3(direction.X,0,direction.Y);
                var face = new Vector3(center.X,0,center.Y)+outward*radius;
                var side = Vector3.Up.Cross(outward)*radius;
                Quad(shaft,face-side+Vector3.Up*high,face+side+Vector3.Up*high,
                    face+side+Vector3.Up*low,face-side+Vector3.Up*low,outward,
                    new(0,0),new(1,0),new(1,1),new(0,1));
            }
        }
        Stack(.115f,surface-.08f,surface+.22f);
        Stack(.137f,surface+.22f,surface+.26f);
        Vector3 top = new(center.X,surface+.26f,center.Y);
        const float k=.137f;
        Quad(shaft,top+new Vector3(-k,0,-k),top+new Vector3(k,0,-k),
            top+new Vector3(k,0,k),top+new Vector3(-k,0,k),
            Vector3.Up,Vector2.Zero,Vector2.Right,Vector2.One,Vector2.Down);
    }
}
