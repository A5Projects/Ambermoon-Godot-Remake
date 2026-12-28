using System;
using System.Linq;

[Flags]
internal enum CombatCondition
{
    None=0, Irritated=1, Crazy=2, Sleep=4, Panic=8, Blind=16, Drugged=32, Exhausted=64, Fleeing=128,
    Lamed=256, Poisoned=512, Petrified=1024, Diseased=2048, Aging=4096, DeadCorpse=8192, DeadAshes=16384, DeadDust=32768
}

internal sealed record MemberDevelopment(int Level,int Experience,int HpGain,int SpGain,int Slp,int Tp,int Apr,int Mastery,
    int Flags,int AttackGain,int DefenseGain,int MagicAttackGain,int MagicDefenseGain,int[] Attributes,int[] MaxAttributes,
    int[] Skills,int[] MaxSkills,int[] Spells,int Languages,int Portrait=-1);

internal sealed record LevelUpNotice(int MemberId,string Name,int OldLevel,int NewLevel,
    int HpGain,int SpGain,int SlpGain,int TpGain,int OldApr,int NewApr);

internal sealed partial class PartyVitals
{
    const CombatCondition Dead=CombatCondition.DeadCorpse|CombatCondition.DeadAshes|CombatCondition.DeadDust;

    internal static int AprLevelsFor(int id,CombatGrowth g)=>id==1 ? 16 : g.AprLevels;
    internal static int MinAprForLevel(int id,int level,CombatGrowth g)
    {
        int aprLevels=AprLevelsFor(id,g);
        return aprLevels<=0 ? 1 : 1+level/aprLevels;
    }

    static MemberDevelopment Initial(CombatProfile member)
    {
        var g=member.Growth!;
        int apr=Math.Max(member.Apr,MinAprForLevel(member.Id,member.Level,g));
        return new(member.Level,g.Experience,0,0,g.Slp,g.Tp,apr,g.Mastery,member.Flags,0,0,0,0,
            g.Attributes,g.MaxAttributes,g.Skills,g.MaxSkills,member.Spells,g.Languages);
    }

    internal CombatVitals Current(int id)
    {
        var member=CombatBattle.Profiles[id];
        var state=Get(id)??new(member.Hp,member.Sp,Conditions:(CombatCondition)member.Conditions);
        if (state.Development!=null)
        {
            int minApr=MinAprForLevel(id,state.Development.Level,member.Growth!);
            return state.Development.Apr<minApr
                ? state with {Development=state.Development with {Apr=minApr}}
                : state;
        }
        var fresh=state with {Development=Initial(member)};
        // Earlier saves stored combat XP without level-up effects. Apply those levels once,
        // with reproducible gains until the migrated member is written to the next checkpoint.
        int legacy=id==1 ? _pack.EarnedExperience : state.BattleExperience;
        return legacy<=0 ? fresh : Gain(id,fresh,legacy,new Random(7919*id+legacy),0,null,out _);
    }
    internal MemberDevelopment Development(int id)=>Current(id).Development!;
    internal int Level(int id)=>Development(id).Level;
    internal int MaxHp(int id)=>Math.Max(1,(id==1 ? _pack.MaxHp : CombatBattle.Profiles[id].MaxHp+ItemChange(id,i=>i.Hp))+Development(id).HpGain);
    internal int MaxSp(int id)=>Math.Max(0,(id==1 ? _pack.MaxSp : CombatBattle.Profiles[id].MaxSp+ItemChange(id,i=>i.Sp))+Development(id).SpGain);
    internal int Attribute(int id,int index)=>Development(id).Attributes[index]+EquipmentBonus(id,g=>g.Attr==index ? g.AttrValue : 0);
    internal int Skill(int id,int index)=>Math.Max(0,Development(id).Skills[index]+EquipmentBonus(id,g=>g.Skill==index ? g.SkillValue : 0)
        -EquipmentBonus(id,g=>(g.Penalty1==index ? g.Value1 : 0)+(g.Penalty2==index ? g.Value2 : 0),false));
    int EquipmentBonus(int id,Func<CombatGear,int> bonus,bool curse=true)=>EquipmentChange(id,s=>
        (s.Flags&2)==0 && CombatBattle.Equipment.TryGetValue(s.Id,out var gear) ? bonus(gear)*(curse && (s.Flags&4)!=0 ? -1 : 1) : 0);
    internal CombatProfile BattleProfile(CombatProfile p)
    {
        int id=p.Id; var d=Development(id);
        int apr=Math.Max(d.Apr,MinAprForLevel(id,d.Level,p.Growth!));
        bool exhausted=(Current(id).Conditions & CombatCondition.Exhausted)!=0;
        int Scale(int v)=>exhausted ? Math.Max(1,v/2) : v;
        return p with {Level=d.Level,MaxHp=MaxHp(id),MaxSp=MaxSp(id),Apr=apr,Spells=d.Spells,Flags=d.Flags,
            Attack=(id==1 ? _pack.Damage : p.Attack+ItemChange(id,i=>i.Damage))+d.AttackGain,
            Defense=(id==1 ? _pack.Defense : p.Defense+ItemChange(id,i=>i.Defense))+d.DefenseGain,
            MagicAttack=p.MagicAttack+d.MagicAttackGain+EquipmentBonus(id,g=>g.Attack),
            MagicDefense=p.MagicDefense+d.MagicDefenseGain+EquipmentBonus(id,g=>g.Defense),
            Strength=Attribute(id,0),Speed=Scale(Attribute(id,3)),Stamina=Attribute(id,4),AntiMagic=Attribute(id,7),
            AttackSkill=Scale(Skill(id,0)),Parry=Scale(Skill(id,1)),Critical=Scale(Skill(id,3)),Cast=Scale(Skill(id,9))};
    }
    // Immersive Edition Advanced benchmark: the 10 original playable companions use original base level-up gains.
    static (int Hp,int Sp,int Slp,int Tp) LevelGains(int id,CombatGrowth g)=>CampaignEdition.Advanced ? id switch {
        1=>(10,8,5,6), 7=>(6,16,10,10), 8=>(16,0,0,8), 9=>(8,0,0,14), 10=>(6,16,10,10),
        11=>(6,16,10,10), 12=>(12,6,3,12), 13=>(6,16,10,10), 14=>(6,16,10,10), 15=>(14,6,3,10),
        _=>(g.Hp,g.Sp,g.Learning,g.Training)
    } : (g.Hp,g.Sp,g.Learning,g.Training);

