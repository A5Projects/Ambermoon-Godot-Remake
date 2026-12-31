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
        CheckV032DifficultyAndProgression();
        CheckV041PlaytestFixes();
    }

    static void CheckV032DifficultyAndProgression()
    {
        static void Check(bool success,string detail)
        {
            if (!success) throw new InvalidOperationException(detail);
            GD.Print("  "+detail);
        }

        // 1. Exact 3-tier physical hit/miss chances
        Check(CombatBattle.AttackHitChance(false,42,CombatDifficulty.Story)==85 &&
              CombatBattle.AttackHitChance(false,42,CombatDifficulty.Original)==86 &&
              CombatBattle.AttackHitChance(false,42,CombatDifficulty.Hard)==71,
            "Attack skill 42 hits at 85% (Story), 86% (Normal, 1/4 miss), and 71% (Hard, 1/2 miss)");
        Check(CombatBattle.AttackHitChance(false,90,CombatDifficulty.Story)==90 &&
              CombatBattle.AttackHitChance(false,90,CombatDifficulty.Original)==98 &&
              CombatBattle.AttackHitChance(false,90,CombatDifficulty.Hard)==95,
            "Attack skill 90 hits at 90% (Story), 98% (Normal), and 95% (Hard)");
        Check(CombatBattle.AttackHitChance(true,60,CombatDifficulty.Story)==15 &&
              CombatBattle.AttackHitChance(true,60,CombatDifficulty.Original)==60 &&
              CombatBattle.AttackHitChance(true,60,CombatDifficulty.Hard)==70,
            "Enemy hit chance preserves Story (-45), Normal (1.0x), and Hard (+10)");

        // 2. Canonical per-item classic break chances & Story/Normal/Hard scaling
        Check(Items.ClassicBreakChance(189)==50 && Items.ClassicBreakChance(188)==40 && Items.ClassicBreakChance(181)==35 &&
              Items.ClassicBreakChance(182)==25 && Items.ClassicBreakChance(190)==25 && Items.ClassicBreakChance(192)==15 &&
              Items.ClassicBreakChance(194)==15 && Items.ClassicBreakChance(197)==12 && Items.ClassicBreakChance(191)==10 &&
              Items.ClassicBreakChance(196)==10 && Items.ClassicBreakChance(198)==10 && Items.ClassicBreakChance(183)==8 &&
              Items.ClassicBreakChance(193)==8 && Items.ClassicBreakChance(199)==8 && Items.ClassicBreakChance(184)==5 &&
              Items.ClassicBreakChance(195)==5 && Items.ClassicBreakChance(200)==5 && Items.ClassicBreakChance(201)==2 &&
              Items.ClassicBreakChance(185)==0 && Items.ClassicBreakChance(186)==0 && Items.ClassicBreakChance(187)==0 &&
              Items.ClassicBreakChance(177)==15 && Items.ClassicBreakChance(167)==10,
            "Canonical classic break chances match Objects.amb across weapons, shields, armor, and unbreakable blades");
        Check(Items.ScaledBreakChance(189,CombatDifficulty.Story)==0 &&
              Items.ScaledBreakChance(189,CombatDifficulty.Original)==12 &&
              Items.ScaledBreakChance(189,CombatDifficulty.Hard)==25 &&
              Items.ScaledBreakChance(182,CombatDifficulty.Original)==6 &&
              Items.ScaledBreakChance(182,CombatDifficulty.Hard)==12 &&
              Items.ScaledBreakChance(183,CombatDifficulty.Original)==2 &&
              Items.ScaledBreakChance(183,CombatDifficulty.Hard)==4 &&
              Items.ScaledBreakChance(184,CombatDifficulty.Original)==1 &&
              Items.ScaledBreakChance(184,CombatDifficulty.Hard)==2 &&
              Items.ScaledBreakChance(201,CombatDifficulty.Hard)==1,
            "Break chance scales cleanly: Story 0, Normal classic/4, Hard classic/2");

        // 3. Live weapon breakage on Hard (and 0 breaks on Story), stat recalc, persistence & Repair compatibility
        var breakQ=new Quest();
        breakQ.Inventory.Worn[3]=new(189,1,0,0); // Club (classic 50, Hard 25/1000)
        breakQ.Vitals.Reward(1,"MaxHitPoints","Increase",0,5000,false);
        breakQ.Vitals.Rest(1,100);
        breakQ.Vitals.Reward(1,"Skill","Increase",0,99,false); // high AttackSkill
        breakQ.Vitals.ClearPendingLevelUps();
        int dmgWithClub=breakQ.Inventory.Damage;
        int clubDmg=Items.Get(189).Damage;

        var storyFight=new CombatBattle(breakQ,30,CombatDifficulty.Story,42);
        var storyHero=storyFight.Units.Single(u=>!u.Enemy && u.Id==1);
        var storyOrc=storyFight.At(14)!;
        storyOrc.Hp=100000;
        for (int r=0;r<120 && storyFight.Outcome==CombatOutcome.Ongoing;r++)
        {
            storyFight.SetOrder(storyHero,CombatOrderKind.Attack,storyOrc.Cell);
            storyFight.ResolveRound();
        }
        Check((storyHero.Worn[3].Flags&2)==0 && storyHero.Weapon==189,
            "Story difficulty never breaks weapons even after 120 club swings");

        var hardFight=new CombatBattle(breakQ,30,CombatDifficulty.Hard,42);
        var hardHero=hardFight.Units.Single(u=>!u.Enemy && u.Id==1);
        var hardOrc=hardFight.At(14)!;
        hardOrc.Hp=100000;
        int attackBeforeBreak=hardHero.Attack;
        bool sawBreakLog=false;
        string expectedBreakMsg=GameText.F($"{hardHero.Name}'s {Items.Get(189).Title} breaks!");
        for (int r=0;r<400 && (hardHero.Worn[3].Flags&2)==0 && hardFight.Outcome==CombatOutcome.Ongoing;r++)
        {
            hardFight.SetOrder(hardHero,CombatOrderKind.Attack,hardOrc.Cell);
            hardFight.ResolveRound();
            if (hardFight.LastBeats.Any(bt=>bt.Text==expectedBreakMsg)) sawBreakLog=true;
        }
        Check(sawBreakLog && (hardHero.Worn[3].Flags&2)!=0 && hardHero.Weapon==0 &&
              hardHero.Attack==attackBeforeBreak-clubDmg && hardHero.Order==null,
            "Club breaks on Hard, logs break message, sets Broken flag, drops weapon damage, and switches to unarmed");
        hardFight.Win();
        breakQ.Vitals.Record(hardFight);
        Check(breakQ.Inventory.Worn[3].Id==189 && (breakQ.Inventory.Worn[3].Flags&2)!=0 &&
              breakQ.Inventory.Damage==dmgWithClub-clubDmg,
            "Broken weapon persists in Worn after combat without contributing Attack bonus");
        var postBreakBattle=new CombatBattle(breakQ,30,CombatDifficulty.Hard,43);
        Check(postBreakBattle.Units.Single(u=>!u.Enemy && u.Id==1).Weapon==0,
            "Subsequent battles do not swing a broken weapon still sitting in RightHand");
        // Simulate Repair Item (Spell 56) clearing Broken bit (Flags &= ~2)
        breakQ.Inventory.Worn[3]=breakQ.Inventory.Worn[3] with { Flags=breakQ.Inventory.Worn[3].Flags&~2 };
        Check(breakQ.Inventory.Damage==dmgWithClub &&
              new CombatBattle(breakQ,30,CombatDifficulty.Hard,44).Units.Single(u=>!u.Enemy && u.Id==1).Weapon==189,
            "Repairing the broken weapon (clearing Broken flag) restores full Attack and combat weapon immediately");

        // 4. Live parry shield breakage & Defense update
        var shieldQ=new Quest();
        shieldQ.Inventory.Worn[5]=new(177,1,0,0); // Buckler (+Defense, classic 15)
        int defWithShield=shieldQ.Inventory.Defense;
        int bucklerDef=Items.Get(177).Defense;
        var shieldFight=new CombatBattle(shieldQ,30,CombatDifficulty.Hard,77);
        var shieldHero=shieldFight.Units.Single(u=>!u.Enemy && u.Id==1);
        int combatDefBefore=shieldHero.Defense;
        Check(shieldHero.BreakWornSlot(5)?.Id==177 && (shieldHero.Worn[5].Flags&2)!=0 &&
              shieldHero.Defense==combatDefBefore-bucklerDef && shieldQ.Inventory.Defense==defWithShield-bucklerDef,
            "Breaking a worn shield sets Broken flag and removes its Defense bonus in combat and inventory");

        // 5. Spell casting chance across Story / Normal / Hard (unit + live CombatBattle)
        Check(PartyVitals.SpellCastChance(40,CombatDifficulty.Story)==100 &&
              PartyVitals.SpellCastChance(40,CombatDifficulty.Original)==70 &&
              PartyVitals.SpellCastChance(40,CombatDifficulty.Hard)==40 &&
              PartyVitals.SpellCastChance(0,CombatDifficulty.Story)==100 &&
              PartyVitals.SpellCastChance(0,CombatDifficulty.Original)==50 &&
              PartyVitals.SpellCastChance(0,CombatDifficulty.Hard)==0,
            "Party SpellCastChance gives 100% on Story, halfway on Normal, and exact skill on Hard");
        var castQ=new Quest();
        castQ.Party.Join(10); // Nelvin
        castQ.Vitals.Reward(10,"Skill","Decrease",9,65535,false); // UseMagic = 0
        castQ.Vitals.Reward(10,"MaxHitPoints","Increase",0,5000,false);
        castQ.Vitals.Reward(10,"MaxSpellPoints","Increase",0,1000,false);
        castQ.Vitals.Rest(10,100);
        int CountCastSuccess(CombatDifficulty diff,int rounds)
        {
            var cb=new CombatBattle(castQ,30,diff,101);
            var m=cb.Units.Single(u=>!u.Enemy && u.Id==10);
            var e=cb.At(14)!;
            e.Hp=100000;
            int ok=0;
            for (int r=0;r<rounds && cb.Outcome==CombatOutcome.Ongoing;r++)
            {
                m.Hp=m.MaxHp;
                m.Sp=m.MaxSp;
                cb.SetOrder(m,CombatOrderKind.Cast,e.Cell,106);
                cb.ResolveRound();
                if (cb.LastBeats.Any(bt=>bt.Actor==m && bt.Kind==CombatOrderKind.Cast && !bt.SpellFailed)) ok++;
            }
            return ok;
        }
        int storyCasts=CountCastSuccess(CombatDifficulty.Story,12);
        int normalCasts=CountCastSuccess(CombatDifficulty.Original,30);
        int hardCasts=CountCastSuccess(CombatDifficulty.Hard,12);
        Check(storyCasts==12 && hardCasts==0 && normalCasts>5 && normalCasts<25,
            $"Live combat casting at 0 UseMagic: Story={storyCasts}/12, Normal={normalCasts}/30 (~50%), Hard={hardCasts}/12");

        // 6. Hero 2nd APR at Level 16, Egil APR fix, mid-campaign save sync, & LevelUpNotice queue
        var progQ=new Quest();
        progQ.Party.Appearance=new HeroAppearance("Lyra","Female",38);
        progQ.Party.Join(8); // Egil
        progQ.Vitals.ClearPendingLevelUps();
        Check(progQ.Vitals.Development(1).Level==1 && progQ.Vitals.Development(1).Apr==1,
            "Hero starts at Level 1 with 1 APR");
        progQ.Vitals.Reward(1,"Level","Increase",0,14,false); // 1 -> 15
        var lv15Notices=progQ.Vitals.DrainLevelUps();
        Check(progQ.Vitals.Level(1)==15 && progQ.Vitals.Development(1).Apr==1 &&
              lv15Notices.Length==1 && lv15Notices[0].Name=="Lyra" && lv15Notices[0].OldLevel==1 && lv15Notices[0].NewLevel==15 &&
              lv15Notices[0].OldApr==1 && lv15Notices[0].NewApr==1 && lv15Notices[0].HpGain>0 && lv15Notices[0].TpGain>0 &&
              !progQ.Vitals.HasPendingLevelUps,
            "Leveling Hero 1 -> 15 keeps 1 APR and emits LevelUpNotice with custom hero name");
        progQ.Vitals.Reward(1,"Level","Increase",0,1,false); // 15 -> 16
        var lv16Notices=progQ.Vitals.DrainLevelUps();
        Check(progQ.Vitals.Level(1)==16 && progQ.Vitals.Development(1).Apr==2 &&
              progQ.Vitals.BattleProfile(CombatBattle.Profiles[1]).Apr==2 &&
              lv16Notices.Length==1 && lv16Notices[0].OldLevel==15 && lv16Notices[0].NewLevel==16 &&
              lv16Notices[0].OldApr==1 && lv16Notices[0].NewApr==2,
            "Hero gains 2nd attack per round at exactly Level 16 and reports APR 1 -> 2 in LevelUpNotice");
        // Verify Egil reaches 2 APR at Level 6 (Advanced) or Level 5 (Original)
        int egilAprTarget=CampaignEdition.Advanced ? 6 : 5;
        progQ.Vitals.Reward(8,"Level","Increase",0,egilAprTarget-1,false);
        var egilNotices=progQ.Vitals.DrainLevelUps();
        Check(progQ.Vitals.Level(8)==egilAprTarget && progQ.Vitals.Development(8).Apr==2 &&
              egilNotices.Length==1 && egilNotices[0].OldApr==1 && egilNotices[0].NewApr==2,
            $"Egil reaches 2 APR at Level {egilAprTarget} with fixed 1 + level/aprLevels formula");
        // Existing mid-campaign save with Hero at Level 16 and stale Apr=1 auto-syncs to Apr=2
        var staleSaved=progQ.Vitals.Capture();
        staleSaved[1]=staleSaved[1] with { Development=staleSaved[1].Development! with { Apr=1 } };
        progQ.Vitals.Restore(staleSaved);
        Check(!progQ.Vitals.HasPendingLevelUps && progQ.Vitals.Development(1).Apr==2 &&
              progQ.Vitals.BattleProfile(CombatBattle.Profiles[1]).Apr==2,
            "Existing Level 16+ saves with stale Apr=1 immediately receive 2 APR on load without fake level-up popups");

        // Coalescing multiple XP rewards & combat victory LevelUpNotice emission
        var xpQ=new Quest();
        xpQ.Vitals.Reward(1,"Experience","Increase",0,200,false);
        xpQ.Vitals.Reward(1,"Experience","Increase",0,500,false);
        var coalesced=xpQ.Vitals.DrainLevelUps();
        Check(coalesced.Length==1 && coalesced[0].OldLevel==1 && coalesced[0].NewLevel==xpQ.Vitals.Level(1) && coalesced[0].NewLevel>=3,
            "Multiple XP rewards before drain coalesce into a single LevelUpNotice per member");
        var vicQ=new Quest();
        var vicBattle=new CombatBattle(vicQ,30,CombatDifficulty.Original,9);
        vicBattle.Win();
        vicQ.Vitals.Record(vicBattle);
        Check(vicQ.Vitals.HasPendingLevelUps && vicQ.Vitals.PeekLevelUps()[0].MemberId==1 &&
              vicQ.Vitals.PeekLevelUps()[0].NewLevel>1,
            "Combat victory Record(battle) enqueues LevelUpNotice for leveled party survivors");
    }

    static void CheckV041PlaytestFixes()
    {
        static void Check(bool success,string detail)
        {
            if (!success) throw new InvalidOperationException(detail);
            GD.Print("  "+detail);
        }

        // Item #3: Auto-Battle preserves already-given manual Round-1 orders without Advance() wiping them,
        // fills unassigned companions without colliding with manual Move destinations, and transitions into
        // normal Auto-Battle from Round 2 onward (clearing Round-1 manual Cast/Parry so melee fighters engage).
        var abQ=new Quest();
        abQ.Party.Join(8);  // Egil (melee)
        abQ.Party.Join(9);  // Selena (ranged bow)
        abQ.Party.Join(10); // Nelvin (caster)
        abQ.Vitals.Reward(10,"Skill","Fill",9,0,false); // Max UseMagic
        abQ.Vitals.Reward(10,"MaxAttribute","Increase",3,200,false);
        abQ.Vitals.Reward(10,"Attribute","Increase",3,200,false); // High Speed so Nelvin casts before lizard walks
        abQ.Vitals.Reward(9,"MaxAttribute","Increase",3,200,false);
        abQ.Vitals.Reward(9,"Attribute","Increase",3,200,false);  // High Speed so Selena shoots before lizard walks
        abQ.Vitals.Reward(10,"MaxSpellPoints","Increase",0,200,false);
        abQ.Vitals.Rest(10,100);

        var ab=new CombatBattle(abQ,1,CombatDifficulty.Story,17);
        var abHero=ab.Units.Single(u=>!u.Enemy && u.Id==1);
        var abEgil=ab.Units.Single(u=>!u.Enemy && u.Id==8);
        var abSelena=ab.Units.Single(u=>!u.Enemy && u.Id==9);
        var abNelvin=ab.Units.Single(u=>!u.Enemy && u.Id==10);
        foreach (var e in ab.Units.Where(u=>u.Enemy)) e.Hp=5000;
        var lizard=ab.At(8)!;
        int moveCell=Enumerable.Range(18,12).First(c=>ab.CanOrder(abEgil,CombatOrderKind.Move,c));
        Check(ab.CanAdvance && lizard.Enemy,"Out-of-range group 1 starts with CanAdvance=true for manual+Auto-Battle test");
        Check(ab.SetOrder(abNelvin,CombatOrderKind.Cast,lizard.Cell,106) &&
              ab.SetOrder(abSelena,CombatOrderKind.Attack,lizard.Cell) &&
              ab.SetOrder(abEgil,CombatOrderKind.Move,moveCell) &&
              abHero.Order==null,
            "Player assigns manual Cast (Nelvin), Attack (Selena), and Move (Egil), leaving Hero unassigned");

        ab.PlanAutoOrders(preserveManualOrders:true);
        Check(ab.CanAdvance &&
              abNelvin.Order is {Kind:CombatOrderKind.Cast,SpellId:106,TargetCell:8} &&
              abSelena.Order is {Kind:CombatOrderKind.Attack,TargetCell:8} &&
              abEgil.Order is {Kind:CombatOrderKind.Move} && abEgil.Order.TargetCell==moveCell &&
              abHero.Order!=null && (abHero.Order.Kind!=CombatOrderKind.Move || abHero.Order.TargetCell!=moveCell),
            "Round-1 PlanAutoOrders(preserveManualOrders:true) skips Advance(), preserves all manual orders, and auto-fills Hero without colliding with Egil's Move cell");

        ab.ResolveRound();
        Check(ab.LastBeats.Any(bt=>bt.Actor==abNelvin && bt.Kind==CombatOrderKind.Cast && bt.SpellId==106) &&
              ab.LastBeats.Any(bt=>bt.Actor==abSelena && bt.Kind==CombatOrderKind.Attack) &&
              abEgil.Cell==moveCell,
            $"Round 1 executes all three preserved manual orders cleanly (egilCell={abEgil.Cell}/{moveCell}, beats={string.Join(" | ",ab.LastBeats.Select(bt=>bt.Text))})");

        // Round 2 (normal Auto-Battle): releases Round-1 Cast/Parry and advances so melee fighters attack.
        ab.PlanAutoOrders(preserveManualOrders:false);
        Check(!ab.CanAdvance && abNelvin.Order?.Kind!=CombatOrderKind.Cast &&
              (abHero.Order?.Kind==CombatOrderKind.Attack || abEgil.Order?.Kind==CombatOrderKind.Attack),
            $"Round-2 PlanAutoOrders(preserveManualOrders:false) releases Round-1 manual Cast/Parry, advances formation, and engages melee (canAdv={ab.CanAdvance}, nelvin={abNelvin.Order?.Kind}, hero={abHero.Order?.Kind}, egil={abEgil.Order?.Kind})");

        // When NO manual orders were assigned before toggling Auto-Battle, Round 1 still advances immediately.
        var noManualQ=new Quest();
        noManualQ.Party.Join(8);
        var noManual=new CombatBattle(noManualQ,1,CombatDifficulty.Original,17);
        var noManualEgil=noManual.Units.Single(u=>!u.Enemy && u.Id==8);
        Check(noManual.CanAdvance && noManualEgil.Order==null,"No-manual-orders fight starts with CanAdvance=true");
        noManual.PlanAutoOrders(preserveManualOrders:true);
        Check(!noManual.CanAdvance && noManualEgil.Order?.Kind==CombatOrderKind.Attack,
            "PlanAutoOrders(preserveManualOrders:true) with no manual orders still advances immediately on Round 1");

        // Item #2: ExplorerPreferences.LevelUpPopup defaults to true and persists cleanly under [gameplay] level_up_popup.
        const string tempPrefPath="user://check-levelup-pref.cfg";
        string absPrefPath=ProjectSettings.GlobalizePath(tempPrefPath);
        bool savedGlobalFunds=InventoryState.UseGlobalFunds;
        try
        {
            if (System.IO.File.Exists(absPrefPath)) System.IO.File.Delete(absPrefPath);
            var fresh=new ExplorerPreferences(tempPrefPath);
            Check(fresh.LevelUpPopup,"ExplorerPreferences.LevelUpPopup defaults to true");
            fresh.LevelUpPopup=false;
            Check(fresh.Save()==Error.Ok,"ExplorerPreferences saves LevelUpPopup=false cleanly");
            var reloadedOff=new ExplorerPreferences(tempPrefPath);
            Check(!reloadedOff.LevelUpPopup,"ExplorerPreferences reloads LevelUpPopup=false from [gameplay] level_up_popup");
            reloadedOff.LevelUpPopup=true;
            Check(reloadedOff.Save()==Error.Ok && new ExplorerPreferences(tempPrefPath).LevelUpPopup,
                "ExplorerPreferences round-trips LevelUpPopup back to true cleanly");
        }
        finally
        {
            InventoryState.UseGlobalFunds=savedGlobalFunds;
            if (System.IO.File.Exists(absPrefPath)) System.IO.File.Delete(absPrefPath);
        }
    }
}
