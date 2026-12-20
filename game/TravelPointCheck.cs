using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckTravelPoints()
    {
        var g=_game;
        var q=g.Journal;
        g.ToggleTown();
        await Frames(2);
        var town=g.Town!;
        var city=WorldAtlas.Map(263);
        var gate=city.GotoPoints.Single(p=>p.Name=="CITY GATES");
        var merchant=city.GotoPoints.Single(p=>p.Name=="MERCHANT");
        Check(q.TravelPoints.Contains(263,gate) && !q.TravelPoints.Contains(263,merchant),"The town gate is discovered on arrival and unvisited doors stay hidden");
        Check(g.GoTo(263,new(28,16),3),"Stand one pace east of the merchant’s travel point");
        await StepUntil(()=>q.TravelPoints.Contains(263,merchant),"Walk onto the merchant travel point");
        await StepUntil(()=>g.Page!="","Walk directly into the merchant’s door");
        Check(g.Page=="store-closed","The original after-hours message opens without an interaction key");
        int closedSlot=q.Party.TimeSlot;
        await Tap(Key.Enter);
        Check(g.Page=="" && q.Party.TimeSlot==closedSlot,"Pressing Enter on a closed shop leaves without advancing time");
        await Tap(Key.Space);
        Check(g.Page=="store-closed","Interacting with the closed door reopens the after-hours notice");
        PressPartyButton("Wait until opening"); await Frames(2);
        Check(g.Page=="trader" && q.Party.TimeSlot!=closedSlot,"Clicking Wait until opening advances time and admits the party to the merchant");
        await Tap(Key.Escape);
        await Tap(Key.G);
        Check(g.Page=="travel-points","G opens local discovered destinations");
        var list=g.FindChildren("*","ItemList",true,false).OfType<ItemList>().Single(l=>l.IsVisibleInTree());
        int i=Enumerable.Range(0,list.ItemCount).Single(n=>list.GetItemText(n)=="City Gates");
        double before=q.Party.Elapsed;
        list.Select(i); list.EmitSignal(ItemList.SignalName.ItemSelected,i);
        PressPartyButton("Travel"); await Frames(2);
        Check(town.Feet.DistanceTo(new Vector2(gate.X-.5f,gate.Y-.5f))<.001f && Mathf.Abs(town.Heading)==Mathf.Pi && q.Party.Elapsed>=before+8,
            "Fast travel uses the original gate position, direction and distance-based travel time");
        Checkpoint.Save(g); q.TravelPoints.Restore(null); await Tap(Key.F9);
        Check(q.TravelPoints.Contains(263,merchant) && q.TravelPoints.Contains(263,gate),"Discovered locations survive a reload");
        var food=city.GotoPoints.Single(p=>p.Name=="FOODSTUFFS");
        Check(g.GoTo(263,new(food.X-1,food.Y-1),WorldAtlas.Direction(food.Direction)),"Approach Spannenberg’s food shop");
        await StepUntil(()=>g.Page=="food-dealer","Walk into the food shop during its opening hours");
        int gold=q.Inventory.Gold, rations=q.Inventory.Food;
        var dealer=WorldAtlas.EventAt(263,new(food.X,food.Y-1))!;
        PressPartyButton("Buy one ration"); await Frames(2);
        Check(q.Inventory.Gold==gold-Items.Catalog.FoodDealers[dealer.PlaceIndex].Cost && q.Inventory.Food==rations+1,
            "The shop exchanges the original gold price for one ration");
        await Tap(Key.Escape);
        var guild=WorldAtlas.Map(265).GotoPoints.Single(p=>p.Name=="GUILD SHOP");
        Check(g.GoTo(265,new(guild.X-1,guild.Y-1),WorldAtlas.Direction(guild.Direction)),"Reach the original guild shop landing");
        await Tap(Key.G);
        list=g.FindChildren("*","ItemList",true,false).OfType<ItemList>().Single(l=>l.IsVisibleInTree());
        Check(list.ItemCount==1 && list.GetItemText(0)=="Guild Shop","The thieves’ guild uses its own discovered destinations");
        await Tap(Key.Escape);
        await CheckSurfaceTransport();
        async Task StepUntil(Func<bool> done,string name)
        {
            await Frames(3); KeyState(Key.W,true);
            try { await Until(done,name); }
            finally { KeyState(Key.W,false); }
            await Frames(3);
        }
    }
}
