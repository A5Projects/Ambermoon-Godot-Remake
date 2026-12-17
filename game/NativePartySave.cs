using System;
using System.Collections.Generic;
using System.Linq;

internal static partial class NativeSave
{
    const int Attributes=42,Skills=122,Hp=202,Sp=208,BaseDefense=214,BonusDefense=216,
        BaseAttack=218,BonusAttack=220,MagicAttack=222,MagicDefense=224,Experience=238,
        Spells=242,Weight=270,NameOffset=274,Gear=290,Bag=344;
    static readonly EditionResource<byte[][]> InitialParty=new(LoadInitialParty);
    static byte[][] LoadInitialParty()=>Records(Initial.Value.Files[Names[1]]);
    static readonly byte[] Accents=[0x81,0x82,0x83,0x84,0x85,0x87,0x88,0x8a,0x8e,0x90,0x94,0x96,0x99,0x9a,0x9b,0x9e,0xa0,0xb6,0xb4];
    const string AccentLetters="üéâäàçêèÄÉöûÖÜ¢ßáÀ'";
    internal static string NativeText(ReadOnlySpan<byte> field)
    {
        int end=field.IndexOf((byte)0);
        var chars=new char[end<0 ? field.Length : end];
        for(int i=0;i<chars.Length;i++)
        {
            int accent=Array.IndexOf(Accents,field[i]);
            chars[i]=accent>=0 ? AccentLetters[accent] : (char)field[i];
        }
        return new string(chars);
    }
    static string NativeName(byte[] r)=>NativeText(r.AsSpan(NameOffset,16));
    internal static byte NativeLetter(char letter)
    {
        int accent=AccentLetters.IndexOf(letter);
        return accent>=0 ? Accents[accent] : letter<=byte.MaxValue ? (byte)letter : (byte)'?';
    }
    static InventorySlot[] Slots(byte[] bytes,int offset,int count)
    {
        Require(bytes.Length>=offset+6*count,"Incomplete native item slots.");
        var result=new InventorySlot[count];
        for(int i=0;i<count;i++)
        {
            int pos=offset+i*6,id=Word(bytes,pos+4);
            if(id==0 || bytes[pos]==0) continue;
            Require(Items.Exists(id),"The slot contains an item from a different campaign.");
            result[i]=new(id,bytes[pos],bytes[pos+3],bytes[pos+1],bytes[pos+2]);
        }
        return result;
    }
    static void Slots(byte[] bytes,int offset,InventorySlot[] slots)
    {
        for(int i=0;i<slots.Length;i++)
        {
            int pos=offset+6*i;
            var s=slots[i];
            // Some native empty slots have a reserved hand marker or stale charge fields.
            if(s.Empty && (Word(bytes,pos+4)==0 || bytes[pos]==0)) continue;
            bytes[pos]=checked((byte)s.Amount); bytes[pos+1]=checked((byte)s.Charges);
            bytes[pos+2]=checked((byte)s.Recharges); bytes[pos+3]=checked((byte)s.Flags); Word(bytes,pos+4,s.Id);
        }
    }

