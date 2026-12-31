using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// Lightweight, pragmatic gamepad controller attached at the CampaignHost root so it covers
/// Language Selection, Title Menu, Character Creation, and Expedition seamlessly.
/// - Exploration: native analog walk/strafe (3D & 2D), smooth 3D look / 2D zoom, LB hold radial wheel,
///   and standard action defaults (yielding to explicit user KeyBindings).
/// - Menus / Combat / Inventory / Traders / Chests: top-layer steel-dagger virtual cursor (zero OS WarpMouse),
///   Right-Stick scrolling, and sticky X/A item pick-up & drop with full DragStarted/FULL-badge parity.
/// - Hard-Disable Gate: when ExplorerPreferences.ControllerInputEnabled == false, swallows all joypad events
///   at root before Godot's built-in ui_* InputMap can react and never polls joypad hardware.
/// </summary>
internal sealed partial class GamepadController : Node
{
    private const float ActivateAxisThreshold = 0.30f;
    private const float MoveDeadzone = 0.22f;
    private const float LookDeadzone = 0.20f;
    private const float CursorDeadzone = 0.18f;
    private const float ScrollDeadzone = 0.25f;
    private const float RadialDeadzone = 0.32f;
    private const float TriggerPressThreshold = 0.55f;
    private const float TriggerReleaseThreshold = 0.25f;
    private const float BaseCursorSpeed = 560f;
    private const float LookYawSpeed = 2.35f;
    private const float LookPitchSpeed = 1.65f;
    private const float Zoom2DSpeed = 1.15f;

    internal static GamepadController? Instance { get; private set; }
    internal static bool GamepadModeActive { get; private set; }
    internal static event Action<bool>? ModeChanged;

    private CampaignHost? _host;
    private CanvasLayer? _cursorLayer;
    private CursorOverlay? _cursorCanvas;

    // Tracked input from InputEventJoypad* (enables deterministic PushInput tests and immediate response)
    private readonly Dictionary<(int Device, JoyAxis Axis), float> _eventAxes = new();
    private readonly Dictionary<(int Device, JoyButton Button), bool> _eventButtons = new();

    private int _dispatchingSynthetic;
    private Vector2 _cursorPos = new(480f, 300f);
    private Vector2 _lastRealMousePos;
    private bool _hasRealMousePos;
    private bool _cursorInitialized;
    private bool _virtualCursorVisible;
    private bool _hidOsCursor;
    private bool _syntheticLeftHeld;
    private bool _syntheticRightHeld;
    private bool _lbRadialActive;
    private bool _ltHeld;
    private bool _rtHeld;
    private double _scrollAccum;
    private string _lastObservedPage = "";
    private bool _wasInContextMenu;

    // Sticky item pick-up / drop state
    private string? _carrySlotKey;
    private Texture2D? _carryTexture;
    private string _carrySourcePage = "";
    private InventoryCell? _carrySourceCell;
    private bool _carryHoverValid;

    // Cached per-frame analog exploration movement (read by Expedition and House)
    private Vector2 _exploreMove;
    private Vector2 _exploreMove2D;

    internal Vector2 VirtualCursorPosition => _cursorPos;
    internal bool VirtualCursorVisible => _virtualCursorVisible;
    internal bool CarryingItem => !string.IsNullOrEmpty(_carrySlotKey);
    internal string? CarriedSlotKey => _carrySlotKey;

    internal static Vector2 MoveVector() =>
        ExplorerPreferences.ControllerInputEnabled && Instance != null ? Instance._exploreMove : Vector2.Zero;

    internal static Vector2I MoveVector2D()
    {
        if (!ExplorerPreferences.ControllerInputEnabled || Instance == null) return Vector2I.Zero;
        var v = Instance._exploreMove2D;
        return new Vector2I(
            MathF.Abs(v.X) >= 0.30f ? MathF.Sign(v.X) : 0,
            MathF.Abs(v.Y) >= 0.30f ? MathF.Sign(v.Y) : 0);
    }

    internal static bool IsMoveHeld() =>
        ExplorerPreferences.ControllerInputEnabled && Instance != null && Instance._exploreMove.LengthSquared() > 0.01f;

    internal static void ApplyEnabledState()
    {
        if (!ExplorerPreferences.ControllerInputEnabled)
            Instance?.ForceDisable();
    }

