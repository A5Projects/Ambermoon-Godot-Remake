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
