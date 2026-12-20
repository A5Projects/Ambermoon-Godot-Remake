using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    private async Task CheckTown()
    {
        SetLightingHour(12); // This comparison uses the published noon sky palette.
        var bedside = House.PlayerCell;
        _game.ToggleTown(); await Frames(2);
        var town = _game.Town!;
        Check(_game.InTown && town.Feet.DistanceTo(new Vector2(15.5f,28.5f)) < .001f,"ToggleTown enters at the published south gate");
        Check(town.People.Count > 0 && !town.UseModels && town.ModelCount == 0,"Residents are placed on map 263 with procedural 3D prop meshes disabled");
        var drawings = town.FindChild("ScenerySprites",true,false).FindChildren("*","Sprite3D",true,false).OfType<Sprite3D>().ToArray();
        Check(!town.UseModels && drawings.Length == 198 && drawings.All(s => s.IsVisibleInTree()
            && s.Billboard == BaseMaterial3D.BillboardModeEnum.FixedY
            && s.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off
            && s.Texture.ResourcePath.StartsWith("res://art/town/scenery/",StringComparison.Ordinal)
            && s.Scale.X > 0 && s.Scale.Y > 0 && s.PixelSize > 0),
            "All 198 placed objects open as registered, camera-facing painted sprites");
        var townView = town.GetViewport();
        await Capture("town-window");
        _game.SetProcess(false);
        try
        {
            town.People.Elapsed = 0;
            await CompareTown("gate");
            Check(town.RestorePose(new(21.5f,28.5f),0,0),"Place the camera on the published orchard comparison square");
            await CompareTown("orchard");
            Check(town.RestorePose(new(22.5f,28.51f),0,0),"Approach the original broadleaf on the east lane");
            await CompareTown("oak");
            Check(town.RestorePose(new(15.5f,16.5f),0,0),"Place the camera at the park well");
            await CompareTown("well");
            for (int i = 0; i < Spannenberg.Views.Length; i++)
            {
                var stop = Spannenberg.Views[i];
                _game.VisitNextView(); await Frames(2);
                Check(town.Feet.DistanceTo(stop.Feet) < .001f,"VisitNextView reaches " + stop.Name);
                await CompareTown("view-" + i);
            }
            _game.VisitNextView(); await Frames(2);
            Check(town.Feet.DistanceTo(new Vector2(15.5f,28.5f)) < .001f,"VisitNextView completes the circuit at the city gate");
            var resident = town.People.Residents.First(r => r.Name.Equals("OTRAM",StringComparison.OrdinalIgnoreCase));
            Vector2 residentEye = default;
            foreach (var direction in new[]{Vector2.Right,Vector2.Down,Vector2.Left,Vector2.Up})
            {
                var feet = resident.Feet + direction * .74f;
                if (!town.CanStand(feet)) continue;
                var face = resident.Feet - feet;
                town.RestorePose(feet,Mathf.Atan2(face.X,-face.Y),-.05f);
                residentEye = feet;
                break;
            }
            Check(residentEye != default,"Stand within a tile of Otram's original placement");
            await CompareTown("resident");
            await CheckResidentBillboard(town,resident.Feet);
            if (OS.GetCmdlineUserArgs().Contains("--film")) await RecordTown(town,resident.Feet,residentEye);
            foreach (bool newScenery in new[]{false,true})
            {
                _game.SetSceneryNew(newScenery);
                Check(!town.CanStand(new(19.50f,27.50f)) && town.CanStand(new(19.84f,27.50f)),
                    "The oak's trunk is solid and its overhanging canopy is walkable");
                Check(town.RestorePose(new(15.5f,19.5f),Mathf.Pi,0),"Stand at the park's southern opening");
                for (int i = 0; i < 10; i++) town.Step(Vector2.Down,0,.1);
                Check(town.Feet.Y > 21,"Walk through the park's open hedge arch");
            }
            _game.SetSceneryNew(true);
            Check(town.RestorePose(new(15.5f,28.5f),Mathf.Pi,0),"Stand inside the city gates");
            for (int i = 0; i < 8; i++) town.Step(Vector2.Down,0,.1);
            Check(town.Feet.Y is > 28.5f and < 29,"The closed city exit stops the camera at the gate");
        }
        finally { _game.SetProcess(true); }

        Check(town.RestorePose(new(21.5f,28.5f),0,0),"Begin the physical input test in the east street");
        var start = town.Feet;
        KeyState(Key.W,true);
        try
        {
            await Until(() => start.DistanceTo(town.Feet) > .12f,"Walk between town objects");
            var p = town.Feet;
            await Tap(Key.B);
            Check(!town.RestoredArtwork && town.Feet.Y < p.Y,"B keeps the camera moving down the same street");
            await Tap(Key.B);
            p = town.Feet;
            await Tap(Key.V);
            Check(!_game.SceneryNew && town.SceneryArtwork == Artwork.Original && town.RestoredArtwork && town.Feet.Y < p.Y,
                "V switches scenery to classic 2D sprites during a continuous stride");
            await Tap(Key.V);
            Check(_game.SceneryNew && town.SceneryArtwork == Artwork.Redrawn,"V restores redrawn scenery sprites");
        }
        finally { KeyState(Key.W,false); }
        var beforeTurn = town.Heading;
        await Tap(Key.E);
        Check(town.Heading != beforeTurn,"Keyboard turning changes the street view");
        var beforeSave = town.Feet;
        Checkpoint.Save(_game);
        _game.VisitNextView(); await Frames(2);
        await Tap(Key.F9);
        Check(_game.InTown && town.Feet.DistanceTo(beforeSave) < .001f,"A town checkpoint restores the street position");
        _game.ToggleTown(); await Frames(2);
        Check(!_game.InTown && !_game.Below && House.PlayerCell == bedside,"Return to the same bedside");
        House.RestorePose(new(2,3),3);
        await Tap(Key.A);
        Check(_game.Below,"Enter the cellar via the original stair");
        await AcknowledgeCellarArrival();
        var landing = _game.Cellar.Feet;
        _game.ToggleTown(); await Frames(2);
        Checkpoint.Save(_game);
        await Tap(Key.F9);
        _game.ToggleTown(); await Frames(2);
        Check(!_game.InTown && _game.Below && _game.Cellar.Feet == landing,"A saved town visit returns to its cellar landing");

        async Task CompareTown(string name)
        {
            var pose = (town.Feet,town.Heading,town.Pitch,town.People.Elapsed);
            if (!town.RestoredArtwork) await Tap(Key.B);
            if (!_game.SceneryNew) await Tap(Key.V);
            await Frames(6);
            using var redrawn = await TownFrame(townView);
            await Tap(Key.V);
            Check(!_game.SceneryNew && town.SceneryArtwork == Artwork.Original && town.RestoredArtwork,
                name + " switches scenery to classic 2D with V while keeping redrawn walls");
            using var classicScenery = await TownFrame(townView);
            await Tap(Key.B);
            using var original = await TownFrame(townView);
            await Tap(Key.B);
            Check(_game.SceneryNew && town.SceneryArtwork == Artwork.Redrawn && town.RestoredArtwork,
                name + " restores redrawn walls and scenery with B");
            await Frames(6);
            using var again = await TownFrame(townView);
            Check(pose == (town.Feet,town.Heading,town.Pitch,town.People.Elapsed),name + " compares the same pose and residents");
            byte[] beforeBytes = redrawn.GetData(), afterBytes = again.GetData();
            int maxDiff = 0, drifted = 0;
            if (beforeBytes.Length == afterBytes.Length)
            {
                for (int i = 0; i < beforeBytes.Length; i += 3)
                {
                    int diff = Math.Max(Math.Abs(beforeBytes[i] - afterBytes[i]),
                        Math.Max(Math.Abs(beforeBytes[i + 1] - afterBytes[i + 1]), Math.Abs(beforeBytes[i + 2] - afterBytes[i + 2])));
                    if (diff > maxDiff) maxDiff = diff;
                    if (diff > 1) drifted++;
                }
            }
            double driftRatio = beforeBytes.Length > 0 ? (double)drifted / (beforeBytes.Length / 3) : 0;
            Check(beforeBytes.Length == afterBytes.Length && maxDiff <= 3 && driftRatio < 0.001,
                $"{name} returns to the same redrawn pixels (maxDiff={maxDiff}, drifted={driftRatio:P3})");
            Check(ChangedPixels(original,redrawn,new Rect2I(Vector2I.Zero,redrawn.GetSize())) > .15,name + " has distinct full artwork");
            if (name == "gate")
            {
                var high = original.GetPixel(480,45);
                var low = original.GetPixel(480,122);
                Check(Math.Abs(high.R8-51) <= 17 && Math.Abs(low.R8-119) <= 17 &&
                    Math.Abs(high.G8-204) <= 5 && Math.Abs(low.B8-204) <= 5 && low.R8-high.R8 >= 51,
                    $"Original noon sky restores the published turquoise bands ({high.ToHtml(false)}, {low.ToHtml(false)})");
            }
            if (name is "orchard" or "well" or "oak" or "view-4") Check(ChangedPixels(classicScenery,redrawn,new Rect2I(Vector2I.Zero,redrawn.GetSize())) > .005,
                name + " changes visible scenery independently with V");
            foreach (var (suffix,image) in new[]{("original",original),("classic-scenery",classicScenery),("redrawn",redrawn)})
                if (image.SavePng(Path.Combine(_out,name+"-"+suffix+".png")) != Error.Ok) throw new IOException("Town capture");
        }
    }

    private async Task<Image> TownFrame(Viewport view)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var frame = view.GetTexture().GetImage();
        frame.Convert(Image.Format.Rgb8);
        return frame;
    }

    private async Task CheckResidentBillboard(Spannenberg town, Vector2 resident)
    {
        var sprite = town.FindChildren("Billboard","Sprite3D",true,false).OfType<Sprite3D>().Single(s => {
            var origin = s.GetParent<Node3D>().GlobalPosition;
            return (new Vector2(origin.X+.5f,origin.Z+.5f)-resident).Length() < .02f;
        });
        Check(sprite.Billboard == BaseMaterial3D.BillboardModeEnum.FixedY,"Otram uses an upright rotating 2D sprite");
        int previous = 0;
        foreach (var direction in new[]{Vector2.Right,Vector2.Left})
        {
            var feet = resident + direction * .74f;
            Check(town.RestorePose(feet,Mathf.Atan2(-direction.X,direction.Y),-.05f),"Walk around to the other side of Otram");
            using var visible = await TownFrame(town.GetViewport());
            sprite.Hide();
            using var background = await TownFrame(town.GetViewport());
            sprite.Show();
            int width = visible.GetWidth(), left = width, right = -1;
            var pixels = visible.GetData(); var clear = background.GetData();
            for (int i = 0; i < pixels.Length; i += 3)
            {
                if (Math.Abs(pixels[i]-clear[i]) + Math.Abs(pixels[i+1]-clear[i+1]) + Math.Abs(pixels[i+2]-clear[i+2]) < 20) continue;
                int x = i / 3 % width;
                left = Math.Min(x,left); right = Math.Max(x,right);
            }
            int span = right - left + 1;
            Check(span >= 30 && (previous == 0 || Math.Abs(span-previous) <= 5),
                $"Otram keeps a readable, camera-facing silhouette ({span} screen pixels across)");
            previous = span;
        }
    }

    private async Task RecordTown(Spannenberg town, Vector2 resident, Vector2 residentEye)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_out,"movie"));
        int frameNumber = 0;
        // Repeat the same walking arc with redrawn and classic 2D oak billboards.
        // The camera is aimed at the same trunk at every step in both passes.
        var trunk = new Vector2(19.5f,27.5f);
        foreach (bool newScenery in new[]{true,false})
        {
            _game.SetSceneryNew(newScenery);
            for (int i = 0; i < 120; i++)
            {
                float a = Mathf.Lerp(.25f,2.4f,i/119f);
                var offset = new Vector2(Mathf.Sin(a),Mathf.Cos(a)) * 1.03f;
                if (!town.RestorePose(trunk+offset,Mathf.Atan2(-offset.X,offset.Y),.005f))
                    throw new InvalidOperationException("The orchard camera crossed a prop");
                await WriteFrame();
            }
        }
        _game.SetSceneryNew(true);
        foreach (var (_,feet,target,pitch) in Spannenberg.Views)
        {
            var aim = target - feet;
            var heading = Mathf.Atan2(aim.X,-aim.Y);
            for (int i = 0; i < 60; i++)
            {
                town.RestorePose(feet,heading + Mathf.Lerp(-.16f,.16f,i/59f),pitch + .055f);
                town.People.Advance(1.0/30);
                await WriteFrame();
            }
        }
        town.People.Elapsed = 0;
        var aimAtResident = resident - residentEye;
        town.RestorePose(residentEye,Mathf.Atan2(aimAtResident.X,-aimAtResident.Y),-.05f);
        foreach (bool painted in new[]{false,true})
        {
            town.SetArtwork(painted ? Artwork.Redrawn : Artwork.Original);
            for (int i = 0; i < 45; i++) await WriteFrame();
        }
        async Task WriteFrame()
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var pixels = town.GetViewport().GetTexture().GetImage();
            if (pixels.SaveJpg(Path.Combine(folder.FullName,$"{frameNumber++:D4}.jpg"),.96f) != Error.Ok)
                throw new IOException("Town walkthrough capture");
        }
    }
}