    public override void _Ready()
    {
        Instance = this;
        ProcessPriority = -100;
        ProcessMode = ProcessModeEnum.Always;
        _host = GetParent() as CampaignHost;
        Input.JoyConnectionChanged += OnJoyConnectionChanged;

        _cursorLayer = new CanvasLayer
        {
            Name = "GamepadCursorLayer",
            Layer = 128,
            Visible = false
        };
        AddChild(_cursorLayer);

        _cursorCanvas = new CursorOverlay(this)
        {
            Name = "GamepadVirtualCursor",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _cursorLayer.AddChild(_cursorCanvas);
        _cursorCanvas.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    public override void _ExitTree()
    {
        Input.JoyConnectionChanged -= OnJoyConnectionChanged;
        ForceDisable();
        if (Instance == this) Instance = null;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut || what == NotificationWMWindowFocusOut)
        {
            ClearTransientInputs();
        }
    }

    private void OnJoyConnectionChanged(long device, bool connected)
    {
        if (!connected)
            PurgeDevice((int)device);
    }

    private void PurgeDevice(int device)
    {
        var removeAxes = new List<(int, JoyAxis)>();
        foreach (var k in _eventAxes.Keys)
            if (k.Device == device) removeAxes.Add(k);
        foreach (var k in removeAxes) _eventAxes.Remove(k);

        var removeBtns = new List<(int, JoyButton)>();
        foreach (var k in _eventButtons.Keys)
            if (k.Device == device) removeBtns.Add(k);
        foreach (var k in removeBtns) _eventButtons.Remove(k);
    }

    private void ClearTransientInputs()
    {
        _eventAxes.Clear();
        _eventButtons.Clear();
        _exploreMove = Vector2.Zero;
        _exploreMove2D = Vector2.Zero;
        _ltHeld = false;
        _rtHeld = false;
        _scrollAccum = 0;
        ReleaseSyntheticMouseButtons();
        if (_lbRadialActive)
        {
            _lbRadialActive = false;
            var exp = ActiveExpedition;
            if (exp != null && exp.RadialOpen) exp.CloseRadialMenu(execute: false);
        }
    }

    internal void ForceDisable()
    {
        ClearTransientInputs();
        EndStickyCarry();
        SetVirtualCursorVisible(false);
        SetGamepadMode(false);
    }

    private Expedition? ActiveExpedition =>
        _host?.ActiveExpedition is { } exp && GodotObject.IsInstanceValid(exp) ? exp : null;

    private ExplorerPreferences? ActivePreferences =>
        ActiveExpedition?.ActivePreferences ?? ExplorerPreferences.ActiveSession;

    private float Sensitivity =>
        Math.Clamp(ActivePreferences?.ControllerSensitivity ?? 1f, 0.35f, 2.5f);

    private bool InvertLook => ActivePreferences?.Invert ?? false;

    private bool IsInExploration(Expedition? exp) =>
        exp != null && exp.CanExploreWithGamepad;

    private bool ShouldUseVirtualCursor(Expedition? exp)
    {
        if (!ExplorerPreferences.ControllerInputEnabled || !GamepadModeActive) return false;
        if (KeybindCapture.Active) return false;
        if (exp == null) return true; // Language picker, Title menu, Options, Load, Character creation
        if (exp.IsStorySequence) return false;
        if (exp.RadialOpen) return false;
        return !exp.CanExploreWithGamepad;
    }

    internal void SetVirtualCursorPositionForTest(Vector2 pos)
    {
        var viewSize = GetViewport().GetVisibleRect().Size;
        _cursorPos = new Vector2(
            Math.Clamp(pos.X, 0f, Math.Max(1f, viewSize.X - 1f)),
            Math.Clamp(pos.Y, 0f, Math.Max(1f, viewSize.Y - 1f)));
        _cursorInitialized = true;
        if (_virtualCursorVisible)
        {
            PushSyntheticMouseMotion(_cursorPos, Vector2.Zero);
            UpdateCarryHoverState();
            _cursorCanvas?.QueueRedraw();
        }
    }

    private void SetGamepadMode(bool active)
    {
        if (GamepadModeActive == active) return;
        GamepadModeActive = active;
        if (!active)
        {
            ReleaseSyntheticMouseButtons();
            EndStickyCarry();
            SetVirtualCursorVisible(false);
            if (_lbRadialActive)
            {
                _lbRadialActive = false;
                var exp = ActiveExpedition;
                if (exp != null && exp.RadialOpen) exp.CloseRadialMenu(execute: false);
            }
        }
        ModeChanged?.Invoke(active);
    }

    private void SetVirtualCursorVisible(bool visible)
    {
        if (_virtualCursorVisible == visible) return;
        _virtualCursorVisible = visible;
        if (_cursorLayer != null && GodotObject.IsInstanceValid(_cursorLayer))
            _cursorLayer.Visible = visible;

        if (visible)
        {
            var view = GetViewport();
            var viewSize = view.GetVisibleRect().Size;
            if (!_cursorInitialized)
            {
                var mouse = view.GetMousePosition();
                bool mouseValid = mouse.X > 1f && mouse.Y > 1f && mouse.X < viewSize.X - 1f && mouse.Y < viewSize.Y - 1f;
                _cursorPos = mouseValid ? mouse : viewSize * 0.5f;
                _cursorInitialized = true;
            }
            else
            {
                _cursorPos = new Vector2(
                    Math.Clamp(_cursorPos.X, 0f, Math.Max(1f, viewSize.X - 1f)),
                    Math.Clamp(_cursorPos.Y, 0f, Math.Max(1f, viewSize.Y - 1f)));
            }
            if (DisplayServer.GetName() != "headless" && Input.MouseMode == Input.MouseModeEnum.Visible)
            {
                Input.MouseMode = Input.MouseModeEnum.Hidden;
                _hidOsCursor = true;
            }
            PushSyntheticMouseMotion(_cursorPos, Vector2.Zero);
            _cursorCanvas?.QueueRedraw();
        }
        else
        {
            ReleaseSyntheticMouseButtons();
            if (_hidOsCursor)
            {
                _hidOsCursor = false;
                if (DisplayServer.GetName() != "headless")
                {
                    var exp = ActiveExpedition;
                    if (exp != null && exp.CanExploreWithGamepad && exp.InFirstPerson)
                        exp.RefreshPointerMode();
                    else
                        Input.MouseMode = Input.MouseModeEnum.Visible;
                }
            }
        }
    }

    public override void _Input(InputEvent input)
    {
        if (_dispatchingSynthetic > 0) return;

        // 1. Airtight hard-disable gate: swallow ALL joypad input before Godot's built-in ui_* or any node sees it.
        if (!ExplorerPreferences.ControllerInputEnabled)
        {
            if (input is InputEventJoypadButton or InputEventJoypadMotion)
            {
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        if (input is InputEventMouseMotion mmTrack)
        {
            _lastRealMousePos = mmTrack.Position;
            _hasRealMousePos = true;
        }

        // 1b. Explicit user QuickDoubleClick binding (KB, mouse thumb button, or joypad when enabled) in menus/overlays.
        if (!KeybindCapture.Active && GetViewport().GuiGetFocusOwner() is not LineEdit &&
            ActivePreferences?.Bindings is { } quickBinds)
        {
            bool modConflict = input is InputEventKey qk && ((qk.CtrlPressed && qk.Keycode != Key.Ctrl) || (qk.AltPressed && qk.Keycode != Key.Alt));
            if (!modConflict && quickBinds.MatchesPress(BindAction.QuickDoubleClick, input))
            {
                var expQuick = ActiveExpedition;
                bool inMenuContext = expQuick == null || (!expQuick.CanExploreWithGamepad && !expQuick.IsStorySequence && !expQuick.RadialOpen);
                if (inMenuContext)
                {
                    bool fromPad = input is InputEventJoypadButton or InputEventJoypadMotion;
                    if (fromPad)
                    {
                        SetGamepadMode(true);
                        SetVirtualCursorVisible(ShouldUseVirtualCursor(expQuick));
                    }
                    else
                    {
                        SetGamepadMode(false);
                    }
                    TriggerQuickDoubleClick(useVirtualCursor: fromPad);
                    GetViewport().SetInputAsHandled();
                    return;
                }
            }
        }

        if (!ExplorerPreferences.ControllerInputEnabled)
            return;

        // 2. Real KB/M input seamlessly switches back out of Gamepad Mode.
        if (input is InputEventKey { Pressed: true } || input is InputEventMouseButton { Pressed: true })
        {
            SetGamepadMode(false);
            return;
        }
        if (input is InputEventMouseMotion mm && mm.Relative.LengthSquared() >= 9f)
        {
            SetGamepadMode(false);
            return;
        }

        // 3. Only handle joypad events from here on.
        if (input is not (InputEventJoypadButton or InputEventJoypadMotion))
            return;

        // Track live event values (works for both real hardware and automated PushInput tests).
        if (input is InputEventJoypadMotion jm)
        {
            _eventAxes[(jm.Device, jm.Axis)] = jm.AxisValue;
            if (MathF.Abs(jm.AxisValue) >= ActivateAxisThreshold)
                SetGamepadMode(true);
            else if (!GamepadModeActive)
            {
                // Ignore drift below activation threshold and block Godot built-in ui_* drift.
                GetViewport().SetInputAsHandled();
                return;
            }

            if (KeybindCapture.Active) return;

            var exp = ActiveExpedition;
            var binds = ActivePreferences?.Bindings;
            // If explicitly bound in KeyBindings during exploration, let Expedition._Input process it.
            if (IsInExploration(exp) && binds != null &&
                (binds.IsExplicitlyBound(InputBinding.OfJoyAxis(jm.Axis, true)) ||
                 binds.IsExplicitlyBound(InputBinding.OfJoyAxis(jm.Axis, false))))
            {
                return;
            }

            // Edge-triggered LT / RT party portrait cycling during exploration.
            if (IsInExploration(exp) && (jm.Axis == JoyAxis.TriggerLeft || jm.Axis == JoyAxis.TriggerRight))
            {
                HandleExploreTrigger(exp!, jm.Axis, jm.AxisValue);
            }

            // Swallow joypad motion so Godot's built-in ui_* focus system never collides with stick movement/cursor.
            GetViewport().SetInputAsHandled();
            return;
        }

        if (input is InputEventJoypadButton jb)
        {
            _eventButtons[(jb.Device, jb.ButtonIndex)] = jb.Pressed;
            if (jb.Pressed)
                SetGamepadMode(true);
            else if (!GamepadModeActive)
            {
                GetViewport().SetInputAsHandled();
                return;
            }

            if (KeybindCapture.Active) return;

            var exp = ActiveExpedition;

            // Active Radial Action Wheel takes top priority while open.
            if (exp != null && exp.RadialOpen)
            {
                HandleRadialButton(exp, jb);
                GetViewport().SetInputAsHandled();
                return;
            }

            // Exploration mode vs Virtual Cursor / Menu mode.
            if (IsInExploration(exp))
            {
                var binds = exp!.ActivePreferences.Bindings;
                if (binds.IsExplicitlyBound(InputBinding.OfJoyButton(jb.ButtonIndex)))
                {
                    // Yield to explicit user KeyBindings in Expedition._Input.
                    return;
                }
                HandleExploreButton(exp, jb);
                GetViewport().SetInputAsHandled();
                return;
            }

            // Menu / Combat / Title / Language Picker / Character Creation / Context Menu mode.
            if (exp == null || !exp.IsStorySequence)
            {
                SetVirtualCursorVisible(ShouldUseVirtualCursor(exp));
                HandleMenuButton(exp, jb);
            }
            GetViewport().SetInputAsHandled();
        }
    }

    private void HandleExploreTrigger(Expedition exp, JoyAxis axis, float rawValue)
    {
        if (axis == JoyAxis.TriggerLeft)
        {
            if (!_ltHeld && rawValue >= TriggerPressThreshold)
            {
                _ltHeld = true;
                exp.GamepadCycleParty(-1);
            }
            else if (_ltHeld && rawValue <= TriggerReleaseThreshold)
            {
                _ltHeld = false;
            }
        }
        else if (axis == JoyAxis.TriggerRight)
        {
            if (!_rtHeld && rawValue >= TriggerPressThreshold)
            {
                _rtHeld = true;
                exp.GamepadCycleParty(+1);
            }
            else if (_rtHeld && rawValue <= TriggerReleaseThreshold)
            {
                _rtHeld = false;
            }
        }
    }

    private void HandleRadialButton(Expedition exp, InputEventJoypadButton jb)
    {
        if (jb.ButtonIndex == JoyButton.LeftShoulder && !jb.Pressed && _lbRadialActive)
        {
            _lbRadialActive = false;
            exp.CloseRadialMenu(execute: true);
            return;
        }
        if (jb.ButtonIndex == JoyButton.B && jb.Pressed)
        {
            _lbRadialActive = false;
            exp.CloseRadialMenu(execute: false);
            return;
        }
        if (jb.ButtonIndex == JoyButton.A && jb.Pressed)
        {
            _lbRadialActive = false;
            exp.CloseRadialMenu(execute: true);
        }
    }

    private void HandleExploreButton(Expedition exp, InputEventJoypadButton jb)
    {
        if (jb.ButtonIndex == JoyButton.LeftShoulder)
        {
            if (jb.Pressed)
            {
                _lbRadialActive = true;
                exp.OpenRadialMenu(fromGamepad: true);
            }
            return;
        }

        if (!jb.Pressed) return;

        switch (jb.ButtonIndex)
        {
            case JoyButton.A:
                exp.GamepadInteract();
                break;
            case JoyButton.B:
                if (exp.Page == "context") exp.GamepadCloseContext();
                break;
            case JoyButton.X:
                exp.GamepadOpenInventory();
                break;
            case JoyButton.Y:
                exp.GamepadOpenAutomap();
                break;
            case JoyButton.RightShoulder:
                exp.OpenFacingContext();
                break;
            case JoyButton.LeftStick:
                exp.GamepadToggleSprint();
                break;
            case JoyButton.Start:
                exp.GamepadOpenMenu();
                break;
            case JoyButton.Back:
                exp.GamepadToggleJournal();
                break;
        }
    }

    private void HandleMenuButton(Expedition? exp, InputEventJoypadButton jb)
    {
        switch (jb.ButtonIndex)
        {
            case JoyButton.A:
                if (jb.Pressed)
                {
                    if (CarryingItem)
                    {
                        TryDropCarriedItemAt(_cursorPos);
                        return;
                    }
                    _syntheticLeftHeld = true;
                    PushSyntheticMouseButton(MouseButton.Left, true, _cursorPos);
                }
                else if (_syntheticLeftHeld)
                {
                    _syntheticLeftHeld = false;
                    PushSyntheticMouseButton(MouseButton.Left, false, _cursorPos);
                }
                break;

            case JoyButton.Y:
                if (jb.Pressed)
                {
                    _syntheticRightHeld = true;
                    PushSyntheticMouseButton(MouseButton.Right, true, _cursorPos);
                }
                else if (_syntheticRightHeld)
                {
                    _syntheticRightHeld = false;
                    PushSyntheticMouseButton(MouseButton.Right, false, _cursorPos);
                }
                break;

            case JoyButton.X:
                if (!jb.Pressed) return;
                if (CarryingItem)
                    TryDropCarriedItemAt(_cursorPos);
                else
                    TryPickUpItemAt(_cursorPos, exp?.Page ?? "");
                break;

            case JoyButton.B:
                if (!jb.Pressed) return;
                if (CarryingItem)
                {
                    EndStickyCarry();
                    return;
                }
                if (KeybindCapture.Active)
                {
                    KeybindCapture.Cancel();
                    return;
                }
                PushSyntheticKeyTap(Key.Escape);
                break;

            case JoyButton.Start:
                if (!jb.Pressed) return;
                if (exp != null && exp.Page == "explore-menu")
                {
                    if (CarryingItem) EndStickyCarry();
                    PushSyntheticKeyTap(Key.Escape);
                }
                break;

            case JoyButton.RightStick:
                if (!jb.Pressed) return;
                if (ActivePreferences?.Bindings is { } r3Binds &&
                    r3Binds.IsExplicitlyBound(InputBinding.OfJoyButton(JoyButton.RightStick)) &&
                    !r3Binds.MatchesPress(BindAction.QuickDoubleClick, jb))
                    return;
                TriggerQuickDoubleClick(useVirtualCursor: true);
                break;

            case JoyButton.LeftShoulder:
            case JoyButton.RightShoulder:
                if (!jb.Pressed || exp == null || exp.SubModalActive) return;
                if (jb.ButtonIndex == JoyButton.RightShoulder && exp.Page == "context")
                {
                    exp.GamepadCloseContext();
                    return;
                }
                int dir = jb.ButtonIndex == JoyButton.LeftShoulder ? -1 : 1;
                if (exp.InPartyMenu && exp.Page != "")
                    exp.GamepadStepMenuTab(dir);
                else if (exp.IsPortraitRailPage)
                    exp.GamepadCycleParty(dir);
                break;
        }
    }

    public override void _Process(double delta)
    {
        if (!ExplorerPreferences.ControllerInputEnabled)
        {
            _exploreMove = Vector2.Zero;
            _exploreMove2D = Vector2.Zero;
            if (_virtualCursorVisible) SetVirtualCursorVisible(false);
            if (CarryingItem) EndStickyCarry();
            return;
        }

        var exp = ActiveExpedition;
        string currentPage = exp?.Page ?? "";

        // Auto-cancel sticky item carry whenever the page/overlay changes or disappears.
        if (CarryingItem && (currentPage != _carrySourcePage || !GamepadModeActive || IsInExploration(exp)))
            EndStickyCarry();

        // Center virtual cursor neatly onto the context menu when RB opens ExplorationActions.
        bool inContext = currentPage == "context";
        if (inContext && !_wasInContextMenu && GamepadModeActive && exp != null)
        {
            if (exp.FindChild("ExplorationActions", false, false) is Control ctx && ctx.IsVisibleInTree())
            {
                var firstBtn = FindFirstVisibleButton(ctx);
                _cursorPos = firstBtn != null ? firstBtn.GetGlobalRect().GetCenter() : ctx.GetGlobalRect().GetCenter();
                _cursorInitialized = true;
            }
        }
        _wasInContextMenu = inContext;
        _lastObservedPage = currentPage;

        // Read live analog sticks & D-Pad (merges real connected joypads + PushInput event state).
        var rawLeft = ReadLeftStick();
        var rawRight = ReadRightStick();
        var dpad = ReadDpad();

        // Activate Gamepad Mode if a real connected controller stick moves past threshold while idle.
        if (!GamepadModeActive)
        {
            if (rawLeft.Length() >= ActivateAxisThreshold || rawRight.Length() >= ActivateAxisThreshold || dpad != Vector2.Zero)
                SetGamepadMode(true);
            else
            {
                _exploreMove = Vector2.Zero;
                _exploreMove2D = Vector2.Zero;
                return;
            }
        }

        bool useCursor = ShouldUseVirtualCursor(exp);
        SetVirtualCursorVisible(useCursor);
        if (useCursor && DisplayServer.GetName() != "headless" && Input.MouseMode == Input.MouseModeEnum.Visible)
        {
            Input.MouseMode = Input.MouseModeEnum.Hidden;
            _hidOsCursor = true;
        }

        // 1. Radial Action Wheel open via gamepad.
        if (exp != null && exp.RadialOpen)
        {
            _exploreMove = Vector2.Zero;
            _exploreMove2D = Vector2.Zero;
            var aim = rawLeft.LengthSquared() >= rawRight.LengthSquared() ? rawLeft : rawRight;
            if (aim.Length() < RadialDeadzone && dpad != Vector2.Zero) aim = dpad;
            exp.UpdateRadialFromStick(aim.Length() >= RadialDeadzone ? aim : Vector2.Zero);
            // Failsafe: if LB was released while focus shifted or without an event, close cleanly.
            if (_lbRadialActive && !IsButtonHeld(JoyButton.LeftShoulder))
            {
                _lbRadialActive = false;
                exp.CloseRadialMenu(execute: true);
            }
            return;
        }

        // 2. Active Exploration (3D first-person or 2D interior/overworld).
        if (exp != null && exp.CanExploreWithGamepad)
        {
            // Left Stick (radial deadzone 0.22) + D-Pad
            var stickMove = ApplyRadialDeadzone(rawLeft, MoveDeadzone);
            var combined = stickMove.LengthSquared() > 0.0001f ? stickMove : dpad;
            if (combined.Length() > 1f) combined = combined.Normalized();

            // Expedition expects +Y = forward/up, -Y = back/down; House expects screen-space -Y = up, +Y = down.
            _exploreMove = new Vector2(combined.X, -combined.Y);
            _exploreMove2D = combined;

            // Right Stick (deadzone 0.20, quadratic curve, scaled by ControllerSensitivity)
            var lookStick = ApplyRadialDeadzone(rawRight, LookDeadzone);
            if (lookStick.LengthSquared() > 0.0001f)
            {
                float mag = lookStick.Length();
                var curved = lookStick.Normalized() * (mag * mag);
                float dt = (float)Math.Clamp(delta, 0.0, 0.1);
                float sens = Sensitivity;
                if (exp.InFirstPerson)
                {
                    float yaw = curved.X * LookYawSpeed * sens * dt;
                    float pitch = curved.Y * (InvertLook ? 1f : -1f) * LookPitchSpeed * sens * dt;
                    exp.ApplyGamepadLook(yaw, pitch);
                }
                else if (exp.In2DOverworld && MathF.Abs(curved.Y) > 0.01f)
                {
                    exp.ApplyGamepadZoom2D(-curved.Y * Zoom2DSpeed * sens * dt);
                }
            }

            // Poll hardware LT/RT triggers for physical controllers where continuous polling helps edge detection.
            var binds = exp.ActivePreferences.Bindings;
            if (!binds.IsExplicitlyBound(InputBinding.OfJoyAxis(JoyAxis.TriggerLeft, true)))
                HandleExploreTrigger(exp, JoyAxis.TriggerLeft, ReadAxis(JoyAxis.TriggerLeft));
            if (!binds.IsExplicitlyBound(InputBinding.OfJoyAxis(JoyAxis.TriggerRight, true)))
                HandleExploreTrigger(exp, JoyAxis.TriggerRight, ReadAxis(JoyAxis.TriggerRight));
            return;
        }

        // 3. Menus / Combat / Title / Character Creation (Virtual Cursor + Right Stick Scroll).
        _exploreMove = Vector2.Zero;
        _exploreMove2D = Vector2.Zero;
        if (!useCursor) return;

        float stepDt = (float)Math.Clamp(delta, 0.0, 0.1);
        var cursorStick = ApplyRadialDeadzone(rawLeft, CursorDeadzone);
        Vector2 moveDir;
        if (cursorStick.LengthSquared() > 0.0001f)
        {
            float m = cursorStick.Length();
            // Smooth blend of linear + quadratic curve so small nudges are ultra-precise and full tilt is brisk.
            float speedCurve = m * (0.35f + 0.65f * m);
            moveDir = cursorStick.Normalized() * speedCurve;
        }
        else if (dpad != Vector2.Zero)
        {
            moveDir = dpad.Normalized() * 0.72f;
        }
        else
        {
            moveDir = Vector2.Zero;
        }

        if (moveDir.LengthSquared() > 0.0001f)
        {
            var viewSize = GetViewport().GetVisibleRect().Size;
            float resScale = Math.Max(0.75f, viewSize.X / 960f);
            float precision = (ReadAxis(JoyAxis.TriggerLeft) >= 0.40f || IsInteractiveAt(_cursorPos)) ? 0.55f : 1f;
            var deltaPx = moveDir * BaseCursorSpeed * Sensitivity * resScale * precision * stepDt;
            var nextPos = new Vector2(
                Math.Clamp(_cursorPos.X + deltaPx.X, 0f, Math.Max(1f, viewSize.X - 1f)),
                Math.Clamp(_cursorPos.Y + deltaPx.Y, 0f, Math.Max(1f, viewSize.Y - 1f)));
            var moved = nextPos - _cursorPos;
            if (moved.LengthSquared() > 0.01f)
            {
                _cursorPos = nextPos;
                PushSyntheticMouseMotion(_cursorPos, moved);
                if (CarryingItem) UpdateCarryHoverState();
                _cursorCanvas?.QueueRedraw();
            }
        }

        // Right Stick Y scrolls lists/logs/backpacks/word-lists cleanly at comfortable cadence.
        float scrollY = rawRight.Y;
        if (MathF.Abs(scrollY) >= ScrollDeadzone)
        {
            float mag = (MathF.Abs(scrollY) - ScrollDeadzone) / (1f - ScrollDeadzone);
            double ticksPerSec = 5.5 + 9.0 * mag;
            _scrollAccum += delta * ticksPerSec;
            if (_scrollAccum >= 1.0)
            {
                int ticks = Math.Min(3, (int)_scrollAccum);
                _scrollAccum -= ticks;
                var wheel = scrollY < 0f ? MouseButton.WheelUp : MouseButton.WheelDown;
                for (int i = 0; i < ticks; i++)
                {
                    PushSyntheticMouseButton(wheel, true, _cursorPos);
                    PushSyntheticMouseButton(wheel, false, _cursorPos);
                }
            }
        }
        else
        {
            _scrollAccum = 0.75; // Ready for crisp first tick as soon as Right Stick moves
        }
    }

    // --- Hardware + Event State Readers (NEVER poll hardware when ControllerInputEnabled == false) ---

    private float ReadAxis(JoyAxis axis)
    {
        if (!ExplorerPreferences.ControllerInputEnabled) return 0f;
        float best = 0f;
        var connected = Input.GetConnectedJoypads();
        foreach (int dev in connected)
        {
            float v = Input.GetJoyAxis(dev, axis);
            if (MathF.Abs(v) > MathF.Abs(best)) best = v;
        }
        foreach (var (key, val) in _eventAxes)
        {
            if (key.Axis != axis) continue;
            if (connected.Contains(key.Device)) continue; // Connected hardware uses live polling to avoid stale values
            if (MathF.Abs(val) > MathF.Abs(best)) best = val;
        }
        return best;
    }

    private bool IsButtonHeld(JoyButton button)
    {
        if (!ExplorerPreferences.ControllerInputEnabled) return false;
        var connected = Input.GetConnectedJoypads();
        foreach (int dev in connected)
            if (Input.IsJoyButtonPressed(dev, button)) return true;
        foreach (var (key, pressed) in _eventButtons)
        {
            if (!pressed || key.Button != button) continue;
            if (connected.Contains(key.Device)) continue;
            return true;
        }
        return false;
    }

    private Vector2 ReadLeftStick() => new(ReadAxis(JoyAxis.LeftX), ReadAxis(JoyAxis.LeftY));
    private Vector2 ReadRightStick() => new(ReadAxis(JoyAxis.RightX), ReadAxis(JoyAxis.RightY));

    private Vector2 ReadDpad()
    {
        float x = (IsButtonHeld(JoyButton.DpadRight) ? 1f : 0f) - (IsButtonHeld(JoyButton.DpadLeft) ? 1f : 0f);
        float y = (IsButtonHeld(JoyButton.DpadDown) ? 1f : 0f) - (IsButtonHeld(JoyButton.DpadUp) ? 1f : 0f);
        return new Vector2(x, y);
    }

    private static Vector2 ApplyRadialDeadzone(Vector2 raw, float deadzone)
    {
        float len = raw.Length();
        if (len <= deadzone) return Vector2.Zero;
        float scaled = Math.Clamp((len - deadzone) / (1f - deadzone), 0f, 1f);
        return raw / len * scaled;
    }

    // --- Synthetic Event Dispatch (guarded by _dispatchingSynthetic) ---

    private void DispatchSynthetic(InputEvent ev)
    {
        var view = GetViewport();
        if (view == null) return;
        _dispatchingSynthetic++;
        try
        {
            view.PushInput(ev, true);
        }
        finally
        {
            _dispatchingSynthetic--;
        }
    }

    private void PushSyntheticMouseMotion(Vector2 pos, Vector2 rel)
    {
        MouseButtonMask mask = 0;
        if (_syntheticLeftHeld) mask |= MouseButtonMask.Left;
        if (_syntheticRightHeld) mask |= MouseButtonMask.Right;
        DispatchSynthetic(new InputEventMouseMotion
        {
            Position = pos,
            GlobalPosition = pos,
            Relative = rel,
            ScreenRelative = rel,
            ButtonMask = mask
        });
    }

    internal void TriggerQuickDoubleClick(bool useVirtualCursor)
    {
        if (CarryingItem) EndStickyCarry();
        ReleaseSyntheticMouseButtons();
        var view = GetViewport();
        if (view == null) return;
        var pos = useVirtualCursor ? _cursorPos : (_hasRealMousePos ? _lastRealMousePos : view.GetMousePosition());
        string pageBefore = ActiveExpedition?.Page ?? "";
        PushSyntheticMouseMotion(pos, Vector2.Zero);
        PushSyntheticMouseButton(MouseButton.Left, true, pos, doubleClick: false);
        PushSyntheticMouseButton(MouseButton.Left, false, pos, doubleClick: false);
        // Only issue the second click if click 1 stayed on the same screen (never click through a closed overlay).
        if ((ActiveExpedition?.Page ?? "") != pageBefore) return;
        PushSyntheticMouseButton(MouseButton.Left, true, pos, doubleClick: true);
        PushSyntheticMouseButton(MouseButton.Left, false, pos, doubleClick: false);
    }

    private void PushSyntheticMouseButton(MouseButton button, bool pressed, Vector2 pos, bool doubleClick = false)
    {
        MouseButtonMask mask = 0;
        if (_syntheticLeftHeld) mask |= MouseButtonMask.Left;
        if (_syntheticRightHeld) mask |= MouseButtonMask.Right;
        DispatchSynthetic(new InputEventMouseButton
        {
            ButtonIndex = button,
            Pressed = pressed,
            DoubleClick = doubleClick,
            Factor = 1f,
            Position = pos,
            GlobalPosition = pos,
            ButtonMask = mask
        });
    }

    private void PushSyntheticKeyTap(Key key)
    {
        DispatchSynthetic(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true });
        DispatchSynthetic(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false });
    }

    private void ReleaseSyntheticMouseButtons()
    {
        if (_syntheticLeftHeld)
        {
            _syntheticLeftHeld = false;
            PushSyntheticMouseButton(MouseButton.Left, false, _cursorPos);
        }
        if (_syntheticRightHeld)
        {
            _syntheticRightHeld = false;
            PushSyntheticMouseButton(MouseButton.Right, false, _cursorPos);
        }
    }

    // --- Sticky Pick-Up / Drop & Front-to-Back Control Hit Testing ---

    private bool TryPickUpItemAt(Vector2 pos, string page)
    {
        var cell = HitTestControl<InventoryCell>(pos);
        if (cell == null || !cell.CanDrag || cell.ItemImage == null || string.IsNullOrEmpty(cell.SlotKey))
            return false;
        _carrySlotKey = cell.SlotKey;
        _carryTexture = cell.ItemImage;
        _carrySourcePage = page;
        _carrySourceCell = cell;
        InventoryCell.NotifyDragStarted(_carrySlotKey);
        UpdateCarryHoverState();
        _cursorCanvas?.QueueRedraw();
        return true;
    }

    private bool TryDropCarriedItemAt(Vector2 pos)
    {
        string? key = _carrySlotKey;
        var sourceCell = _carrySourceCell;
        if (string.IsNullOrEmpty(key)) return false;

        var target = HitTestDropTarget(pos);
        if (target is InventoryCell cell)
        {
            if (cell == sourceCell)
            {
                EndStickyCarry();
                return true;
            }
            var local = pos - cell.GetGlobalRect().Position;
            if (cell._CanDropData(local, key))
            {
                EndStickyCarry();
                cell._DropData(local, key);
                return true;
            }
        }
        else if (target is PartyPortraitButton portrait)
        {
            var local = pos - portrait.GetGlobalRect().Position;
            if (portrait._CanDropData(local, key))
            {
                EndStickyCarry();
                portrait._DropData(local, key);
                return true;
            }
        }

        // Invalid target or empty space cancels carry cleanly without losing the item.
        EndStickyCarry();
        return false;
    }

    internal void EndStickyCarry()
    {
        bool wasCarrying = !string.IsNullOrEmpty(_carrySlotKey);
        _carrySlotKey = null;
        _carryTexture = null;
        _carrySourcePage = "";
        _carrySourceCell = null;
        _carryHoverValid = false;
        if (wasCarrying)
            InventoryCell.NotifyDragEnded();
        _cursorCanvas?.QueueRedraw();
    }

    private void UpdateCarryHoverState()
    {
        if (string.IsNullOrEmpty(_carrySlotKey))
        {
            _carryHoverValid = false;
            return;
        }
        var target = HitTestDropTarget(_cursorPos);
        if (target is InventoryCell cell && cell != _carrySourceCell)
            _carryHoverValid = cell._CanDropData(_cursorPos - cell.GetGlobalRect().Position, _carrySlotKey);
        else if (target is PartyPortraitButton portrait)
            _carryHoverValid = portrait._CanDropData(_cursorPos - portrait.GetGlobalRect().Position, _carrySlotKey);
        else
            _carryHoverValid = false;
    }

    private readonly struct HitCandidate
    {
        internal readonly Control Control;
        internal readonly int Layer;
        internal readonly int EffectiveZ;
        internal readonly int Order;

        internal HitCandidate(Control control, int layer, int effectiveZ, int order)
        {
            Control = control;
            Layer = layer;
            EffectiveZ = effectiveZ;
            Order = order;
        }
    }

    private List<HitCandidate> CollectHitsFrontToBack(Vector2 pos)
    {
        var list = new List<HitCandidate>(16);
        var root = _host as Node ?? GetTree().Root;
        int order = 0;
        Collect(root, 0, 0, pos, list, ref order);
        list.Sort((a, b) =>
        {
            int c = b.Layer.CompareTo(a.Layer);
            if (c != 0) return c;
            c = b.EffectiveZ.CompareTo(a.EffectiveZ);
            if (c != 0) return c;
            return b.Order.CompareTo(a.Order);
        });
        return list;
    }

    private void Collect(Node node, int layer, int parentZ, Vector2 pos, List<HitCandidate> list, ref int order)
    {
        if (node == this || node == _cursorLayer) return;

        int curLayer = layer;
        if (node is CanvasLayer cl)
        {
            if (!cl.Visible) return;
            curLayer = cl.Layer;
        }

        int curZ = parentZ;
        if (node is Control ctrl)
        {
            if (!ctrl.IsVisibleInTree()) return;
            curZ = ctrl.ZAsRelative ? parentZ + ctrl.ZIndex : ctrl.ZIndex;
            var rect = ctrl.GetGlobalRect();
            bool inside = rect.HasPoint(pos);
            if (ctrl.ClipContents && !inside) return;
            int myOrder = order++;
            if (inside && ctrl.MouseFilter != Control.MouseFilterEnum.Ignore)
                list.Add(new HitCandidate(ctrl, curLayer, curZ, myOrder));
        }
        else if (node is CanvasItem ci)
        {
            if (!ci.IsVisibleInTree()) return;
            curZ = ci.ZAsRelative ? parentZ + ci.ZIndex : ci.ZIndex;
        }

        int count = node.GetChildCount();
        for (int i = 0; i < count; i++)
            Collect(node.GetChild(i), curLayer, curZ, pos, list, ref order);
    }

    private T? HitTestControl<T>(Vector2 pos) where T : Control
    {
        foreach (var hit in CollectHitsFrontToBack(pos))
        {
            if (hit.Control is T matched) return matched;
            if (hit.Control.MouseFilter == Control.MouseFilterEnum.Stop)
                return FindAncestor<T>(hit.Control);
        }
        return null;
    }

    private Control? HitTestDropTarget(Vector2 pos)
    {
        foreach (var hit in CollectHitsFrontToBack(pos))
        {
            if (hit.Control is InventoryCell or PartyPortraitButton) return hit.Control;
            if (hit.Control.MouseFilter == Control.MouseFilterEnum.Stop)
            {
                if (FindAncestor<InventoryCell>(hit.Control) is { } cell) return cell;
                if (FindAncestor<PartyPortraitButton>(hit.Control) is { } portrait) return portrait;
                return null;
            }
        }
        return null;
    }

    private bool IsInteractiveAt(Vector2 pos)
    {
        foreach (var hit in CollectHitsFrontToBack(pos))
        {
            var c = hit.Control;
            if (c is BaseButton or Godot.Range or ItemList or LineEdit or OptionButton or InventoryCell or PartyPortraitButton)
                return true;
            if (c.MouseFilter == Control.MouseFilterEnum.Stop)
                return false;
        }
        return false;
    }

    private static T? FindAncestor<T>(Control start) where T : Control
    {
        Node? cur = start.GetParent();
        while (cur is Control c)
        {
            if (c is T matched) return matched;
            cur = c.GetParent();
        }
        return null;
    }

    private static Button? FindFirstVisibleButton(Node root)
    {
        int n = root.GetChildCount();
        for (int i = 0; i < n; i++)
        {
            var child = root.GetChild(i);
            if (child is Button b && b.IsVisibleInTree() && !b.Disabled) return b;
            if (FindFirstVisibleButton(child) is { } nested) return nested;
        }
        return null;
    }

    // --- Top-Layer Steel Dagger Virtual Cursor + Carried Item Preview ---

    private sealed partial class CursorOverlay : Control
    {
        private readonly GamepadController _owner;
        private Texture2D? _dagger;

        public CursorOverlay(GamepadController owner) => _owner = owner;

        public override void _Draw()
        {
            if (!_owner._virtualCursorVisible) return;
            var pos = _owner._cursorPos;

            // Draw carried sticky item preview beside the dagger cursor.
            if (_owner._carryTexture != null && GodotObject.IsInstanceValid(_owner._carryTexture))
            {
                var boxPos = pos + new Vector2(14f, 14f);
                var boxRect = new Rect2(boxPos, new Vector2(52f, 52f));
                var bg = _owner._carryHoverValid
                    ? new Color(0.14f, 0.22f, 0.12f, 0.90f)
                    : new Color(0.12f, 0.09f, 0.07f, 0.88f);
                var border = _owner._carryHoverValid
                    ? new Color(0.95f, 0.82f, 0.48f, 0.96f)
                    : new Color(0.76f, 0.56f, 0.36f, 0.80f);
                DrawRect(boxRect, bg, true);
                DrawRect(boxRect, border, false, 2f);
                DrawTextureRect(_owner._carryTexture, new Rect2(boxPos + new Vector2(2f, 2f), new Vector2(48f, 48f)), false);
            }

            // Draw the exact Ambermoon steel dagger cursor.
            _dagger ??= GameCursor.DefaultTexture ?? (ResourceLoader.Exists(GameCursor.DefaultCursorPath)
                ? GD.Load<Texture2D>(GameCursor.DefaultCursorPath) : null);
            if (_dagger != null)
            {
                var drawPos = pos - GameCursor.DefaultHotspot;
                DrawTexture(_dagger, drawPos);
            }
            else
            {
                // Fallback crisp brass crosshair if headless mode skipped texture load.
                DrawCircle(pos, 5f, new Color(0.95f, 0.82f, 0.48f, 0.90f));
                DrawCircle(pos, 2f, new Color(0.08f, 0.08f, 0.10f, 0.95f));
            }
        }
    }
}
