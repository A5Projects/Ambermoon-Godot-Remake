using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>Grandfather's cellar. Coordinates are zero-based, with north at -Z.</summary>
public partial class Cellar : Node3D
{
    private const string Assets = "res://assets/cellar/";
    private const float Units = 512f;
    private const float ReferenceHeight = 341f;
    private const float BodyRadius = FirstPersonWalk.BodyRadius;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private sealed record Block(int Wall, int Group, bool Border, int Entry);
    private sealed record Wall(int Id, string Texture, bool Alpha, bool Solid, bool PassageDoor);
    private sealed record Part(float X, float Y, float Z, int Info);
    private sealed record Group(int Id, Part[] Parts);
    private sealed record Art(int Id, string Texture, int Frames, float Width, float Height,
        float PixelHeight, bool Floor, bool Wave, bool Solid);
    private sealed record Landing(int X, int Y, int Direction);
    private sealed record Map(int Width, int Height, float WallHeight, string Floor, string Ceiling,
        string FloorColor, string CeilingColor, Landing Entrance, int Stairs, int RiddleWall,
        string RiddleText, string SolutionText, string Answer, Block[] Cells, Wall[] Walls, Group[] Objects, Art[] Textures);

    private Map _map = null!;
    private Block[] _initialCells = [];
    private Node3D _geometry = null!;
    private Camera3D _eye = null!;
    SceneLighting _lighting=null!;
    internal void Light(JourneyLight state,double seconds)=>_lighting.Update(state,seconds);
    private readonly Dictionary<int, Wall> _walls = new();
    private readonly Dictionary<int, CellarDoor> _doors = new();
    private readonly List<(Vector2 Center, float Radius)> _obstacles = new();
    private readonly List<(Sprite3D Sprite, Art Art)> _animated = new();
    private readonly List<(ShaderMaterial Material, Texture2D Original, Texture2D Twice, Texture2D Redrawn)> _surfaces = new();
    private ClassicSprites _classicSprites = new();
    private Shader _pixelSurface = null!;
    private ShaderMaterial? _ceilingMaterial;
    private Node3D _originalProps = null!, _redrawnProps = null!;
    private MeshInstance3D _riddleFace = null!;
    private Vector2 _position;
    private float _heading;
    private FirstPersonView _viewSettings;
    private double _time;
    private bool _leaving;
    private Artwork _artwork;
    private Artwork _scenery = Artwork.Redrawn;
    private bool _noClip;
    private Vector2 _lastSafeFeet;
    private Func<Vector2,bool> _clearForWalking = null!, _atStairs = null!;
    internal bool NoClip
    {
        get => _noClip;
        set
        {
            if (value == _noClip) return;
            if (value) _lastSafeFeet = _position;
            else if (!CanStand(_position,RiddleSolved)) { _position = _lastSafeFeet; SetEye(); }
            _noClip = value;
        }
    }

    public event Action? ReturnRequested;
    public event Action? RiddleRequested;
    public Vector2I Cell => new(Mathf.FloorToInt(_position.X), Mathf.FloorToInt(_position.Y));
    public Vector2 Feet => _position;
    public float Heading => _heading;
    internal float Pitch { get; private set; }
    internal Vector2I StairCell => new(_map.Stairs%_map.Width,_map.Stairs/_map.Width);
    public bool NearStairs => _map != null && InReach(_map.Stairs);
    public bool NearRiddle => _map != null && !RiddleSolved && InReach(_map.RiddleWall);
    public bool RiddleSolved { get; private set; }
    internal Vector2I RiddleCell => new(_map.RiddleWall%_map.Width,_map.RiddleWall/_map.Width);
    public bool RestoredArtwork => _artwork == Artwork.Redrawn;
    internal Artwork SceneryArtwork => _scenery;
    internal bool UseModels => false;
    internal void SetModels(bool _) { }

    internal void SetScenery(Artwork scenery)
    {
        _scenery = scenery;
        bool redrawnScenery = _scenery == Artwork.Redrawn;
        _originalProps.Visible = !redrawnScenery;
        _redrawnProps.Visible = redrawnScenery;
        _classicSprites.SetDoubleResolution(_scenery == Artwork.Classic2x);
    }

