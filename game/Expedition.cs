using System;
using System.Linq;
using Godot;
using static Interface;

public partial class Expedition : Control
{
    internal System.Collections.Generic.Dictionary<string,byte[]>? NativeFiles { get; set; }
    internal readonly Quest Journal = new();
    internal readonly House House = new();
    internal readonly Cellar Cellar = new();
    internal bool Below { get; private set; }
    internal bool InTown { get; private set; }
    private bool FirstPerson => InWorld ? _world!.Is3D : Below || InTown;
    private bool AtHouse => !Below && !InTown && !InWorld;
    internal int MapId => InWorld ? _world!.MapId : InTown ? 263 : Below ? 259 : 258;
    private const int RailWidth = 0;
    internal Spannenberg? Town { get; private set; }
    internal string Page { get; private set; } = "";
    private Artwork _artwork2D = Artwork.Redrawn;
    private Artwork _artwork3D = Artwork.Redrawn;
    private Artwork _artworkPortraits = Artwork.Redrawn;
    private Artwork _lastClassic2D = Artwork.Original;
    private Artwork _lastClassic3D = Artwork.Original;
    private Artwork _lastClassicPortraits = Artwork.Original;
    private Artwork ActiveArtwork => FirstPerson ? _artwork3D : _artwork2D;
    public bool RestoredArtwork => ActiveArtwork == Artwork.Redrawn;
    public bool Classic2x => ActiveArtwork == Artwork.Classic2x;
    internal Artwork Artwork2D => _artwork2D;
    internal Artwork Artwork3D => _artwork3D;
    internal Artwork ArtworkPortraits => _artworkPortraits;
    internal bool PortraitsRedrawn => _artworkPortraits == Artwork.Redrawn;
    internal bool PortraitsClassic2x => _artworkPortraits == Artwork.Classic2x;
    internal bool SceneryNew => _preferences?.SceneryNew ?? true;
    internal Artwork SceneryArtwork => SceneryNew ? Artwork.Redrawn : _lastClassic3D;
    private SubViewport _up = null!, _down = null!;
    private TextureRect _upImage = null!, _downImage = null!;
    private SubViewport? _townView;
    private TextureRect? _townImage;
    internal string LocationName { get; private set; }="";
    private Label _hint = null!;
    private StoneSurface _hintPanel = null!;
    private Panel _interactHint = null!;
    private Label _interactHintLabel = null!;
    private string GrandfatherPortrait => _artworkPortraits switch {
        Artwork.Redrawn => "res://art/house/redrawn_grandfather.png",
        Artwork.Classic2x => "res://art/classic2x/house/grandfather.png",
        _ => "res://art/house/grandfather.png",
    };
    private Control? _overlay;
    private Control? _veil;
    private ScrollContainer? _scroll;
    private Dialogue _dialogue = null!;
    private Action? _primary;
    private Func<bool>? _subEscape;
    private string _message = "";
    private string _shownHintText = "";
    private float _shownHintMaxWidth = -1f;
    private float _shownHintInteractEdge = float.NaN;
    private double _messageTime;
    private double _hintUpdate;
    private double _overloadNoticeCooldown;
    private double _autosaveElapsed;
    private double _autosaveRetryCooldown;
    private bool _autosaveDue;
    private int _fatigueStage;
    private double _fatigueTrackedSleep = -1;
    internal bool NoTired { get; set; }
    internal bool NoEncounters { get; set; }
    private bool _canInteract;
    private bool _keyboardReplay;
    private bool _awaitNeutral;
    private bool _freeMouseHold;
    private bool _freeMouseToggled;
    internal bool FreeMouseActive => _freeMouseHold || _freeMouseToggled;
    internal bool FreeMouseToggled => _freeMouseToggled;

    internal void SetFreeMouseToggled(bool free)
    {
        if (_freeMouseToggled == free && (free || !_freeMouseHold)) return;
        _freeMouseToggled = free;
        if (!free) _freeMouseHold = false;
        UpdatePointer();
        RefreshQuickMouseHint();
        Notify(free ? "Mouse cursor freed" : "Mouse look active");
    }

    public override void _Ready()
    {
        MouseFilter=MouseFilterEnum.Ignore;
        string? check = OS.GetCmdlineUserArgs().FirstOrDefault(s => s.StartsWith("--check="));
        // Keyboard replays compare fixed poses while the real desktop cursor can move.
        _keyboardReplay = check != null && check != "--check=mouse";
        Bind("move_up", Key.W, Key.Up);
        Bind("move_down", Key.S, Key.Down);
        Bind("move_left", Key.A, Key.Left);
        Bind("move_right", Key.D, Key.Right);
        Bind("turn_left", Key.Q);
        Bind("turn_right", Key.E);
        Bind("sprint", Key.Shift);
        Bind("interact", Key.Space);
        Bind("journal", Key.F7, Key.J);
        InitializePreferences();
        FirstPersonWalk.SprintToggled = false;
        _preferences.Bindings.SyncInputMap();
        _artwork2D = _preferences.Artwork2D;
        _artwork3D = _preferences.Artwork3D;
        _artworkPortraits = _preferences.ArtworkPortraits;
        if (_artwork2D != Artwork.Redrawn) _lastClassic2D = _artwork2D;
        if (_artwork3D != Artwork.Redrawn) _lastClassic3D = _artwork3D;
        if (_artworkPortraits != Artwork.Redrawn) _lastClassicPortraits = _artworkPortraits;
        (_up, _upImage) = WorldView(new Vector2I(960, 696), false);
        (_down, _downImage) = WorldView(new Vector2I(828, 600), true);
        GetWindow().SizeChanged += ResizeCellarView;
        ResizeCellarView();
        House.Journey = Journal;
        House.MouseWalk = PointerWalkDirection;
        House.CanWalk = CheckCanMove;
        _up.AddChild(House);
        _down.AddChild(Cellar);
        Cellar.SetViewSettings(_preferences.View);
        Cellar.SetArtwork(_artwork3D, SceneryArtwork);
        House.TalkRequested += TalkTo;
        House.Stepped += cell => { if (AtHouse && !TryStoryStep(258,cell)) TryExitAt(258,cell); };
        House.BedsideRequested += () =>
        {
            if (Journal.BedsideSeen || Journal.Events.CharacterHidden(258,0,false)) return;
            Journal.BedsideSeen = true; // map 258 event entry 3
            Journal.Events.SetEventBit((258-1)*64+2,true);
            ShowStoryPage("bedside","At the bedside",_dialogue.Bedside,WorldAtlas.Map(258).Events[2].EventImageIndex,ClosePage);
        };
        Cellar.ReturnRequested += Ascend;
        Cellar.RiddleRequested += Riddle;
        _dialogue = new Dialogue(Journal);
        _dialogue.MusicRequested+=song=>Sound.PlaySong(song==255 ? WorldAtlas.Find(MapId)?.Song??14 : song);
        BuildHeader();
        BuildInstruments();
        BuildMenuButton();
        BuildQuickActions();
        Theme = BuildCompactTooltipTheme();
        Journal.Events.Changed += RefreshStoryMaps;
        ApplyArtwork();
        SwitchView(false);
        GetWindow().FocusExited += OnWindowFocusLost;
        GetWindow().FocusEntered += OnWindowFocusGained;
    }

