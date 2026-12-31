using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

internal enum CombatDifficulty { Story, Original, Hard }
internal enum CombatOutcome { Ongoing, Victory, Defeat, Retreat }
internal enum CombatOrderKind { Attack, Parry, Move, Cast, Flee }
internal sealed record CombatOrder(CombatOrderKind Kind,int TargetCell,int SpellId=0,int BlinkSourceCell=-1);
internal sealed record CombatBeat(string Text,Combatant? Actor,Combatant? Target,CombatOrderKind? Kind)
{
    internal int ActorCell { get; }=Actor?.Cell??-1;
    internal int TargetCell { get; }=Target?.Cell??-1;
    internal int TargetHp { get; }=Target?.Hp??0;
    internal bool Hit { get; init; }
    internal int BlinkFrom { get; init; }=-1;
    internal int SpellId { get; init; }
    internal bool SpellFailed { get; init; }
    internal bool IsDeath { get; init; }
}
internal sealed record CombatSpell(int Id,string Name,int Cost,string Target,bool Battle,int Type,int Learn,int ItemSpell=0,int Areas=0,int Worlds=7);
internal sealed record CombatWeapon(int Id,int Uses,int Provides);
internal sealed record CombatGear(int Id,int Attack,int Defense,int Attr,int AttrValue,int Skill,int SkillValue,int Penalty1,int Value1,int Penalty2,int Value2);
internal sealed record CombatGrowth(int Experience,int Factor,int Hp,int Sp,int Learning,int Training,int AprLevels,
    int Intelligence,bool Magic,int Mastery,int Slp,int Tp,int ReadMagic,int[] Attributes,int[] MaxAttributes,int[] Skills,int[] MaxSkills,int Languages,
    int Race,int[][] Bag,int[][] Worn);
internal sealed record CombatProfile(int Id,string Name,int Level,int Graphic,int Hp,int MaxHp,int Sp,int MaxSp,
    int Attack,int Defense,int AttackSkill,int Parry,int Critical,int Cast,int Strength,int Stamina,int Speed,
    int AntiMagic,int Apr,int Flags,int MagicAttack,int MagicDefense,int[] Spells,int Weapon,int Ammo,int Element,
    int[][] Loot,int Experience,int Gold,int Food, int Conditions,int[] Immune,CombatGrowth? Growth,int Morale,int[]? OpeningBonuses);
internal sealed record CombatCatalog(CombatProfile[] Party,CombatProfile[] Monsters,int[] Positions,
    Dictionary<int,int[]> Groups,CombatSpell[] Spells,CombatWeapon[] Weapons,CombatGear[] Gear);

internal sealed partial class Combatant
{
    readonly CombatProfile _baseProfile;
    internal CombatProfile Source { get; private set; }
    internal int Id=>Source.Id;
    internal string Name { get; }
    internal int Graphic=>Source.Graphic;
    internal int MaxHp { get; }
    internal int MaxSp { get; }
    internal int Hp { get; set; }
    internal int Sp { get; set; }
    internal int Cell { get; set; }
    internal bool Enemy { get; }
    internal bool Fled { get; set; }
    internal bool Alive=>Hp>0 && !Fled;
    internal CombatCondition Conditions { get; set; }
    internal bool Has(CombatCondition flags)=>(Conditions & flags)!=0;
    internal bool CanFight=>Alive && !Has(CombatCondition.Petrified);
    internal bool Hurried { get; set; }
    internal bool Dissolved { get; set; }
    internal CombatOrder? Order { get; set; }
    internal Combatant? OrderedTarget { get; set; }
    internal int Ammo { get; set; }
    internal int AmmoType { get; private set; }
    internal int Weapon { get; set; }
    internal bool Ranged=>Weapon!=0 && Items.Get(Weapon).Type=="LongRangeWeapon" && (AmmoType==0 || Ammo>0);
    internal int Attack { get; set; }
    internal int Defense { get; private set; }
    readonly CombatSpell[] _learned;
    internal InventorySlot[] Bag { get; private set; }
    internal InventorySlot[] Worn { get; private set; }
    internal IReadOnlyList<CombatSpell> Spells=>Enemy ? _learned : _learned.Concat(SpellItems()).ToArray();
    internal List<InventorySlot> Stock { get; }
    int _rangedWeaponBonus;
    int _equippedAmmoBonus;
    readonly string _vocation;
    readonly string _gender;

    static int SignedItemDamage(InventorySlot slot) =>
        slot.Empty ? 0 : Items.Get(slot.Id).Damage * ((slot.Flags & 4) != 0 ? -1 : 1);

