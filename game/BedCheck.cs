using System;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    private async Task CheckBeds()
    {
        var foot = House.OccupiedBedFoot;
        var emptyBed = new Vector2I(27,22);
        foreach (bool redrawn in new[] { false, true })
        {
            if (_game.RestoredArtwork != redrawn) await Tap(Key.B);
            foreach (var (beside, toward) in new[] {
                (foot + Vector2I.Left, Key.D), (foot + Vector2I.Right, Key.A), (foot + Vector2I.Down, Key.W) })
            {
                House.RestorePose(beside, 2);
                byte[]? before = Rendered && beside.Y == foot.Y ? await OccupiedBedPixels() : null;
                await Tap(toward);
                Check(House.PlayerCell == beside && !House.IsMoving && House.WalkerFrame is >= 0 and < 12,
                    $"Approaching the occupied bed from {beside} keeps the walker beside it");
                if (before != null)
                {
                    var after = await OccupiedBedPixels();
                    Check(before.AsSpan().SequenceEqual(after), "Grandfather, the quilt and both bedposts stay fixed");
                }
                await Tap(Key.Space);
                Check(_game.Page == "greeting", "Speak to Grandfather from this approach");
                await Tap(Key.Escape);
            }

            House.RestorePose(emptyBed + Vector2I.Left, 1);
            await CheckFurnitureStep(Key.D, emptyBed, 16);
            await CheckFurnitureStep(Key.A, emptyBed + Vector2I.Left, 10);
            House.RestorePose(new Vector2I(5,16), 0);
            await CheckFurnitureStep(Key.W, new Vector2I(5,15), 13);
        }

        var oldSave = new Checkpoint(1,258,foot.X,foot.Y,1,3.5f,2.5f,Mathf.Pi / 2,true,true,true,true);
        Check(oldSave.Apply(_game) && House.PlayerCell == foot + Vector2I.Left && House.Facing == 1
            && _game.Journal.KnowsWine && _game.Journal.StoneOpened && _game.Journal.BedsideSeen,
            "An earlier checkpoint on the occupied bed loads at the bedside with quest progress");
    }

    private async Task<byte[]> OccupiedBedPixels()
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var houseFrame = House.GetViewport().GetTexture().GetImage();
        var topLeft = (Vector2I)(((Vector2)(House.GrandfatherCell * 16) - House.CameraOrigin) * 3);
        using var bed = houseFrame.GetRegion(new Rect2I(topLeft, new Vector2I(48,96)));
        return bed.GetData();
    }

    private async Task CheckFurnitureStep(Key key, Vector2I goal, int restingFrame)
    {
        KeyState(key,true);
        try { await Until(() => House.IsMoving, "Start step at the furniture"); }
        finally { KeyState(key,false); }
        await Until(() =>
        {
            if (House.IsMoving && House.WalkerFrame is < 0 or >= 12)
                throw new InvalidOperationException("The moving walker is carrying a furniture frame");
            return !House.IsMoving;
        }, "Finish step at the furniture");
        Check(House.PlayerCell == goal && House.WalkerFrame == restingFrame,
            $"Finish the step at {goal} and display frame {restingFrame} at rest");
    }
}