    internal void SetArtwork(Artwork artwork, Artwork? scenery = null)
    {
        _artwork = artwork;
        if (scenery.HasValue) _scenery = scenery.Value;
        SetScenery(_scenery);
        foreach (var surface in _surfaces)
        {
            surface.Material.SetShaderParameter("artwork", artwork switch
            { Artwork.Redrawn => surface.Redrawn, Artwork.Classic2x => surface.Twice, _ => surface.Original });
            surface.Material.SetShaderParameter("enhanced_lighting", RestoredArtwork);
        }
        _ceilingMaterial?.SetShaderParameter("tiling", PlaneTiling(RestoredArtwork ? 4 : 1));
        _lighting?.SetPainted(RestoredArtwork);
    }
    public string RiddleText => _map.RiddleText.Replace("^", "\n");
    internal int RiddleAnswer {get; private set;}
    public string SolutionText => _map.SolutionText.Replace("^", "\n");
    private float WallHeight => _map.WallHeight / Units;

    public override void _Ready()
    {
        _clearForWalking = ClearForWalking;
        _atStairs = AtStairs;
        _map = JsonSerializer.Deserialize<Map>(FileAccess.GetFileAsString(Assets + "map.json"), JsonOptions)
            ?? throw new InvalidOperationException("Missing cellar map fixture.");
        var sourceMap=WorldAtlas.Map(259);
        var mouth=sourceMap.Events.Single(e=>e.Type=="Riddlemouth");
        RiddleAnswer=mouth.AnswerDictIndex1;
        _map=_map with {RiddleText=sourceMap.GetText(mouth.RiddleTextIndex),
            SolutionText=sourceMap.GetText(mouth.SolutionTextIndex)};
        foreach (var wall in _map.Walls) _walls.Add(wall.Id, wall);
        _initialCells=(Block[])_map.Cells.Clone();
        // Walls first seen after operating a switch or tearing a web belong
        // to the same labyrinth bank as those placed when the map first loads.
        foreach (var wall in WorldAtlas.Read<WorldLab>("labs/1-6.json").Walls)
            if (!_walls.ContainsKey(wall.Index-100) && wall.Texture!=null)
                _walls[wall.Index-100]=new(wall.Index-100,"@"+wall.Texture,wall.Transparent,
                    (wall.AllowedCollisionClasses&1)==0,wall.AutomapType=="DoorOpen");
        _pixelSurface = GD.Load<Shader>(Assets + "pixel_surface.gdshader");
        BuildRoom();
        var fogColor = Color.FromHtml(_map.CeilingColor).Darkened(0.75f);
        AddChild(new WorldEnvironment { Environment = new Godot.Environment {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = fogColor,
            FogEnabled = true, FogLightColor = fogColor, FogDensity = 0.21f, FogSkyAffect = 0f,
        } });
        _eye = new Camera3D { Name = "Eye", Near = 0.035f, Far = 45f, Current = true };
        AddChild(_eye);
        _viewSettings.ApplyFov(_eye,_map.WallHeight);
        _lighting=new SceneLighting(_eye,GetWorld3D().Environment,null,"Dungeon",painted:RestoredArtwork,mapName:"GRANDFATHER'S CELLAR");
        Enter();
    }

    public void Enter()
    {
        _position = new Vector2(_map.Entrance.X + 0.5f, _map.Entrance.Y + 0.5f);
        _heading = _map.Entrance.Direction * Mathf.Pi / 2;
        Pitch = 0;
        _leaving = false;
        SetEye();
    }

    internal bool CanRestorePose(Vector2 feet, float heading, bool opened)
    {
        if (!feet.IsFinite() || !float.IsFinite(heading) || feet.X < 0 || feet.Y < 0 ||
            feet.X >= _map.Width || feet.Y >= _map.Height) return false;
        int cell = Mathf.FloorToInt(feet.X) + _map.Width * Mathf.FloorToInt(feet.Y);
        if (_doors.TryGetValue(cell, out var door)) feet = door.FitSavedPose(feet, BodyRadius);
        return cell != _map.Stairs && CanStand(feet, opened);
    }