    internal Combatant(CombatProfile source,int cell,bool enemy,Quest quest)
    {
        _baseProfile=source;
        if (!enemy) source=quest.Vitals.BattleProfile(source);
        Source=source; Enemy=enemy; Cell=cell; Morale=source.Morale;
        var desc=enemy ? null : quest.Party.Describe(Id);
        Name=enemy ? Items.Title(source.Name) : desc!.Title;
        _vocation=desc?.Vocation ?? "";
        _gender=desc?.Gender ?? "Male";
        var vitals=enemy ? null : quest.Vitals.Current(Id);
        var pack=enemy ? null : quest.Vitals.InventoryFor(Id);
        MaxHp=source.MaxHp;
        MaxSp=source.MaxSp;
        Hp=Math.Clamp(vitals?.Hp??source.Hp,0,MaxHp); Sp=Math.Clamp(vitals?.Sp??source.Sp,0,MaxSp);
        Conditions=vitals?.Conditions??(CombatCondition)source.Conditions;
        Attack=source.Attack;
        Defense=source.Defense;
        _learned=source.Spells.Select(id=>CombatBattle.Spellbook.GetValueOrDefault(id)).OfType<CombatSpell>().Where(s=>s.Battle).ToArray();
        Bag=pack?.Bag??[];
        Worn=pack?.Worn??[];
        Weapon=enemy ? source.Weapon : ((Worn[3].Flags&2)!=0 ? 0 : Worn[3].Id);
        Stock=source.Loot.Select(InventorySlot.From).ToList();
        AmmoType=CombatBattle.WeaponTypes.GetValueOrDefault(Weapon)?.Uses??0;
        Ammo=!enemy && AmmoType!=0 ? Bag.Append(Worn[5]).Where(s=>CombatBattle.IsAmmo(s.Id,AmmoType)).Sum(s=>s.Amount) : source.Ammo;
        if (AmmoType!=0)
        {
            _rangedWeaponBonus=Items.Get(Weapon).Damage*(!enemy && (Worn[3].Flags&4)!=0 ? -1 : 1);
            _equippedAmmoBonus=!enemy && Worn.Length>5 && CombatBattle.IsAmmo(Worn[5].Id,AmmoType) ? SignedItemDamage(Worn[5]) : 0;
            if (!enemy && Worn.Length>5 && Worn[5].Empty && Ammo>0) TryAutoRefillAmmo();
            if (Ammo==0) SwitchToMelee();
        }
    }

    internal void SyncFromInventory(Quest quest)
    {
        if (Enemy) return;
        var updated=quest.Vitals.BattleProfile(_baseProfile);
        Source=updated;
        var pack=quest.Vitals.InventoryFor(Id);
        Bag=pack.Bag;
        Worn=pack.Worn;
        Attack=updated.Attack;
        Defense=updated.Defense;
        Weapon=(Worn[3].Flags&2)!=0 ? 0 : Worn[3].Id;
        AmmoType=CombatBattle.WeaponTypes.GetValueOrDefault(Weapon)?.Uses??0;
        Ammo=AmmoType!=0 ? Bag.Append(Worn[5]).Where(s=>CombatBattle.IsAmmo(s.Id,AmmoType)).Sum(s=>s.Amount) : 0;
        _rangedWeaponBonus=0;
        _equippedAmmoBonus=0;
        if (AmmoType!=0)
        {
            _rangedWeaponBonus=Items.Get(Weapon).Damage*((Worn[3].Flags&4)!=0 ? -1 : 1);
            _equippedAmmoBonus=Worn.Length>5 && CombatBattle.IsAmmo(Worn[5].Id,AmmoType) ? SignedItemDamage(Worn[5]) : 0;
            if (Worn.Length>5 && Worn[5].Empty && Ammo>0) TryAutoRefillAmmo();
            if (Ammo==0) SwitchToMelee();
        }
    }

    internal bool TryAutoRefillAmmo(int preferredAmmoId=0)
    {
        if (Enemy || AmmoType==0 || Worn.Length<=5 || !Worn[5].Empty) return false;
        if (Weapon==0 || Items.Get(Weapon).Hands>=2) return false;
        int vocMask=Enum.TryParse<CombatItemClass>(_vocation,out var voc) ? 1<<(int)voc : -1;
        int genderMask=_gender=="Female" ? 2 : 1;
        bool CanEquipAmmo(InventorySlot s)
        {
            if (s.Empty || (s.Flags&10)!=0 || !CombatBattle.IsAmmo(s.Id,AmmoType)) return false;
            var it=Items.Get(s.Id);
            return (vocMask<0 || (it.Classes&vocMask)!=0) && (it.Genders&genderMask)!=0;
        }
        int slot=preferredAmmoId!=0
            ? Array.FindIndex(Bag,s=>s.Id==preferredAmmoId && CanEquipAmmo(s))
            : -1;
        if (slot<0) slot=Array.FindIndex(Bag,CanEquipAmmo);
        if (slot<0) return false;
        var chosen=Bag[slot];
        var item=Items.Get(chosen.Id);
        Worn[5]=chosen with { Flags=chosen.Flags | ((item.Flags&1)==0 ? 0 : 4) };
        Bag[slot]=default;
        int nextBonus=SignedItemDamage(Worn[5]);
        Attack+=nextBonus-_equippedAmmoBonus;
        _equippedAmmoBonus=nextBonus;
        return true;
    }

    internal void ClearEquippedAmmoBonus()
    {
        if (_equippedAmmoBonus==0) return;
        Attack-=_equippedAmmoBonus;
        _equippedAmmoBonus=0;
    }

    internal ItemDefinition? BreakWornSlot(int slotIndex)
    {
        if (Enemy || (uint)slotIndex>=Worn.Length) return null;
        var slot=Worn[slotIndex];
        if (slot.Empty || (slot.Flags&2)!=0) return null;
        var item=Items.Get(slot.Id);
        int sign=(slot.Flags&4)!=0 ? -1 : 1;
        Worn[slotIndex]=slot with { Flags=slot.Flags|2 };
        if (slotIndex==3)
        {
            if (Weapon==slot.Id)
            {
                if (AmmoType!=0)
                {
                    Attack-=_rangedWeaponBonus+_equippedAmmoBonus;
                    _rangedWeaponBonus=0;
                    _equippedAmmoBonus=0;
                    AmmoType=0;
                    Ammo=0;
                }
                else Attack-=item.Damage*sign;
                Weapon=0;
            }
            Defense-=item.Defense*sign;
        }
        else
        {
            Attack-=item.Damage*sign;
            Defense-=item.Defense*sign;
        }
        if (CombatBattle.Equipment.TryGetValue(slot.Id,out var gear))
        {
            Source=Source with
            {
                MagicAttack=Source.MagicAttack-gear.Attack*sign,
                MagicDefense=Source.MagicDefense-gear.Defense*sign
            };
        }
        return item;
    }

