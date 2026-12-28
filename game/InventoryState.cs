using System;
using System.Collections.Generic;
using System.Linq;

// Original item slots carry flags and remaining charges separately from the definition.
internal readonly record struct InventorySlot(int Id, int Amount, int Flags, int Charges, int Recharges=0)
{
    internal bool Empty => Id == 0;
    internal bool Immovable => (Flags & 8) != 0;
    internal InventorySlot Less(int n) => n == Amount ? default : this with { Amount = Amount - n };
    internal bool Matches(InventorySlot other) => Id == other.Id && Flags == other.Flags && Charges == other.Charges && Recharges == other.Recharges;
    internal static InventorySlot From(int[] s) => s[0] == 0 ? default : new(s[0], s[1], s[2], s[3],s.Length>4 ? s[4] : 0);
}

internal sealed record MemberPurse(int Gold,int Food);
internal sealed record InventoryChestStock(InventorySlot[] Slots, int Gold, int Food);
internal sealed record InventorySave(int Gold, int Food, InventorySlot[] Bag, InventorySlot[] Worn,
    Dictionary<int,InventorySlot[]> Stores, Dictionary<int,InventoryChestStock> Chests,
    int EarnedExperience = 0, int EarnedSpellLearningPoints = 0, Dictionary<int,MemberPurse>? Purses=null);

internal sealed partial class InventoryState
{
    internal static readonly string[] GearNames = { "Neck", "Head", "Chest", "RightHand", "Body", "LeftHand", "RightFinger", "Feet", "LeftFinger" };
    private const int RightHand = 3, LeftHand = 5, RightFinger = 6, LeftFinger = 8;
    private readonly Dictionary<int,InventorySlot[]> _stores = new();
    private readonly Dictionary<int,InventoryChestStock> _chests = new();
    internal InventorySlot[] Bag { get; private set; } = Array.Empty<InventorySlot>();
    internal InventorySlot[] Worn { get; private set; } = Array.Empty<InventorySlot>();
    internal int Gold => PartyFunds(true);
    internal int Food => PartyFunds(false);
    internal int EarnedExperience { get; private set; }
    internal int EarnedSpellLearningPoints { get; private set; }
    internal event Action? CoinsExchanged;
    internal event Action? ItemsAcquired;
    internal event Action? EquipmentMoved;
    private static InventoryHero Hero => Items.Catalog.Hero;
    internal int CarriedWeight => Bag.Concat(Worn).Where(s => !s.Empty).Sum(s => Items.Get(s.Id).Weight * s.Amount) + _gold * Items.GoldWeight + _food * Items.FoodWeight;
    internal static int ExtraCarryKg { get; set; }
    internal static int MaxWeight => Hero.Attributes["Strength"] * Items.CarryGramsPerStrength + ExtraCarryKg * 1000 + 999;
    internal int Damage => Hero.BaseDamage + Worn.Sum(s => Bonus(s,x => x.Damage));
    internal int Defense => Hero.BaseDefense + Worn.Sum(s => Bonus(s,x => x.Defense));
    internal int MaxHp => Math.Max(1,Hero.MaxHp+Worn.Sum(s=>Bonus(s,i=>i.Hp)));
    internal int MaxSp => Math.Max(0,Hero.MaxSp+Worn.Sum(s=>Bonus(s,i=>i.Sp)));
    private static int Bonus(InventorySlot s, Func<ItemDefinition,int> value) =>
        s.Empty || (s.Flags & 2) != 0 ? 0 : value(Items.Get(s.Id)) * ((s.Flags & 4) == 0 ? 1 : -1);
    internal bool HasItem(int id) => Bag.Concat(Worn).Any(s => s.Id == id && s.Amount > 0);
    internal int CountItem(int id) => Bag.Concat(Worn).Where(s => s.Id == id).Sum(s => s.Amount);

    internal InventoryState() => ResetState();
    internal void Reset()
    {
        ExtraCarryKg = 0;
        ResetState();
    }
    private void ResetState()
    {
        Bag = Hero.Inventory.Select(InventorySlot.From).ToArray();
        Worn = GearNames.Select(name => InventorySlot.From(Hero.Equipment[name])).ToArray();
        _gold = Hero.Gold;
        _food = Hero.Food;
        _purses.Clear();
        EarnedExperience = EarnedSpellLearningPoints = 0;
        _stores.Clear();
        _chests.Clear();
    }

