using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    private async Task CheckNpcGait()
    {
        foreach (int id in new[]{28,29,30,31})
        {
            using var sheet = GD.Load<Texture2D>($"res://art/town/people/object_{id}.png").GetImage();
            int w = sheet.GetWidth()/3, h = sheet.GetHeight();
            int[] soles = new int[6];
            for (int frame = 0; frame < 3; frame++)
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var pixel = sheet.GetPixel(frame*w+x,y);
                if (pixel.A > .9f) soles[frame*2+(x < w/2 ? 0 : 1)] = y;
                if (y >= h*.32 && (y >= h*.51 || Math.Abs(x-w*.5) > w*.1)) continue;
                var neutral = sheet.GetPixel(w+x,y);
                if (pixel.A != neutral.A || (pixel.A > 0 && pixel != neutral))
                    throw new InvalidDataException($"Costume {id} torso moves at {frame},{x},{y}");
            }
            Check(soles[0]==soles[2] && soles[5]==soles[3] && soles[1]<soles[3] && soles[4]<soles[2],
                $"Costume {id} keeps its head and chest aligned; opposite boots plant and lift.");
        }

        var path = Enumerable.Repeat(new[]{2,1},288).ToArray();
        path[287]=[1,1];
        var scheduled = new WorldActor{Path=path};
        var map = new WorldMap{Width=4,Height=2};
        var before=ResidentGait.Scheduled(scheduled,map,287,8*288-.001);
        var after=ResidentGait.Scheduled(scheduled,map,0,0);
        Check(before.Feet.DistanceTo(after.Feet)<.001f && after.Feet==new Vector2(.5f,0)
            && ResidentGait.Scheduled(scheduled,map,0,2)==(Vector2.Right,0f),
            "A scheduled actor crosses the interaction boundary smoothly at midnight and stands still afterwards.");

        _game.ToggleTown(); await Frames(2);
        var town = _game.Town!;
        _game.SetProcess(false);
        try
        {
            var actor = town.GetNode<Node3D>("Town/Citizen_1");
            var citizen = actor.GetChild<Sprite3D>(0);
            town.People.Elapsed = 6;
            var start = actor.Position;
            town.People.Elapsed = 8;
            var end = actor.Position;
            Check(Mathf.IsEqualApprox(start.DistanceTo(end),1),"Otram crosses one tile in this scheduled step.");
            foreach (var art in new[]{Artwork.Original,Artwork.Classic2x,Artwork.Redrawn})
            {
                town.SetArtwork(art);
                for (int i=0;i<=8;i++)
                {
                    town.People.Elapsed = 6 + i*.25;
                    int[] gait = [1,0,1,2];
                    if (citizen.Frame != gait[i%4] || !actor.Position.IsEqualApprox(start.Lerp(end,i/8f)))
                        throw new InvalidOperationException($"{art} breaks phase or registration at step {i}.");
                }
            }
            Check(citizen.Frame==1 && citizen.Billboard==BaseMaterial3D.BillboardModeEnum.FixedY,
                "All three art modes follow the same stride, then idle on the neutral cel.");
            if (Rendered)
            {
                var from = new Vector2(start.X+.5f,start.Z+.5f);
                var to = new Vector2(end.X+.5f,end.Z+.5f);
                var sideways=(to-from).Orthogonal();
                var offset=new[]{sideways,-sideways,to-from,from-to}.Select(d=>d*.95f).First(off=>
                    Enumerable.Range(0,9).All(i=>town.CanStand(from.Lerp(to,i/8f)+off)));
                var heading=Mathf.Atan2(-offset.X,offset.Y);
                foreach (var art in new[]{Artwork.Original,Artwork.Redrawn})
                {
                    town.SetArtwork(art);
                    int n=OS.GetCmdlineUserArgs().Contains("--film") ? 30 : 3;
                    for (int i=0;i<n;i++)
                    {
                        town.People.Elapsed= n==3 ? 6.25+.25*i : 5.85+i/12.0;
                        var feet=new Vector2(actor.Position.X+.5f,actor.Position.Z+.5f);
                        if (!town.RestorePose(feet+offset,heading,-.07f)) throw new InvalidOperationException("The following camera left the path.");
                        using var picture = await TownFrame(town.GetViewport());
                        if (picture.SavePng(Path.Combine(_out,$"walk-{art}-{i:D2}.png"))!=Error.Ok)
                            throw new IOException("Resident gait capture failed.");
                    }
                }
            }
        }
        finally { _game.SetProcess(true); }
        _game.ToggleTown(); await Frames(2);
        await CheckOverheadNpcGait();
    }
}
