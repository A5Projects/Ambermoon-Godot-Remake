using System;
using System.Linq;
using Godot;

internal static class CampaignCombatModelCheck
{
    internal static void Run()
    {
        static void Check(bool ok,string detail)
        {
            if(!ok) throw new InvalidOperationException(detail);
            GD.Print("  "+detail);
        }
        var q=new Quest();
        foreach(int member in new[]{8,9,10,11,12}) q.Party.Join(member);
        var data=CombatBattle.Data;
        int fights=0;
        foreach(var (id,grid) in data.Groups)
        {
            var battle=new CombatBattle(q,id,CombatDifficulty.Original,id);
            var source=grid.Select((monster,cell)=>(monster,cell)).Where(pair=>pair.monster!=0);
            if(!source.All(pair=>battle.At(pair.cell)?.Id==pair.monster)) throw new InvalidOperationException("Formation mismatch in group "+id);
            int xp=battle.Units.Where(u=>u.Enemy).Sum(u=>u.Source.Experience);
            battle.ResolveRound();
            if(battle.LastBeats.Count==0) throw new InvalidOperationException("No turns executed in group "+id);
            battle.Win();
            if(battle.Outcome==CombatOutcome.Victory && battle.Experience!=xp) throw new InvalidOperationException("Group XP mismatch "+id);
            fights++;
        }
        Check(fights==(CampaignEdition.Advanced?154:100) && data.Monsters.Length==(CampaignEdition.Advanced?96:61) &&
            data.Monsters.SelectMany(m=>m.Spells).Distinct().All(s=>CombatBattle.Spellbook[s].Battle),
            $"All {fights} formations run a live round with their source group XP and monster spells");
        var machine=new CombatBattle(q,84,CombatDifficulty.Original,0).At(2)!;
        Check(machine.Id==72 && machine.Source.MagicDefense==2 && machine.Source.Immune.Contains(104) && machine.Spells.Any(s=>s.Id==119),
            "The Morag Machine uses its class-2 magical armor, instant-death immunity and original Ice-storm spell");
        q.Vitals.Reward(1,"Experience","Increase",0,390,false);
        Check(q.Vitals.Level(1)==(CampaignEdition.Advanced?2:3) && q.Vitals.MaxHp(1)>10 && q.Vitals.MaxSp(1)>8 && q.Vitals.Development(1).Tp>Items.Catalog.Hero.Tp,
            "390 XP takes the adventurer from 75 to 465 XP and grants the level gains for this campaign");
        var state=q.Vitals.Capture(); q.Vitals.Restore(state);
        Check(PartyVitals.Valid(state) && q.Vitals.Development(1).Experience==465 && q.Vitals.Current(1).Hp==q.Vitals.MaxHp(1),
            "Character growth and current HP round-trip through the checkpoint record");
        q.Vitals.Reward(1,"Conditions","Add",9,0,false);
        var poison=new CombatBattle(q,1,CombatDifficulty.Original,4);
        int hp=poison.Units.Single(u=>!u.Enemy && u.Id==1).Hp;
        poison.ResolveRound();
        Check(poison.Units.Single(u=>!u.Enemy && u.Id==1).Hp<hp && q.Vitals.Heal(1,"Poisoned"),"Persistent poison causes round damage and the healer removes it");
        q.Inventory.Worn[3]=new(185,1,0,0);
        var armed=new CombatBattle(q,84,CombatDifficulty.Original,0).Units.Single(u=>!u.Enemy && u.Id==1);
        Check(armed.Source.MagicAttack==2,"Equipping the original enchanted sword supplies the attack level needed against the final machine");
        q.Vitals.Reward(1,"Conditions","Add",13,0,false);
        Check(q.Vitals.Current(1).Hp==0 && q.Vitals.Heal(1,"DeadCorpse") && q.Vitals.Current(1).Hp==1,"Resurrection restores the fallen party member to one HP");
        q.Vitals.Rest(1); q.Inventory.TryGiveItem(144,1,out _);
        Check(q.Vitals.CanLevitate(1) && q.Vitals.TryLevitate(1) && !q.Inventory.HasItem(144),"An actual rope clears the same climb as the Levitation spell and consumes one rope");
        q.ActivateBuff(1,10,30);
        q.Inventory.TryGiveItem(55,1,out _);
        var barrier=new CombatBattle(q,30,CombatDifficulty.Original,0){GodMode=true};
        var caster=barrier.Units.First(u=>!u.Enemy);
        var scroll=caster.Spells.Single(s=>s.ItemSpell==46);
        int sp=caster.Sp;
        Check(barrier.SetOrder(caster,CombatOrderKind.Cast,caster.Cell,scroll.Id),"The original Magical Barrier scroll can be ordered from the pack");
        barrier.ResolveRound();
        Check(!q.Inventory.HasItem(55) && caster.Sp==sp && caster.Order==null && q.BuffLevel(1)==10,
            "The scroll spends one item and zero SP; an uncommitted battle preserves the previous ward");
        barrier.Win(); q.Vitals.Record(barrier);
        Check(q.BuffLevel(1)==30 && q.BuffExpiry[1]==q.Party.Elapsed+180*8,"Victory preserves Magical Barrier's 30 percent protection for 180 native time slots");
        q.Party.Elapsed+=180*8;
        Check(q.BuffLevel(1)==0,"The committed ward expires on the campaign clock");
        var finale=FightMachine();
        Check(finale.Outcome==CombatOutcome.Victory && !finale.GodMode,
            $"A late-game party fights the Morag Machine to victory in {finale.Round} Story rounds without the win command");
    }

    static CombatBattle FightMachine()
    {
        var party=new Quest();
        foreach (int id in new[]{8,10,11,12,14}) party.Party.Join(id);
        foreach (int id in party.Party.Members) party.Vitals.Reward(id,"Experience","Increase",0,110000,false);
        party.Inventory.Worn[3]=new(185,1,0,0);
        var battle=new CombatBattle(party,84,CombatDifficulty.Story,719);
        var boss=battle.Units[0];
        int Distance(int cell)=>Math.Max(Math.Abs(cell%6-boss.Cell%6),Math.Abs(cell/6-boss.Cell/6));
        while(battle.Outcome==CombatOutcome.Ongoing && battle.Round<120)
        {
            while(battle.CanAdvance) battle.Advance();
            foreach(var fighter in battle.Units.Where(u=>!u.Enemy && u.CanFight))
            {
                if(battle.SetOrder(fighter,CombatOrderKind.Cast,boss.Cell,106)) continue;
                var wounded=battle.Units.Where(u=>!u.Enemy && u.CanFight).MinBy(u=>(double)u.Hp/u.MaxHp)!;
                if(wounded.Hp<wounded.MaxHp/2 && battle.SetOrder(fighter,CombatOrderKind.Cast,wounded.Cell,11)) continue;
                if(battle.SetOrder(fighter,CombatOrderKind.Attack,boss.Cell)) continue;
                int move=Enumerable.Range(18,12).Where(c=>battle.CanOrder(fighter,CombatOrderKind.Move,c) &&
                    Distance(c)<Distance(fighter.Cell)).OrderBy(Distance).FirstOrDefault(-1);
                if(move>=0) battle.SetOrder(fighter,CombatOrderKind.Move,move);
                else battle.SetOrder(fighter,CombatOrderKind.Parry);
            }
            battle.ResolveRound();
        }
        return battle;
    }
}
