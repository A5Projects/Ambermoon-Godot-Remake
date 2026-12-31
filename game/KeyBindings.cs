using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

internal enum BindAction
{
    // Movement & Interaction
    MoveForward,
    MoveBack,
    StrafeLeft,
    StrafeRight,
    TurnLeft,
    TurnRight,
    Sprint,
    SprintToggle,
    Interact,

    // Mouse & Quick Menu
    FreeMouseHold,
    FreeMouseToggle,
    RadialMenu,
    ToggleQuickMenu,
    QuickDoubleClick,

    // Exploration & Menus
    Inventory,
    Journal,
    Automap,
    Rest,
    Wait,
    Transport,
    Party,
    TravelPoints,

    // Saves, Combat & View
    Quicksave,
    QuickLoad,
    AutoBattle,
    ToggleArtwork,
    ToggleScenery
}

internal enum InputBindingKind
{
    None = 0,
    Key = 1,
    Mouse = 2,
    JoyButton = 3,
    JoyAxis = 4
}

internal readonly record struct BindActionMeta(
    BindAction Action,
    string Category,
    string Label,
    InputBinding DefaultPrimary,
    string? InputMapAction = null,
    InputBinding? LegacyAlias = null);

internal readonly record struct InputBinding(InputBindingKind Kind, long Code)
{
    internal static readonly InputBinding None = new(InputBindingKind.None, 0);
    internal static InputBinding OfKey(Key key) => new(InputBindingKind.Key, (long)key);
    internal static InputBinding OfMouse(MouseButton button) => new(InputBindingKind.Mouse, (long)button);
    internal static InputBinding OfJoyButton(JoyButton button) => new(InputBindingKind.JoyButton, (long)button);
    internal static InputBinding OfJoyAxis(JoyAxis axis, bool positive) =>
        new(InputBindingKind.JoyAxis, ((long)axis << 1) | (positive ? 1L : 0L));

    internal bool IsEmpty => Kind == InputBindingKind.None || (Kind != InputBindingKind.JoyButton && Kind != InputBindingKind.JoyAxis && Code == 0);

    internal JoyAxis AxisPart => (JoyAxis)(Code >> 1);
    internal bool AxisPositive => (Code & 1L) != 0;

    internal bool Matches(InputEvent ev, bool pressed, bool allowEcho = false)
    {
        if (IsEmpty) return false;
        if (Kind == InputBindingKind.Key && ev is InputEventKey key)
            return (long)key.Keycode == Code && key.Pressed == pressed && (allowEcho || !pressed || !key.Echo);
        if (Kind == InputBindingKind.Mouse && ev is InputEventMouseButton mb)
            return (long)mb.ButtonIndex == Code && mb.Pressed == pressed;
        if (Kind == InputBindingKind.JoyButton && ev is InputEventJoypadButton jb)
            return ExplorerPreferences.ControllerInputEnabled && (long)jb.ButtonIndex == Code && jb.Pressed == pressed;
        if (Kind == InputBindingKind.JoyAxis && ev is InputEventJoypadMotion jm && jm.Axis == AxisPart)
        {
            if (!ExplorerPreferences.ControllerInputEnabled) return false;
            float signed = AxisPositive ? jm.AxisValue : -jm.AxisValue;
            return pressed ? signed >= 0.60f : signed <= 0.25f;
        }
        return false;
    }

    internal bool IsHeld()
    {
        if (IsEmpty) return false;
        switch (Kind)
        {
            case InputBindingKind.Key:
                return Input.IsKeyPressed((Key)Code);
            case InputBindingKind.Mouse:
                return Input.IsMouseButtonPressed((MouseButton)Code);
            case InputBindingKind.JoyButton:
                if (!ExplorerPreferences.ControllerInputEnabled) return false;
                foreach (int device in Input.GetConnectedJoypads())
                    if (Input.IsJoyButtonPressed(device, (JoyButton)Code)) return true;
                return false;
            case InputBindingKind.JoyAxis:
                if (!ExplorerPreferences.ControllerInputEnabled) return false;
                foreach (int device in Input.GetConnectedJoypads())
                {
                    float v = Input.GetJoyAxis(device, AxisPart);
                    if ((AxisPositive ? v : -v) >= 0.55f) return true;
                }
                return false;
            default:
                return false;
        }
    }

    internal bool IsJoypad => Kind is InputBindingKind.JoyButton or InputBindingKind.JoyAxis;

    internal InputEvent? ToInputEvent() => Kind switch
    {
        InputBindingKind.Key when Code != 0 => new InputEventKey { Keycode = (Key)Code },
        InputBindingKind.Mouse when Code != 0 => new InputEventMouseButton { ButtonIndex = (MouseButton)Code },
        InputBindingKind.JoyButton => new InputEventJoypadButton { ButtonIndex = (JoyButton)Code },
        InputBindingKind.JoyAxis => new InputEventJoypadMotion { Axis = AxisPart, AxisValue = AxisPositive ? 1f : -1f },
        _ => null
    };

    internal string Serialize() => Kind switch
    {
        InputBindingKind.Key when Code != 0 => "Key:" + ((Key)Code).ToString(),
        InputBindingKind.Mouse when Code != 0 => "Mouse:" + ((MouseButton)Code).ToString(),
        InputBindingKind.JoyButton => "JoyButton:" + ((JoyButton)Code).ToString(),
        InputBindingKind.JoyAxis => "JoyAxis:" + AxisPart.ToString() + ":" + (AxisPositive ? "+" : "-"),
        _ => "None"
    };

    internal static InputBinding Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw == "None") return None;
        int sep = raw.IndexOf(':');
        if (sep <= 0) return None;
        string kind = raw[..sep];
        string val = raw[(sep + 1)..];
        if (kind == "Key" && Enum.TryParse<Key>(val, ignoreCase: true, out var k) && k != Key.None) return OfKey(k);
        if (kind == "Mouse" && Enum.TryParse<MouseButton>(val, ignoreCase: true, out var m) && m != MouseButton.None) return OfMouse(m);
        if (kind == "JoyButton" && Enum.TryParse<JoyButton>(val, ignoreCase: true, out var jb)) return OfJoyButton(jb);
        if (kind == "JoyAxis")
        {
            int sep2 = val.LastIndexOf(':');
            if (sep2 > 0 && Enum.TryParse<JoyAxis>(val[..sep2], ignoreCase: true, out var axis))
                return OfJoyAxis(axis, val[(sep2 + 1)..] != "-");
        }
        return None;
    }

    /// <summary>Compact label used for compact HUD hints (e.g. M4, M5, MMB, X, SPACE).</summary>
    internal string DisplayName()
    {
        if (IsEmpty) return "—";
        if (Kind == InputBindingKind.Mouse)
        {
            return (MouseButton)Code switch
            {
                MouseButton.Left => "LMB",
                MouseButton.Right => "RMB",
                MouseButton.Middle => "MMB",
                MouseButton.Xbutton1 => "M4",
                MouseButton.Xbutton2 => "M5",
                var other => other.ToString()
            };
        }
        if (Kind == InputBindingKind.JoyButton) return JoyButtonShort((JoyButton)Code);
        if (Kind == InputBindingKind.JoyAxis) return JoyAxisShort(AxisPart, AxisPositive);
        if (Kind == InputBindingKind.Key)
        {
            return (Key)Code switch
            {
                Key.Alt => "ALT",
                Key.Ctrl => "CTRL",
                Key.Shift => "SHIFT",
                Key.Capslock => "CAPS",
                Key.Tab => "TAB",
                Key.Space => "SPACE",
                Key.Enter or Key.KpEnter => "ENTER",
                Key.Backspace => "BKSP",
                Key.Kp0 => "Num 0",
                Key.Kp1 => "Num 1",
                Key.Kp2 => "Num 2",
                Key.Kp3 => "Num 3",
                Key.Kp4 => "Num 4",
                Key.Kp5 => "Num 5",
                Key.Kp6 => "Num 6",
                Key.Kp7 => "Num 7",
                Key.Kp8 => "Num 8",
                Key.Kp9 => "Num 9",
                Key.Key0 => "0",
                Key.Key1 => "1",
                Key.Key2 => "2",
                Key.Key3 => "3",
                Key.Key4 => "4",
                Key.Key5 => "5",
                Key.Key6 => "6",
                Key.Key7 => "7",
                Key.Key8 => "8",
                Key.Key9 => "9",
                var other => other.ToString().ToUpperInvariant()
            };
        }
        return "—";
    }

    /// <summary>Descriptive localized label used inside the Keybindings menu buttons.</summary>
    internal string MenuLabel()
    {
        if (IsEmpty) return "—";
        if (Kind == InputBindingKind.Mouse)
        {
            return (MouseButton)Code switch
            {
                MouseButton.Left => GameText.T("Left Mouse"),
                MouseButton.Right => GameText.T("Right Mouse"),
                MouseButton.Middle => GameText.T("Middle Mouse"),
                MouseButton.Xbutton1 => GameText.T("Mouse 4 (Thumb)"),
                MouseButton.Xbutton2 => GameText.T("Mouse 5 (Thumb)"),
                var other => other.ToString()
            };
        }
        if (Kind == InputBindingKind.Key)
        {
            return (Key)Code switch
            {
                Key.Space => GameText.T("Space"),
                Key.Shift => GameText.T("Shift"),
                Key.Capslock => GameText.T("Caps Lock"),
                Key.Ctrl => GameText.T("Ctrl"),
                Key.Alt => "Alt",
                Key.Tab => "Tab",
                Key.Enter or Key.KpEnter => GameText.German ? "Eingabe" : "Enter",
                Key.Backspace => GameText.T("Backspace"),
                Key.Up => GameText.T("Up Arrow"),
                Key.Down => GameText.T("Down Arrow"),
                Key.Left => GameText.T("Left Arrow"),
                Key.Right => GameText.T("Right Arrow"),
                _ => DisplayName()
            };
        }
        if (Kind == InputBindingKind.JoyButton) return "Pad · " + JoyButtonShort((JoyButton)Code);
        if (Kind == InputBindingKind.JoyAxis) return "Pad · " + JoyAxisShort(AxisPart, AxisPositive);
        return "—";
    }

    private static string JoyButtonShort(JoyButton b) => b switch
    {
        JoyButton.A => "A",
        JoyButton.B => "B",
        JoyButton.X => "X",
        JoyButton.Y => "Y",
        JoyButton.LeftShoulder => "LB",
        JoyButton.RightShoulder => "RB",
        JoyButton.LeftStick => "L3",
        JoyButton.RightStick => "R3",
        JoyButton.Start => "Start",
        JoyButton.Back => "Back",
        JoyButton.DpadUp => "D-Up",
        JoyButton.DpadDown => "D-Down",
        JoyButton.DpadLeft => "D-Left",
        JoyButton.DpadRight => "D-Right",
        _ => b.ToString()
    };

    private static string JoyAxisShort(JoyAxis a, bool pos) => a switch
    {
        JoyAxis.TriggerLeft => "LT",
        JoyAxis.TriggerRight => "RT",
        JoyAxis.LeftX => pos ? "LS →" : "LS ←",
        JoyAxis.LeftY => pos ? "LS ↓" : "LS ↑",
        JoyAxis.RightX => pos ? "RS →" : "RS ←",
        JoyAxis.RightY => pos ? "RS ↓" : "RS ↑",
        _ => $"{a}{(pos ? "+" : "-")}"
    };
}

