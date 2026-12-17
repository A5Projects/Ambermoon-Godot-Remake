using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckBlink()
    {
        var q=_game.Journal;
        q.Party.Join(8); q.Party.Join(14);
        CombatBattle NewBattle()=>new(q,10,CombatDifficulty.Original,0);
        var battle=NewBattle();
        var caster=battle.Units.Single(u=>!u.Enemy && u.Id==14);
        var egil=battle.Units.Single(u=>!u.Enemy && u.Id==8);
        var hero=battle.At(19)!;
        int source=egil.Cell, casterStart=caster.Cell, sp=caster.Sp;
        var scene=BattleScenery.For(268,new(22,20),q.Party.TimeSlot);
        _game.OpenCombat(battle,_=>{},scene);
        async Task Click(string name)
        {
            var button=_game.FindChildren(name,"Button",true,false).OfType<Button>().Single(b=>b.IsVisibleInTree() && !b.Disabled);
            for(Node? n=button.GetParent();n!=null;n=n.GetParent())
                if(n is ScrollContainer scroll) { scroll.EnsureControlVisible(button); break; }
            await Frames(2);
            var point=button.GetGlobalRect().GetCenter();
            GetViewport().PushInput(new InputEventMouseButton{ButtonIndex=MouseButton.Left,Position=point,Pressed=true},true);
            GetViewport().PushInput(new InputEventMouseButton{ButtonIndex=MouseButton.Left,Position=point,Pressed=false},true);
            await Frames(2);
        }
        bool Prompt(string value)=>_game.FindChildren("*","Label",true,false).OfType<Label>()
            .Any(l=>l.IsVisibleInTree() && l.Text.Contains(value,StringComparison.Ordinal));
        async Task PickSpell(string button) { await Tap(Key.S); await Click(button); }
        await Click("Fighter14");
        await Tap(Key.P);
        Check(caster.Order?.Kind==CombatOrderKind.Parry,"Leonaria begins with a standing order");
        await PickSpell("Spell39");
        Check(caster.Order==null && Prompt("Who will blink"),"Choosing her learned Blink replaces the old order and asks for a party member");
        await Capture("blink-subject");
        await Click("Tile"+battle.Units.First(u=>u.Enemy).Cell);
        Check(Prompt("Who will blink"),"Clicking an enemy keeps the passenger selection open");
        await Click("Fighter8");
        Check(Prompt("Where should Egil"),"Picking Egil’s portrait keeps Leonaria as the caster and asks for a destination");
        await Click("Tile"+hero.Cell);
        await Click("Tile0");
        Check(Prompt("Where should Egil") && caster.Order==null,"Occupied fields and the enemy rows leave the choice open");
        GetViewport().PushInput(new InputEventMouseButton{ButtonIndex=MouseButton.Right,Position=new(440,500),Pressed=true},true);
        GetViewport().PushInput(new InputEventMouseButton{ButtonIndex=MouseButton.Right,Position=new(440,500),Pressed=false},true);
        await Frames(2);
        Check(Prompt("Blink cancelled") && caster.Sp==sp && caster.Order==null,"Right-click cancels the second choice without spending SP");
        await PickSpell("Spell39"); await Click("Tile"+egil.Cell);
        await Tap(Key.F10); await Tap(Key.Escape);
        Check(Prompt("Where should Egil"),"Opening and closing Settings preserves the unfinished selection");
        await Capture("blink-destination");
        await Click("Tile24");
        Check(caster.Order is {SpellId:39,TargetCell:24} && caster.Order.BlinkSourceCell==source &&
            caster.OrderedTarget==egil && egil.Order==null,"The committed order stores Egil’s source square and the destination separately");
        await Capture("blink-ordered");
        await Click("Round");
        GD.Print("  "+string.Join(" ",battle.LastBeats.Select(b=>b.Text)));
        Check(egil.Cell==24 && caster.Cell==casterStart && caster.Sp==sp-20 && caster.Order==null,
            "The round moves Egil, charges Leonaria 20 SP and clears her spell order");
        var beat=battle.LastBeats.Single(e=>e.BlinkFrom==source);
        Check(beat.Text=="Egil has been blinked!" && beat.Target==egil && beat.TargetCell==24 && beat.Actor==caster,
            "The original success message names Egil and playback records his origin and arrival");
        await Tap(Key.Enter); await Capture("blink-resolved");
        await Click("Round");
        Check(caster.Sp==sp-20 && battle.LastBeats.All(e=>e.BlinkFrom<0),"A second OK leaves the one-shot Blink spent only once");
        await Tap(Key.Enter);
        _game.AbandonCombat();

        battle=NewBattle();
        caster=battle.Units.Single(u=>!u.Enemy && u.Id==14);
        egil=battle.Units.Single(u=>!u.Enemy && u.Id==8);
        hero=battle.At(19)!;
        Check(battle.SetOrder(egil,CombatOrderKind.Move,26) &&
            !battle.CanOrder(caster,CombatOrderKind.Cast,26,39,caster.Cell),"A committed move reserves its destination against Blink");
        battle.ClearOrder(egil);
        Check(battle.SetOrder(caster,CombatOrderKind.Cast,26,39,caster.Cell) &&
            !battle.SetOrder(egil,CombatOrderKind.Move,26),"A self-Blink reserves the destination against another move");
        battle.GodMode=true;
        battle.ResolveRound();
        Check(caster.Cell==26 && egil.Cell==source,"A successful self-Blink moves only the caster");

        Check(battle.SetOrder(caster,CombatOrderKind.Cast,22,39,egil.Cell),"Queue a Blink before the destination is occupied");
        var intruder=battle.Units.First(u=>u.Enemy);
        intruder.Cell=22; intruder.Conditions|=CombatCondition.Sleep;
        int beforeMiss=caster.Sp;
        battle.ResolveRound();
        Check(battle.At(22)==intruder && egil.Cell==source && caster.Sp==beforeMiss-20 && caster.Order==null,
            "An occupied destination does not displace its occupant and the spent spell does not repeat");
        egil.Conditions=CombatCondition.Petrified;
        Check(!battle.CanBlinkMember(egil.Cell),"A petrified companion cannot blink");
        egil.Conditions=CombatCondition.Lamed|CombatCondition.Sleep;
        Check(battle.CanBlinkMember(egil.Cell),"A living sleeping or paralysed companion can be carried by Blink");
        q.Inventory.TryGiveItem(48,2,out _);
        q.Inventory.TryGiveItem(249,1,out _);
        q.Party.Join(9);
        var worn=CombatBattle.Profiles[9].Growth!.Worn.Select(InventorySlot.From).ToArray();
        int body=Array.IndexOf(InventoryState.GearNames,Items.Get(249).EquipmentSlot);
        worn[body]=new(249,1,0,5);
        var vitals=q.Vitals.Capture();
        vitals[9]=q.Vitals.Current(9) with {Worn=worn};
        q.Vitals.Restore(vitals);
        battle=NewBattle();
        egil=battle.Units.Single(u=>!u.Enemy && u.Id==8);
        hero=battle.At(19)!;
        var scroll=hero.Spells.Single(s=>s.ItemSpell==39 && s.Name.StartsWith("Blink",StringComparison.OrdinalIgnoreCase));
        var thief=battle.Units.Single(u=>!u.Enemy && u.Id==9);
        var belt=thief.Spells.Single(s=>s.ItemSpell==39 && s.Name.StartsWith("Shadow Belt",StringComparison.OrdinalIgnoreCase));
        Check(hero.Spells.All(s=>!s.Name.StartsWith("Shadow Belt",StringComparison.OrdinalIgnoreCase)) && belt.Cost==0,
            "The original class mask admits Selena’s equipped Shadow Belt and excludes the one in Thalion’s bag");
        Check(battle.SetOrder(hero,CombatOrderKind.Cast,27,scroll.Id,egil.Cell) &&
            !battle.SetOrder(battle.At(casterStart)!,CombatOrderKind.Cast,27,39,egil.Cell),"Two Blinks cannot reserve the same field");
        Check(battle.SetOrder(egil,CombatOrderKind.Move,26),"Egil can choose to leave the square before the slower caster takes his turn");
        int heroSp=hero.Sp;
        battle.ResolveRound();
        Check(egil.Cell==26 && battle.At(27)==null && hero.Sp==heroSp && q.Inventory.CountItem(48)==1 &&
            battle.LastBeats.Any(b=>b.Text.Contains("misses the target")),"The first scroll misses its departed subject, spends one scroll and leaves the destination empty");
        Check(battle.SetOrder(thief,CombatOrderKind.Cast,27,belt.Id,thief.Cell),"Selena can use her equipped belt to blink herself");
        battle.ResolveRound();
        Check(thief.Cell==27 && thief.Worn[body].Charges==4 && thief.Order==null,"The Shadow Belt stays equipped with four charges");
        battle=NewBattle();
        hero=battle.At(19)!;
        egil=battle.Units.Single(u=>!u.Enemy && u.Id==8);
        scroll=hero.Spells.Single(s=>s.ItemSpell==39);
        _game.OpenCombat(battle,_=>{},scene);
        await Click("Fighter1"); await PickSpell("Spell"+scroll.Id);
        await Click("Fighter8"); await Click("Tile29"); await Click("Round");
        Check(egil.Cell==29 && hero.Sp==heroSp && q.Inventory.CountItem(48)==0,"Casting from the original Blink scroll uses the two-target UI, spends one scroll and no SP");
        await Tap(Key.Enter);
        _game.AbandonCombat();
    }
}