    internal InventorySlot[] Store(int id)
    {
        if (!_stores.TryGetValue(id,out var slots))
            _stores[id] = slots = Items.Catalog.Shops[id].Slots.Select(InventorySlot.From).ToArray();
        return slots;
    }

    internal InventoryChestStock Chest(int id)
    {
        if (!_chests.TryGetValue(id,out var stock))
        {
            var data = Items.Catalog.Chests[id];
            _chests[id] = stock = new(data.Slots.Select(InventorySlot.From).ToArray(),data.Gold,data.Food);
        }
        return stock;
    }

    internal void RestoreChest(int id,InventoryChestStock contents)=>_chests[id]=contents;

    internal InventorySave Capture() => new(_gold, _food, (InventorySlot[])Bag.Clone(), (InventorySlot[])Worn.Clone(),
        _stores.ToDictionary(p => p.Key, p => (InventorySlot[])p.Value.Clone()),
        _chests.ToDictionary(p => p.Key, p => p.Value with { Slots = (InventorySlot[])p.Value.Slots.Clone() }),
        EarnedExperience,EarnedSpellLearningPoints,new(_purses));

    internal static bool Valid(InventorySave s)
    {
        static bool Slots(InventorySlot[]? slots, int count, bool shop = false) => slots?.Length == count &&
            slots.All(i => i.Empty ? i == default : Items.Exists(i.Id) && i.Amount > 0 &&
                (i.Amount <= 99 || shop && i.Amount == 255) && i.Flags is >= 0 and <= 255 && i.Charges is >= 0 and <= 255 && i.Recharges is >=0 and <=255);
        return s.Gold is >= 0 and <= 65535 && s.Food is >= 0 and <= 65535 && Slots(s.Bag,24) && Slots(s.Worn,9) &&
            (s.Purses==null || s.Purses.All(p=>p.Key!=1 && PartyRoster.Exists(p.Key) && p.Value is { Gold:>=0 and <=65535,Food:>=0 and <=65535 })) &&
            s.Stores != null && s.Stores.All(p => Items.Catalog.Shops.ContainsKey(p.Key) && Slots(p.Value,24,true)) &&
            s.Chests != null && s.Chests.All(p => Items.Catalog.Chests.ContainsKey(p.Key) && p.Value is { Gold: >= 0, Food: >= 0 } &&
                Slots(p.Value.Slots,24));
    }

    internal void Restore(InventorySave? s)
    {
        if (s == null) Reset(); else ResetState();
        if (s == null) return;
        Bag = (InventorySlot[])s.Bag.Clone();
        Worn = (InventorySlot[])s.Worn.Clone();
        _gold = s.Gold;
        _food = s.Food;
        if(s.Purses!=null) foreach(var p in s.Purses) _purses[p.Key]=p.Value;
        EarnedExperience = s.EarnedExperience;
        EarnedSpellLearningPoints = s.EarnedSpellLearningPoints;
        foreach (var p in s.Stores) _stores[p.Key] = (InventorySlot[])p.Value.Clone();
        foreach (var p in s.Chests) _chests[p.Key] = p.Value with { Slots = (InventorySlot[])p.Value.Slots.Clone() };
    }

    internal bool TryGiveGold(int n)
    {
        if (n <= 0 || n > ushort.MaxValue - _gold) return false;
        _gold += n;
        return true;
    }
    internal bool TryGiveFood(int n)
    {
        if (n <= 0 || n > ushort.MaxValue - _food) return false;
        _food += n;
        return true;
    }
    internal bool TrySpendGold(int amount)
    {
        if (amount<0 || Gold<amount) return false;
        SpendPartyFunds(amount,true);
        if (amount>0) CoinsExchanged?.Invoke();
        return true;
    }
    internal bool TrySpendFood(int amount)
    {
        if (amount<0 || Food<amount) return false;
        SpendPartyFunds(amount,false);
        return true;
    }
    internal int AvailableGoldFor(int memberId) => UseGlobalFunds ? Gold : Purse(memberId).Gold;