/// <summary>
/// Centralized remappable key, mouse-button (including Mouse 4 / Mouse 5 thumb buttons),
/// and future controller bindings with two slots per action (Secondary empty by default).
/// Persisted under [keybindings] in ExplorerPreferences; UI labels and InputMap sync dynamically.
/// </summary>
internal sealed class KeyBindings
{
    internal const int CurrentSchema = 4;

    internal static readonly BindActionMeta[] Catalog =
    [
        // Movement & Interaction
        new(BindAction.MoveForward,     "Movement & Interaction", "Move forward",            InputBinding.OfKey(Key.W),       "move_up",    InputBinding.OfKey(Key.Up)),
        new(BindAction.MoveBack,        "Movement & Interaction", "Move backward",           InputBinding.OfKey(Key.S),       "move_down",  InputBinding.OfKey(Key.Down)),
        new(BindAction.StrafeLeft,      "Movement & Interaction", "Move / strafe left",      InputBinding.OfKey(Key.A),       "move_left",  InputBinding.OfKey(Key.Left)),
        new(BindAction.StrafeRight,     "Movement & Interaction", "Move / strafe right",     InputBinding.OfKey(Key.D),       "move_right", InputBinding.OfKey(Key.Right)),
        new(BindAction.TurnLeft,        "Movement & Interaction", "Turn left",               InputBinding.OfKey(Key.Q),       "turn_left"),
        new(BindAction.TurnRight,       "Movement & Interaction", "Turn right",              InputBinding.OfKey(Key.E),       "turn_right"),
        new(BindAction.Sprint,          "Movement & Interaction", "Sprint",                  InputBinding.OfKey(Key.Shift),   "sprint"),
        new(BindAction.SprintToggle,    "Movement & Interaction", "Toggle sprint",           InputBinding.OfKey(Key.Capslock)),
        new(BindAction.Interact,        "Movement & Interaction", "Interact / use",          InputBinding.OfKey(Key.Space),   "interact"),

        // Mouse & Quick Menu
        new(BindAction.FreeMouseHold,   "Mouse & Quick Menu",     "Free mouse (hold)",       InputBinding.OfKey(Key.X)),
        new(BindAction.FreeMouseToggle, "Mouse & Quick Menu",     "Free mouse (toggle)",     InputBinding.OfKey(Key.C)),
        new(BindAction.RadialMenu,      "Mouse & Quick Menu",     "Action wheel (hold)",     InputBinding.OfMouse(MouseButton.Middle), null, InputBinding.OfKey(Key.Tab)),
        new(BindAction.ToggleQuickMenu, "Mouse & Quick Menu",     "Toggle quick menu",       InputBinding.OfKey(Key.H),       null,         InputBinding.OfKey(Key.Kp0)),
        new(BindAction.QuickDoubleClick,"Mouse & Quick Menu",     "Quick action (double-click)", InputBinding.None),

        // Exploration & Menus
        new(BindAction.Inventory,       "Exploration & Menus",    "Inventory",               InputBinding.OfKey(Key.I)),
        new(BindAction.Journal,         "Exploration & Menus",    "Quest journal",           InputBinding.OfKey(Key.J),       null,         InputBinding.OfKey(Key.F7)),
        new(BindAction.Automap,         "Exploration & Menus",    "Local map",               InputBinding.OfKey(Key.M)),
        new(BindAction.Rest,            "Exploration & Menus",    "Rest / camp",             InputBinding.OfKey(Key.R)),
        new(BindAction.Wait,            "Exploration & Menus",    "Wait (1 hour)",           InputBinding.OfKey(Key.T)),
        new(BindAction.Transport,       "Exploration & Menus",    "Board / leave transport", InputBinding.OfKey(Key.F)),
        new(BindAction.Party,           "Exploration & Menus",    "Party & formation",       InputBinding.OfKey(Key.F8)),
        new(BindAction.TravelPoints,    "Exploration & Menus",    "Fast travel points",      InputBinding.OfKey(Key.G)),

        // Saves, Combat & View
        new(BindAction.Quicksave,       "Saves, Combat & View",   "Quicksave",               InputBinding.OfKey(Key.F5)),
        new(BindAction.QuickLoad,       "Saves, Combat & View",   "Quick load",              InputBinding.OfKey(Key.F9)),
        new(BindAction.AutoBattle,      "Saves, Combat & View",   "Auto-Battle",             InputBinding.OfKey(Key.U)),
        new(BindAction.ToggleArtwork,   "Saves, Combat & View",   "Switch New / Classic art",InputBinding.OfKey(Key.B)),
        new(BindAction.ToggleScenery,   "Saves, Combat & View",   "Switch Scenery mode",     InputBinding.OfKey(Key.V))
    ];