    static CombatVitals Gain(int id,CombatVitals state,int xp,Random rng,int levels,string? memberName,out LevelUpNotice? notice)
    {
        notice=null;
        var d=state.Development!; var g=CombatBattle.Profiles[id].Growth!;
        var (baseHp,baseSp,baseSlp,baseTp)=LevelGains(id,g);
        int oldLevel=d.Level;
        int oldApr=Math.Max(d.Apr,MinAprForLevel(id,d.Level,g));
        int oldHpGain=d.HpGain, oldSpGain=d.SpGain, oldSlp=d.Slp, oldTp=d.Tp;
        d=d with {Experience=(int)Math.Clamp((long)d.Experience+xp,0,int.MaxValue),Apr=oldApr};
        int hp=state.Hp, sp=state.Sp, target=Math.Min(50,d.Level+levels);
        int Roll(int increment)=>increment*rng.Next(50,101)/100;
        while(d.Level<50 && (d.Level<target || xp>0 && d.Experience>=g.Factor*(d.Level+1)*(d.Level+2)/2))
        {
            int hpAdd=Roll(baseHp), spAdd=g.Magic ? Roll(baseSp)+d.Attributes[1]/25 : 0;
            int slp=g.Magic ? Roll(baseSlp)+d.Attributes[1]/25 : 0;
            int next=d.Level+1;
            int nextApr=Math.Max(d.Apr,MinAprForLevel(id,next,g));
            d=d with {Level=next,HpGain=d.HpGain+hpAdd,SpGain=d.SpGain+spAdd,
                Slp=Math.Min(65535,d.Slp+slp),Tp=Math.Min(65535,d.Tp+Roll(baseTp)),
                Apr=nextApr};
            if (hp>0) hp+=hpAdd;
            sp+=spAdd;
        }
        if (memberName!=null && d.Level>oldLevel)
        {
            notice=new(id,memberName,oldLevel,d.Level,
                d.HpGain-oldHpGain,d.SpGain-oldSpGain,
                d.Slp-oldSlp,d.Tp-oldTp,
                oldApr,d.Apr);
        }
        return state with {Hp=hp,Sp=sp,Development=d};
    }
    void Put(int id,CombatVitals state)
    {
        _members[id]=state;
        Changed?.Invoke();
    }
    internal bool Reward(int id,string type,string operation,int subtype,int value,bool random)
    {
        if (!CombatBattle.Profiles.ContainsKey(id)) return false;
        var s=Current(id); var d=s.Development!;
        int amount=random && value>0 ? Random.Shared.Next(1,value+1) : value;
        int Adjust(int current,int maximum)=>operation switch {
            "Increase"=>Math.Clamp(current+amount,0,maximum),"Decrease"=>Math.Clamp(current-amount,0,maximum),
            "IncreasePercentage"=>Math.Clamp(current+amount*maximum/100,0,maximum),
            "DecreasePercentage"=>Math.Clamp(current-amount*maximum/100,0,maximum),"Fill"=>maximum,_=>current };
        int Bits(int old)=>operation switch {"Add"=>old|(1<<subtype),"Remove"=>old&~(1<<subtype),"Toggle"=>old^(1<<subtype),_=>old};
        switch(type)
        {
            case "Experience":
                int signed=operation=="Decrease" ? -Math.Min(amount,d.Experience) : amount;
                s=Gain(id,s,signed,Random.Shared,0,MemberTitle(id),out var xpLevelUp);
                if(xpLevelUp!=null) EnqueueLevelUp(xpLevelUp);
                if(id==1) _pack.EarnReward("Experience",signed);
                Put(id,s); return true;
            case "Level":
                s=Gain(id,s,0,Random.Shared,operation=="Increase"?amount:0,MemberTitle(id),out var directLevelUp);
                if(directLevelUp!=null) EnqueueLevelUp(directLevelUp);
                Put(id,s); return true;
            case "HitPoints":
                s=s with {Hp=Adjust(s.Hp,MaxHp(id))};
                if(s.Hp==0) s=s with {Conditions=s.Conditions|CombatCondition.DeadCorpse};
                break;
            case "SpellPoints": s=s with {Sp=Adjust(s.Sp,MaxSp(id))}; break;
            case "MaxHitPoints": d=d with {HpGain=d.HpGain+(operation.StartsWith("Increase",StringComparison.Ordinal) ? amount : 0)}; break;
            case "MaxSpellPoints": d=d with {SpGain=d.SpGain+(operation.StartsWith("Increase",StringComparison.Ordinal) ? amount : 0)}; break;
            case "SpellLearningPoints":
                int learning=Adjust(d.Slp,65535);
                if(id==1) _pack.EarnReward(type,learning-d.Slp);
                d=d with {Slp=learning}; break;
            case "TrainingPoints": d=d with {Tp=Adjust(d.Tp,65535)}; break;
            case "Damage": d=d with {AttackGain=Adjust(CombatBattle.Profiles[id].Attack+d.AttackGain,32767)-CombatBattle.Profiles[id].Attack}; break;
            case "Defense": d=d with {DefenseGain=Adjust(CombatBattle.Profiles[id].Defense+d.DefenseGain,32767)-CombatBattle.Profiles[id].Defense}; break;
            case "MagicWeaponLevel": d=d with {MagicAttackGain=Adjust(CombatBattle.Profiles[id].MagicAttack+d.MagicAttackGain,32767)-CombatBattle.Profiles[id].MagicAttack}; break;
            case "MagicArmorLevel": d=d with {MagicDefenseGain=Adjust(CombatBattle.Profiles[id].MagicDefense+d.MagicDefenseGain,32767)-CombatBattle.Profiles[id].MagicDefense}; break;
            case "AttacksPerRound": d=d with {Apr=Math.Max(1,Adjust(d.Apr,255))}; break;
            case "Attribute": case "MaxAttribute": case "Skill": case "MaxSkill":
                bool attribute=type.EndsWith("Attribute",StringComparison.Ordinal), max=type.StartsWith("Max",StringComparison.Ordinal);
                int[] values=attribute ? d.Attributes : d.Skills, limits=attribute ? d.MaxAttributes : d.MaxSkills;
                if((uint)subtype>=values.Length) return false;
                if(max)
                {
                    limits=(int[])limits.Clone();
                    if(operation.StartsWith("Increase",StringComparison.Ordinal)) limits[subtype]+=amount;
                }
                else { values=(int[])values.Clone(); values[subtype]=Adjust(values[subtype],limits[subtype]); }
                d=attribute ? d with {Attributes=values,MaxAttributes=limits} : d with {Skills=values,MaxSkills=limits};
                break;
            case "Conditions":
                var previous=s.Conditions; var after=(CombatCondition)Bits((int)previous);
                s=s with {Conditions=after,Hp=(after&Dead)!=0 ? 0 : (previous&Dead)!=0 ? 1 : s.Hp}; break;
            case "UsableSpellTypes": d=d with {Mastery=Bits(d.Mastery)}; break;
            case "Languages": d=d with {Languages=Bits(d.Languages)}; break;
            case "ChangePortrait": d=d with {Portrait=value}; break;
            case "EmpowerSpells": if(value is >=0 and <3) d=d with {Flags=d.Flags|(16<<value)}; break;
            case "Spells":
                int school=Array.FindIndex(new[]{1,2,4,8},bit=>(d.Mastery&bit)!=0);
                int spell=30*school+subtype;
                if(school<0 || !CombatBattle.Spellbook.ContainsKey(spell)) return false;
                var list=d.Spells.ToHashSet();
                if(operation=="Remove" || operation=="Toggle" && list.Contains(spell)) list.Remove(spell); else list.Add(spell);
                d=d with {Spells=list.Order().ToArray()}; break;
            default: return false;
        }
        Put(id,s with {Development=d}); return true;
    }
    internal bool Trap(int id,string ailment,int baseDamage)
    {
        var state=Current(id);
        if(state.Hp==0 || Random.Shared.Next(100)<Attribute(id,6)) return false;
        var condition=ailment switch {"Stoned"=>CombatCondition.Drugged,"Paralyzed"=>CombatCondition.Lamed,"Dead"=>CombatCondition.DeadCorpse,
            _=>Enum.TryParse<CombatCondition>(ailment,true,out var c) ? c : CombatCondition.None};
        int hp=(condition&Dead)!=0 ? 0 : Math.Max(0,state.Hp-baseDamage-Random.Shared.Next(Math.Max(1,baseDamage/2)));
        Put(id,state with {Hp=hp,Conditions=state.Conditions|condition|(hp==0 ? CombatCondition.DeadCorpse : 0)}); return true;
    }
    internal bool ApplyExhaustion(int id)
    {
        var s=Current(id);
        if (s.Hp<=0 || (s.Conditions&(Dead|CombatCondition.Petrified|CombatCondition.Exhausted))!=0) return false;
        Put(id,s with {Conditions=s.Conditions|CombatCondition.Exhausted});
        return true;
    }

