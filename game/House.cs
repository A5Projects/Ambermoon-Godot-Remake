using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

public partial class House : Node2D
{
    const int Tile = 16;
    const float Zoom = 3;
    // The release uses integer division for its indoor clock (60 / 7 = 8 ticks).
    public const double WalkSeconds = 8.0 / 60 / 0.60;
    const double SprintSeconds = 8.0 / 60 / 0.85;

    record Icon(int Slot, int Count, uint Flags);
    readonly Dictionary<int, Icon> _icons = new();
    int[] _back = {}, _front = {}, _entries = {}, _originalBack = {};
    byte[] _walk = {}, _poses = {};
    int _width, _height, _grandfatherIcon, _ticksPerFrame;
    Texture2D _tiles = null!, _walker = null!, _paintedWalker = null!, _paintedTiles = null!, _paintedGround = null!;
    Texture2D _classicTiles = null!, _classicWalker = null!, _classicGround = null!;
    Color _clear;
    double _animationClock, _progress = 1;
    Vector2 _start, _cameraStart, _cameraEnd;
    int _walkFrame = 1;
    Vector2I _lastDirection;
    bool _enabled = true;
    Artwork _artwork;
    float _leftGutterPx;

    internal Quest Journey { private get; set; } = null!;
    WorldActor _priest = null!;
    Vector2I _priestCell;
    Texture2D? _priestSheet;
    WorldTiles _fullBank = null!;
    readonly Dictionary<int,Icon> _extraIcons = new();
    Texture2D? _extraTiles;
    bool GrandfatherPresent, PriestPresent;
    public event Action<int>? TalkRequested;
    public event Action? BedsideRequested;
    public event Action<Vector2I>? Stepped;
    public Vector2I PlayerCell { get; private set; }
    public int Facing { get; private set; }
    public Vector2I GrandfatherCell { get; private set; }
    internal Vector2I OccupiedBedFoot => GrandfatherCell + Vector2I.Down;
    public Vector2I StairsCell { get; private set; }
    public Vector2 DisplayFeet { get; private set; } // centre of bottom edge, native world pixels
    public Vector2 CameraOrigin { get; private set; } // top left, native world pixels
    public bool IsMoving => _progress < 1;
    internal Func<Vector2I>? MouseWalk;
    internal Func<bool>? CanWalk;
    internal Vector2 MapPoint(Vector2 viewPoint) => (viewPoint/Zoom+CameraOrigin)/Tile;
    internal int? SpeakerAt(Vector2I cell) => GrandfatherPresent && BesideGrandfather &&
        (cell==GrandfatherCell || cell==OccupiedBedFoot) ? 1 :
        PriestPresent && BesidePriest && (cell==_priestCell || cell==_priestCell+Vector2I.Up) ? _priest.ActorId : null;
    public bool RestoredArtwork => _artwork == Artwork.Redrawn;
    internal void SetArtwork(Artwork artwork)
    {
        _artwork = artwork;
        _priestSheet = null;
        _extraTiles = null;
        QueueRedraw();
    }
    internal void SetLeftGutter(float pixels)
    {
        float clamped = Math.Max(0f, pixels);
        if (Mathf.IsEqualApprox(_leftGutterPx, clamped)) return;
        _leftGutterPx = clamped;
        if (_width > 0) Reframe();
    }
    public bool InputEnabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            if (!value && _width > 0) SettlePose();
        }
    }

    public string Prompt => BesideGrandfather ? "Talk to Grandfather" : BesidePriest ? "Talk to Father Anthony" : "";
    bool BesidePriest => PriestPresent && PlayerCell.DistanceSquaredTo(_priestCell)<=2;
    bool BesideGrandfather => GrandfatherPresent && Math.Abs(PlayerCell.X - GrandfatherCell.X) <= 1
        && PlayerCell.Y >= GrandfatherCell.Y - 1 && PlayerCell.Y <= OccupiedBedFoot.Y + 1;

    OverheadLighting _light=null!;
    internal void Light(JourneyLight state) => _light.Update(state,"Indoor",DisplayFeet/Tile,(-CameraOrigin*Zoom).Round(),
        Tile*Zoom,Journey.Party.Elapsed);
    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        _tiles = GD.Load<Texture2D>("res://art/house/tiles.png");
        _walker = GD.Load<Texture2D>("res://art/house/walker.png");
        _paintedWalker = GD.Load<Texture2D>("res://art/house/redrawn_walker.png");
        _paintedTiles = GD.Load<Texture2D>("res://art/house/redrawn_tiles.png");
        _paintedGround = GD.Load<Texture2D>("res://art/house/redrawn_ground.png");
        _classicTiles = ClassicPixels.Texture("house","tiles.png");
        _classicWalker = ClassicPixels.Texture("house","walker.png");
        _classicGround = ClassicPixels.Texture("house","ground.png");
        using var doc = JsonDocument.Parse(FileAccess.GetFileAsString("res://art/house/house.json"));
        var m = doc.RootElement;
        int[] Numbers(string key) => m.GetProperty(key).EnumerateArray().Select(e => e.GetInt32()).ToArray();
        _width = m.GetProperty("width").GetInt32();
        _height = m.GetProperty("height").GetInt32();
        _ticksPerFrame = m.GetProperty("ticksPerFrame").GetInt32();
        _clear = Color.FromString(m.GetProperty("clearColor").GetString()!, Colors.Black);
        _entries = WorldAtlas.Map(258).Event;
        int stairs = Array.LastIndexOf(_entries, m.GetProperty("stairsEntry").GetInt32());
        StairsCell = new Vector2I(stairs % _width, stairs / _width);
        foreach (var e in m.GetProperty("icons").EnumerateArray())
            _icons.Add(e.GetProperty("id").GetInt32(), new Icon(e.GetProperty("slot").GetInt32(),
                e.GetProperty("count").GetInt32(), e.GetProperty("flags").GetUInt32()));
        var grandfather = Numbers("grandfather");
        GrandfatherCell = new(grandfather[0], grandfather[1]);
        _grandfatherIcon = grandfather[2];
        var sourceMap=WorldAtlas.Map(258);
        _originalBack=sourceMap.Back;
        _priest = sourceMap.Characters.Single(actor=>actor.ActorId==2);
        _priestCell = new(_priest.X-1,_priest.Y-1);
        _fullBank=WorldAtlas.Read<WorldTiles>($"tiles/{sourceMap.Tileset}-{sourceMap.Palette}.json");
        foreach (var t in _fullBank.Icons)
            if (!_icons.ContainsKey(t.Index)) _extraIcons[t.Index]=new(t.AtlasSlot,Math.Max(1,t.NumFrames),t.Flags);
        _light=new OverheadLighting(this);
        Journey.Events.Changed += RefreshStory;
        RefreshStory();
        var spawn = Numbers("spawn");
        RestorePose(new Vector2I(spawn[0], spawn[1]), spawn[2]);
        GetViewport().SizeChanged += Reframe;
    }


    void RefreshStory()
    {
        var room=Journey.Events.Apply(WorldAtlas.Map(258));
        _front=room.Front;
        _light.ReadFixtures(room);
        _back=room.Back;
        _walk=room.Walk;
        _poses=room.Pose;
        GrandfatherPresent=!Journey.Events.CharacterHidden(258,0,false);
        PriestPresent=!Journey.Events.CharacterHidden(258,_priest.Slot-1,_priest.Hidden);
        QueueRedraw();
    }

    public override void _ExitTree()
    {
        Journey.Events.Changed -= RefreshStory;
        if (GetViewport() is { } viewport) viewport.SizeChanged -= Reframe;
    }

    public void RestorePose(Vector2I cell, int facing)
    {
        if (!IsWalkable(cell) || facing is < 0 or > 3)
            throw new ArgumentOutOfRangeException(nameof(cell), "Invalid house landing");
        PlayerCell = cell;
        Facing = facing;
        _lastDirection = Vector2I.Zero;
        SettlePose();
    }

    void SettlePose()
    {
        _progress = 1;
        _start = DisplayFeet = Feet(PlayerCell);
        _cameraStart = _cameraEnd = CameraOrigin = CameraAt(PlayerCell);
        _walkFrame = 1;
        QueueRedraw();
    }

    public void Interact()
    {
        if (!InputEnabled || !IsVisibleInTree()) return;
        if (BesideGrandfather) TalkRequested?.Invoke(1);
        else if (BesidePriest) TalkRequested?.Invoke(_priest.ActorId);
    }

    int Index(Vector2I p) => p.Y * _width + p.X;
    public bool IsWalkable(Vector2I p) =>
        p.X >= 0 && p.X < _width && p.Y >= 0 && p.Y < _height
        && (!GrandfatherPresent || p != GrandfatherCell && p != OccupiedBedFoot)
        && (!PriestPresent || p != _priestCell) && _walk[Index(p)] == 1;
    static Vector2 Feet(Vector2I p) => new(p.X * Tile + Tile / 2, (p.Y + 1) * Tile);
    Vector2 CameraAt(Vector2I p)
    {
        var view = GetViewportRect().Size;
        var visible = (Vector2I)(view / (Tile * Zoom));
        float gutterWorld = _leftGutterPx / Zoom;
        float mapW = _width * Tile;
        float playW = Math.Max(Tile, (view.X - _leftGutterPx) / Zoom);
        float camX;
        if (mapW <= playW)
            camX = -(gutterWorld + (playW - mapW) * 0.5f);
        else
        {
            float minX = -gutterWorld;
            float maxX = mapW - view.X / Zoom;
            float desiredX = (p.X + 0.5f) * Tile - (gutterWorld + playW * 0.5f);
            camX = Math.Clamp(desiredX, minX, maxX);
        }
        float camY = Math.Clamp(p.Y - visible.Y / 2, 0, Math.Max(0, _height - visible.Y)) * Tile;
        return SnapToScreen(new Vector2(camX, camY));
    }

    void Reframe()
    {
        _cameraEnd = CameraAt(PlayerCell);
        _cameraStart = IsMoving ? CameraAt(PlayerCell - _lastDirection) : _cameraEnd;
        CameraOrigin = SnapToScreen(_cameraStart.Lerp(_cameraEnd, (float)_progress));
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || !InputEnabled) return;
        _animationClock += delta;
        var direction = Input.IsKeyPressed(Key.Ctrl) ? Vector2I.Zero : new Vector2I(
            Math.Sign(Input.GetAxis("move_left", "move_right")),
            Math.Sign(Input.GetAxis("move_up", "move_down")));
        if (direction == Vector2I.Zero && !Input.IsKeyPressed(Key.Ctrl)) direction = GamepadController.MoveVector2D();
        if(direction==Vector2I.Zero && !Input.IsKeyPressed(Key.Ctrl)) direction=MouseWalk?.Invoke()??Vector2I.Zero;
        double remaining = Math.Min(0.1, delta);
        double seconds = FirstPersonWalk.IsSprinting ? SprintSeconds : WalkSeconds;

        // Accept the logical tile before starting the visible step, just like Player2D.Move.
        // A release between tiles finishes the accepted move. Carry fractional time across
        // a boundary so an input held for several tiles has no extra frame between steps.
        while (remaining > 0.0000001)
        {
            if (!IsMoving && (direction == Vector2I.Zero || !BeginStep(direction))) break;
            if (!InputEnabled || !IsVisibleInTree()) return;
            double elapsed = Math.Min(remaining, (1 - _progress) * seconds);
            _progress = Math.Min(1, _progress + elapsed / seconds);
            if (_progress > 0.9999999) _progress = 1;
            remaining -= elapsed;
            DisplayFeet = SnapToScreen(_start.Lerp(Feet(PlayerCell), (float)_progress));
            CameraOrigin = SnapToScreen(_cameraStart.Lerp(_cameraEnd, (float)_progress));
        }
        if (!IsMoving && direction == Vector2I.Zero)
        {
            _walkFrame = 1;
            _lastDirection = Vector2I.Zero;
        }
        QueueRedraw();
    }

    bool BeginStep(Vector2I dir)
    {
        if (CanWalk?.Invoke()==false) return false;
        if (!IsWalkable(PlayerCell + dir) && dir.X != 0 && dir.Y != 0)
        {
            var vertical = new Vector2I(0, dir.Y);
            dir = IsWalkable(PlayerCell + vertical) ? vertical : new Vector2I(dir.X, 0);
        }
        Facing = dir.Y < 0 ? 0 : dir.Y > 0 ? 2 : dir.X > 0 ? 1 : 3;
        if (!IsWalkable(PlayerCell + dir))
        {
            _walkFrame = 1;
            _lastDirection = Vector2I.Zero;
            return false;
        }
        _walkFrame = dir == _lastDirection ? (_walkFrame + 1) % 3 : 0;
        _lastDirection = dir;
        _start = DisplayFeet;
        _cameraStart = CameraOrigin;
        PlayerCell += dir;
        _cameraEnd = CameraAt(PlayerCell);
        _progress = 0;
        int entry = _entries[Index(PlayerCell)];
        if (entry == 3) BedsideRequested?.Invoke();
        else if (entry != 0) Stepped?.Invoke(PlayerCell);
        return true;
    }

    static Vector2 SnapToScreen(Vector2 world) => (world * Zoom).Round() / Zoom;

    public override void _Draw()
    {
        if (_width == 0) return;
        DrawRect(new Rect2(Vector2.Zero, GetViewportRect().Size), _clear);
        // Snap the shared transform once at output resolution: no cracks between tiles,
        // and three visible camera positions per original pixel at the default window size.
        DrawSetTransform((-CameraOrigin * Zoom).Round(), 0, Vector2.One * Zoom);
        int left = Math.Max(0, Mathf.FloorToInt(CameraOrigin.X / Tile));
        int top = Math.Max(0, Mathf.FloorToInt(CameraOrigin.Y / Tile));
        var visible = GetViewportRect().Size / (Tile * Zoom);
        int right = Math.Min(_width, Mathf.CeilToInt((CameraOrigin.X + GetViewportRect().Size.X / Zoom) / Tile) + 1);
        int bottom = Math.Min(_height,top + Mathf.CeilToInt(visible.Y) + 2);
        if (_artwork != Artwork.Original)
        {
            // This map's base layer has no animations; grain and mortar span adjacent source cells.
            DrawTextureRect(RestoredArtwork ? _paintedGround : _classicGround, new Rect2(0, 0, _width * Tile, _height * Tile), false);
        }
        for (int y = top; y < bottom; ++y)
        for (int x = left; x < right; ++x)
        {
            int i=y*_width+x;
            if (_artwork==Artwork.Original || _back[i]!=_originalBack[i]) DrawTile(_back[i],x,y);
        }
        // Sort foreground tiles relative to the walker's baseline. Native flags move
        // rugs back one row and tall overhangs forward two rows and two pixels.
        Foreground(false);
        DrawWalker();
        Foreground(true);

        void Foreground(bool inFront)
        {
            for (int y = top; y < bottom; ++y)
            for (int x = left; x < right; ++x)
            {
                int id = _front[y * _width + x];
                if (id > 0)
                {
                    uint flags = (_icons.GetValueOrDefault(id) ?? _extraIcons[id]).Flags;
                    int offset = (flags & 64) != 0 ? 34 : (flags & 4) != 0 ? -16 : 0;
                    if (((y + 1) * Tile + offset > DisplayFeet.Y + 1) == inFront)
                        DrawTile(id, x, y);
                }
                if (GrandfatherPresent && x == GrandfatherCell.X && y == GrandfatherCell.Y
                    && (((y + 1) * Tile + 15 > DisplayFeet.Y + 1) == inFront))
                    DrawTile(_grandfatherIcon, x, y);
                if (PriestPresent && x==_priestCell.X && y==_priestCell.Y && (((y+1)*Tile > DisplayFeet.Y)==inFront))
                {
                    _priestSheet ??= WorldAtlas.Texture(_artwork+"/textures/sprites2d/npc2d_p07.png",false);
                    DrawTextureRectRegion(_priestSheet,new Rect2(x*Tile,(y-1)*Tile,Tile,2*Tile),
                        OverheadNpcArt.Region(1,_priest.GraphicIndex,258,_priest.Slot,_priestCell,
                            (int)(_animationClock*60/_ticksPerFrame),_priestSheet));
                }
            }
        }
    }

    void DrawTile(int id, int x, int y)
    {
        if (id==0) return;
        bool extra=!_icons.TryGetValue(id,out var icon);
        if (extra) icon=_extraIcons[id];
        int tick = (int)(_animationClock * 60 / _ticksPerFrame);
        int offset = tick % icon!.Count;
        if (icon.Count > 1 && (icon.Flags & 1) != 0)
        {
            int period = 2 * (icon.Count - 1);
            int phase = tick % period;
            offset = Math.Min(phase, period - phase);
        }
        int slot = icon.Slot + offset;
        var atlas = extra ? (_extraTiles??=WorldAtlas.Texture(_artwork+"/"+_fullBank.Atlas,false)) :
            _artwork switch { Artwork.Redrawn => _paintedTiles, Artwork.Classic2x => _classicTiles, _ => _tiles };
        int columns=extra ? _fullBank.Columns : 16;
        int frameSize = atlas.GetWidth() / columns;
        DrawTextureRectRegion(atlas, new Rect2(x * Tile, y * Tile, Tile, Tile),
            new Rect2((slot % columns) * frameSize, (slot / columns) * frameSize, frameSize, frameSize));
    }

    internal int WalkerFrame
    {
        get
        {
            int pose = _poses[Index(PlayerCell)];
            // The original sleeping frame includes the full bed. Both atlases
            // register furniture poses to their tile once the feet arrive.
            if (IsMoving && pose is >= 1 and <= 5) return Facing * 3 + _walkFrame;
            return pose switch
            {
                >= 1 and <= 4 => 12 + pose - 1,
                5 => 16,
                6 => -1, // Hidden by a native door or wall
                _ => Facing * 3 + _walkFrame,
            };
        }
    }

    void DrawWalker()
    {
        int frame = WalkerFrame;
        if (frame < 0) return;
        Vector2 topLeft = ((DisplayFeet - new Vector2(8, 32)) * Zoom).Round() / Zoom;
        var sheet = _artwork switch { Artwork.Redrawn => _paintedWalker, Artwork.Classic2x => _classicWalker, _ => _walker };
        int frameWidth = sheet.GetWidth() / 17;
        DrawTextureRectRegion(sheet, new Rect2(topLeft, new Vector2(16, 32)),
            new Rect2(frame * frameWidth, 0, frameWidth, sheet.GetHeight()));
    }
}