    public bool RestorePose(Vector2 feet, float heading, bool opened) => RestorePoseWithPitch(feet,heading,opened,0);

    internal bool RestorePoseWithPitch(Vector2 feet, float heading, bool opened, float pitch)
    {
        if (!float.IsFinite(pitch) || !CanRestorePose(feet,heading,opened)) return false;
        int cell = Mathf.FloorToInt(feet.X) + _map.Width * Mathf.FloorToInt(feet.Y);
        if (_doors.TryGetValue(cell,out var door)) feet = door.FitSavedPose(feet,BodyRadius);
        RiddleSolved = opened;
        _riddleFace.Visible = !opened;
        _position = feet;
        _heading = Mathf.Wrap(heading, -Mathf.Pi, Mathf.Pi);
        Pitch = _viewSettings.ClampPitch(pitch);
        _leaving = false;
        SetEye();
        return true;
    }

    private Vector2 Forward => new(Mathf.Sin(_heading), -Mathf.Cos(_heading));

    private void SetEye()
    {
        foreach (var door in _doors.Values) door.Approach(_position);
        var projectedEye = _position - 0.1f * Forward;
        _eye.Position = new Vector3(projectedEye.X, 0.46f * ReferenceHeight / Units * ReferenceHeight / _map.WallHeight, projectedEye.Y);
        _eye.Rotation = new Vector3(Pitch, -_heading, 0);
    }

    internal void SetViewSettings(FirstPersonView settings)
    {
        _viewSettings = settings;
        settings.ApplyFov(_eye,_map.WallHeight);
        Pitch = settings.ClampPitch(Pitch);
        SetEye();
    }

    public void Look(float yawRadians,float pitchRadians=0)
    {
        _heading = Mathf.Wrap(_heading + yawRadians, -Mathf.Pi, Mathf.Pi);
        Pitch = _viewSettings.ClampPitch(Pitch+pitchRadians);
        SetEye();
    }

    // input.Y is forward, input.X strafe right. Use the same entry point for keyboard and playtests.
    public void Step(Vector2 input, float turn, double delta)
    {
        if (_leaving) return;
        float elapsed = (float)Math.Clamp(delta, 0, 0.25);
        float turnRadians = turn * FirstPersonWalk.TurnSpeed * elapsed;
        float travelHeading = FirstPersonWalk.TravelHeading(_heading,turnRadians);
        _heading = Mathf.Wrap(_heading + turnRadians,-Mathf.Pi,Mathf.Pi);
        Vector2 previous = _position;
        _position = FirstPersonWalk.Sweep(_position, travelHeading, input, FirstPersonWalk.CurrentWalkSpeed * elapsed,
            _clearForWalking, _atStairs);
        if (AtStairs(_position))
        {
            Leave();
            return;
        }
        if (turnRadians != 0 || previous != _position) SetEye();
        int lastTick = (int)(_time * 8);
        _time += elapsed;
        if (lastTick == (int)(_time * 8)) return;
        foreach (var (sprite, art) in _animated)
        {
            int steps = art.Wave ? art.Frames * 2 - 2 : art.Frames;
            int frame = (int)(_time * 8) % steps;
            sprite.Frame = Math.Min(frame, art.Wave ? steps - frame : frame);
        }
    }

    private bool AtStairs(Vector2 point) =>
        Mathf.FloorToInt(point.X) + _map.Width * Mathf.FloorToInt(point.Y) == _map.Stairs;
    private bool ClearForWalking(Vector2 point) => _noClip
        ? FirstPersonWalk.InsideMap(point,_map.Width,_map.Height) : CanStand(point,RiddleSolved);
    internal bool ClearAt(Vector2 point) => CanStand(point,RiddleSolved);

    private bool InReach(int index)
    {
        var center = new Vector2(index % _map.Width + 0.5f, index / _map.Width + 0.5f);
        var delta = center - _position;
        return delta.LengthSquared() <= 1.26f * 1.26f && Forward.Dot(delta.Normalized()) >= 0.65f;
    }

