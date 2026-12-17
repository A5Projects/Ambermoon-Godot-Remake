using System;
using System.Collections.Generic;
using System.Linq;

public sealed partial class Quest
{
    internal int PartyItemCount(int item)=>Party.Members.Sum(id=>MemberItemCount(id,item));
    internal int MemberItemCount(int id,int item)=>Vitals.ReadSlots(id).Concat(Vitals.ReadSlots(id,true))
        .Where(s=>s.Id==item).Sum(s=>s.Amount);
    internal bool HasPartyItem(int item)=>Party.Members.Any(id=>MemberItemCount(id,item)>0);

    internal void RemovePartyItems(int item,int quantity)
    {
        foreach(int id in Party.Members)
        {
            if(quantity<=0) break;
            if(MemberItemCount(id,item)>0) quantity-=Vitals.InventoryFor(id).RemoveScriptedItems(item,quantity);
        }
    }
}

// Dialogue scripts can remove multiple items, reserve the offered slot and grant a reward.
// Keep every owner detached until the exchange succeeds and the reply is acknowledged.
internal sealed class ConversationExchange(Quest quest)
{
    readonly Dictionary<int,InventoryState> _changed=new();
    internal InventoryState Pack(int id)
    {
        if(!_changed.TryGetValue(id,out var pack)) _changed[id]=pack=quest.Vitals.InventoryFor(id,true);
        return pack;
    }
    internal int MemberFunds(int id,bool gold)
    {
        var purse=_changed.TryGetValue(id,out var pack) ? pack.Purse(id) : quest.Inventory.Purse(id);
        return gold ? purse.Gold : purse.Food;
    }
    internal int Funds(int id,bool gold)=>InventoryState.UseGlobalFunds
        ? quest.Party.Members.Sum(m=>MemberFunds(m,gold))
        : MemberFunds(id,gold);
    bool PayPersonal(int id,int amount,bool gold)
    {
        if(MemberFunds(id,gold)<amount) return false;
        if(amount==0) return true;
        var pack=Pack(id);
        var purse=pack.Purse(id);
        pack.SetPurse(id,gold ? purse with {Gold=purse.Gold-amount} : purse with {Food=purse.Food-amount});
        return true;
    }
    internal bool Pay(int id,int amount,bool gold)
    {
        if(Funds(id,gold)<amount) return false;
        if(amount==0) return true;
        if(!InventoryState.UseGlobalFunds) return PayPersonal(id,amount,gold);
        RemoveFunds(amount,gold);
        return true;
    }
    internal void RemoveFunds(int amount,bool gold,int preferredMember=0)
    {
        var party=quest.Party.Members;
        int remaining=Math.Min(amount,party.Sum(id=>MemberFunds(id,gold)));
        if(!InventoryState.UseGlobalFunds && preferredMember!=0 && party.Contains(preferredMember))
        {
            int own=Math.Min(remaining,MemberFunds(preferredMember,gold));
            PayPersonal(preferredMember,own,gold);
            remaining-=own;
            if(remaining==0) return;
        }
        int share=remaining/party.Count, extras=remaining%party.Count;
        foreach(int id in party)
        {
            int target=share+(extras>0 ? 1 : 0);
            int paid=Math.Min(MemberFunds(id,gold),target);
            PayPersonal(id,paid,gold);
            remaining-=paid;
            if(extras>0 && paid==target) extras--;
        }
        foreach(int id in party)
        {
            if(remaining==0) break;
            int paid=Math.Min(remaining,MemberFunds(id,gold));
            PayPersonal(id,paid,gold);
            remaining-=paid;
        }
    }

    internal int ItemCount(int item)=>quest.Party.Members.Sum(id=>_changed.TryGetValue(id,out var pack)
        ? pack.CountItem(item) : quest.MemberItemCount(id,item));
    internal void Remove(int item,int count,int offeredMember,int reservedSlot)
    {
        foreach(int id in quest.Party.Members)
        {
            if(count<=0) break;
            if(!_changed.ContainsKey(id) && quest.MemberItemCount(id,item)==0) continue;
            count-=Pack(id).RemoveScriptedItems(item,count,id==offeredMember ? reservedSlot : -1);
        }
    }
    internal void Commit()
    {
        foreach(var pack in _changed.Values) quest.Vitals.StoreInventory(pack);
        foreach(var pack in _changed.Values.Where(p=>p.OwnerId!=1))
            quest.Inventory.SetPurse(pack.OwnerId,pack.Purse(pack.OwnerId));
    }
}
