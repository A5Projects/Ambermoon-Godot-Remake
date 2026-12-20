using System;
using System.Linq;
using System.Text.Json;
using Godot;

public partial class Spannenberg : Node3D
{
    private TownProps _props = new();
    private WorldMap? _storyMap;
    private Node3D _street = null!;
    private TownEnvironment _painted = null!, _original = null!;
    private TownPeople _people = null!;
    private JourneyLight _light=new(12,1,0,false);
    internal void Light(JourneyLight state)
    {
        _light=state;
        (RestoredArtwork?_painted:_original).Light(state,_people.Elapsed);
    }
    private Camera3D _eye = null!;
    private bool[] _blocked = {};
    private int _width, _height, _view;
    private Vector2 _gate;
    private float _gateHeading;
    private float _eyeHeight;
    private float _wallHeight;
    private FirstPersonView _viewSettings;
    internal Vector2 Feet { get; private set; }
    internal float Heading { get; private set; }
    internal float Pitch { get; private set; }
    private Artwork _artwork;
    private Artwork _scenery = Artwork.Redrawn;
    internal bool RestoredArtwork => _artwork == Artwork.Redrawn;
    internal Artwork SceneryArtwork => _scenery;
    internal bool UseModels => false;
    internal int ModelCount => _props.ModelCount;
    internal TownPeople People => _people;
    private bool _noClip;
    private Vector2 _lastSafeFeet;
    private Func<Vector2,bool> _clearForWalking = null!;
    internal bool NoClip
    {
        get => _noClip;
        set
        {
            if (_noClip == value) return;
            if (value) _lastSafeFeet = Feet;
            else if (!CanStand(Feet)) { Feet = _lastSafeFeet; SetCamera(); }
            _noClip = value;
        }
    }
    private bool ClearForWalking(Vector2 point) => _noClip
        ? FirstPersonWalk.InsideMap(point,_width,_height) : CanStand(point);

    // Inspection stops are on the published map. Normal travel starts at the city gate.
    internal static readonly (string Name, Vector2 Feet, Vector2 Target, float Pitch)[] Views = {
        ("Tavern green", new(20.64f, 28.28f), new(19.52f, 27.42f), 0),
        ("City park", new(15.52f, 16.65f), new(15.53f, 15.33f), 0),
        ("Merchant’s door", new(27.70f, 16.50f), new(26.50f, 16.50f), 0),
        ("Palace approach", new(15.22f, 9.63f), new(15.55f, 6.6f), 0),
        ("Flowering shrubs", new(24.50f, 28.28f), new(24.50f, 27.28f), -.27f),
    };

    public override void _Ready()
    {
        _clearForWalking = ClearForWalking;
        using var source = JsonDocument.Parse(FileAccess.GetFileAsString(CampaignEdition.Path("res://art/town/original/map.json")));
        var map = source.RootElement;
        _width = map.GetProperty("width").GetInt32();
        _height = map.GetProperty("height").GetInt32();
        var walls = map.GetProperty("walls").EnumerateArray().ToDictionary(w => w.GetProperty("id").GetInt32());
        _blocked = map.GetProperty("cells").EnumerateArray().Select((c,i) => {
            int id = c.GetProperty("wall").GetInt32();
            if (id == 0) return c.GetProperty("border").GetBoolean();
            var wall = walls[id];
            // A transfer door is used from the street. The graveyard gate plays
            // a music event as the party passes through its open wall.
            return wall.GetProperty("solid").GetBoolean() ||
                (!wall.GetProperty("alpha").GetBoolean() && c.GetProperty("entry").GetInt32()!=0 &&
                 WorldAtlas.EventAt(263,new(i%_width,i/_width))?.Type!="ChangeMusic");
        }).ToArray();
        var gate = map.GetProperty("entrance");
        _gate = new(gate.GetProperty("x").GetInt32()+.5f,gate.GetProperty("y").GetInt32()+.5f);
        _gateHeading = gate.GetProperty("direction").GetInt32() * Mathf.Pi / 2;
        _wallHeight = map.GetProperty("wallHeight").GetSingle();
        float correction = 341f / _wallHeight;
        var street = _street = new Node3D { Name = "Town", Scale = new Vector3(1,correction,1) };
        AddChild(street);
        _original = TownEnvironment.Build(street, map, false);
        _painted = TownEnvironment.Build(street, map, true);
        _props.Build(street, map, WorldAtlas.Map(263));
        _people = new TownPeople(street, map, _props);
        _eye = new Camera3D { Name = "Eye", Current = true, Near = .025f, Far = 70 };
        _eyeHeight = .46f * 341 / 512 * correction;
        AddChild(_eye);
        _original.AttachLights(_eye); _painted.AttachLights(_eye);
        _original.SetFieldOfView(_viewSettings.ApplyFov(_eye,_wallHeight));
        SetArtwork(Artwork.Redrawn);
        RestorePose(_gate, _gateHeading, 0);
    }

