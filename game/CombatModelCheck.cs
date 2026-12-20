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
        Check(!target.Alive && nelvin.Sp==sp-15 && nelvin.Order==null &&
            spells.LastBeats.Any(beat=>beat.Actor==nelvin && beat.Kind==CombatOrderKind.Cast && beat.SpellId==106 && !beat.SpellFailed),
            "Removing a target clears the spell order, stamps SpellId 106 on the cast beat, and charges the published SP cost");
        Check(Expedition.ClassifySpellFx(114,false).Kind==Expedition.SpellFxKind.Bolt &&
            Expedition.ClassifySpellFx(111,false).Kind==Expedition.SpellFxKind.Lightning &&
            Expedition.ClassifySpellFx(106,false).Kind==Expedition.SpellFxKind.Falling &&
            Expedition.ClassifySpellFx(94,false).Kind==Expedition.SpellFxKind.Cloud &&
            Expedition.ClassifySpellFx(11,false).Kind==Expedition.SpellFxKind.Heal &&
            Expedition.ClassifySpellFx(39,false).Kind==Expedition.SpellFxKind.Blink &&
            Expedition.ClassifySpellFx(46,false).PartyWide &&
            Expedition.ClassifySpellFx(114,true).Kind==Expedition.SpellFxKind.Fizzle,
            "Combat magic visual styles differentiate fire, lightning, earth, poison, healing, blink, party buffs, and fizzles");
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

        // Item #4: Auto-Battle advances enemies forward when a mixed party has an idle melee fighter alongside a ranged ally.
        var mixed=new Quest();
        mixed.Party.Join(8); // Egil (melee sword)
        mixed.Party.Join(9); // Selena (ranged bow + arrows)
        var mixedFight=new CombatBattle(mixed,1,CombatDifficulty.Original,5);
        var mixedEgil=mixedFight.Units.Single(u=>!u.Enemy && u.Id==8);
        var mixedSelena=mixedFight.Units.Single(u=>!u.Enemy && u.Id==9);
        Check(mixedFight.CanAdvance && !mixedEgil.Ranged && mixedSelena.Ranged,
            "Mixed party starts out of melee range with CanAdvance true while Selena can shoot");
        mixedFight.PlanAutoOrders();
        Check(!mixedFight.CanAdvance && mixedEgil.Order?.Kind==CombatOrderKind.Attack && mixedSelena.Order?.Kind==CombatOrderKind.Attack,
            "Auto-Battle advances the enemy formation so melee Egil attacks alongside ranged Selena instead of idling");

        var pureRanged=new Quest();
        pureRanged.Inventory.Worn[3]=new(199,1,0,0);
        pureRanged.Inventory.Worn[5]=new(203,10,0,0);
        var rangedOnlyFight=new CombatBattle(pureRanged,1,CombatDifficulty.Original,5);
        Check(rangedOnlyFight.CanAdvance,"Pure ranged party starts with CanAdvance true");
        rangedOnlyFight.PlanAutoOrders();
        Check(rangedOnlyFight.CanAdvance && rangedOnlyFight.Units.Single(u=>!u.Enemy).Order?.Kind==CombatOrderKind.Attack,
            "All-ranged party holds its distance and shoots instead of pulling enemies into melee");

        // Item #5: Ranged weapons auto-refill LeftHand ammo from backpack stacks without manual refilling or duplication.
        var refillQ=new Quest();
        refillQ.Inventory.Worn[3]=new(199,1,0,0); // Shortbow
        refillQ.Inventory.Worn[5]=new(203,1,0,0); // 1 Arrow equipped
        refillQ.Inventory.Bag[0]=new(203,5,0,0);  // 5 Arrows in bag slot 0
        refillQ.Inventory.Bag[1]=new(203,3,0,0);  // 3 Arrows in bag slot 1
        var refillBattle=new CombatBattle(refillQ,30,CombatDifficulty.Original,11){GodMode=true};
        var archer=refillBattle.Units.Single(u=>!u.Enemy && u.Id==1);
        var targetOrc=refillBattle.At(0)!;
        Check(archer.Ranged && archer.Ammo==9 && archer.Worn[5].Amount==1,"Archer starts with 1 equipped arrow + 8 in backpack (9 total)");
        Check(refillBattle.SetOrder(archer,CombatOrderKind.Attack,targetOrc.Cell),"Order archer to shoot Reg");
        refillBattle.ResolveRound(); // 1 shot: consumes Worn[5] (1->0) and refills Bag[0] (5) into Worn[5]
        Check(archer.Ammo==8 && archer.Worn[5].Id==203 && archer.Worn[5].Amount==5 && archer.Bag[0].Empty && archer.Bag[1].Amount==3,
            "Firing the last equipped arrow automatically refills LeftHand with the next arrow stack from backpack");
        for (int r=0;r<5 && targetOrc.Alive;r++) refillBattle.ResolveRound(); // consumes 5 arrows -> refills Bag[1] (3) into Worn[5]
        Check(archer.Ammo==3 && archer.Worn[5].Id==203 && archer.Worn[5].Amount==3 && archer.Bag[0].Empty && archer.Bag[1].Empty,
            "Exhausting the second stack automatically pulls the third arrow stack into LeftHand with zero duplication");
        refillBattle.Win();
        refillQ.Vitals.Record(refillBattle);
        Check(refillQ.Inventory.Worn[5].Id==203 && refillQ.Inventory.Worn[5].Amount==3 && refillQ.Inventory.Bag[0].Empty && refillQ.Inventory.Bag[1].Empty,
            "Auto-refilled LeftHand ammo persists cleanly in Journal.Inventory after combat");

        // Starting combat with empty LeftHand + matching arrows in backpack auto-equips ammo into LeftHand.
        var emptyHandQ=new Quest();
        emptyHandQ.Inventory.Worn[3]=new(199,1,0,0);
        emptyHandQ.Inventory.Worn[5]=default;
        emptyHandQ.Inventory.Bag[2]=new(203,4,0,0);
        var emptyHandBattle=new CombatBattle(emptyHandQ,30,CombatDifficulty.Original,12){GodMode=true};
        var emptyHandHero=emptyHandBattle.Units.Single(u=>!u.Enemy && u.Id==1);
        Check(emptyHandHero.Ranged && emptyHandHero.Ammo==4 && emptyHandHero.Worn[5].Id==203 && emptyHandHero.Worn[5].Amount==4 && emptyHandHero.Bag[2].Empty,
            "Entering combat with empty LeftHand and arrows in backpack auto-equips the quiver stack");

        // Dagger Sling transitioning from Sling Dagger (+28 dmg) to Sling Knife (+18 dmg) adjusts Attack accurately.
        var slingQ=new Quest();
        slingQ.Inventory.Worn[3]=new(338,1,0,0); // Dagger Sling (dmg 0, Uses 4)
        slingQ.Inventory.Worn[5]=new(336,1,0,0); // 1 Sling Dagger (dmg 28)
        slingQ.Inventory.Bag[0]=new(335,2,0,0);  // 2 Sling Knives (dmg 18)
        var slingBattle=new CombatBattle(slingQ,30,CombatDifficulty.Original,13){GodMode=true};
        var slinger=slingBattle.Units.Single(u=>!u.Enemy && u.Id==1);
        int attackWithDagger=slinger.Attack;
        Check(slingBattle.SetOrder(slinger,CombatOrderKind.Attack,0),"Order slinger to throw Sling Dagger");
        slingBattle.ResolveRound();
        Check(slinger.Worn[5].Id==335 && slinger.Worn[5].Amount==2 && slinger.Bag[0].Empty && slinger.Attack==attackWithDagger-10,
            "Refilling from Sling Dagger (+28) to Sling Knife (+18) updates Attack damage accurately (-10)");

        // Wearing a non-ammo shield in LeftHand still fires arrows from backpack without overwriting the shield.
        var shieldQ=new Quest();
        shieldQ.Inventory.Worn[3]=new(199,1,0,0); // Shortbow
        shieldQ.Inventory.Worn[5]=new(177,1,0,0); // Buckler shield in LeftHand
        shieldQ.Inventory.Bag[0]=new(203,3,0,0);  // Arrows in backpack
        var shieldBattle=new CombatBattle(shieldQ,30,CombatDifficulty.Original,14){GodMode=true};
        var shieldArcher=shieldBattle.Units.Single(u=>!u.Enemy && u.Id==1);
        Check(shieldArcher.Ranged && shieldBattle.SetOrder(shieldArcher,CombatOrderKind.Attack,0),"Archer holding shield can still shoot arrows from backpack");
        shieldBattle.ResolveRound();
        Check(shieldArcher.Worn[5].Id==177 && shieldArcher.Bag[0].Amount==2 && shieldArcher.Ammo==2,
            "Shooting arrows from backpack preserves a worn shield in LeftHand");

        // Multi-target Row (EnemyRow), AllEnemies, and AllFriends spells accept click-anywhere cells and hit ALL valid targets.
        var aoeQ=new Quest();
        aoeQ.Party.Join(8);
        aoeQ.Party.Join(10);
        aoeQ.Vitals.Reward(10,"Spells","Add",29,1,false); // Icestorm (119, EnemyRow)
        aoeQ.Vitals.Reward(10,"Spells","Add",18,1,false); // Earthquake (108, AllEnemies)
        aoeQ.Vitals.Reward(10,"MaxSpellPoints","Increase",0,300,false);
        aoeQ.Vitals.Rest(10,100);
        var rowBattle=new CombatBattle(aoeQ,30,CombatDifficulty.Original,21){GodMode=true};
        var rowMage=rowBattle.Units.Single(u=>!u.Enemy && u.Id==10);
        var row2Enemies=rowBattle.Units.Where(u=>u.Enemy && u.Alive && u.Cell/6==2).ToArray();
        var otherRowEnemies=rowBattle.Units.Where(u=>u.Enemy && u.Alive && u.Cell/6!=2).ToArray();
        Check(row2Enemies.Length>=2 && otherRowEnemies.Length>=2 && rowBattle.At(12)==null,
            "Group 30 has at least two enemies on Row 2 (with empty cell 12) and enemies on other rows");
        Check(!rowBattle.SetOrder(rowMage,CombatOrderKind.Cast,24,119),
            "EnemyRow spell refuses a row that contains no living enemies");
        Check(rowBattle.SetOrder(rowMage,CombatOrderKind.Cast,12,119) && rowMage.OrderedTarget==null,
            "EnemyRow spell accepts clicking an empty cell in an occupied enemy row without pinning a single monster");
        // Even if one enemy in Row 2 dies before the mage's turn, the row spell still executes against the remaining enemies.
        var row2Before=row2Enemies.ToDictionary(u=>u,u=>u.Hp);
        var otherBefore=otherRowEnemies.ToDictionary(u=>u,u=>u.Hp);
        rowBattle.ResolveRound();
        var iceHits=rowBattle.LastBeats.Where(bt=>bt.Actor==rowMage && bt.SpellId==119 && bt.Hit).Select(bt=>bt.Target).ToHashSet();
        Check(row2Enemies.All(e=>iceHits.Contains(e) && e.Hp<row2Before[e]) && otherRowEnemies.All(e=>e.Hp==otherBefore[e]),
            "Icestorm cast on empty Row 2 cell hits EVERY living enemy in Row 2 and leaves other rows untouched");

        var allBattle=new CombatBattle(aoeQ,30,CombatDifficulty.Original,22){GodMode=true};
        var allMage=allBattle.Units.Single(u=>!u.Enemy && u.Id==10);
        var allEnemies=allBattle.Units.Where(u=>u.Enemy && u.Alive).ToArray();
        var allBefore=allEnemies.ToDictionary(u=>u,u=>u.Hp);
        Check(allBattle.At(29)==null && allBattle.SetOrder(allMage,CombatOrderKind.Cast,29,108) && allMage.OrderedTarget==null,
            "AllEnemies spell accepts clicking an empty cell anywhere on the 6x5 grid");
        allBattle.ResolveRound();
        var quakeHits=allBattle.LastBeats.Where(bt=>bt.Actor==allMage && bt.SpellId==108 && bt.Hit).Select(bt=>bt.Target).ToHashSet();
        Check(allEnemies.Length==4 && allEnemies.All(e=>quakeHits.Contains(e) && e.Hp<allBefore[e]),
            "Earthquake cast on an empty grid cell damages ALL four living enemies across all rows");

        CampaignCombatModelCheck.Run();
        CombatMoraleCheck.Run();
    }
}