    private static Theme BuildCompactTooltipTheme()
    {
        var theme = new Theme();
        theme.SetFontSize("font_size", "TooltipLabel", 11);
        theme.SetColor("font_color", "TooltipLabel", Paper);
        theme.SetColor("font_shadow_color", "TooltipLabel", new Color(0f, 0f, 0f, 0.72f));
        theme.SetConstant("shadow_offset_x", "TooltipLabel", 1);
        theme.SetConstant("shadow_offset_y", "TooltipLabel", 1);

        var panel = new StyleBoxFlat
        {
            BgColor = new Color(0.055f, 0.062f, 0.075f, 0.92f),
            BorderColor = new Color(0.75f, 0.66f, 0.46f, 0.72f),
            ContentMarginLeft = 7,
            ContentMarginRight = 7,
            ContentMarginTop = 4,
            ContentMarginBottom = 4
        };
        panel.SetBorderWidthAll(1);
        panel.SetCornerRadiusAll(4);
        theme.SetStylebox("panel", "TooltipPanel", panel);
        return theme;
    }

    private void OnWindowFocusLost()
    {
        _followingPointer=false;
        _freeMouseHold=false;
        CloseRadialMenu(execute:false);
        SetPointer(false);
        ApplyFrameRateCap();
    }

    private void OnWindowFocusGained()
    {
        ExplorerPreferences.InvalidateDisplayRefreshRate();
        _preferences?.PacingGuard.NotifyTransition(1.0);
        UpdatePointer();
        ApplyFrameRateCap();
    }

    internal void ApplyFrameRateCap()
    {
        if (_preferences == null) return;
        var window = GetWindow();
        bool inMenu = Page != "" && Page != "combat";
        _preferences.ApplyFrameRate(menuContext: inMenu, unfocused: window != null && !window.HasFocus());
    }

    private void UpdateWorldViewportRendering()
    {
        if (_up == null || _down == null) return;
        bool pausedByStone = _stoneFullScreen;
        _up.RenderTargetUpdateMode = !pausedByStone && _upImage.Visible ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        _down.RenderTargetUpdateMode = !pausedByStone && _downImage.Visible ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        if (_townView != null && _townImage != null)
            _townView.RenderTargetUpdateMode = !pausedByStone && _townImage.Visible ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        if (_worldView != null && _worldImage != null)
            _worldView.RenderTargetUpdateMode = !pausedByStone && _worldImage.Visible ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
    }

    private bool LoadNativeJourney(string slotDirectory) => RestoreJourney(PortableSaves.Read(slotDirectory));

    internal void StartScenario(string? check)
    {
        if (OS.GetCmdlineUserArgs().Contains("--town")) ToggleTown();
        if (Checkpoint.RegPractice) LoadJourney(true);
#if !RELEASE_PACKAGE
        if (check == "--check=cellar")
            AddChild(GD.Load<GDScript>("res://CellarViewCheck.gd").New().As<Node>());
        else if (check != null) AddChild(new RouteCheck(this, check.Substring(8)));
#else
        _ = check;
#endif
    }

    private static void Bind(string action, params Key[] keys)
    {
        if (InputMap.HasAction(action)) return;
        InputMap.AddAction(action);
        foreach (var key in keys) InputMap.ActionAddEvent(action, new InputEventKey { Keycode = key });
    }

    private (SubViewport, TextureRect) WorldView(Vector2I size, bool is3D)
    {
        var viewport = new SubViewport { Size = size, Disable3D = !is3D, OwnWorld3D = is3D,
            PositionalShadowAtlasSize = is3D ? 4096 : 0, PositionalShadowAtlas16Bits = true,
            CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Nearest };
        AddChild(viewport);
        if (is3D) ConfigureView(viewport);
        var picture = Put(this, new TextureRect { Texture = viewport.GetTexture(),
            TextureFilter = TextureFilterEnum.Nearest, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            MouseFilter = MouseFilterEnum.Ignore }, 0,0,960,600);
        picture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MoveChild(picture,0);
        return (viewport, picture);
    }

    private void ResizeCellarView()
    {
        ExplorerPreferences.InvalidateDisplayRefreshRate();
        var window = GetWindow();
        var visible = window.GetVisibleRect().Size;
        var scaleVec = window.GetStretchTransform().Scale;
        float scale = Math.Max(0.01f, scaleVec.X);
        var size = new Vector2I(
            Math.Max(2, Mathf.RoundToInt(visible.X * scaleVec.X)),
            Math.Max(2, Mathf.RoundToInt(visible.Y * scaleVec.Y)));
        if (_down.Size != size) _down.Size = size;
        if (_townView != null && _townView.Size != size) _townView.Size = size;
        if (_worldView != null && _worldView.Size != size) _worldView.Size = size;
        // Keep at least the published twenty columns overhead. Scale both axes equally.
        var houseSize = new Vector2I(Math.Max(960, Mathf.RoundToInt(size.X / scale)),
            Math.Max(2, Mathf.RoundToInt(Math.Max(960, size.X / scale) * size.Y / size.X)));
        if (_up.Size != houseSize) _up.Size = houseSize;
        float visibleX = Math.Max(1f, visible.X);
        House.SetLeftGutter(PartyOverlayMargin * houseSize.X / visibleX);
        _world?.SetLeftGutter(PartyOverlayMargin * size.X / visibleX);
    }