    internal void Rest(int id,int percent=100)
    {
        var s=Current(id);
        if(s.Hp==0) return;
        int hp=MaxHp(id),sp=MaxSp(id); percent=Math.Clamp(percent,0,100);
        Put(id,s with {Hp=Math.Min(hp,s.Hp+hp*percent/100),Sp=Math.Min(sp,s.Sp+sp*percent/100),Conditions=s.Conditions&~CombatCondition.Exhausted});
    }
    internal bool Heal(int id,string ailment)
    {
        var s=Current(id);
        if(!Enum.TryParse<CombatCondition>(ailment,true,out var condition) || (s.Conditions&condition)==0) return false;
        var next=s.Conditions&~condition;
        Put(id,s with {Conditions=next,Hp=(condition&Dead)!=0 && (next&Dead)==0 ? Math.Max(1,s.Hp) : s.Hp}); return true;
    }
    static readonly string[] Schools=["Healing","Alchemistic","Mystic","Destruction","Unknown1","Unknown2","Function"];
    internal static int ItemSpell(ItemDefinition item)
    {
        int school=Array.IndexOf(Schools,item.SpellSchool);
        return school<0 || item.SpellIndex==0 ? 0 : 30*school+item.SpellIndex;
    }
    internal static void UseCharge(InventorySlot[] slots,int index)
    {
        var s=slots[index]; var item=Items.Get(s.Id);
        if(s.Charges==255) return;
        int charges=Math.Max(0,(s.Charges==0 && item.Stackable ? Math.Max(1,item.InitialCharges) : s.Charges)-1);
        if(charges==0 && (item.Flags&16)!=0 && item.Stackable)
        {
            var next=s.Less(1);
            slots[index]=next.Empty ? default : next with {Charges=Math.Max(1,item.InitialCharges)};
        }
        else slots[index]=s with {Charges=charges};
    }
    bool CanCastLevitate(int id)
    {
        var s=Current(id);
        return s.Hp>0 && (s.Conditions&(CombatCondition.Irritated|CombatCondition.Drugged|CombatCondition.Petrified|Dead))==0 &&
            s.Development!.Spells.Contains(50) && s.Sp>=CombatBattle.Spellbook[50].Cost;
    }
    (bool Worn,int Index) ClimbingItem(int id)
    {
        foreach (bool worn in new[]{false,true})
        {
            var slots=ReadSlots(id,worn);
            for(int i=0;i<slots.Length;i++)
            {
                var s=slots[i];
                if (!s.Empty && (s.Flags&2)==0 && ItemSpell(Items.Get(s.Id)) is 50 or 200 &&
                    (s.Charges>0 || Items.Get(s.Id).Stackable)) return (worn,i);
            }
        }
        return (false,-1);
    }
    internal bool CanLevitate(int id)=>CanCastLevitate(id) || Current(id).Hp>0 && ClimbingItem(id).Index>=0;
    internal bool TryLevitate(int id)
    {
        var s=Current(id);
        if (CanCastLevitate(id)) { Put(id,s with {Sp=s.Sp-CombatBattle.Spellbook[50].Cost}); return true; }
        if (s.Hp==0) return false;
        var item=ClimbingItem(id);
        if(item.Index<0) return false;
        var pack=InventoryFor(id);
        UseCharge(item.Worn ? pack.Worn : pack.Bag,item.Index);
        pack.SaveMemberItems();
        if(id==1) Changed?.Invoke();
        return true;
    }
    internal Func<CombatDifficulty>? DifficultyProvider { get; set; }