    internal bool TrySpendGoldFor(int memberId, int amount, InventoryState? memberPack = null)
    {
        if (amount < 0) return false;
        if (UseGlobalFunds)
        {
            if (!TrySpendGold(amount)) return false;
            if (memberPack != null && memberPack != this)
                memberPack.SetPurse(memberPack.OwnerId, Purse(memberPack.OwnerId));
            return true;
        }
        var purse = Purse(memberId);
        if (purse.Gold < amount) return false;
        if (amount > 0)
        {
            var updated = purse with { Gold = purse.Gold - amount };
            SetPurse(memberId, updated);
            if (memberPack != null && memberPack != this && memberPack.OwnerId == memberId)
                memberPack.SetPurse(memberId, updated);
            CoinsExchanged?.Invoke();
        }
        return true;
    }

    internal bool BuyRations(int price, int amount) => BuyRations(price, amount, this, out _);

    internal bool BuyRations(int price, int amount, InventoryState? recipient, out string message)
    {
        recipient ??= this;
        if (price < 1 || amount < 1 || (long)price * amount > int.MaxValue)
        {
            message = "Choose an available quantity.";
            return false;
        }
        int cost = price * amount;
        var purse = Purse(recipient.OwnerId);
        if (amount > ushort.MaxValue - purse.Food)
        {
            message = "You cannot hold that many rations.";
            return false;
        }
        Dictionary<int, int>? split = null;
        int recipientGoldDeduct;
        if (UseGlobalFunds)
        {
            split = ComputeEqualGoldSplit(cost, recipient);
            if (split == null) { message = "You do not have enough gold."; return false; }
            recipientGoldDeduct = split.GetValueOrDefault(recipient.OwnerId, 0);
        }
        else
        {
            if (cost > purse.Gold) { message = "You do not have enough gold."; return false; }
            recipientGoldDeduct = cost;
        }
        if (recipient.CarriedWeight + (long)amount * Items.FoodWeight - (long)recipientGoldDeduct * Items.GoldWeight > recipient.WeightLimit)
        {
            message = "That would be too heavy to carry.";
            return false;
        }
        if (UseGlobalFunds) ApplyGoldSplit(split!, recipient);
        else TrySpendPersonalGold(cost, recipient);
        var updated = Purse(recipient.OwnerId) with { Food = purse.Food + amount };
        SetPurse(recipient.OwnerId, updated);
        if (recipient != this) recipient.SetPurse(recipient.OwnerId, updated);
        CoinsExchanged?.Invoke();
        message = GameText.F($"Bought {amount} {(amount == 1 ? GameText.T("ration") : GameText.T("rations"))} for {cost} gold.");
        return true;
    }

    internal static bool CanDropItem(InventorySlot slot) =>
        !slot.Empty && !slot.Immovable && (Items.Get(slot.Id).Flags & 2) != 0;

    internal string Drop(int index)
    {
        if (index < 0 || index >= Bag.Length || Bag[index].Empty) return "Choose an item from the pack.";
        var slot = Bag[index];
        if (slot.Immovable) return "That item cannot be removed.";
        var item = Items.Get(slot.Id);
        if ((item.Flags & 2) == 0) return "Important items cannot be dropped.";
        int amount = slot.Amount;
        Bag[index] = default;
        SaveMemberItems();
        EquipmentMoved?.Invoke();
        return amount == 1
            ? GameText.F($"Dropped {item.Title}.")
            : GameText.F($"Dropped {item.Title} ×{amount}.");
    }