    public void Interact()
    {
        if (_leaving) return;
        if (NearStairs) Leave();
        else if (NearRiddle) RiddleRequested?.Invoke();
    }

    private void Leave()
    {
        _leaving = true;
        ReturnRequested?.Invoke();
    }

    public bool AnswerRiddle(int keyword)
    {
        if (!NearRiddle || keyword!=RiddleAnswer) return false;
        RiddleSolved = true;
        _riddleFace.Visible = false;
        return true;
    }

    private bool CanStand(Vector2 point, bool opened)
    {
        int left = Mathf.FloorToInt(point.X - BodyRadius);
        int top = Mathf.FloorToInt(point.Y - BodyRadius);
        int right = Mathf.FloorToInt(point.X + BodyRadius);
        int bottom = Mathf.FloorToInt(point.Y + BodyRadius);
        if (left < 0 || top < 0 || right >= _map.Width || bottom >= _map.Height) return false;
        for (int y = top; y <= bottom; y++)
        for (int x = left; x <= right; x++)
        {
            int index = x + _map.Width * y;
            var cell = _map.Cells[index];
            if (cell.Border) return false;
            if (_doors.TryGetValue(index, out var door) && door.HitsJamb(point, BodyRadius)) return false;
            if (cell.Wall == 0 || !_walls[cell.Wall].Solid || (opened && index == _map.RiddleWall)) continue;
            var nearest = point.Clamp(new Vector2(x, y), new Vector2(x + 1, y + 1));
            if (nearest.DistanceSquaredTo(point) < BodyRadius * BodyRadius) return false;
        }
        foreach (var (center, radius) in _obstacles)
            if (point.DistanceSquaredTo(center) < (BodyRadius + radius) * (BodyRadius + radius)) return false;
        return true;
    }

    private ShaderMaterial Material(string path, Color fallback, bool alpha = false, string? redrawnImage = null)
    {
        var material = new ShaderMaterial { Shader = _pixelSurface };
        material.SetShaderParameter("tint", fallback);
        material.SetShaderParameter("cutout", alpha);
        material.SetShaderParameter("enhanced_lighting", RestoredArtwork);
        if (path.Length > 0)
        {
            bool packed=path.StartsWith('@');
            string? packedPath = packed ? path[1..] : null;
            string? surfaceOverride = packedPath != null
                ? "res://art/world/surfaces/" + (packedPath.StartsWith("textures/") ? packedPath[9..] : packedPath)
                : null;
            var original = packed ? WorldAtlas.Texture("Original/"+packedPath,true) : GD.Load<Texture2D>(Assets + path);
            var redrawn = packed
                ? (surfaceOverride != null && ResourceLoader.Exists(surfaceOverride)
                    ? GD.Load<Texture2D>(surfaceOverride)
                    : WorldAtlas.Texture("Redrawn/"+packedPath,true))
                : GD.Load<Texture2D>(Assets + "redrawn/" + (redrawnImage ?? path));
            var twice=packed ? WorldAtlas.Texture("Classic2x/"+packedPath,true) : ClassicPixels.Texture("cellar",path);
            _surfaces.Add((material, original, twice, redrawn));
            material.SetShaderParameter("artwork", RestoredArtwork ? redrawn : original);
        }
        return material;
    }

