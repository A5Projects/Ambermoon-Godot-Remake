using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    private async Task CheckAmberJourney()
    {
        await RoundTrip();
        await Frames(3);
        var g=_game;
        var quest=g.Journal;
        Check(g.MapId==258 && quest.Goal=="Bring Shandra’s amber to Grandfather" && !quest.Variable(8189),
            "The original treasure is in the pack and its return is pending");
        await WalkTo(new(1,13));
        Checkpoint.Save(g);
        foreach (string verb in new[]{"Show item","Give item"})
        {
            await Tap(Key.F9);
            Check(!quest.Variable(8189) && quest.Inventory.CountItem(209)==1,"Restore the single amber before each original branch");
            await Tap(Key.Space);
            Press(verb);
            await Frames(2);
            var item=g.FindChildren("Offer*","Button",true,false).OfType<Button>().Single(b=>b.IsVisibleInTree() && b.TooltipText==Items.Get(209).Title);
            item.EmitSignal(BaseButton.SignalName.Pressed);
            await Frames(2);
            string answer=string.Join(" ",g.FindChildren("*","Label",true,false).OfType<Label>().Where(l=>l.IsVisibleInTree()).Select(l=>l.Text));
            Check(answer.Contains(verb=="Give item" ? "keep it" : "shimmering amber",StringComparison.OrdinalIgnoreCase),
                verb+" follows Grandfather’s own item conversation");
            await Capture(verb=="Give item" ? "give-amber" : "show-amber");
            await Tap(Key.Escape);
            Check(quest.Variable(8189) && quest.Inventory.CountItem(209)==1 && quest.BroughtAmber,
                "The journal records the return and Thalion keeps Shandra’s stone");
        }
        Checkpoint.Save(g);
        await Tap(Key.F9);
        Check(quest.BroughtAmber && quest.Inventory.CountItem(209)==1,"The return survives save and load");
        await WalkTo(new(15,29));
        Check(g.MapId==157,"Leave Grandfather’s house through the front door on foot");
        await Frames(3);
        await WalkToSpannenberg();
        Check(g.MapId==263 && !g.World!.Flying && !g.World.NoClip,"Reach Spannenberg from the house without cheats or atlas travel");
        await Frames(4);
        await CheckEgilFromTown();
        Check(quest.Party.Contains(8) && quest.Inventory.CountItem(209)==1 && quest.Variable(8189),
            "Egil joins the same party that brought the amber home");
        Checkpoint.Save(g);
        await Tap(Key.F9);
        Check(quest.Party.Contains(8) && quest.BroughtAmber && quest.Inventory.HasItem(209),"The companion and story state reload together");

        void Press(string title) => g.FindChildren("*","Button",true,false).OfType<Button>()
            .Single(b=>b.IsVisibleInTree() && !b.Disabled &&
                (b.Text.Equals(title,StringComparison.OrdinalIgnoreCase) ||
                 (b.HasMeta("action_label") && b.GetMeta("action_label").AsString().Equals(title,StringComparison.OrdinalIgnoreCase))))
            .EmitSignal(BaseButton.SignalName.Pressed);
    }

    private async Task WalkToSpannenberg()
    {
        var g=_game;
        var sections=new[]{WorldAtlas.Map(156),WorldAtlas.Map(157)};
        int width=sections[0].Width;
        Vector2 Position()=>g.World!.Feet+(g.MapId==157 ? new Vector2(width,0) : Vector2.Zero);
        var start=(Vector2I)Position().Floor();
        var parents=new Dictionary<Vector2I,Vector2I>{{start,start}};
        var open=new Queue<Vector2I>();
        open.Enqueue(start);
        while (open.TryDequeue(out var p))
        {
            var map=sections[p.X/width];
            var local=new Vector2I(p.X%width,p.Y);
            if (WorldAtlas.ExitAt(map.Id,local,g.Journal)?.MapId==263)
            {
                var route=new Stack<Vector2I>();
                for(var at=p;at!=start;at=parents[at]) route.Push(at);
                Check(route.Count>0,$"Walk {route.Count} dry land tiles around the hills to Spannenberg's gate");
                var previous=start;
                while (route.TryPop(out var cell))
                {
                    await Tap(Moves.Single(m=>m.Direction==cell-previous).Key);
                    await WalkUntil(()=>g.InTown || Position().DistanceSquaredTo((Vector2)cell+Vector2.One*.5f)<.00001f,
                        $"Finish the overland step to {cell}");
                    previous=cell;
                }
                return;
            }
            foreach (var (dir,_) in Moves)
            {
                var cell=p+dir;
                if (cell.X<0 || cell.X>=2*width || cell.Y<0 || cell.Y>=map.Height || parents.ContainsKey(cell)) continue;
                var section=sections[cell.X/width];
                var tile=new Vector2I(cell.X%width,cell.Y);
                int idx=section.Index(tile);
                if (section.Walk[idx]==0 || section.Pose[idx]==7 || section.Event[idx]!=0 &&
                    WorldAtlas.ExitAt(section.Id,tile,g.Journal)?.MapId!=263) continue;
                parents.Add(cell,p); open.Enqueue(cell);
            }
        }
        throw new InvalidOperationException("No walking route from Grandfather’s front door to Spannenberg");
    }
}
