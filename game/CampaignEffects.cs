using Godot;
using System;
using System.Linq;

public sealed partial class Quest
{
    internal int GameOptions { get; set; }
    internal bool GameOption(int bit)=>(GameOptions&(1<<bit))!=0;
    internal void SetGameOption(int bit,int operation)
    {
        if ((uint)bit>=16) return;
        int mask=1<<bit;
        GameOptions=operation switch { 0=>GameOptions&~mask,1=>GameOptions|mask,2=>GameOptions^mask,_=>GameOptions };
    }

    internal void ApplyReward(string type,string operation,int subtype,int value,bool random,int target,int activeMember)
    {
        bool Eligible(int id)
        {
            var member=Vitals.Current(id);
            return type=="Conditions" && operation=="Remove" ||
                member.Hp>0 && !member.Conditions.HasFlag(CombatCondition.Petrified);
        }
        var eligible=Party.Members.Where(Eligible).ToArray();
        int[] recipients=target switch {
            0=>eligible.Where(id=>id==activeMember).ToArray(),
            1=>eligible,
            2=>eligible.Length>0 ? [eligible[Random.Shared.Next(eligible.Length)]] : [],
            3=>eligible.Where(id=>Party.Describe(id).Race=="Animal").Take(1).ToArray(),
            >=200=>eligible.Where(id=>id!=target-199).ToArray(),
            >=100=>eligible.Where(id=>id==target-99).ToArray(),
            _=>[]
        };
        foreach (int id in recipients)
        {
            if (Vitals.Reward(id,type,operation,subtype,value,random) && type=="Languages" && operation=="Add")
                Party.LearnLanguage(subtype);
        }
    }

    internal double[] BuffExpiry { get; }=new double[6];
    internal int[] BuffLevels { get; }=new int[6];
    internal int BuffLevel(int slot)=>Party.Elapsed<BuffExpiry[slot] ? BuffLevels[slot] : 0;
    internal void ActivateLightSpell(int spell)
    {
        int duration=spell switch {32=>30,33=>60,34=>120,35=>180,_=>throw new ArgumentOutOfRangeException(nameof(spell))};
        ActivateBuff(0,Math.Max(1,spell-32),duration);
    }
    internal void ActivateBuff(int slot,int level,int duration)
    {
        BuffLevels[slot]=Math.Max(BuffLevel(slot),level);
        double remaining=Math.Max(0,BuffExpiry[slot]-Party.Elapsed);
        BuffExpiry[slot]=Party.Elapsed+Math.Min(200*8,Math.Max(remaining,duration*8));
    }
    internal void ChangeBuffs(int slot,bool add,int level,int duration)
    {
        if(slot==-1)
        {
            if(!add) { ClearActiveBuffs(); return; }
            for(int i=0;i<BuffLevels.Length;i++) ActivateBuff(i,level,duration);
        }
        else if((uint)slot<BuffLevels.Length)
        {
            if(add) ActivateBuff(slot,level,duration);
            else { BuffExpiry[slot]=0; BuffLevels[slot]=0; }
        }
    }

    internal void ClearActiveBuffs()
    {
        Array.Clear(BuffExpiry);
        Array.Clear(BuffLevels);
    }
}