    internal string DropFunds(int memberId, bool gold, int amount, InventoryState? memberPack = null)
    {
        var purse = Purse(memberId);
        int available = gold ? purse.Gold : purse.Food;
        if (amount <= 0 || available <= 0)
            return gold ? "There is no gold to drop." : "There are no rations to drop.";
        int dropped = Math.Min(amount, available);
        var updated = gold ? purse with { Gold = purse.Gold - dropped } : purse with { Food = purse.Food - dropped };
        SetPurse(memberId, updated);
        if (memberPack != null && memberPack != this && memberPack.OwnerId == memberId)
            memberPack.SetPurse(memberId, updated);
        if (gold) CoinsExchanged?.Invoke(); else EquipmentMoved?.Invoke();
        return gold
            ? GameText.F($"Dropped {dropped} gold.")
            : GameText.F($"Dropped {dropped} {(dropped == 1 ? GameText.T("ration") : GameText.T("rations"))}.");
    }

    // Work on a copy so purchases, sales and loot can check every limit before changing either owner's stock.
    private static InventorySlot[]? Insert(InventorySlot[] into, InventorySlot incoming, int n, bool shop = false)
    {
        if (n < 1 || n > 99 * into.Length) return null;
        var next = (InventorySlot[])into.Clone();
        int max = shop || Items.Get(incoming.Id).Stackable ? 99 : 1;
        for (int i = 0; i < next.Length && n > 0; ++i)
        {
            var slot = next[i];
            if (!slot.Matches(incoming)) continue;
            if (shop && slot.Amount == 255) return next;
            int fill = Math.Min(n, Math.Max(0,max - slot.Amount));
            next[i] = slot with { Amount = slot.Amount + fill };
            n -= fill;
        }
        for (int i = 0; i < next.Length && n > 0; ++i)
        {
            if (!next[i].Empty) continue;
            int fill = Math.Min(n,max);
            next[i] = incoming with { Amount = fill };
            n -= fill;
        }
        return n == 0 ? next : null;
    }

    internal bool TryGiveItem(int id, int quantity, out string message)
    {
        if (!Items.Exists(id)) { message = "Unknown item."; return false; }
        var definition = Items.Get(id);
        var next = Insert(Bag,new(id,1,definition.DefaultSlotFlags,definition.InitialCharges),quantity);
        if (next == null) { message = "The pack has no room for that quantity."; return false; }
        Bag = next;
        message = GameText.F($"Received {definition.Title} ×{quantity}.");
        ItemsAcquired?.Invoke();
        return true;
    }

    // NPC scripts remove one offered unit only at Interact. Explicit AddItem
    // removal events can also consume other items, first from the pack, then gear.
    internal bool TakeOffered(int index,int id)
    {
        if ((uint)index>=Bag.Length || Bag[index].Id!=id || Bag[index].Immovable) return false;
        Bag[index]=Bag[index].Less(1);
        SaveMemberItems();
        return true;
    }

    internal int RemoveScriptedItems(int id,int amount,int offeredSlot=-1)
    {
        int requested=amount;
        foreach (var slots in new[]{Bag,Worn})
        for (int i=0;i<slots.Length && amount>0;i++)
        {
            if (slots[i].Id!=id) continue;
            int reserved=slots==Bag && i==offeredSlot ? 1 : 0;
            int n=Math.Min(slots[i].Amount-reserved,amount);
            slots[i]=slots[i].Less(n);
            amount-=n;
        }
        if(amount<requested) SaveMemberItems();
        return requested-amount;
    }

    internal void EarnReward(string type,int amount)
    {
        if (type=="Experience") EarnedExperience+=amount;
        if (type=="SpellLearningPoints") EarnedSpellLearningPoints+=amount;
    }

    internal static int SellPrice(int id,int charisma=-1)
    {
        int price = Items.Get(id).Price;
        int cha = charisma >= 0 ? charisma : Hero.Attributes["Charisma"];
        return price / 3 + cha / 10 * price / 100;
    }

