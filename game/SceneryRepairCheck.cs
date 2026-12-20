using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckVisualFixes()
    {
        Check(Rendered,"The scenery check samples rendered frames");
        if (!_game.RestoredArtwork) await Tap(Key.B);
        House.RestorePose(new(11,15),0);
        using (var room = await TownFrame(House.GetViewport()))
            room.SavePng(Path.Combine(_out,"house-furniture.png"));
        using (var atlas = GD.Load<Texture2D>("res://art/house/redrawn_tiles.png").GetImage())
        {
            Color Pixel(int slot,int x,int y)=>atlas.GetPixel(slot%16*32+x,slot/16*32+y);
            Check(Pixel(129,8,12).A==0 && Pixel(129,8,14).A==1 && Pixel(130,22,23).A is >.20f and <.35f,
                "The bookcase has an exposed upper edge, solid moulding and a translucent right-hand shadow");
            Check(Pixel(104,24,23).A==0 && Pixel(104,23,23).A is >.20f and <.35f,
                "The fireplace casts a translucent contact shadow at its right jamb");
        }
        SetLightingHour(12); // Sample daylight town pixels rather than the 22:30 opening clock.
        _game.ToggleTown(); await Frames(2);
        var town=_game.Town!;
        _game.UpdateWorldLight();
        _game.SetProcess(false);
        try
        {
            var tavernDoor=GD.Load<Texture2D>("res://art/town/redrawn/wall_04.png");
            using (var panel=tavernDoor.GetImage())
            {
                for(int y=62;y<160;y++)
                {
                    var right=panel.GetPixel(162,y);
                    if (right.R<=right.B) throw new InvalidOperationException($"Exposed masonry at door jamb row {y}");
                }
            }
            Check(town.RestorePose(new(15.47f,26.83f),0,0),"Face the doorway of the Limping Rogue");
            using (var street=await TownFrame(town.GetViewport()))
                street.SavePng(Path.Combine(_out,"tavern-door.png"));

            var time=town.People.Elapsed;
            for(int tick=0;tick<144;tick++)
            for(int quarter=0;quarter<4;quarter++)
            {
                town.People.Elapsed=tick*8+6+quarter*.5;
                foreach(var person in town.People.Residents)
                    if (!town.CanStand(person.Feet))
                        throw new InvalidOperationException($"{person.Name} intersects solid scenery at {person.Feet}, tick {tick}");
            }
            Check(true,"Resident routes clear solid scenery through every leg of the daily schedule");
            town.People.Elapsed=0;
            Check(town.RestorePose(new(15.5f,28.30f),0,0),"Face the bearded townsperson between the gate posts");
            using(var gate=await TownFrame(town.GetViewport()))
                gate.SavePng(Path.Combine(_out,"gate-resident.png"));

            // Recreate a tie at the same map anchor. Only the exposed portions
            // of the post should be visible behind the man, even as the view turns.
            var actor=town.FindChild("Citizen_7",true,false) as Node3D;
            var resident=actor!.GetChild<Sprite3D>(0);
            var props=town.FindChild("ScenerySprites",true,false);
            var anchor=new Vector3(14+255f/512,0,28-255f/512);
            var post=props.FindChildren("*","Sprite3D",true,false).OfType<Sprite3D>().Single(s=>
                s.Texture.ResourcePath.EndsWith("object_17.png") &&
                new Vector2(s.Position.X-anchor.X,s.Position.Z-anchor.Z).Length()<.01f);
            actor.Position=new(14,0,27);
            foreach(float yaw in new[]{-.065f,0f,.065f})
            {
                Check(town.RestorePose(new(14.5f,28.53f),yaw,0),"Sight the shared post and resident anchor");
                var view=town.GetViewport();
                using var both=await TownFrame(view);
                if (yaw==0) both.SavePng(Path.Combine(_out,"resident-at-post.png"));
                post.Hide();
                using var man=await TownFrame(view);
                resident.Hide();
                using var clear=await TownFrame(view);
                post.Show();
                using var stone=await TownFrame(view);
                resident.Show();
                byte[] a=both.GetData(),b=man.GetData(),c=clear.GetData(),d=stone.GetData();
                static int Delta(byte[] left,byte[] right,int i)=>
                    Math.Abs(left[i]-right[i])+Math.Abs(left[i+1]-right[i+1])+Math.Abs(left[i+2]-right[i+2]);
                int overlap=0,leaks=0;
                for(int i=0;i<a.Length;i+=3)
                {
                    if (Delta(b,c,i)<75 || Delta(d,c,i)<75 || Delta(b,d,i)<75) continue;
                    overlap++;
                    if (Delta(a,b,i)>25) leaks++;
                }
                Check(overlap>100 && leaks<overlap/50,$"The resident covers the post across {overlap} overlapping pixels ({leaks} leaks at yaw {yaw})");
            }
            town.People.Elapsed=time;
        }
        finally { _game.SetProcess(true); }
    }
}