    private static readonly Dictionary<BindAction, BindActionMeta> MetaByAction =
        Catalog.ToDictionary(m => m.Action);

    private readonly Dictionary<BindAction, (InputBinding Primary, InputBinding Secondary)> _map = new();
    internal event Action? Changed;

    internal KeyBindings() => ResetDefaults(notify: false);

    internal static BindActionMeta MetaOf(BindAction action) => MetaByAction[action];

    internal void ResetDefaults() => ResetDefaults(notify: true);

    private void ResetDefaults(bool notify)
    {
        foreach (var meta in Catalog)
            _map[meta.Action] = (meta.DefaultPrimary, InputBinding.None);
        SyncInputMap();
        if (notify) Changed?.Invoke();
    }

    internal (InputBinding Primary, InputBinding Secondary) Get(BindAction action) =>
        _map.TryGetValue(action, out var pair) ? pair : (InputBinding.None, InputBinding.None);

    internal InputBinding GetSlot(BindAction action, int slot)
    {
        var (p, s) = Get(action);
        return slot == 0 ? p : s;
    }

    internal bool IsExplicitlyBound(InputBinding binding)
    {
        if (binding.IsEmpty) return false;
        foreach (var (_, (p, s)) in _map)
            if (p == binding || s == binding) return true;
        return false;
    }

