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
