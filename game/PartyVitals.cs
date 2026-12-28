using System;
using System.Collections.Generic;
using System.Linq;

internal sealed record CombatVitals(int Hp,int Sp,int? Ammo=null,int BattleExperience=0,
    CombatCondition Conditions=CombatCondition.None, MemberDevelopment? Development=null, InventorySlot[]? Bag=null, InventorySlot[]? Worn=null);

internal sealed partial class PartyVitals
{
    readonly Dictionary<int,CombatVitals> _members=new();
    readonly List<LevelUpNotice> _pendingLevelUps=new();
    readonly InventoryState _pack;
    internal PartyVitals(InventoryState pack)=>_pack=pack;
    internal event Action? Changed;
    internal CombatVitals? Get(int id)=>_members.GetValueOrDefault(id);
    internal bool HasPendingLevelUps=>_pendingLevelUps.Count>0;
    internal IReadOnlyList<LevelUpNotice> PeekLevelUps()=>_pendingLevelUps;
    internal LevelUpNotice[] DrainLevelUps()
    {
        if (_pendingLevelUps.Count==0) return [];
        var items=_pendingLevelUps.ToArray();
        _pendingLevelUps.Clear();
        return items;
    }
    internal void ClearPendingLevelUps()=>_pendingLevelUps.Clear();
    string MemberTitle(int id)=>(_pack.ActiveParty?.Describe(id)??PartyRoster.Get(id)).Title;
    void EnqueueLevelUp(LevelUpNotice notice)
    {
        int existing=_pendingLevelUps.FindIndex(n=>n.MemberId==notice.MemberId);
        if (existing>=0)
        {
            var prev=_pendingLevelUps[existing];
            _pendingLevelUps[existing]=new(
                notice.MemberId,notice.Name,
                prev.OldLevel,notice.NewLevel,
                prev.HpGain+notice.HpGain,
                prev.SpGain+notice.SpGain,
                prev.SlpGain+notice.SlpGain,
                prev.TpGain+notice.TpGain,
                prev.OldApr,notice.NewApr);
        }
        else _pendingLevelUps.Add(notice);
    }
    internal void Record(CombatBattle battle)
    {
        battle.CommitBuffs();
        int survivors=battle.Units.Count(u=>!u.Enemy && u.Alive && u.Source.Growth!.Race<=8);
        int share=battle.Outcome==CombatOutcome.Victory && survivors>0 ? battle.Experience/survivors : 0;
        foreach (var member in battle.Units.Where(u=>!u.Enemy))
        {
            int earned=member.Alive && member.Source.Growth!.Race<=8 ? share : 0;
            var old=Current(member.Id);
            var record=old with {Hp=member.Hp,Sp=member.Sp,Ammo=member.Id==1 ? null : member.Ammo,
                Conditions=member.Conditions&(CombatCondition)0xff72,BattleExperience=old.BattleExperience+earned,
                Bag=member.Id==1 ? null : member.Bag.ToArray(),Worn=member.Id==1 ? null : member.Worn.ToArray()};
            _members[member.Id]=Gain(member.Id,record,earned,Random.Shared,0,MemberTitle(member.Id),out var levelUp);
            if (levelUp!=null) EnqueueLevelUp(levelUp);
            if (member.Id==1 && earned>0) _pack.EarnReward("Experience",earned);
        }
        Changed?.Invoke();
    }
    internal static bool IsRestorative(ItemDefinition item)=>item.Type=="Potion" &&
        (item.SpellSchool=="Healing" && item.SpellIndex is 1 or 8 or 11 or 18 ||
         item.SpellSchool=="Function" && item.SpellIndex is >=5 and <=10);

    internal static bool IsLightSpell(int spellId) => spellId is 32 or 33 or 34 or 35;

