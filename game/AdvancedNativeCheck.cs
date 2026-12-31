using System.Collections.Generic;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    Task CheckAdvancedNative()
    {
        Check(CampaignEdition.Advanced,"Checking the Advanced campaign.");
        CheckAdvancedWorld();
        var start=NativeSave.InitialCheckpoint();
        Check(start.Map==258 && start.HouseX==1 && start.HouseY==14 && start.Vitals!.ContainsKey(16) &&
            PartyRoster.Get(16).Name=="KASIMIR" && Items.Get(529).Name=="LEONARIA'S JOURNAL",
            "The shipped Advanced initial party, map and expanded item table load together.");
        var root=Directory.CreateDirectory(Path.Combine(_out,"advanced-"+Guid.NewGuid().ToString("N"))).FullName;
        // HAUS - KELLER. Native (12,14) loses the offset beside the obstacle.
        var center=new Vector2(11.5f,13.5f);
        var cellar=start with {Map=276,World=new(276,center.X,center.Y,0,0)};
        Check(_game.RestoreJourney(cellar),"The partially obstructed cellar tile loads.");
        var landing=_game.World!.Feet;
        Check(landing!=center && landing.Floor()==center.Floor() && _game.World.CanSaveHere &&
            _game.RestoreJourney(cellar) && _game.World.Feet==landing,
            "The cellar resumes consistently on open ground within the saved tile.");
        var exact=new Vector2(11.668432f,13.978253f);
        Check(_game.RestoreJourney(cellar with {World=new(276,exact.X,exact.Y,0,0)}) &&
            _game.World.Feet==exact,"A precise cellar position is preserved.");
        Check(Checkpoint.ResolveFeet(center,p=>p.Floor()!=center.Floor())==center &&
            Checkpoint.ResolveFeet(center,_=>true)==center,
            "Neither a fully blocked tile nor a clear center causes a move to another tile.");
        var dungeon=WorldAtlas.Map(276);
        int wall=Enumerable.Range(0,dungeon.Width*dungeon.Height).First(i=>dungeon.Kind[i]==3);
        var blocked=new WorldVisit(276,wall%dungeon.Width+.5f,wall/dungeon.Width+.5f,0,0);
        Check(!_game.RestoreJourney(cellar with {World=blocked}) && _game.World.Feet==exact,
            "A solid tile rejects the load and leaves the current position intact.");
        var bag=(InventorySlot[])start.Inventory!.Bag.Clone();
        int slot=Array.FindIndex(bag,i=>i.Empty);
        bag[slot]=new(529,1,0,0);
        const int map=456;
        var place=WorldAtlas.Map(map);
        Check(place.Name.Contains("CARPENTER",StringComparison.OrdinalIgnoreCase),"Advanced-only Carpenter house loads.");
        var edited=start with {Map=map,World=new(map,2.5f,3.5f,0,0,false),Party=[1,16],Formation=null,
            SelectedMember=16,Inventory=start.Inventory with {Bag=bag}};
        var published=NativeSaveSlots.Export(edited,root);
        var loaded=NativeSave.Import(published.Directory);
        Check(NativeSave.IsAdvancedSlot(published.Directory) && loaded.Map==map && loaded.SelectedMember==16 &&
            loaded.Party!.SequenceEqual(new[]{1,16}) && loaded.Inventory!.Bag[slot].Id==529,
            "The native slot retains the Advanced-only map, companion and journal item.");
        Check(_game.RestoreJourney(loaded) && _game.MapId==map && _game.SelectedMemberId==16 &&
            _game.Journal.Inventory.Bag[slot].Id==529,"The new slot resumes in the Carpenter house with Kasimir selected.");
        Check(NativeSaveSlots.HasAllNativeFiles(published.Directory) &&
            NativeSaveSlots.FindFile(published.Directory, "party_char.amb") != null &&
            NativeSaveSlots.FindFile(published.Directory, "PARTY_DATA.SAV") != null &&
            NativeSaveSlots.FindFile(published.Directory, "godot-journey.json") != null,
            "Case-insensitive NativeSaveSlots file lookups locate all Advanced slot files cleanly.");
        var rebuilt=CampaignEdition.ReadOriginal(()=>{
            var initial=NativeSave.InitialCheckpoint();
            const int before=368;
            int oldDoor=(440-1)*64+4;
            int localEvent=(before-1)*64+2;
            var old=initial with {Map=before,World=new(before,30.5f,17.5f,0,0,false),
                Events=initial.Events! with {EventBits=new(){{oldDoor,true},{localEvent,true}}},
                TravelPoints=[new(339,26,30)],AutomapMarks=new(){{before,new byte[85]}}};
            old.AutomapMarks[before][0]=255;
            string original=Path.Combine(root,"map368");
            NativeSave.Export(old,original);
            return NativeSave.Import(original);
        });
        var relocated=NativeSave.UpgradeClassic(rebuilt);
        Check(relocated.Map==368 && relocated.World is {X:25.5f,Y:18.5f} &&
            relocated.TravelPoints!.Contains(new VisitedPoint(339,26,30)) &&
            !relocated.AutomapMarks!.ContainsKey(368) && relocated.Events!.EventBits.GetValueOrDefault((440-1)*64+1) &&
            _game.RestoreJourney(relocated),"The rebuilt dungeon resumes at its Advanced stair. Renumbered door and landmark progress survive.");
        var fixture=OS.GetCmdlineUserArgs().FirstOrDefault(arg=>arg.StartsWith("--native-slot="))?[14..];
        if(fixture!=null)
        {
            var slots=File.Exists(Path.Combine(fixture,NativeSave.Names[0])) ? new[]{fixture} :
                Directory.GetDirectories(fixture,"Save.*").Where(d=>File.Exists(Path.Combine(d,NativeSave.Names[0]))).Order().ToArray();
            Check(slots.Length!=0,"Found reference-made slots.");
            foreach(var input in slots)
            {
                bool sourceAdvanced=NativeSave.IsAdvancedSlot(input);
                Checkpoint state;
                if(sourceAdvanced) state=NativeSave.Import(input);
                else
                {
                    var source=CampaignEdition.ReadOriginal(()=>NativeSave.Import(input));
                    state=NativeSave.UpgradeClassic(source);
                    Check(state.Party!.SequenceEqual(source.Party!) && state.Inventory!.Gold==source.Inventory!.Gold &&
                        state.Inventory.Bag.SequenceEqual(source.Inventory.Bag) && state.Inventory.Worn.SequenceEqual(source.Inventory.Worn) &&
                        state.Vitals!.ContainsKey(16) && state.Inventory.Chests.ContainsKey(280) &&
                        state.Map==source.Map && state.HeroAppearance==source.HeroAppearance,
                        "Original party, location, purse and equipment migrate alongside the Advanced additions.");
                }
                string output=Path.Combine(root,"reference-"+Path.GetFileName(input));
                NativeSave.Export(state,output);
                var read=NativeSave.Import(output);
                Check(NativeSave.IsAdvancedSlot(output) && read.Map==state.Map &&
                    state.Party!.SequenceEqual(read.Party!) && read.Inventory!.Gold==state.Inventory!.Gold &&
                    read.HeroAppearance==state.HeroAppearance,
                    $"{Path.GetFileName(input)} reloads on map {state.Map} with its party and native hero.");
                Check(_game.RestoreJourney(state) && _game.MapId==state.Map &&
                    _game.SelectedMemberId==state.SelectedMember,
                    $"{Path.GetFileName(input)} restores through the playable load path.");
                var captured=Checkpoint.Capture(_game);
                string resumed=output+"-played";
                NativeSave.Export(captured,resumed);
                Check(NativeSave.Import(resumed).Party!.SequenceEqual(state.Party!),
                    "The resumed game saves to a native slot.");
                if(!sourceAdvanced) continue;
                foreach (string file in NativeSave.Names)
                {
                    byte[] before=File.ReadAllBytes(Path.Combine(input,file)),after=File.ReadAllBytes(Path.Combine(output,file));
                    int[] diffs=Enumerable.Range(0,Math.Min(before.Length,after.Length)).Where(i=>before[i]!=after[i]).ToArray();
                    if(before.Length!=after.Length || diffs.Length!=0)
                        throw new InvalidDataException($"{Path.GetFileName(input)}/{file}: {before.Length} -> {after.Length} bytes, differing offsets {string.Join(", ",diffs.Take(12).Select(i=>i.ToString("X")))} ({diffs.Length} differing bytes).");
                }
            }
        }
        GD.Print($"Advanced native reference slot: {published.Directory}");
        return Task.CompletedTask;
    }
}
