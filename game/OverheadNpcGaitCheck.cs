using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckOverheadNpcGait()
    {
        using var pack=new ZipReader();
        Check(pack.Open("res://art/world/world.bin")==Error.Ok,"Open the release-derived overhead art.");
        _game.SetProcess(false);
        try
        {
            foreach(var (id,slot,first,count,hash) in new[]{
                (264,6,16,5,"140FAA56951CBF20FD5DCF0CD6580574527201B53B109AC127C4F49B4A5896F3"),
                (336,8,78,3,"01C2F03FB450268423EDDA13908A87E104A54450C94631DA6A66A327CDD0111D"),
                (440,1,57,1,"AFAE1F526954DE54AC857039C6DAB74E50BB4818CA880BEA22420B0917379B8F")})
            {
                var map=WorldAtlas.Map(id);
                var actor=map.ActiveActors.Single(a=>a.Slot==slot);
                var cell=actor.At(_game.Journal.Party.TimeSlot);
                var adjacent=new[]{Vector2I.Right,Vector2I.Left,Vector2I.Down,Vector2I.Up}.Select(d=>cell+d)
                    .First(p=>map.Contains(p) && map.Walk[map.Index(p)]!=0);
                Check(_game.GoTo(id,adjacent),$"Stand beside resident {slot} in {map.Name}.");
                var world=_game.World!;
                var room=world.GetChildren().OfType<WorldInterior>().Single();
                world.SetArtwork(Artwork.Original);
                string path=$"Original/textures/sprites2d/npc2d_p{map.Palette:00}.png";
                var sheet=WorldAtlas.Texture(path,false);
                using var native=new Image();
                Check(native.LoadPngFromBuffer(pack.ReadFile(path))==Error.Ok,"Decode the native character palette.");
                Rect2I Region(int tick)=>(Rect2I)OverheadNpcArt.Region(map.NpcGfxIndex,actor.GraphicIndex,id,slot,cell,tick,sheet);
                var rest=Region(0);
                using(var cel=native.GetRegion(rest))
                    Check(Convert.ToHexString(SHA256.HashData(cel.GetData()))==hash,
                        "The rest cel matches the release reader's 16 by 32 indexed drawing decoded to RGBA.");
                var phases=Enumerable.Range(0,200).Select(t=>Region(t)).ToArray();
                var drawn=phases.Distinct().OrderBy(r=>r.Position.Y).ThenBy(r=>r.Position.X).ToArray();
                Check(drawn.Length==count && drawn.Select((r,i)=>r==new Rect2I((first+i)%16*16,(first+i)/16*32,16,32)).All(b=>b),
                    $"{map.Name} uses the {count} cels of bank {map.NpcGfxIndex}, record {actor.GraphicIndex}.");
                if (count>1)
                    Check(Enumerable.Range(2,phases.Length-15).Any(start=>phases.Skip(start).Take(12).All(r=>r==rest)),
                        "Random-start character holds its neutral drawing between gestures.");
                if (!Rendered) continue;
                var times=count==1 ? new[]{0,30} : new[]{0,Array.FindIndex(phases,p=>p!=rest)};
                int previousTick=0;
                foreach(int tick in times)
                {
                    room.Frame(world.Feet,world.Facing,false,(tick-previousTick)*map.Ticks/60.0+.000001);
                    previousTick=tick;
                    using var scene=await TownFrame(world.GetViewport());
                    var origin=room.MapPoint(Vector2.Zero);
                    float tile=Mathf.Round(1/(room.MapPoint(Vector2.Right).X-origin.X));
                    var corner=((Vector2)cell+Vector2.Up-origin)*tile;
                    int matches=0,samples=0;
                    var cel=Region(tick);
                    for(int y=0;y<32;y++)
                    for(int x=0;x<16;x++)
                    {
                        var expected=native.GetPixel(cel.Position.X+x,cel.Position.Y+y);
                        if(expected.A<.9f) continue;
                        var point=(Vector2I)(corner+new Vector2(x+.5f,y+.5f)*tile/16).Floor();
                        var actual=scene.GetPixelv(point);
                        if(expected.R8==actual.R8 && expected.G8==actual.G8 && expected.B8==actual.B8) matches++;
                        samples++;
                    }
                    Check(samples>20 && matches>=samples*.95,$"{map.Name} tick {tick} draws its cel at the actor's feet ({matches}/{samples} opaque pixels).");
                    if(scene.SavePng(Path.Combine(_out,$"overhead-{id}-{tick:D3}.png"))!=Error.Ok)
                        throw new IOException("Could not save overhead resident capture.");
                }
            }
            await CheckOverheadScheduledWalk();
        }
        finally { _game.SetProcess(true); pack.Close(); }
    }

    async Task CheckOverheadScheduledWalk()
    {
        var party=_game.Journal.Party;
        double saved=party.Elapsed;
        try
        {
            party.Elapsed=0;
            const int slot=97;
            var map=WorldAtlas.Map(264);
            var actor=map.ActiveActors.Single(a=>a.Slot==1);
            var start=actor.At(slot);
            var end=actor.At(slot+1);
            int baseSeconds=Mathf.PosMod(slot-party.TimeSlot,288)*8;
            party.Elapsed=baseSeconds+6;
            Check(_game.GoTo(map.Id,start+Vector2I.Up,2),"Face the resident's scheduled walk in the Limping Rogue.");
            var world=_game.World!;
            var room=world.GetChildren().OfType<WorldInterior>().Single();
            world.SetArtwork(Artwork.Original);
            using var sheet=Rendered ? WorldAtlas.Texture("Original/textures/sprites2d/npc2d_p07.png",false).GetImage() : null;
            Image? contact=null;
            try
            {
                var times=new[]{6.5,7.5,8,8.5,9.5,10.5};
                var positions=new[]{0f,.25f,.5f,.75f,1f,1f};
                for(int i=0;i<times.Length;i++)
                {
                    party.Elapsed=baseSeconds+times[i];
                    var (feet,phase)=ResidentGait.Scheduled(actor,map,party.TimeSlot,party.Elapsed,true);
                    var expected=((Vector2)start).Lerp(end,positions[i]);
                    Check(feet.IsEqualApprox(expected) && (phase==0)==(positions[i]==0 || positions[i]==1) &&
                        (world.InteractionTarget()?.PopupSlot==actor.Slot)==(times[i]<8) &&
                        room.CanStand(start)==(times[i]>=8) && room.CanStand(end)==(times[i]<8),
                        $"At {times[i]:0.0}s the resident is {positions[i]:0.00} tiles into the step; collision and Talk follow the schedule.");
                    if(!Rendered) continue;
                    room.Frame(world.Feet,world.Facing,false,0);
                    using var scene=await TownFrame(world.GetViewport());
                    var origin=room.MapPoint(Vector2.Zero);
                    float tile=Mathf.Round(1/(room.MapPoint(Vector2.Right).X-origin.X));
                    var top=(feet+Vector2.Up-origin)*tile;
                    // This actor's first native cell starts at linear atlas slot 12.
                    int matches=0,samples=0;
                    for(int y=0;y<32;y++)
                    for(int x=0;x<16;x++)
                    {
                        var native=sheet!.GetPixel(12*16+x,y);
                        if(native.A<.9f) continue;
                        var at=(Vector2I)(top+new Vector2(x+.5f,y+.5f)*tile/16).Floor();
                        var actual=scene.GetPixelv(at);
                        if(native.R8==actual.R8 && native.G8==actual.G8 && native.B8==actual.B8) matches++;
                        samples++;
                    }
                    Check(matches>=samples*.95,$"Rendered NPC at {positions[i]:0.00} tiles matches the native art ({matches}/{samples} opaque pixels).");
                    var crop=new Rect2I((Vector2I)(((Vector2)end-origin+new Vector2(-.5f,-1.25f))*tile).Floor(),
                        new Vector2I((int)tile*3,(int)(tile*2.5f)));
                    contact??=Image.CreateEmpty(crop.Size.X*times.Length,crop.Size.Y,false,scene.GetFormat());
                    contact.BlitRect(scene,crop,new Vector2I(crop.Size.X*i,0));
                }
                if(contact!=null && contact.SavePng(Path.Combine(_out,"overhead-walk.png"))!=Error.Ok)
                    throw new IOException("Could not save overhead walk comparison.");
            }
            finally { contact?.Dispose(); }
        }
        finally { party.Elapsed=saved; }
    }
}
