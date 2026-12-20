using System;
using System.Linq;
using Godot;

internal static class CombatMoraleCheck
{
    static void Check(bool success,string detail)
    {
        if(!success) throw new InvalidOperationException(detail);
        GD.Print("  "+detail);
    }

    internal static void Run()
    {
        var q=new Quest();
        CheckOpeningStats(q);
        static Random BanditRolls(int seed)
        {
            var random=new Random(seed);
            for(int i=0;i<3*20;i++) random.Next();
            return random;
        }
        var solo=new CombatBattle(q,17,CombatDifficulty.Original,0);
        var bandit=solo.Units.First(u=>u.Enemy);
        var hero=solo.Units.Single(u=>!u.Enemy);
        bandit.Hp=3;
        Check(bandit.Morale==50 && solo.RelativeDamageEfficiency()==50 && solo.RetreatChance(bandit,50)==0 &&
            solo.RetreatChance(bandit,54)==1,"A lone bandit at 3/9 HP holds at equal fear and morale, and rolls only for positive excess");
        hero.TrackDamage(10); hero.TrackDamage(4); bandit.TrackDamage(5);
        Check(hero.AverageHitDamage==7 && solo.RelativeDamageEfficiency()==70,"Round damage efficiency uses each remaining fighter's mean successful hit");

        var mob=new CombatBattle(q,13,CombatDifficulty.Original,1);
        var robbers=mob.Units.Where(u=>u.Enemy).ToArray();
        robbers[0].Hp=1;
        Check(mob.RetreatChance(robbers[0],50)==1,"Two standing companions reduce a wounded bandit's flight chance to 1 percent");
        robbers[1].Hp=0;
        Check(mob.RetreatChance(robbers[0],50)==21,"One fallen companion raises the same chance to 21 percent");
        robbers[2].Fled=true;
        Check(mob.RetreatChance(robbers[0],50)==41 && mob.RetreatChance(robbers[0],100)==50,
            "An escaped companion counts as absent; fear caps at 100 against morale 50");
        robbers[0].Conditions=CombatCondition.Crazy;
        Check(mob.RetreatChance(robbers[0],100)==0,"Madness prevents voluntary retreat");
        robbers[0].Conditions|=CombatCondition.Panic;
        Check(mob.RetreatChance(robbers[0],0)==100,"Fear overrides madness for an ordinary monster");
        foreach(int group in new[]{30,84})
        {
            var bossBattle=new CombatBattle(q,group,CombatDifficulty.Original,0);
            var boss=bossBattle.Units.First(u=>u.Enemy && (u.Source.Flags&4)!=0);
            boss.Hp=1; boss.Conditions|=CombatCondition.Panic;
            Check(bossBattle.RetreatChance(boss,100)==0,boss.Name+" cannot flee even at one HP under Fear");
        }

        foreach(int roll in new[]{49,50})
        foreach(var difficulty in Enum.GetValues<CombatDifficulty>())
        {
            int seed=Enumerable.Range(0,2000).First(s=>BanditRolls(s).Next(100)==roll);
            var test=new CombatBattle(q,13,difficulty,seed);
            var bandits=test.Units.Where(u=>u.Enemy).ToArray();
            bandits[0].Cell=0; bandits[0].Hp=1; bandits[1].Hp=0; bandits[2].Hp=0;
            test.Units.Single(u=>!u.Enemy).TrackDamage(20);
            test.ResolveRound();
            Check(bandits[0].Fled==(roll<50) && (test.Outcome==CombatOutcome.Victory)==(roll<50),
                $"{difficulty} uses the native strict 50 percent threshold for an unpanicked bandit rolling {roll}");
        }

        var spiderBattle=new CombatBattle(q,2,CombatDifficulty.Original,9);
        var spider=spiderBattle.Units.First(u=>u.Enemy);
        hero=spiderBattle.Units.Single(u=>!u.Enemy);
        spider.Cell=14; hero.Cell=20; spider.Conditions=CombatCondition.Panic;
        Check(spiderBattle.SetOrder(hero,CombatOrderKind.Attack,14),"A standing order aims at the fast spider before it decides to run");
        spiderBattle.ResolveRound();
        Check(spider.Cell==2 && !spider.Fled && hero.Order==null,"The speed-90 spider retreats two rows straight back and breaks the invalid sword order");
        spiderBattle.ResolveRound();
        Check(spider.Fled && spiderBattle.Outcome==CombatOutcome.Victory && spiderBattle.Experience==20,
            "The spider exits from its rear row on the following round for full group XP");
        var blocked=new CombatBattle(q,13,CombatDifficulty.Original,1);
        var trapped=blocked.Units.Where(u=>u.Enemy).ToArray();
        trapped[0].Cell=6; trapped[0].Conditions=CombatCondition.Panic;
        trapped[1].Cell=0; trapped[2].Cell=1;
        trapped[1].Conditions=trapped[2].Conditions=CombatCondition.Sleep;
        blocked.ResolveRound();
        Check(trapped[0].Cell==6 && !trapped[0].Fled,"A cornered, speed-18 bandit stays on the battlefield when both rear destinations are occupied");
        trapped[2].Conditions=CombatCondition.Petrified;
        trapped[1].Hp=0;
        trapped[0].Conditions|=CombatCondition.Lamed;
        blocked.ResolveRound();
        Check(trapped[0].Cell==6 && !trapped[0].Fled,"Paralysis stops a panicked enemy from taking an open escape route");
        trapped[0].Conditions&=~CombatCondition.Lamed;
        blocked.ResolveRound();
        Check(trapped[0].Cell==0 && !trapped[0].Fled,"The slower monster retreats one row when its route reopens");
        blocked.ResolveRound();
        Check(trapped[0].Fled && blocked.Outcome==CombatOutcome.Ongoing,"Escaping leaves a petrified ally on the field and the encounter continues");

        var flanking=new CombatBattle(q,13,CombatDifficulty.Original,0);
        var flankers=flanking.Units.Where(u=>u.Enemy).ToArray();
        flankers[0].Cell=6; flankers[0].Conditions=CombatCondition.Panic;
        flankers[1].Cell=0; flankers[2].Cell=4;
        flankers[1].Conditions=flankers[2].Conditions=CombatCondition.Sleep;
        flanking.ResolveRound();
        Check(flankers[0].Cell==1,"A fleeing monster takes the available diagonal when its own column is blocked");

        var collision=new CombatBattle(q,3,CombatDifficulty.Original,0);
        var spiders=collision.Units.Where(u=>u.Enemy).OrderByDescending(u=>u.Source.Speed).ToArray();
        spiders[0].Cell=8; spiders[1].Cell=14;
        spiders[0].Conditions=spiders[1].Conditions=CombatCondition.Panic;
        collision.ResolveRound();
        string blockedLine=GameText.F($"{spiders[1].Name}'s escape route is blocked.");
        Check(spiders[0].Cell==2 && spiders[1].Cell==14 &&
            collision.LastBeats.Any(b=>b.Actor==spiders[1] && b.Text==blockedLine),
            "Two spiders pick the same straight retreat square; the second reports a blocked route and stays put");

        int twoRolls=Enumerable.Range(0,2000).First(s=>{var r=BanditRolls(s);return r.Next(100)<50 && r.Next(100)<50;});
        var natural=new CombatBattle(q,13,CombatDifficulty.Original,twoRolls);
        var runners=natural.Units.Where(u=>u.Enemy).ToArray();
        runners[1].Hp=runners[2].Hp=0;
        runners[0].Cell=8; runners[0].Hp=1;
        natural.Units.Single(u=>!u.Enemy).TrackDamage(20);
        natural.ResolveRound();
        Check(runners[0].Cell==2 && !runners[0].Fled,"An unpanicked wounded bandit runs toward its own rear edge after losing its allies");
        natural.ResolveRound();
        Check(runners[0].Fled && natural.Outcome==CombatOutcome.Victory,"The bandit rolls morale again next round before leaving the field");

        q.Party.Join(8);
        foreach(bool running in new[]{false,true})
        {
            var close=new CombatBattle(q,2,CombatDifficulty.Original,0);
            var companions=close.Units.Where(u=>!u.Enemy).ToArray();
            companions[0].Cell=24; companions[1].Cell=25;
            var enemy=close.Units.First(u=>u.Enemy); enemy.Cell=3;
            if(running) { enemy.Cell=10; enemy.Conditions=CombatCondition.Panic; }
            close.ResolveRound();
            Check(companions.All(u=>u.Cell/6==(running ? 4 : 3)),running ?
                "A monster trying to flee suppresses the automatic group advance" :
                "Confident monsters can close the gap when multiple allies stand in the rear rank");
        }
        var mixed=new CombatBattle(q,13,CombatDifficulty.Original,33);
        hero=mixed.Units.Single(u=>!u.Enemy && u.Id==1);
        hero.Cell=24;
        var foes=mixed.Units.Where(u=>u.Enemy).ToArray();
        foes[0].Cell=0; foes[0].Conditions=CombatCondition.Panic|CombatCondition.Lamed;
        foes[1].Hp=foes[2].Hp=0;
        Check(mixed.SetOrder(hero,CombatOrderKind.Flee),"A party member can choose to leave from the opposite rear edge");
        mixed.ResolveRound();
        foes[0].Conditions&=~CombatCondition.Lamed;
        mixed.ResolveRound();
        q.Vitals.Record(mixed);
        // Group 13 has three bandits. Advanced gives each one ration and 50 XP,
        // while Original gives three rations and 45 XP. Only two leave loot.
        int rations=CampaignEdition.Advanced ? 2 : 6;
        int experience=CampaignEdition.Advanced ? 150 : 135;
        Check(mixed.Outcome==CombatOutcome.Victory && foes[0].Fled && mixed.Gold==110 && mixed.Food==rations &&
            mixed.Loot.Where(s=>s.Id==182).Sum(s=>s.Amount)==2 && q.Vitals.Current(1).BattleExperience==0 &&
            q.Vitals.Current(8).BattleExperience==experience,
            "Escaped enemies keep their belongings; only the ally who stayed receives the full three-bandit XP");
        var leave=new CombatBattle(new Quest(),13,CombatDifficulty.Original,0);
        var last=leave.Units.Single(u=>!u.Enemy); last.Cell=19; last.Conditions=CombatCondition.Panic;
        leave.Units.First(u=>u.Enemy).Hp=0;
        leave.ResolveRound();
        Check(last.Cell==25 && !last.Fled,"A frightened adventurer first moves to the party's rear row");
        leave.ResolveRound();
        Check(last.Fled && leave.Outcome==CombatOutcome.Retreat && leave.Experience==0 && leave.Loot.Count==0 && leave.Gold==0,
            "Losing the last party member to flight ends the encounter with no victory, loot or XP");
    }