    internal int CombatSpellKeyForSlot(bool worn, int index)
    {
        int i = worn ? Bag.Length + index : index;
        if (i < 0 || i >= Bag.Length + Worn.Length) return 0;
        var slot = worn ? Worn[index] : Bag[index];
        if (slot.Empty || (slot.Flags & 2) != 0) return 0;
        int key = -((i + 1) * 2048 + slot.Id);
        return Spells.Any(s => s.Id == key) ? key : 0;
    }

    internal void SwitchToMelee()
    {
        int melee=(Enemy ? (IEnumerable<InventorySlot>)Stock : Bag).FirstOrDefault(s=>!s.Empty && Items.Get(s.Id).Type=="CloseRangeWeapon").Id;
        Attack-=_rangedWeaponBonus+_equippedAmmoBonus;
        _equippedAmmoBonus=0;
        Weapon=melee;
        if (melee!=0) Attack+=Items.Get(melee).Damage;
        else if (Enemy && Attack==0) Morale/=2;
    }

    IEnumerable<CombatSpell> SpellItems()
    {
        if (!Enum.TryParse<CombatItemClass>(PartyRoster.Get(Id).Vocation,out var vocation)) yield break;
        for(int i=0;i<Bag.Length+Worn.Length;i++)
        {
            var slot=i<Bag.Length ? Bag[i] : Worn[i-Bag.Length];
            if (slot.Empty || (slot.Flags&2)!=0) continue;
            var item=Items.Get(slot.Id);
            if((item.Classes & (1<<(int)vocation))==0) continue;
            if(slot.Charges<=0 && !item.Stackable) continue;
            var spell=CombatBattle.Spellbook.GetValueOrDefault(PartyVitals.ItemSpell(item));
            if(spell?.Battle==true)
            {
                string label=string.Equals(item.Title,spell.Name,StringComparison.OrdinalIgnoreCase) ? item.Title : item.Title+" · "+spell.Name;
                yield return spell with {Id=-((i+1)*2048+slot.Id),ItemSpell=spell.Id,Cost=0,Name=label};
            }
        }
    }

    internal (ItemDefinition Item,InventorySlot Slot,CombatSpell BaseSpell)? CastingItemFor(int key)
    {
        if (key>=0) return null;
        int i=-key/2048-1;
        if (i<0 || i>=Bag.Length+Worn.Length) return null;
        var slot=i<Bag.Length ? Bag[i] : Worn[i-Bag.Length];
        if (slot.Empty) return null;
        var item=Items.Get(slot.Id);
        var spell=CombatBattle.Spellbook.GetValueOrDefault(PartyVitals.ItemSpell(item));
        return spell==null ? null : (item,slot,spell);
    }

    internal void UseCastingItem(int key)
    {
        int i=-key/2048-1;
        if(i<Bag.Length) PartyVitals.UseCharge(Bag,i); else PartyVitals.UseCharge(Worn,i-Bag.Length);
    }
}

