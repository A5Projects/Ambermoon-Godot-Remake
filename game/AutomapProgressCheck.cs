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
        vitals[1]=q.Vitals.Current(1) with {Conditions=CombatCondition.None};
        q.Vitals.Restore(vitals);

        // Item #6: Ladders and dungeon stairs display the Exit symbol (never Teleport sparkles or Special).
        Check(g.GoTo(260,new(7,3),0),"Enter Old Cave Level 1 to verify ladder automap icons.");
        g.ExecuteCommand("explore");
        await Tap(Key.M);
        await Frames(2);
        var caveCanvas=g.FindChildren("AutomapCanvas","",true,false).OfType<AutomapCanvas>().Single(c=>c.IsVisibleInTree());
        Check(caveCanvas.MarkerAt(7,2)=="Exit" && caveCanvas.MarkerAt(26,2)=="Exit" && caveCanvas.MarkerAt(27,6)=="Exit",
            $"Old Cave Level 1 ladders use Exit icon instead of Teleport sparkles ({caveCanvas.MarkerAt(7,2)}, {caveCanvas.MarkerAt(26,2)}, {caveCanvas.MarkerAt(27,6)}).");
        await Tap(Key.Escape);
        Check(g.GoTo(281),"Enter Alchemist Tower 1 to verify tower stair automap icon.");
        g.ExecuteCommand("explore");
        await Tap(Key.M);
        await Frames(2);
        var towerCanvas=g.FindChildren("AutomapCanvas","",true,false).OfType<AutomapCanvas>().Single(c=>c.IsVisibleInTree());
        Check(towerCanvas.MarkerAt(3,4)=="Exit",$"Alchemist Tower 1 stairs use Exit icon ({towerCanvas.MarkerAt(3,4)}).");
        await Tap(Key.Escape);

        await CheckOverworldWorldMap();
    }

    async Task CheckOverworldWorldMap()
    {
        var g=_game;
        var q=g.Journal;

        // Decode check for both English and German Lyramion world map textures from worldmap.bin
        var texEn=WorldMapArt.Lyramion(false);
        var texDe=WorldMapArt.Lyramion(true);
        Check(texEn.GetWidth()==3090 && texEn.GetHeight()==2368 && texDe.GetWidth()==3090 && texDe.GetHeight()==2368,
            $"WorldMapArt loads EN ({texEn.GetWidth()}x{texEn.GetHeight()}) and DE ({texDe.GetWidth()}x{texDe.GetHeight()}) Lyramion maps from worldmap.bin.");

        // 1. Lyramion 2D overworld WITHOUT Map of Lyramion (160): M stays closed / fallback message
        q.RemovePartyItems(Expedition.WorldMapItemId,99);
        Check(g.GoTo(156,new(25,25),0),"Enter Lyramion 2D overworld without Map of Lyramion.");
        await Frames(2);
        Check(!g.HasOverworldWorldMap(),"HasOverworldWorldMap is false without item 160.");
        await Tap(Key.M);
        Check(g.Page=="","Pressing M on overworld without Map of Lyramion keeps the fallback notification without opening an overlay.");

        // 2. With Map of Lyramion (160) in Hero’s pack: M opens WorldMapCanvas (no AutomapCanvas / no "I'm here") and M closes it
        Check(q.Inventory.TryGiveItem(Expedition.WorldMapItemId,1,out _),"Give Map of Lyramion (160) to Hero.");
        Check(g.HasOverworldWorldMap(),"HasOverworldWorldMap is true on Lyramion overworld when Hero carries item 160.");
        await Tap(Key.M);
        await Frames(2);
        var wmCanvas=g.FindChildren("WorldMapCanvas","",true,false).OfType<WorldMapCanvas>().SingleOrDefault(c=>c.IsVisibleInTree());
        var localCanvas=g.FindChildren("AutomapCanvas","",true,false).OfType<AutomapCanvas>().FirstOrDefault(c=>c.IsVisibleInTree());
        Check(g.Page=="automap" && wmCanvas!=null && wmCanvas.MapTexture!=null && localCanvas==null,
            "Pressing M on Lyramion overworld opens the graphic-only WorldMapCanvas with no local automap pin.");

        // Verify mouse-wheel zoom increases zoom cleanly
        var center=wmCanvas!.GetGlobalRect().GetCenter();
        g.GetViewport().PushInput(new InputEventMouseButton { ButtonIndex=MouseButton.WheelUp, Pressed=true, Position=center, GlobalPosition=center },true);
        await Frames(2);
        Check(wmCanvas.Zoom>1.1f,$"Mouse-wheel zooms WorldMapCanvas cleanly ({wmCanvas.Zoom:0.00}x).");
        await Tap(Key.M);
        await Frames(2);
        Check(g.Page=="","Pressing M again closes the World Map viewer.");

        // 3. Companion carries Map of Lyramion (Hero does not): M still opens WorldMapCanvas
        if (!q.Party.Contains(8)) q.Party.Join(8);
        int heroSlot=Array.FindIndex(q.Inventory.Bag,s=>s.Id==Expedition.WorldMapItemId);
        q.Inventory.GiveTo(q.Vitals.InventoryFor(8),false,heroSlot);
        Check(!q.Inventory.HasItem(Expedition.WorldMapItemId) && q.MemberItemCount(8,Expedition.WorldMapItemId)==1 && g.HasOverworldWorldMap(),
            "World Map works party-wide when carried only by companion Egil.");
        await Tap(Key.M);
        await Frames(3);
        Check(g.Page=="automap" && g.FindChildren("WorldMapCanvas","",true,false).OfType<WorldMapCanvas>().Any(c=>c.IsVisibleInTree()),
            "Pressing M opens WorldMapCanvas when Map of Lyramion is carried by a companion.");
        await Capture(GameText.German ? "worldmap-lyramion-de" : "worldmap-lyramion-en");
        await Tap(Key.Escape);
        await Frames(2);
        Check(g.Page=="","Escape closes the World Map viewer.");

        // 4. 2D interior (Grandfather's house) and non-Lyramion surface (ForestMoon) do NOT open Lyramion map; 3D town opens local automap
        Check(g.GoTo(258),"Return to Grandfather's 2D house interior while carrying Map of Lyramion.");
        await Frames(2);
        Check(!g.HasOverworldWorldMap(),"2D interior does not trigger overworld World Map.");
        await Tap(Key.M);
        Check(g.Page=="","Pressing M in a 2D interior does not open the overworld World Map.");

        var forestSurface=WorldAtlas.Maps.First(p=>p.Surface && p.World=="ForestMoon");
        Check(g.GoTo(forestSurface.Id),"Visit Forest Moon surface while carrying Map of Lyramion.");
        await Frames(2);
        Check(!g.HasOverworldWorldMap(),"Non-Lyramion overworld does not open the Lyramion World Map.");
        await Tap(Key.M);
        Check(g.Page=="","Pressing M on Forest Moon surface does not open the Lyramion map.");

        Check(g.GoTo(263),"Visit 3D Spannenberg while carrying Map of Lyramion.");
        await Frames(2);
        await Tap(Key.M);
        await Frames(2);
        Check(g.Page=="automap" && g.FindChildren("AutomapCanvas","",true,false).OfType<AutomapCanvas>().Any(c=>c.IsVisibleInTree()) &&
            !g.FindChildren("WorldMapCanvas","",true,false).OfType<WorldMapCanvas>().Any(c=>c.IsVisibleInTree()),
            "3D towns still open the regular local AutomapCanvas even while carrying Map of Lyramion.");
        await Tap(Key.Escape);
        q.RemovePartyItems(Expedition.WorldMapItemId,99);
    }
}