    internal static bool IsFieldUsableSpell(int spellId) =>
        spellId is 1 or 2 or 3 or 4 or 5 or 6 or 7 or 8 or 9 or 10 or 11
            or 15 or 16 or 17 or 18 or 19 or 20 or 21 or 22 or 23 or 24 or 25 or 26 or 27 or 28 or 29 or 30
            or 32 or 33 or 34 or 35
            or 183 or >=185 and <=190 or >=192 and <=199;

    internal static bool IsUsableInInventory(ItemDefinition item, InventorySlot slot, bool worn)
    {
        if (slot.Empty || item.Type == "SpellScroll") return false;
        if ((slot.Flags & 2) != 0) return false;
        int spellId = ItemSpell(item);
        if (!IsFieldUsableSpell(spellId)) return false;
        if (worn && item.Type == "Potion") return false;
        if (slot.Charges == 0 && item.Type != "Potion" && !item.Stackable) return false;
        return true;
    }

    internal static bool NeedsTargetMember(ItemDefinition item)
    {
        if (item.Type == "SpellScroll") return true;
        int spellId = ItemSpell(item);
        if (IsLightSpell(spellId)) return false;
        return CombatBattle.Spellbook.TryGetValue(spellId, out var spell) && spell.Target == "SingleFriend";
    }