    internal string Trade(int storeId, int index, int n, bool buy, InventoryState? trader=null, int charisma=-1)
    {
        trader ??= this;
        var shop = Store(storeId);
        var row = buy ? shop : trader.Bag;
        if (index < 0 || index >= row.Length || row[index].Empty || n < 1 || n > 99) return "Choose an item and quantity.";
        var slot = row[index];
        if (n > slot.Amount) return "There are fewer than that here.";
        var item = Items.Get(slot.Id);
        if (buy)
        {
            int cost = item.Price * n;
            Dictionary<int, int>? split = null;
            int traderDeduct;
            if (UseGlobalFunds)
            {
                split = ComputeEqualGoldSplit(cost, trader);
                if (split == null) return "You do not have enough gold.";
                traderDeduct = split.GetValueOrDefault(trader.OwnerId, 0);
            }
            else
            {
                if (cost > Purse(trader.OwnerId).Gold) return "You do not have enough gold.";
                traderDeduct = cost;
            }
            if (trader.CarriedWeight + (long)item.Weight*n - (long)traderDeduct*Items.GoldWeight > trader.WeightLimit)
                return "That would be too heavy to carry.";
            var next = Insert(trader.Bag,slot,n);
            if (next == null) return "Your pack is full.";
            trader.Bag = next;
            if (UseGlobalFunds) ApplyGoldSplit(split!, trader);
            else TrySpendPersonalGold(cost, trader);
            if (slot.Amount < 255) shop[index] = slot.Less(n);
            trader.SaveMemberItems();
            ItemsAcquired?.Invoke();
            CoinsExchanged?.Invoke();
            return GameText.F($"Bought {item.Title} ×{n} for {cost} gold.");
        }
        if (Items.Catalog.Shops[storeId].Library || !item.Saleable || (slot.Flags & 10) != 0)
            return "The trader will not buy this item.";
        int price = SellPrice(slot.Id,charisma) * n;
        var purse = Purse(trader.OwnerId);
        if (price > ushort.MaxValue - purse.Gold) return "You cannot hold that much gold.";
        if (trader.CarriedWeight - (long)item.Weight*n + (long)price*Items.GoldWeight > trader.WeightLimit)
            return "You cannot carry that much gold.";
        var stock = Insert(shop,slot,n,true);
        if (stock == null) return "The trader has no room for that.";
        _stores[storeId] = stock;
        trader.Bag[index] = slot.Less(n);
        var nextPurse = purse with { Gold = purse.Gold + price };
        SetPurse(trader.OwnerId,nextPurse);
        if (trader != this) trader.SetPurse(trader.OwnerId,nextPurse);
        trader.SaveMemberItems();
        CoinsExchanged?.Invoke();
        return GameText.F($"Sold {item.Title} ×{n} for {price} gold.");
    }

    internal string Loot(int chestId, int index, int n)=>Loot(Chest(chestId).Slots,index,n);
    internal string Loot(InventorySlot[] stock, int index, int n,InventoryState? recipient=null)
    {
        recipient??=this;
        if (index < 0 || index >= stock.Length) return "Select something to take.";
        var slot = stock[index];
        if (slot.Empty || n <= 0 || n > slot.Amount) return "Choose an available quantity.";
        string? failure=recipient.PackLoot(stock,index,n);
        if(failure!=null) return failure;
        NotifyLoot(recipient);
        return GameText.F($"Took {Items.Get(slot.Id).Title} ×{n}.");
    }

    string? PackLoot(InventorySlot[] stock,int index,int n)
    {
        var slot=stock[index];
        if (CarriedWeight + (long)Items.Get(slot.Id).Weight*n > WeightLimit) return "That would be too heavy to carry.";
        var next = Insert(Bag,slot,n);
        if (next == null) return "Your pack is full.";
        Bag = next;
        stock[index] = slot.Less(n);
        return null;
    }

    void NotifyLoot(InventoryState recipient)
    {
        recipient.SaveMemberItems();
        ItemsAcquired?.Invoke();
        EquipmentMoved?.Invoke();
    }

    internal int LootAllItems(InventorySlot[] stock,InventoryState recipient)
    {
        int taken=0;
        for(int i=0;i<stock.Length;i++)
        {
            var slot=stock[i];
            if(slot.Empty) continue;
            var item=Items.Get(slot.Id);
            int stackLimit=item.Stackable ? 99 : 1;
            int room=recipient.Bag.Sum(s=>s.Empty ? stackLimit : s.Matches(slot) ? Math.Max(0,stackLimit-s.Amount) : 0);
            int amount=Math.Min(slot.Amount,room);
            if(item.Weight>0) amount=Math.Min(amount,Math.Max(0,recipient.WeightLimit-recipient.CarriedWeight)/item.Weight);
            if(amount>0 && recipient.PackLoot(stock,i,amount)==null) taken+=amount;
        }
        if(taken>0) NotifyLoot(recipient);
        return taken;
    }