    internal bool CanStand(Vector2 feet)
    {
        if (!feet.IsFinite()) return false;
        const float radius = FirstPersonWalk.BodyRadius;
        if (feet.X < radius || feet.Y < radius || feet.X >= _width-radius || feet.Y >= _height-radius) return false;
        for (int z = Mathf.FloorToInt(feet.Y - radius); z <= Mathf.FloorToInt(feet.Y + radius); z++)
        for (int x = Mathf.FloorToInt(feet.X - radius); x <= Mathf.FloorToInt(feet.X + radius); x++)
        {
            if (!_blocked[z * _width + x]) continue;
            var nearest = feet.Clamp(new Vector2(x,z), new Vector2(x+1,z+1));
            if (feet.DistanceSquaredTo(nearest) < radius*radius) return false;
        }
        return !_props.Blocks(feet,radius);
    }

    internal void RefreshEvents(JourneyEvents state)
    {
        var original=WorldAtlas.Map(263);
        var current=state.Apply(original);
        _people.RefreshVisibility(current);
        if (ReferenceEquals(_storyMap??original,current)) return;
        var former=_storyMap??original;
        _storyMap=current;
        if (former.Element.AsSpan().SequenceEqual(current.Element)) return;
        _props.FreeNodes();
        _props=new();
        using var source=JsonDocument.Parse(FileAccess.GetFileAsString(CampaignEdition.Path("res://art/town/original/map.json")));
        _props.Build(_street,source.RootElement,current);
        _props.SetScenery(_scenery);
        SetCamera();
    }

    internal bool RestorePose(Vector2 feet, float heading, float pitch)
    {
        if (!CanStand(feet) || !float.IsFinite(heading) || !float.IsFinite(pitch)) return false;
        Feet = feet;
        Heading = Mathf.Wrap(heading,-Mathf.Pi,Mathf.Pi);
        Pitch = _viewSettings.ClampPitch(pitch);
        SetCamera();
        return true;
    }

    internal string NextView()
    {
        if (_view == Views.Length)
        {
            _view = 0;
            RestorePose(_gate, _gateHeading, 0);
            return "City gates";
        }
        var next = Views[_view++];
        var direction = next.Target - next.Feet;
        RestorePose(next.Feet,Mathf.Atan2(direction.X,-direction.Y),next.Pitch);
        return next.Name;
    }

    internal void SetArtwork(Artwork artwork, Artwork? scenery = null)
    {
        _artwork = artwork;
        if (scenery.HasValue) _scenery = scenery.Value;
        (RestoredArtwork ? _original : _painted).SetActive(false);
        (RestoredArtwork ? _painted : _original).SetActive(true);
        _original.SetClassicPixels(artwork == Artwork.Classic2x);
        if (!RestoredArtwork) _original.SetCameraAngles(Heading,Pitch);
        _props.SetScenery(_scenery);
        _people.SetArtwork(_scenery);
        Light(_light);
    }

    internal void SetScenery(Artwork scenery)
    {
        _scenery = scenery;
        _props.SetScenery(_scenery);
        _people.SetArtwork(_scenery);
    }

    internal void SetModels(bool _) => _props.SetScenery(_scenery);

    internal void Look(float yaw, float pitch)
    {
        Heading = Mathf.Wrap(Heading + yaw,-Mathf.Pi,Mathf.Pi);
        Pitch = _viewSettings.ClampPitch(Pitch + pitch);
        SetCamera();
    }

    internal void SetViewSettings(FirstPersonView settings)
    {
        _viewSettings = settings;
        _original.SetFieldOfView(settings.ApplyFov(_eye,_wallHeight));
        Pitch = settings.ClampPitch(Pitch);
        SetCamera();
    }

    internal void Step(Vector2 input, float turn, double delta)
    {
        float seconds = (float)Math.Clamp(delta,0,.25);
        float turnRadians = turn * FirstPersonWalk.TurnSpeed * seconds;
        float travelHeading = FirstPersonWalk.TravelHeading(Heading,turnRadians);
        Heading = Mathf.Wrap(Heading + turnRadians,-Mathf.Pi,Mathf.Pi);
        var previous = Feet;
        Feet = FirstPersonWalk.Sweep(Feet,travelHeading,input,FirstPersonWalk.CurrentWalkSpeed * seconds,_clearForWalking);
        _people.Advance(seconds);
        _props.Animate(_people.Elapsed);
        if (previous != Feet || turnRadians != 0) SetCamera();
    }

    private void SetCamera()
    {
        _eye.Rotation = new Vector3(Pitch,-Heading,0);
        if (!RestoredArtwork) _original.SetCameraAngles(Heading,Pitch);
        _eye.Position = new Vector3(Feet.X-.1f*Mathf.Sin(Heading),_eyeHeight,Feet.Y+.1f*Mathf.Cos(Heading));
        _props.UpdateBillboards(_eye);
        _people.UpdateBillboards(_eye);
    }
}