    // The port's companion profile includes the bonuses from the starting gear;
    // the native file keeps the base, current, bonus and stored attributes separately.
    sealed class EquipmentTotals
    {
        internal int Hp,Sp,Attack,Defense,MagicAttack,MagicDefense,Hands,Fingers;
        internal readonly int[] Attributes=new int[10],Skills=new int[10];
        internal EquipmentTotals(InventorySlot[] worn)
        {
            foreach(var s in worn.Where(s=>!s.Empty))
            {
                var item=Items.Get(s.Id); int sign=(s.Flags&4)==0?1:-1;
                Hp+=sign*item.Hp; Sp+=sign*item.Sp; Attack+=sign*item.Damage; Defense+=sign*item.Defense;
                Hands+=item.Hands; Fingers+=item.Fingers;
                if(!CombatBattle.Equipment.TryGetValue(s.Id,out var b)) continue;
                MagicAttack+=b.Attack; MagicDefense+=b.Defense;
                if(b.Attr>=0) Attributes[b.Attr]+=sign*b.AttrValue;
                if(b.Skill>=0) Skills[b.Skill]+=sign*b.SkillValue;
                if(b.Penalty1>=0) Skills[b.Penalty1]-=b.Value1;
                if(b.Penalty2>=0) Skills[b.Penalty2]-=b.Value2;
            }
        }
    }
    static Dictionary<int,CombatVitals> ReadParty(byte[][] people)
    {
        var members=new Dictionary<int,CombatVitals>();
        foreach(var id in CombatBattle.Profiles.Keys)
        {
            Require(id<people.Length && people[id].Length>=Bag+24*6 && people[id][0]==0,"Missing a campaign party record.");
            members.Add(id,ReadMember(id,people[id]));
        }
        Require(PartyVitals.Valid(members),"Invalid combat statistics or inventory in native save.");
        return members;
    }
    static CombatVitals ReadMember(int id,byte[] r)
    {
        var initial=InitialParty.Value[id]; var profile=CombatBattle.Profiles[id];
        var worn=Slots(r,Gear,9); var equip=new EquipmentTotals(worn);
        var start=new EquipmentTotals(Slots(initial,Gear,9));
        int[] Stats(int at,int[] current,int[] original)=>Enumerable.Range(0,10).Select(i=>
            Math.Max(0,Word(r,at+8*i)+Signed(r,at+8*i+4)-current[i]+original[i])).ToArray();
        int[] Max(int at)=>Enumerable.Range(0,10).Select(i=>Word(r,at+8*i+2)).ToArray();
        int Gain(int at,int extra,int original)=>Word(r,at+2)+Signed(r,at+4)-Word(initial,at+2)-Signed(initial,at+4)-extra+original;
        int BonusGain(int at,int bonus,int extra,int original)=>Signed(r,at)+Signed(r,bonus)-Signed(initial,at)-Signed(initial,bonus)-extra+original;
        int MagicGain(int at,int extra,int original)=>Signed(r,at)-Signed(initial,at)-extra+original;
        var learned=Enumerable.Range(1,120).Where(i=>(Long(r,Spells+(i-1)/30*4)&(1u<<(1+(i-1)%30)))!=0).ToArray();
        uint rawXp=Long(r,Experience);
        Require(rawXp<=int.MaxValue,"Native experience exceeds supported range.");
        int xp=(int)rawXp;
        var growth=new MemberDevelopment(r[5],xp,Gain(Hp,equip.Hp,start.Hp),Gain(Sp,equip.Sp,start.Sp),Word(r,20),Word(r,22),
            r[17],r[4],r[18],BonusGain(BaseAttack,BonusAttack,equip.Attack,start.Attack),
            BonusGain(BaseDefense,BonusDefense,equip.Defense,start.Defense),MagicGain(MagicAttack,equip.MagicAttack,start.MagicAttack),
            MagicGain(MagicDefense,equip.MagicDefense,start.MagicDefense),Stats(Attributes,equip.Attributes,start.Attributes),Max(Attributes),
            Stats(Skills,equip.Skills,start.Skills),Max(Skills),learned,r[8],r[10]==initial[10]?-1:r[10]);
        return new(Word(r,Hp),Word(r,Sp),BattleExperience:Math.Max(0,xp-profile.Growth!.Experience),
            Conditions:(CombatCondition)Word(r,30),Development:growth,Bag:id==1?null:Slots(r,Bag,24),Worn:id==1?null:worn);
    }
    static InventorySave ReadInventory(byte[][] people,byte[][] chests,byte[][] shops,CombatVitals hero)
    {
        var stores=new Dictionary<int,InventorySlot[]>();
        foreach(int id in Items.Catalog.Shops.Keys)
        {
            Require(id<shops.Length && shops[id].Length==144,"Invalid native merchant record.");
            stores.Add(id,Slots(shops[id],0,24));
        }
        var stock=new Dictionary<int,InventoryChestStock>();
        foreach(int id in Items.Catalog.Chests.Keys)
        {
            Require(id<chests.Length,"Missing native chest directory entry.");
            if(chests[id].Length==0) continue;
            Require(chests[id].Length==148,"Invalid native chest record.");
            stock.Add(id,new(Slots(chests[id],0,24),Word(chests[id],144),Word(chests[id],146)));
        }
        byte[] r=people[1];
        var purses=CombatBattle.Profiles.Keys.Where(id=>id!=1).ToDictionary(id=>id,id=>new MemberPurse(Word(people[id],24),Word(people[id],26)));
        var result=new InventorySave(Word(r,24),Word(r,26),Slots(r,Bag,24),Slots(r,Gear,9),stores,stock,hero.BattleExperience,Purses:purses);
        Require(InventoryState.Valid(result),"Unsupported item or stack size in native inventory.");
        return result;
    }
    static void WriteInventory(Dictionary<string,byte[]> files,Checkpoint state)
    {
        var people=Records(files[Names[1]]); var pack=state.Inventory;
        foreach(var id in CombatBattle.Profiles.Keys)
        {
            var r=people[id]; var previous=ReadMember(id,r);
            var v=state.Vitals?.GetValueOrDefault(id)??previous;
            var worn=(id==1?pack?.Worn:v.Worn)??Slots(r,Gear,9);
            var bag=(id==1?pack?.Bag:v.Bag)??Slots(r,Bag,24);
            var purse=id==1 && pack!=null ? new MemberPurse(pack.Gold,pack.Food) : pack?.Purses?.GetValueOrDefault(id);
            WriteMember(r,id,v,previous,worn,bag,purse,state.LearnedLanguages);
            if(id==1 && state.HeroAppearance is {} hero)
            {
                r[1]=(byte)(hero.Gender=="Female"?1:0);
                r[10]=(byte)(v.Development is {Portrait:>=0} dev?dev.Portrait:hero.PortraitIndex);
                if(hero.Name!=NativeName(r))
                {
                    Require(hero.Name.Length is >0 and <=15,"Native hero names are limited to fifteen characters.");
                    Array.Clear(r,NameOffset,16);
                    for(int i=0;i<hero.Name.Length;i++)
                        r[NameOffset+i]=NativeLetter(hero.Name[i]);
                }
            }
        }
        files[Names[1]]=Container(people);
        if(pack==null) return;
        var shops=Records(files[Names[3]]);
        foreach(var (id,slots) in pack.Stores)
            if(id>0 && id<shops.Length && shops[id].Length>=144) Slots(shops[id],0,slots);
        files[Names[3]]=Container(shops);
        var chests=Records(files[Names[2]]);
        foreach(var (id,chest) in pack.Chests)
        {
            if(id<=0 || id>=chests.Length) continue;
            if(chests[id].Length==0) chests[id]=new byte[148];
            if(chests[id].Length<148) continue;
            Slots(chests[id],0,chest.Slots);
            Word(chests[id],144,Math.Clamp(chest.Gold,0,ushort.MaxValue));
            Word(chests[id],146,Math.Clamp(chest.Food,0,ushort.MaxValue));
        }
        files[Names[2]]=Container(chests);
    }
    static void WriteMember(byte[] r,int id,CombatVitals v,CombatVitals previous,InventorySlot[] worn,InventorySlot[] bag,MemberPurse? purse,int learnedLanguages)
    {
        var old=previous.Development!;
        var d=v.Development??old; var originalWorn=Slots(r,Gear,9);
        var before=new EquipmentTotals(originalWorn); var now=new EquipmentTotals(worn);
        bool gearChanged=!originalWorn.SequenceEqual(worn);
        bool weightChanged=gearChanged || !bag.SequenceEqual(Slots(r,Bag,24)) ||
            purse!=null && (purse.Gold!=Word(r,24) || purse.Food!=Word(r,26));
        void Change(int at,int delta) { if(delta!=0) Word(r,at,Math.Clamp(Word(r,at)+delta,0,ushort.MaxValue)); }
        void ChangeSigned(int at,int delta) { if(delta!=0) Signed(r,at,Math.Clamp(Signed(r,at)+delta,short.MinValue,short.MaxValue)); }
        void AttributesOrSkills(int at,int[] values,int[] was,int[] maxima,int[] bonuses,int[] priorBonuses)
        {
            for(int i=0;i<10;i++)
            {
                Change(at+i*8,values[i]-was[i]); Word(r,at+i*8+2,Math.Clamp(maxima[i],0,ushort.MaxValue));
                ChangeSigned(at+i*8+4,bonuses[i]-priorBonuses[i]);
            }
        }
        AttributesOrSkills(Attributes,d.Attributes,old.Attributes,d.MaxAttributes,now.Attributes,before.Attributes);
        AttributesOrSkills(Skills,d.Skills,old.Skills,d.MaxSkills,now.Skills,before.Skills);
        Word(r,Hp,Math.Clamp(v.Hp,0,ushort.MaxValue)); Word(r,Sp,Math.Clamp(v.Sp,0,ushort.MaxValue));
        Change(Hp+2,d.HpGain-old.HpGain); Change(Sp+2,d.SpGain-old.SpGain);
        ChangeSigned(Hp+4,now.Hp-before.Hp); ChangeSigned(Sp+4,now.Sp-before.Sp);
        ChangeSigned(BaseAttack,d.AttackGain-old.AttackGain); ChangeSigned(BonusAttack,now.Attack-before.Attack);
        ChangeSigned(BaseDefense,d.DefenseGain-old.DefenseGain); ChangeSigned(BonusDefense,now.Defense-before.Defense);
        ChangeSigned(MagicAttack,d.MagicAttackGain-old.MagicAttackGain+now.MagicAttack-before.MagicAttack);
        ChangeSigned(MagicDefense,d.MagicDefenseGain-old.MagicDefenseGain+now.MagicDefense-before.MagicDefense);
        r[4]=(byte)Math.Clamp(d.Mastery,0,255); r[5]=(byte)Math.Clamp(d.Level,0,255); r[8]=(byte)(d.Languages|(id==1?learnedLanguages:0));
        if(d.Portrait>=0) r[10]=(byte)Math.Clamp(d.Portrait,0,255);
        if(d.Level>old.Level) r[15]=(byte)Math.Clamp(Math.Max(r[15],d.Level),0,255);
        r[17]=(byte)Math.Clamp(d.Apr,0,255); r[18]=(byte)Math.Clamp(d.Flags,0,255);
        Word(r,20,Math.Clamp(d.Slp,0,ushort.MaxValue)); Word(r,22,Math.Clamp(d.Tp,0,ushort.MaxValue)); Word(r,30,(int)v.Conditions&0xffff);
        Long(r,Experience,(uint)Math.Max(0,d.Experience));
        for(int school=0;school<4;school++)
        {
            uint spells=Long(r,Spells+4*school)&0x80000001u;
            foreach(int spell in d.Spells.Where(s=>(s-1)/30==school)) spells|=1u<<(1+(spell-1)%30);
            Long(r,Spells+4*school,spells);
        }
        if(purse!=null) { Word(r,24,Math.Clamp(purse.Gold,0,ushort.MaxValue)); Word(r,26,Math.Clamp(purse.Food,0,ushort.MaxValue)); }
        Slots(r,Gear,worn); Slots(r,Bag,bag);
        if(gearChanged)
        {
            r[6]=(byte)Math.Clamp(r[6]+now.Hands-before.Hands,0,2);
            r[7]=(byte)Math.Clamp(r[7]+now.Fingers-before.Fingers,0,2);
            // The release reserves the left hand of a two-handed weapon with an anonymous slot.
            if(worn[5].Empty) r[Gear+5*6]=(byte)(!worn[3].Empty && Items.Get(worn[3].Id).Hands==2?1:0);
        }
        if(weightChanged)
        {
            long weight=bag.Concat(worn).Where(s=>!s.Empty).Sum(s=>(long)s.Amount*Items.Get(s.Id).Weight);
            Long(r,Weight,(uint)Math.Clamp(weight+Word(r,24)*5L+Word(r,26)*(long)Items.FoodWeight,0L,uint.MaxValue));
        }
    }
}