    internal string TakeFunds(int chestId,bool gold)
    {
        var chest = Chest(chestId);
        return TakeFunds(chest,gold,c=>_chests[chestId]=c);
    }
    internal string TakeFunds(InventoryChestStock chest,bool gold,Action<InventoryChestStock> update,InventoryState? recipient=null)
    {
        recipient??=this;
        int available = gold ? chest.Gold : chest.Food;
        int qty = Math.Min(available,Math.Min(ushort.MaxValue - (gold ? recipient._gold : recipient._food),
            Math.Max(0,recipient.WeightLimit-recipient.CarriedWeight) / (gold ? Items.GoldWeight : Items.FoodWeight)));
        if (qty == 0) return available == 0 ? "None left here." : "You cannot carry any more.";
        if (gold) recipient._gold+=qty; else recipient._food+=qty;
        if(recipient!=this) _purses[recipient.OwnerId]=new(recipient._gold,recipient._food);
        update(gold ? chest with {Gold=available-qty} : chest with {Food=available-qty});
        if (gold) CoinsExchanged?.Invoke(); else EquipmentMoved?.Invoke();
        return GameText.F($"Took {qty} {GameText.T(gold ? "gold" : "rations")}.");
    }

    internal string StoreInChest(int chestId, int packIndex, int n, InventoryState? donor = null, int targetSlot = -1) =>
        StoreInChest(Chest(chestId), packIndex, n, c => _chests[chestId] = c, donor, allowImportant: true, targetSlot: targetSlot);

    internal string StoreInChest(InventoryChestStock chest, int packIndex, int n, Action<InventoryChestStock> update,
        InventoryState? donor = null, bool allowImportant = true, int targetSlot = -1)
    {
        donor ??= this;
        if (packIndex < 0 || packIndex >= donor.Bag.Length) return "Select an item to store.";
        var slot = donor.Bag[packIndex];
        if (slot.Empty || n <= 0 || n > slot.Amount) return "Choose an available quantity.";
        if (slot.Immovable) return "That item cannot be moved.";
        var item = Items.Get(slot.Id);
        if (!allowImportant && (item.Flags & 2) == 0) return "Important items cannot be left here.";

        InventorySlot[]? nextSlots = null;
        if (targetSlot >= 0 && targetSlot < chest.Slots.Length)
        {
            var dest = chest.Slots[targetSlot];
            if (dest.Empty)
            {
                if (item.Stackable || n == 1)
                {
                    nextSlots = (InventorySlot[])chest.Slots.Clone();
                    nextSlots[targetSlot] = slot with { Amount = n };
                }
            }
            else if (item.Stackable && dest.Matches(slot) && dest.Amount + n <= 99)
            {
                nextSlots = (InventorySlot[])chest.Slots.Clone();
                nextSlots[targetSlot] = dest with { Amount = dest.Amount + n };
            }
        }
        nextSlots ??= Insert(chest.Slots, slot, n);
        if (nextSlots == null) return "The chest is full.";

        donor.Bag[packIndex] = slot.Less(n);
        update(chest with { Slots = nextSlots });
        donor.SaveMemberItems();
        EquipmentMoved?.Invoke();
        return n == 1
            ? GameText.F($"Stored {item.Title}.")
            : GameText.F($"Stored {item.Title} ×{n}.");
    }

    internal string StoreFunds(int chestId, bool gold, int amount, InventoryState? donor = null) =>
        StoreFunds(Chest(chestId), gold, amount, c => _chests[chestId] = c, donor);

