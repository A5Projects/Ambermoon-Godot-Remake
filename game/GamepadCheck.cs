using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckGamepad()
    {
        const int VirtualPadDevice = 99;
        var g = _game;
        var q = g.Journal;
        var prefs = g.ActivePreferences;
        var pad = GamepadController.Instance ?? throw new InvalidOperationException("GamepadController was not mounted on CampaignHost.");

        void PushJoyBtn(JoyButton btn, bool pressed) =>
            GetViewport().PushInput(new InputEventJoypadButton { Device = VirtualPadDevice, ButtonIndex = btn, Pressed = pressed }, true);

        async Task TapJoyBtn(JoyButton btn)
        {
            PushJoyBtn(btn, true);
            await Frames(2);
            PushJoyBtn(btn, false);
            await Frames(2);
        }

        void PushJoyAxis(JoyAxis axis, float value) =>
            GetViewport().PushInput(new InputEventJoypadMotion { Device = VirtualPadDevice, Axis = axis, AxisValue = value }, true);

        void ReleaseAllVirtualAxes()
        {
            PushJoyAxis(JoyAxis.LeftX, 0f);
            PushJoyAxis(JoyAxis.LeftY, 0f);
            PushJoyAxis(JoyAxis.RightX, 0f);
            PushJoyAxis(JoyAxis.RightY, 0f);
            PushJoyAxis(JoyAxis.TriggerLeft, 0f);
            PushJoyAxis(JoyAxis.TriggerRight, 0f);
        }

        T VisibleControl<T>(string name) where T : Control =>
            g.FindChildren(name, "", true, false).OfType<T>().First(c => c.IsVisibleInTree());

        bool savedEnabled = prefs.ControllerEnabled;
        float savedSens = prefs.ControllerSensitivity;
        bool savedInvert = prefs.Invert;
        bool savedGlobalFunds = InventoryState.UseGlobalFunds;
        bool savedSprint = FirstPersonWalk.SprintToggled;

        try
        {
            // 1. Preferences persistence & clamping round-trip for ControllerEnabled & ControllerSensitivity
            const string tempCfg = "user://check-gamepad-pref.cfg";
            string absCfg = ProjectSettings.GlobalizePath(tempCfg);
            try
            {
                if (File.Exists(absCfg)) File.Delete(absCfg);
                var fresh = new ExplorerPreferences(tempCfg);
                Check(fresh.ControllerEnabled && Mathf.IsEqualApprox(fresh.ControllerSensitivity, 1.0f),
                    "ExplorerPreferences defaults to ControllerEnabled=true and ControllerSensitivity=1.0.");
                Check(fresh.Bindings.GetSlot(BindAction.QuickDoubleClick, 0).IsEmpty &&
                      fresh.Bindings.GetSlot(BindAction.QuickDoubleClick, 1).IsEmpty &&
                      fresh.Bindings.GetSlot(BindAction.QuickDoubleClick, 0).MenuLabel() == "—" &&
                      fresh.Bindings.PrimaryLabel(BindAction.QuickDoubleClick) == "—",
                    "BindAction.QuickDoubleClick starts with both Primary & Secondary empty ('—').");
                fresh.Bindings.SetSlot(BindAction.QuickDoubleClick, 0, InputBinding.OfMouse(MouseButton.Xbutton1), out _);
                fresh.ControllerEnabled = false;
                fresh.ControllerSensitivity = 1.65f;
                Check(fresh.Save() == Error.Ok, "Saved controller preferences cleanly.");
                var reloaded = new ExplorerPreferences(tempCfg);
                Check(!reloaded.ControllerEnabled && Mathf.IsEqualApprox(reloaded.ControllerSensitivity, 1.65f) &&
                      reloaded.Bindings.GetSlot(BindAction.QuickDoubleClick, 0) == InputBinding.OfMouse(MouseButton.Xbutton1) &&
                      reloaded.Bindings.GetSlot(BindAction.QuickDoubleClick, 1).IsEmpty,
                    "Reloaded ControllerEnabled=false, ControllerSensitivity=1.65, and custom QuickDoubleClick binding.");
                reloaded.Bindings.ResetDefaults();
                Check(reloaded.Bindings.GetSlot(BindAction.QuickDoubleClick, 0).IsEmpty &&
                      reloaded.Bindings.GetSlot(BindAction.QuickDoubleClick, 1).IsEmpty,
                    "ResetDefaults() restores BindAction.QuickDoubleClick to empty Primary & Secondary.");
                reloaded.ControllerSensitivity = 9.0f;
                reloaded.ApplyControls();
                Check(Mathf.IsEqualApprox(reloaded.ControllerSensitivity, 2.5f),
                    "ControllerSensitivity clamps cleanly to upper bound 2.5.");
                reloaded.ControllerSensitivity = 0.05f;
                reloaded.ApplyControls();
                Check(Mathf.IsEqualApprox(reloaded.ControllerSensitivity, 0.35f),
                    "ControllerSensitivity clamps cleanly to lower bound 0.35.");
            }
            finally
            {
                if (File.Exists(absCfg)) File.Delete(absCfg);
                InventoryState.UseGlobalFunds = savedGlobalFunds;
                prefs.ApplyControls();
            }

            // 2. Hard-Disable Gate (ControllerEnabled = false): airtight swallow of ALL joypad input
            Check(g.GoTo(263, new Vector2I(16, 15), 0), "Enter Spannenberg for hard-disable & 3D gamepad checks.");
            await Frames(3);
            prefs.ControllerEnabled = false;
            prefs.ApplyControls();
            Check(!ExplorerPreferences.ControllerInputEnabled && !GamepadController.GamepadModeActive && !pad.VirtualCursorVisible,
                "Disabling controller clears GamepadModeActive and hides virtual cursor immediately.");

            // KeyBindings & InputMap must ignore joypad events when disabled
            var testBind = new KeyBindings();
            testBind.SetSlot(BindAction.MoveForward, 1, InputBinding.OfJoyButton(JoyButton.Y), out _);
            testBind.SetSlot(BindAction.Interact, 1, InputBinding.OfJoyAxis(JoyAxis.TriggerRight, true), out _);
            Check(!testBind.MatchesPress(BindAction.MoveForward, new InputEventJoypadButton { ButtonIndex = JoyButton.Y, Pressed = true }) &&
                  !testBind.MatchesPress(BindAction.Interact, new InputEventJoypadMotion { Axis = JoyAxis.TriggerRight, AxisValue = 0.9f }) &&
                  !testBind.IsHeld(BindAction.MoveForward) && !testBind.IsHeld(BindAction.Interact) &&
                  !InputMap.ActionGetEvents("move_up").Any(ev => ev is InputEventJoypadButton or InputEventJoypadMotion),
                "KeyBindings and Godot InputMap completely ignore joypad bindings while ControllerEnabled=false.");
            prefs.Bindings.SyncInputMap();

            // KeybindCapture must ignore joypad buttons & axes while disabled
            bool capturedWhileOff = false;
            KeybindCapture.Begin(g, "Interact / use", 1, InputBinding.None, _ => capturedWhileOff = true, () => {});
            await Frames(1);
            PushJoyBtn(JoyButton.A, true);
            PushJoyAxis(JoyAxis.LeftX, 0.95f);
            await Frames(2);
            PushJoyBtn(JoyButton.A, false);
            ReleaseAllVirtualAxes();
            Check(KeybindCapture.Active && !capturedWhileOff,
                "KeybindCapture ignores joypad buttons and sticks when ControllerEnabled=false.");
            KeybindCapture.Cancel();
            await Frames(1);

            // 3D exploration must see zero movement, zero look, and zero menu activation when disabled
            var disabledFeet = g.Town!.Feet;
            float disabledHeading = g.Town.Heading;
            float disabledPitch = g.Town.Pitch;
            PushJoyAxis(JoyAxis.LeftY, -1.0f);
            PushJoyAxis(JoyAxis.RightX, 1.0f);
            PushJoyAxis(JoyAxis.RightY, -0.9f);
            await TapJoyBtn(JoyButton.X);
            await TapJoyBtn(JoyButton.Y);
            await TapJoyBtn(JoyButton.Start);
            await TapJoyBtn(JoyButton.LeftShoulder);
            await Frames(6);
            Check(g.Town.Feet == disabledFeet && Mathf.IsEqualApprox(g.Town.Heading, disabledHeading) &&
                  Mathf.IsEqualApprox(g.Town.Pitch, disabledPitch) &&
                  g.Page == "" && !g.RadialOpen && !GamepadController.GamepadModeActive &&
                  GamepadController.MoveVector() == Vector2.Zero,
                "With ControllerEnabled=false, all joypad sticks and buttons produce zero drift, look, or menu triggers.");
            ReleaseAllVirtualAxes();

            // Menu open while disabled: joypad cannot trigger Godot ui_* actions or virtual cursor
            await Tap(Key.Escape);
            await Frames(2);
            Check(g.Page == "explore-menu", "Open Escape menu via keyboard while controller is disabled.");
            await TapJoyBtn(JoyButton.B);
            await TapJoyBtn(JoyButton.A);
            await TapJoyBtn(JoyButton.LeftShoulder);
            await TapJoyBtn(JoyButton.RightShoulder);
            await TapJoyBtn(JoyButton.DpadDown);
            Check(g.Page == "explore-menu" && !GamepadController.GamepadModeActive && !pad.VirtualCursorVisible,
                "With ControllerEnabled=false, joypad cannot close menus, step tabs, or activate ui_* navigation.");
            await Tap(Key.Escape);
            await Frames(2);

            // 3. Re-enable controller support & verify activation threshold, HUD hints, 3D walk, 3D look, Invert
            prefs.ControllerEnabled = true;
            prefs.ControllerSensitivity = 1.0f;
            prefs.Invert = false;
            prefs.ApplyControls();
            Check(ExplorerPreferences.ControllerInputEnabled && !GamepadController.GamepadModeActive,
                "Re-enabling controller starts clean in KB/M mode until real joypad input arrives.");

            // Small drift below 0.30 activation threshold must NOT activate Gamepad Mode
            PushJoyAxis(JoyAxis.LeftX, 0.14f);
            await Frames(3);
            Check(!GamepadController.GamepadModeActive, "Sub-threshold stick drift (0.14) does not switch to Gamepad Mode.");
            PushJoyAxis(JoyAxis.LeftX, 0f);

            // 3D Analog Forward Walk
            var walkStart = g.Town!.Feet;
            PushJoyAxis(JoyAxis.LeftY, -0.95f);
            await Frames(10);
            PushJoyAxis(JoyAxis.LeftY, 0f);
            await Frames(2);
            Check(GamepadController.GamepadModeActive && !pad.VirtualCursorVisible &&
                  (g.Town.Feet - walkStart).Length() > 0.15f,
                $"Left Stick moves smoothly in 3D first-person ({walkStart} -> {g.Town.Feet}) while keeping virtual cursor hidden.");

            // HUD gamepad hint update
            var mouseHint = VisibleControl<Label>("QuickMouseHint");
            var toggleHint = VisibleControl<Label>("QuickToggleHint");
            Check(mouseHint.Text == GameText.T("LB - Action wheel") && toggleHint.Text == GameText.T("Start - Menu"),
                $"Bottom-right HUD switches cleanly to gamepad hints ('{mouseHint.Text}' · '{toggleHint.Text}').");

            // 3D Right Stick Look (yaw + pitch + Invert)
            float h0 = g.Town.Heading;
            float p0 = g.Town.Pitch;
            PushJoyAxis(JoyAxis.RightX, 0.90f);
            PushJoyAxis(JoyAxis.RightY, -0.85f);
            await Frames(8);
            PushJoyAxis(JoyAxis.RightX, 0f);
            PushJoyAxis(JoyAxis.RightY, 0f);
            await Frames(1);
            float h1 = g.Town.Heading;
            float p1 = g.Town.Pitch;
            Check(Mathf.Abs(Mathf.AngleDifference(h0, h1)) > 0.08f && p1 > p0 + 0.04f,
                $"Right Stick turns 3D camera smoothly (dYaw={Mathf.AngleDifference(h0, h1):F3}, dPitch={p1 - p0:F3}).");

            prefs.Invert = true;
            PushJoyAxis(JoyAxis.RightY, -0.85f);
            await Frames(8);
            PushJoyAxis(JoyAxis.RightY, 0f);
            await Frames(1);
            Check(g.Town.Pitch < p1 - 0.03f, "Right Stick respects Invert Look preference.");
            prefs.Invert = false;

            // 4. Radial Action Wheel via LB hold + stick aim + B cancel / LB release execute
            PushJoyBtn(JoyButton.LeftShoulder, true);
            await Frames(2);
            Check(g.RadialOpen && !pad.VirtualCursorVisible && g.RadialSelected == -1,
                "Holding LB opens the Radial Action Wheel centered without activating virtual cursor.");
            PushJoyAxis(JoyAxis.LeftX, 0.95f);
            PushJoyAxis(JoyAxis.LeftY, 0f);
            await Frames(2);
            Check(g.RadialSelected == 2, $"Aiming Left Stick right (3:00) highlights slice 2 (Rest, got {g.RadialSelected}).");
            await TapJoyBtn(JoyButton.B);
            PushJoyBtn(JoyButton.LeftShoulder, false);
            PushJoyAxis(JoyAxis.LeftX, 0f);
            await Frames(2);
            Check(!g.RadialOpen && g.Page == "", "Pressing B cancels the Radial Action Wheel without executing.");

            PushJoyBtn(JoyButton.LeftShoulder, true);
            await Frames(2);
            PushJoyAxis(JoyAxis.RightX, 0f);
            PushJoyAxis(JoyAxis.RightY, 0.95f);
            await Frames(2);
            Check(g.RadialSelected == 4, $"Aiming Right Stick down (6:00) highlights slice 4 (Map, got {g.RadialSelected}).");
            PushJoyBtn(JoyButton.LeftShoulder, false);
            PushJoyAxis(JoyAxis.RightY, 0f);
            await Frames(3);
            Check(!g.RadialOpen && g.Page == "automap", "Releasing LB executes the aimed radial slice (opens Local Automap).");
            await TapJoyBtn(JoyButton.B);
            Check(g.Page == "", "B closes Local Automap cleanly back to exploration.");

            // 5. Built-in exploration buttons: L3 Sprint, Y Map, Back Journal, Start Menu + LB/RB tabs, LT/RT party cycle
            bool sprint0 = FirstPersonWalk.SprintToggled;
            await TapJoyBtn(JoyButton.LeftStick);
            Check(FirstPersonWalk.SprintToggled != sprint0, "L3 toggles sprint cleanly.");
            await TapJoyBtn(JoyButton.LeftStick);
            Check(FirstPersonWalk.SprintToggled == sprint0, "Second L3 restores sprint state.");

            await TapJoyBtn(JoyButton.Y);
            Check(g.Page == "automap", "Y opens Local Automap during exploration.");
            await TapJoyBtn(JoyButton.B);
            Check(g.Page == "", "B closes Automap.");

            await TapJoyBtn(JoyButton.Back);
            Check(g.Page == "journal", "Back opens Quest Journal during exploration.");
            await TapJoyBtn(JoyButton.B);
            Check(g.Page == "", "B closes Quest Journal.");

            await TapJoyBtn(JoyButton.Start);
            Check(g.Page == "explore-menu" && pad.VirtualCursorVisible,
                "Start opens Escape/Party Menu and shows the steel-dagger virtual cursor.");
            await TapJoyBtn(JoyButton.RightShoulder);
            Check(g.Page != "explore-menu" && g.Page != "", $"RB steps to next menu tab ('{g.Page}').");
            await TapJoyBtn(JoyButton.LeftShoulder);
            Check(g.Page == "explore-menu", "LB steps back to the Menu tab cleanly.");
            await TapJoyBtn(JoyButton.Start);
            Check(g.Page == "" && !pad.VirtualCursorVisible,
                "Start closes Escape Menu and hides the virtual cursor on returning to exploration.");

            // LT / RT party cycling during exploration
            q.Party.Join(8); // Egil
            g.RefreshParty();
            g.SelectMember(1);
            PushJoyAxis(JoyAxis.TriggerRight, 0.90f);
            await Frames(2);
            PushJoyAxis(JoyAxis.TriggerRight, 0f);
            await Frames(1);
            Check(g.SelectedMemberId == 8, $"RT cycles selected party portrait forward to Egil (got {g.SelectedMemberId}).");
            PushJoyAxis(JoyAxis.TriggerLeft, 0.90f);
            await Frames(2);
            PushJoyAxis(JoyAxis.TriggerLeft, 0f);
            await Frames(1);
            Check(g.SelectedMemberId == 1, $"LT cycles selected party portrait backward to Hero (got {g.SelectedMemberId}).");

            // 6. 2D House interior (House.cs), RB context menu toggle, & 2D Overworld movement + Right Stick Y zoom
            Check(g.GoTo(258, new Vector2I(6, 14), 1), "Enter Grandfather's House for 2D interior stick movement check.");
            await Frames(2);
            var houseStart = g.House.PlayerCell;
            PushJoyAxis(JoyAxis.LeftX, 0.95f);
            await Frames(14);
            PushJoyAxis(JoyAxis.LeftX, 0f);
            await Frames(2);
            Check(g.House.PlayerCell != houseStart,
                $"Left Stick walks cleanly in 2D House interior ({houseStart} -> {g.House.PlayerCell}).");

            // Wave #273 Item #1: RB opens in-world context menu and second RB closes it cleanly!
            var faceGrandfather = g.House.GrandfatherCell + Vector2I.Right;
            Check(g.GoTo(258, faceGrandfather, 3), "Face Grandfather for RB context menu toggle check.");
            await Frames(2);
            await TapJoyBtn(JoyButton.RightShoulder);
            Check(g.Page == "context", $"First RB press opens the in-world context menu (Page='{g.Page}').");
            await TapJoyBtn(JoyButton.RightShoulder);
            Check(g.Page == "", $"Second RB press toggles the in-world context menu closed cleanly (Page='{g.Page}').");

            var owMap = WorldAtlas.Map(171);
            Vector2I safeDry = default;
            for (int y = 4; y < owMap.Height - 4 && safeDry == default; y++)
                for (int x = 4; x < owMap.Width - 4 && safeDry == default; x++)
                {
                    var c = new Vector2I(x, y);
                    var n = c + Vector2I.Right;
                    if (q.Travel.Allows(owMap, c, TravelMode.Walk) && owMap.Pose[owMap.Index(c)] != 7 &&
                        q.Travel.Allows(owMap, n, TravelMode.Walk) && owMap.Pose[owMap.Index(n)] != 7 &&
                        WorldAtlas.EventAt(171, c, q.Events) == null && WorldAtlas.EventAt(171, n, q.Events) == null &&
                        WorldAtlas.ExitAt(171, c, q) == null && WorldAtlas.ExitAt(171, n, q) == null)
                        safeDry = c;
                }
            Check(g.GoTo(171, safeDry, 1), $"Enter 2D overworld at {safeDry} for 2D movement & zoom checks.");
            await Frames(2);
            float zoomBefore = g.World!.SurfaceZoom;
            PushJoyAxis(JoyAxis.RightY, -0.95f);
            await Frames(8);
            PushJoyAxis(JoyAxis.RightY, 0f);
            await Frames(1);
            Check(g.World.SurfaceZoom > zoomBefore + 0.04f,
                $"Right Stick Y smoothly zooms 2D overworld camera ({zoomBefore:F2} -> {g.World.SurfaceZoom:F2}).");
            var owFeet0 = g.World.Feet;
            PushJoyAxis(JoyAxis.LeftX, 0.95f);
            await Frames(10);
            PushJoyAxis(JoyAxis.LeftX, 0f);
            await Frames(2);
            Check((g.World.Feet - owFeet0).Length() > 0.1f,
                $"Left Stick walks smoothly on 2D overworld ({owFeet0} -> {g.World.Feet}).");

            // 7. Virtual Cursor, Sticky Pick-Up / Drop (InventoryCell -> InventoryCell & PartyPortrait),
            //    B cancel carry, LB/RB rail cycling, Y Right-Click, Right Stick scrolling, and KB/M auto-switch
            var heroPack = q.Vitals.InventoryFor(1);
            var egilPack = q.Vitals.InventoryFor(8);
            heroPack.Bag[0] = new InventorySlot(183, 1, 0, 0); // Shortsword in Bag0
            heroPack.Bag[1] = default; // Empty Bag1
            for (int i = 0; i < egilPack.Bag.Length; i++) egilPack.Bag[i] = default;
            heroPack.SaveMemberItems();
            egilPack.SaveMemberItems();

            await TapJoyBtn(JoyButton.X);
            Check(g.Page == "inventory" && pad.VirtualCursorVisible,
                "X opens Inventory from exploration and activates the top-layer virtual dagger cursor.");

            // Left Stick moves virtual cursor cleanly
            pad.SetVirtualCursorPositionForTest(new Vector2(200f, 200f));
            var cur0 = pad.VirtualCursorPosition;
            PushJoyAxis(JoyAxis.LeftX, 0.90f);
            await Frames(6);
            PushJoyAxis(JoyAxis.LeftX, 0f);
            await Frames(1);
            Check(pad.VirtualCursorPosition.X > cur0.X + 20f,
                $"Left Stick moves virtual cursor smoothly across menus ({cur0.X:F0} -> {pad.VirtualCursorPosition.X:F0}).");

            // Sticky Pick-Up (X on Bag0) with Egil's pack full -> verifies FULL drag badge shows automatically!
            for (int i = 0; i < egilPack.Bag.Length; i++) egilPack.Bag[i] = new InventorySlot(183, 1, 0, 0);
            egilPack.SaveMemberItems();
            var bag0Cell = VisibleControl<InventoryCell>("Bag0");
            var bag1Cell = VisibleControl<InventoryCell>("Bag1");
            pad.SetVirtualCursorPositionForTest(bag0Cell.GetGlobalRect().GetCenter());
            await Frames(1);
            await TapJoyBtn(JoyButton.X);
            var egilFullBadge = g.FindChildren("DragBlockOverlay8", "", true, false).OfType<Control>().FirstOrDefault();
            Check(pad.CarryingItem && pad.CarriedSlotKey == "Bag0" && egilFullBadge != null && egilFullBadge.IsVisibleInTree(),
                "Pressing X over draggable InventoryCell picks up the item and displays FULL badge on full companion portrait.");

            await TapJoyBtn(JoyButton.B);
            Check(!pad.CarryingItem && g.Page == "inventory" && (egilFullBadge == null || !egilFullBadge.IsVisibleInTree()),
                "Pressing B while carrying cancels sticky carry, clears FULL badge, and keeps Inventory open.");

            // Empty Egil's pack for the portrait transfer test below
            for (int i = 0; i < egilPack.Bag.Length; i++) egilPack.Bag[i] = default;
            egilPack.SaveMemberItems();

            // Sticky Pick-Up (X on Bag0) -> Drop onto empty Bag1 (X)
            pad.SetVirtualCursorPositionForTest(bag0Cell.GetGlobalRect().GetCenter());
            await TapJoyBtn(JoyButton.X);
            Check(pad.CarryingItem && pad.CarriedSlotKey == "Bag0", "Re-picked Bag0 for slot-to-slot sticky drop.");
            pad.SetVirtualCursorPositionForTest(bag1Cell.GetGlobalRect().GetCenter());
            await Frames(1);
            await TapJoyBtn(JoyButton.X);
            Check(!pad.CarryingItem && q.Vitals.InventoryFor(1).Bag[0].Empty && q.Vitals.InventoryFor(1).Bag[1].Id == 183,
                "Pressing X over empty InventoryCell drops and moves the carried item cleanly (Bag0 -> Bag1).");

            // Sticky Pick-Up (X on Bag1) -> Drop onto Egil's PartyPortraitButton (A)
            bag1Cell = VisibleControl<InventoryCell>("Bag1");
            var egilPortrait = VisibleControl<PartyPortraitButton>("PartyPortrait8");
            pad.SetVirtualCursorPositionForTest(bag1Cell.GetGlobalRect().GetCenter());
            await TapJoyBtn(JoyButton.X);
            Check(pad.CarryingItem && pad.CarriedSlotKey == "Bag1", "Picked Bag1 for party portrait transfer.");
            pad.SetVirtualCursorPositionForTest(egilPortrait.GetGlobalRect().GetCenter());
            await Frames(1);
            await TapJoyBtn(JoyButton.A);
            Check(!pad.CarryingItem && q.Vitals.InventoryFor(1).Bag[1].Empty &&
                  q.Vitals.InventoryFor(8).Bag.Any(s => s.Id == 183),
                "Pressing A while carrying over a PartyPortrait transfers the item directly into Egil's pack.");

            // LB / RB cycles party member inside portrait-rail Inventory
            Check(g.SelectedMemberId == 1, "Hero is active before LB/RB inventory rail cycle.");
            await TapJoyBtn(JoyButton.RightShoulder);
            Check(g.SelectedMemberId == 8, "RB switches Inventory to Egil on the portrait rail.");
            await TapJoyBtn(JoyButton.LeftShoulder);
            Check(g.SelectedMemberId == 1, "LB switches Inventory back to Hero.");

            // Wave #273 Item #2: R3 Quick Double-Click in Inventory (equip from Bag, unequip from Worn, use Torch)
            var inv1 = q.Vitals.InventoryFor(1);
            inv1.Worn[3] = default; // Clear right hand
            inv1.Bag[0] = new InventorySlot(183, 1, 0, 0); // Equippable Shortsword
            inv1.Bag[1] = new InventorySlot(130, 1, 0, 0); // Usable Torch
            for (int i = 2; i < inv1.Bag.Length; i++) inv1.Bag[i] = default;
            inv1.SaveMemberItems();
            // Refresh Inventory view by cycling away & back
            await TapJoyBtn(JoyButton.RightShoulder);
            await TapJoyBtn(JoyButton.LeftShoulder);
            await Frames(2);

            var r3Bag0 = VisibleControl<InventoryCell>("Bag0");
            pad.SetVirtualCursorPositionForTest(r3Bag0.GetGlobalRect().GetCenter());
            await Frames(1);
            await TapJoyBtn(JoyButton.RightStick);
            await Frames(2);
            Check(q.Vitals.InventoryFor(1).Worn[3].Id == 183 && q.Vitals.InventoryFor(1).Bag[0].Empty,
                "Pressing R3 over an equippable backpack item double-clicks and equips it into Worn[3].");

            var r3Worn3 = VisibleControl<InventoryCell>("Worn3");
            pad.SetVirtualCursorPositionForTest(r3Worn3.GetGlobalRect().GetCenter());
            await Frames(1);
            await TapJoyBtn(JoyButton.RightStick);
            await Frames(2);
            Check(q.Vitals.InventoryFor(1).Worn[3].Empty && q.Vitals.InventoryFor(1).Bag.Any(s => s.Id == 183),
                "Pressing R3 over an equipped Worn slot double-clicks and unequips it back to backpack.");

            var r3Bag1 = VisibleControl<InventoryCell>("Bag1");
            pad.SetVirtualCursorPositionForTest(r3Bag1.GetGlobalRect().GetCenter());
            await Frames(1);
            await TapJoyBtn(JoyButton.RightStick);
            await Frames(2);
            Check(q.BuffLevel(0) > 0, "Pressing R3 over a Torch in backpack double-clicks and lights it directly.");

            // Custom KB/Mouse QuickDoubleClick binding + ControllerEnabled=false swallows R3 cleanly
            int swordIdx = Array.FindIndex(q.Vitals.InventoryFor(1).Bag, s => s.Id == 183);
            Check(swordIdx >= 0 && q.Vitals.InventoryFor(1).Worn[3].Empty, "Shortsword ready in backpack for disable & custom-bind check.");
            prefs.Bindings.SetSlot(BindAction.QuickDoubleClick, 0, InputBinding.OfMouse(MouseButton.Xbutton1), out _);
            prefs.ControllerEnabled = false;
            prefs.ApplyControls();
            var swordCellOff = VisibleControl<InventoryCell>("Bag" + swordIdx);
            var swordCenter = swordCellOff.GetGlobalRect().GetCenter();
            await TapJoyBtn(JoyButton.RightStick);
            await Frames(2);
            Check(q.Vitals.InventoryFor(1).Worn[3].Empty && !GamepadController.GamepadModeActive,
                "With ControllerEnabled=false, R3 is completely swallowed and does not trigger Quick Double-Click.");
            GetViewport().PushInput(new InputEventMouseMotion { Position = swordCenter, GlobalPosition = swordCenter }, true);
            await Frames(1);
            GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Xbutton1, Pressed = true, Position = swordCenter, GlobalPosition = swordCenter }, true);
            await Frames(1);
            GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Xbutton1, Pressed = false, Position = swordCenter, GlobalPosition = swordCenter }, true);
            await Frames(2);
            Check(q.Vitals.InventoryFor(1).Worn[3].Id == 183,
                "Explicitly bound Mouse 4 QuickDoubleClick equips the hovered item even while controller input is disabled.");
            prefs.Bindings.SetSlot(BindAction.QuickDoubleClick, 0, InputBinding.None, out _);
            prefs.ControllerEnabled = true;
            prefs.ApplyControls();
            await Frames(1);

            // Close Inventory via B
            await TapJoyBtn(JoyButton.B);
            Check(g.Page == "", "B closes Inventory back to exploration.");

            // Wave #273 Item #2: R3 over Battle Spoils Stock0 picks loot straight into Hero's backpack!
            var lootInv = q.Vitals.InventoryFor(1);
            for (int i = 0; i < lootInv.Bag.Length; i++) lootInv.Bag[i] = default;
            lootInv.SaveMemberItems();
            var r3SpoilsPile = q.Spoils.Drop(g.MapId, 0, new Vector2I(4, 4),
                [new InventorySlot(184, 1, 0, 0), new InventorySlot(130, 1, 0, 0)], 0, 0, q.Party.Elapsed);
            try
            {
                g.ShowLoot(0, true, r3SpoilsPile.Stock, stock => q.Spoils.Update(r3SpoilsPile, stock, q.Party.Elapsed));
                await Frames(3);
                Check(g.Page == "battle-loot", "Opened Battle Spoils for R3 quick-loot verification.");
                var stock0Cell = VisibleControl<InventoryCell>("Stock0");
                pad.SetVirtualCursorPositionForTest(stock0Cell.GetGlobalRect().GetCenter());
                await Frames(1);
                await TapJoyBtn(JoyButton.RightStick);
                await Frames(2);
                Check(q.Vitals.InventoryFor(1).Bag.Any(s => s.Id == 184) && r3SpoilsPile.Stock.Slots[0].Empty,
                    "Pressing R3 over Battle Spoils Stock0 loots the item straight into the active character's backpack.");
                await TapJoyBtn(JoyButton.B);
                Check(g.Page == "", "B closes Battle Spoils cleanly.");
            }
            finally
            {
                q.Spoils.Update(r3SpoilsPile, new InventoryChestStock(new InventorySlot[24], 0, 0), q.Party.Elapsed);
            }

            // Y triggers Right-Click (verified by right-clicking Egil's portrait inside Combat to open Combat Inventory)
            var cb = new CombatBattle(q, 30, CombatDifficulty.Story, 19);
            g.OpenCombat(cb, _ => {});
            await Frames(3);
            Check(g.Page == "combat" && pad.VirtualCursorVisible, "Virtual cursor activates automatically on Combat screen.");
            var combatEgilPortrait = VisibleControl<PartyPortraitButton>("Fighter8");
            pad.SetVirtualCursorPositionForTest(combatEgilPortrait.GetGlobalRect().GetCenter());
            await Frames(1);
            await TapJoyBtn(JoyButton.Y);
            await Frames(2);
            Check(g.Page == "inventory" && g.SelectedMemberId == 8,
                "Pressing Y over Egil's combat portrait triggers Right-Click and opens Egil's Combat Inventory.");
            await TapJoyBtn(JoyButton.B);
            Check(g.Page == "combat", "B returns cleanly from Combat Inventory to Combat.");
            g.AbandonCombat();
            await Tap(Key.Escape);
            if (g.Page != "") await Tap(Key.Escape);
            await Frames(2);

            // Right Stick Y scrolling inside Keybindings ScrollContainer (open Settings via virtual cursor A in Escape menu)
            await TapJoyBtn(JoyButton.Start);
            await Frames(2);
            int guard = 0;
            while (g.Page != "options" && guard++ < 8)
                await TapJoyBtn(JoyButton.RightShoulder);
            Check(g.Page == "options", $"RB navigates Escape menu tabs to Settings/Options (got '{g.Page}').");
            var keybindsTab = g.FindChildren("", "Button", true, false).OfType<Button>()
                .First(b => b.IsVisibleInTree() && b.Text == GameText.T("Keybindings"));
            pad.SetVirtualCursorPositionForTest(keybindsTab.GetGlobalRect().GetCenter());
            await Frames(1);
            await TapJoyBtn(JoyButton.A);
            await Frames(2);
            var kbScroll = VisibleControl<ScrollContainer>("KeybindingsScroll");
            pad.SetVirtualCursorPositionForTest(kbScroll.GetGlobalRect().GetCenter());
            kbScroll.ScrollVertical = 0;
            PushJoyAxis(JoyAxis.RightY, 0.95f);
            await Frames(14);
            PushJoyAxis(JoyAxis.RightY, 0f);
            await Frames(2);
            Check(kbScroll.ScrollVertical > 0,
                $"Right Stick Y scrolls ScrollContainer cleanly (ScrollVertical={kbScroll.ScrollVertical}).");

            // Real mouse motion immediately exits Gamepad Mode & hides virtual cursor & restores KB hints
            var exitPt = new Vector2(300f, 300f);
            GetViewport().PushInput(new InputEventMouseMotion
            {
                Position = exitPt,
                GlobalPosition = exitPt,
                Relative = new Vector2(24f, 0f),
                ScreenRelative = new Vector2(24f, 0f)
            }, true);
            await Frames(2);
            Check(!GamepadController.GamepadModeActive && !pad.VirtualCursorVisible,
                "Real mouse motion seamlessly exits Gamepad Mode and hides the virtual cursor.");
            int closeGuard = 0;
            while (g.Page != "" && closeGuard++ < 4) await Tap(Key.Escape);
            await Frames(2);
            Check(g.Page == "" && VisibleControl<Label>("QuickToggleHint").Text.Contains("H", StringComparison.Ordinal),
                $"Exiting Gamepad Mode restores standard keyboard HUD hints cleanly ('{VisibleControl<Label>("QuickToggleHint").Text}').");
        }
        finally
        {
            ReleaseAllVirtualAxes();
            KeybindCapture.Cancel();
            FirstPersonWalk.SprintToggled = savedSprint;
            prefs.ControllerEnabled = savedEnabled;
            prefs.ControllerSensitivity = savedSens;
            prefs.Invert = savedInvert;
            prefs.Bindings.SetSlot(BindAction.QuickDoubleClick, 0, InputBinding.None, out _);
            prefs.Bindings.SetSlot(BindAction.QuickDoubleClick, 1, InputBinding.None, out _);
            InventoryState.UseGlobalFunds = savedGlobalFunds;
            prefs.ApplyControls();
            pad.ForceDisable();
        }
    }
}
