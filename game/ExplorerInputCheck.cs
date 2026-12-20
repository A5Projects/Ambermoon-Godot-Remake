using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    private async Task CheckMouseLook()
    {
        var window = GetWindow();
        window.GrabFocus();
        await Until(window.HasFocus, "Focus the game window");
        Check(Input.MouseMode == Input.MouseModeEnum.Visible, "The overhead house has a free pointer");
        int startMap = _game.MapId;
        await Tap(Key.F6);
        await Tap(Key.F4);
        Check(!_game.InTown && _game.MapId == startMap && _game.Page == "",
            "F6 and F4 no longer trigger direct town/landmark teleports");
        _game.ToggleTown(); await Frames(2);
        var town = _game.Town!;
        Check(Captured(), "Entering Spannenberg captures the mouse");
        var gateFeet = town.Feet;
        await Tap(Key.F4);
        await Tap(Key.F6);
        Check(_game.InTown && town.Feet.DistanceTo(gateFeet) < 0.01f && _game.Page == "",
            "F4 and F6 also do nothing while exploring town");
        void ButtonAt(Vector2 point,MouseButton button)
        {
            foreach(bool down in new[]{true,false})
                GetViewport().PushInput(new InputEventMouseButton{Position=point,GlobalPosition=point,ButtonIndex=button,Pressed=down},true);
        }
        ButtonAt(_game.GetViewportRect().GetCenter(),MouseButton.Right); await Frames(2);
        Check(_game.Page=="context" && !Captured(),"Right-click on the street releases the actual captured pointer");
        var portrait=_game.FindChildren("PartyPortrait1","Button",true,false).OfType<Button>().Single(b=>b.IsVisibleInTree());
        ButtonAt(portrait.GetGlobalRect().GetCenter(),MouseButton.Right); await Frames(2);
        Check(_game.Page=="inventory" && !Captured(),"Right-click on the sidebar opens Thalion’s pack with the cursor free");
        await Tap(Key.Escape);
        Check(_game.Page=="" && Captured(),"Closing the portrait inventory returns to captured mouse look");
        float heading = town.Heading, pitch = town.Pitch;
        Motion(24,-12);
        Check(town.Heading != heading && town.Pitch != pitch, "Mouse motion turns the town camera without a toggle");
        await Tap(Key.Escape);
        Check(_game.Page == "explore-menu" && !Captured(), "One Escape opens the party menu with a free pointer");
        heading = town.Heading;
        Motion(12,6);
        Check(town.Heading == heading, "Moving the party menu pointer leaves the camera still");
        var back = _game.FindChildren("*","Button",true,false).OfType<Button>()
            .Single(button => button.IsVisibleInTree() && button.Name=="MenuResume");
        var center = back.GetGlobalRect().GetCenter();
        foreach (bool down in new[]{true,false})
            GetViewport().PushInput(new InputEventMouseButton {
                Position = center, GlobalPosition = center, ButtonIndex = MouseButton.Left, Pressed = down }, true);
        await Frames(2);
        Check(_game.Page == "" && Captured(), "Clicking Return recaptures the mouse");
        Motion(12,0);
        Check(town.Heading != heading, "The next mouse movement turns the camera");
        _game.ToggleTown(); await Frames(2);
        Check(!Captured(), "Returning upstairs frees the pointer");
        House.RestorePose(new(2,3),3);
        await Tap(Key.A);
        Check(!Captured(), "The cellar arrival text frees the pointer.");
        await AcknowledgeCellarArrival();
        Check(Captured(), "Dismissing the cellar arrival text resumes mouse look.");
        _game.Journal.Learn(1);
        var cellar = _game.Cellar;
        Check(cellar.RestorePose(new(8.5f,16.5f),Mathf.Pi/2,false) && cellar.NearRiddle, "Face the wine mouth");
        await Tap(Key.Space);
        Check(_game.Page == "riddle" && !Captured(), "Speaking to the stone head frees the pointer");
        await Tap(Key.Enter);
        Check(_game.Page == "stone-open" && !Captured(), "The pointer stays free through the Wine answer");
        await Tap(Key.Enter);
        Check(_game.Page == "" && Captured() && _game.Journal.StoneOpened, "Closing the answer returns to mouse look");
        heading = cellar.Heading;
        Motion(-24,0);
        Check(cellar.Heading != heading, "The cellar turns immediately after the answer");
        await Tap(Key.F7);
        await Tap(Key.Escape);
        Check(_game.Page == "" && Captured(), "Escape closes an open page directly into mouse look");

        var savedPreferences = ExplorerPreferences.ForSession();
        var cellarEye = cellar.GetViewport().GetCamera3D();
        var townEye = town.GetViewport().GetCamera3D();
        float cellarDefault = HalfFovTangent(cellarEye), townDefault = HalfFovTangent(townEye);
        float limit = Mathf.DegToRad(20f);
        try
        {
            Motion(0,2000);
            Check(cellar.Pitch < -limit,"Free look keeps the full vertical range in the cellar");
            await Change("Controls","VerticallookrangeNext");
            heading=cellar.Heading;
            Motion(24,-2000);
            Check(cellar.Pitch==0 && cellarEye.Rotation.X==0 && cellar.Heading!=heading,
                "Fixed levels the current view and ignores vertical input while allowing yaw");

            await Change("Controls","VerticallookrangeNext");
            Motion(0,-2000);
            Check(Mathf.IsEqualApprox(cellarEye.Rotation.X,limit),"The cellar stops at 20 degrees up");
            Motion(0,2000);
            Check(Mathf.IsEqualApprox(cellarEye.Rotation.X,-limit),"The cellar stops at 20 degrees down");
            Checkpoint.Save(_game);
            Motion(0,-2000);
            await Tap(Key.F9);
            Check(_game.Below && Mathf.IsEqualApprox(cellar.Pitch,-limit),
                "Reloading a Godot save restores the cellar's pitch within the selected limit");

            await Change("Display","FieldofviewNext","FieldofviewNext");
            Check(Mathf.IsEqualApprox(HalfFovTangent(cellarEye),cellarDefault*1.1f),
                "Changing the field of view updates the cellar projection immediately");
            _game.ToggleTown(); await Frames(2);
            Motion(0,2000);
            await Tap(Key.B);
            Check(Mathf.IsEqualApprox(townEye.Rotation.X,-limit) &&
                Mathf.IsEqualApprox(HalfFovTangent(townEye),townDefault*1.1f) &&
                Mathf.IsEqualApprox(SkyFov(townEye.GetWorld3D().Environment!),HalfFovTangent(townEye)),
                "Spannenberg uses the same limit and keeps its classic sky aligned after an art swap");
            await Capture("limited-town-view");

            Check(_game.GoTo(285),"Visit Burnville after changing settings");
            var worldEye = _game.World!.GetViewport().GetCamera3D();
            float worldWide = HalfFovTangent(worldEye);
            Motion(0,-2000);
            Check(Mathf.IsEqualApprox(worldEye.Rotation.X,limit) &&
                Mathf.IsEqualApprox(SkyFov(worldEye.Environment!),worldWide),
                "A newly loaded first-person map inherits the limit and field of view");
            await Change("Display","FieldofviewPrevious","FieldofviewPrevious","FieldofviewPrevious","FieldofviewPrevious");
            var savedView = ExplorerPreferences.ForSession().View;
            Check(Mathf.IsEqualApprox(HalfFovTangent(worldEye),worldWide*.9f/1.1f) &&
                Mathf.IsEqualApprox(SkyFov(worldEye.Environment!),HalfFovTangent(worldEye)) &&
                savedView==new FirstPersonView(PitchLimit.TwentyDegrees,-2),
                "Narrowing the view updates the active sky and both settings persist");
        }
        finally
        {
            savedPreferences.Save();
        }

        await CheckV031Qol();

        async Task CheckV031Qol()
        {
            var g = _game;
            var q = g.Journal;

            // 1. KeyBindings schema 3 -> 4 safe non-destructive migration
            using (var v3 = new ConfigFile())
            {
                v3.SetValue("keybindings", "schema", 3);
                v3.SetValue("keybindings", "Wait", "Key:Key5");
                v3.SetValue("keybindings", "Transport", "Key:T");
                v3.SetValue("keybindings", "Inventory", "Key:B");
                var kb = new KeyBindings();
                kb.LoadFrom(v3);
                Check(kb.Get(BindAction.Wait).Primary == InputBinding.OfKey(Key.T) &&
                      kb.Get(BindAction.Transport).Primary == InputBinding.OfKey(Key.F) &&
                      kb.Get(BindAction.Inventory).Primary == InputBinding.OfKey(Key.B),
                    "Schema < 4 migrates default Wait (5->T) and Transport (T->F) without touching custom bindings");
            }
            using (var v3Custom = new ConfigFile())
            {
                v3Custom.SetValue("keybindings", "schema", 3);
                v3Custom.SetValue("keybindings", "Wait", "Key:Key5");
                v3Custom.SetValue("keybindings", "Transport", "Key:Z");
                var kb = new KeyBindings();
                kb.LoadFrom(v3Custom);
                Check(kb.Get(BindAction.Wait).Primary == InputBinding.OfKey(Key.T) &&
                      kb.Get(BindAction.Transport).Primary == InputBinding.OfKey(Key.Z),
                    "Schema < 4 migrates untouched Wait (5->T) while preserving custom Transport binding");
            }
            using (var v3Conflict = new ConfigFile())
            {
                v3Conflict.SetValue("keybindings", "schema", 3);
                v3Conflict.SetValue("keybindings", "Wait", "Key:Key5");
                v3Conflict.SetValue("keybindings", "Transport", "Key:T");
                v3Conflict.SetValue("keybindings", "Interact", "Key:F");
                var kb = new KeyBindings();
                kb.LoadFrom(v3Conflict);
                Check(kb.Get(BindAction.Interact).Primary == InputBinding.OfKey(Key.F) &&
                      kb.Get(BindAction.Transport).Primary == InputBinding.OfKey(Key.T) &&
                      kb.Get(BindAction.Wait).Primary == InputBinding.OfKey(Key.Key5),
                    "Schema < 4 avoids creating key conflicts when F is already bound elsewhere");
            }
            using (var v4Explicit = new ConfigFile())
            {
                v4Explicit.SetValue("keybindings", "schema", 4);
                v4Explicit.SetValue("keybindings", "Wait", "Key:Key5");
                v4Explicit.SetValue("keybindings", "Transport", "Key:T");
                var kb = new KeyBindings();
                kb.LoadFrom(v4Explicit);
                Check(kb.Get(BindAction.Wait).Primary == InputBinding.OfKey(Key.Key5) &&
                      kb.Get(BindAction.Transport).Primary == InputBinding.OfKey(Key.T),
                    "Schema 4 preserves players who explicitly rebind Wait=5 and Transport=T");
            }

            // 2. Settings -> Controls live First-person mouse toggle synced with C
            Check(g.GoTo(263), "Enter Spannenberg for v0.3.1 QoL verification");
            await Frames(3);
            Check(!g.FreeMouseToggled && Captured(), "Spannenberg starts in captured 3D mouse look");
            await Tap(Key.C);
            await Frames(2);
            Check(g.FreeMouseToggled && !Captured(), "Pressing C activates free cursor mode");
            await Tap(Key.F10);
            await Frames(2);
            Click("ControlsSettings");
            await Frames(2);
            var toggleBtn = g.FindChildren("FirstPersonMouseToggle", "Button", true, false).OfType<Button>().Single(b => b.IsVisibleInTree());
            Check(toggleBtn.Text == GameText.T("Free cursor (click mode)"),
                $"Settings -> Controls reflects active free cursor mode ('{toggleBtn.Text}')");
            await Capture("settings-controls-free-cursor");
            ButtonAt(toggleBtn.GetGlobalRect().GetCenter(), MouseButton.Left);
            await Frames(2);
            Check(!g.FreeMouseToggled && toggleBtn.Text == GameText.T("Mouse look (3D)"),
                $"Clicking FirstPersonMouseToggle switches back to Mouse look ('{toggleBtn.Text}')");
            await Capture("settings-controls-mouse-look");
            await Tap(Key.Escape);
            await Frames(2);
            Check(g.Page == "" && !g.FreeMouseToggled && Captured(),
                "Closing Settings after selecting Mouse look immediately resumes captured 3D mouse look");
            await Tap(Key.F10);
            await Frames(2);
            Click("ControlsSettings");
            await Frames(2);
            toggleBtn = g.FindChildren("FirstPersonMouseToggle", "Button", true, false).OfType<Button>().Single(b => b.IsVisibleInTree());
            ButtonAt(toggleBtn.GetGlobalRect().GetCenter(), MouseButton.Left);
            await Frames(2);
            Check(g.FreeMouseToggled && toggleBtn.Text == GameText.T("Free cursor (click mode)"),
                "Clicking FirstPersonMouseToggle again re-enables free cursor mode");
            await Tap(Key.Escape);
            await Frames(2);
            Check(g.Page == "" && g.FreeMouseToggled && !Captured(),
                "Closing Settings after selecting Free cursor keeps the pointer free");
            await Tap(Key.C);
            await Frames(2);
            Check(!g.FreeMouseToggled && Captured(), "Pressing C returns cleanly to captured mouse look");

            // 3. Closed trader dialog: Enter defaults to Leave (no clock advance); Wait until opening advances time
            QuestHour(3);
            Check(g.Town!.RestorePose(new(27.5f, 16.5f), -Mathf.Pi / 2, 0), "Face Spannenberg merchant door at 03:00");
            await Frames(2);
            await Tap(Key.Space);
            await Frames(2);
            Check(g.Page == "store-closed", "Closed merchant opens after-hours dialog");
            await Capture("store-closed-default");
            int slotBefore = q.Party.TimeSlot;
            await Tap(Key.Enter);
            await Frames(2);
            Check(g.Page == "" && q.Party.TimeSlot == slotBefore,
                "Pressing Enter on a closed shop leaves without advancing the clock");
            await Tap(Key.Space);
            await Frames(2);
            Check(g.Page == "store-closed", "Reopening closed merchant shows the notice again");
            PressPartyButton("Wait until opening");
            await Frames(3);
            Check(g.Page == "trader" && q.Party.TimeSlot != slotBefore,
                "Clicking Wait until opening advances time and enters the merchant");
            await Tap(Key.Escape);
            await Frames(2);

            // 4. Keys 1-6 select party portraits, Alt+1-6 opens Inventory, T opens Wait, F toggles Transport
            q.Party.Join(8);
            q.Party.Join(10);
            g.SelectMember(1);
            await Frames(2);
            await Tap(Key.Key2);
            Check(g.SelectedMemberId == 8 && g.Page == "", "Key 2 selects second party member (Egil) during exploration");
            await Tap(Key.Key3);
            Check(g.SelectedMemberId == 10 && g.Page == "", "Key 3 selects third party member (Nelvin) during exploration");
            await Tap(Key.Key1);
            Check(g.SelectedMemberId == 1 && g.Page == "", "Key 1 selects first party member (Thalion) during exploration");
            await Tap(Key.Key5);
            Check(g.Page == "" && g.SelectedMemberId == 1, "Key 5 no longer opens Wait and safely ignores empty party slot 5");

            await TapAlt(Key.Key2);
            Check(g.Page == "inventory" && g.SelectedMemberId == 8, "Alt+2 still opens Egil's inventory directly");
            await Tap(Key.Key3);
            Check(g.Page == "inventory" && g.SelectedMemberId == 10, "Key 3 switches active portrait directly inside Inventory");
            await Tap(Key.Escape);
            await Frames(2);
            Check(g.Page == "", "Escape returns from Inventory to exploration");

            await Tap(Key.T);
            await Frames(2);
            Check(g.Page == "wait", "Key T opens Wait (1 hour) dialog");
            await Tap(Key.Escape);
            await Frames(2);
            Check(g.Page == "", "Escape closes Wait dialog cleanly");

            var raft = q.Travel.Parked.Single(t => t.Type == "Raft");
            Check(g.GoTo(raft.Map, new(raft.X, raft.Y)), "Stand on parked raft on Lyramion overworld");
            await Frames(2);
            await Tap(Key.F);
            await Frames(2);
            Check(q.Travel.Mode == TravelMode.Raft, "Key F boards the raft underfoot");
            await Tap(Key.F);
            await Frames(2);
            Check(q.Travel.Mode == TravelMode.Walk, "Key F disembarks the raft back to walking");

            async Task TapAlt(Key key)
            {
                Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, AltPressed = true, Pressed = true });
                Input.FlushBufferedEvents();
                await Frames(1);
                Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, AltPressed = true, Pressed = false });
                Input.FlushBufferedEvents();
                await Frames(2);
            }
        }

        async Task Change(string tab,params string[] controls)
        {
            await Tap(Key.F10);
            Click(tab+"Settings");
            foreach (var control in controls) Click(control);
            await Tap(Key.Escape);
            Check(_game.Page=="" && Captured(),"Closing settings resumes captured mouse look");
        }

        void Click(string name)
        {
            var button=_game.FindChildren(name,"Button",true,false).OfType<Button>().Single(b=>b.IsVisibleInTree());
            ButtonAt(button.GetGlobalRect().GetCenter(),MouseButton.Left);
        }

        static float HalfFovTangent(Camera3D camera) => Mathf.Tan(Mathf.DegToRad(camera.Fov)*.5f);
        static float SkyFov(Godot.Environment environment) =>
            ((ShaderMaterial)environment.Sky.SkyMaterial).GetShaderParameter("fov_tan").AsSingle();
        static bool Captured() => Input.MouseMode == Input.MouseModeEnum.Captured;
        static void Motion(int dx, int dy)
        {
            var delta = new Vector2(dx,dy);
            Input.ParseInputEvent(new InputEventMouseMotion { Relative = delta, ScreenRelative = delta });
            Input.FlushBufferedEvents();
        }
    }

    private async Task CheckScreenshots()
    {
        var folder = OS.HasFeature("editor")
            ? Path.Combine(ProjectSettings.GlobalizePath("res://.."), "screenshots")
            : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "screenshots");
        _game.SetProcess(false);
        House.SetProcess(false);
        try
        {
            await Compare("house");
            _game.ToggleTown(); await Frames(2);
            await Compare("town");
            await Tap(Key.F7);
            Check(_game.Page == "journal", "Open the journal for a screenshot");
            await Compare("journal");
        }
        finally { House.SetProcess(true); _game.SetProcess(true); }

        async Task Compare(string place)
        {
            var known = Directory.Exists(folder) ? Directory.GetFiles(folder, "shot_*.png").ToHashSet() : new();
            await Frames(3);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var displayed = GetWindow().GetTexture().GetImage();
            await Tap(Key.F12);
            await Until(() => Directory.Exists(folder) && Directory.GetFiles(folder, "shot_*.png").Any(p => !known.Contains(p)),
                "Write the F12 screenshot in the game folder");
            var path = Directory.GetFiles(folder,"shot_*.png").Single(p => !known.Contains(p));
            using var saved = Image.LoadFromFile(path);
            displayed.Convert(Image.Format.Rgb8);
            saved.Convert(Image.Format.Rgb8);
            Check(saved.GetSize() == displayed.GetSize() && saved.GetData().AsSpan().SequenceEqual(displayed.GetData()),
                $"{place}: F12 saved the full {saved.GetWidth()} × {saved.GetHeight()} window, including HUD, to {path}");
        }
    }
}