    internal string StoreFunds(InventoryChestStock chest, bool gold, int amount, Action<InventoryChestStock> update, InventoryState? donor = null)
    {
        donor ??= this;
        var purse = Purse(donor.OwnerId);
        int available = gold ? purse.Gold : purse.Food;
        if (available <= 0) return gold ? "No gold to store." : "No rations to store.";
        int existing = gold ? chest.Gold : chest.Food;
        int room = Math.Max(0, ushort.MaxValue - existing);
        if (room <= 0) return "The chest is full.";
        int qty = Math.Clamp(amount, 0, Math.Min(available, room));
        if (qty <= 0) return "Choose an available quantity.";

        var updated = gold ? purse with { Gold = purse.Gold - qty } : purse with { Food = purse.Food - qty };
        SetPurse(donor.OwnerId, updated);
        if (donor != this) donor.SetPurse(donor.OwnerId, updated);
        update(gold ? chest with { Gold = existing + qty } : chest with { Food = existing + qty });
        if (gold) CoinsExchanged?.Invoke(); else EquipmentMoved?.Invoke();
        return gold
            ? GameText.F($"Stored {qty} gold.")
            : GameText.F($"Stored {qty} {(qty == 1 ? GameText.T("ration") : GameText.T("rations"))}.");
    }

    internal bool OffHandOccupied => !Worn[RightHand].Empty && Items.Get(Worn[RightHand].Id).Hands == 2;
    internal string Equip(int index, int target = -1) => Equip(index,out _,target);
    internal string Equip(int index,out int equippedSlot,int target = -1)
    {
        equippedSlot=-1;
        if (index < 0 || index >= Bag.Length || Bag[index].Empty) return "Choose an item from the pack.";
        var slot = Bag[index];
        var item = Items.Get(slot.Id);
        int gear = Array.IndexOf(GearNames,item.EquipmentSlot);
        if (gear < 0) return "This item cannot be worn.";
        var owner=Owner;
        if (!Enum.TryParse<CombatItemClass>(owner.Vocation,out var vocation) ||
            (item.Classes & (1<<(int)vocation)) == 0 || (item.Genders & (owner.Gender=="Female" ? 2 : 1)) == 0)
            return GameText.F($"{owner.Title} cannot equip this item.");
        if ((slot.Flags & 10) != 0) return "This item cannot be equipped.";
        if (gear == RightFinger && (target == LeftFinger || target == -1 && !Worn[RightFinger].Empty && Worn[LeftFinger].Empty)) gear = LeftFinger;
        if (target >= 0 && target != gear) return "This item belongs in another equipment slot.";
        if ((gear == LeftHand && OffHandOccupied) || (gear == RightHand && item.Hands == 2 && !Worn[LeftHand].Empty))
            return "You need a free hand.";
        var old = Worn[gear];
        if (!old.Empty && (old.Flags & 12) != 0) return "That item cannot be removed.";
        var bag = (InventorySlot[])Bag.Clone();
        int n = item.Type == "Ammunition" ? slot.Amount : 1;
        bag[index] = slot.Less(n);
        if (bag[index].Empty) bag[index]=old;
        else if (!old.Empty)
        {
            var swapped = Insert(bag,old,old.Amount);
            if (swapped == null) return "Make room in your pack first.";
            bag = swapped;
        }
        Worn[gear] = slot with { Amount = n, Flags = slot.Flags | ((item.Flags & 1) == 0 ? 0 : 4) };
        Bag = bag;
        equippedSlot=gear;
        SaveMemberItems();
        EquipmentMoved?.Invoke();
        return GameText.F($"Equipped {item.Title}.");
    }

    internal string Unequip(int index, int to = -1)
    {
        if (index < 0 || index >= Worn.Length || Worn[index].Empty) return "Select a worn item.";
        var slot = Worn[index];
        if ((slot.Flags & 12) != 0) return "That item cannot be removed.";
        InventorySlot[]? next;
        if (to >= 0)
        {
            if (to >= Bag.Length) return "Choose a pack slot.";
            var destination = Bag[to];
            if (!destination.Empty && (!Items.Get(slot.Id).Stackable || !slot.Matches(destination) || destination.Amount+slot.Amount>99))
                return "Choose an empty pack slot.";
            next = (InventorySlot[])Bag.Clone();
            next[to] = slot with { Amount = slot.Amount + destination.Amount };
        }
        else next = Insert(Bag,slot,slot.Amount);
        if (next == null) return "Your pack is full.";
        Bag = next;
        Worn[index] = default;
        SaveMemberItems();
        EquipmentMoved?.Invoke();
        return GameText.F($"Packed {Items.Get(slot.Id).Title}.");
    }

