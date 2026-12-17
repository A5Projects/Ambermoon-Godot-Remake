using System;
using System.Collections.Generic;

internal sealed partial class InventoryState
{
    internal static bool UseGlobalFunds { get; set; } = true;
    int _gold,_food;
    readonly Dictionary<int,MemberPurse> _purses=[];
    internal PartyRoster? ActiveParty;
    internal Companion Owner=>ActiveParty?.Describe(OwnerId)??PartyRoster.Get(OwnerId);

    internal MemberPurse Purse(int id)
    {
        if(id==OwnerId) return new(_gold,_food);
        if(_purses.TryGetValue(id,out var saved)) return saved;
        var original=CombatBattle.Profiles[id];
        return new(original.Gold,original.Food);
    }

    internal void SetPurse(int id,MemberPurse purse)
    {
        if(id==OwnerId) { _gold=purse.Gold; _food=purse.Food; }
        else _purses[id]=purse;
    }

    int PartyFunds(bool coins)
    {
        int total=coins ? _gold : _food;
        if(OwnerId==1 && ActiveParty!=null)
            foreach(int id in ActiveParty.Members)
                if(id!=OwnerId)
                {
                    var purse=Purse(id);
                    total+=coins ? purse.Gold : purse.Food;
                }
        return total;
    }

    internal bool TrySpendMemberFood(int memberId, bool global)
    {
        var own = Purse(memberId);
        if (own.Food >= 1)
        {
            SetPurse(memberId, own with { Food = own.Food - 1 });
            return true;
        }
        if (!global) return false;
        if (OwnerId == 1 && ActiveParty != null)
        {
            int bestId = 0, bestFood = 0;
            foreach (int id in ActiveParty.Members)
            {
                int f = Purse(id).Food;
                if (f > bestFood) { bestFood = f; bestId = id; }
            }
            if (bestId != 0 && bestFood > 0)
            {
                var donor = Purse(bestId);
                SetPurse(bestId, donor with { Food = donor.Food - 1 });
                return true;
            }
        }
        return false;
    }

    // Splits a trader gold cost roughly equally across all active party members carrying gold.
    // Rounding remainders are taken 1 gold at a time from the richest carriers (tie-breaking on trader, then party order).
    internal Dictionary<int, int>? ComputeEqualGoldSplit(int amount, InventoryState? prefer = null)
    {
        if (amount < 0) return null;
        var split = new Dictionary<int, int>();
        if (amount == 0) return split;
        if (OwnerId != 1 || ActiveParty == null)
        {
            if (_gold < amount) return null;
            split[OwnerId] = amount;
            return split;
        }

        var members = ActiveParty.Members;
        var avail = new Dictionary<int, int>(members.Count);
        long total = 0;
        foreach (int id in members)
        {
            int g = Purse(id).Gold;
            avail[id] = g;
            split[id] = 0;
            total += g;
        }
        if (total < amount) return null;

        int remaining = amount;
        int preferId = prefer?.OwnerId ?? OwnerId;
        var payers = new List<int>(members.Count);
        while (remaining > 0)
        {
            payers.Clear();
            foreach (int id in members)
                if (avail[id] > 0) payers.Add(id);
            if (payers.Count == 0) return null;

            if (remaining < payers.Count)
            {
                payers.Sort((a, b) =>
                {
                    int cmp = avail[b].CompareTo(avail[a]);
                    if (cmp != 0) return cmp;
                    bool aPref = a == preferId, bPref = b == preferId;
                    if (aPref != bPref) return aPref ? -1 : 1;
                    return 0;
                });
                for (int i = 0; i < remaining; i++)
                {
                    int id = payers[i];
                    split[id] += 1;
                    avail[id] -= 1;
                }
                remaining = 0;
                break;
            }

            int share = remaining / payers.Count;
            int taken = 0;
            foreach (int id in payers)
            {
                int take = Math.Min(share, avail[id]);
                split[id] += take;
                avail[id] -= take;
                taken += take;
            }
            remaining -= taken;
            if (taken == 0) break;
        }
        return remaining == 0 ? split : null;
    }

    internal void ApplyGoldSplit(Dictionary<int, int> split, InventoryState? prefer = null)
    {
        foreach (var (id, take) in split)
        {
            if (take <= 0) continue;
            var p = Purse(id);
            var updated = p with { Gold = p.Gold - take };
            SetPurse(id, updated);
            if (prefer != null && prefer != this && prefer.OwnerId == id)
                prefer.SetPurse(id, updated);
        }
    }

    internal bool TrySpendPersonalGold(int amount, InventoryState trader)
    {
        var p = Purse(trader.OwnerId);
        if (amount < 0 || p.Gold < amount) return false;
        var updated = p with { Gold = p.Gold - amount };
        SetPurse(trader.OwnerId, updated);
        if (trader != this) trader.SetPurse(trader.OwnerId, updated);
        return true;
    }

    // Services accept pooled payment. Debit the leader first, then the active companions
    // in party order. A traveller who leaves takes their remaining funds with them.
    void SpendPartyFunds(int amount,bool coins,InventoryState? prefer=null)
    {
        if(prefer!=null && prefer!=this && OwnerId==1)
        {
            var p=Purse(prefer.OwnerId);
            int ownPrefer=Math.Min(amount,coins ? p.Gold : p.Food);
            if(ownPrefer>0)
            {
                var updated=coins ? p with {Gold=p.Gold-ownPrefer} : p with {Food=p.Food-ownPrefer};
                _purses[prefer.OwnerId]=updated;
                prefer.SetPurse(prefer.OwnerId,updated);
                amount-=ownPrefer;
            }
            if(amount==0) return;
        }
        int own=Math.Min(amount,coins ? _gold : _food);
        if(coins) _gold-=own; else _food-=own;
        amount-=own;
        if(amount==0 || OwnerId!=1 || ActiveParty==null) return;
        foreach(int id in ActiveParty.Members)
        {
            if(id==OwnerId || prefer!=null && id==prefer.OwnerId) continue;
            var purse=Purse(id);
            int n=Math.Min(amount,coins ? purse.Gold : purse.Food);
            if(n==0) continue;
            _purses[id]=coins ? purse with {Gold=purse.Gold-n} : purse with {Food=purse.Food-n};
            amount-=n;
            if(amount==0) break;
        }
    }
}
