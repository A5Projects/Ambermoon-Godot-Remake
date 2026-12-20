using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    private async Task CheckClassicPixels()
    {
        await Tap(Key.P);
        Check(_game.Classic2x && !House.RestoredArtwork,"P opens Classic 2× directly from Redrawn");
        await Pair("bedside");
        await Tap(Key.Space);
        var pictures = _game.FindChildren("*","TextureRect",true,false).OfType<TextureRect>()
            .Where(s => s.IsVisibleInTree()).Select(s => s.Texture?.ResourcePath).ToArray();
        Check(pictures.Contains("res://art/classic2x/house/hero.png") &&
            pictures.Contains("res://art/classic2x/house/grandfather.png"),"Both portraits use the original 2× art");
        await Tap(Key.Escape);
        House.RestorePose(new(6,16),2);
        var start = House.CameraOrigin;
        KeyState(Key.S,true);
        try
        {
            await Until(() => House.CameraOrigin.Y > start.Y,"Begin scrolling the house in Classic 2×");
            var before = House.DisplayFeet;
            await Tap(Key.P);
            await Until(() => House.DisplayFeet.Y > before.Y,"Continue the same walk in Original");
            await Tap(Key.P);
        }
        finally { KeyState(Key.S,false); }
        await Until(() => !House.IsMoving,"Finish the step");
        _game.ToggleTown(); await Frames(2);
        var town = _game.Town!;
        Check(_game.InTown && _game.Classic2x,"Carry the selected pixel scale to Spannenberg");
        await Pair("townsman");
        for (int i = 0; i < Spannenberg.Views.Length; ++i) { _game.VisitNextView(); await Frames(2); }
        Check(town.Feet.DistanceTo(new(24.50f,28.28f)) < .001f && Mathf.IsEqualApprox(town.Pitch,-.27f),
            "Dev Landmark faces the small bush cluster in the lane");
        await Pair("bushes");
        Check(town.RestorePose(new(21.5f,28.5f),0,0),"Face the oak avenue and repeated paving");
        await Pair("avenue");
        var feet = town.Feet;
        KeyState(Key.W,true);
        try
        {
            await Until(() => town.Feet.DistanceTo(feet) > .14f,"Begin the avenue walk");
            var before = town.Feet;
            await Tap(Key.P);
            Check(town.Feet.Y < before.Y && !_game.Classic2x,"P keeps the existing 3D stride");
            await Tap(Key.P);
        }
        finally { KeyState(Key.W,false); }
        _game.ToggleTown(); await Frames(2);
        House.RestorePose(new(2,3),3);
        await Tap(Key.A);
        Check(_game.Below && _game.Classic2x,"Descend the house stair using Classic 2×");
        await AcknowledgeCellarArrival();
        var cellar = _game.Cellar;
        Check(cellar.RestorePose(new(11.22f,9.62f),Mathf.Pi/2,false),"Stand by the corrected cellar door");
        await Pair("cellar-door");

        async Task Pair(string name)
        {
            _game.SetProcess(false);
            House.SetProcess(false);
            try
            {
                var pose = (House.DisplayFeet,House.CameraOrigin,House.WalkerFrame,_game.Cellar.Feet,_game.Cellar.Heading,
                    _game.Town?.Feet,_game.Town?.Heading,_game.Town?.People.Elapsed);
                using var twice = await WorldFrame();
                await Tap(Key.P);
                Check(!_game.RestoredArtwork && !_game.Classic2x,"P selects the native pixels in " + name);
                using var original = await WorldFrame();
                await Tap(Key.P);
                await Tap(Key.B);
                Check(_game.RestoredArtwork,"B selects Redrawn in " + name);
                await Tap(Key.B);
                Check(_game.Classic2x,"B returns to the chosen Classic 2× in " + name);
                using var again = await WorldFrame();
                Check(twice.GetData().AsSpan().SequenceEqual(again.GetData()),name + " restores identical 2× pixels");
                Check(pose == (House.DisplayFeet,House.CameraOrigin,House.WalkerFrame,_game.Cellar.Feet,_game.Cellar.Heading,
                    _game.Town?.Feet,_game.Town?.Heading,_game.Town?.People.Elapsed),
                    name + " retains camera, animation and position");
                var changed = ChangedPixels(original,twice,new Rect2I(Vector2I.Zero,twice.GetSize()));
                Check(changed > .005,name + $" renders a visible change ({changed:P1})");
                if (original.SavePng(Path.Combine(_out,name+"-original.png")) != Error.Ok ||
                    twice.SavePng(Path.Combine(_out,name+"-2x.png")) != Error.Ok) throw new IOException("Classic capture");
            }
            finally { House.SetProcess(true); _game.SetProcess(true); }
        }
    }
}