    private void BuildHeader()
    {
        // Flush-left subtle smoked translucent backdrop wrapping ONLY the active party portrait cards
        // (status icons sit outside in _partyStatuses, completely free-floating).
        _partyBackdrop = new Panel { Name = "PartyBackdrop", MouseFilter = MouseFilterEnum.Ignore };
        var backStyle = new StyleBoxFlat {
            BgColor = new Color(0.035f, 0.040f, 0.048f, 0.50f),
            BorderColor = new Color(0.68f, 0.61f, 0.45f, 0.24f),
            BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1, BorderWidthLeft = 0,
            CornerRadiusTopRight = 6, CornerRadiusBottomRight = 6
        };
        _partyBackdrop.AddThemeStyleboxOverride("panel", backStyle);
        AddChild(_partyBackdrop);

        _partyRail = new Control { Name = "PartyRail", MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_partyRail);

        _partyStatuses = new Control { Name = "PartyStatuses", MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_partyStatuses);

        Journal.Vitals.Changed += RefreshParty;
        Journal.Inventory.EquipmentMoved += RefreshParty;
        Journal.Inventory.CoinsExchanged += RefreshParty;
        RefreshParty();

        _hintPanel = StoneUi.Panel(this, PartyOverlayMargin + 18, 0, 295, 34, inset: false, brass: true);
        _hintPanel.Name = "NotificationToast";
        _hintPanel.MouseFilter = MouseFilterEnum.Ignore;
        _hintPanel.Modulate = new Color(1f, 1f, 1f, 0.94f);
        _hintPanel.AnchorTop = 1; _hintPanel.AnchorBottom = 1;
        _hintPanel.OffsetTop = -48; _hintPanel.OffsetBottom = -14;
        _hint = Text(_hintPanel, "", 12, 0, 271, 34, 13, StoneUi.Ivory);
        _hint.AddThemeColorOverride("font_shadow_color", new Color("#151610"));
        _hint.AddThemeConstantOverride("shadow_offset_x", 1);
        _hint.AddThemeConstantOverride("shadow_offset_y", 1);
        _hintPanel.Hide();

        _interactHint = Panel(this, 0, 0, 58, 24, new Color(.06f, .065f, .06f, .46f), new Color(.75f, .69f, .54f, .30f));
        _interactHint.Name = "InteractionHint";
        _interactHint.MouseFilter = MouseFilterEnum.Ignore;
        _interactHint.AnchorLeft = _interactHint.AnchorRight = .5f;
        _interactHint.AnchorTop = _interactHint.AnchorBottom = 1;
        _interactHint.OffsetLeft = -29; _interactHint.OffsetRight = 29;
        _interactHint.OffsetTop = -39; _interactHint.OffsetBottom = -15;
        _interactHintLabel = Text(_interactHint, "Space", 0, 0, 58, 24, 13, Paper);
        _interactHintLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _interactHint.Hide();
        _preferences.Bindings.Changed += RefreshInteractHint;
        GamepadController.ModeChanged += OnGamepadModeChanged;
        RefreshInteractHint();
    }

    private void OnGamepadModeChanged(bool _)
    {
        RefreshInteractHint();
        RefreshQuickMouseHint();
    }

    private void RefreshInteractHint()
    {
        if (_interactHint == null || _interactHintLabel == null || !GodotObject.IsInstanceValid(_interactHint)) return;
        string lbl = GamepadController.GamepadModeActive
            ? "A"
            : _preferences.Bindings.PrimaryLabel(BindAction.Interact);
        if (lbl == "SPACE") lbl = GameText.T("Space");
        _interactHintLabel.Text = lbl;
        int w = Math.Clamp(lbl.Length * 9 + 18, 58, 120);
        _interactHint.Size = new Vector2(w, 24);
        _interactHint.OffsetLeft = -w / 2f;
        _interactHint.OffsetRight = w / 2f;
        _interactHintLabel.Size = new Vector2(w, 24);
    }

    private void ApplyArtwork()
    {
        if (_artwork2D != Artwork.Redrawn) _lastClassic2D = _artwork2D;
        if (_artwork3D != Artwork.Redrawn) _lastClassic3D = _artwork3D;
        if (_artworkPortraits != Artwork.Redrawn) _lastClassicPortraits = _artworkPortraits;
        var scenery = SceneryArtwork;
        House.SetArtwork(_artwork2D);
        Cellar.SetArtwork(_artwork3D, scenery);
        Town?.SetArtwork(_artwork3D, scenery);
        _world?.SetArtwork(_artwork2D, _artwork3D, scenery);
        if (!InWorld && _localEnemies != null)
            _localEnemies.ShowActors(Journal.Events.Apply(WorldAtlas.Map(MapId)), _patrols, scenery, Journal.Party.Elapsed);
        UpdateWorldLight();
        RefreshParty();
    }

    private void SaveArtworkPreferences(bool fromHotkey)
    {
        _preferences.Artwork2D = _artwork2D;
        _preferences.Artwork3D = _artwork3D;
        _preferences.ArtworkPortraits = _artworkPortraits;
        if (!fromHotkey || !ExplorerPreferences.IsAutomatedCheck) _preferences.Save();
    }

    internal void SetArtwork2D(Artwork artwork)
    {
        _artwork2D = artwork;
        SaveArtworkPreferences(fromHotkey: false);
        ApplyArtwork();
    }

    internal void SetArtwork3D(Artwork artwork)
    {
        _artwork3D = artwork;
        SaveArtworkPreferences(fromHotkey: false);
        ApplyArtwork();
    }

    internal void SetArtworkPortraits(Artwork artwork)
    {
        _artworkPortraits = artwork;
        SaveArtworkPreferences(fromHotkey: false);
        ApplyArtwork();
    }

    internal void SetSceneryNew(bool newScenery, bool fromHotkey = false)
    {
        _preferences.SceneryNew = newScenery;
        if (!fromHotkey || !ExplorerPreferences.IsAutomatedCheck) _preferences.Save();
        var scenery = SceneryArtwork;
        Cellar.SetScenery(scenery);
        Town?.SetScenery(scenery);
        _world?.SetScenery(scenery);
        if (!InWorld && _localEnemies != null)
            _localEnemies.ShowActors(Journal.Events.Apply(WorldAtlas.Map(MapId)), _patrols, scenery, Journal.Party.Elapsed);
        UpdateHint();
    }

    private void ToggleArtwork() => ToggleArtwork(false);

