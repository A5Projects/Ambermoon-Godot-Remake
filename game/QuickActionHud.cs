using System;
using System.Linq;
using Godot;
using static Interface;

public partial class Expedition
{
    internal enum QuickSlot
    {
        Inspect,    // Num 7 · 10:30 (NW)
        Use,        // Num 8 · 12:00 (N)
        Talk,       // Num 9 ·  1:30 (NE)
        Magic,      // Num 4 ·  9:00 (W)
        Quicksave,  // Num 5 ·  Center (9-block only)
        Rest,       // Num 6 ·  3:00 (E)
        Mounts,     // Num 1 ·  7:30 (SW)
        Map,        // Num 2 ·  6:00 (S)
        Formation   // Num 3 ·  4:30 (SE)
    }

    private sealed record QuickDef(QuickSlot Slot, string Label, string IconFile, Key Keypad, string NumLabel);

    private static readonly QuickDef[] QuickGridDefs = [
        new(QuickSlot.Inspect,   "Look",      "inspect.png",   Key.Kp7, "7"),
        new(QuickSlot.Use,       "Use",       "use.png",       Key.Kp8, "8"),
        new(QuickSlot.Talk,      "Talk",      "talk.png",      Key.Kp9, "9"),
        new(QuickSlot.Magic,     "Magic",     "magic.png",     Key.Kp4, "4"),
        new(QuickSlot.Quicksave, "Quicksave", "quicksave.png", Key.Kp5, "5"),
        new(QuickSlot.Rest,      "Rest",      "rest.png",      Key.Kp6, "6"),
        new(QuickSlot.Mounts,    "Transport", "mounts.png",    Key.Kp1, "1"),
        new(QuickSlot.Map,       "Map",       "map.png",       Key.Kp2, "2"),
        new(QuickSlot.Formation, "Formation", "formation.png", Key.Kp3, "3"),
    ];

    // Clockwise starting from Top (12:00 = Use / Num 8)
    private static readonly QuickSlot[] RadialOrder = [
        QuickSlot.Use,       // 12:00 (0°)
        QuickSlot.Talk,      //  1:30 (45°)
        QuickSlot.Rest,      //  3:00 (90°)
        QuickSlot.Formation, //  4:30 (135°)
        QuickSlot.Map,       //  6:00 (180°)
        QuickSlot.Mounts,    //  7:30 (225°)
        QuickSlot.Magic,     //  9:00 (270°)
        QuickSlot.Inspect,   // 10:30 (315°)
    ];

    private const string QuickIconRoot = "res://art/interface/quick/";
    private readonly Texture2D[] _quickIcons = new Texture2D[9];
    private readonly bool[] _quickAvailable = new bool[9];
    private readonly Button[] _quickButtons = new Button[9];
    private readonly TextureRect[] _quickIconRects = new TextureRect[9];
    private readonly Label[] _quickNumLabels = new Label[9];

    private Control _quickBar = null!;
    private Panel _quickTipPanel = null!;
    private Label _quickTipLabel = null!;
    private HBoxContainer _quickHintsRow = null!;
    private Label _quickMouseHint = null!;
    private Label _quickHintSep = null!;
    private Label _quickToggleHint = null!;
    private StyleBoxFlat _quickStyleNormal = null!;
    private StyleBoxFlat _quickStyleContext = null!;
    private StyleBoxFlat _quickStyleDisabled = null!;
    private int _quickBarHover = -1;
    private double _quickRefreshTimer;
    private readonly int[] _quickVisualState = [-1, -1, -1, -1, -1, -1, -1, -1, -1];
    private string _lastQuickTipText = "";
    private float _lastQuickTipScale = -1f;

    private RadialWheelControl _radialOverlay = null!;
    private bool _radialOpen;
    private int _radialSelected = -1;

    internal bool RadialOpen => _radialOpen;
    internal bool QuickBarVisible => _preferences.ShowQuickMenu;
    internal float QuickUiScaleFactor => _preferences?.QuickMenuScaleFactor ?? 1.0f;

    private static QuickDef DefOf(QuickSlot slot) => QuickGridDefs[(int)slot];

    private void BuildQuickActions()
    {
        for (int i = 0; i < QuickGridDefs.Length; i++)
            _quickIcons[i] = GD.Load<Texture2D>(QuickIconRoot + QuickGridDefs[i].IconFile);

        BuildQuickBar();
        BuildRadialOverlay();
        _preferences.Bindings.Changed += RefreshQuickMouseHint;
        ApplyQuickUiScale();
        RefreshQuickAvailability();
        RefreshQuickMouseHint();
        UpdateQuickMenuVisibility();
    }

