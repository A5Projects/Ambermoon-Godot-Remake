using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    private async Task CheckStoryLocks()
    {
        var g=_game;
        var pack=g.Journal.Inventory;
        var locks=g.Journal.Locks;
        async Task Face(int map,int x,int y)
        {
            var target=new Vector2I(x-1,y-1);
            for (int facing=0;facing<4;facing++)
            {
                if (!g.GoTo(map,target-WorldAtlas.Neighbor(facing),facing)) continue;
                await Frames(3);
                return;
            }
            throw new InvalidOperationException($"No legal approach to {map} ({x},{y})");
        }
        async Task Click(string node)
        {
            var button=g.FindChildren(node,"Button",true,false).OfType<Button>().Single(b=>b.IsVisibleInTree());
            Check(!button.Disabled,$"{node} enabled");
            button.EmitSignal(BaseButton.SignalName.Pressed);
            await Frames(2);
        }
        async Task Take(int slot) { await Click("Stock"+slot); await Click("Exchange"); }
        async Task Search(int map,int x,int y) { await Face(map,x,y); await Tap(Key.Space); }

        await Search(275,2,9);
        Check(g.Page=="locked" && !locks.ChestOpen(42),"The bandits' upstairs treasure is locked on arrival");
        await Tap(Key.Enter);
        Check(g.Page=="" && !locks.ChestOpen(42),"An empty pack cannot unlock the treasure");
        await Search(258,28,24);
        Check(g.Page=="chest","Open the starting house's lockpick stock");
        await Take(0); await Tap(Key.Escape);
        Check(pack.CountItem(138)==2,"Both original lockpicks came from house chest five");

        await Search(275,2,9);
        Check(g.Page=="locked","The bandits' upstairs chest needs a lockpick");
        await Tap(Key.Enter);
        Check(g.Page=="chest" && locks.ChestOpen(42) && pack.CountItem(138)==1,"A physical pick opens the chest and is consumed");
        await Take(0); await Click("Stock3");
        for(int i=1;i<pack.Chest(42).Slots[3].Amount;i++) await Click("AmountDown");
        await Click("Exchange"); await Tap(Key.Escape);
        Check(pack.CountItem(270)==1 && pack.CountItem(138)==2,"The original chest yielded a horseshoe and replacement pick");
        await Search(276,11,23);
        Check(g.Page=="locked","Nagier's chest requires his own key");
        await Tap(Key.Enter);
        Check(!locks.ChestOpen(46) && pack.CountItem(138)==2,"A generic lockpick cannot replace Nagier's key");

        var door=new Vector2I(7,4);
        var basement=WorldAtlas.Map(276);
        Check(locks.Blocks(basement,door,g.Journal.Events),"A locked basement door blocks the walkable map tile");
        await Search(276,8,5);
        Check(g.Page=="locked","Lock interaction reaches the original basement door");
        await Tap(Key.Enter);
        Check(!locks.Blocks(basement,door,g.Journal.Events) && pack.CountItem(138)==1,"Opening the door frees the passage and consumes one pick");
        await Search(274,19,5);
        await Tap(Key.Enter);
        Check(g.Page=="chest" && locks.ChestOpen(41) && pack.CountItem(138)==0,"The remaining pick unlocks the ground-floor treasure");
        await Take(0); await Tap(Key.Escape);
        Check(pack.CountItem(270)==2,"Take the second stolen horseshoe");
        Checkpoint.Save(g);
        locks.Restore(null);
        await Tap(Key.F9);
        Check(locks.ChestOpen(41) && locks.ChestOpen(42) && !locks.Blocks(basement,door,g.Journal.Events),
            "Loading restores both chests and the opened door");
        await Search(274,19,5);
        Check(g.Page=="chest" && pack.Chest(41).Slots[0].Empty,"Reopening costs no key and preserves looted slots");
    }
}
