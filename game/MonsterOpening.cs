using System;

internal sealed partial class CombatBattle
{
    internal static CombatProfile RollMonsterStats(CombatProfile source,Func<int> next)
    {
        // InitializeMonster draws eight attributes, ten skills, HP and SP, including unused zero-valued stats.
        var rolls=new int[20];
        for(int i=0;i<rolls.Length;i++) rolls[i]=Math.Min(100,95+next()%10);
        int Value(int index,int cap)=>cap*rolls[index]/100;
        // CharacterValue.TotalCurrentValue adds equipment bonuses to the freshly rolled current value.
        int Stat(int index,int cap)=>Math.Max(0,Value(index,cap)+(source.OpeningBonuses?[index]??0));
        return source with {
            Strength=Stat(0,source.Strength),Speed=Stat(3,source.Speed),Stamina=Stat(4,source.Stamina),AntiMagic=Stat(7,source.AntiMagic),
            AttackSkill=Stat(8,source.AttackSkill),Parry=Stat(9,source.Parry),Critical=Stat(11,source.Critical),Cast=Stat(17,source.Cast),
            Hp=Value(18,source.MaxHp),Sp=Value(19,source.MaxSp)
        };
    }
}