    internal string UseInventoryItem(InventoryState from, bool worn, int slotIndex, int targetId, Quest journey)
    {
        var arr = worn ? from.Worn : from.Bag;
        if ((uint)slotIndex >= arr.Length || arr[slotIndex].Empty) return "Select an item to use.";
        var slot = arr[slotIndex];
        var item = Items.Get(slot.Id);
        if ((slot.Flags & 2) != 0) return "This item is broken.";
        if (slot.Charges == 0 && item.Type != "Potion" && !item.Stackable) return "No charges remaining.";
        int spellId = ItemSpell(item);
        if (!IsFieldUsableSpell(spellId)) return "This item cannot be used here.";

        void Consume()
        {
            if (!worn && item.Type == "Potion" && item.MaxCharges == 0)
            {
                from.TakeOffered(slotIndex, item.Id);
            }
            else if (!worn && item.DestroyedOnUse && item.MaxCharges == 0 && slot.Charges <= 1)
            {
                from.TakeOffered(slotIndex, item.Id);
            }
            else
            {
                UseCharge(arr, slotIndex);
                from.SaveMemberItems();
            }
            if (from.OwnerId == 1) Changed?.Invoke();
        }

        if (IsLightSpell(spellId))
        {
            journey.ActivateLightSpell(spellId);
            Consume();
            return item.Id == 130 ? "You light the torch."
                : item.Id == 243 ? "You light the lantern."
                : GameText.F($"Used {item.Title}.");
        }

        if (!worn && IsRestorative(item) && item.MaxCharges == 0)
            return Drink(slotIndex, targetId, from);

        bool allFriends = CombatBattle.Spellbook.TryGetValue(spellId, out var spellObj) && spellObj.Target == "AllFriends";
        var targets = allFriends ? journey.Party.Members.ToArray() : new[] { targetId };

        // Attribute-boosting potions/herbs (Function 12..19 -> 192..199)
        if (spellId is >= 192 and <= 199)
        {
            int attr = spellId - 192;
            var s = Current(targetId);
            if (s.Hp == 0) return GameText.F($"{journey.Party.Describe(targetId).Title} is unconscious.");
            var d = s.Development!;
            if (d.Attributes[attr] >= d.MaxAttributes[attr])
                return GameText.F($"{journey.Party.Describe(targetId).Title} would gain nothing from that item.");
            int gain = Math.Min(d.MaxAttributes[attr] - d.Attributes[attr], Random.Shared.Next(1, 6));
            Reward(targetId, "Attribute", "Increase", attr, gain, false);
            Consume();
            string[] attrs = ["Strength", "Intelligence", "Dexterity", "Speed", "Stamina", "Charisma", "Luck", "Anti-magic"];
            return GameText.F($"{journey.Party.Describe(targetId).Title} gained +{gain} {GameText.T(attrs[attr])}.");
        }

        // Heal All (190) / HP Heal (1, 8, 11, 18, 19) / SP Restore (185..189)
        if (spellId == 190 || spellId is 1 or 8 or 11 or 18 or 19 || spellId is >= 185 and <= 189)
        {
            bool any = false;
            int totalGain = 0;
            foreach (int tid in targets)
            {
                var old = Current(tid);
                if (old.Hp == 0 && spellId != 190) continue;
                if (spellId == 190)
                {
                    int maxHp = MaxHp(tid);
                    int gain = maxHp - old.Hp;
                    if (gain > 0 || old.Conditions != CombatCondition.None)
                    {
                        _members[tid] = old with { Hp = maxHp, Conditions = CombatCondition.None };
                        totalGain += Math.Max(0, gain);
                        any = true;
                    }
                }
                else if (spellId is >= 185 and <= 189)
                {
                    int pct = spellId switch { 185 => 10, 186 => 25, 187 => 50, 188 => 75, _ => 100 };
                    int maxSp = MaxSp(tid);
                    int gain = Math.Min(maxSp - old.Sp, maxSp * pct / 100);
                    if (gain > 0)
                    {
                        _members[tid] = old with { Sp = old.Sp + gain };
                        totalGain += gain;
                        any = true;
                    }
                }
                else
                {
                    int pct = spellId switch { 1 => 10, 8 => 25, 11 => 50, 18 => 75, _ => 25 };
                    int maxHp = MaxHp(tid);
                    int gain = Math.Min(maxHp - old.Hp, Math.Max(1, maxHp * pct / 100));
                    if (gain > 0)
                    {
                        _members[tid] = old with { Hp = old.Hp + gain };
                        totalGain += gain;
                        any = true;
                    }
                }
            }
            if (!any)
                return allFriends ? "No party member needs that right now."
                    : GameText.F($"{journey.Party.Describe(targetId).Title} would gain nothing from that item.");
            Consume();
            Changed?.Invoke();
            string unit = GameText.T(spellId is >= 185 and <= 189 ? "SP" : "HP");
            if (allFriends) return GameText.F($"The party recovered {totalGain} {unit}.");
            return GameText.F($"{journey.Party.Describe(targetId).Title} recovered {totalGain} {unit}.");
        }

        // Condition curing & revival spells (2..7, 9..10, 15..17, 20..30, 183)
        CombatCondition cureMask = spellId switch
        {
            2 or 3 => CombatCondition.Panic,
            4 or 5 => CombatCondition.Blind,
            6 or 7 => CombatCondition.Diseased,
            9 or 10 => CombatCondition.Poisoned,
            15 or 20 => CombatCondition.DeadCorpse,
            16 => CombatCondition.DeadAshes,
            17 => CombatCondition.DeadDust,
            21 or 22 => CombatCondition.Lamed,
            23 or 24 or 183 => CombatCondition.Aging,
            25 => CombatCondition.Petrified,
            26 => CombatCondition.Sleep,
            27 => CombatCondition.Irritated,
            28 => CombatCondition.Drugged,
            29 => CombatCondition.Crazy,
            30 => CombatCondition.Exhausted,
            _ => CombatCondition.None
        };
        if (cureMask == CombatCondition.None) return "This item cannot be used here.";

        bool curedAny = false;
        foreach (int tid in targets)
        {
            var old = Current(tid);
            if ((old.Conditions & cureMask) == 0) continue;
            var next = old.Conditions & ~cureMask;
            int hp = (cureMask & Dead) != 0 && (next & Dead) == 0 ? Math.Max(1, old.Hp) : old.Hp;
            _members[tid] = old with { Conditions = next, Hp = hp };
            curedAny = true;
        }
        if (!curedAny)
            return allFriends ? "No party member suffers from that affliction."
                : GameText.F($"{journey.Party.Describe(targetId).Title} does not need that right now.");
        Consume();
        Changed?.Invoke();
        return allFriends
            ? GameText.F($"Used {item.Title} on the party.")
            : GameText.F($"Used {item.Title} on {journey.Party.Describe(targetId).Title}.");
    }