    private void BuildQuickBar()
    {
        // Compact wide rectangular 3x3 grid (wider than tall, echoing classic bottom-right 9-block).
        const int tileW = 54, tileH = 33, gapX = 4, gapY = 4;
        int gridW = tileW * 3 + gapX * 2; // 170
        int gridH = tileH * 3 + gapY * 2; // 107

        _quickBar = new Control {
            Name = "QuickActionBar",
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(_quickBar);
        _quickBar.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        _quickBar.OffsetLeft = -(gridW + 10);
        _quickBar.OffsetRight = -10;
        _quickBar.OffsetTop = -(gridH + 14);
        _quickBar.OffsetBottom = -14;

        // Always-visible unobtrusive micro-hint flush at the very bottom-right screen edge (~1-2px gap)
        _quickHintsRow = new HBoxContainer {
            Name = "QuickBottomHints",
            Alignment = BoxContainer.AlignmentMode.End,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _quickHintsRow.AddThemeConstantOverride("separation", 6);
        AddChild(_quickHintsRow);
        _quickHintsRow.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        _quickHintsRow.OffsetLeft = -420;
        _quickHintsRow.OffsetRight = -4;
        _quickHintsRow.OffsetTop = -13;
        _quickHintsRow.OffsetBottom = -1;

        static Label MakeBottomHint(string name, Color color)
        {
            var lbl = new Label {
                Name = name,
                Text = "",
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                MouseFilter = MouseFilterEnum.Ignore
            };
            lbl.AddThemeFontSizeOverride("font_size", 9);
            lbl.AddThemeColorOverride("font_color", color);
            lbl.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.90f));
            lbl.AddThemeConstantOverride("outline_size", 2);
            return lbl;
        }

        _quickMouseHint = MakeBottomHint("QuickMouseHint", new Color(0.82f, 0.80f, 0.74f, 0.80f));
        _quickHintSep = MakeBottomHint("QuickHintSep", new Color(0.72f, 0.70f, 0.64f, 0.62f));
        _quickHintSep.Text = "·";
        _quickToggleHint = MakeBottomHint("QuickToggleHint", new Color(0.78f, 0.76f, 0.71f, 0.78f));
        _quickHintsRow.AddChild(_quickMouseHint);
        _quickHintsRow.AddChild(_quickHintSep);
        _quickHintsRow.AddChild(_quickToggleHint);

        // Floating smoked-glass hover tooltip right above the 9-block
        _quickTipPanel = new Panel {
            Name = "QuickActionTip",
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
            Position = new Vector2(0, -28),
            Size = new Vector2(gridW, 24)
        };
        var tipBox = new StyleBoxFlat {
            BgColor = new Color(0.055f, 0.062f, 0.072f, 0.80f),
            BorderColor = new Color(0.945f, 0.812f, 0.514f, 0.72f)
        };
        tipBox.SetBorderWidthAll(1);
        tipBox.SetCornerRadiusAll(5);
        _quickTipPanel.AddThemeStyleboxOverride("panel", tipBox);
        _quickBar.AddChild(_quickTipPanel);

        _quickTipLabel = Put(_quickTipPanel, new Label {
            Text = "",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        }, 6, 0, gridW - 12, 24);
        _quickTipLabel.AddThemeFontSizeOverride("font_size", 12);
        _quickTipLabel.AddThemeColorOverride("font_color", Paper);

        _quickStyleNormal = MakeQuickTileStyle(
            new Color(0.055f, 0.062f, 0.075f, 0.56f),
            new Color(0.72f, 0.64f, 0.47f, 0.46f), 1);
        _quickStyleContext = MakeQuickTileStyle(
            new Color(0.14f, 0.115f, 0.065f, 0.70f),
            new Color(0.945f, 0.812f, 0.514f, 0.82f), 1);
        _quickStyleDisabled = MakeQuickTileStyle(
            new Color(0.040f, 0.045f, 0.055f, 0.40f),
            new Color(0.45f, 0.44f, 0.42f, 0.24f), 1);
        var hoverStyle = MakeQuickTileStyle(
            new Color(0.20f, 0.16f, 0.09f, 0.78f),
            Gold, 1);
        var pressedStyle = MakeQuickTileStyle(
            new Color(0.29f, 0.23f, 0.11f, 0.88f),
            Gold, 1);

        for (int i = 0; i < 9; i++)
        {
            int idx = i;
            var def = QuickGridDefs[i];
            int col = i % 3, row = i / 3;
            int x = col * (tileW + gapX);
            int y = row * (tileH + gapY);

            var btn = new Button {
                Name = "QuickSlot" + def.Slot,
                Text = "",
                Position = new Vector2(x, y),
                Size = new Vector2(tileW, tileH),
                FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = CursorShape.PointingHand
            };
            btn.AddThemeStyleboxOverride("normal", _quickStyleNormal);
            btn.AddThemeStyleboxOverride("hover", hoverStyle);
            btn.AddThemeStyleboxOverride("pressed", pressedStyle);
            btn.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            btn.Pressed += () => ExecuteQuickSlot(def.Slot);
            btn.MouseEntered += () => { _quickBarHover = idx; RefreshQuickTip(); };
            btn.MouseExited += () => { if (_quickBarHover == idx) { _quickBarHover = -1; RefreshQuickTip(); } };
            _quickBar.AddChild(btn);
            _quickButtons[i] = btn;

            var iconRect = Put(btn, new TextureRect {
                Texture = _quickIcons[i],
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = TextureFilterEnum.LinearWithMipmaps,
                MouseFilter = MouseFilterEnum.Ignore
            }, 4, 2, tileW - 10, tileH - 4);
            _quickIconRects[i] = iconRect;

            var num = Put(btn, new Label {
                Text = def.NumLabel,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                MouseFilter = MouseFilterEnum.Ignore
            }, tileW - 16, tileH - 16, 13, 14);
            num.AddThemeFontSizeOverride("font_size", 9);
            num.AddThemeColorOverride("font_color", new Color(0.86f, 0.82f, 0.72f, 0.84f));
            num.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.90f));
            num.AddThemeConstantOverride("outline_size", 2);
            _quickNumLabels[i] = num;
        }
    }

    private static StyleBoxFlat MakeQuickTileStyle(Color bg, Color border, int borderW)
    {
        var sb = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        sb.SetBorderWidthAll(borderW);
        sb.SetCornerRadiusAll(7);
        return sb;
    }

    private void BuildRadialOverlay()
    {
        _radialOverlay = new RadialWheelControl(this) {
            Name = "QuickRadialWheel",
            Visible = false,
            MouseFilter = MouseFilterEnum.Stop,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps,
            ZIndex = 40
        };
        AddChild(_radialOverlay);
        _radialOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    internal bool QuickBarHit(Vector2 point) =>
        _quickBar != null && _quickBar.IsVisibleInTree() && _quickBar.GetGlobalRect().HasPoint(point);

    internal void ToggleQuickMenuHud()
    {
        _preferences.ShowQuickMenu = !_preferences.ShowQuickMenu;
        _preferences.Save();
        UpdateQuickMenuVisibility();
        Notify(_preferences.ShowQuickMenu ? "Quick menu shown" : "Quick menu hidden");
    }

    internal void ApplyQuickMenuPreference()
    {
        ApplyQuickUiScale();
        UpdateQuickMenuVisibility();
    }

    internal void ApplyQuickUiScale()
    {
        if (_quickBar == null) return;
        float s = QuickUiScaleFactor;
        int tileW = Mathf.RoundToInt(54 * s);
        int tileH = Mathf.RoundToInt(33 * s);
        int gapX = Mathf.RoundToInt(4 * s);
        int gapY = Mathf.RoundToInt(4 * s);
        int gridW = tileW * 3 + gapX * 2;
        int gridH = tileH * 3 + gapY * 2;
        const int marginRight = 10;
        const int marginBottom = 14;

        _quickBar.OffsetLeft = -(gridW + marginRight);
        _quickBar.OffsetRight = -marginRight;
        _quickBar.OffsetTop = -(gridH + marginBottom);
        _quickBar.OffsetBottom = -marginBottom;

        int iconPadX = Mathf.RoundToInt(4 * s);
        int iconPadY = Mathf.RoundToInt(2 * s);
        int iconTrimW = Mathf.RoundToInt(10 * s);
        int iconTrimH = Mathf.RoundToInt(4 * s);
        int numFont = Mathf.RoundToInt(9 * s);
        int numW = Mathf.RoundToInt(14 * s);
        int numH = Mathf.RoundToInt(14 * s);
        int numMargin = Mathf.RoundToInt(3 * s);

        for (int i = 0; i < 9; i++)
        {
            int col = i % 3, row = i / 3;
            var btn = _quickButtons[i];
            btn.Position = new Vector2(col * (tileW + gapX), row * (tileH + gapY));
            btn.Size = new Vector2(tileW, tileH);

            _quickIconRects[i].Position = new Vector2(iconPadX, iconPadY);
            _quickIconRects[i].Size = new Vector2(tileW - iconTrimW, tileH - iconTrimH);

            _quickNumLabels[i].Position = new Vector2(tileW - numW - numMargin, tileH - numH - numMargin + 1);
            _quickNumLabels[i].Size = new Vector2(numW, numH);
            _quickNumLabels[i].AddThemeFontSizeOverride("font_size", numFont);
        }

        _quickTipLabel.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(12 * s));
        RefreshQuickTip();
        _radialOverlay?.QueueRedraw();
    }

    private void UpdateQuickMenu(double delta = 0)
    {
        if (_quickBar == null) return;
        UpdateQuickMenuVisibility();
        if (!_quickBar.Visible && !_radialOpen) return;
        _quickRefreshTimer -= delta;
        if (_quickRefreshTimer <= 0)
        {
            _quickRefreshTimer = 0.12;
            RefreshQuickAvailability();
        }
    }

    private void UpdateQuickMenuVisibility()
    {
        if (_quickBar == null) return;
        bool exploreHud = Page == "" && !CombatActive && !_radialOpen;
        if (_quickHintsRow != null) _quickHintsRow.Visible = exploreHud;
        bool canShow = exploreHud && _preferences.ShowQuickMenu;
        if (_quickBar.Visible != canShow)
        {
            _quickBar.Visible = canShow;
            if (!canShow)
            {
                _quickBarHover = -1;
                _quickTipPanel.Visible = false;
            }
            else
            {
                RefreshQuickAvailability();
            }
        }
        if (_radialOpen && (Page != "" || CombatActive))
            CloseRadialMenu(execute: false);
    }

    private (FieldAction[] Look, FieldAction[] Talk, FieldAction[] Use) ClassifyNearbyActions()
    {
        var nearby = FieldActions(null);
        var look = nearby.Where(a => a.Label is "Look" or "Search" or "Search spoils").ToArray();
        var talk = nearby.Where(a => a.Label is "Talk" or "Speak").ToArray();
        var use = nearby.Except(look).Except(talk).ToArray();
        return (look, talk, use);
    }

    private void RefreshQuickAvailability()
    {
        if (Page != "" || CombatActive) return;
        var (look, talk, use) = ClassifyNearbyActions();
        bool transport = InWorld && _world!.CanQuickToggleTransport;
        bool hasCompanions = Journal.Party.Members.Count > 1;
        bool hasUse = use.Length > 0 || FacingInteraction() != null;

        _quickAvailable[(int)QuickSlot.Inspect]   = look.Length > 0;
        _quickAvailable[(int)QuickSlot.Use]       = hasUse;
        _quickAvailable[(int)QuickSlot.Talk]      = talk.Length > 0 || hasCompanions;
        _quickAvailable[(int)QuickSlot.Magic]     = true;
        _quickAvailable[(int)QuickSlot.Quicksave] = true;
        _quickAvailable[(int)QuickSlot.Rest]      = true;
        _quickAvailable[(int)QuickSlot.Mounts]    = transport;
        _quickAvailable[(int)QuickSlot.Map]       = FirstPerson || HasOverworldWorldMap();
        _quickAvailable[(int)QuickSlot.Formation] = true;

        for (int i = 0; i < 9; i++)
        {
            bool ok = _quickAvailable[i];
            var slot = (QuickSlot)i;
            bool contextActive = ok && slot switch
            {
                QuickSlot.Mounts  => true,
                QuickSlot.Inspect => true,
                QuickSlot.Use     => true,
                QuickSlot.Talk    => talk.Length > 0,
                _ => false
            };
            int vis = (ok ? 1 : 0) | (contextActive ? 2 : 0) | (_quickBarHover == i ? 4 : 0);
            if (_quickVisualState[i] == vis) continue;
            _quickVisualState[i] = vis;
            _quickButtons[i].AddThemeStyleboxOverride("normal",
                !ok ? _quickStyleDisabled : contextActive ? _quickStyleContext : _quickStyleNormal);
            _quickIconRects[i].Modulate = ok
                ? Colors.White
                : new Color(0.54f, 0.54f, 0.56f, 0.46f);
            _quickNumLabels[i].AddThemeColorOverride("font_color",
                _quickBarHover == i ? Gold
                : contextActive ? new Color(0.96f, 0.86f, 0.56f, 0.96f)
                : ok ? new Color(0.88f, 0.84f, 0.74f, 0.86f)
                : new Color(0.62f, 0.62f, 0.60f, 0.44f));
        }
        RefreshQuickTip();
        if (_radialOpen) _radialOverlay.QueueRedraw();
    }

    private void RefreshQuickTip()
    {
        if (_quickBarHover < 0 || !_quickBar.Visible)
        {
            if (_quickTipPanel.Visible) _quickTipPanel.Visible = false;
            return;
        }
        var def = QuickGridDefs[_quickBarHover];
        string label = GameText.T(def.Label);
        string text = _quickAvailable[_quickBarHover]
            ? $"{label}  ·  Num {def.NumLabel}"
            : $"{label}  ({GameText.T("Unavailable")})";
        float s = QuickUiScaleFactor;
        if (_quickTipPanel.Visible && _lastQuickTipText == text && Mathf.IsEqualApprox(_lastQuickTipScale, s)) return;
        _lastQuickTipText = text;
        _lastQuickTipScale = s;
        _quickTipLabel.Text = text;
        float tipH = Mathf.Round(24f * s);
        float w = Mathf.Clamp(_quickTipLabel.GetMinimumSize().X + 20f * s, 128f * s, 280f * s);
        float gridW = _quickBar.Size.X;
        _quickTipPanel.Size = new Vector2(w, tipH);
        _quickTipPanel.Position = new Vector2(gridW - w, -(tipH + 5f));
        _quickTipLabel.Size = new Vector2(w - 12f, tipH);
        _quickTipPanel.Visible = true;
    }

    internal void QuickSaveJourney()
    {
        if (Page != "" || CombatActive) return;
        try { Checkpoint.Save(this); Notify("Journey saved"); }
        catch (InvalidOperationException e) { Notify(e.Message); }
        catch (Exception e) { Notify("Could not save this journey"); GD.PushWarning(e.Message); }
    }

    internal void ExecuteQuickSlot(QuickSlot slot)
    {
        if (Page != "" || CombatActive) return;
        _inPartyMenu = false;
        RefreshQuickAvailability();

        switch (slot)
        {
            case QuickSlot.Inspect:
            {
                var (look, _, _) = ClassifyNearbyActions();
                if (look.Length == 1) look[0].Apply();
                else if (look.Length > 1) OpenFacingContext();
                else Notify("Nothing to inspect here");
                break;
            }
            case QuickSlot.Use:
            {
                var (_, _, use) = ClassifyNearbyActions();
                if (use.Length == 1 && !use[0].IsItemUse) use[0].Apply();
                else if (use.Length > 0) OpenFacingContext();
                else if (FacingInteraction() is {} interact) interact();
                else Notify("Nothing to use here");
                break;
            }
            case QuickSlot.Talk:
            {
                var (_, talk, _) = ClassifyNearbyActions();
                bool hasCompanions = Journal.Party.Members.Count > 1;
                if (hasCompanions) OpenTalkPick(talk);
                else if (talk.Length == 1) talk[0].Apply();
                else if (talk.Length > 1) OpenFacingContext();
                else Notify("Nobody to talk to here");
                break;
            }
            case QuickSlot.Magic:
                OpenFieldMagic();
                break;
            case QuickSlot.Quicksave:
                QuickSaveJourney();
                break;
            case QuickSlot.Rest:
                OpenCamp();
                break;
            case QuickSlot.Mounts:
                if (InWorld && _world!.CanQuickToggleTransport) Notify(_world!.QuickToggleTransport());
                else Notify("No transport available here");
                break;
            case QuickSlot.Map:
                OpenAutomap();
                break;
            case QuickSlot.Formation:
                OpenFormation();
                break;
        }
    }

    internal void RefreshQuickMouseHint()
    {
        if (_quickMouseHint == null || !GodotObject.IsInstanceValid(_quickMouseHint)) return;
        if (GamepadController.GamepadModeActive)
        {
            _quickMouseHint.Text = GameText.T("LB - Action wheel");
            _quickMouseHint.AddThemeColorOverride("font_color", new Color(0.86f, 0.82f, 0.72f, 0.88f));
            _quickMouseHint.Visible = true;
            if (_quickHintSep != null && GodotObject.IsInstanceValid(_quickHintSep)) _quickHintSep.Visible = true;
            if (_quickToggleHint != null && GodotObject.IsInstanceValid(_quickToggleHint))
                _quickToggleHint.Text = GameText.T("Start - Menu");
            return;
        }
        var binds = _preferences.Bindings;
        string holdKey = binds.PrimaryLabel(BindAction.FreeMouseHold);
        string toggleKey = binds.PrimaryLabel(BindAction.FreeMouseToggle);
        string hudKey = binds.PrimaryLabel(BindAction.ToggleQuickMenu);
        if (_quickToggleHint != null && GodotObject.IsInstanceValid(_quickToggleHint))
            _quickToggleHint.Text = GameText.German ? $"{hudKey} - Menü an/aus" : $"{hudKey} - Toggle Menu";

        if (_freeMouseToggled)
        {
            _quickMouseHint.Text = GameText.German ? $"{toggleKey} - Mausblick" : $"{toggleKey} - Mouse look";
            _quickMouseHint.AddThemeColorOverride("font_color", Gold);
        }
        else if (_freeMouseHold)
        {
            _quickMouseHint.Text = GameText.German ? $"Maus frei ({holdKey})" : $"Mouse free ({holdKey})";
            _quickMouseHint.AddThemeColorOverride("font_color", Gold);
        }
        else
        {
            _quickMouseHint.Text = GameText.German ? $"{holdKey} halten für Maus" : $"Hold {holdKey} for mouse";
            _quickMouseHint.AddThemeColorOverride("font_color", new Color(0.82f, 0.80f, 0.74f, 0.80f));
        }
        _quickMouseHint.Visible = FirstPerson;
        if (_quickHintSep != null && GodotObject.IsInstanceValid(_quickHintSep)) _quickHintSep.Visible = FirstPerson;
    }

    internal Vector2 RadialCenter() => Size * 0.5f;
    internal Vector2 RadialWarpTarget() => GetGlobalTransformWithCanvas() * RadialCenter();
    internal int RadialSelected => _radialSelected;

    private ulong _radialOpenedFrame;

    private void WarpPointerToRadialCenter()
    {
        if (_keyboardReplay) return;
        // Viewport.WarpMouse takes viewport coordinates; Godot applies the stretch transform internally.
        GetViewport().WarpMouse(RadialWarpTarget());
    }

    internal void OpenRadialMenu(bool fromGamepad = false)
    {
        if (_radialOpen || Page != "" || CombatActive) return;
        _radialOpen = true;
        _radialSelected = -1;
        _radialOpenedFrame = Engine.GetProcessFrames();
        _followingPointer = false;
        RefreshQuickAvailability();
        UpdateQuickMenuVisibility();
        UpdatePointer();
        _radialOverlay.Visible = true;
        if (!fromGamepad)
        {
            WarpPointerToRadialCenter();
            Callable.From(() =>
            {
                if (_radialOpen) WarpPointerToRadialCenter();
            }).CallDeferred();
        }
        _radialOverlay.QueueRedraw();
    }

    internal void UpdateRadialFromStick(Vector2 stick)
    {
        if (!_radialOpen) return;
        if (stick.Length() < 0.32f)
        {
            if (_radialSelected != -1) { _radialSelected = -1; _radialOverlay.QueueRedraw(); }
            return;
        }
        float angle = Mathf.Atan2(stick.X, -stick.Y);
        if (angle < 0) angle += Mathf.Tau;
        int slice = Mathf.FloorToInt(((angle + Mathf.Pi / 8f) % Mathf.Tau) / (Mathf.Pi / 4f)) % 8;
        if (slice != _radialSelected)
        {
            _radialSelected = slice;
            _radialOverlay.QueueRedraw();
        }
    }

    internal void CloseRadialMenu(bool execute)
    {
        if (!_radialOpen) return;
        int chosen = execute ? _radialSelected : -1;
        _radialOpen = false;
        _radialSelected = -1;
        _radialOverlay.Visible = false;
        UpdateQuickMenuVisibility();

        if (chosen >= 0 && chosen < RadialOrder.Length)
            ExecuteQuickSlot(RadialOrder[chosen]);

        UpdatePointer();
    }

    internal void UpdateRadialSelection(Vector2 pointerPos)
    {
        if (!_radialOpen) return;
        float deadzone = 44f * _radialOverlay.EffectiveScale();
        var delta = pointerPos - RadialCenter();
        if (delta.Length() <= deadzone)
        {
            if (_radialSelected != -1) { _radialSelected = -1; _radialOverlay.QueueRedraw(); }
            return;
        }
        // 0 rad = Top (12:00 / -Y), increasing clockwise
        float angle = Mathf.Atan2(delta.X, -delta.Y);
        if (angle < 0) angle += Mathf.Tau;
        int slice = Mathf.FloorToInt(((angle + Mathf.Pi / 8f) % Mathf.Tau) / (Mathf.Pi / 4f)) % 8;
        if (slice != _radialSelected)
        {
            _radialSelected = slice;
            _radialOverlay.QueueRedraw();
        }
    }

    private bool HandleQuickActionInput(InputEvent input)
    {
        var binds = _preferences.Bindings;

        // Temporary free-mouse hold (default X, remappable to any key or mouse thumb button)
        if (_freeMouseHold && binds.MatchesRelease(BindAction.FreeMouseHold, input))
        {
            _freeMouseHold = false;
            UpdatePointer();
            RefreshQuickMouseHint();
            return true;
        }

        if (_radialOpen)
        {
            if (binds.MatchesRelease(BindAction.RadialMenu, input))
            {
                CloseRadialMenu(execute: true);
                return true;
            }
            if (input is InputEventMouseMotion motion)
            {
                if (Engine.GetProcessFrames() == _radialOpenedFrame) return true;
                UpdateRadialSelection(motion.Position);
                return true;
            }
            if (input is InputEventMouseButton mb)
            {
                if (mb.ButtonIndex == MouseButton.Right && mb.Pressed)
                {
                    CloseRadialMenu(execute: false);
                    return true;
                }
                if (mb.ButtonIndex == MouseButton.Left && mb.Pressed)
                {
                    UpdateRadialSelection(mb.Position);
                    CloseRadialMenu(execute: true);
                    return true;
                }
                return true;
            }
            if (input is InputEventKey key)
            {
                if (key.Keycode == Key.Escape && key.Pressed && !key.Echo)
                {
                    CloseRadialMenu(execute: false);
                    return true;
                }
                return true;
            }
            return false;
        }

        if (Page != "" || CombatActive) return false;
        if (GetViewport().GuiGetFocusOwner() is LineEdit) return false;

        // Free-mouse hold (default X) & toggle (default C) during 3D exploration
        if (FirstPerson && binds.MatchesPress(BindAction.FreeMouseHold, input) &&
            !(input is InputEventKey { CtrlPressed: true } kh1 && kh1.Keycode != Key.Ctrl) &&
            !(input is InputEventKey { AltPressed: true } kh2 && kh2.Keycode != Key.Alt))
        {
            _freeMouseHold = true;
            UpdatePointer();
            RefreshQuickMouseHint();
            return true;
        }
        if (FirstPerson && binds.MatchesPress(BindAction.FreeMouseToggle, input) &&
            !(input is InputEventKey { CtrlPressed: true } kt1 && kt1.Keycode != Key.Ctrl) &&
            !(input is InputEventKey { AltPressed: true } kt2 && kt2.Keycode != Key.Alt))
        {
            SetFreeMouseToggled(!_freeMouseToggled);
            return true;
        }

        // Open radial menu on bound trigger (default Tab or Middle Mouse, also supports thumb buttons)
        if (binds.MatchesPress(BindAction.RadialMenu, input) &&
            !(input is InputEventKey { CtrlPressed: true } or InputEventKey { AltPressed: true }))
        {
            OpenRadialMenu();
            return true;
        }

        // Toggle persistent bottom-right 9-block HUD (default H or Num 0)
        if (binds.MatchesPress(BindAction.ToggleQuickMenu, input) &&
            !(input is InputEventKey { CtrlPressed: true } or InputEventKey { AltPressed: true }))
        {
            ToggleQuickMenuHud();
            return true;
        }

        // Quicksave (default F5 or Num 5)
        if (binds.MatchesPress(BindAction.Quicksave, input) &&
            !(input is InputEventKey { CtrlPressed: true } or InputEventKey { AltPressed: true }))
        {
            QuickSaveJourney();
            return true;
        }

        // Direct Numpad 1-9 triggers for the 9-block quick menu (unless user explicitly bound that numpad key elsewhere)
        if (input is InputEventKey { Pressed: true, Echo: false } k && !k.CtrlPressed && !k.AltPressed &&
            !binds.IsExplicitlyBound(InputBinding.OfKey(k.Keycode)))
        {
            foreach (var def in QuickGridDefs)
            {
                if (k.Keycode == def.Keypad)
                {
                    ExecuteQuickSlot(def.Slot);
                    return true;
                }
            }
        }
        return false;
    }

    private sealed partial class RadialWheelControl : Control
    {
        private readonly Expedition _host;
        private const float BaseOuterRadius = 152f;
        private const float BaseInnerRadius = 52f;
        private const float BaseIconRingRadius = 104f;

        public RadialWheelControl(Expedition host) => _host = host;

        internal float EffectiveScale()
        {
            float requested = _host.QuickUiScaleFactor;
            var view = _host.Size;
            float maxFit = MathF.Min(view.X, view.Y) * 0.45f / BaseOuterRadius;
            return Math.Clamp(MathF.Min(requested, maxFit > 0.5f ? maxFit : requested), 0.75f, 1.5f);
        }

        public override void _Draw()
        {
            var center = _host.RadialCenter();
            var font = ThemeDB.FallbackFont;
            int sel = _host._radialSelected;
            float s = EffectiveScale();
            float outerRadius = BaseOuterRadius * s;
            float innerRadius = BaseInnerRadius * s;
            float iconRingRadius = BaseIconRingRadius * s;

            // Subtle outer shadow halo for contrast over bright outdoor skies/walls
            DrawCircle(center, outerRadius + 5f * s, new Color(0.02f, 0.024f, 0.03f, 0.20f));

            // Base Option B smoked-glass outer annulus (Outer -> Inner, no double-darkening inside hub)
            DrawRingWedge(center, innerRadius, outerRadius, 0f, Mathf.Tau, new Color(0.055f, 0.062f, 0.075f, 0.62f), 64);

            // Highlighted golden wedge slice when hovering an outer option
            if (sel >= 0 && sel < RadialOrder.Length)
            {
                bool avail = _host._quickAvailable[(int)RadialOrder[sel]];
                float a0 = sel * (Mathf.Pi / 4f) - Mathf.Pi / 2f - Mathf.Pi / 8f;
                float a1 = a0 + Mathf.Pi / 4f;
                var wedgeColor = avail
                    ? new Color(0.38f, 0.30f, 0.14f, 0.72f)
                    : new Color(0.18f, 0.17f, 0.16f, 0.56f);
                DrawRingWedge(center, innerRadius + 1f, outerRadius - 1f, a0, a1, wedgeColor);
                DrawArc(center, outerRadius, a0, a1, 24, avail ? Gold : Muted, 3.0f * s, true);
            }

            // 8 fine brass radial dividers between slices
            var divColor = new Color(0.74f, 0.67f, 0.50f, 0.36f);
            for (int i = 0; i < 8; i++)
            {
                float ang = i * (Mathf.Pi / 4f) - Mathf.Pi / 2f + Mathf.Pi / 8f;
                var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                DrawLine(center + dir * (innerRadius + 1f), center + dir * (outerRadius - 1f), divColor, MathF.Max(1.0f, 1.0f * s), true);
            }

            // Crisp outer hairline brass rim
            DrawArc(center, outerRadius, 0, Mathf.Tau, 96, new Color(0.74f, 0.66f, 0.48f, 0.54f), 1.5f * s, true);

            // Empty center cancel hub (smoked dark glass + brass hairline)
            DrawCircle(center, innerRadius, new Color(0.05f, 0.055f, 0.068f, 0.78f));
            DrawArc(center, innerRadius, 0, Mathf.Tau, 64,
                sel < 0 ? new Color(0.84f, 0.76f, 0.56f, 0.68f) : new Color(0.78f, 0.68f, 0.48f, 0.56f), 1.5f * s, true);

            // Draw the 8 colorful free-floating action icons around the ring
            for (int i = 0; i < RadialOrder.Length; i++)
            {
                var slot = RadialOrder[i];
                bool avail = _host._quickAvailable[(int)slot];
                bool active = i == sel;
                float ang = i * (Mathf.Pi / 4f) - Mathf.Pi / 2f;
                var pos = center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * iconRingRadius;
                float sz = (active ? 54f : 44f) * s;

                if (active && avail)
                    DrawCircle(pos, 26f * s, new Color(0.95f, 0.80f, 0.45f, 0.22f));

                var rect = new Rect2(pos - new Vector2(sz * 0.5f, sz * 0.5f), new Vector2(sz, sz));
                var mod = avail ? Colors.White : new Color(0.54f, 0.54f, 0.56f, 0.46f);
                DrawTextureRect(_host._quickIcons[(int)slot], rect, false, mod);
            }

            // Center hub label (hovered action name or empty-center cancel cue)
            string mainText, subText;
            Color mainColor;
            if (sel >= 0 && sel < RadialOrder.Length)
            {
                var slot = RadialOrder[sel];
                bool avail = _host._quickAvailable[(int)slot];
                mainText = GameText.T(DefOf(slot).Label);
                subText = GameText.T(avail ? "Release" : "Unavailable");
                mainColor = avail ? Gold : Muted;
            }
            else
            {
                mainText = GameText.T("Cancel");
                subText = GameText.T("Center = Cancel");
                mainColor = Paper;
            }

            // Shrink slightly if German label is wide (e.g. "Reittiere & Boote")
            int mainSize = Mathf.RoundToInt((mainText.Length > 13 ? 11 : 14) * s);
            int subSize = Mathf.RoundToInt(10 * s);
            DrawString(font, new Vector2(center.X - innerRadius + 6f * s, center.Y - 1f * s), mainText,
                HorizontalAlignment.Center, (innerRadius - 6f * s) * 2f, mainSize, mainColor);
            DrawString(font, new Vector2(center.X - innerRadius + 6f * s, center.Y + 15f * s), subText,
                HorizontalAlignment.Center, (innerRadius - 6f * s) * 2f, subSize, new Color(0.76f, 0.74f, 0.68f, 0.78f));
        }

        private void DrawRingWedge(Vector2 center, float rIn, float rOut, float a0, float a1, Color color, int steps = 16)
        {
            var pts = new Vector2[(steps + 1) * 2];
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)steps);
                pts[i] = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rOut;
            }
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.Lerp(a1, a0, i / (float)steps);
                pts[steps + 1 + i] = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rIn;
            }
            DrawColoredPolygon(pts, color);
        }
    }
}