internal sealed partial class CombatBattle
{
    static readonly EditionResource<CombatCatalog> CachedData=new(()=>JsonSerializer.Deserialize<CombatCatalog>(
        FileAccess.GetFileAsString(CampaignEdition.TextPath("res://art/combat/roster.json")),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!);
    internal static CombatCatalog Data=>CachedData.Value;
    static readonly EditionResource<IReadOnlyDictionary<int,CombatWeapon>> CachedWeaponTypes=new(()=>Data.Weapons.ToDictionary(x=>x.Id));
    internal static IReadOnlyDictionary<int,CombatWeapon> WeaponTypes=>CachedWeaponTypes.Value;
    static readonly EditionResource<IReadOnlyDictionary<int,CombatSpell>> CachedSpellbook=new(()=>Data.Spells.ToDictionary(x=>x.Id,x=>
        CampaignEdition.Advanced ? x.Id switch {
            41=>x with {Cost=50}, 53=>x with {Cost=250}, 76=>x with {Cost=250}, 105=>x with {Cost=8},
            108=>x with {Cost=30}, 109=>x with {Cost=12}, 110=>x with {Cost=25}, 111=>x with {Cost=35},
            113=>x with {Cost=25}, 116=>x with {Cost=120}, 117=>x with {Cost=50}, 118=>x with {Cost=100},
            119=>x with {Cost=150}, _=>x
        } : x));
    internal static IReadOnlyDictionary<int,CombatSpell> Spellbook=>CachedSpellbook.Value;
    static readonly EditionResource<IReadOnlyDictionary<int,CombatProfile>> CachedProfiles=new(()=>Data.Party.ToDictionary(p=>p.Id));
    internal static IReadOnlyDictionary<int,CombatProfile> Profiles=>CachedProfiles.Value;
    static readonly EditionResource<IReadOnlyDictionary<int,CombatGear>> CachedEquipment=new(()=>Data.Gear.ToDictionary(g=>g.Id));
    internal static IReadOnlyDictionary<int,CombatGear> Equipment=>CachedEquipment.Value;
    internal static bool IsAmmo(int id,int type)=>type!=0 && WeaponTypes.GetValueOrDefault(id)?.Provides==type;
    static readonly (int Min,int Max)[] ElementDamage=[(4,8),(10,25),(8,16),(8,22),(8,16),(16,48),(20,32),(20,35),
        (20,30),(40,85),(35,65),(40,70),(32,60),(90,180),(64,128),(128,256)];
    readonly Quest _quest;
    readonly Random _random;
    readonly List<Combatant> _units=[];
    readonly List<CombatBeat> _beats=[];
    int _activeCastSpellId;
    string _activeCastSpellName="";
    internal IReadOnlyList<Combatant> Units=>_units;
    internal IReadOnlyList<CombatBeat> LastBeats=>_beats;
    internal int GroupId { get; }
    internal int Round { get; private set; }=1;
    internal CombatDifficulty Difficulty { get; set; }
    internal bool GodMode { get; set; }
    internal CombatOutcome Outcome { get; private set; }
    IEnumerable<Combatant> FallenEnemies=>_units.Where(u=>Outcome==CombatOutcome.Victory && u.Enemy && u.Hp==0 && !u.Fled && !u.Dissolved);
    internal IReadOnlyList<InventorySlot> Loot=>MergeLoot(FallenEnemies.SelectMany(u=>u.Stock));
    internal static InventorySlot[] MergeLoot(IEnumerable<InventorySlot> raw)
    {
        var merged=new List<InventorySlot>();
        foreach(var slot in raw)
        {
            if (slot.Empty || slot.Amount<=0) continue;
            if (!Items.Exists(slot.Id) || !Items.Get(slot.Id).Stackable)
            {
                merged.Add(slot);
                continue;
            }
            int remaining=slot.Amount;
            for(int i=0;i<merged.Count && remaining>0;i++)
            {
                if (!merged[i].Matches(slot) || merged[i].Amount>=99) continue;
                int add=Math.Min(remaining,99-merged[i].Amount);
                merged[i]=merged[i] with { Amount=merged[i].Amount+add };
                remaining-=add;
            }
            while(remaining>0)
            {
                int chunk=Math.Min(remaining,99);
                merged.Add(slot with { Amount=chunk });
                remaining-=chunk;
            }
        }
        return merged.ToArray();
    }
    internal int Experience=>Outcome==CombatOutcome.Victory ? _units.Where(u=>u.Enemy).Sum(u=>u.Source.Experience) : 0;
    internal int Gold=>FallenEnemies.Sum(u=>u.Source.Gold);
    internal int Food=>FallenEnemies.Sum(u=>u.Source.Food);

    internal CombatBattle(Quest quest,int groupId,CombatDifficulty difficulty,int? seed=null)
    {
        _quest=quest; GroupId=groupId; Difficulty=difficulty;
        for(int slot=1;slot<_buffLevels.Length;slot++) _buffLevels[slot]=quest.BuffLevel(slot);
        _random=seed.HasValue ? new Random(seed.Value) : new Random();
        if (!Data.Groups.TryGetValue(groupId,out var formation) || formation.All(id=>id==0))
            throw new ArgumentOutOfRangeException(nameof(groupId),"Missing monster group");
        // The release rolls its Monster[6,3] column by column, then builds the battlefield row by row.
        var enemies=new Combatant?[formation.Length];
        for(int column=0;column<6;column++)
        for(int cell=column;cell<formation.Length;cell+=6)
            if(formation[cell]!=0)
            {
                var monster=Data.Monsters.Single(m=>m.Id==formation[cell]);
                enemies[cell]=new(RollMonsterStats(monster,_random.Next),cell,true,quest);
            }
        _units.AddRange(enemies.OfType<Combatant>());
        var partyPositions=quest.Party.BattlePositions();
        for(int slot=0;slot<quest.Party.Members.Count;slot++)
        {
            int member=quest.Party.Members[slot];
            _units.Add(new(Data.Party.Single(m=>m.Id==member),18+partyPositions[member],false,quest));
        }
        CheckOutcome();
    }

    internal Combatant? At(int cell)=>_units.FirstOrDefault(u=>u.Alive && u.Cell==cell);
    internal bool CanAdvance=>Outcome==CombatOutcome.Ongoing && _units.All(u=>!u.Alive || !u.Enemy || u.Cell<12);
    internal bool Advance()
    {
        if (!CanAdvance) return false;
        // The release keeps the party's two rows fixed and shifts the enemy line.
        foreach (var foe in _units.Where(u=>u.Enemy && u.Alive))
        {
            InvalidateOrders(foe);
            foe.Cell+=6;
        }
        foreach (var hero in _units.Where(u=>!u.Enemy && u.Order is {Kind:CombatOrderKind.Cast} o &&
            u.Spells.FirstOrDefault(s=>s.Id==o.SpellId)?.Target=="EnemyRow"))
            ClearOrder(hero);
        return true;
    }
    static int Distance(int a,int b)=>Math.Max(Math.Abs(a%6-b%6),Math.Abs(a/6-b/6));
    bool CanMove(Combatant unit,int cell)
    {
        if (cell<0 || cell>=30 || At(cell)!=null) return false;
        int row=cell/6;
        int range=unit.Enemy || unit.Has(CombatCondition.Panic) ? Math.Clamp(unit.Source.Speed/40,1,3) : 1+unit.Source.Speed/80;
        return (unit.Enemy ? row<=3 : row>=3) && Distance(unit.Cell,cell)<=range;
    }
    internal bool CanOrder(Combatant actor,CombatOrderKind kind,int targetCell=-1,int spellId=0,int blinkSourceCell=-1)
    {
        return _units.Contains(actor) && !actor.Enemy && actor.CanFight && !actor.Has(CombatCondition.Panic|CombatCondition.Crazy) && Outcome==CombatOutcome.Ongoing &&
            Legal(actor,kind,targetCell,spellId,blinkSourceCell);
    }
    internal bool CanBlinkMember(int cell)=>At(cell) is {Enemy:false} target && !target.Has(
        CombatCondition.Petrified|CombatCondition.DeadCorpse|CombatCondition.DeadAshes|CombatCondition.DeadDust);
    internal bool ReservedByAlly(Combatant actor,int cell)=>_units.Any(u=>u!=actor && u.Enemy==actor.Enemy && u.Alive &&
        u.Order is {} order && order.TargetCell==cell && (order.Kind==CombatOrderKind.Move || order.BlinkSourceCell>=0));
    static bool CanCast(Combatant actor,CombatSpell spell)=>actor.CanFight && actor.Sp>=spell.Cost &&
        !actor.Has(CombatCondition.Sleep|CombatCondition.Panic|CombatCondition.Drugged|CombatCondition.Crazy) &&
        !actor.Has(spell.ItemSpell==0?CombatCondition.Irritated:CombatCondition.Lamed);
    bool Legal(Combatant actor,CombatOrderKind kind,int cell,int spellId,int blinkSourceCell=-1)
    {
        var target=At(cell);
        if (!actor.CanFight || actor.Has(CombatCondition.Sleep)) return false;
        switch(kind)
        {
            case CombatOrderKind.Attack:
                return !actor.Has(CombatCondition.Lamed|CombatCondition.Panic) && target is { CanFight:true } && target!=actor &&
                    (target.Enemy!=actor.Enemy || actor.Has(CombatCondition.Crazy)) && (actor.Ranged || Distance(actor.Cell,cell)<=1);
            case CombatOrderKind.Move: return !actor.Has(CombatCondition.Lamed) && CanMove(actor,cell) && !ReservedByAlly(actor,cell);
            case CombatOrderKind.Parry: return !actor.Has(CombatCondition.Lamed|CombatCondition.Panic|CombatCondition.Exhausted);
            case CombatOrderKind.Flee: return !actor.Has(CombatCondition.Lamed) && actor.Cell/6==(actor.Enemy ? 0 : 4);
            case CombatOrderKind.Cast:
                var spell=actor.Spells.FirstOrDefault(s=>s.Id==spellId);
                if (spell==null || !CanCast(actor,spell)) return false;
                if (spell.Target=="None") return cell==actor.Cell;
                if (spell.Target=="BattleField") return CanBlinkMember(blinkSourceCell) && cell>=18 && cell<30 &&
                    target==null && !ReservedByAlly(actor,cell);
                if (spell.Target=="EnemyRow")
                {
                    if (cell<0 || cell>=30) return false;
                    int row=cell/6;
                    bool targetEnemy=!actor.Enemy;
                    return _units.Any(u=>u.Alive && u.Enemy==targetEnemy && u.Cell/6==row);
                }
                if (spell.Target=="AllEnemies")
                    return cell>=0 && cell<30 && _units.Any(u=>u.Alive && u.Enemy!=actor.Enemy);
                if (spell.Target=="AllFriends")
                    return cell>=0 && cell<30 && _units.Any(u=>u.Alive && u.Enemy==actor.Enemy);
                if (target==null) return false;
                bool friendly=spell.Target=="SingleFriend";
                return (target.Enemy==actor.Enemy)==friendly;
            default: return false;
        }
    }
    internal bool SetOrder(Combatant actor,CombatOrderKind kind,int targetCell=-1,int spellId=0,int blinkSourceCell=-1)
    {
        if (blinkSourceCell!=-1 && (kind!=CombatOrderKind.Cast || actor.Spells.FirstOrDefault(s=>s.Id==spellId)?.Target!="BattleField")) return false;
        if (!CanOrder(actor,kind,targetCell,spellId,blinkSourceCell)) return false;
        actor.Order=new(kind,targetCell,spellId,blinkSourceCell);
        var castTarget=kind==CombatOrderKind.Cast ? actor.Spells.FirstOrDefault(s=>s.Id==spellId)?.Target : null;
        bool areaCast=castTarget is "EnemyRow" or "AllEnemies" or "AllFriends" or "None";
        actor.OrderedTarget=kind is CombatOrderKind.Attack or CombatOrderKind.Cast && !areaCast
            ? At(blinkSourceCell>=0?blinkSourceCell:targetCell) : null;
        return true;
    }
    internal void ClearOrder(Combatant actor) { actor.Order=null; actor.OrderedTarget=null; }

    internal void PlanAutoOrders(bool preserveManualOrders=false)
    {
        if (Outcome!=CombatOutcome.Ongoing) return;
        var party=_units.Where(u=>!u.Enemy && u.CanFight && !u.Has(CombatCondition.Panic|CombatCondition.Crazy|CombatCondition.Sleep)).ToArray();
        var enemies=_units.Where(u=>u.Enemy && u.Alive).ToArray();
        if (party.Length==0 || enemies.Length==0) return;

        bool hasManualOrder=preserveManualOrders && party.Any(p=>p.Order is {} o && StillValid(p,o));
        if (!preserveManualOrders)
        {
            // From Round 2 onward, release earlier fallback Parry / Round-1 Cast orders so Auto-Battle
            // advances and attacks cleanly instead of staying stuck parrying or repeating manual spells.
            foreach (var member in party)
                if (member.Order is {Kind:CombatOrderKind.Parry or CombatOrderKind.Cast})
                    ClearOrder(member);
        }

        // Advance the enemy formation when no party member can act OR any melee fighter cannot reach an enemy.
        // Skip pre-round Advance() on Round 1 when preserving already-given manual orders so manual targets/rows/spells execute intact.
        bool NeedsAdvance() =>
            !party.Any(p=>p.Order is {Kind:CombatOrderKind.Cast} || enemies.Any(e=>CanOrder(p,CombatOrderKind.Attack,e.Cell))) ||
            party.Any(p=>!p.Ranged && p.Order is not {Kind:CombatOrderKind.Cast} && !p.Has(CombatCondition.Lamed) && !enemies.Any(e=>CanOrder(p,CombatOrderKind.Attack,e.Cell)));
        if (!hasManualOrder)
            while (CanAdvance && NeedsAdvance())
                Advance();

        var reservedMoves=new HashSet<int>();
        foreach (var member in party)
            if (member.Order is {} existing && StillValid(member,existing) &&
                (existing.Kind==CombatOrderKind.Move || existing.BlinkSourceCell>=0))
                reservedMoves.Add(existing.TargetCell);

        foreach (var member in party)
        {
            if (member.Order is {} existing && StillValid(member,existing)) continue;
            ClearOrder(member);

            var target=enemies
                .Where(e=>CanOrder(member,CombatOrderKind.Attack,e.Cell))
                .OrderBy(e=>e.Hp)
                .ThenBy(e=>Distance(member.Cell,e.Cell))
                .FirstOrDefault();
            if (target!=null && SetOrder(member,CombatOrderKind.Attack,target.Cell))
                continue;

            int curDist=enemies.Min(e=>Distance(member.Cell,e.Cell));
            int moveCell=Enumerable.Range(18,12)
                .Where(c=>CanOrder(member,CombatOrderKind.Move,c) && !reservedMoves.Contains(c))
                .OrderBy(c=>enemies.Min(e=>Distance(c,e.Cell)))
                .ThenBy(c=>c/6)
                .FirstOrDefault(-1);
            if (moveCell>=0 && enemies.Min(e=>Distance(moveCell,e.Cell))<curDist && SetOrder(member,CombatOrderKind.Move,moveCell))
            {
                reservedMoves.Add(moveCell);
                continue;
            }
            if (CanOrder(member,CombatOrderKind.Parry))
                SetOrder(member,CombatOrderKind.Parry,-1);
        }
    }
    bool StillValid(Combatant unit,CombatOrder order)
    {
        // Blink pays for the cast before discovering that the subject moved.
        if (order.BlinkSourceCell>=0)
        {
            var spell=unit.Spells.FirstOrDefault(s=>s.Id==order.SpellId);
            return spell is {Target:"BattleField"} && CanCast(unit,spell);
        }
        return unit.Alive && Legal(unit,order.Kind,order.TargetCell,order.SpellId) &&
            (unit.OrderedTarget==null || At(order.TargetCell)==unit.OrderedTarget);
    }
    void InvalidateOrders(Combatant unit)
    {
        foreach(var other in _units.Where(u=>(u==unit || u.OrderedTarget==unit) && u.Order?.BlinkSourceCell is not >=0)) ClearOrder(other);
    }
    void Log(string text,Combatant? actor=null,Combatant? target=null,CombatOrderKind? kind=null,bool hit=false,int blinkFrom=-1,bool isDeath=false)
    {
        string localized=GameText.T(text);
        int spellId=kind==CombatOrderKind.Cast ? _activeCastSpellId : 0;
        bool spellFailed=false;
        if (spellId!=0 && actor!=null)
        {
            if (localized==GameText.F($"{actor.Name} fails to cast {_activeCastSpellName}.") ||
                spellId==39 && target==null ||
                target!=null && localized==GameText.F($"{target.Name} resists {_activeCastSpellName}."))
                spellFailed=true;
        }
        _beats.Add(new(localized,actor,target,kind){Hit=hit,BlinkFrom=blinkFrom,SpellId=spellId,SpellFailed=spellFailed,IsDeath=isDeath});
    }
    internal IReadOnlyList<string> ResolveRound()
    {
        if (Outcome!=CombatOutcome.Ongoing) return [];
        _beats.Clear();
        foreach(var unit in _units.Where(u=>u.Alive && u.Has(CombatCondition.Poisoned)))
        {
            int poison=GodMode && !unit.Enemy ? 0 : Math.Min(unit.Hp,_random.Next(1,6));
            unit.Hp-=poison; Log(GameText.F($"{unit.Name} suffers {poison} poison damage."),target:unit,hit:poison>0);
            if (unit.Hp==0) Fall(unit);
        }
        CheckOutcome();
        if(Outcome!=CombatOutcome.Ongoing) return _beats.Select(b=>b.Text).ToArray();
        var actors=_units.Where(u=>u.CanFight).OrderByDescending(u=>u.Source.Speed).ThenBy(u=>u.Enemy).ThenBy(u=>u.Cell).ToArray();
        var plans=PlanRoundOrders(actors,out var retreating);
        foreach(var actor in actors)
        {
            if (Outcome!=CombatOutcome.Ongoing) break;
            if (!actor.CanFight) continue;
            if (actor.Has(CombatCondition.Sleep)) { Log(GameText.F($"{actor.Name} is asleep."),actor); continue; }
            if (plans.TryGetValue(actor,out var plan))
            {
                ClearOrder(actor);
                actor.Order=plan;
            }
            if(actor.Has(CombatCondition.Panic) && !retreating.Contains(actor)) { ClearOrder(actor); continue; }
            if(retreating.Contains(actor) && actor.Order is {Kind:CombatOrderKind.Move} move && At(move.TargetCell)!=null)
            {
                Log(GameText.F($"{actor.Name}'s escape route is blocked."),actor);
                ClearOrder(actor); continue;
            }
            if (actor.Order is not {} order || !StillValid(actor,order)) { ClearOrder(actor); continue; }
            switch(order.Kind)
            {
                case CombatOrderKind.Attack:
                    var target=At(order.TargetCell)!;
                    int count=actor.Source.Apr*(actor.Hurried ? 2 : 1);
                    actor.Hurried=false;
                    for(int attack=0;attack<count && target.Alive;attack++)
                    {
                        if (!Legal(actor,order.Kind,order.TargetCell,0)) break;
                        Strike(actor,target);
                        if (actor.Order==null) break;
                    }
                    break;
                case CombatOrderKind.Move:
                    InvalidateOrders(actor);
                    actor.Cell=order.TargetCell;
                    Log(retreating.Contains(actor) ? GameText.F($"{actor.Name} retreats.") : GameText.F($"{actor.Name} moves."),actor,kind:order.Kind);
                    break;
                case CombatOrderKind.Parry: Log(GameText.F($"{actor.Name} parries."),actor,kind:order.Kind); break;
                case CombatOrderKind.Cast:
                {
                    int castId=order.SpellId<0
                        ? actor.Spells.FirstOrDefault(s=>s.Id==order.SpellId)?.ItemSpell ?? 0
                        : order.SpellId;
                    _activeCastSpellId=castId;
                    _activeCastSpellName=Spellbook.TryGetValue(castId,out var castSpell) ? castSpell.Name : "";
                    try { CastSpell(actor,order); }
                    finally { _activeCastSpellId=0; _activeCastSpellName=""; }
                    break;
                }
                case CombatOrderKind.Flee:
                    actor.Fled=true; InvalidateOrders(actor); Log(GameText.F($"{actor.Name} escapes."),actor,kind:order.Kind); break;
            }
            CheckOutcome();
            if (Outcome!=CombatOutcome.Ongoing) break;
        }
        if(Outcome==CombatOutcome.Ongoing && !retreating.Any(u=>u.Enemy)) CloseDistanceFromRearRow();
        foreach(var unit in _units)
            if (unit.Enemy || unit.Order is {} order && !StillValid(unit,order)) ClearOrder(unit);
        if (_beats.Count==0) Log("The round passes.");
        if (Outcome==CombatOutcome.Ongoing) Round++;
        return _beats.Select(b=>b.Text).ToArray();
    }

    CombatOrder EnemyOrder(Combatant actor,HashSet<int> reserved,bool holdPosition=false)
    {
        var party=_units.Where(u=>!u.Enemy && u.CanFight).ToArray();
        var spells=actor.Spells.Where(s=>s.Target.Contains("Enem",StringComparison.Ordinal) && Legal(actor,CombatOrderKind.Cast,party[0].Cell,s.Id)).ToArray();
        var attackers=party.Where(p=>Legal(actor,CombatOrderKind.Attack,p.Cell,0)).ToArray();
        bool passive=(actor.Source.Flags&PassiveFlag)!=0;
        if(spells.Length>0 && (passive || attackers.Length==0 || _random.Next(2)==0))
        {
            var spell=spells[_random.Next(spells.Length)];
            return new(CombatOrderKind.Cast,party[_random.Next(party.Length)].Cell,spell.Id);
        }
        if(passive) return new(CombatOrderKind.Parry,-1);
        if (attackers.Length>0) return new(CombatOrderKind.Attack,attackers[_random.Next(attackers.Length)].Cell);
        if(holdPosition) return new(CombatOrderKind.Parry,-1);
        var moves=Enumerable.Range(0,24).Where(c=>CanMove(actor,c) && c/6>=actor.Cell/6 && !reserved.Contains(c)).ToArray();
        int currentDistance=party.Min(p=>Distance(actor.Cell,p.Cell));
        var advancing=moves.OrderBy(c=>party.Min(p=>Distance(c,p.Cell))).ThenByDescending(c=>c/6).ThenBy(c=>Math.Abs(c%6-actor.Cell%6));
        foreach(int next in advancing)
            if (party.Min(p=>Distance(next,p.Cell))<currentDistance || next/6>actor.Cell/6)
                return new(CombatOrderKind.Move,next);
        return new(CombatOrderKind.Parry,-1);
    }
    void Strike(Combatant actor,Combatant target)
    {
        const CombatOrderKind kind=CombatOrderKind.Attack;
        bool usedAmmo=actor.Ranged && actor.AmmoType!=0;
        int baseAttack=actor.Attack;
        if (usedAmmo) SpendAmmo(actor);
        bool automatic=GodMode && !actor.Enemy;
        int hit=AttackHitChance(actor.Enemy,actor.Source.AttackSkill,Difficulty);
        if (!automatic && (_random.Next(100)>=hit || target.Source.MagicDefense>actor.Source.MagicAttack && actor.Source.MagicAttack>=0))
        { Log(GameText.F($"{actor.Name} misses {target.Name}."),actor,target,kind); return; }
        bool critical=(target.Source.Flags&4)==0 && _random.Next(100)<actor.Source.Critical;
        if (critical)
        {
            Damage(actor,target,target.Hp,kind,GameText.F($"{actor.Name} lands a critical hit on {target.Name}"),true);
            TryBreakWeaponOnAttack(actor);
            return;
        }
        if (!automatic && target.Order?.Kind==CombatOrderKind.Parry && _random.Next(100)<target.Source.Parry)
        {
            Log(GameText.F($"{target.Name} parries {actor.Name}’s blow."),actor,target,kind);
            TryBreakWeaponOnAttack(actor);
            TryBreakEquipment(target,3);
            TryBreakEquipment(target,5,shieldOnly:true);
            return;
        }
        int attack=(baseAttack+actor.Source.Strength/25)*(100+(actor.Enemy ? 0 : _buffLevels[2]))/100;
        int defense=(target.Defense+target.Source.Stamina/25)*(100+(target.Enemy ? 0 : _buffLevels[1]))/100;
        int damage=_random.Next(50,101)*attack/100-_random.Next(50,101)*defense/100;
        Damage(actor,target,damage,kind,GameText.F($"{actor.Name} attacks {target.Name}"));
        TryBreakWeaponOnAttack(actor);
        TryBreakEquipment(target,4,armorOnly:true);
    }

    void TryBreakWeaponOnAttack(Combatant actor)
    {
        if (actor.Enemy || GodMode || actor.Worn.Length<=3) return;
        var slot=actor.Worn[3];
        if (slot.Empty || (slot.Flags&2)!=0 || actor.Weapon!=slot.Id) return;
        TryBreakEquipment(actor,3);
    }

    void TryBreakEquipment(Combatant unit,int slotIndex,bool shieldOnly=false,bool armorOnly=false)
    {
        if (unit.Enemy || GodMode || (uint)slotIndex>=unit.Worn.Length) return;
        var slot=unit.Worn[slotIndex];
        if (slot.Empty || (slot.Flags&2)!=0) return;
        var def=Items.Get(slot.Id);
        if (shieldOnly && def.Type!="Shield") return;
        if (armorOnly && def.Type!="Armor") return;
        int chance=Items.ScaledBreakChance(slot.Id,Difficulty);
        if (chance<=0 || _random.Next(1000)>=chance) return;
        if (unit.BreakWornSlot(slotIndex) is {} broken)
        {
            if (slotIndex==3) ClearOrder(unit);
            Log(GameText.F($"{unit.Name}'s {broken.Title} breaks!"),unit,kind:CombatOrderKind.Attack);
        }
    }
    void SpendAmmo(Combatant actor)
    {
        if (!actor.Enemy)
        {
            if (actor.Worn.Length>5 && actor.Worn[5].Empty)
                actor.TryAutoRefillAmmo();
            if (actor.Worn.Length>5 && IsAmmo(actor.Worn[5].Id,actor.AmmoType))
            {
                int spentId=actor.Worn[5].Id;
                actor.Worn[5]=actor.Worn[5].Less(1);
                if (actor.Worn[5].Empty && !actor.TryAutoRefillAmmo(spentId))
                    actor.ClearEquippedAmmoBonus();
            }
            else
            {
                int slot=Array.FindIndex(actor.Bag,s=>IsAmmo(s.Id,actor.AmmoType));
                if (slot>=0) actor.Bag[slot]=actor.Bag[slot].Less(1);
            }
        }
        else
        {
            int slot=actor.Stock.FindIndex(s=>IsAmmo(s.Id,actor.AmmoType));
            if (slot>=0) actor.Stock[slot]=actor.Stock[slot].Less(1);
        }
        if (--actor.Ammo>0) return;
        actor.SwitchToMelee();
        ClearOrder(actor);
    }
    internal static int AttackHitChance(bool enemy,int attackSkill,CombatDifficulty difficulty)
    {
        if (enemy)
            return difficulty switch
            {
                CombatDifficulty.Story => Math.Max(5,attackSkill-45),
                CombatDifficulty.Hard => Math.Min(99,attackSkill+10),
                _ => Math.Clamp(attackSkill,0,100)
            };
        int skill=Math.Clamp(attackSkill,0,100);
        int classicMiss=100-skill;
        return difficulty switch
        {
            CombatDifficulty.Story => Math.Max(85,skill),
            CombatDifficulty.Hard => 100-classicMiss/2,
            _ => 100-classicMiss/4
        };
    }

    internal static int SpellCastHitChance(bool enemy,int castSkill,CombatDifficulty difficulty) =>
        enemy
            ? difficulty switch
            {
                CombatDifficulty.Story => Math.Max(5,castSkill-45),
                CombatDifficulty.Hard => Math.Min(99,castSkill+10),
                _ => Math.Clamp(castSkill,0,100)
            }
            : PartyVitals.SpellCastChance(castSkill,difficulty);
    void Damage(Combatant actor,Combatant target,int raw,CombatOrderKind kind,string message,bool critical=false)
    {
        int amount=Math.Max(0,raw);
        if (!critical && Difficulty==CombatDifficulty.Story)
            amount=actor.Enemy ? (amount+17)/18 : Math.Max(12,amount*4);
        if (!critical && Difficulty==CombatDifficulty.Hard && actor.Enemy) amount=(amount*5+3)/4;
        if (GodMode) amount=target.Enemy ? Math.Max(1,amount) : 0;
        if (amount>0 || kind==CombatOrderKind.Cast) actor.TrackDamage(critical ? target.MaxHp : amount);
        amount=Math.Min(target.Hp,amount);
        target.Hp-=amount;
        Log(amount==0 ? GameText.F($"{message} for no damage.") : GameText.F($"{message} for {amount} damage."),actor,target,kind,amount>0);
        if (amount>0) target.Conditions&=~CombatCondition.Sleep;
        if (target.Hp==0) Fall(target);
    }
    void CheckOutcome()
    {
        if (!_units.Any(u=>!u.Enemy && u.CanFight))
            Outcome=_units.Any(u=>!u.Enemy && u.Fled) ? CombatOutcome.Retreat : CombatOutcome.Defeat;
        else if (!_units.Any(u=>u.Enemy && u.Alive)) Outcome=CombatOutcome.Victory;
    }
    internal void Win()
    {
        if (Outcome!=CombatOutcome.Ongoing) return;
        foreach(var foe in _units.Where(u=>u.Enemy && u.Alive)) {foe.Hp=0;InvalidateOrders(foe);}
        CheckOutcome();
    }
}