    private void ToggleArtwork(bool allowInPage)
    {
        if (!allowInPage && Page != "") return;
        bool lock2 = _preferences.LockArtwork2D;
        bool lock3 = _preferences.LockArtwork3D;
        bool lockP = _preferences.LockArtworkPortraits;
        if (lock2 && lock3 && lockP)
        {
            Notify("2D, 3D, and portrait artwork are locked");
            return;
        }
        bool goClassic = !lock2 && !lock3 ? RestoredArtwork
            : !lock2 ? _artwork2D == Artwork.Redrawn
            : !lock3 ? _artwork3D == Artwork.Redrawn
            : _artworkPortraits == Artwork.Redrawn;
        bool changed3D = false;
        if (!lock2) _artwork2D = goClassic ? _lastClassic2D : Artwork.Redrawn;
        if (!lock3)
        {
            _artwork3D = goClassic ? _lastClassic3D : Artwork.Redrawn;
            changed3D = true;
        }
        if (!lockP) _artworkPortraits = goClassic ? _lastClassicPortraits : Artwork.Redrawn;
        if (changed3D && !_preferences.LockScenery)
            _preferences.SceneryNew = _artwork3D == Artwork.Redrawn;
        SaveArtworkPreferences(fromHotkey: !allowInPage);
        ApplyArtwork();
    }

    private void ToggleClassicPixels(bool allowInPage = false)
    {
        if (!allowInPage && Page != "") return;
        bool lock2 = _preferences.LockArtwork2D;
        bool lock3 = _preferences.LockArtwork3D;
        bool lockP = _preferences.LockArtworkPortraits;
        if (lock2 && lock3 && lockP)
        {
            Notify("2D, 3D, and portrait artwork are locked");
            return;
        }
        var next = !lock2 && !lock3 ? (Classic2x ? Artwork.Original : Artwork.Classic2x)
            : !lock2 ? (_artwork2D == Artwork.Classic2x ? Artwork.Original : Artwork.Classic2x)
            : !lock3 ? (_artwork3D == Artwork.Classic2x ? Artwork.Original : Artwork.Classic2x)
            : (_artworkPortraits == Artwork.Classic2x ? Artwork.Original : Artwork.Classic2x);
        if (!lock2) _artwork2D = next;
        if (!lock3)
        {
            _artwork3D = next;
            if (!_preferences.LockScenery) _preferences.SceneryNew = false;
        }
        if (!lockP) _artworkPortraits = next;
        SaveArtworkPreferences(fromHotkey: !allowInPage);
        ApplyArtwork();
    }

    internal Spannenberg LoadTown()
    {
        if (Town != null) return Town;
        (_townView, _townImage) = WorldView(_down.Size, true);
        _townView.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        _townImage.Visible = false;
        Town = new Spannenberg();
        _townView.AddChild(Town);
        Town.SetViewSettings(_preferences.View);
        Town.RefreshEvents(Journal.Events);
        Town.NoClip = _noClip;
        Town.SetArtwork(_artwork3D, SceneryArtwork);
        return Town;
    }

    internal void ToggleTown()
    {
        if (Page != "") return;
        if (InWorld) { TownFromWorld = true; SwitchView(false,true); return; }
        if (InTown && TownFromWorld) { TownFromWorld = false; SwitchView(false,false,true); return; }
        SwitchView(Below,!InTown);
    }

    private void ToggleProps()
    {
        if (Page != "" || !FirstPerson) return;
        if (_preferences.LockScenery)
        {
            Notify("Scenery mode is locked");
            return;
        }
        bool next = !_preferences.SceneryNew;
        SetSceneryNew(next, fromHotkey: true);
        Notify(next ? "Scenery: New" : "Scenery: Classic");
    }

    internal void VisitNextView()
    {
        if (InTown && Page == "") Notify(Town!.NextView());
    }

    private void SwitchView(bool cellar, bool town = false, bool world = false,bool reveal=true)
    {
        bool wasRestored = RestoredArtwork;
        _followingPointer=false;
        _preferences?.PacingGuard.NotifyTransition(1.5);
        if (town) LoadTown();
        InTown = town;
        Below = cellar;
        InWorld = world;
        _hintUpdate = 0;
        UpdatePointer();
        _messageTime = 0;
        // A held strafe upstairs must not move the newly landed first-person camera.
        _awaitNeutral = MovingKeyHeld();
        _upImage.Visible = AtHouse;
        _downImage.Visible = cellar && !town;
        if (_townImage != null) _townImage.Visible = town;
        if (_worldImage != null) _worldImage.Visible = world;
        UpdateWorldViewportRendering();
        if (RestoredArtwork != wasRestored) RefreshParty();
        House.InputEnabled = AtHouse && Page == "" && !_awaitNeutral;
        VisitEncounters();
        UpdateWorldLight();
        LocationName = world ? Items.Title(_world!.PlaceName) : CampaignEdition.German ? Items.Title(WorldAtlas.Map(MapId).Name) :
            town ? "Spannenberg" : cellar ? "Grandfather’s Cellar" : "Grandfather’s House";
        ObserveExploration(MapId,(Vector2I)CurrentFeet.Floor(),reveal);
        GetWindow().Title = "Ambermoon · " + LocationName;
        UpdateHint();
        RefreshQuickMouseHint();
    }

    internal void UpdateWorldLight()
    {
        var state=JourneyLight.Read(Journal,SelectedMemberId);
        if(InWorld) _world!.Light(state);
        else if(InTown) Town!.Light(state);
        else if(Below) Cellar.Light(state,Journal.Party.Elapsed);
        else House.Light(state);
    }

    private void Ascend()
    {
        if (!Below || Page != "") return;
        TryStoryStep(259,Cellar.StairCell);
    }

    private void UpdatePointer() => SetPointer(FirstPerson && Page == "" && !_radialOpen && !FreeMouseActive && !_keyboardReplay && GetWindow().HasFocus());

    private static void SetPointer(bool capture)
    {
        var mode = capture ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
        if (Input.MouseMode != mode) Input.MouseMode = mode;
    }