    private void BuildRoom()
    {
        var geometry = _geometry = new Node3D { Name = "Labyrinth", Scale = new Vector3(1, ReferenceHeight / _map.WallHeight, 1) };
        _originalProps=new(){Name="OriginalObjects"};
        _redrawnProps=new(){Name="RedrawnObjects"};
        AddChild(geometry);
        geometry.AddChild(_originalProps);
        geometry.AddChild(_redrawnProps);
        _originalProps.Visible = _scenery != Artwork.Redrawn;
        _redrawnProps.Visible = _scenery == Artwork.Redrawn;
        AddPlane(geometry, _map.Floor, _map.FloorColor, 0);
        AddPlane(geometry, _map.Ceiling, _map.CeilingColor, WallHeight, ceiling:true);
        var meshes = new Dictionary<(int Id, bool Movable), SurfaceTool>();
        var doorMeshes = new Dictionary<int, (ArrayMesh Frame, ArrayMesh Leaf)>();
        var groups = _map.Objects.ToDictionary(group => group.Id);
        var art = _map.Textures.ToDictionary(texture => texture.Id);
        for (int index = 0; index < _map.Cells.Length; index++)
        {
            int x = index % _map.Width, z = index / _map.Width;
            var cell = _map.Cells[index];
            if (cell.Group != 0)
                foreach (var part in groups[cell.Group].Parts) AddPart(x, z, part, art[part.Info]);
            if (cell.Wall == 0) continue;
            var wall = _walls[cell.Wall];
            if (wall.PassageDoor)
            {
                if (!doorMeshes.TryGetValue(cell.Wall, out var parts))
                {
                    parts = CellarDoor.BuildMeshes(WallHeight, Material(wall.Texture, Colors.White));
                    doorMeshes.Add(cell.Wall, parts);
                }
                // In map 259 each DoorOpen is flanked by two opposing solid blocks.
                // An open neighbor to the west means the corridor runs east-west.
                var west = _map.Cells[index - 1];
                bool eastWest = !west.Border && (west.Wall == 0 || !_walls[west.Wall].Solid);
                _doors.Add(index, new CellarDoor(geometry, new Vector2I(x,z), eastWest, parts.Frame, parts.Leaf));
                continue;
            }
            var key = (cell.Wall, index == _map.RiddleWall);
            if (!meshes.TryGetValue(key, out var surface))
            {
                surface = new SurfaceTool();
                surface.Begin(Mesh.PrimitiveType.Triangles);
                surface.SetMaterial(Material(wall.Texture, Colors.White, wall.Alpha));
                meshes.Add(key, surface);
            }
            foreach (var normal in new[] { Vector3.Left, Vector3.Right, Vector3.Forward, Vector3.Back })
            {
                int nx = x + (int)normal.X, nz = z + (int)normal.Z;
                if (nx < 0 || nz < 0 || nx >= _map.Width || nz >= _map.Height) continue;
                int adjacent = nx + nz * _map.Width;
                var neighbor = _map.Cells[adjacent];
                if (neighbor.Border || (neighbor.Wall != 0 && _walls[neighbor.Wall].Solid &&
                    !_walls[neighbor.Wall].Alpha && adjacent != _map.RiddleWall)) continue;
                var center = new Vector3(x + 0.5f, WallHeight / 2, z + 0.5f) + normal / 2;
                AddFace(surface, center, Vector3.Up.Cross(normal) / 2, Vector3.Up * WallHeight / 2);
            }
        }
        foreach (var (key, surface) in meshes)
        {
            surface.GenerateTangents();
            var cast = _walls[key.Id].Alpha
                ? GeometryInstance3D.ShadowCastingSetting.On
                : GeometryInstance3D.ShadowCastingSetting.DoubleSided;
            var mesh = new MeshInstance3D { Mesh = surface.Commit(), Name = key.Movable ? "Riddlemouth" : $"Wall_{key.Id}", CastShadow = cast };
            geometry.AddChild(mesh);
            if (key.Movable) _riddleFace = mesh;
            surface.Dispose();
        }
    }

    internal void RefreshEvents(JourneyEvents state)
    {
        if (_map==null) return;
        bool changed=false;
        for (int i=0;i<_initialCells.Length;i++)
        {
            if (i==_map.RiddleWall) continue; // Its independently movable face also restores older saves.
            var original=_initialCells[i];
            int front=state.Front(259,new(i%_map.Width,i/_map.Width),original.Wall>0 ? 100+original.Wall : original.Group);
            var before=_map.Cells[i];
            int wall=front>100 ? front-100 : 0, group=front<=100 ? front : 0;
            if (before.Wall==wall && before.Group==group) continue;
            _map.Cells[i]=original with {Wall=wall,Group=group};
            changed=true;
        }
        if (!changed) return;
        _geometry.Free();
        _doors.Clear(); _animated.Clear(); _surfaces.Clear(); _obstacles.Clear();
        _classicSprites=new();
        BuildRoom();
        _riddleFace.Visible=!RiddleSolved;
        SetArtwork(_artwork, _scenery);
        SetEye();
    }

