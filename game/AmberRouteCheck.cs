using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    // Start and finish beside the solved mouth with walking input released.
    // Each move is fed to the normal player controller, including its collision,
    // passage triggers, blocking text and neutral-key requirement after travel.
    internal async Task WalkAmberRoute()
    {
        var g=_game;
        var state=g.Journal;
        Check(g.MapId==259 && g.Cellar.RiddleSolved && !state.Inventory.HasItem(209),"The amber is still in the cave");
        await LightCarriedTorch();
        await WalkStreet(new(15,2));
        Face(0);
        await Tap(Key.Space);
        Check(g.Page=="map-story","Operate the moss-covered cellar switch");
        await Tap(Key.Enter);
        Check(state.Variable(2) && state.Events.Front(259,new(11,4),102)==0 && g.Cellar.ClearAt(new(11.5f,4.5f)),
            "The original switch opens the stone wall above the old cave");
        await WalkStreet(new(11,2),260);
        Check(g.MapId==260 && g.World!.Feet.DistanceTo(new(27.5f,7.5f))<.03f,"Fall into the first level of the Old Cave");
        await WalkStreet(new(25,7));
        Check(state.Knows(2),"Examining the collapsed corridor teaches Cave-In");
        Face(0);
        await Tap(Key.Space);
        Check(g.Page=="chest" && state.Inventory.Chest(24).Slots[0].Id==209,"Inspect the small stone on the cave floor");
        await Tap(Key.Escape);
        Check(!state.Inventory.HasItem(209) && WorldAtlas.EventAt(260,new(25,6),state.Events)!=null,
            "Closing the search leaves the amber in place");
        await Tap(Key.Space);
        var take=g.FindChildren("*","Button",true,false).OfType<Button>().Single(b=>b.Name=="Exchange" && b.IsVisibleInTree());
        take.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(2);
        Check(g.Page=="" && state.Inventory.CountItem(209)==1 && state.Events.Front(260,new(25,6),24)==0 &&
            WorldAtlas.EventAt(260,new(25,6),state.Events)==null,"Taking the amber empties chest 24, removes the stone and disables its event");
        await Capture("amber-cave-after-pickup");
        Checkpoint.Save(g);
        await Tap(Key.F9);
        Check(g.MapId==260 && state.Inventory.CountItem(209)==1 && state.Events.Front(260,new(25,6),24)==0,
            "Reload restores the empty cave floor and the recovered amber");
        await WalkStreet(new(27,6),259);
        Check(g.MapId==259 && g.Cellar.Cell==new Vector2I(11,3),"Climb back up into Grandfather's cellar");
        await WalkStreet(new(8,16));
        Face(Mathf.Pi/2);
        Check(!state.Variable(11) && state.Inventory.CountItem(209)==1,"The early return preserves the amber and living Grandfather");

        void Face(float target)
        {
            if (g.InWorld) g.World!.Look(Mathf.Wrap(target-g.World.Heading,-Mathf.Pi,Mathf.Pi),0);
            else g.Cellar.Look(Mathf.Wrap(target-g.Cellar.Heading,-Mathf.Pi,Mathf.Pi));
        }
        async Task WalkStreet(Vector2I target,int destination=0)
        {
            int mapId=g.MapId;
            Vector2 Feet()=>g.InWorld ? g.World!.Feet:g.Cellar.Feet;
            bool Clear(Vector2 f)=>g.InWorld ? g.World!.CanRestorePose(f,g.World.Heading) : g.Cellar.ClearAt(f);
            const int grid=8;
            Vector2I from=(Vector2I)(Feet()*grid).Round(),to=target*grid+new Vector2I(grid/2,grid/2);
            var parents=new Dictionary<Vector2I,Vector2I>{[from]=from};
            var open=new PriorityQueue<Vector2I,int>();
            var distance=new Dictionary<Vector2I,int>{[from]=0};
            open.Enqueue(from,0);
            while(open.TryDequeue(out var p,out _) && p!=to)
                foreach(var dir in new[]{Vector2I.Left,Vector2I.Right,Vector2I.Up,Vector2I.Down})
                {
                    var q=p+dir;
                    int steps=distance[p]+1;
                    var feet=(Vector2)q/grid;
                    var cell=(Vector2I)feet.Floor();
                    if (steps>=distance.GetValueOrDefault(q,int.MaxValue) || !Clear(feet) ||
                        (cell!=target && cell!=(Vector2I)Feet().Floor() && WorldAtlas.ExitAt(mapId,cell,state)!=null)) continue;
                    distance[q]=steps;
                    parents[q]=p;
                    open.Enqueue(q,steps+Math.Abs(q.X-to.X)+Math.Abs(q.Y-to.Y));
                }
            Check(parents.ContainsKey(to),$"Walkable route on map {mapId} from {Feet()} to {target}");
            var path=new Stack<Vector2>();
            for(var p=to;p!=from;p=parents[p]) path.Push((Vector2)p/grid);
            g.SetProcess(false);
            try
            {
                g._Process(0);
                foreach(var goal in path)
                {
                    var motion=goal-Feet();
                    if (motion.LengthSquared()<.000001f) continue;
                    Face(Mathf.Atan2(motion.X,-motion.Y));
                    Input.ActionPress("move_up");
                    g._Process(motion.Length()/FirstPersonWalk.WalkSpeed);
                    Input.ActionRelease("move_up");
                    if (g.MapId!=mapId) break;
                    await ClearRouteEncounter();
                    if (g.Page=="chest") await Tap(Key.Escape);
                    if (g.Page=="map-story") await Tap(Key.Enter);
                    if (g.Page!="" || Feet().DistanceTo(goal)>.03f)
                        throw new InvalidOperationException($"Walk interrupted on {mapId} at {Feet()}, aiming for {goal}, page {g.Page}");
                }
            }
            finally {Input.ActionRelease("move_up"); g.SetProcess(true);}
            await Frames(2);
            Check(destination==0 ? Feet().DistanceTo((Vector2)target+Vector2.One*.5f)<.03f : g.MapId==destination,
                $"Arrive at {(destination==0 ? target.ToString() : "map "+destination)} on foot");
        }
    }
}