    public override void _Process(double delta)
    {
        _preferences.SampleFramePacing(GetWindow(), menuContext: Page != "" && Page != "combat");
        if(Page=="context" && (MovingKeyHeld() || Input.GetAxis("turn_left","turn_right")!=0)) ClosePage();
        double oldClock=Journal.Party.Elapsed;
        if (Page=="") Journal.Party.Elapsed+=delta*(CampaignEdition.Advanced ? 0.7 : 1.0);
        int elapsedSlots=(int)(Math.Floor(Journal.Party.Elapsed/8)-Math.Floor(oldClock/8));
        if(elapsedSlots>0) _swimMoveTicks=0;
        bool wasSwimming=Swimming;
        _chargedSwimArrival=false;
        _overloadNoticeCooldown=Math.Max(0,_overloadNoticeCooldown-delta);
        if (_awaitNeutral && !MovingKeyHeld())
        {
            _awaitNeutral = false;
            House.InputEnabled = AtHouse && Page == "" && !_radialOpen;
        }
        else if (AtHouse)
        {
            House.InputEnabled = Page == "" && !_radialOpen && !_awaitNeutral;
        }
        if (!AtHouse && Page == "" && !_radialOpen && !_awaitNeutral && !Input.IsKeyPressed(Key.Ctrl))
        {
            // Cellar.Step sweeps the static map in short substeps. Sample the controls
            // once per displayed frame so turns and strides also track 120 Hz displays.
            var walk = Input.GetVector("move_left","move_right","move_down","move_up");
            var padWalk = GamepadController.MoveVector();
            if (padWalk.LengthSquared() > 0.0001f)
            {
                walk += padWalk;
                if (walk.Length() > 1f) walk = walk.Normalized();
            }
            if(InWorld && !_world!.Is3D && walk.IsZeroApprox() && _followingPointer)
            {
                var direction=PointerWalkDirection();
                walk=new Vector2(direction.X,-direction.Y);
            }
            if(!walk.IsZeroApprox() && !CheckCanMove()) walk=Vector2.Zero;
            int originMap=MapId;
            Vector2 origin=CurrentFeet;
            float turn = Input.GetAxis("turn_left","turn_right");
            if (InWorld) _world!.Step(walk,turn,delta);
            else
            {
                int map=MapId;
                var before=(Vector2I)CurrentFeet.Floor();
                if (InTown) Town!.Step(walk,turn,delta); else Cellar.Step(walk,turn,delta);
                var now=(Vector2I)CurrentFeet.Floor();
                if (MapId==map && before!=now)
                {
                    ObserveExploration(map,now);
                    if (!TryStoryStep(map,now)) TryExitAt(map,now);
                }
            }
            if (MapId==originMap && Page=="") WalkIntoStore(origin,walk);
        }
        if(wasSwimming && Page=="") DamageSwimmers(elapsedSlots-(_chargedSwimArrival ? 1 : 0));
        if (Page=="") UpdateFatigue();
        if (Page=="" && !_awaitNeutral) AdvanceEncounters(delta);
        TickAutosave(delta);
        _messageTime -= delta;
        _hintUpdate -= delta;
        AdvanceStorySequence(delta);
        TryShowPendingLevelUps();
        if (_freeMouseHold && !_keyboardReplay && !_preferences.Bindings.IsHeld(BindAction.FreeMouseHold))
        {
            _freeMouseHold = false;
            UpdatePointer();
            RefreshQuickMouseHint();
        }
        UpdateHint();
        UpdateQuickMenu(delta);
        UpdateInstruments();
        if (!_stoneFullScreen) UpdateWorldLight();
        UpdateAudio(MapId,InWorld ? _world!.Feet : InTown ? Town!.Feet : Below ? Cellar.Feet : House.DisplayFeet / 16);
    }

    private static bool MovingKeyHeld() => Input.IsActionPressed("move_left") || Input.IsActionPressed("move_right")
        || Input.IsActionPressed("move_up") || Input.IsActionPressed("move_down") || GamepadController.IsMoveHeld();

    internal ExplorerPreferences ActivePreferences => _preferences;
    internal bool IsStorySequence => Page == StorySequencePage;
    internal bool InPartyMenu => _inPartyMenu;
    internal bool InFirstPerson => FirstPerson;
    internal bool In2DOverworld => InWorld && _world is { Is3D: false };
    internal bool CanExploreWithGamepad => Page == "" && !CombatActive && !_radialOpen && !KeybindCapture.Active;
    internal bool IsPortraitRailPage => Page is "inventory" or "character-sheet" or "camp" or "trader" or "chest" or "battle-loot" or "combat";
    internal bool SubModalActive => _subEscape != null || (_quitConfirmModal != null && GodotObject.IsInstanceValid(_quitConfirmModal));
    internal void RefreshPointerMode() => UpdatePointer();
    internal void GamepadInteract() => Interact();
    internal void GamepadCloseContext() { if (Page == "context") ClosePage(); }
    internal void GamepadOpenInventory() { if (Page == "") OpenInventory(); else if (Page == "inventory") ClosePage(); }
    internal void GamepadOpenAutomap() { if (Page == "") OpenAutomap(); else if (Page == "automap") ClosePage(); }
    internal void GamepadOpenMenu() { if (Page == "") OpenExplorationMenu(); }
    internal void GamepadToggleJournal() => ToggleJournal();
    internal void GamepadToggleSprint()
    {
        FirstPersonWalk.SprintToggled = !FirstPersonWalk.SprintToggled;
        Notify(FirstPersonWalk.SprintToggled ? "Sprint on" : "Sprint off");
    }
    internal bool GamepadStepMenuTab(int dir) => StepMenuTab(dir);
    internal void ApplyGamepadLook(float yawRadians, float pitchRadians)
    {
        if (!FirstPerson || Page != "" || _radialOpen) return;
        if (InWorld) _world!.Look(yawRadians, pitchRadians);
        else if (InTown) Town!.Look(yawRadians, pitchRadians);
        else Cellar.Look(yawRadians, pitchRadians);
    }
    internal void ApplyGamepadZoom2D(float delta)
    {
        if (InWorld && _world is { Is3D: false } && Page == "" && !_radialOpen)
            _world.Zoom2D(delta);
    }
    internal bool GamepadCycleParty(int dir)
    {
        var members = Journal.Party.Members;
        if (members.Count <= 1) return false;
        int currentId = Page == "combat" && _fighter != null
            ? _fighter.Id
            : (_railActiveOverride ?? SelectedMemberId);
        int curIdx = -1;
        for (int i = 0; i < members.Count; i++)
            if (members[i] == currentId) { curIdx = i; break; }
        if (curIdx < 0) curIdx = 0;
        for (int step = 1; step <= members.Count; step++)
        {
            int nextIdx = (curIdx + dir * step % members.Count + members.Count) % members.Count;
            int nextId = members[nextIdx];
            if (Page == "combat" && ActiveBattle?.Units.FirstOrDefault(u => !u.Enemy && u.Id == nextId) is not { Alive: true })
                continue;
            return TrySelectPartySlot(nextIdx);
        }
        return false;
    }