    private Vector2 PlaneTiling(float cells) => new(_map.Width/cells, -_map.Height/cells);

    private void AddPlane(Node3D geometry, string image, string fallback, float height, bool ceiling = false)
    {
        var material = Material(image, image.Length == 0 ? Color.FromHtml(fallback) : Colors.White,
            redrawnImage:ceiling ? "ceiling_room.png" : null);
        if (ceiling) _ceilingMaterial = material;
        material.SetShaderParameter("tiling", PlaneTiling(ceiling && RestoredArtwork ? 4 : 1));
        // Floor and ceiling planes do not need to cast shadows; disabling both eliminates
        // self-shadow acne while double-sided walls cast clean shadows.
        var plane = new PlaneMesh { Size = new Vector2(_map.Width, _map.Height), Material = material, FlipFaces = ceiling };
        geometry.AddChild(new MeshInstance3D {
            Position = new Vector3(_map.Width / 2f, height, _map.Height / 2f),
            Mesh = plane,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private static void AddFace(SurfaceTool surface, Vector3 center, Vector3 halfWidth, Vector3 halfHeight)
    {
        void Vertex(float u, float v)
        {
            float ao = v > 0.5f ? 0.83f : 0.93f;
            surface.SetColor(new Color(ao, ao, ao, 1f));
            surface.SetNormal(halfWidth.Cross(halfHeight).Normalized());
            surface.SetUV(new Vector2(u, v));
            surface.AddVertex(center + (2*u-1)*halfWidth + (1-2*v)*halfHeight);
        }
        Vertex(0, 0); Vertex(1, 0); Vertex(0, 1);
        Vertex(1, 0); Vertex(1, 1); Vertex(0, 1);
    }

    private void AddPart(int x, int z, Part part, Art art)
    {
        var center = new Vector2(x + part.X / Units, z + 1 - part.Y / Units);
        float width = art.Width / Units;
        float height = art.Floor ? art.Height / Units : WallHeight * art.Height / ReferenceHeight;
        float top = part.Z + art.PixelHeight < ReferenceHeight ? part.Z + art.Height : part.Z + art.PixelHeight;
        float y = art.Floor ? Mathf.Clamp(part.Z, 1, ReferenceHeight - 1) * WallHeight / ReferenceHeight :
            top * WallHeight / ReferenceHeight - height / 2;
        var position = new Vector3(center.X, y, center.Y);
        AddSprite(_originalProps, Assets + art.Texture, art, position, width, height);
        AddSprite(_redrawnProps, Assets + "redrawn/" + art.Texture, art, position, width, height);
        if (art.Solid && art.Width >= Units / 5) _obstacles.Add((center, width / 4));
    }

    private void AddSprite(Node3D parent, string path, Art art, Vector3 position, float width, float height)
    {
        var texture = GD.Load<Texture2D>(path);
        var sprite = new Sprite3D
        {
            Shaded=true, Texture = texture, Hframes = art.Frames, PixelSize = 1, Position = position,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.NearestWithMipmapsAnisotropic,
            Billboard = art.Floor ? BaseMaterial3D.BillboardModeEnum.Disabled : BaseMaterial3D.BillboardModeEnum.FixedY,
            AlphaCut = SpriteBase3D.AlphaCutMode.Discard,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        if (art.Floor) sprite.Rotation = new Vector3(-Mathf.Pi / 2, 0, 0);
        sprite.Scale = new Vector3(width * art.Frames / texture.GetWidth(), height / texture.GetHeight(), 1);
        parent.AddChild(sprite);
        if (parent == _originalProps) _classicSprites.Add(sprite,ClassicPixels.Texture("cellar",art.Texture));
        if (art.Frames > 1) _animated.Add((sprite, art));
    }
}
