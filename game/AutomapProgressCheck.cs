using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckAutomapProgress()
    {
        var root=Path.Combine(_out,"walk-"+Guid.NewGuid().ToString("N"));
        var g=_game;
        var q=g.Journal;
        string? fixture=System.Environment.GetEnvironmentVariable("AMBERMOON_AUTOMAP_FIXTURE");
        if(string.IsNullOrEmpty(fixture))
        {
            byte[] Tile(int id,Vector2I cell)
            {
                var map=WorldAtlas.Map(id);
                var bits=new byte[(map.Width*map.Height+7)/8];
                int idx=map.Index(cell);
                bits[idx/8]=(byte)(1<<(idx%8));
                return bits;
            }
            fixture=Path.Combine(root,"fixture");
            NativeSave.Export(Checkpoint.Capture(g) with {Map=263,Town=new(15.5f,28.5f,Mathf.Pi/2,0,0,false),
                AutomapMarks=new(){[263]=Tile(263,new(1,1)),[259]=Tile(259,new(2,2))}},fixture);
        }
        var before=NativeSave.Import(fixture);
        Check(g.RestoreJourney(before) && g.InTown,"Load the previously explored Spannenberg slot.");
        var unmoved=Path.Combine(root,"unmoved");
        NativeSave.Export(Checkpoint.Capture(g),unmoved);
        Check(File.ReadAllBytes(Path.Combine(fixture,"Automap.amb")).SequenceEqual(File.ReadAllBytes(Path.Combine(unmoved,"Automap.amb"))),
            "Loading without movement preserves the imported automap byte for byte.");
        Input.ActionPress("move_up");
        try { await Until(()=>(Vector2I)g.Town!.Feet.Floor()==new Vector2I(16,28),"Walk one tile east"); }
        finally { Input.ActionRelease("move_up"); }
        await Frames(2);
        bool Seen(int id,int x,int y)
        {
            if(!q.Automap.Capture().TryGetValue(id,out var bits)) return false;
            int i=WorldAtlas.Map(id).Index(new(x,y));
            return (bits[i/8]&(1<<(i%8)))!=0;
        }
        Check(Seen(263,16,28) && Seen(263,14,28) && !Seen(263,16,30),"The open street reveals two squares ahead. Its south wall occludes the square beyond.");
        Checkpoint.Save(g); q.Automap.Restore(null);
        await Tap(Key.F9);
        Check(Seen(263,16,28),"New map discovery survives an ordinary Godot save and load.");
        var exported=NativeSaveSlots.Export(Checkpoint.Capture(g),root);
        Check(File.Exists(Path.Combine(exported.Directory,"Automap.amb")),"Wrote the merged native automap.");
        GD.Print("Native map to verify: "+root);
        var previous=q.Automap.Capture().GetValueOrDefault(259)??[];
        Check(g.GoTo(259,new(4,13),0) && previous.SequenceEqual(q.Automap.Capture().GetValueOrDefault(259)??[]),
            "Entering the unlit cellar preserves its imported exploration.");
        q.ActivateBuff(0,1,30);
        Check(g.GoTo(259,new(4,13),0) && Seen(259,4,13),"The same cellar arrival reveals tiles with an active light.");
        q.Automap.Restore(null);
        var vitals=q.Vitals.Capture();
        vitals[1]=q.Vitals.Current(1) with {Conditions=CombatCondition.Blind};
        q.Vitals.Restore(vitals);
        Check(g.GoTo(263) && !q.Automap.Capture().ContainsKey(263),"A blind party leader cannot reveal the outdoor map.");
    }
}
