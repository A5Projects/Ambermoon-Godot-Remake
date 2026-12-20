using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    T ExchangeControl<T>(string name) where T:Control =>
        _game.FindChildren(name,"",true,false).OfType<T>().Single(c=>c.IsVisibleInTree());

    async Task PressControl(string name)
    {
        var b=ExchangeControl<BaseButton>(name);
        Check(!b.Disabled,name+" is enabled");
        var at=b.GetGlobalRect().GetCenter();
        foreach (bool down in new[]{true,false})
            GetViewport().PushInput(new InputEventMouseButton{Position=at,GlobalPosition=at,Pressed=down,ButtonIndex=MouseButton.Left},true);
        await Frames(2);
    }

    async Task CheckSaveExchange()
    {
        var g=_game;
        if (OS.GetCmdlineUserArgs().Contains("--check-resumed-slots"))
        {
            var existing=NativeSaveSlots.List(PortableSaves.Folder);
            var previous=PortableSaves.Latest()!;
            var latestByTimestamp=existing.OrderByDescending(s=>File.GetLastWriteTimeUtc(Path.Combine(s.Directory,NativeSave.Names[0]))).First();
            Check(previous.Number!=latestByTimestamp.Number,"A fresh process finds the explicitly selected older slot from the native indexes.");
            await Tap(Key.F9);
            g.Journal.Party.Elapsed+=40;
            var clock=g.Journal.Party.Elapsed;
            GetViewport().PushInput(new InputEventKey{Keycode=Key.S,CtrlPressed=true,Pressed=true},true);
            await Frames(2);
            Check(NativeSaveSlots.List(PortableSaves.Folder).Length==existing.Length &&
                Math.Abs(NativeSaveSlots.Import(previous.Directory).PartyClock-clock)<1,"After restart, F9 and Ctrl+S continue and update that same local slot.");
            return;
        }
        var root=Path.Combine(_out,"exchange-"+Guid.NewGuid().ToString("N"));
        string? fixture=OS.GetCmdlineUserArgs().FirstOrDefault(s=>s.StartsWith("--native-slot="))?[14..];
        async Task Open(string folder)
        {
            await Tap(Key.Escape); await PressControl("NativeSaves");
            var field=ExchangeControl<LineEdit>("ExchangeFolder");
            field.Text=folder;
            field.EmitSignal(LineEdit.SignalName.TextSubmitted,folder);
            await Frames(2);
        }
        if(fixture!=null)
        {
            await Open(fixture);
            bool converting=CampaignEdition.Advanced && !NativeSave.IsAdvancedSlot(fixture);
            if (converting)
                Check(ExchangeControl<Button>("ReplaceSlot").Disabled && !NativeSaveSlots.CanWriteEdition(Path.GetDirectoryName(fixture)!),
                    "The Classic source folder is available for loading only.");
            await PressControl("ImportSlot");
            Check(g.Page=="","An external native slot loads into exploration.");
            var fromBase=converting ? CampaignEdition.ReadOriginal(()=>NativeSave.Import(fixture)) : NativeSave.Import(fixture);
            Check(g.MapId==fromBase.Map && g.Journal.Inventory.Capture().Gold==fromBase.Inventory!.Gold &&
                g.Journal.Party.Describe(1).Name==fromBase.HeroAppearance!.Name &&
                (fromBase.Transport?.ActiveItems??[]).All(id=>g.Journal.Travel.IsActive(id)),
                "The imported map, hero, purse and activated instruments match the native files.");
            if(fromBase.Inventory!.Gold==56 && fromBase.Variables!.Contains(3714))
                Check(g.Journal.Variable(3714) && g.Journal.Party.TimeSlot==8*12+3,
                    "A subsequent base-game save takes precedence over the old Godot journal.");
            Checkpoint.Save(g); await Tap(Key.F9);
            Check(g.NativeFiles?.Count==5,"The local checkpoint retains native records through F9.");
        }
        await Open(root);
        Check(ExchangeControl<Button>("ImportSlot").Disabled,"An empty folder offers no journey to import.");
        if (Rendered)
        {
            await PressControl("ChooseSaveFolder");
            var picker=g.FindChildren("*","FileDialog",true,false).OfType<FileDialog>().Single(w=>w.Visible);
            Check(picker.FileMode==FileDialog.FileModeEnum.OpenDir,"Browse opens the filesystem directory chooser.");
            picker.Hide(); picker.EmitSignal(FileDialog.SignalName.Canceled); await Frames(2);
        }
        await PressControl("ExportSlot");
        var first=NativeSaveSlots.List(root).Single();
        Check(first.Number==1 && File.Exists(Path.Combine(first.Directory,"Automap.amb")),"Export creates a complete native save in slot 01.");
        await Capture("save-exchange");
        await PressControl("ExportSlot");
        Check(NativeSaveSlots.List(root).Length==2 && File.Exists(Path.Combine(first.Directory,"Godot-journey.json")),
            "A second export takes another slot and keeps the first journey.");
        var list=ExchangeControl<ItemList>("ExchangeSlots"); list.Select(0);
        await PressControl("ImportSlot");
        Check(g.Page=="","Importing the port’s own export resumes play.");
        var source=File.ReadAllBytes(Path.Combine(first.Directory,NativeSave.Names[0]));
        var before=NativeSaveSlots.List(PortableSaves.Folder).Length;
        g.Journal.Party.Elapsed+=16;
        GetViewport().PushInput(new InputEventKey{Keycode=Key.S,CtrlPressed=true,Pressed=true},true);
        GetViewport().PushInput(new InputEventKey{Keycode=Key.S,CtrlPressed=true,Pressed=false},true);
        await Frames(2);
        var local=g.QuickLoadSlot()!;
        Check(PortableSaves.IsLocal(Path.GetDirectoryName(local.Directory)!) &&
            NativeSaveSlots.List(PortableSaves.Folder).Length==before+1 &&
            File.ReadAllBytes(Path.Combine(first.Directory,NativeSave.Names[0])).SequenceEqual(source),
            "Quick save after an external load creates a new local native slot without touching the source.");
        double savedClock=g.Journal.Party.Elapsed;
        await Tap(Key.Escape); await PressControl("ActionSave"); await PressControl("ReplaceSlot");
        Check(ExchangeControl<Control>("ConfirmReplace").IsVisibleInTree(),"Replace confirmation opens as a Dusk Stone modal.");
        await Tap(Key.Escape);
        Check(g.Page=="save-exchange" && !g.FindChildren("ConfirmReplace","",true,false).OfType<Control>().Any(c=>c.IsVisibleInTree()),
            "Escape dismisses the replace confirmation modal without leaving the save browser.");
        await PressControl("ReplaceSlot");
        Check(ExchangeControl<Control>("ConfirmReplace").IsVisibleInTree(),"Replace confirmation reopens cleanly.");
        string note=Path.Combine(local.Directory,"note.txt");
        File.WriteAllText(note,"Keep this slot annotation");
        g.Journal.Party.Elapsed+=24;
        await PressControl("ConfirmReplaceOk");
        var changed=NativeSaveSlots.Import(local.Directory);
        Check(changed.PartyClock>savedClock && File.ReadAllText(note)=="Keep this slot annotation" &&
            NativeSaveSlots.List(PortableSaves.Folder).Length==before+1,
            "An explicitly confirmed replacement updates the selected native slot and preserves additional files.");
        var durable=File.ReadAllBytes(Path.Combine(local.Directory,NativeSave.Names[0]));
        try { NativeSaveSlots.Replace(changed with {NativeFiles=new()},local); }
        catch(InvalidDataException) { }
        Check(File.ReadAllBytes(Path.Combine(local.Directory,NativeSave.Names[0])).SequenceEqual(durable),
            "A failed native encode leaves the prior slot readable.");
        Directory.Move(local.Directory,Path.Combine(PortableSaves.Folder,$".godot-previous-{local.Number:00}"));
        Check(NativeSaveSlots.List(PortableSaves.Folder).Any(slot=>slot.Number==local.Number) &&
            File.ReadAllText(note)=="Keep this slot annotation","Interrupted replacement recovers the previous complete slot.");
        await Tap(Key.Escape); await Tap(Key.Escape);
        g.Journal.Party.Elapsed+=48;
        await Tap(Key.F9);
        Check(Math.Abs(g.Journal.Party.Elapsed-changed.PartyClock)<1,"F9 resumes the replaced local slot.");
        g.OpenCombat(new CombatBattle(g.Journal,30,g.CurrentDifficulty,19),_=>{});
        await Tap(Key.Escape); await PressControl("NativeSaves");
        Check(ExchangeControl<Button>("ExportSlot").Disabled && !ExchangeControl<Button>("ImportSlot").Disabled,
            "Battle settings can load a native journey without exporting a half-finished round.");
        await Tap(Key.Escape);
        Check(g.Page=="options" && g.CombatActive,"Back returns to battle settings.");
        await PressControl("NativeSaves"); await PressControl("ImportSlot");
        Check(!g.CombatActive && g.Page=="","Import from combat cancels the battle and resumes the saved journey.");
        var extendedDir=Directory.CreateDirectory(Path.Combine(root,"extended")).FullName;
        var legacy=new byte[392];
        for(int i=0;i<10;i++) legacy[2+i*39]=(byte)'A';
        File.WriteAllBytes(Path.Combine(extendedDir,"Saves"),legacy);
        File.WriteAllText(Path.Combine(extendedDir,"Saves.cfg"),"""{"Names":["Existing extended slot"],"ContinueSavegameSlot":4,"AnotherSetting":7}""");
        var extra=NativeSaveSlots.Export(Checkpoint.Capture(g),extendedDir);
        using var config=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Path.Combine(extendedDir,"Saves.cfg")));
        var metadata=config.RootElement;
        Check(extra.Number==12 && metadata.GetProperty("Names")[1].GetString()==extra.Name &&
            metadata.GetProperty("Names")[0].GetString()=="Existing extended slot" && metadata.GetProperty("ContinueSavegameSlot").GetInt32()==4 &&
            metadata.GetProperty("AnotherSetting").GetInt32()==7 && File.ReadAllBytes(Path.Combine(extendedDir,"Saves")).SequenceEqual(legacy),
            "When the base slots are full, export registers a free extended slot and preserves other names and settings.");
        var baseFolder=Directory.CreateDirectory(Path.Combine(root,"installation","Saves")).FullName;
        string prefix=CampaignEdition.Advanced ? "advanced_" : "";
        var german=Directory.CreateDirectory(Path.Combine(baseFolder,prefix+"german")).FullName;
        Directory.CreateDirectory(Path.Combine(baseFolder,prefix+"english"));
        var localized=NativeSaveSlots.Export(Checkpoint.Capture(g),german);
        var localizedIndex=new byte[392];
        localizedIndex[2]=0x8e; localizedIndex[3]=(byte)'r'; localizedIndex[4]=(byte)'a';
        File.WriteAllBytes(Path.Combine(german,"Saves"),localizedIndex);
        File.WriteAllText(Path.Combine(german,"Saves.cfg"),"""{"BaseNames":["Old name"],"LastSavesSync":"2001-01-01T00:00:00Z"}""");
        Check(NativeSaveSlots.Folder(Path.GetDirectoryName(baseFolder)!)==german &&
            NativeSaveSlots.Folder(localized.Directory)==german && NativeSaveSlots.List(german).Single().Name=="Ära",
            "The installation and individual slot both resolve to the populated German folder with its current native title.");
        File.WriteAllText(Path.Combine(_out,"native-export.txt"),first.Directory);
        var savedSlot=g.QuickLoadSlot()!;
        Check(savedSlot.Number==NativeSaveSlots.QuicksaveSlot,"Quick save uses the dedicated Quicksave slot (Save.29) instead of overwriting manual slots.");
        var newer=NativeSaveSlots.Export(Checkpoint.Capture(g),PortableSaves.Folder);
        Check(newer.Number==1,"Manual save allocates Save.01 cleanly alongside Quicksave.");
        g.RememberLocalSlot(newer);
        Check(PortableSaves.Latest()?.Number==newer.Number &&
            File.ReadAllBytes(Path.Combine(PortableSaves.Folder,"Saves"))[1]==newer.Number,
            "Selecting a manual slot records it in both native save indexes.");

        // Verify Autosave preference persistence (default 10 min, Off/10/20/30).
        string autoCfg=Path.Combine(_out,"autosave-prefs-"+Guid.NewGuid().ToString("N")+".cfg");
        var freshPrefs=new ExplorerPreferences(autoCfg);
        Check(freshPrefs.AutosaveMinutes==10,"Autosave interval defaults to 10 minutes.");
        freshPrefs.AutosaveMinutes=20;
        Check(freshPrefs.Save()==Error.Ok && new ExplorerPreferences(autoCfg).AutosaveMinutes==20,
            "Autosave interval persists cleanly across reloads.");

        // Verify Autosave defers while busy (menus) and triggers cleanly upon safe exploration.
        Check(NativeSaveSlots.FindSlot(PortableSaves.Folder,NativeSaveSlots.AutosaveSlot)==null,"No autosave exists before the timer elapses.");
        await Tap(Key.Escape);
        Check(g.Page=="explore-menu" && !g.TickAutosave(605) &&
            NativeSaveSlots.FindSlot(PortableSaves.Folder,NativeSaveSlots.AutosaveSlot)==null,
            "Autosave defers while a menu is open instead of saving mid-UI.");
        await Tap(Key.Escape);
        Check(g.Page=="" && NativeSaveSlots.FindSlot(PortableSaves.Folder,NativeSaveSlots.AutosaveSlot)!=null,
            "Deferred autosave runs automatically on the first frame once safe exploration resumes.");
        var autoSlot=NativeSaveSlots.FindSlot(PortableSaves.Folder,NativeSaveSlots.AutosaveSlot)
            ?? throw new InvalidDataException("Expected Autosave slot Save.30 to exist.");
        Check(PortableSaves.Latest()?.Number==NativeSaveSlots.AutosaveSlot &&
            NativeSaveSlots.FindSlot(PortableSaves.Folder,NativeSaveSlots.QuicksaveSlot)!=null &&
            NativeSaveSlots.FindSlot(PortableSaves.Folder,1)!=null,
            "Autosave writes dedicated Save.30, becomes the latest Continue target, and leaves Quicksave and manual Slot 01 intact.");

        // Verify Quicksave + Autosave pinned at top, clean labels, and Autosave read-only on Save tab.
        await Tap(Key.Escape); await PressControl("ActionSave");
        var pinnedList=ExchangeControl<ItemList>("ExchangeSlots");
        Check(pinnedList.ItemCount>=3 &&
            pinnedList.GetItemText(0).StartsWith("Quicksave",StringComparison.Ordinal) &&
            pinnedList.GetItemText(1).StartsWith("Autosave",StringComparison.Ordinal) &&
            pinnedList.GetItemText(2).StartsWith("Slot 01",StringComparison.Ordinal) &&
            !pinnedList.GetItemText(0).Contains("29",StringComparison.Ordinal) &&
            !pinnedList.GetItemText(1).Contains("30",StringComparison.Ordinal),
            "Save/Load browser pins Quicksave and Autosave at the top with clean labels and no Slot 29/30 numbering.");
        await Capture("save-slots-pinned");
        pinnedList.Select(1); pinnedList.EmitSignal(ItemList.SignalName.ItemSelected,1L); await Frames(1);
        Check(!ExchangeControl<Button>("ImportSlot").Disabled &&
            ExchangeControl<Button>("ReplaceSlot").Disabled &&
            ExchangeControl<Button>("RenameSlot").Disabled &&
            ExchangeControl<Label>("ExchangeStatus").Text==GameText.T("Autosave is managed automatically and cannot be overwritten manually."),
            "Autosave is loadable but read-only (cannot be replaced or renamed) on the Save tab.");
        bool rejectedAutoReplace=false, rejectedAutoRename=false;
        try { NativeSaveSlots.Replace(Checkpoint.Capture(g),autoSlot); } catch (IOException) { rejectedAutoReplace=true; }
        try { NativeSaveSlots.Rename(autoSlot,"Custom"); } catch (IOException) { rejectedAutoRename=true; }
        Check(rejectedAutoReplace && rejectedAutoRename,"NativeSaveSlots rejects manual overwrite and rename of Autosave.");
        pinnedList.Select(0); pinnedList.EmitSignal(ItemList.SignalName.ItemSelected,0L); await Frames(1);
        Check(!ExchangeControl<Button>("ReplaceSlot").Disabled && ExchangeControl<Button>("RenameSlot").Disabled,
            "Quicksave is replaceable on the Save tab without allowing manual rename.");
        await Tap(Key.Escape); await Tap(Key.Escape);

        // Verify Game Over screen (music 32, Esc guard, Load Game -> Esc return, Autosave fallback, disabled Quick Load).
        g.ShowGameOver("Your party has fallen in battle."); await Frames(2);
        Check(g.Page=="game-over" && g.Sound.Song==Expedition.GameOverSong &&
            ExchangeControl<Label>("GameOverHeading").Text==GameText.T("YOU HAVE DIED") &&
            !ExchangeControl<Button>("GameOverQuickLoad").Disabled &&
            ExchangeControl<Label>("GameOverQuickTarget").Text.Contains("Quicksave",StringComparison.Ordinal),
            "Game Over opens with YOU HAVE DIED, song 32, and Quick Load targeting Quicksave.");
        await Capture("game-over-screen");
        await Tap(Key.Escape);
        Check(g.Page=="game-over","Pressing Escape directly on Game Over does not dismiss it into a dead world.");
        await PressControl("GameOverLoad");
        Check(g.Page=="save-exchange" && ExchangeControl<Button>("ExportSlot").Disabled &&
            ExchangeControl<ItemList>("ExchangeSlots").GetItemText(0).StartsWith("Quicksave",StringComparison.Ordinal),
            "Game Over Load Game opens the Dusk Stone load browser with Quicksave pinned at top.");
        await Tap(Key.Escape);
        Check(g.Page=="game-over" && g.Sound.Song==Expedition.GameOverSong,
            "Escape from the Load browser returns cleanly to Game Over with song 32 continuing.");

        string quickStash=Path.Combine(_out,"stash-quick-"+Guid.NewGuid().ToString("N"));
        string autoStash=Path.Combine(_out,"stash-auto-"+Guid.NewGuid().ToString("N"));
        try
        {
            Directory.Move(savedSlot.Directory,quickStash);
            g.ShowGameOver(); await Frames(1);
            Check(!ExchangeControl<Button>("GameOverQuickLoad").Disabled &&
                ExchangeControl<Label>("GameOverQuickTarget").Text.Contains("Autosave",StringComparison.Ordinal),
                "Without a Quicksave, Game Over Quick Load falls back cleanly to Autosave.");
            Directory.Move(autoSlot.Directory,autoStash);
            g.ShowGameOver(); await Frames(1);
            Check(ExchangeControl<Button>("GameOverQuickLoad").Disabled &&
                ExchangeControl<Label>("GameOverQuickTarget").Text==GameText.T("No quicksave or autosave available."),
                "When neither Quicksave nor Autosave exists, Game Over Quick Load is cleanly disabled.");
        }
        finally
        {
            if (Directory.Exists(quickStash) && !Directory.Exists(savedSlot.Directory)) Directory.Move(quickStash,savedSlot.Directory);
            if (Directory.Exists(autoStash) && !Directory.Exists(autoSlot.Directory)) Directory.Move(autoStash,autoSlot.Directory);
        }
        await Tap(Key.F9); await Frames(2);
        Check(g.Page=="" && g.Sound.Song!=Expedition.GameOverSong,
            "Quick Load (F9) from Game Over reloads Quicksave and restores map music.");

        System.Threading.Thread.Sleep(50);
        NativeSaveSlots.Replace(Checkpoint.Capture(g),newer);
        g.RememberLocalSlot(savedSlot);
        Check(newer.Number!=savedSlot.Number && PortableSaves.Latest()?.Number==savedSlot.Number,
            "The active Quicksave slot remains the Continue target even when a manual slot was written more recently.");
        GD.Print("Native test export: "+first.Directory);
    }

    async Task CheckInstruments()
    {
        var g=_game;
        var compass=g.GetNode<BearingStrip>("ExplorationInstruments/Compass");
        var clock=g.GetNode<Label>("ExplorationInstruments/Clock");
        Check(!compass.IsVisibleInTree() && !clock.IsVisibleInTree(),"New travellers start without either instrument.");
        // Chest 85 has unbroken original examples of both instruments.
        g.OpenChest(85); await Frames(2);
        await PressControl("Stock0"); await PressControl("Exchange");
        await PressControl("Stock2"); await PressControl("Exchange");
        await Tap(Key.Escape);
        Check(!compass.IsVisibleInTree() && !clock.IsVisibleInTree(),"Carrying the instruments alone does not activate them.");
        foreach (int id in new[]{132,137})
        {
            await Tap(Key.I);
            int bag=Array.FindIndex(g.Journal.Inventory.Bag,s=>s.Id==id);
            Check(bag>=0,"The selected character picked up "+Items.Get(id).Title);
            await PressControl("Bag"+bag); await PressControl("UseItem"); await Tap(Key.Escape);
            Check(g.Journal.Travel.IsActive(id) && compass.IsVisibleInTree() && clock.Visible==(id==137),
                "Using "+Items.Get(id).Title+" activates its own instrument.");
        }
        g.ToggleTown(); await Frames(2);
        var town=g.Town!;
        foreach(float angle in new[]{0f,2.1f,45,91,359,1})
        {
            town.RestorePose(town.Feet,Mathf.DegToRad(angle),0);
            await Frames(2);
            Check(Math.Abs(Mathf.Wrap(compass.Degrees-angle,-180,180))<.05f,"Compass follows heading "+angle);
        }
        // Watch the clock roll past 07:40 on the following day.
        int untilMorning=(7*12+8-g.Journal.Party.TimeSlot+288)%288;
        g.Journal.Party.Elapsed+=8*(untilMorning+1);
        await Frames(2);
        int time=g.Journal.Party.TimeSlot;
        Check(clock.Text==$"{time/12:00}:{time%12*5:00}","The clock advances with the game's five-minute ticks.");
        town.RestorePose(new(21.5f,28.5f),Mathf.DegToRad(350),0);
        await Frames(2);
        await Capture("town-instruments");
        Checkpoint.Save(g); await Tap(Key.F9);
        Check(compass.IsVisibleInTree() && clock.IsVisibleInTree(),"Activated instruments survive a local save/load.");
        Check(g.GoTo(258,new(1,14),3),"Return upstairs facing west.");
        await Frames(2);
        Check(Mathf.IsEqualApprox(compass.Degrees,270),"Overhead walking uses the party’s facing.");
        await Tap(Key.Escape);
        Check(!compass.IsVisibleInTree() && !clock.IsVisibleInTree(),"Opening a menu clears the exploration instruments.");
    }
}
