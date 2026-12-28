using System;
using System.Linq;

internal enum DropRejectReason { None, Full, TooHeavy, Unavailable }

internal sealed partial class InventoryState
{
    internal DropRejectReason CanAcceptItem(InventorySlot slot)
    {
        if (slot.Empty) return DropRejectReason.Unavailable;
        if (Insert(Bag, slot, slot.Amount) == null) return DropRejectReason.Full;
        var item = Items.Get(slot.Id);
        if (CarriedWeight + (long)item.Weight * slot.Amount > WeightLimit) return DropRejectReason.TooHeavy;
        return DropRejectReason.None;
    }

    internal int OwnerId { get; }=1;
    readonly Action<InventoryState>? _saveMember;
    internal Func<int>? Strength;
    internal int WeightLimit=>Strength==null ? MaxWeight : Math.Max(0,Strength())*Items.CarryGramsPerStrength+Math.Max(0,ExtraCarryKg)*1000+999;

    internal InventoryState(int id,InventorySlot[] bag,InventorySlot[] worn,Func<int> strength,Action<InventoryState>? save,MemberPurse? purse=null)
    {
        OwnerId=id;
        Bag=bag;
        Worn=worn;
        Strength=strength;
        _saveMember=save;
        _gold=purse?.Gold??0;
        _food=purse?.Food??0;
    }

    internal void SaveMemberItems()=>_saveMember?.Invoke(this);

    internal string GiveTo(InventoryState recipient,bool fromGear,int index)
    {
        var source=fromGear ? Worn : Bag;
        if (OwnerId==recipient.OwnerId || (uint)index>=source.Length || source[index].Empty) return "Choose another companion.";
        var slot=source[index];
        if (slot.Immovable || fromGear && (slot.Flags&4)!=0) return "That item cannot be removed.";
        var item=Items.Get(slot.Id);
        var name=recipient.Owner.Title;
        if (recipient.CarriedWeight+(long)item.Weight*slot.Amount>recipient.WeightLimit) return GameText.F($"{name} cannot carry that weight.");
        var packed=Insert(recipient.Bag,slot,slot.Amount);
        if (packed==null) return GameText.F($"{name} has no room in the pack.");
        source[index]=default;
        recipient.Bag=packed;
        SaveMemberItems();
        recipient.SaveMemberItems();
        recipient.ItemsAcquired?.Invoke();
        EquipmentMoved?.Invoke();
        return GameText.F($"{name} received {item.Title}")+(slot.Amount==1 ? "." : $" ×{slot.Amount}.");
    }
}

internal sealed partial class PartyVitals
{
    internal InventorySlot[] ReadSlots(int id,bool gear=false)
    {
        if(id==1) return gear ? _pack.Worn : _pack.Bag;
        var saved=Get(id);
        if((gear ? saved?.Worn : saved?.Bag) is {} slots) return slots;
        if(!_initialPacks.TryGetValue(id,out var initial))
        {
            var g=CombatBattle.Profiles[id].Growth!;
            _initialPacks[id]=initial=(g.Bag.Select(InventorySlot.From).ToArray(),g.Worn.Select(InventorySlot.From).ToArray());
        }
        return gear ? initial.Worn : initial.Bag;
    }

    readonly System.Collections.Generic.Dictionary<int,(InventorySlot[] Bag,InventorySlot[] Worn)> _initialPacks=new();

    internal InventoryState InventoryFor(int id,bool staged=false)
    {
        if(id==1)
        {
            if(!staged) return _pack;
            var copy=new InventoryState{ActiveParty=_pack.ActiveParty,Strength=_pack.Strength};
            copy.Restore(_pack.Capture());
            return copy;
        }
        var state=Current(id);
        var bag=ReadSlots(id).ToArray();
        var worn=ReadSlots(id,true).ToArray();
        // Early saves tracked shots fired with a count and could still contain the original unspent stack.
        if(state.Ammo is int remaining && CombatBattle.WeaponTypes.TryGetValue(worn[3].Id,out var weapon) && weapon.Uses!=0)
        {
            int excess=bag.Append(worn[5]).Where(s=>CombatBattle.IsAmmo(s.Id,weapon.Uses)).Sum(s=>s.Amount)-remaining;
            void Trim(InventorySlot[] slots,int index)
            {
                var s=slots[index];
                if(excess<=0 || !CombatBattle.IsAmmo(s.Id,weapon.Uses)) return;
                int n=Math.Min(s.Amount,excess);
                slots[index]=s.Less(n); excess-=n;
            }
            Trim(worn,5);
            for(int i=0;i<bag.Length && excess>0;i++) Trim(bag,i);
        }
        return new(id,bag,worn,()=>Attribute(id,0),staged ? null : StoreInventory,_pack.Purse(id)){ActiveParty=_pack.ActiveParty};
    }

    internal int WeightLimitOf(int id)=>Math.Max(0,Attribute(id,0))*Items.CarryGramsPerStrength+Math.Max(0,InventoryState.ExtraCarryKg)*1000+999;

    internal int CarriedWeightOf(int id)
    {
        int total=0;
        var bag=ReadSlots(id,false);
        for(int i=0;i<bag.Length;i++) if(!bag[i].Empty) total+=Items.Get(bag[i].Id).Weight*bag[i].Amount;
        var worn=ReadSlots(id,true);
        for(int i=0;i<worn.Length;i++) if(!worn[i].Empty) total+=Items.Get(worn[i].Id).Weight*worn[i].Amount;
        var purse=_pack.Purse(id);
        return total+purse.Gold*Items.GoldWeight+purse.Food*Items.FoodWeight;
    }

    internal void StoreInventory(InventoryState pack)
    {
        int id=pack.OwnerId;
        if(id==1) { _pack.Restore(pack.Capture()); return; }
        var member=Current(id) with {Bag=pack.Bag,Worn=pack.Worn,Ammo=null};
        _members[id]=member;
        Put(id,member with {Hp=Math.Min(member.Hp,MaxHp(id)),Sp=Math.Min(member.Sp,MaxSp(id))});
    }

    // The exported companion statistics already include bonuses from the initial equipment.
    int EquipmentChange(int id,Func<InventorySlot,int> bonus)
    {
        if (id==1) return _pack.Worn.Sum(bonus);
        if (Get(id)?.Worn is not {} worn) return 0;
        return worn.Sum(bonus)-CombatBattle.Profiles[id].Growth!.Worn.Select(InventorySlot.From).Sum(bonus);
    }

    int ItemChange(int id,Func<ItemDefinition,int> value)=>EquipmentChange(id,s=>
        s.Empty || (s.Flags&2)!=0 ? 0 : value(Items.Get(s.Id))*((s.Flags&4)==0 ? 1 : -1));
}
