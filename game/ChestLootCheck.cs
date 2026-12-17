using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckChestLoot()
    {
        var g=_game;
        var q=g.Journal;
        var pack=q.Inventory;
        T Visible<T>(string name) where T:Control=>g.FindChildren(name,"",true,false).OfType<T>().Single(n=>n.IsVisibleInTree());
        async Task Click(string name,bool twice=false)
        {
            for(int click=0;click<(twice ? 2 : 1);click++)
            {
                var button=Visible<Button>(name);
                Check(!button.Disabled,name+" accepts the click.");
                var point=button.GetGlobalRect().GetCenter();
                GetViewport().PushInput(new InputEventMouseMotion{Position=point,GlobalPosition=point},true);
                foreach(bool down in new[]{true,false})
                    GetViewport().PushInput(new InputEventMouseButton{Position=point,GlobalPosition=point,
                        ButtonIndex=MouseButton.Left,DoubleClick=down && click==1,Pressed=down},true);
                await Frames(2);
            }
        }
        async Task RightClick(string name)
        {
            var button=Visible<Button>(name);
            Check(!button.Disabled,name+" accepts right-click.");
            var point=button.GetGlobalRect().GetCenter();
            GetViewport().PushInput(new InputEventMouseMotion{Position=point,GlobalPosition=point},true);
            foreach(bool down in new[]{true,false})
                GetViewport().PushInput(new InputEventMouseButton{Position=point,GlobalPosition=point,
                    ButtonIndex=MouseButton.Right,Pressed=down},true);
            await Frames(2);
        }
        async Task OpenHouseChest(Vector2I cell)
        {
            Check(Enumerable.Range(0,4).Any(d=>g.GoTo(258,cell-WorldAtlas.Neighbor(d),d) && House.Prompt.Length==0),
                "Stand beside the chest in Grandfather's House.");
            await Frames(2); await Tap(Key.Space);
            Check(g.Page=="chest","Open the chest from the map.");
        }

        await OpenHouseChest(new(27,23));
        Check(Visible<Label>("Quantity").Text==GameText.F($"Qty {2}"),"The first stack defaults to all two lockpicks.");
        await Click("PartyPortrait1");
        Check(Visible<Label>("LootRecipient").Text.Contains(q.Party.Describe(1).Title),"The solo portrait selects the receiving adventurer.");
        await Click("AmountDown"); await Click("Exchange");
        Check(pack.CountItem(138)==1 && pack.Chest(5).Slots[0].Amount==1,"The player can reduce a maximum quantity and leave one pick.");
        await Tap(Key.Escape);

        q.Party.Join(8); g.RefreshParty();
        await OpenHouseChest(new(5,12)); await Click("PartyPortrait8");
        Check(Visible<Label>("LootRecipient").Text.Contains("Egil") && g.SelectedMemberId==8,"The left portrait changes who receives the treasure.");
        await Click("Stock3");
        Check(Visible<Label>("Quantity").Text==GameText.F($"Qty {6}"),"Selecting the six-potion stack defaults to six.");
        await Capture("chest-recipient");
        int potions=q.MemberItemCount(8,212);
        await Click("Stock3",true);
        Check(pack.Chest(1).Slots[3].Empty && q.MemberItemCount(8,212)==potions+6 && pack.CountItem(212)==0,
            "Double-click moved the full stack into Egil's pack exactly once.");
        var all=pack.Chest(1).Slots.Where(s=>!s.Empty).ToArray();
        var amounts=all.ToDictionary(s=>s.Id,s=>q.MemberItemCount(8,s.Id));
        await Click("TakeAll");
        Check(pack.Chest(1).Slots.All(s=>s.Empty) && all.All(s=>q.MemberItemCount(8,s.Id)==amounts[s.Id]+s.Amount),
            "Take all gives the selected member every remaining item, including nonstackable items.");
        if(g.Page=="chest") await Tap(Key.Escape);

        // Fill all 24 slots. The only room is the last two units of a compatible stack.
        // Another stack with a different used-recharge count must stay in the spoils.
        var stack=new InventorySlot(138,5,0,1,7);
        var other=stack with {Recharges=3};
        // Use light single items as fillers so the limiting case is slot capacity.
        Array.Fill(pack.Bag,new InventorySlot(284,1,0,0));
        pack.Bag[0]=stack with {Amount=97};
        var coins=pack.Purse(8);
        int leaderGold=pack.Purse(1).Gold;
        int totalGold=pack.Gold,totalFood=pack.Food;
        Check(g.GoTo(259,new Vector2I(4,13),0),"Visit the cellar for a shared battle-loot pile.");
        var tile=g.Cellar.Cell+Vector2I.Up;
        q.Spoils.Drop(259,2,tile,[stack,other],7,2);
        await Tap(Key.Space);
        Check(g.Page=="battle-loot","Reopen spoils through the ordinary interaction.");
        await Click("PartyPortrait1"); await Click("Stock0",true);
        Check(q.Spoils.At(259,tile)!.Stock.Slots[0].Amount==5 && pack.Bag[0].Amount==97,
            "A double-click that cannot fit the full stack leaves both stacks intact.");
        await Click("TakeAll");
        var left=q.Spoils.At(259,tile)!.Stock;
        Check(pack.Bag[0].Amount==99 && left.Slots[0].Amount==3 && left.Slots[1]==other,
            "Take all fills the two remaining compatible slots in the stack and keeps distinct charges separate.");
        Check(left.Gold==0 && left.Food==0 && pack.Purse(1)==new MemberPurse(leaderGold+7,2),
            "Gold and food go into the selected adventurer's purse.");
        await Tap(Key.Escape); await Tap(Key.Space); await Click("PartyPortrait8"); await Click("TakeAll");
        Check(g.Page!="battle-loot" && q.Spoils.At(259,tile)==null && q.Vitals.ReadSlots(8).Any(s=>s==other),
            "The other adventurer can collect the remainder and close the emptied battle pile.");
        q.Spoils.Drop(259,2,tile,[],11,3); await Tap(Key.Space); await Click("TakeAll");
        Check(pack.Purse(8)==new MemberPurse(coins.Gold+11,coins.Food+3) && pack.Gold==totalGold+18 && pack.Food==totalFood+5,
            "The companion carries the coins and food while the party can spend the pooled total.");
        Checkpoint.Save(g); await Tap(Key.F9);
        Check(pack.Purse(8)==new MemberPurse(coins.Gold+11,coins.Food+3) && pack.Chest(1).Slots.All(s=>s.Empty)
            && q.Vitals.ReadSlots(8).Any(s=>s==other),"Loot ownership, native slot metadata and empty stock survive reloading.");

        // --- Item #6: Put items, gold & rations from party inventory into open Chest / Container ---
        await OpenHouseChest(new(5,12));
        Check(pack.Chest(1).Slots.All(s=>s.Empty) && pack.Chest(1).Gold==0 && pack.Chest(1).Food==0,
            "Reopening an emptied treasure chest keeps it open for storing items.");
        await Click("PartyPortrait8");
        Check(g.SelectedMemberId==8 && Visible<Label>("LootRecipient").Text.Contains("Egil"),
            "Portrait rail switches the active donor/recipient while chest is open.");
        // Give Egil a stack of lockpicks (138 x 12) + a torch (130 x 1) + gold & rations to store
        var egilInv=q.Vitals.InventoryFor(8);
        egilInv.Bag[0]=new InventorySlot(138,12,0,1,7);
        egilInv.Bag[1]=new InventorySlot(130,1,0,0,0);
        egilInv.SaveMemberItems();
        await Click("PartyPortrait8");
        // Store a partial stack (5 of 12 lockpicks) via Pack0 + stepper + Exchange ("Put in chest")
        await Click("Pack0");
        Check(Visible<Button>("Exchange").Text==GameText.T("Put in chest") && Visible<Label>("Quantity").Text==GameText.F($"Qty {12}"),
            "Selecting a backpack stack switches Exchange to Put in chest with full stack default.");
        await RightClick("AmountDown");
        Check(Visible<Label>("Quantity").Text==GameText.F($"Qty {1}"),"Right-clicking '-' jumps straight to minimum 1.");
        await RightClick("AmountUp");
        Check(Visible<Label>("Quantity").Text==GameText.F($"Qty {12}"),"Right-clicking '+' jumps straight to stack maximum.");
        for(int step=0;step<7;step++) await Click("AmountDown");
        Check(Visible<Label>("Quantity").Text==GameText.F($"Qty {5}"),"Quantity stepper reduces store amount to 5.");
        await Capture("chest-store-pane");
        await Click("Exchange");
        Check(pack.Chest(1).Slots[0]==new InventorySlot(138,5,0,1,7) && q.Vitals.ReadSlots(8)[0].Amount==7,
            "Storing 5 lockpicks places them in the chest with exact flags/charges/recharges and leaves 7 in Egil's pack.");
        // Store remaining 7 via drag-and-drop from Pack0 onto Stock0 -> merges cleanly into 12!
        var packCell0=Visible<InventoryCell>("Pack0");
        var stockCell0=Visible<InventoryCell>("Stock0");
        Check(packCell0.CanDrag && stockCell0._CanDropData(Vector2.Zero,"Pack0"),
            "Backpack slot Pack0 is draggable onto chest slot Stock0.");
        stockCell0._DropData(Vector2.Zero,"Pack0");
        await Frames(2);
        Check(pack.Chest(1).Slots[0]==new InventorySlot(138,12,0,1,7) && q.Vitals.ReadSlots(8)[0].Empty,
            "Dragging remaining 7 lockpicks onto Stock0 merges cleanly into a single stack of 12.");
        // Store single item via double-click on Pack1 (torch 130)
        await Click("Pack1",true);
        Check(pack.Chest(1).Slots[1].Id==130 && q.Vitals.ReadSlots(8)[1].Empty,
            "Double-clicking Pack1 stores the torch directly into the chest.");
        // Drag Stock1 back onto Pack1 to verify reverse chest -> pack drag-and-drop, then put it back!
        var stockCell1=Visible<InventoryCell>("Stock1");
        var packCell1=Visible<InventoryCell>("Pack1");
        Check(stockCell1.CanDrag && packCell1._CanDropData(Vector2.Zero,"Stock1"),
            "Chest slot Stock1 is draggable onto backpack slot Pack1.");
        packCell1._DropData(Vector2.Zero,"Stock1");
        await Frames(2);
        Check(pack.Chest(1).Slots[1].Empty && q.Vitals.ReadSlots(8).Any(s=>s.Id==130),
            "Dragging Stock1 onto Pack1 moves the torch back into Egil's pack.");
        int torchSlot=Array.FindIndex(q.Vitals.ReadSlots(8),s=>s.Id==130);
        await Click("Pack"+torchSlot,true);
        Check(pack.Chest(1).Slots.Any(s=>s.Id==130),"Re-stored torch cleanly into the chest.");
        // Store Gold & Rations via inline amount picker + verify Escape closes picker without closing chest!
        int egilGoldBefore=pack.Purse(8).Gold;
        int egilFoodBefore=pack.Purse(8).Food;
        Check(egilGoldBefore>=10 && egilFoodBefore>=2,"Egil carries gold and rations to deposit.");
        await Click("StoreGold");
        Check(Visible<Label>("StoreFundsAmount")!=null,"StoreGold opens the inline amount picker.");
        await Capture("chest-store-funds");
        await Tap(Key.Escape);
        Check(g.Page=="chest" && g.FindChildren("StoreFundsAmount","",true,false).OfType<Control>().All(c=>!c.IsVisibleInTree()),
            "Escape closes the Store Gold amount picker first without leaving the chest.");
        await Click("StoreGold");
        await RightClick("StoreAmountUp");
        Check(Visible<Label>("StoreFundsAmount").Text==egilGoldBefore.ToString(),"Right-clicking '+' in Store Gold jumps straight to max.");
        await RightClick("StoreAmountDown");
        Check(Visible<Label>("StoreFundsAmount").Text=="1","Right-clicking '-' in Store Gold jumps straight to 1.");
        await RightClick("StoreAmountBigUp");
        Check(Visible<Label>("StoreFundsAmount").Text==egilGoldBefore.ToString(),"Right-clicking '+50' in Store Gold jumps straight to max.");
        await Click("StoreAmountDown"); // store all but 1 gold
        await Click("ConfirmStoreFunds");
        Check(pack.Chest(1).Gold==egilGoldBefore-1 && pack.Purse(8).Gold==1,
            "Deposited chosen gold amount from Egil's purse into the chest.");
        await Click("StoreSelectFood");
        await Click("StoreFundsMax");
        await Click("ConfirmStoreFunds");
        Check(pack.Chest(1).Food==egilFoodBefore && pack.Purse(8).Food==0,
            "Deposited Egil's rations into the chest and exited picker cleanly.");
        await Tap(Key.Escape);
        Check(g.Page=="","Escape closes the chest cleanly.");
        // Save & reload roundtrip to prove stored items/gold/rations persist in native Chest_data.amb!
        Checkpoint.Save(g); await Tap(Key.F9);
        var savedChest=pack.Chest(1);
        Check(savedChest.Slots[0]==new InventorySlot(138,12,0,1,7) && savedChest.Slots.Any(s=>s.Id==130) &&
            savedChest.Gold==egilGoldBefore-1 && savedChest.Food==egilFoodBefore,
            "Stored chest items (with metadata), gold, and rations survive native save/load roundtrip.");
        // Restore Egil's funds back from the chest so downstream purse/leave assertions stay intact
        await OpenHouseChest(new(5,12)); await Click("PartyPortrait8");
        await Click("TakeGold"); await Click("TakeFood"); await Tap(Key.Escape);

        Check(pack.TrySpendGold(pack.Purse(1).Gold+1) && pack.Purse(1).Gold==0 && pack.Purse(8).Gold==coins.Gold+10,
            "Party purchases can draw on the companion's gold.");
        q.Party.Leave(8);
        Check(pack.Gold==0 && pack.Food==2,"A departing companion takes their purse and rations along.");
        if(!CampaignEdition.Advanced) CheckWeightLimit();
        CheckStoreEdgeCases();
    }

    static void CheckStoreEdgeCases()
    {
        var fullSlots=new InventorySlot[24];
        Array.Fill(fullSlots,new InventorySlot(166,1,0,0));
        var chest=new InventoryChestStock(fullSlots,0,0);
        var donor=new InventoryState(1,new InventorySlot[24],new InventorySlot[9],()=>20,null,new MemberPurse(100,10));
        donor.Bag[0]=new InventorySlot(130,1,0,0);
        string fullMsg=donor.StoreInChest(chest,0,1,c=>chest=c,donor,allowImportant:true);
        Check(fullMsg=="The chest is full." && donor.Bag[0].Id==130,"A full 24-slot chest rejects new items cleanly.");
        // Stackable overflow split: 95 + 10 into 23-filled chest (1 empty slot) splits into 99 + 6!
        fullSlots[0]=new InventorySlot(138,95,0,0);
        fullSlots[23]=default;
        chest=new InventoryChestStock(fullSlots,0,0);
        donor.Bag[1]=new InventorySlot(138,10,0,0);
        string mergeMsg=donor.StoreInChest(chest,1,10,c=>chest=c,donor,allowImportant:true);
        Check(mergeMsg.Contains("10") && chest.Slots[0].Amount==99 && chest.Slots[23].Amount==6 && donor.Bag[1].Empty,
            "Storing 10 stackable items onto 95 merges to 99 and spills 6 into the free chest slot.");
        // Important item protection on temporary battle spoils vs permanent treasure chest
        int importantId=Items.All.First(i=>(i.Flags&2)==0).Id;
        donor.Bag[2]=new InventorySlot(importantId,1,0,0);
        chest=new InventoryChestStock(new InventorySlot[24],0,0);
        string blockedMsg=donor.StoreInChest(chest,2,1,c=>chest=c,donor,allowImportant:false);
        Check(blockedMsg=="Important items cannot be left here." && donor.Bag[2].Id==importantId,
            "Temporary battle spoils block storing Important quest items.");
        string allowedMsg=donor.StoreInChest(chest,2,1,c=>chest=c,donor,allowImportant:true);
        Check(chest.Slots[0].Id==importantId && donor.Bag[2].Empty,
            "Permanent treasure chests allow storing non-immovable quest items.");
    }

    static void CheckWeightLimit()
    {
        var chest=new InventorySlot[]{new(48,9,0,2)};
        var poorStrength=new InventoryState(8,new InventorySlot[24],new InventorySlot[9],()=>0,null);
        var owner=new InventoryState();
        Check(owner.LootAllItems(chest,poorStrength)==6 && chest[0].Amount==3 && poorStrength.CarriedWeight==900,
            "Take all respects the selected member's carry limit when only part of a stack fits.");
        var supplies=new InventoryChestStock(chest,50,5);
        owner.TakeFunds(supplies,true,changed=>supplies=changed,poorStrength);
        owner.TakeFunds(supplies,false,changed=>supplies=changed,poorStrength);
        Check(supplies.Gold==31 && supplies.Food==5 && poorStrength.CarriedWeight==995,
            "Coins and rations left over the carry limit stay with the treasure.");
    }
}