    private void UpdateHint()
    {
        if (Page!="" || !_preferences.InteractionHints)
        {
            _hintUpdate=0;
            _canInteract=false;
        }
        else if (_hintUpdate <= 0)
        {
            _hintUpdate=.10;
            _canInteract=FacingInteraction()!=null;
        }
        _interactHint.Visible=_canInteract;
        bool showHint = Page == "" && _messageTime > 0 && _message.Length != 0;
        if (_hintPanel.Visible != showHint) _hintPanel.Visible = showHint;
        if (showHint)
        {
            const float left = PartyOverlayMargin + 18f;
            bool quickShown = _quickBar != null && _quickBar.Visible;
            float rightLimit = quickShown ? Size.X + _quickBar!.OffsetLeft - 12f : Size.X - 18f;
            float maxWidth = Math.Max(140f, rightLimit - left);
            float interactEdge = _interactHint.Visible ? Size.X * 0.5f + _interactHint.OffsetLeft : -1f;
            if (_shownHintText != _message || !Mathf.IsEqualApprox(_shownHintMaxWidth, maxWidth) ||
                float.IsNaN(_shownHintInteractEdge) || !Mathf.IsEqualApprox(_shownHintInteractEdge, interactEdge))
            {
                _shownHintText = _message;
                _shownHintMaxWidth = maxWidth;
                _shownHintInteractEdge = interactEdge;
                float textW = _hint.GetThemeDefaultFont().GetStringSize(_message, HorizontalAlignment.Left, -1, 13).X;
                float idealW = textW + 24f;
                float width = Mathf.Clamp(idealW, 110f, maxWidth);
                bool wraps = idealW > maxWidth;
                int lines = wraps ? Math.Clamp((int)MathF.Ceiling(textW / Math.Max(60f, width - 24f)), 2, 3) : 1;
                float height = lines == 1 ? 34f : lines == 2 ? 48f : 64f;
                float bottomOffset = interactEdge >= 0f && left + width > interactEdge - 10f ? -46f : -14f;
                _hint.AutowrapMode = wraps ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
                _hint.Text = _message;
                _hintPanel.OffsetLeft = left;
                _hintPanel.OffsetRight = left + width;
                _hintPanel.OffsetTop = bottomOffset - height;
                _hintPanel.OffsetBottom = bottomOffset;
                _hint.Position = new Vector2(12f, 0f);
                _hint.Size = new Vector2(width - 24f, height);
                _hintPanel.QueueRedraw();
            }
        }
    }

    internal string? OverloadedMember()
    {
        if (_noClip || BattleGodMode) return null;
        foreach (int id in Journal.Party.Members)
            if (Journal.Vitals.CarriedWeightOf(id) > Journal.Vitals.WeightLimitOf(id))
                return Journal.Party.Describe(id).Title;
        return null;
    }

    internal bool CheckCanMove()
    {
        if (OverloadedMember() is not {} heavy) return true;
        if (_overloadNoticeCooldown <= 0)
        {
            _overloadNoticeCooldown = 2.5;
            Notify(GameText.F($"{heavy} is carrying too much!"));
        }
        return false;
    }

    internal double HoursAwake()
    {
        var party=Journal.Party;
        double startOffset = party.LastSleep == 0 ? EncounterRecords.Data.Awake : 0;
        return Math.Max(0, (party.Elapsed - party.LastSleep) / 96.0 + startOffset);
    }

    internal void ResetFatigueTracking()
    {
        _fatigueTrackedSleep = Journal.Party.LastSleep;
        double h = HoursAwake();
        _fatigueStage = h < 24.0 ? 0 : h < 32.0 ? 1 : 2 + (int)((h - 32.0) / 8.0);
    }

    internal void ResetFatigueToFresh()
    {
        Journal.Party.LastSleep = Journal.Party.Elapsed;
        _fatigueTrackedSleep = Journal.Party.LastSleep;
        _fatigueStage = 0;
    }

    internal void UpdateFatigue()
    {
        if (NoTired)
        {
            ResetFatigueToFresh();
            return;
        }
        if (BattleGodMode) return;
        if (!Mathf.IsEqualApprox((float)_fatigueTrackedSleep, (float)Journal.Party.LastSleep))
            ResetFatigueTracking();
        double h = HoursAwake();
        int stage = h < 24.0 ? 0 : h < 32.0 ? 1 : 2 + (int)((h - 32.0) / 8.0);
        if (stage <= _fatigueStage) return;
        _fatigueStage = stage;
        if (stage == 1)
        {
            Notify("You are getting tired. You should rest soon.");
            return;
        }
        bool any = false;
        foreach (int id in Journal.Party.Members)
            if (Journal.Vitals.ApplyExhaustion(id)) any = true;
        if (any || stage >= 2)
        {
            Notify("The party is exhausted and needs rest.");
            RefreshParty();
        }
    }

    internal void ResetAutosaveTimer()
    {
        _autosaveElapsed = 0;
        _autosaveRetryCooldown = 0;
        _autosaveDue = false;
    }

    internal bool CanAutoSaveNow() =>
        Page == "" && !CombatActive && !_radialOpen && !_awaitNeutral && !Swimming && IsPartyAlive();

    internal bool TickAutosave(double delta)
    {
        int minutes = _preferences?.AutosaveMinutes ?? 0;
        if (minutes <= 0)
        {
            ResetAutosaveTimer();
            return false;
        }
        if (Page == "game-over" || !IsPartyAlive()) return false;
        if (delta > 0)
        {
            if (_autosaveRetryCooldown > 0) _autosaveRetryCooldown = Math.Max(0, _autosaveRetryCooldown - delta);
            if (!_autosaveDue)
            {
                _autosaveElapsed += delta;
                if (_autosaveElapsed >= minutes * 60.0) _autosaveDue = true;
            }
        }
        if (!_autosaveDue || _autosaveRetryCooldown > 0 || !CanAutoSaveNow()) return false;
        try
        {
            AutoSaveNative();
            ResetAutosaveTimer();
            Notify("Autosaved.");
            return true;
        }
        catch (InvalidOperationException)
        {
            // Unsafe ground / doorway: keep deferred and retry cleanly once the player moves to open ground.
            _autosaveRetryCooldown = 2.0;
            return false;
        }
        catch (Exception e)
        {
            _autosaveRetryCooldown = 10.0;
            GD.PushWarning("Autosave failed: " + e.Message);
            return false;
        }
    }

    private void Notify(string message)
    {
        _message = GameText.T(message);
        _messageTime = 3;
        if(Page=="explore-menu" && _menuStatus!=null && GodotObject.IsInstanceValid(_menuStatus)) _menuStatus.Text=_message;
    }

