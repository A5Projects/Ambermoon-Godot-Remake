using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

// Opt-in playtest. RoundTrip uses the same keys as a player. Only the isolated
// pacing fixture places a new player directly on the published measurement route.
public partial class RouteCheck : Node
{
    private readonly Expedition _game;
    private readonly string _mode;
    private readonly string _out;
    private bool Rendered => DisplayServer.GetName() != "headless";
    internal bool CheckingArtwork => _mode == "art";
    internal bool CheckingAmber => _mode == "story";
    private House House => _game.House;

    public RouteCheck(Expedition game, string mode)
    {
        _game = game;
        _mode = mode;
        _out = OS.GetCmdlineUserArgs().FirstOrDefault(s => s.StartsWith("--out="))?[6..]
            ?? OS.GetUserDataDir();
    }

    public override async void _Ready()
    {
        try
        {
            Directory.CreateDirectory(_out);
            await Frames(5);
            if ((CheckingArtwork || _mode is "house" or "town" or "aspect" or "hedge" or "pixels" or "mouse" or "screenshots" or "roofs") && !Rendered)
                throw new InvalidOperationException("The surface comparison requires a rendered window.");
            // The previous release-comparison fixtures always exercise the original art.
            if ((_mode is "walk" or "bed" or "doors" or "route" or "riddle") && _game.RestoredArtwork) await Tap(Key.B);
            if (CheckingAmber) await CheckAmberJourney();
            else if (_mode == "advanced-house-pets") await CheckHouseAndPets();
            else if (_mode == "advanced-event-sites") await CheckAdvancedEventSites();
            else if (_mode == "advanced-event-timing") await CheckAdvancedEventTiming();
            else if (_mode == "advanced-map-texts") await CheckAdvancedMapTexts();
            else if (_mode == "advanced-language") await CheckLanguageJourney();
            else if (_mode == "advanced-native") await CheckAdvancedNative();
            else if (_mode == "advanced-world") await CheckAdvancedViews();
            else if (_mode == "route" || _mode == "riddle" || CheckingArtwork) await RoundTrip();
            else if (_mode == "walk") await MeasureWalk();
            else if (_mode == "bed") await CheckBeds();
            else if (_mode == "house") await CheckHouseArt();
            else if (_mode == "doors") await CheckDoors();
            else if (_mode == "town") await CheckTown();
            else if (_mode == "aspect") await CheckAspect();
            else if (_mode == "hedge") await CheckHedges();
            else if (_mode == "pixels") await CheckClassicPixels();
            else if (_mode == "mouse") await CheckMouseLook();
            else if (_mode == "screenshots") await CheckScreenshots();
            else if (_mode == "roofs") await CheckRoofs();
            else if (_mode == "audio") await CheckAudioMotion();
            else if (_mode == "campaign") await CheckCampaign();
            else if (_mode == "inventory") await CheckInventory();
            else if (_mode == "world") await CheckWorldAtlas();
            else if (_mode == "party") await CheckRecruitment();
            else if (_mode == "locks") await CheckStoryLocks();
            else if (_mode == "decisions") await CheckMapDecision();
            else if (_mode == "equipment") await CheckEquipmentJourney();
            else if (_mode == "combat") await CheckCombatOptions();
            else if (_mode == "quest-journal") await CheckQuestJournal();
            else if (_mode == "campaign-events") await CheckCampaignEvents();
            else if (_mode == "encounters") await CheckCampaignEncounters();
            else if (_mode == "reg-start") await CheckRegStart();
            else if (_mode == "combat-screen") await CheckCombatScreen();
            else if (_mode == "blink") await CheckBlink();
            else if (_mode == "swimming") await CheckSwimming();
            else if (_mode == "party-packs") await CheckPartyPacks();
            else if (_mode == "visual-fixes") await CheckVisualFixes();
            else if (_mode == "npc-gait") await CheckNpcGait();
            else if (_mode == "lighting") await CheckLighting();
            else if (_mode == "floor-effects") await CheckFloorEffects();
            else if (_mode == "ui-fixes") await CheckUiFixes();
            else if (_mode == "instruments") await CheckInstruments();
            else if (_mode == "exchange") await CheckSaveExchange();
            else if (_mode == "native-codec") await CheckNativeSlotCodec();
            else if (_mode == "automap") await CheckAutomapProgress();
            else if (_mode == "chest-loot") await CheckChestLoot();
            else if (_mode == "pointer-actions") await CheckPointerActions();
            else if (_mode == "explore-menu") await CheckExplorationMenu();
            else if (_mode == "travel") await CheckTravelPoints();
            else if (_mode == "city-cave-visuals") await CheckCityCaveVisuals();
            else if (_mode == "quick-menu") await CheckQuickMenu();
            else if (_mode == "gamepad") await CheckGamepad();
            else throw new ArgumentException($"Unknown playtest: {_mode}");
            GD.Print("PASS " + _mode);
            GetTree().Quit();
        }
        catch (Exception e)
        {
            GD.PushError("FAIL " + _mode + " " + e);
            GetTree().Quit(1);
        }
    }