    internal static int SpellCastChance(int castSkill, CombatDifficulty difficulty)
    {
        int skill = Math.Clamp(castSkill, 0, 100);
        return difficulty switch
        {
            CombatDifficulty.Story => 100,
            CombatDifficulty.Hard => skill,
            _ => 100 - (100 - skill) / 2
        };
    }

    internal int SpellLearnChance(int id, CombatDifficulty difficulty)
    {
        int readMagic = Math.Clamp(Skill(id, 8), 0, 100);
        return difficulty switch
        {
            CombatDifficulty.Story => 100,
            CombatDifficulty.Hard => readMagic,
            _ => 100 - (100 - readMagic) / 2
        };
    }

    internal string LearnScroll(int id,int bagSlot,InventoryState? from=null)
    {
        from??=_pack;
        if ((uint)bagSlot>=from.Bag.Length || from.Bag[bagSlot].Empty) return "Choose a spell scroll.";
        var item=Items.Get(from.Bag[bagSlot].Id); var s=Current(id); var d=s.Development!;
        int school=Array.IndexOf(Schools,item.SpellSchool);
        if (s.Hp==0 || (s.Conditions&CombatCondition.Petrified)!=0) return "This companion cannot read.";
        if (item.Type!="SpellScroll" || school<0 || (d.Mastery&(1<<school))==0) return "This companion cannot learn that scroll.";
        int spellId=30*school+item.SpellIndex;
        if (!CombatBattle.Spellbook.TryGetValue(spellId,out var spell)) return "This scroll is unreadable.";
        if (d.Spells.Contains(spellId)) return "This spell is already known.";
        if (d.Slp<spell.Learn) return GameText.F($"Learning {spell.Name} requires {spell.Learn} spell learning points.");
        if (!from.TakeOffered(bagSlot,item.Id)) return "The scroll cannot be used.";
        int chance=SpellLearnChance(id,DifficultyProvider?.Invoke() ?? CombatDifficulty.Original);
        bool success=chance>=100 || Random.Shared.Next(100)<chance;
        d=d with {Slp=d.Slp-spell.Learn,Spells=success ? d.Spells.Append(spellId).Order().ToArray() : d.Spells};
        Put(id,Current(id) with {Development=d});
        return success ? GameText.F($"{(_pack.ActiveParty?.Describe(id)??PartyRoster.Get(id)).Title} learned {spell.Name}.") : "The scroll crumbles. The spell was not learned.";
    }
}
