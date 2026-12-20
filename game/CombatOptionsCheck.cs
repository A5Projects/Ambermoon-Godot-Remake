using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckRegStart()
    {
        var g=_game;
        var q=g.Journal;
        Check(g.MapId==280 && q.Party.Members.SequenceEqual(new[]{1,8,10}) && q.Party.SpeaksTo(9),
            "The practice launcher restores the party that learned Sylphic");
        Check(q.Events.EventDisabled(280,14) && !q.Events.EventDisabled(280,3) && !q.Inventory.HasItem(284),
            "The gong passage is open and the prison is still locked");
        GetViewport().PushInput(new InputEventKey{Keycode=Key.S,CtrlPressed=true,Pressed=true},true);
        GetViewport().PushInput(new InputEventKey{Keycode=Key.S,CtrlPressed=true,Pressed=false},true);
        await Frames(2);
        var saved=g.QuickLoadSlot()!;
        Check(saved!=null && NativeSave.IsAdvancedSlot(saved.Directory)==CampaignEdition.Advanced &&
            System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(PortableSaves.Folder))=="practice",
            "Ctrl+S writes the native practice slot for this edition in the separate practice folder");
        Check(g.GoTo(258,new(1,14),3),"Return upstairs before reloading the Reg ambush");
        await Tap(Key.F9);
        Check(g.MapId==280 && q.Party.Members.SequenceEqual(new[]{1,8,10}) && q.Party.SpeaksTo(9) && !q.Inventory.HasItem(284),
            "F9 restores the rescue party at Reg's ambush without the key");
        await Approach(()=>new(14,9),false,true);
        while (g.Page=="map-story") await Tap(Key.Enter);
        await MeetReg();
        Check(g.ActiveBattle?.GroupId==30 && !g.BattleGodMode,"The practice shortcut enters the live Reg encounter");
    }

    async Task MeetReg()
    {
        await Until(()=>_game.Page=="encounter" || _game.CombatActive,"Reg reaches the party");
        if(_game.Page=="encounter") await Tap(Key.Enter);
        Check(_game.ActiveBattle?.GroupId==30,"Accept the original fight prompt at Reg’s table");
    }

    async Task CheckCombatOptions()
    {
        CombatModelCheck.Run();
        CheckSpellScrollDifficulty();
        var g=_game;
        var q=g.Journal;
        var pack=q.Inventory;
        Check(g.GoTo(263),"Visit town before saving a checkpoint");
        await CheckConsoleUi();
        q.Party.Join(8);
        Checkpoint.Save(g);
        int finished=0;
        CombatBattle Start()
        {
            var battle=new CombatBattle(q,30,g.CurrentDifficulty,19);
            g.OpenCombat(battle,_=>finished++);
            return battle;
        }
        var first=Start();
        var egil=first.Units.Single(u=>!u.Enemy && u.Id==8);
        Check(first.SetOrder(egil,CombatOrderKind.Attack,14),"Give Egil a sword target beside him");
        int initialRound=first.Round;
        await Tap(Key.Escape);
        Check(g.Page=="options" && ReferenceEquals(g.ActiveBattle,first),"Escape opens combat settings without advancing the round");
        var next=g.FindChildren("CombatdifficultyNext","Button",true,false).OfType<Button>().Single(b=>b.IsVisibleInTree());
        var initial=g.CurrentDifficulty;
        next.EmitSignal(BaseButton.SignalName.Pressed);
        Check(g.CurrentDifficulty!=initial && new ExplorerPreferences("user://playtest-options.cfg").Difficulty==g.CurrentDifficulty &&
              q.Vitals.DifficultyProvider!()==g.CurrentDifficulty,
            "Changing combat difficulty updates the saved preference and live spell-learning difficulty provider");
        var speedNext=g.FindChildren("CombatspeedNext","Button",true,false).OfType<Button>().Single(b=>b.IsVisibleInTree());
        var speedPrev=g.FindChildren("CombatspeedPrevious","Button",true,false).OfType<Button>().Single(b=>b.IsVisibleInTree());
        double normalBeat=g.CurrentCombatBeatSeconds;
        speedNext.EmitSignal(BaseButton.SignalName.Pressed);
        var fastPrefs=new ExplorerPreferences("user://playtest-options.cfg");
        Check(fastPrefs.BattleSpeed==2 && g.CurrentCombatBeatSeconds<normalBeat,
            "Cycling Combat speed to Fast persists and shortens combat beat duration");
        speedNext.EmitSignal(BaseButton.SignalName.Pressed);
        Check(new ExplorerPreferences("user://playtest-options.cfg").BattleSpeed==3 && g.CurrentCombatBeatSeconds<0.25,
            "Cycling Combat speed to Very fast persists and accelerates combat playback further");
        await Capture("combat-options-gameplay");
        speedPrev.EmitSignal(BaseButton.SignalName.Pressed);
        speedPrev.EmitSignal(BaseButton.SignalName.Pressed);
        Check(new ExplorerPreferences("user://playtest-options.cfg").BattleSpeed==1 && Mathf.IsEqualApprox((float)g.CurrentCombatBeatSeconds,(float)normalBeat),
            "Returning Combat speed to Normal restores default combat beat timing");
        await Tap(Key.Escape);
        Check(g.Page=="combat" && first.Round==initialRound && egil.Order?.TargetCell==14,"Resuming keeps Egil’s round and chosen target");
        await Tap(Key.F11);
        Check(g.Page=="console","F11 opens the testing console during combat");
        var combatWinBtn=g.FindChild("ConsoleCmd_win",true,false) as Button;
        var combatHealBtn=g.FindChild("ConsoleCmd_heal",true,false) as Button;
        var combatGodBadge=g.FindChild("ConsoleBadge_godmode",true,false) as Label;
        Check(combatWinBtn!=null && !combatWinBtn.Disabled && combatHealBtn!=null && combatHealBtn.Disabled,
            "Battle console enables win and disables exploration-only instant actions during combat");
        g.ExecuteCommand("godmode 1");
        Check(combatGodBadge!=null && combatGodBadge.Text==GameText.T("On"),
            "Battle console updates the godmode active badge immediately when toggled");
        await Tap(Key.Escape);
        Check(g.Page=="combat" && g.BattleGodMode,"Godmode can be enabled without abandoning the fight");
        await Tap(Key.F10); PressPartyButton($"{GameText.T("Quick load")}   F9"); await Frames(3);
        Check(!g.CombatActive && g.Page=="" && g.MapId==263 && finished==0 && !pack.HasItem(284) && !g.BattleGodMode,
            "Loading from combat settings returns to the saved party without resolving the discarded battle and resets godmode");
        Start();
        await Tap(Key.F9);
        Check(!g.CombatActive && finished==0,"F9 also loads directly from the battlefield");
        var second=Start();
        g.ExecuteCommand("godmode 0");
        await Tap(Key.F11); g.ExecuteCommand("win"); await Frames(2);
        Check(g.Page=="combat" && second.Outcome==CombatOutcome.Victory && !g.BattleGodMode,"The explicit win command resolves this encounter");
        var hero=second.Units.Single(u=>!u.Enemy && u.Id==1);
        hero.Hp-=2;
        await Tap(Key.Enter);
        int currentMax=q.Vitals.MaxHp(1);
        Check(finished==1 && q.Vitals.Get(1)?.Hp==currentMax-2 && q.Vitals.Level(1)>hero.Source.Level &&
            pack.EarnedExperience==second.Experience/2,"Victory preserves lost health, grants a level and splits XP among living party members");
        pack.TryGiveItem(212,1,out _);
        int slot=Array.FindIndex(pack.Bag,s=>s.Id==212);
        q.Vitals.Drink(slot,1);
        Check(q.Vitals.Get(1)?.Hp==currentMax && !pack.HasItem(212),"A small healing potion restores a quarter of maximum HP up to the new cap");
        Checkpoint.Save(g); await Tap(Key.F9);
        Check(q.Vitals.Get(1)?.Hp==currentMax && q.Vitals.Get(8)?.BattleExperience==second.Experience/2,"Battle vitals and experience persist after loading");
    }

    void CheckSpellScrollDifficulty()
    {
        var liveVitals=_game.Journal.Vitals;
        Check(liveVitals.DifficultyProvider!=null && liveVitals.DifficultyProvider()==_game.CurrentDifficulty,
            "Expedition wires the live combat difficulty onto Journal.Vitals for spell learning");

        var testQuest=new Quest();
        testQuest.Party.Join(10);
        var vitals=testQuest.Vitals;
        var pack=testQuest.Inventory;
        var dev=vitals.Development(10);
        int baseReadMagic=vitals.Skill(10,8);
        Check(vitals.SpellLearnChance(10,CombatDifficulty.Story)==100 &&
              vitals.SpellLearnChance(10,CombatDifficulty.Original)==Math.Clamp(baseReadMagic,0,100) &&
              vitals.SpellLearnChance(10,CombatDifficulty.Hard)==Math.Clamp(baseReadMagic,0,100),
            "SpellLearnChance is 100% on Story and keeps Read Magic skill on Original and Hard");

        string[] schools=["Healing","Alchemistic","Mystic","Destruction"];
        int knownSchool=Enumerable.Range(0,schools.Length).FirstOrDefault(idx=>(dev.Mastery&(1<<idx))!=0,-1);
        int unknownSchool=Enumerable.Range(0,schools.Length).FirstOrDefault(idx=>(dev.Mastery&(1<<idx))==0,-1);
        Check(knownSchool>=0 && unknownSchool>=0,"Nelvin has at least one mastered and one unmastered spell school");

        var scrollItem=Items.All.First(i=>
            i.Type=="SpellScroll" && i.SpellSchool==schools[knownSchool] && i.SpellIndex>0 &&
            CombatBattle.Spellbook.TryGetValue(30*knownSchool+i.SpellIndex,out var sp) && sp.Learn>0 &&
            !dev.Spells.Contains(30*knownSchool+i.SpellIndex));
        int targetSpellId=30*knownSchool+scrollItem.SpellIndex;
        int learnCost=CombatBattle.Spellbook[targetSpellId].Learn;

        vitals.Reward(10,"SpellLearningPoints","Increase",0,learnCost*4+10,false);
        vitals.Reward(10,"Skill","Decrease",8,65535,false);
        Check(vitals.Skill(10,8)==0 && vitals.SpellLearnChance(10,CombatDifficulty.Original)==0 &&
              vitals.SpellLearnChance(10,CombatDifficulty.Hard)==0 && vitals.SpellLearnChance(10,CombatDifficulty.Story)==100,
            "Dropping Read Magic to 0 leaves 0% learn chance on Original/Hard and 100% on Story");

        vitals.DifficultyProvider=()=>CombatDifficulty.Original;
        Check(pack.TryGiveItem(scrollItem.Id,1,out _),"Give scroll for Original difficulty check");
        string origMsg=vitals.LearnScroll(10,Array.FindIndex(pack.Bag,s=>s.Id==scrollItem.Id),pack);
        Check(origMsg=="The scroll crumbles. The spell was not learned." && !vitals.Development(10).Spells.Contains(targetSpellId),
            "Original difficulty preserves scroll failure on 0% Read Magic");

        vitals.DifficultyProvider=()=>CombatDifficulty.Hard;
        Check(pack.TryGiveItem(scrollItem.Id,1,out _),"Give scroll for Hard difficulty check");
        string hardMsg=vitals.LearnScroll(10,Array.FindIndex(pack.Bag,s=>s.Id==scrollItem.Id),pack);
        Check(hardMsg=="The scroll crumbles. The spell was not learned." && !vitals.Development(10).Spells.Contains(targetSpellId),
            "Hard difficulty preserves scroll failure on 0% Read Magic");

        vitals.DifficultyProvider=()=>CombatDifficulty.Story;
        int slpBefore=vitals.Development(10).Slp;
        Check(pack.TryGiveItem(scrollItem.Id,1,out _),"Give scroll for Story difficulty check");
        string storyMsg=vitals.LearnScroll(10,Array.FindIndex(pack.Bag,s=>s.Id==scrollItem.Id),pack);
        Check(storyMsg!="The scroll crumbles. The spell was not learned." &&
              vitals.Development(10).Spells.Contains(targetSpellId) &&
              vitals.Development(10).Slp==slpBefore-learnCost,
            "Story difficulty guarantees spell learning even at 0% Read Magic while spending SLP");

        Check(pack.TryGiveItem(scrollItem.Id,1,out _),"Give duplicate scroll for Story guard check");
        Check(vitals.LearnScroll(10,Array.FindIndex(pack.Bag,s=>s.Id==scrollItem.Id),pack)=="This spell is already known.",
            "Story difficulty still refuses already-known spells");

        var wrongSchoolScroll=Items.All.First(i=>i.Type=="SpellScroll" && i.SpellSchool==schools[unknownSchool] && i.SpellIndex>0);
        Check(pack.TryGiveItem(wrongSchoolScroll.Id,1,out _),"Give unmastered school scroll for Story guard check");
        Check(vitals.LearnScroll(10,Array.FindIndex(pack.Bag,s=>s.Id==wrongSchoolScroll.Id),pack)=="This companion cannot learn that scroll.",
            "Story difficulty still enforces spell school mastery");
    }

    async Task CheckConsoleUi()
    {
        var g=_game;
        var q=g.Journal;
        await Tap(Key.F11);
        await Frames(2);
        Check(g.Page=="console","F11 opens the structured exploration console");

        var cmdList=g.FindChild("ConsoleCommandsList",true,false) as Control;
        var output=g.FindChild("ConsoleOutput",true,false) as RichTextLabel;
        var input=g.FindChild("ConsoleInput",true,false) as LineEdit;
        var runBtn=g.FindChild("ConsoleRun",true,false) as Button;
        var retBtn=g.FindChild("ConsoleReturn",true,false) as Button;
        Check(cmdList!=null && cmdList.IsVisibleInTree() && output!=null && output.IsVisibleInTree() &&
              input!=null && input.IsVisibleInTree() && runBtn!=null && retBtn!=null,
            "Redesigned console renders structured command list, output log, input bar, and return button");

        var winBtn=g.FindChild("ConsoleCmd_win",true,false) as Button;
        var healBtn=g.FindChild("ConsoleCmd_heal",true,false) as Button;
        Check(winBtn!=null && winBtn.Disabled && healBtn!=null && !healBtn.Disabled,
            "Exploration console disables win and enables exploration instant actions outside combat");

        var notiredBtn=(Button)g.FindChild("ConsoleCmd_notired",true,false)!;
        var notiredBadge=(Label)g.FindChild("ConsoleBadge_notired",true,false)!;
        notiredBtn.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(1);
        Check(g.NoTired && notiredBadge.Text==GameText.T("On"),
            "Clicking notired toggle activates NoTired and switches its badge to On");

        var lightBtn=(Button)g.FindChild("ConsoleCmd_light",true,false)!;
        var lightBadge=(Label)g.FindChild("ConsoleBadge_light",true,false)!;
        lightBtn.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(1);
        Check(q.BuffLevel(0)==1 && lightBadge.Text=="Lv 1",
            "Clicking light cycles off to Lv 1 and updates the badge");
        lightBtn.EmitSignal(BaseButton.SignalName.Pressed);
        lightBtn.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(1);
        Check(q.BuffLevel(0)==3 && lightBadge.Text=="Lv 3",
            "Clicking light advances up to Lv 3");

        input!.Text="light 1";
        runBtn!.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(1);
        Check(q.BuffLevel(0)==1 && lightBadge.Text=="Lv 1",
            "Typing a lower light level lowers the active buff and updates the badge");

        var godBadge=(Label)g.FindChild("ConsoleBadge_godmode",true,false)!;
        input.Text="godmode 1";
        runBtn.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(1);
        Check(g.BattleGodMode && godBadge.Text==GameText.T("On"),
            "Typing godmode 1 enables godmode and updates the live On badge");

        var carryBadge=(Label)g.FindChild("ConsoleBadge_carryweight",true,false)!;
        input.Text="carryweight 50";
        runBtn.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(1);
        Check(InventoryState.ExtraCarryKg==50 && carryBadge.Text=="+50 kg",
            "Typing carryweight 50 shows a live +50 kg badge on the carryweight row");

        var whereBtn=(Button)g.FindChild("ConsoleCmd_where",true,false)!;
        whereBtn.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(1);
        Check(output!.Text.Contains("263",StringComparison.Ordinal),
            "Clicking where runs immediately and writes the current map to ConsoleOutput");

        var goldBtn=(Button)g.FindChild("ConsoleCmd_gold",true,false)!;
        goldBtn.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(1);
        Check(input.Text=="gold " && input.HasFocus(),
            "Clicking a parameterized command pre-fills ConsoleInput and focuses it");

        await Capture("console-redrawn");

        var cmdScroll=(ScrollContainer)g.FindChild("ConsoleCommandsScroll",true,false)!;
        cmdScroll.ScrollVertical=9999;
        await Frames(2);
        await Capture("console-redrawn-bottom");

        input.Text="notired 0"; runBtn.EmitSignal(BaseButton.SignalName.Pressed);
        input.Text="godmode 0"; runBtn.EmitSignal(BaseButton.SignalName.Pressed);
        input.Text="light 0"; runBtn.EmitSignal(BaseButton.SignalName.Pressed);
        input.Text="carryweight 0"; runBtn.EmitSignal(BaseButton.SignalName.Pressed);
        var clearBtn=(Button)g.FindChild("ConsoleCmd_clear",true,false)!;
        clearBtn.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(1);
        Check(!g.NoTired && !g.BattleGodMode && q.BuffLevel(0)==0 && InventoryState.ExtraCarryKg==0 &&
              notiredBadge.Text==GameText.T("Off") && godBadge.Text==GameText.T("Off") &&
              lightBadge.Text==GameText.T("Off") && carryBadge.Text==GameText.T("Off") &&
              output.Text==GameText.T("Select a command on the left or type below."),
            "Clearing toggles and clicking clear resets all active badges and console output cleanly");

        await Tap(Key.Escape);
        await Frames(1);
        Check(g.Page=="","Escape closes the redesigned exploration console cleanly");
    }
}
