using System;
using System.Linq;
using Godot;

// Each check creates its own battle so order validation never changes the rescue save.
internal static class CombatModelCheck
{
    internal static void Run()
    {
        static void Check(bool success,string detail)
        {
            if (!success) throw new InvalidOperationException(detail);
            GD.Print("  "+detail);
        }
        var q=new Quest();
        q.Party.Join(8);
        var b=new CombatBattle(q,30,CombatDifficulty.Original,19){GodMode=true};
        var egil=b.Units.Single(u=>!u.Enemy && u.Id==8);
        var orc=b.At(14)!;
        var reg=b.At(0)!;
        Check(reg.Id==18 && reg.MaxHp==180 && reg.Hp is >=171 and <=180 && b.At(10)?.Id==17 && orc.Id==16 && b.At(15)?.Id==16,
            "Reg, his chief and two orcs occupy their four published formation squares");
        Check(egil.Weapon==184 && b.SetOrder(egil,CombatOrderKind.Attack,orc.Cell),
            "Egil orders a sword attack against the adjacent orc");
        var kept=egil.Order;
        Check(!b.SetOrder(egil,CombatOrderKind.Attack,reg.Cell) && egil.Order==kept,
            "An out-of-reach target leaves the current order intact");
        for(int i=0;i<2;i++)
        {
            b.ResolveRound();
            Check(egil.Order==kept && b.LastBeats.Any(e=>e.Actor==egil && e.Target==orc && e.Kind==CombatOrderKind.Attack),
                $"Round {i+1} carries out the same sword order");
        }
        Check(b.SetOrder(egil,CombatOrderKind.Parry),"Parry replaces the sword order");
        b.ResolveRound();
        Check(egil.Order?.Kind==CombatOrderKind.Parry && b.LastBeats.Any(e=>e.Actor==egil && e.Kind==CombatOrderKind.Parry),
            "The replacement parry carries forward");
        Check(b.SetOrder(egil,CombatOrderKind.Move,26),"Choose a free square in the rear party row");
        b.ResolveRound();
        Check(egil.Cell==26 && egil.Order==null,"Moving clears the order when the fighter reaches the new square");
        var mage=q.Party.Join(10);
        var spells=new CombatBattle(q,30,CombatDifficulty.Original,7){GodMode=true};
        var nelvin=spells.Units.Single(u=>!u.Enemy && u.Id==10);
        var target=spells.At(14)!;
        target.Hp=1;
        Check(mage && spells.SetOrder(nelvin,CombatOrderKind.Cast,target.Cell,106),"Nelvin targets a real enemy with Rockfall");
        int sp=nelvin.Sp;
        spells.ResolveRound();
        Check(!target.Alive && nelvin.Sp==sp-15 && nelvin.Order==null,"Removing a target clears the spell order and charges the published SP cost");
        spells.Win();
        Check(spells.Outcome==CombatOutcome.Victory && spells.Experience==780 &&
            spells.Loot.Where(s=>s.Id==284).Sum(s=>s.Amount)==1,"The win command resolves the same original Reg loot and group XP");
        var rawArrows=spells.Units.Where(u=>u.Enemy).SelectMany(u=>u.Stock).Where(s=>!s.Empty && s.Id==203).ToArray();
        var rawStones=spells.Units.Where(u=>u.Enemy).SelectMany(u=>u.Stock).Where(s=>!s.Empty && s.Id==202).ToArray();
        var regArrows=spells.Loot.Where(s=>s.Id==203).ToArray();
        var regStones=spells.Loot.Where(s=>s.Id==202).ToArray();
        Check(rawArrows.Length>=2 && regArrows.Length==1 && regArrows[0].Amount==rawArrows.Sum(s=>s.Amount) &&
            rawStones.Length>=2 && regStones.Length==1 && regStones[0].Amount==rawStones.Sum(s=>s.Amount),
            $"Post-combat loot merges stackable drops across enemy inventory/quivers and multiple enemies (arrows {rawArrows.Length}->{regArrows.Length} x{regArrows.Single().Amount}, slingstones {rawStones.Length}->{regStones.Length} x{regStones.Single().Amount})");
        var combinedArrows=CombatBattle.MergeLoot([new(203,12,0,0),new(183,1,0,0),new(203,15,0,0),new(183,1,0,0),new(203,8,0,0)]);
        Check(combinedArrows.Count(s=>s.Id==203)==1 && combinedArrows.Single(s=>s.Id==203).Amount==35 && combinedArrows.Count(s=>s.Id==183)==2,
            "MergeLoot combines 12+15+8 stackable arrows into one 35-arrow stack while keeping non-stackable shortswords separate");
        var splitArrows=CombatBattle.MergeLoot([new(203,60,0,0),new(203,60,0,0)]);
        Check(splitArrows.Length==2 && splitArrows[0].Amount==99 && splitArrows[1].Amount==21,
            "MergeLoot caps merged stacks at 99 and spills remainder cleanly (60+60 -> 99+21)");
        var distinctMeta=CombatBattle.MergeLoot([new(138,5,0,1,7),new(138,4,0,1,3),new(138,6,0,1,7)]);
        Check(distinctMeta.Length==2 && distinctMeta[0].Amount==11 && distinctMeta[0].Recharges==7 && distinctMeta[1].Amount==4 && distinctMeta[1].Recharges==3,
            "MergeLoot keeps stackable items with different flags/charges/recharges separate while merging exact matches");
        var autoOriginal=new CombatBattle(q,30,CombatDifficulty.Original,19);
        Check(!autoOriginal.GodMode,"Fresh CombatBattle starts with GodMode disabled");
        autoOriginal.PlanAutoOrders();
        autoOriginal.ResolveRound();
        Check(!autoOriginal.GodMode && autoOriginal.Outcome==CombatOutcome.Ongoing && autoOriginal.At(14) is {Alive:true},
            "Auto-battle on Original difficulty uses normal damage rules without enabling godmode or instant-killing enemies");
        var referenceReg=new CombatBattle(q,30,CombatDifficulty.Original,0).At(0)!;
        foreach (var level in Enum.GetValues<CombatDifficulty>())
            Check(new CombatBattle(q,30,level,0).At(0)!.Hp==referenceReg.Hp && referenceReg.MaxHp==180,$"{level} preserves the original cap and the same seeded opening roll for Reg");
        var advance=new CombatBattle(q,1,CombatDifficulty.Original,0);
        var mageInLine=advance.Units.Single(u=>!u.Enemy && u.Id==10);
        var lizard=advance.At(8)!;
        Check(advance.SetOrder(mageInLine,CombatOrderKind.Cast,8,106) && advance.Advance() && lizard.Cell==14 &&
            mageInLine.Order==null && !advance.CanAdvance,"Advancing the enemy line invalidates an order aimed at its old square");

        var archers=new Quest();
        archers.Inventory.Worn[3]=new(199,1,0,0);
        archers.Party.Join(9);
        archers.Vitals.Restore(new(){[9]=new(24,0,1)});
        var arrows=new CombatBattle(archers,30,CombatDifficulty.Original,3){GodMode=true};
        var emptyBow=arrows.Units.Single(u=>!u.Enemy && u.Id==1);
        var selena=arrows.Units.Single(u=>!u.Enemy && u.Id==9);
        Check(emptyBow.Weapon==0 && emptyBow.Attack==archers.Inventory.Damage-Items.Get(199).Damage,
            "An equipped shortbow with an empty quiver grants no melee damage");
        Check(selena.Ranged && arrows.SetOrder(selena,CombatOrderKind.Attack,0),"Selena can fire her last arrow at the rear line");
        arrows.ResolveRound();
        Check(selena.Ammo==0 && selena.Weapon==0 && !selena.Ranged && selena.Order==null,
            "Using the last arrow ends the bow order");
        archers.Vitals.Record(arrows);
        var next=new CombatBattle(archers,30,CombatDifficulty.Original,4).Units.Single(u=>!u.Enemy && u.Id==9);
        Check(next.Ammo==0 && next.Weapon==0 && next.Attack==selena.Attack,"The next encounter keeps Selena’s empty-quiver melee damage");
        CampaignCombatModelCheck.Run();
        CombatMoraleCheck.Run();
    }
}