    public override void _Input(InputEvent input)
    {
        if (KeybindCapture.Handle(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (Page==StorySequencePage)
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (HandleQuickActionInput(input)) { GetViewport().SetInputAsHandled(); return; }
        if(ExplorationPointerInput(input,false)) { GetViewport().SetInputAsHandled(); return; }
        if (input is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Right} && CancelBlink())
        {
            GetViewport().SetInputAsHandled(); return;
        }
        if (FirstPerson && Page == "" && !_radialOpen && Input.MouseMode == Input.MouseModeEnum.Captured && input is InputEventMouseMotion motion)
        {
            var look = LookMotion(motion);
            if (InWorld) _world!.Look(look.X,look.Y);
            else if (InTown) Town!.Look(look.X,look.Y);
            else Cellar.Look(look.X,look.Y);
        }
        // Remappable exploration bindings (supports both keyboard keys & mouse thumb buttons)
        var binds = _preferences.Bindings;
        bool typingInField = GetViewport().GuiGetFocusOwner() is LineEdit;
        bool subModalActive = _subEscape != null || (_quitConfirmModal != null && GodotObject.IsInstanceValid(_quitConfirmModal));
        static bool HasModifierConflict(InputEvent ev) =>
            ev is InputEventKey k && ((k.CtrlPressed && k.Keycode != Key.Ctrl) || (k.AltPressed && k.Keycode != Key.Alt));
        bool noModConflict = !HasModifierConflict(input);
        if (!typingInField && !subModalActive && noModConflict && binds.MatchesPress(BindAction.QuickLoad, input) && (CombatActive || _inPartyMenu || Page is "" or "options" or "level-up" or "combat-defeat" or "game-over" or "campaign-ending" or "campaign-complete" or "drowned"))
        {
            if (Page == "game-over") GameOverQuickLoad();
            else LoadJourney();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!typingInField && !subModalActive && noModConflict && binds.MatchesPress(BindAction.Inventory, input) && (Page is "" or "inventory" || Page == "combat" && CanCommand && !_spellList))
        {
            if (Page == "combat") { StopAutoBattle(); OpenMemberInventory(_fighter?.Id ?? SelectedMemberId); }
            else if (Page == "") OpenInventory();
            else ClosePage();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!typingInField && !subModalActive &&
            input is InputEventKey { Pressed: true, Echo: false, AltPressed: true, CtrlPressed: false } altKey &&
            altKey.Keycode is >= Key.Key1 and <= Key.Key6 &&
            (Page is "" or "inventory" or "character-sheet" or "explore-menu" ||
             Page == "combat" && CanCommand && !_spellList))
        {
            int idx = (int)(altKey.Keycode - Key.Key1);
            if (idx < Journal.Party.Members.Count)
            {
                int memberId = Journal.Party.Members[idx];
                if (Page == "inventory" && SelectedMemberId == memberId)
                {
                    ClosePage();
                }
                else if (!CombatActive || ActiveBattle?.Units.FirstOrDefault(u => !u.Enemy && u.Id == memberId) is { Alive: true })
                {
                    if (Page == "combat") StopAutoBattle();
                    OpenMemberInventory(memberId);
                }
            }
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!typingInField && !subModalActive && noModConflict && binds.MatchesPress(BindAction.Rest, input) && Page == "")
        { OpenCamp(); GetViewport().SetInputAsHandled(); return; }
        if (!typingInField && !subModalActive && noModConflict && binds.MatchesPress(BindAction.Wait, input) && Page == "")
        { OpenWait(); GetViewport().SetInputAsHandled(); return; }
        if (!typingInField && !subModalActive && noModConflict && binds.MatchesPress(BindAction.Transport, input) && Page == "" && InWorld && CampaignTransport.Uses(MapId))
        { Notify(_world!.QuickToggleTransport()); GetViewport().SetInputAsHandled(); return; }
        if (!typingInField && !subModalActive && noModConflict && binds.MatchesPress(BindAction.Party, input) && Page is "" or "party")
        { if (Page == "") OpenParty(); else ClosePage(); GetViewport().SetInputAsHandled(); return; }
        if (!typingInField && !subModalActive && binds.MatchesPress(BindAction.Automap, input) &&
            !(input is InputEventKey { AltPressed: true } amk && amk.Keycode != Key.Alt))
        {
            bool ctrl = input is InputEventKey { CtrlPressed: true };
            if (ctrl && _preferences.EffectiveDevTools && Page is "" or "atlas" or "automap") { if (Page == "atlas") ClosePage(); else OpenAtlas(); GetViewport().SetInputAsHandled(); return; }
            if (!ctrl && Page is "" or "automap") { if (Page == "automap") ClosePage(); else OpenAutomap(); GetViewport().SetInputAsHandled(); return; }
        }
        if (!typingInField && !subModalActive && noModConflict && binds.MatchesPress(BindAction.TravelPoints, input) && FirstPerson && Page is "" or "travel-points")
        { if (Page == "") OpenTravelPoints(); else ClosePage(); GetViewport().SetInputAsHandled(); return; }
        if (!typingInField && !subModalActive && noModConflict && binds.MatchesPress(BindAction.Journal, input) && (Page == "" || Page == "journal"))
        { ToggleJournal(); GetViewport().SetInputAsHandled(); return; }
        if (!typingInField && !subModalActive && noModConflict && binds.MatchesPress(BindAction.SprintToggle, input) && Page == "")
        {
            FirstPersonWalk.SprintToggled = !FirstPersonWalk.SprintToggled;
            Notify(FirstPersonWalk.SprintToggled ? "Sprint on" : "Sprint off");
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!typingInField && !subModalActive && noModConflict && binds.MatchesPress(BindAction.Interact, input) && Page == "")
        { Interact(); GetViewport().SetInputAsHandled(); return; }
        if (!typingInField && !subModalActive && noModConflict && binds.MatchesPress(BindAction.AutoBattle, input) && Page == "combat" && ActiveBattle != null)
        { ToggleAutoBattle(); GetViewport().SetInputAsHandled(); return; }
        if (!typingInField && !subModalActive && noModConflict && binds.MatchesPress(BindAction.ToggleArtwork, input) && (Page == "" || Page == "combat"))
        {
            ToggleArtwork(allowInPage: Page == "combat");
            if (Page == "combat") DrawCombat();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!typingInField && !subModalActive && noModConflict && binds.MatchesPress(BindAction.ToggleScenery, input) && FirstPerson && Page == "")
        { ToggleProps(); GetViewport().SetInputAsHandled(); return; }

        if (ExplorerPreferences.ControllerInputEnabled && input is InputEventJoypadButton { Pressed: true } joy &&
            _inPartyMenu && Page != "" && !subModalActive &&
            GetViewport().GuiGetFocusOwner() is not LineEdit)
        {
            if (joy.ButtonIndex == JoyButton.LeftShoulder && StepMenuTab(-1)) { GetViewport().SetInputAsHandled(); return; }
            if (joy.ButtonIndex == JoyButton.RightShoulder && StepMenuTab(1)) { GetViewport().SetInputAsHandled(); return; }
        }
        if (input is not InputEventKey { Pressed: true, Echo: false } key) return;
        // Text input owns printable keys and Enter. Escape and F12 still work in every modal.
        if (GetViewport().GuiGetFocusOwner() is LineEdit && key.Keycode is not (Key.Escape or Key.F9 or Key.F10 or Key.F11 or Key.F12)) return;
        bool noMods = !key.CtrlPressed && !key.AltPressed;
        if (_inPartyMenu && Page != "" && !subModalActive && noMods &&
            key.Keycode is Key.Q or Key.E && StepMenuTab(key.Keycode == Key.Q ? -1 : 1))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (Page.Length != 0 && key.Keycode is (Key.Enter or Key.Space) && GetViewport().GuiGetFocusOwner() is (ItemList or BaseButton)) return;
        if (Page=="combat" && !subModalActive && noMods && key.Keycode is not (Key.F9 or Key.F10 or Key.F11 or Key.F12 or Key.Escape) && CombatKey(key.Keycode))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        // Top-row 1–6 (without modifiers) select the corresponding party member portrait
        // during exploration and portrait-rail views (unless explicitly bound to another action).
        if (!typingInField && !subModalActive && noMods && !key.ShiftPressed &&
            key.Keycode is >= Key.Key1 and <= Key.Key6 &&
            !binds.IsExplicitlyBound(InputBinding.OfKey(key.Keycode)) &&
            TrySelectPartySlot((int)(key.Keycode - Key.Key1)))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (key.CtrlPressed && !key.AltPressed && key.Keycode == Key.S && Page == "")
        {
            try { Checkpoint.Save(this); Notify("Journey saved"); }
            catch (InvalidOperationException e) { Notify(e.Message); }
            catch (Exception e) { Notify("Could not save this journey"); GD.PushWarning(e.Message); }
            GetViewport().SetInputAsHandled();
            return;
        }
        switch (key.Keycode)
        {
            case Key.F12 when noMods: _ = SaveScreenshot(); break;
            case Key.Space when noMods && !subModalActive:
                if (Page != "") _primary?.Invoke();
                else return;
                break;
            case Key.Enter when noMods && !subModalActive:
                if (Page != "") _primary?.Invoke(); else Interact();
                break;
            case Key.Escape when noMods:
                if(_subEscape?.Invoke()==true) break;
                if(Page=="save-exchange") { LeaveSaveExchange(); break; }
                if(HandleFieldMagicBack()) break;
                if(HandleCombatEscape()) break;
                if (Page=="campaign-ending") FinishCampaign();
                else if (Page=="game-over") break;
                else if (Page is "campaign-complete" or "drowned") LoadJourney();
                else if (Page=="encounter") _declineEncounter?.Invoke();
                else if (Page=="combat-defeat" || CombatActive && Page is not ("options" or "console" or "inventory" or "character-sheet")) OpenOptions();
                else if (Page=="map-story" || Page=="level-up") _primary?.Invoke();
                else if (_inPartyMenu && Page!="explore-menu") OpenExplorationMenu();
                else if (Page != "") ClosePage(); else OpenExplorationMenu();
                break;
            case Key.F10 when noMods && !subModalActive && (CombatActive || Page is "" or "options" or "combat-defeat" or "game-over"): if (Page=="options") ClosePage(); else OpenOptions(); break;
            case Key.F11 when noMods && !subModalActive && _preferences.EffectiveDevTools && (CombatActive || Page is "" or "console"): if (Page=="console") ClosePage(); else OpenConsole(); break;
            case Key.P when noMods && Page == "": ToggleClassicPixels(); break;
            case Key.Pageup when noMods && _scroll != null: _scroll.ScrollVertical -= 180; break;
            case Key.Pagedown when noMods && _scroll != null: _scroll.ScrollVertical += 180; break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    private bool TrySelectPartySlot(int index)
    {
        if ((uint)index >= (uint)Journal.Party.Members.Count) return false;
        if (Page != "" && !_pickingTalkTarget && _railPick == null && _lootSheet == null) return false;
        int id = Journal.Party.Members[index];
        if (_pickingTalkTarget)
        {
            if (id != 1) { _pickingTalkTarget = false; RefreshParty(); TalkTo(-id); }
            else Notify("Choose a companion to speak with.");
            return true;
        }
        if (_railPick != null)
        {
            _railPick(id);
            return true;
        }
        SelectMember(id);
        _lootSheet?.ReceiveWith(Journal.Vitals.InventoryFor(id));
        return true;
    }

    private void Interact()
    {
        if (Page=="") FacingInteraction()?.Invoke();
    }

    Action? FacingInteraction()
    {
        if (InWorld && _world!.TransportOption()!=null) return () => Notify(_world.QuickToggleTransport());
        if (InTown && FacingResident() is {} resident) return () => TalkToActor(resident);
        if (StoryInteraction() is {} story) return story;
        if (FacingStore() is {} shop) return () => EnterStore(shop);
        if (InWorld) return _world!.InteractionTarget() is {} target ? () => _world.Interact(target) : null;
        if (Below && !InTown && (Cellar.NearRiddle || Cellar.NearStairs)) return Cellar.Interact;
        if (AtHouse && House.Prompt.Length>0) return House.InputEnabled ? House.Interact : null;
        return NearbyInteraction();
    }

    private void Riddle()
    {
        int answer=Cellar.RiddleAnswer;
        ShowPage("riddle","The stone head",Journal.FormatText(Cellar.RiddleText),null,
            Journal.Knows(answer) ? GameText.F($"Answer “{_dialogue.Word(answer)}”") : "Step back",() =>
        {
            if (Journal.Knows(answer) && Cellar.AnswerRiddle(answer))
            {
                ResumeStoneEvent();
                Journal.OpenStone();
                ShowPage("stone-open","The stone head",Journal.FormatText(Cellar.SolutionText),null,"Continue",ClosePage);
            }
            else ClosePage();
        });
    }

    private void ToggleJournal()
    {
        if (Page == "journal") { ClosePage(); return; }
        if (Page != "") return;
        ShowCampaignJournal();
    }

}
