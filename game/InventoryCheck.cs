using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    internal async Task CheckInventory()
    {
        await Tap(Key.I);
        Check(_game.Page == "inventory","I opens the inventory during exploration");
        await Capture("inventory-new-game");
        await Tap(Key.I);
        Check(_game.Page == "","I returns to exploration");
        await InventoryCheck.Run(_game,_game.Journal.Inventory,Frames,Capture);
        await CheckConversationItems();
    }
}

internal static class InventoryCheck
{
    internal static async Task Run(Control root,InventoryState state,Func<int,Task> frames,Func<string,Task> capture)
    {
        static void Check(bool truth,string meaning)
        {
            if (!truth) throw new InvalidOperationException(meaning);
            GD.Print("  "+meaning);
        }
        Check(Items.All.Count == 402 && Items.Catalog.Shops.Count==20 && Items.Catalog.Chests.Count==185,
            "402 original items, 20 map-linked shops and 185 chest inventories");
        Check(state.Bag.Length==24 && state.Worn.Length==9 && state.Bag.All(i=>i.Empty) && state.Gold==16 && state.Food==0,
            "Thalion starts with the Original English pack, equipment and purse");
        var host=Interface.Put(root,new Control(),0,0,960,600);
        int coins=0, gear=0;
        state.CoinsExchanged += ()=>coins++;
        state.EquipmentMoved += ()=>gear++;
        async Task Click(string name,bool twice=false)
        {
            if(twice) await Click(name);
            await frames(2);
            var button=host.FindChildren(name,"Button",true,false).OfType<Button>().Single(b=>b.IsVisibleInTree());
            Check(!button.Disabled,name+" is actionable");
            var at=button.GetGlobalRect().GetCenter();
            root.GetViewport().PushInput(new InputEventMouseMotion { Position=at, GlobalPosition=at },true);
            foreach (bool down in new[]{true,false})
            {
                var ev=new InputEventMouseButton { ButtonIndex=MouseButton.Left, Pressed=down, DoubleClick=down && twice, Position=at, GlobalPosition=at };
                root.GetViewport().PushInput(ev,true);
                await frames(1);
            }
        }
        void Clear()
        {
            foreach (var child in host.GetChildren())
            {
                if (child is Control c) c.Hide();
                child.QueueFree();
            }
        }
        TradeScreen.Open(host,state,3,Clear);
        await capture("trader-spannenberg");
        await Click("Stock0");
        await Click("Exchange");
        Check(state.Gold==14 && state.Bag[0].Id==130 && state.Store(3)[0].Amount==21,"Buying a torch transfers one item and two gold");
        await Click("Stock2");
        await Click("Exchange");
        Check(state.Gold==14 && state.Store(3)[2].Amount==12,"An unaffordable purchase leaves the hat on the shelf");
        Check(coins==1,"Only the completed sale emits the coin sound");
        await Click("Leave");
        InventoryScreen.Open(host,state,true,Clear);
        await Click("Bag0");
        await Click("UseItem");
        Check(state.Worn[3].Id==130 && state.Bag[0].Empty && state.Damage==2,"Equipping the torch fills the right hand and updates attack");
        await Click("Worn3");
        await capture("inventory-equipped");
        await Click("UseItem");
        Check(state.Worn[3].Empty && state.Bag[0].Id==130,"The paper doll returns the torch to the pack");
        Check(gear==2,"Equipping and removing the torch each emit one equipment sound");
        await Click("Leave");
        TradeScreen.OpenChest(host,state,1,Clear);
        await Click("Stock0");
        await Click("Exchange");
        int armor=state.Bag[1].Id;
        Check(armor==166 && state.Chest(1).Slots[0].Empty,"The chest transfers its actual armour and records the empty slot");
        Check(gear==3,"Taking chest equipment emits the pickup sound");
        await capture("inventory-chest");
        await Click("Leave");
        TradeScreen.Open(host,state,3,Clear);
        await Click("SellMode");
        await Click("Stock1");
        await Click("Exchange");
        Check(state.Gold==14+InventoryState.SellPrice(armor) && state.CountItem(armor)==0,"Selling uses Thalion's charisma-adjusted price");
        await Click("Leave");
        int funds=state.Gold;
        state.Trade(3,1,2,true);
        Check(state.Store(3)[1].Amount==255 && state.Gold==funds-16,"Unlimited toadstool stock survives a bulk purchase");
        var save=JsonSerializer.Deserialize<InventorySave>(JsonSerializer.Serialize(state.Capture()))!;
        Check(InventoryState.Valid(save),"Saved pack, equipment, store and chest records validate after JSON round trip");
        var reloaded=new InventoryState();
        reloaded.Restore(save);
        Check(reloaded.Gold==state.Gold && reloaded.Bag.SequenceEqual(state.Bag) && reloaded.Worn.SequenceEqual(state.Worn) &&
            reloaded.Store(3).SequenceEqual(state.Store(3)) && reloaded.Chest(1).Slots.SequenceEqual(state.Chest(1).Slots),
            "Reload restores the exact port inventory, vendor and chest contents");
        InventorySave? original=null;
        reloaded.Restore(original);
        Check(reloaded.Gold==16 && reloaded.Bag.All(s=>s.Empty) && reloaded.Store(3)[0].Amount==22,
            "Legacy checkpoint without an inventory restores the original starting stocks");
        foreach (var def in Items.All)
        {
            var icon=InventorySurface.Icon(def.GraphicIndex);
            if (!new Rect2(Vector2.Zero,icon.Atlas.GetSize()).Encloses(icon.Region))
                throw new InvalidOperationException("Missing item graphic for "+def.Id);
        }
        GD.Print("  All 402 item records resolve to an original icon");
        foreach(int id in new[]{165,166,181,182,138}) reloaded.TryGiveItem(id,1,out _);
        InventoryScreen.Open(host,reloaded,true,Clear);
        await Click("Bag0");
        Check(reloaded.Worn[4].Empty,"A single click selects the clothes.");
        await Click("Bag0",true);
        Check(reloaded.Worn[4].Id==165 && reloaded.Bag[0].Empty,"Double-clicking clothes equips them on the body.");
        await Click("Bag1",true);
        Check(reloaded.Worn[4].Id==166 && reloaded.Bag[1].Id==165,"Double-clicking a robe swaps the clothes into its pack slot.");
        await Click("Bag2",true);
        Check(reloaded.Worn[3].Id==181,"Double-clicking a knife equips the right hand.");
        for(int i=0;i<reloaded.Bag.Length;i++) if(reloaded.Bag[i].Empty) reloaded.Bag[i]=new(138,1,0,0);
        var displaced=reloaded.Worn[3];
        await Click("Bag3",true);
        Check(reloaded.Worn[3].Id==182 && reloaded.Bag[3]==displaced,"A full pack can exchange a dagger for the worn knife.");
        var unchanged=reloaded.Bag.ToArray();
        await Click("Bag4",true);
        Check(reloaded.Bag.SequenceEqual(unchanged) && reloaded.Worn[3].Id==182,"Double-clicking a lockpick leaves it in the pack.");

        // Sort / Stack regression check: merges split stackables up to 99, preserves broken/distinct-charge stacks,
        // keeps immovable slots fixed, removes empty gaps, and never alters worn equipment.
        var sortState=new InventoryState();
        int arrowId=Items.All.First(i=>i.Type=="Ammunition" && i.Stackable).Id;
        int weaponId=182;
        int keyId=Items.All.First(i=>i.Type=="Key").Id;
        int potionId=212;
        sortState.Bag[2]=new(arrowId,60,1,0);
        sortState.Bag[6]=new(keyId,1,1,0);
        sortState.Bag[9]=new(arrowId,55,1,0);
        sortState.Bag[11]=new(arrowId,5,3,0); // broken/distinct Flags -> MUST NOT merge with intact arrows!
        sortState.Bag[14]=new(potionId,3,1,0);
        sortState.Bag[17]=new(weaponId,1,1,0);
        sortState.Bag[20]=new(arrowId,20,1,0);
        sortState.Bag[22]=new(potionId,4,1,0);
        sortState.Bag[5]=new(138,1,8,0); // Immovable slot at index 5 -> MUST remain at index 5!
        var wornBeforeSort=sortState.Worn.ToArray();
        Check(sortState.SortAndStack()=="Pack sorted.","SortAndStack compacts, merges, and sorts the backpack.");
        Check(sortState.Worn.SequenceEqual(wornBeforeSort),"SortAndStack leaves equipped gear untouched.");
        Check(sortState.Bag[5]==new InventorySlot(138,1,8,0),"SortAndStack keeps immovable items pinned in place.");
        var intactArrows=sortState.Bag.Where(s=>s.Id==arrowId && s.Flags==1).ToArray();
        var brokenArrows=sortState.Bag.Where(s=>s.Id==arrowId && s.Flags==3).ToArray();
        var mergedPotions=sortState.Bag.Where(s=>s.Id==potionId).ToArray();
        Check(intactArrows.Length==2 && intactArrows[0].Amount==99 && intactArrows[1].Amount==36
            && brokenArrows.Length==1 && brokenArrows[0].Amount==5
            && mergedPotions.Length==1 && mergedPotions[0].Amount==7,
            "SortAndStack merges intact arrows (60+55+20 -> 99+36), keeps broken arrows separate, and merges potions (3+4 -> 7).");
        Check(sortState.Bag[0].Id==weaponId && sortState.Bag[1].Id==arrowId,
            "SortAndStack groups weapons before ammunition and removes leading empty gaps.");
        Check(sortState.SortAndStack()=="Pack already sorted.","Second SortAndStack is an idempotent no-op.");

        // Difficulty-scaled carry weight (Story 2000 / Normal 1000 / Hard 500 g/STR) + broken equipment stat & equip guards
        var prevProvider=Items.DifficultyProvider;
        try
        {
            var weightQuest=new Quest();
            int str=weightQuest.Vitals.Attribute(1,0);
            int origGoldW=Items.GoldWeight, origFoodW=Items.FoodWeight;
            Items.DifficultyProvider=()=>CombatDifficulty.Story;
            Check(Items.CarryGramsPerStrength==2000 && weightQuest.Vitals.WeightLimitOf(1)==str*2000+999 &&
                  weightQuest.Inventory.WeightLimit==str*2000+999,
                "Story difficulty grants 2,000 g/STR carry limit (+999 g)");
            Items.DifficultyProvider=()=>CombatDifficulty.Original;
            Check(Items.CarryGramsPerStrength==1000 && weightQuest.Vitals.WeightLimitOf(1)==str*1000+999 &&
                  weightQuest.Inventory.WeightLimit==str*1000+999,
                "Normal (Original) difficulty grants 1,000 g/STR carry limit (+999 g)");
            Items.DifficultyProvider=()=>CombatDifficulty.Hard;
            Check(Items.CarryGramsPerStrength==500 && weightQuest.Vitals.WeightLimitOf(1)==str*500+999 &&
                  weightQuest.Inventory.WeightLimit==str*500+999 &&
                  Items.GoldWeight==origGoldW && Items.FoodWeight==origFoodW,
                "Hard difficulty grants 500 g/STR carry limit (+999 g) without altering item/gold/food weights");
        }
        finally
        {
            Items.DifficultyProvider=prevProvider;
        }
        var brokenTest=new InventoryState();
        int baseDmg=brokenTest.Damage;
        brokenTest.Worn[3]=new(183,1,0,0); // Intact Shortsword
        Check(brokenTest.Damage==baseDmg+Items.Get(183).Damage,"Intact worn Shortsword adds its Damage bonus");
        brokenTest.Worn[3]=new(183,1,2,0); // Broken Shortsword
        Check(brokenTest.Damage==baseDmg,"Broken worn Shortsword contributes zero Damage");
        Check(brokenTest.Unequip(3).StartsWith("Packed",StringComparison.Ordinal) && brokenTest.Worn[3].Empty &&
              (brokenTest.Bag[0].Flags&2)!=0,"Broken worn weapon can be unequipped to pack for repair");
        Check(brokenTest.Equip(0)=="This item cannot be equipped.","Broken item in pack cannot be re-equipped until repaired");
        brokenTest.Bag[0]=brokenTest.Bag[0] with { Flags=brokenTest.Bag[0].Flags&~2 };
        Check(brokenTest.Equip(0).StartsWith("Equipped",StringComparison.Ordinal) && brokenTest.Damage==baseDmg+Items.Get(183).Damage,
            "Repaired weapon can be equipped again and restores its full Damage bonus");

        host.QueueFree();
    }
}
