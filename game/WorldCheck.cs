using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    private async Task CheckWorldAtlas()
    {
        if (!Rendered) throw new InvalidOperationException("The world art check needs a rendered viewport.");
        await CheckWorldSky();
        if (OS.GetCmdlineUserArgs().Contains("--sky-only")) return;
        var catalog=WorldAtlas.Maps;
        Check(catalog.Count==441 && catalog.Count(m=>m.Is3D)==84 && catalog.Count(m=>m.Surface)==308,
            "441 English release maps, 84 first-person locations and 308 world sections");
        var visited=new HashSet<string>();
        int checkedMaps=0,flightLandings=0,stepped=0;
        // Start on dry ground so the real explorer exists before the ocean checks.
        Check(_game.GoTo(264),"Spannenberg inn opens through the exploration controller");
        var explorer=_game.World!;
        foreach (var place in catalog.OrderBy(m=>m.Surface).ThenBy(m=>m.Id))
        {
            var map=WorldAtlas.Map(place.Id);
            int total=map.Width*map.Height;
            if (map.Event.Length!=total || (place.Is3D ? map.Kind.Length!=total || map.Element.Length!=total
                : map.Walk.Length!=total || map.Pose.Length!=total || map.Back.Length!=total || map.Front.Length!=total))
                throw new InvalidOperationException($"Incomplete map {place.Id}");
            bool ocean=place.Surface && Array.IndexOf(map.Walk,(byte)1)<0;
            if (ocean) flightLandings++;
            explorer.Flying=ocean;
            if (!_game.GoTo(place.Id)) throw new InvalidOperationException($"Failed landing {place.Id} {place.Name}");
            checkedMaps++;
            string bank=place.Is3D ? $"lab-{map.Labdata}-{map.Palette}" : $"tiles-{map.Tileset}-{map.Palette}";
            if (_game.InWorld)
            {
                var p=explorer.Feet;
                if (!explorer.CanRestorePose(p,explorer.Heading,explorer.Pitch)) throw new InvalidOperationException($"Invalid spawn {place.Id}");
                // Use slight fractional moves to avoid stepping on an actual exit.
                foreach (var dir in new[]{Vector2.Right,Vector2.Left,Vector2.Up,Vector2.Down})
                {
                    explorer.Step(dir,0,1.0/60);
                    if (explorer.Feet.DistanceTo(p)>.0005f) {stepped++;break;}
                }
                if (visited.Add(bank))
                {
                    _game.SetProcess(false);
                    try
                    {
                        if (!_game.RestoredArtwork) await Tap(Key.B);
                        var redrawn=await WorldSample(bank+"-redrawn");
                        await Tap(Key.B);
                        var native=await WorldSample(bank+"-classic");
                        await Tap(Key.P);
                        var twice=await WorldSample(bank+"-2x");
                        if (redrawn.AsSpan().SequenceEqual(native) || twice.AsSpan().SequenceEqual(native))
                            throw new InvalidOperationException("Identical live treatments at a fixed camera: "+bank);
                        await Tap(Key.P);
                        await Tap(Key.B);
                        GD.Print($"  Rendered {bank} on map {place.Id} in all three treatments");
                    }
                    finally { _game.SetProcess(true); }
                }
            }
            if (checkedMaps%16==0)
            {
                // Yield between batches to let Godot release retired render RIDs.
                await Frames(2);
                GD.Print($"  Validated {checkedMaps}/441 maps");
            }
        }
        explorer.Flying=false;
        Check(checkedMaps==441 && visited.Count==38 && flightLandings==122,
            $"All {checkedMaps} maps loaded, {visited.Count} distinct tileset and labyrinth palettes rendered in all three treatments, {flightLandings} ocean sections visited in flight");
        Check(stepped>=430,$"A physical walking or flight step left the arrival square on {stepped} generic maps");
        Check(_game.GoTo(264,new Vector2I(18,14),2),"Inn exit approach");
        explorer.Interact();
        Check(_game.InTown,"Use the inn's source exit to return to the bespoke Spannenberg scene");
        Check(WorldAtlas.ChestAt(258,new Vector2I(1,1))==null,"An empty house cell has no chest interaction");
        Check(_game.GoTo(283),"Old Crypt landing");
        var pose=explorer.Feet;
        Check(!_game.GoTo(285,new Vector2I(-20,-20)) && explorer.MapId==283 && explorer.Feet==pose,
            "A rejected city landing preserves the crypt and its exact pose");
        var before=explorer.Feet;
        KeyState(Key.W,true);
        try
        {
            await Until(()=>explorer.Feet.DistanceTo(before)>.02f,"Advance in the crypt");
            var moving=explorer.Feet;
            await Tap(Key.B);
            Check(explorer.Feet.DistanceTo(moving)>.005f && !_game.RestoredArtwork,"B changes original art while moving in a dungeon");
        }
        finally { KeyState(Key.W,false); }
        await Tap(Key.B);
        Check(_game.GoTo(157,new Vector2I(24,11),0),"Walk up to Grandfather's front door on Lyramion");
        explorer.Interact();
        Check(!_game.InWorld && !_game.InTown && !_game.Below,"The world entrance leads to the existing house and quest");
        await Frames(5);
    }

    private async Task CheckWorldSky()
    {
        SetLightingHour(12); // Burnville noon sky band verification
        Check(_game.GoTo(285),"Enter Burnville for the published noon sky");
        if (_game.RestoredArtwork) await Tap(Key.B);
        await Frames(3);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        using var img=_game.World!.GetViewport().GetTexture().GetImage();
        using var bands=WorldAtlas.Texture("sky/285.png",false).GetImage();
        int matches=0,n=0;
        // The 72 source rows occupy the upper half of the 3D window. Both
        // columns look through the street opening at the same horizontal bands.
        foreach (float x in new[]{.42f,.57f})
        foreach (float y in new[]{.02f,.075f,.125f,.17f,.22f,.28f})
        {
            int py=(int)(y*img.GetHeight());
            int row=(int)((py+.5f)*2*bands.GetHeight()/img.GetHeight());
            var actual=img.GetPixel((int)(x*img.GetWidth()),py);
            var expected=bands.GetPixel(1,row);
            if (Math.Abs(actual.R8-expected.R8)<=2 && Math.Abs(actual.G8-expected.G8)<=2 && Math.Abs(actual.B8-expected.B8)<=2) matches++;
            n++;
        }
        Check(matches>=10,$"{matches}/{n} Burnville noon samples match the release's projected horizontal sky bands");
        await WorldSample("lab-8-5-classic");
        await Tap(Key.B);
    }

    private async Task<byte[]> WorldSample(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        using var img=_game.World!.GetViewport().GetTexture().GetImage();
        img.Resize(480,300,Image.Interpolation.Nearest);
        var colours=new HashSet<Color>();
        for (int y=0;y<img.GetHeight();y+=4)
        for (int x=0;x<img.GetWidth();x+=4) colours.Add(img.GetPixel(x,y));
        if (colours.Count<3) throw new InvalidOperationException("Empty world view "+name);
        if (img.SavePng(Path.Combine(_out,name+".png"))!=Error.Ok) throw new IOException("Capture failed: "+name);
        return img.GetData();
    }
}