    static void CheckOpeningStats(Quest q)
    {
        // Published Ambermoon.Random draws modulo ten, from its initial state and four draws later.
        // tools/combat/extract.ps1 -SampleOpenings executes the actual 1.2.0 initializer at both offsets.
        int[] digits=[6,9,2,3,9,4,3,5,5,0,5,3,8,3,2,5,1,9,9,9,5,8,0,2];
        CombatProfile Sample(int id,int offset)
        {
            var source=CombatBattle.Data.Monsters.Single(m=>m.Id==id);
            return CombatBattle.RollMonsterStats(source,()=>digits[offset++]);
        }
        var full=Sample(9,0); var wounded=Sample(9,4);
        Check(full.Hp==9 && wounded.Hp==8 && full.MaxHp==9 && wounded.MaxHp==9 && full.Speed==17 && wounded.Speed==18,
            "The release's capped 104 roll opens the bandit at 9/9; a 95 roll opens at 8/9");
        var chief=Sample(10,0); var drek=Sample(30,4); var machine=Sample(72,4);
        Check(chief.AttackSkill==60 && chief.Parry==38 && drek.Cast==104 && drek.Hp==104 && drek.MaxHp==110 &&
            drek.Sp==160 && drek.MaxSp==165 && machine.Hp==2633 && machine.Parry==83 && machine.Critical==3 && machine.AntiMagic==19,
            "The published DLL and Godot agree on equipped monsters' HP, SP, combat skills, anti-magic and equipment bonuses");
        var lizard=CombatBattle.Data.Monsters.Single(m=>m.Id==12); var swift=Sample(12,4);
        Check(Sample(12,0).Speed==78 && swift.Speed==80 && lizard.Speed==80 && lizard.Hp==(CampaignEdition.Advanced?28:45) &&
            swift.Attack==lizard.Attack && swift.Defense==lizard.Defense && swift.Morale==lizard.Morale,
            "Independent opening speed rolls cross the two-row retreat threshold and preserve authored damage, defense and morale");
        var pair=new CombatBattle(q,19,CombatDifficulty.Original,9);
        var slower=pair.At(1)!; var faster=pair.At(10)!;
        slower.Cell=13; faster.Cell=16; slower.Conditions=faster.Conditions=CombatCondition.Panic;
        pair.ResolveRound();
        Check(slower.Source.Speed==79 && faster.Source.Speed==80 && slower.Cell==7 && faster.Cell==4,
            "Two lizards in the same encounter roll speeds 79 and 80 and actually retreat one and two rows respectively");
        var a=new CombatBattle(q,17,CombatDifficulty.Original,3).Units.First(u=>u.Enemy);
        var b=new CombatBattle(q,17,CombatDifficulty.Original,16).Units.First(u=>u.Enemy);
        Check(a.Hp==8 && b.Hp==9 && a.MaxHp==9 && b.MaxHp==9 && CombatBattle.Data.Monsters.Single(m=>m.Id==9).Hp==9,
            "Two ordinary encounters use the battle RNG and leave the shared bandit profile untouched");
    }
}