    internal string Drink(int slot,int id,InventoryState? from=null)
    {
        var target=_pack.ActiveParty?.Describe(id)??PartyRoster.Get(id);
        from??=_pack;
        if ((uint)slot>=from.Bag.Length || from.Bag[slot].Empty) return "The flask is empty.";
        var item=Items.Get(from.Bag[slot].Id);
        if (!IsRestorative(item)) return "Choose a restorative potion.";
        var old=Current(id);
        bool all=item.SpellSchool=="Function" && item.SpellIndex==10;
        if (old.Hp==0 && !all) return GameText.F($"{target.Title} is unconscious.");
        bool healing=all || item.SpellSchool=="Healing";
        int max=healing ? MaxHp(id) : MaxSp(id);
        int current=healing ? old.Hp : old.Sp;
        int amount=all ? max : (healing ? item.SpellIndex switch {1=>10,8=>25,11=>50,_=>75} :
            item.SpellIndex switch {5=>10,6=>25,7=>50,8=>75,_=>100})*max/100;
        int gain=Math.Min(max-current,amount);
        if (gain<=0 && !(all && old.Conditions!=CombatCondition.None)) return GameText.F($"{target.Title} would gain nothing from that potion.");
        if (!from.TakeOffered(slot,item.Id)) return "This potion cannot be used.";
        old=Current(id);
        _members[id]=healing ? old with {Hp=current+gain,Conditions=all ? CombatCondition.None : old.Conditions} : old with {Sp=current+gain};
        Changed?.Invoke();
        return GameText.F($"{target.Title} recovered {gain} {GameText.T(healing ? "HP" : "SP")}.");
    }
    internal Dictionary<int,CombatVitals> Capture()=>new(_members);
    internal static bool Valid(Dictionary<int,CombatVitals>? save)=> save==null || save.All(kv=>
        PartyRoster.Exists(kv.Key) && kv.Value is { Hp:>=0,Sp:>=0,BattleExperience:>=0 } && kv.Value.Ammo is not (<0 or >65535) &&
        kv.Value.Hp<=ushort.MaxValue && kv.Value.Sp<=ushort.MaxValue && (int)kv.Value.Conditions is >=0 and <=65535 &&
        ValidDevelopment(kv.Value.Development) && ValidBag(kv.Value.Bag,24) && ValidBag(kv.Value.Worn,9));
    static bool ValidDevelopment(MemberDevelopment? d)=>d==null || d is {Level:>=1 and <=50,Experience:>=0,
        Slp:>=0 and <=65535,Tp:>=0 and <=65535,Apr:>=1 and <=255,HpGain:>=0 and <=65535,SpGain:>=0 and <=65535} &&
        new[]{d.Attributes,d.MaxAttributes,d.Skills,d.MaxSkills}.All(a=>a is {Length:10} && a.All(n=>n is >=0 and <=65535)) &&
        d.Spells!=null && d.Spells.Length<=120 && d.Spells.All(s=>s is >=1 and <=120) && d.Spells.Distinct().Count()==d.Spells.Length;
    static bool ValidBag(InventorySlot[]? bag,int length)=>bag==null || bag.Length==length && bag.All(s=>s.Empty ||
        Items.Exists(s.Id) && s.Amount is >=1 and <=255 && s.Flags is >=0 and <=255 && s.Charges is >=0 and <=255 && s.Recharges is >=0 and <=255);
    internal void Restore(Dictionary<int,CombatVitals>? save)
    {
        _members.Clear();
        _pendingLevelUps.Clear();
        if (save!=null) foreach (var pair in save) _members.Add(pair.Key,pair.Value);
        Changed?.Invoke();
    }
}