    private bool IsBoundOutside(InputBinding binding, params BindAction[] ignored)
    {
        if (binding.IsEmpty) return false;
        foreach (var (act, (p, s)) in _map)
        {
            if (Array.IndexOf(ignored, act) >= 0) continue;
            if (p == binding || s == binding) return true;
        }
        return false;
    }

    internal void Set(BindAction action, InputBinding primary, InputBinding? secondary = null)
    {
        var cur = Get(action);
        _map[action] = (primary, secondary ?? cur.Secondary);
        SyncInputMap();
        Changed?.Invoke();
    }

    /// <summary>
    /// Assigns a single slot (0 = Primary, 1 = Secondary), deduplicating any conflicting binding
    /// across all actions so one key or mouse button never double-triggers unexpectedly.
    /// </summary>
    internal void SetSlot(BindAction action, int slot, InputBinding binding, out BindAction? clearedFrom)
    {
        clearedFrom = null;
        if (!binding.IsEmpty)
        {
            foreach (var meta in Catalog)
            {
                var (p, s) = Get(meta.Action);
                bool pHit = p == binding && !(meta.Action == action && slot == 0);
                bool sHit = s == binding && !(meta.Action == action && slot == 1);
                if (pHit || sHit)
                {
                    if (meta.Action != action) clearedFrom = meta.Action;
                    _map[meta.Action] = (pHit ? InputBinding.None : p, sHit ? InputBinding.None : s);
                }
            }
        }
        var cur = Get(action);
        _map[action] = slot == 0 ? (binding, cur.Secondary) : (cur.Primary, binding);
        SyncInputMap();
        Changed?.Invoke();
    }

