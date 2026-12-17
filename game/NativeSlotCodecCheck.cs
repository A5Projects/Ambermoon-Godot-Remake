using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;

public partial class RouteCheck
{
    void CheckSparseNativeParty(string root)
    {
        string partyFile="Party_data.sav";
        string fixture=Path.Combine(root,"Save.11");
        Directory.CreateDirectory(fixture);
        // Use the unmodified upstream initial files for the bodies, stock and map.
        // Its reader accepts all six physical slots, including empty middle slots.
        using(var stream=new MemoryStream(Godot.FileAccess.GetFileAsBytes("res://art/save/original-save.bin")))
        using(var archive=new ZipArchive(stream))
            foreach(string name in NativeSave.Names)
                archive.GetEntry(name)!.ExtractToFile(Path.Combine(fixture,name));
        var data=File.ReadAllBytes(Path.Combine(fixture,partyFile));
        static void SetWord(byte[] bytes,int offset,int value)=>
            BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(offset),checked((ushort)value));
        int[] slots=[1,0,8,0,9,0];
        byte[] formation=[6,11,7,0,3,9];
        SetWord(data,42,3); SetWord(data,44,5);
        for(int i=0;i<6;i++) SetWord(data,46+2*i,slots[i]);
        formation.CopyTo(data,0x35e4);
        File.WriteAllBytes(Path.Combine(fixture,partyFile),data);
        var loaded=NativeSave.Import(fixture);
        Check(loaded.Party!.SequenceEqual(new[]{1,8,9}) && loaded.SelectedMember==9 &&
            loaded.Formation![1]==6 && loaded.Formation[8]==7 && loaded.Formation[9]==3,
            "A native party in physical slots 1, 3 and 5 loads with slot 5 selected and its own battle position.");
        var unedited=Path.Combine(root,"Save.12");
        NativeSave.Export(loaded,unedited);
        Check(NativeSave.Names.All(n=>File.ReadAllBytes(Path.Combine(fixture,n)).SequenceEqual(File.ReadAllBytes(Path.Combine(unedited,n)))),
            "Re-export preserves all six native party slots and all six battle positions byte for byte.");
        void CheckLayout(Checkpoint state,int nativeSlot,int[] expected,int selectedSlot,byte[] positions)
        {
            string dir=Path.Combine(root,$"Save.{nativeSlot:00}");
            NativeSave.Export(state,dir);
            byte[] binary=File.ReadAllBytes(Path.Combine(dir,partyFile));
            int WordAt(int offset)=>BinaryPrimitives.ReadUInt16BigEndian(binary.AsSpan(offset));
            var roundTrip=NativeSave.Import(dir);
            Check(WordAt(42)==expected.Count(id=>id!=0) && WordAt(44)==selectedSlot &&
                Enumerable.Range(0,6).Select(i=>WordAt(46+2*i)).SequenceEqual(expected) &&
                binary.AsSpan(0x35e4,6).SequenceEqual(positions) &&
                roundTrip.Party!.SequenceEqual(expected.Where(id=>id!=0)) && roundTrip.SelectedMember==expected[selectedSlot-1],
                $"Native slot {nativeSlot} preserves physical members, active slot, and formation after a party edit.");
        }
        CheckLayout(loaded with {Party=[1,9,11],SelectedMember=11,Formation=new(){{1,6},{9,3},{11,8}}},
            13,[1,11,0,0,9,0],2,[6,8,7,0,3,9]);
        CheckLayout(loaded with {Party=[9,8,1],SelectedMember=9,Formation=null},
            14,[9,0,8,0,1,0],1,[3,11,7,0,6,9]);
        var compacted=Path.Combine(root,"Save.15");
        Directory.CreateDirectory(compacted);
        foreach(string name in NativeSave.Names)
            File.Copy(Path.Combine(fixture,name),Path.Combine(compacted,name));
        int[] compactedSlots=[1,8,9,0,0,0];
        for(int i=0;i<6;i++) SetWord(data,46+2*i,compactedSlots[i]);
        data[0x35e5]=6;
        File.WriteAllBytes(Path.Combine(compacted,partyFile),data);
        void CheckCompacted(string input,int nativeSlot)
        {
            var recovery=NativeSave.Import(input);
            var expected=PartyRoster.BattlePositions([1,8,9],new(){{1,6},{9,7}});
            Check(_game.RestoreJourney(recovery) && _game.SelectedMemberId==1 &&
                _game.Journal.Party.BattlePositions().OrderBy(p=>p.Key).SequenceEqual(expected.OrderBy(p=>p.Key)),
                "A compacted native resave opens with the hero selected, both usable cells retained and the conflicting member repositioned.");
            CheckLayout(Checkpoint.Capture(_game),nativeSlot,compactedSlots,1,[6,(byte)expected[8],7,0,3,9]);
        }
        CheckCompacted(compacted,16);
        if(Environment.GetEnvironmentVariable("AMBERMOON_COMPACTED_PARTY_SLOT") is {Length:>0} reference)
            CheckCompacted(reference,17);
    }

    async Task CheckNativeSlotCodec()
    {
        var path=Path.Combine(_out,"native-"+Guid.NewGuid().ToString("N"));
        var baseline=Path.Combine(path,"Save.01");
        var changed=Path.Combine(path,"Save.02");
        Directory.CreateDirectory(path);
        NativeSave.Export(Checkpoint.Capture(_game),baseline);
        var first=NativeSave.Import(baseline);
        Check(first.Map==258 && first.HouseX==1 && first.HouseY==14 && first.Party!.SequenceEqual(new[]{1}),
            "The original bedroom, party, active member and grid coordinates survived native serialization.");
        var untouched=Path.Combine(path,"untouched");
        NativeSave.Export(first,untouched);
        Check(NativeSave.Names.All(n=>File.ReadAllBytes(Path.Combine(baseline,n)).SequenceEqual(File.ReadAllBytes(Path.Combine(untouched,n)))),
            "All five native files survive an unedited exchange byte for byte.");
        CheckSparseNativeParty(path);
        var pack=first.Inventory!;
        var items=pack.Bag.ToArray();
        items[0]=new(48,3,1,7,4);
        var purses=pack.Purses!.ToDictionary();
        purses[8]=new(221,17);
        var chests=pack.Chests.ToDictionary(); var chest=chests[1]; var contents=(InventorySlot[])chest.Slots.Clone();
        contents[0]=default; chests[1]=chest with {Gold=19,Slots=contents};
        var states=first.Vitals!.ToDictionary();
        var egil=states[8];
        states[8]=egil with { Hp=7, Conditions=CombatCondition.Poisoned,Development=egil.Development! with {Tp=17,Experience=888} };
        var edits=first.Events! with {EventBits=new(first.Events.EventBits){[(263-1)*64+4]=true},
            CharacterBits=new(first.Events.CharacterBits){[(263-1)*32+5]=true},
            Tiles=[new(259,9,16,0)]};
        var changes=first with {Map=263,Town=new(15.5f,28.5f,MathF.PI,0,500,false),
            Words=[0,1,22],Hello=true,Wine=true,StoneOpened=true,BedsideSeen=true,Variables=[119,8164],
            Inventory=pack with {Bag=items,Gold=51,Chests=chests,Purses=purses}, Events=edits,Vitals=states,
            Party=[8,1],SelectedMember=8,Formation=new(){{1,6},{8,1}},PartyClock=512,LastSleep=32,
            TravelPoints=[new(263,16,29)],Buffs=[600,0,0,0,0,0],BuffLevels=[2,0,0,0,0,0],
            Transport=first.Transport! with {ActiveItems=[132,137]},HeroAppearance=new("ILÉNA","Female",38)};
        NativeSave.Export(changes,changed);
        var back=NativeSave.Import(changed);
        Check(back.Map==263 && back.Town is {X:15.5f,Y:28.5f} && Math.Abs(back.Town.Heading-MathF.PI)<.001f &&
            back.Party!.SequenceEqual(changes.Party!) && back.SelectedMember==8 && back.Formation![1]==6,
            "Spannenberg, facing, reordered adventurers, active hero and combat formation round-trip.");
        Check(back.Wine && back.StoneOpened && back.BedsideSeen && back.Variables!.Contains(8164) && back.Words!.Contains(22) &&
            back.Events!.EventBits[(263-1)*64+4] && back.Events.CharacterBits[(263-1)*32+5] && back.Events.Tiles.Contains(new(259,9,16,0)),
            "Dictionary, native quest flags, actor visibility and cellar tile round-trip.");
        Check(back.Inventory!.Bag[0]==items[0] && back.Inventory.Purses![8]==new MemberPurse(221,17) &&
            back.Inventory.Chests[1].Slots[0].Empty && back.Inventory.Chests[1].Gold==19 && back.Inventory.Gold==51 &&
            back.Vitals![8].Hp==7 && back.Vitals[8].Conditions==CombatCondition.Poisoned && back.Vitals[8].Development!.Experience==888 &&
            back.Vitals[8].Development!.Tp==17,"Separate purses, item charges and recharge count, stocks, ailments and growth round-trip.");
        Check(back.PartyClock==512 && back.LastSleep==32 && back.Buffs![0]==600 && back.BuffLevels![0]==2 &&
            back.TravelPoints!.Contains(new(263,16,29)) && back.Transport!.ActiveItems.SequenceEqual(new[]{132,137}),
            "The five-minute clock, sleep, active magical light, goto point, compass and clock round-trip.");
        Check(_game.RestoreJourney(back),"The imported state is playable.");
        _game.SelectMember(1);
        Check(_game.Journal.FormatText("~LEAD~ KNOWS ~SEX2~ WAY.")=="Iléna knows her way." &&
            _game.Journal.FormatText("~SELF~ SPEAKS.")=="Egil speaks." &&
            new CombatBattle(_game.Journal,30,CombatDifficulty.Original,3).Units.Single(u=>!u.Enemy && u.Id==1).Name=="Iléna",
            "The original character's accented name and gender appear in dialogue and combat, with the selected speaker.");
        var redrawnImage=_game.Journal.MemberPortrait(1,true);
        var classicImage=_game.Journal.MemberPortrait(1,false);
        bool hasHd38=Godot.ResourceLoader.Exists("res://art/party/redrawn/portrait_038.png");
        Check(redrawnImage.EndsWith("portrait_038.png") && classicImage.EndsWith("portrait_038.png") &&
            !classicImage.Contains("/redrawn/",StringComparison.OrdinalIgnoreCase) &&
            (hasHd38 ? redrawnImage=="res://art/party/redrawn/portrait_038.png" : redrawnImage==classicImage) &&
            Godot.ResourceLoader.Exists(redrawnImage) && Godot.ResourceLoader.Exists(classicImage),
            "Both art modes resolve the imported female portrait cleanly (HD when present, classic otherwise).");
        Check(HeroCreation.MalePortraits.Length==9 && HeroCreation.FemalePortraits.Length==9 &&
            HeroCreation.DefaultPortraitForGender("Male")==2 && HeroCreation.DefaultPortraitForGender("Female")==31 &&
            HeroCreation.PortraitsForGender("Male").SequenceEqual(HeroCreation.MalePortraits) &&
            HeroCreation.PortraitsForGender("Female").SequenceEqual(HeroCreation.FemalePortraits) &&
            HeroCreation.MalePortraits.Concat(HeroCreation.FemalePortraits).All(p=>
                Godot.ResourceLoader.Exists(Companion.PortraitPath(p,false)) &&
                Godot.ResourceLoader.Exists(Companion.PortraitPath(p,true))),
            "All 18 selectable hero portraits (9 male, 9 female) resolve valid classic and redrawn paths.");
        Check(HeroCreation.ValidateHeroName("  Thalion  ",out var okName,out var okErr) && okName=="Thalion" && okErr=="" &&
            HeroCreation.ValidateHeroName("Wäiß-Bär",out var umlautName,out _) && umlautName=="Wäiß-Bär" &&
            HeroCreation.ValidateHeroName("Abcdefghijklmno",out var maxName,out _) && maxName.Length==HeroCreation.MaxHeroNameLength &&
            !HeroCreation.ValidateHeroName("   ",out _,out var emptyErr) && emptyErr=="Enter a hero name." &&
            !HeroCreation.ValidateHeroName("Hero~Bad",out _,out var badCharErr) && badCharErr=="Use letters, numbers, or standard punctuation." &&
            !HeroCreation.ValidateHeroName("Hero😀",out _,out var emojiErr) && emojiErr=="Use letters, numbers, or standard punctuation." &&
            !HeroCreation.ValidateHeroName("Abcdefghijklmnop",out _,out var longErr) && longErr=="Name may be at most 15 characters.",
            "Hero name validation enforces trimming, Party_char.amb-safe characters (including German umlauts and ß), and the 15-character limit.");
        string umlautSlot=Path.Combine(path,"umlaut-hero");
        var umlautHero=new HeroAppearance("Wäiß-Bär","Male",25);
        NativeSave.Export(first with { HeroAppearance=umlautHero },umlautSlot);
        var umlautBack=NativeSave.Import(umlautSlot);
        Check(umlautBack.HeroAppearance==umlautHero,
            "Custom hero appearance with German umlauts and ß (Male, portrait 25) round-trips identically through Party_char.amb.");
        await Tap(Godot.Key.Escape);
        await PressControl("TabCharacter");
        var texts=_game.FindChildren("*","Label",true,false).OfType<Godot.Label>().Where(l=>l.IsVisibleInTree()).Select(l=>l.Text).ToArray();
        Check(texts.Contains("Iléna") && texts.Any(t=>t.Contains("Female")),"Opening the character sheet shows the imported identity.");
        await Capture("custom-native-hero");
        await Tap(Godot.Key.Escape); await Tap(Godot.Key.Escape);
        bool refused=false;
        try { NativeSave.Export(changes,changed); } catch(IOException) { refused=true; }
        Check(refused,"An occupied slot is never replaced.");
        var bad=Path.Combine(path,"incomplete");
        try { NativeSave.Export(changes,bad,_=>throw new IOException("Simulate failure writing last file.")); } catch(IOException) { }
        Check(!Directory.Exists(bad),"Failure writing the final file leaves the slot unpublished.");
        // Optional reference-written slots are opened read-only. Exports stay
        // inside this playtest's scratch directory.
        int fixtureNumber=0;
        foreach(var fixture in (Environment.GetEnvironmentVariable("AMBERMOON_NATIVE_TEST_SLOTS")??"")
            .Split(Path.PathSeparator,StringSplitOptions.RemoveEmptyEntries))
        {
            string copy=Path.Combine(path,"reference-"+(++fixtureNumber));
            var imported=NativeSave.Import(fixture);
            Check(_game.RestoreJourney(imported),$"The reference-written slot on map {imported.Map} loads in Godot.");
            NativeSave.Export(Checkpoint.Capture(_game),copy);
            foreach(var name in NativeSave.Names)
                Check(File.ReadAllBytes(Path.Combine(fixture,name)).SequenceEqual(File.ReadAllBytes(Path.Combine(copy,name))),
                    $"Reference map {imported.Map} round-trips {name} through live gameplay.");
        }
        await Frames(1);
    }
}
