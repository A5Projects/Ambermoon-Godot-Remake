using System.Linq;
using System.Threading.Tasks;
using Godot;
using static RouteCheck;

internal static class RiddleCheck
{
    // Centres of turns along an on-foot route through the 19 × 19 map.
    private static readonly Vector2I[] Corners =
    {
        new(3, 2), new(9, 2), new(9, 7), new(11, 7), new(11, 11),
        new(9, 11), new(9, 14), new(7, 14), new(7, 16), new(8, 16)
    };

    public static async Task Run(Expedition game, RouteCheck driver)
    {
        var cellar = game.Cellar;
        Check(game.Below && cellar.Cell == Corners[0] && game.Journal.KnowsWine && !game.Journal.StoneOpened,
            "Enter the riddle route from the house with Wine learned");
        if (game.Page == "journal") await driver.Tap(Key.F7);
        await driver.Frames(4);
        for (int i = 1; i < Corners.Length; ++i)
            await Walk(Corners[i - 1], Corners[i]);
        Check(cellar.NearRiddle && !cellar.AnswerRiddle(0) && !cellar.RiddleSolved,
            "Wrong word leaves the stone head in place");
        if (driver.CheckingArtwork)
        {
            await driver.CompareSurfaces("stone-head", ("carved face",new Rect2I(365,214,220,125)),
                ("masonry beside the face",new Rect2I(202,189,86,183)));
            Check(cellar.NearRiddle && !cellar.RiddleSolved, "Stone head remains available after changing artwork");
        }
        await driver.Capture("godot-riddlemouth");
        await driver.Tap(Key.Space);
        Check(game.Page == "riddle", "Read the inscription on the stone head");
        if (GameText.German)
            Check(game.FindChildren("*","Button",true,false).OfType<Button>().Any(b=>b.IsVisibleInTree() && b.Text.StartsWith("„Wein“")),
                "The German riddle answers with Wein.");
        await driver.Tap(Key.Enter);
        Check(game.Page == "stone-open" && game.Journal.StoneOpened && cellar.RiddleSolved,
            "Answer Wine, set event bit 259:11, and remove the riddle wall");
        await driver.Tap(Key.Enter);
        if (driver.CheckingArtwork)
        {
            driver.ToggleArtwork();
            var wall = cellar.FindChild("Riddlemouth", recursive: true, owned: false) as Node3D;
            Check(wall != null && !wall.IsVisibleInTree() && !cellar.NearRiddle && cellar.RiddleSolved,
                "Switching artwork keeps the solved stone wall hidden");
        }
        await driver.Tap(Key.F7);
        Check(game.Page == "journal" && game.Journal.Goal == GameText.T("Find Grandfather’s equipment"),
            "Journal advances beyond the wine-cellar objective");
        await driver.Tap(Key.F7);

        var opening = new Vector2I(9, 16);
        await Walk(Corners[^1], opening);
        var savedFeet = cellar.Feet;
        KeyState(Key.Ctrl, true);
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.S, PhysicalKeycode = Key.S, Pressed = true, CtrlPressed = true });
        Input.FlushBufferedEvents();
        KeyState(Key.S, false);
        KeyState(Key.Ctrl, false);
        await Walk(opening, Corners[^1]);
        await driver.Tap(Key.F9);
        Check(cellar.Feet.DistanceTo(savedFeet) < 0.001f && cellar.Cell == opening &&
            game.Journal.StoneOpened && cellar.RiddleSolved, "Reload the checkpoint inside the opened passage");
        await Walk(opening, Corners[^1]);
        if (driver.CheckingAmber) await driver.WalkAmberRoute();
        for (int i = Corners.Length - 1; i > 0; --i)
            await Walk(Corners[i], Corners[i - 1]);
        KeyState(Key.S, true);
        try { await driver.WalkUntil(() => !game.Below, "Return up the west cellar stair"); }
        finally { KeyState(Key.S, false); }
        Check(game.House.PlayerCell == new Vector2I(2, 3) && game.House.Facing == 1 &&
            game.Journal.KnowsWine && (driver.CheckingAmber ? game.Journal.Inventory.HasItem(209) : game.Journal.Goal == GameText.T("Find Grandfather’s equipment")),
            "Upstairs at the east-facing landing with the stone-head objective completed");

        // Keep the entry heading throughout. W and S move east/west, D and A south/north.
        async Task Walk(Vector2I from, Vector2I to)
        {
            Vector2 direction = ((Vector2)(to - from)).Normalized();
            Key key = direction.X > 0 ? Key.W : direction.X < 0 ? Key.S : direction.Y > 0 ? Key.D : Key.A;
            Vector2 goal = (Vector2)to + new Vector2(0.5f, 0.5f);
            KeyState(key, true);
            try
            {
                while ((goal-cellar.Feet).Dot(direction)>.018f)
                {
                    await driver.Until(()=>game.Page=="map-story" || (goal-cellar.Feet).Dot(direction)<=.018f,
                        $"Cellar corridor {from} → {to}");
                    if (game.Page!="map-story") break;
                    KeyState(key,false);
                    await driver.Tap(Key.Enter);
                    KeyState(key,true);
                }
            }
            finally { KeyState(key, false); }
        }
    }
}