    internal string Move(int from, int to)
    {
        if ((uint)from >= Bag.Length || (uint)to >= Bag.Length || Bag[from].Empty || Bag[from].Immovable || Bag[to].Immovable)
            return "That item cannot be moved.";
        if (from != to && Bag[from].Matches(Bag[to]) && Items.Get(Bag[from].Id).Stackable)
        {
            int n = Math.Min(Bag[from].Amount,99-Bag[to].Amount);
            Bag[to] = Bag[to] with { Amount = Bag[to].Amount + n };
            Bag[from] = Bag[from].Less(n);
        }
        else (Bag[from],Bag[to]) = (Bag[to],Bag[from]);
        SaveMemberItems();
        return "Pack rearranged.";
    }

    private static int SortCategoryRank(ItemDefinition def) => def.Type switch
    {
        "CloseRangeWeapon" or "LongRangeWeapon" => 0,
        "Ammunition" => 1,
        "Armor" or "Shield" or "Headgear" or "Footgear" or "Ring" or "Amulet" or "Brooch" => 2,
        "Potion" or "Condition" => 3,
        "SpellScroll" => 4,
        "MagicalItem" => 5,
        "SpecialItem" or "Transportation" or "Tool" => 6,
        "Key" or "TextScroll" => 7,
        _ => 8,
    };

    internal string SortAndStack()
    {
        var next = new InventorySlot[Bag.Length];
        var fixedSlots = new bool[Bag.Length];
        var movable = new List<InventorySlot>(Bag.Length);
        for (int i = 0; i < Bag.Length; i++)
        {
            var slot = Bag[i];
            if (slot.Empty) continue;
            if (slot.Immovable)
            {
                next[i] = slot;
                fixedSlots[i] = true;
            }
            else movable.Add(slot);
        }

        // 1. Merge partial stacks of identical stackable items (same Id, Flags, Charges, Recharges) up to 99.
        var merged = new List<InventorySlot>(movable.Count);
        var stackBuckets = new Dictionary<(int Id, int Flags, int Charges, int Recharges), (InventorySlot Template, int Total)>();
        var bucketOrder = new List<(int Id, int Flags, int Charges, int Recharges)>();
        foreach (var slot in movable)
        {
            if (Items.Get(slot.Id).Stackable)
            {
                var key = (slot.Id, slot.Flags, slot.Charges, slot.Recharges);
                if (stackBuckets.TryGetValue(key, out var existing))
                    stackBuckets[key] = (existing.Template, existing.Total + slot.Amount);
                else
                {
                    stackBuckets[key] = (slot, slot.Amount);
                    bucketOrder.Add(key);
                }
            }
            else merged.Add(slot);
        }
        foreach (var key in bucketOrder)
        {
            var (template, total) = stackBuckets[key];
            while (total > 0)
            {
                int take = Math.Min(99, total);
                merged.Add(template with { Amount = take });
                total -= take;
            }
        }

        // 2. Sort deterministically by category -> type -> localized title -> Id -> largest stack -> flags -> charges.
        var ordered = merged
            .OrderBy(s => SortCategoryRank(Items.Get(s.Id)))
            .ThenBy(s => Items.Get(s.Id).Type, StringComparer.Ordinal)
            .ThenBy(s => Items.Get(s.Id).Title, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(s => s.Id)
            .ThenByDescending(s => s.Amount)
            .ThenBy(s => s.Flags)
            .ThenByDescending(s => s.Charges)
            .ToArray();

        // 3. Compact into Bag without disturbing immovable slots or losing any item.
        int write = 0;
        foreach (var slot in ordered)
        {
            while (write < next.Length && fixedSlots[write]) write++;
            if (write >= next.Length) break;
            next[write++] = slot;
        }

        if (next.SequenceEqual(Bag)) return "Pack already sorted.";
        Bag = next;
        SaveMemberItems();
        EquipmentMoved?.Invoke();
        return "Pack sorted.";
    }
}