    private bool LegacyAliasActive(BindAction action, out InputBinding alias)
    {
        alias = InputBinding.None;
        if (!MetaByAction.TryGetValue(action, out var meta) || meta.LegacyAlias is not { } legacy) return false;
        var (p, _) = Get(action);
        if (p != meta.DefaultPrimary) return false;
        if (IsExplicitlyBound(legacy)) return false;
        alias = legacy;
        return true;
    }

    internal bool MatchesPress(BindAction action, InputEvent ev)
    {
        var (p, s) = Get(action);
        if (p.Matches(ev, pressed: true) || s.Matches(ev, pressed: true)) return true;
        return LegacyAliasActive(action, out var alias) && alias.Matches(ev, pressed: true);
    }

    internal bool MatchesRelease(BindAction action, InputEvent ev)
    {
        var (p, s) = Get(action);
        if (p.Matches(ev, pressed: false) || s.Matches(ev, pressed: false)) return true;
        return LegacyAliasActive(action, out var alias) && alias.Matches(ev, pressed: false);
    }

    internal bool IsHeld(BindAction action)
    {
        var (p, s) = Get(action);
        if (p.IsHeld() || s.IsHeld()) return true;
        return LegacyAliasActive(action, out var alias) && alias.IsHeld();
    }

    internal string PrimaryLabel(BindAction action)
    {
        var (p, s) = Get(action);
        return !p.IsEmpty ? p.DisplayName() : !s.IsEmpty ? s.DisplayName() : "—";
    }

