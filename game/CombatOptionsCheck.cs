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
        var g=_game;
        var q=g.Journal;
        var pack=q.Inventory;
        Check(g.GoTo(263),"Visit town before saving a checkpoint");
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
        Check(g.CurrentDifficulty!=initial && new ExplorerPreferences("user://playtest-options.cfg").Difficulty==g.CurrentDifficulty,
            "Changing combat difficulty updates the saved preference");
        await Tap(Key.Escape);
        Check(g.Page=="combat" && first.Round==initialRound && egil.Order?.TargetCell==14,"Resuming keeps Egil’s round and chosen target");
        await Tap(Key.F11);
        Check(g.Page=="console","F11 opens the testing console during combat");
        g.ExecuteCommand("godmode 1"); await Tap(Key.Escape);
        Check(g.Page=="combat" && g.BattleGodMode,"Godmode can be enabled without abandoning the fight");
        await Tap(Key.F10); PressPartyButton("Quick load   F9"); await Frames(3);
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
}
