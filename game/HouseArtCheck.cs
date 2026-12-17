using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    // Sample the centre of a map tile in the world-only 960 × 489 capture.
    private Rect2I TileInterior(int x, int y)
    {
        var topLeft = (Vector2I)((new Vector2(x, y) * 16 - House.CameraOrigin) * 3);
        return new Rect2I(topLeft + new Vector2I(12, 12), new Vector2I(24, 24));
    }

    private async Task CheckHouseArt()
    {
        Check(_game.RestoredArtwork, "Open at Grandfather’s bedside with redrawn art");
        await CompareSurfaces("bedside", ("walking hero", TileInterior(1,14)),
            ("Grandfather", TileInterior(2,13)), ("quilt", TileInterior(2,14)),
            ("bookcase", TileInterior(13,12)));
        foreach (bool restored in new[] { false, true })
        {
            if (_game.RestoredArtwork != restored) ToggleArtwork();
            await Tap(Key.Space);
            Check(_game.Page == "greeting", "The bedside conversation still opens");
            string prefix = restored ? "redrawn_" : "";
            var pictures = _game.FindChildren("*", "TextureRect", true, false).OfType<TextureRect>()
                .Where(p => p.IsVisibleInTree()).Select(p => p.Texture?.ResourcePath).ToArray();
            Check(pictures.Contains($"res://art/house/{prefix}hero.png")
                && pictures.Contains($"res://art/house/{prefix}grandfather.png"),
                "The header and dialogue use the selected character portraits");
            await Capture("conversation-" + (restored ? "redrawn" : "original"));
            await Tap(Key.Escape);
        }

        House.RestorePose(new(10,7),0);
        await CompareSurfaces("kitchen", ("cooking hearth", TileInterior(10,5)), ("bench", TileInterior(10,2)));
        House.RestorePose(new(22,9),1);
        await CompareSurfaces("great-hall", ("dining table", TileInterior(25,7)), ("chair", TileInterior(24,6)));
        House.RestorePose(new(27,22),2);
        Check(House.WalkerFrame == 16, "Player rests in the empty bed");
        await CompareSurfaces("guest-room", ("sleeping player", TileInterior(27,21)), ("bed foot", TileInterior(27,22)));
        House.RestorePose(new(5,15),1);
        Check(House.WalkerFrame == 13, "Player occupies the chair beside the candle table");
        await CompareSurfaces("chair", ("seated player", TileInterior(5,15)));
        House.RestorePose(new(6,16),2);
        await ToggleDuringHouseWalk();
        if (OS.GetCmdlineUserArgs().Contains("--film")) await RecordHouseWalk();
    }

    // Film the same held-key movement at fixed time steps so disk capture speed
    // does not change the walk. The interactive test above runs on live frames.
    private async Task RecordHouseWalk()
    {
        string folder = Path.Combine(_out, "movie");
        Directory.CreateDirectory(folder);
        int nextFrame = 0;
        // Acknowledge the map's one-time bedside message before filming the walk.
        House.RestorePose(new(1,14),1);
        await WalkTo(new(1,15));
        House.SetProcess(false);
        try
        {
            if (!_game.RestoredArtwork) ToggleArtwork();
            House.RestorePose(new(1,14),1);
            await Hold(null, 21);
            await Hold(Key.S, 6);
            await Hold(null, 5);
            await Hold(Key.D, 11);
            ToggleArtwork();
            await Hold(Key.D, 13);
            await Hold(null, 16);
            ToggleArtwork();
            await Hold(Key.S, 7);
            await Hold(null, 14);

            House.RestorePose(new(22,11),0);
            await Hold(null, 12);
            await Hold(Key.W, 18);
            ToggleArtwork();
            await Hold(Key.W, 20);
            ToggleArtwork();
            await Hold(Key.A, 17);
            await Hold(null, 18);

            House.RestorePose(new(12,7),0);
            await Hold(null, 15);
            await Hold(Key.W, 13);
            await Hold(Key.D, 8);
            await Hold(null, 25);
        }
        finally { House.SetProcess(true); }

        async Task Hold(Key? key, int frames)
        {
            if (key.HasValue) KeyState(key.Value,true);
            try
            {
                for (int i = 0; i < frames; i++)
                {
                    House._Process(1.0 / 30);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    using var frame = GetViewport().GetTexture().GetImage();
                    if (frame.SaveJpg(Path.Combine(folder, $"{nextFrame++:D4}.jpg"), .96f) != Error.Ok)
                        throw new IOException("Unable to capture the house walkthrough");
                }
            }
            finally { if (key.HasValue) KeyState(key.Value,false); }
        }
    }
}
