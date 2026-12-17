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
        async Task OpenHouseChest(Vector2I cell)
        {
            Check(Enumerable.Range(0,4).Any(d=>g.GoTo(258,cell-WorldAtlas.Neighbor(d),d) && House.Prompt.Length==0),
                "Stand beside the chest in Grandfather's House.");
            await Frames(2); await Tap(Key.Space);
            Check(g.Page=="chest","Open the chest from the map.");
        }

        await OpenHouseChest(new(27,23));
        Check(Visible<Label>("Quantity").Text=="Qty 2","The first stack defaults to all two lockpicks.");
        await Click("PartyPortrait1");
        Check(Visible<Label>("LootRecipient").Text.Contains(q.Party.Describe(1).Title),"The solo portrait selects the receiving adventurer.");
        await Click("AmountDown"); await Click("Exchange");
        Check(pack.CountItem(138)==1 && pack.Chest(5).Slots[0].Amount==1,"The player can reduce a maximum quantity and leave one pick.");
        await Tap(Key.Escape);

        q.Party.Join(8); g.RefreshParty();
        await OpenHouseChest(new(5,12)); await Click("PartyPortrait8");
        Check(Visible<Label>("LootRecipient").Text.Contains("Egil") && g.SelectedMemberId==8,"The left portrait changes who receives the treasure.");
        await Click("Stock3");
        Check(Visible<Label>("Quantity").Text=="Qty 6","Selecting the six-potion stack defaults to six.");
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
        Check(pack.TrySpendGold(pack.Purse(1).Gold+1) && pack.Purse(1).Gold==0 && pack.Purse(8).Gold==coins.Gold+10,
            "Party purchases can draw on the companion's gold.");
        q.Party.Leave(8);
        Check(pack.Gold==0 && pack.Food==2,"A departing companion takes their purse and rations along.");
        CheckWeightLimit();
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