    internal string CombinedLabel(BindAction action)
    {
        var (p, s) = Get(action);
        if (p.IsEmpty && s.IsEmpty) return "—";
        if (s.IsEmpty) return p.DisplayName();
        if (p.IsEmpty) return s.DisplayName();
        return $"{p.DisplayName()} / {s.DisplayName()}";
    }

    internal void SyncInputMap()
    {
        foreach (var meta in Catalog)
        {
            if (string.IsNullOrEmpty(meta.InputMapAction)) continue;
            string mapName = meta.InputMapAction;
            if (!InputMap.HasAction(mapName)) InputMap.AddAction(mapName);
            InputMap.ActionEraseEvents(mapName);
            var (p, s) = Get(meta.Action);
            if ((!p.IsJoypad || ExplorerPreferences.ControllerInputEnabled) && p.ToInputEvent() is { } ev1)
                InputMap.ActionAddEvent(mapName, ev1);
            if ((!s.IsJoypad || ExplorerPreferences.ControllerInputEnabled) && s.ToInputEvent() is { } ev2)
                InputMap.ActionAddEvent(mapName, ev2);
            if (LegacyAliasActive(meta.Action, out var alias) && (!alias.IsJoypad || ExplorerPreferences.ControllerInputEnabled) &&
                alias.ToInputEvent() is { } evAlias)
                InputMap.ActionAddEvent(mapName, evAlias);
        }
    }

    internal void LoadFrom(ConfigFile cfg)
    {
        ResetDefaults(notify: false);
        if (!cfg.HasSection("keybindings")) return;
        int schema = cfg.GetValue("keybindings", "schema", 1).AsInt32();
        foreach (var meta in Catalog)
        {
            string k1 = meta.Action.ToString();
            string k2 = k1 + "_alt";
            var cur = Get(meta.Action);
            var p = cfg.HasSectionKey("keybindings", k1)
                ? InputBinding.Parse(cfg.GetValue("keybindings", k1).AsString()) : cur.Primary;
            var s = cfg.HasSectionKey("keybindings", k2)
                ? InputBinding.Parse(cfg.GetValue("keybindings", k2).AsString()) : cur.Secondary;
            // Schema < 2: migrate legacy Alt default (conflicted with Alt+Tab on Windows) to X.
            if (schema < 2 && meta.Action == BindAction.FreeMouseHold && p == InputBinding.OfKey(Key.Alt))
                p = InputBinding.OfKey(Key.X);
            // Schema < 3: clear legacy pre-filled secondary defaults so Slot 2 starts empty by default.
            if (schema < 3)
            {
                if (meta.Action == BindAction.RadialMenu && p == InputBinding.OfKey(Key.Tab) && s == InputBinding.OfMouse(MouseButton.Middle))
                {
                    p = InputBinding.OfMouse(MouseButton.Middle);
                    s = InputBinding.None;
                }
                else if (meta.Action == BindAction.ToggleQuickMenu && s == InputBinding.OfKey(Key.Kp0))
                    s = InputBinding.None;
                else if (meta.Action == BindAction.Quicksave && s == InputBinding.OfKey(Key.Kp5))
                    s = InputBinding.None;
                else if (meta.Action == BindAction.Journal && s == InputBinding.OfKey(Key.F7))
                    s = InputBinding.None;
            }
            _map[meta.Action] = (p, s);
        }
        // Schema < 4: Wait moved from Key5 to T (freeing 1-6 for party portrait selection)
        // and Transport moved from T to F. Migrate untouched defaults without clobbering custom binds.
        if (schema < 4)
        {
            var (waitP, waitS) = Get(BindAction.Wait);
            var (transP, transS) = Get(BindAction.Transport);
            bool defaultWait = waitP == InputBinding.OfKey(Key.Key5);
            bool defaultTrans = transP == InputBinding.OfKey(Key.T);
            bool fUsedElsewhere = IsBoundOutside(InputBinding.OfKey(Key.F), BindAction.Transport);
            bool tUsedElsewhere = IsBoundOutside(InputBinding.OfKey(Key.T), BindAction.Transport, BindAction.Wait);

            if (defaultTrans && !fUsedElsewhere)
            {
                transP = InputBinding.OfKey(Key.F);
                _map[BindAction.Transport] = (transP, transS);
            }
            if (defaultWait && !tUsedElsewhere && transP != InputBinding.OfKey(Key.T) && transS != InputBinding.OfKey(Key.T))
            {
                waitP = InputBinding.OfKey(Key.T);
                _map[BindAction.Wait] = (waitP, waitS);
            }
        }
        SyncInputMap();
    }