    public static void Check(bool success, string detail)
    {
        if (!success) throw new InvalidOperationException(detail);
        GD.Print("  " + detail);
    }

    public async Task Frames(int n)
    {
        for (int i = 0; i < n; ++i)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    public async Task Until(Func<bool> done, string operation)
    {
        ulong deadline = Time.GetTicksMsec() + 4000;
        while (!done())
        {
            if (Time.GetTicksMsec() >= deadline)
                throw new TimeoutException($"{operation}: house {House.PlayerCell}, cellar {_game.Cellar.Cell}, page {_game.Page}");
            await Frames(1);
        }
    }

    async Task ClearRouteEncounter()
    {
        if (_game.Page=="encounter") await Tap(Key.Enter);
        if (!_game.CombatActive) return;
        if (_mode=="party") await WinRegThroughOrders();
        else
        {
            // The amber route measures movement and story triggers with a fresh, unequipped hero.
            // Reg, encounter outcomes, and party recruitment have separate real-order checks.
            _game.ExecuteCommand("win");
            await Frames(1); await Tap(Key.Enter);
        }
        if (_game.Page=="battle-loot") await Tap(Key.Escape);
    }

    internal async Task WalkUntil(Func<bool> arrived,string operation)
    {
        ulong deadline=Time.GetTicksMsec()+4500;
        while (!arrived())
        {
            if (_game.CombatActive || _game.Page=="encounter")
            {
                await ClearRouteEncounter();
                deadline=Time.GetTicksMsec()+4500;
            }
            if (_game.Page=="map-story") await Tap(Key.Enter);
            else await Frames(1);
            if (Time.GetTicksMsec()>=deadline) throw new TimeoutException($"{operation}: map {_game.MapId}, page {_game.Page}, cellar {_game.Cellar.Feet}, world {_game.World?.Feet}");
        }
        await ClearRouteEncounter();
        while (_game.Page=="map-story") await Tap(Key.Enter);
    }

    public static void KeyState(Key key, bool pressed)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = pressed });
        Input.FlushBufferedEvents();
    }

    public async Task Tap(Key key)
    {
        KeyState(key,true);
        await Frames(1);
        KeyState(key,false);
        await Frames(2);
    }

    public async Task Capture(string name)
    {
        if (!Rendered || CheckingArtwork) return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var image = GetViewport().GetTexture().GetImage();
        var result = image.SavePng(Path.Combine(_out,name + ".png"));
        if (result != Error.Ok) throw new IOException("Capture " + result);
    }

    private static readonly (Vector2I Direction,Key Key)[] Moves = {
        (Vector2I.Up, Key.W), (Vector2I.Down, Key.S), (Vector2I.Left, Key.A), (Vector2I.Right, Key.D)
    };

    private async Task WalkTo(Vector2I goal)
    {
        var from = House.PlayerCell;
        var parents = new Dictionary<Vector2I,Vector2I> { [from] = from };
        var queue = new Queue<Vector2I>();
        queue.Enqueue(from);
        while (queue.TryDequeue(out var here) && !parents.ContainsKey(goal))
        {
            foreach (var (dir,_) in Moves)
            {
                var next = here + dir;
                if (House.IsWalkable(next) && parents.TryAdd(next,here)) queue.Enqueue(next);
            }
        }
        Check(parents.ContainsKey(goal), $"Reachable {from} → {goal}");
        var route = new Stack<Vector2I>();
        for (var p = goal; p != from; p = parents[p]) route.Push(p);
        while (route.TryPop(out var cell))
        {
            var key = Moves.First(m => m.Direction == cell - House.PlayerCell).Key;
            KeyState(key,true);
            await Until(() => _game.MapId!=258 || House.PlayerCell == cell, $"Walk to {cell}");
            KeyState(key,false);
            if (_game.Page == "bedside") await Tap(Key.Enter);
            if (_game.MapId!=258) return;
            await Until(() => _game.MapId!=258 || !House.IsMoving, "Finish accepted step");
            if (CampaignEdition.Advanced && _game.MapId==258 && _game.Page=="map-story") await Tap(Key.Enter);
            if (_game.MapId!=258) return;
        }
    }

    private async Task RoundTrip()
    {
        Check(House.PlayerCell == new Vector2I(1,14) && !_game.Below, "Initial save, 258 (1,14)");
        await Capture("godot-house");
        if (CheckingArtwork)
        {
            Check(_game.RestoredArtwork, "New game starts with redrawn artwork");
            await CompareSurfaces("house", ("oak floor",new Rect2I(165,365,77,57)),
                ("wall divider",new Rect2I(488,198,34,214)));
        }
        else if (_mode == "route")
        {
            var startPose = House.DisplayFeet;
            await Tap(Key.B);
            Check(House.RestoredArtwork && House.DisplayFeet == startPose,"Artwork switch retains pose");
            await Tap(Key.B);
            Check(!House.RestoredArtwork,"Restore original artwork");
        }
        await WalkTo(new Vector2I(1,13));
        await Tap(Key.D); // face the bed
        await Tap(Key.Space);
        Check(_game.Page == "greeting" && !_game.Journal.KnowsWine, "Greet NPC 1, wine still unknown");
        await Capture("godot-conversation");
        await Tap(Key.Enter);
        Check(_game.Page == "story", "Choose dictionary word 0, Hello");
        await Tap(Key.Enter);
        Check(_game.Journal.KnowsWine && _game.Journal.Introduced, "Word 1 and variable 1 set");
        await Tap(Key.Enter); // leave the bedside after his farewell
        await Tap(Key.Space);
        await Tap(Key.Enter);
        Check(_game.Page == "repeat", "Repeated Hello takes NPC event 12");
        await Tap(Key.Enter);
        await Tap(Key.Enter);

        await WalkTo(new Vector2I(6,16));
        KeyState(Key.W,true);
        await ToSignal(GetTree().CreateTimer(.5), SceneTreeTimer.SignalName.Timeout);
        KeyState(Key.W,false);
        Check(House.PlayerCell == new Vector2I(6,16) && !House.IsWalkable(new(6,15)), "Table edge blocks held Up");
        if (CheckingArtwork) await ToggleDuringHouseWalk();
        await WalkTo(new Vector2I(5,14));
        await WalkTo(new Vector2I(7,14));
        await WalkTo(new Vector2I(7,16));
        if (CheckingAmber)
        {
            await WalkTo(At(6,6));
            await Tap(Key.W);
            await Tap(Key.Space);
            await TakeQuestStock(130,one:true);
            await Tap(Key.Escape);
        }
        await WalkTo(new Vector2I(1,3));
        Check(_game.Below && _game.Cellar.Cell == new Vector2I(3,2), "Walk down the actual stairs to 259 (3,2)");
        await Frames(3);
        Check(_game.Cellar.Feet.DistanceTo(new Vector2(3.5f,2.5f)) < .001f,"No held house input moves the landing pose");
        await AcknowledgeCellarArrival();
        await Capture("godot-cellar");
        if (CheckingArtwork)
        {
            Check(!_game.RestoredArtwork && !_game.Cellar.RestoredArtwork, "Original mode carries down the stairs");
            await CompareSurfaces("cellar", ("cellar floor",new Rect2I(397,386,160,91)),
                ("corridor wall",new Rect2I(62,143,212,137)));
            await ToggleDuringCellarWalk();
        }
        await Tap(Key.F7);
        Check(_game.Page == "journal" && _game.Journal.Goal == "Go to the wine cellar", "Cellar entry preserves active objective");
        await Tap(Key.F7);
        if (_mode == "riddle" || CheckingArtwork || CheckingAmber)
        {
            await RiddleCheck.Run(_game,this);
            if (CheckingArtwork)
                Check(!_game.RestoredArtwork && !House.RestoredArtwork, "Original mode carries back upstairs after the puzzle");
            return;
        }
        KeyState(Key.W,true);
        await WalkUntil(() => _game.Cellar.Cell != new Vector2I(3,2), "Walk east away from stairs");
        KeyState(Key.W,false);
        KeyState(Key.S,true);
        await WalkUntil(() => !_game.Below, "Back into the west stair");
        KeyState(Key.S,false);
        Check(House.PlayerCell == new Vector2I(2,3) && House.Facing == 1, "Return to 258 (2,3) facing east");
        Check(_game.Journal.KnowsWine && _game.Journal.Goal == "Go to the wine cellar", "Returned with word and objective intact");
        await Capture("godot-return");
        Checkpoint.Save(_game);
        await Tap(Key.F9);
        await Tap(Key.A);
        Check(_game.Below && _game.Page=="","After reloading, the second descent goes straight into exploration.");
    }

    async Task AcknowledgeCellarArrival()
    {
        var g=_game;
        var source=WorldAtlas.Map(259);
        var entry=WorldAtlas.EventAt(259,g.Cellar.Cell,g.Journal.Events);
        Check(g.Below && g.Page=="map-story" && entry?.Type=="MapText" &&
            g.FindChildren("*","Label",true,false).OfType<Label>().Any(l=>l.IsVisibleInTree() &&
                l.Text==g.Journal.FormatText(source.GetText(entry.TextIndex))),"The authored cellar message opens on the first landing.");
        await Tap(Key.Enter);
        Check(g.Page=="" && WorldAtlas.EventAt(259,g.Cellar.Cell,g.Journal.Events)==null,
            "Acknowledging the arrival runs the one-time map event.");
    }

    internal void ToggleArtwork()
    {
        var cellar = _game.Cellar;
        var journal = _game.Journal;
        var housePose = (House.PlayerCell, House.DisplayFeet, House.CameraOrigin, House.Facing, House.WalkerFrame, House.IsMoving, House.Prompt);
        var eyePose = (cellar.Feet, cellar.Heading, cellar.NearRiddle, cellar.NearStairs, cellar.RiddleSolved);
        var progress = (_game.Below, _game.Page, journal.KnowsWine, journal.StoneOpened, journal.Goal);
        bool expected = !_game.RestoredArtwork;
        KeyState(Key.B,true);
        KeyState(Key.B,false);
        Check(_game.RestoredArtwork == expected && House.RestoredArtwork == expected && cellar.RestoredArtwork == expected,
            "B switches both views to " + (expected ? "redrawn" : "original"));
        Check(housePose == (House.PlayerCell, House.DisplayFeet, House.CameraOrigin, House.Facing, House.WalkerFrame, House.IsMoving, House.Prompt)
            && eyePose == (cellar.Feet, cellar.Heading, cellar.NearRiddle, cellar.NearStairs, cellar.RiddleSolved)
            && progress == (_game.Below, _game.Page, journal.KnowsWine, journal.StoneOpened, journal.Goal),
            "B preserves both poses, interaction range and quest state");
    }

    private async Task ToggleDuringHouseWalk()
    {
        var start = House.CameraOrigin;
        KeyState(Key.S,true);
        try
        {
            await Until(() => House.IsMoving && House.CameraOrigin.Y > start.Y, "Start scrolling past the table");
            var before = House.DisplayFeet;
            var camera = House.CameraOrigin;
            ToggleArtwork();
            await Until(() => House.DisplayFeet.Y > before.Y && House.CameraOrigin.Y > camera.Y,
                "Continue walking and scrolling with Down still held");
            GD.Print("  House walker and scrolling camera continued with Down held across B");
        }
        finally { KeyState(Key.S,false); }
        await Until(() => !House.IsMoving, "Finish the displayed step");
    }

    private async Task ToggleDuringCellarWalk()
    {
        var cellar = _game.Cellar;
        var start = cellar.Feet;
        KeyState(Key.W,true);
        try
        {
            await Until(() => cellar.Feet.X > start.X, "Leave the stair landing");
            var before = cellar.Feet;
            ToggleArtwork();
            await Until(() => cellar.Feet.X > before.X, "Continue through the cellar with Forward still held");
            GD.Print("  First-person camera continued with Forward held across B");
        }
        finally { KeyState(Key.W,false); }
    }

    internal async Task CompareSurfaces(string room, params (string Material, Rect2I Bounds)[] patches)
    {
        // Freeze animation clocks for the three still frames. The movement checks
        // above run with normal process timing and held physical key events.
        bool initial = _game.RestoredArtwork;
        House.SetProcess(false);
        _game.SetProcess(false);
        try
        {
            if (_game.RestoredArtwork) ToggleArtwork();
            using var native = await WorldFrame();
            ToggleArtwork();
            using var redrawn = await WorldFrame();
            ToggleArtwork();
            using var originalAgain = await WorldFrame();
            Check(native.GetData().AsSpan().SequenceEqual(originalAgain.GetData()),
                $"{room} original pixels return exactly after B twice");
            foreach (var (material,bounds) in patches)
            {
                double changed = ChangedPixels(native,redrawn,bounds);
                Check(changed > .02,$"{room} changed pixels in {material} {changed:P1}");
            }
            if (native.SavePng(Path.Combine(_out,room + "-original.png")) != Error.Ok ||
                redrawn.SavePng(Path.Combine(_out,room + "-redrawn.png")) != Error.Ok)
                throw new IOException("Unable to write the " + room + " comparison.");
        }
        finally
        {
            if (_game.RestoredArtwork != initial) ToggleArtwork();
            _game.SetProcess(true);
            House.SetProcess(true);
        }
    }

    private async Task<Image> WorldFrame()
    {
        // Let the subviewport draw the new textures before sampling the parent.
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var viewport = _game.InTown ? _game.Town!.GetViewport() : _game.Below ? _game.Cellar.GetViewport() : House.GetViewport();
        var world = viewport.GetTexture().GetImage();
        world.Convert(Image.Format.Rgb8);
        return world;
    }

    private static double ChangedPixels(Image native, Image redrawn, Rect2I region)
    {
        using var nativePatch = native.GetRegion(region);
        using var redrawnPatch = redrawn.GetRegion(region);
        byte[] a = nativePatch.GetData(), b = redrawnPatch.GetData();
        int different = 0;
        for (int i = 0; i < a.Length; i += 3)
            if (a[i] != b[i] || a[i+1] != b[i+1] || a[i+2] != b[i+2]) different++;
        return (double)different / region.Area;
    }

    private async Task MeasureWalk()
    {
        if (!Rendered) throw new InvalidOperationException("The pacing fixture requires a rendered window.");
        House.RestorePose(new Vector2I(18,6),2);
        await ToSignal(GetTree().CreateTimer(2), SceneTreeTimer.SignalName.Timeout);
        int cap = Engine.MaxFps;
        var lines = new List<string> { "elapsed_s,callback_s,cell_x0,cell_y0,camera_x_px,camera_y_px,feet_x_px,feet_y_px" };
        ulong start = Time.GetTicksUsec(), prev = start;
        void Sample()
        {
            ulong now = Time.GetTicksUsec();
            var cell = House.PlayerCell;
            var camera = House.CameraOrigin;
            var feet = House.DisplayFeet;
            lines.Add(string.Create(CultureInfo.InvariantCulture,
                $"{(now-start)*.000001:F7},{(now-prev)*.000001:F7},{cell.X},{cell.Y},{camera.X:F4},{camera.Y:F4},{feet.X:F4},{feet.Y:F4}"));
            prev = now;
        }
        Sample();
        RenderingServer.FramePostDraw += Sample;
        try
        {
            KeyState(Key.S,true);
            await Until(() => House.PlayerCell.Y >= 12, "Six-tile walk");
            KeyState(Key.S,false);
            await ToSignal(GetTree().CreateTimer(.6),SceneTreeTimer.SignalName.Timeout);
        }
        finally { RenderingServer.FramePostDraw -= Sample; }
        Check(House.PlayerCell == new Vector2I(18,12), "Six accepted south steps");
        var file = Path.Combine(_out,$"godot-walk-{cap}.csv");
        File.WriteAllLines(file,lines);
        GD.Print($"Rendered {RenderingServer.GetVideoAdapterName()}, {cap} fps cap, {lines.Count-1} samples");
    }
}