    internal void SaveTo(ConfigFile cfg)
    {
        cfg.SetValue("keybindings", "schema", CurrentSchema);
        foreach (var meta in Catalog)
        {
            var (p, s) = Get(meta.Action);
            string k1 = meta.Action.ToString();
            cfg.SetValue("keybindings", k1, p.Serialize());
            cfg.SetValue("keybindings", k1 + "_alt", s.Serialize());
        }
    }
}

/// <summary>
/// Modal input listener for remapping keys, mouse buttons (including Mouse 4 / Mouse 5 thumb buttons),
/// and gamepad buttons/axes. Intercepts at the top of _Input before exploration or menu hotkeys run.
/// </summary>
internal static class KeybindCapture
{
    private static Control? _modal;
    private static Label? _hintLabel;
    private static Action<InputBinding>? _onBound;
    private static Action? _onCancel;

    internal static bool Active => _modal != null && GodotObject.IsInstanceValid(_modal);

    internal static void Begin(Control host, string actionLabel, int slotIndex, InputBinding current,
        Action<InputBinding> onBound, Action onCancel)
    {
        Cancel();
        _onBound = onBound;
        _onCancel = onCancel;

        var modal = new ColorRect
        {
            Name = "KeybindCaptureModal",
            Color = new Color(0.02f, 0.024f, 0.02f, 0.74f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            ZIndex = 140
        };
        host.AddChild(modal);
        modal.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        modal.TreeExited += () =>
        {
            if (_modal == modal)
            {
                _modal = null;
                _hintLabel = null;
                _onBound = null;
                _onCancel = null;
            }
        };
        _modal = modal;

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        modal.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        const int mw = 496, mh = 232;
        var frame = new Control { CustomMinimumSize = new Vector2(mw, mh), MouseFilter = Control.MouseFilterEnum.Stop };
        center.AddChild(frame);
        var panel = StoneUi.Panel(frame, 0, 0, mw, mh, inset: false, brass: true);

        string slotName = slotIndex == 0 ? GameText.T("Primary") : GameText.T("Secondary");
        StoneUi.Heading(panel, "Bind input", 20, 14, mw - 40, 26, 14, StoneUi.Amber);
        StoneUi.Rule(panel, 20, 44, mw - 40);

        var well = StoneUi.Well(panel, 20, 54, mw - 40, 110);
        StoneUi.Body(well, $"{GameText.T(actionLabel)}   ·   {slotName}", 14, 10, mw - 68, 22, 14, StoneUi.Ivory,
            wrap: false, align: HorizontalAlignment.Center, valign: VerticalAlignment.Center, translate: false);
        StoneUi.Body(well, "Press any key, mouse button, or gamepad button…", 14, 34, mw - 68, 22, 13, StoneUi.Amber,
            align: HorizontalAlignment.Center, valign: VerticalAlignment.Center);
        _hintLabel = StoneUi.Body(well, "Supports keyboard, mouse thumb buttons (M4 / M5), MMB, RMB, or controller.",
            14, 58, mw - 68, 26, 11, StoneUi.Muted, align: HorizontalAlignment.Center, valign: VerticalAlignment.Center);
        string curText = current.IsEmpty ? GameText.T("Unbound") : current.MenuLabel();
        StoneUi.Body(well, $"{GameText.T("Current")}: {curText}", 14, 86, mw - 68, 18, 11, StoneUi.Muted,
            wrap: false, align: HorizontalAlignment.Center, translate: false);

        StoneUi.BarButton(panel, "Clear   Del", 20, mh - 52, 212, 38, () => Commit(InputBinding.None), name: "ClearKeybind");
        StoneUi.BarButton(panel, "Cancel   Esc", mw - 232, mh - 52, 212, 38, Cancel, name: "CancelKeybind", accent: true);
    }

    internal static void Cancel()
    {
        var cb = _onCancel;
        CloseModal();
        cb?.Invoke();
    }

    private static void Commit(InputBinding binding)
    {
        var cb = _onBound;
        CloseModal();
        cb?.Invoke(binding);
    }

    private static void CloseModal()
    {
        var m = _modal;
        _modal = null;
        _hintLabel = null;
        _onBound = null;
        _onCancel = null;
        if (m != null && GodotObject.IsInstanceValid(m)) m.QueueFree();
    }

    private static bool IsReservedKey(Key key) => key is
        Key.None or Key.Unknown or Key.Meta or Key.Menu or Key.Print or Key.Pause or
        Key.Numlock or Key.Scrolllock or Key.F10 or Key.F11 or Key.F12;

    internal static bool Handle(InputEvent ev)
    {
        if (!Active) return false;
        if (ev is InputEventMouseMotion) return false;

        if (ev is InputEventKey key)
        {
            if (!key.Pressed || key.Echo) return true;
            if (key.Keycode == Key.Escape) { Cancel(); return true; }
            if (key.Keycode == Key.Delete) { Commit(InputBinding.None); return true; }
            if (IsReservedKey(key.Keycode))
            {
                if (_hintLabel != null && GodotObject.IsInstanceValid(_hintLabel))
                {
                    _hintLabel.Text = GameText.T("That key is reserved by the system. Choose another input.");
                    _hintLabel.AddThemeColorOverride("font_color", StoneUi.Warn);
                }
                return true;
            }
            Commit(InputBinding.OfKey(key.Keycode));
            return true;
        }

        if (ev is InputEventMouseButton mb)
        {
            // Left mouse clicks are routed normally so Clear / Cancel buttons inside the capture modal work.
            if (mb.ButtonIndex == MouseButton.Left) return false;
            if (mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.WheelLeft or MouseButton.WheelRight)
                return true;
            if (!mb.Pressed) return true;
            if (mb.ButtonIndex is MouseButton.Xbutton1 or MouseButton.Xbutton2 or MouseButton.Middle or MouseButton.Right)
            {
                Commit(InputBinding.OfMouse(mb.ButtonIndex));
                return true;
            }
            return true;
        }

        if (ev is InputEventJoypadButton jb)
        {
            if (!ExplorerPreferences.ControllerInputEnabled) return true;
            if (!jb.Pressed) return true;
            Commit(InputBinding.OfJoyButton(jb.ButtonIndex));
            return true;
        }

        if (ev is InputEventJoypadMotion jm)
        {
            if (!ExplorerPreferences.ControllerInputEnabled) return true;
            if (MathF.Abs(jm.AxisValue) >= 0.65f)
            {
                Commit(InputBinding.OfJoyAxis(jm.Axis, jm.AxisValue >= 0f));
                return true;
            }
            return true;
        }

        return false;
    }
}
