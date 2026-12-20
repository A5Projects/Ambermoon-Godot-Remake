using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    static readonly Vector2I[] PartyDirections=[Vector2I.Up,Vector2I.Right,Vector2I.Down,Vector2I.Left];
    static readonly Key[] PartyKeys=[Key.W,Key.D,Key.S,Key.A];

    internal async Task CheckEgilFromTown()
    {
        var g=_game;
        Check(g.InTown,"Start the journey to Egil on foot in Spannenberg");
        await Approach(()=>new(7,16),true);
        await Tap(Key.Space);
        Check(g.MapId==268,"Entered the House of the Trainers through the original door at (8,17)");
        await ApproachPerson("PartyMember",8);
        await Tap(Key.Space);
        Check(g.Page=="greeting","Spoke to Egil in his original scheduled position");
        await Capture("egil-greeting");
        PressPartyButton("Ask to join");
        Check(g.Page=="party-reply" && !g.Journal.Party.Contains(8),"Egil responds before the roster changes");
        await Tap(Key.Enter);
        Check(g.Journal.Party.Contains(8) && g.Journal.Variable(30) && g.Journal.Events.CharacterHidden(268,3,false),
            "The original Join event adds Egil, sets global 30 and hides trainer-house actor four");
        await Tap(Key.F8);
        Check(g.Page=="party" && g.FindChildren("*","Label",true,false).OfType<Label>().Any(l=>l.IsVisibleInTree() && l.Text=="Egil"),
            "The party panel displays Egil alongside Thalion");
        await Capture("egil-party");
        await Tap(Key.Escape);
    }

    private async Task CheckRecruitment()
    {
        var g=_game;
        await RescueDifficulty(CombatDifficulty.Story);
        g.ToggleTown(); await Frames(2);
        await CheckEgilFromTown();
        Checkpoint.Save(g);
        await Tap(Key.F8); PressPartyButton("Talk"); PressPartyButton("Ask to leave"); await Tap(Key.Enter);
        Check(!g.Journal.Party.Contains(8) && !g.Journal.Events.CharacterHidden(268,3,false),"Dismissing Egil puts him back in the trainers’ house");
        await Tap(Key.F9);
        Check(g.Journal.Party.Contains(8) && g.Journal.Events.CharacterHidden(268,3,false),"Reload restores Egil and his map visibility");
        await CheckNelvin();
        await CheckSylphs();
    }

    private async Task CheckNelvin()
    {
        var g=_game;
        await Approach(()=>new(17,17),true);
        if (g.MapId==268) await Tap(Key.Space);
        Check(g.InTown,"Left the trainers’ house through the street door");
        await Approach(()=>new(15,29),true); await Tap(Key.Space);
        Check(g.MapId==156,"Left Spannenberg through the south gate with Egil");
        // Zero-based Lyramion world coordinates. These turns follow 241 dry
        // tiles from the city gate to the tower, across five map sectors.
        Vector2I[] bends=[new(593,477),new(593,456),new(592,456),new(592,454),new(595,454),
            new(595,435),new(596,435),new(596,363),new(570,363),new(570,354),new(550,354),
            new(550,349),new(549,349),new(549,340),new(522,340),new(522,327),new(520,327)];
        await WalkOverland(bends,"Alchemist Tower");
        Check(g.MapId==107 && !g.World!.Flying && !g.World.NoClip,"Walked from Spannenberg to the Alchemist Tower without flight or atlas travel");
        await Tap(Key.W);
        if (g.MapId==107) await Tap(Key.Space);
        Check(g.MapId==281,"Entered the tower through its original overworld entrance");
        await Approach(()=>new(5,9),true); await Tap(Key.Space);
        Check(g.Page=="world-riddle","The stone head asks its original question on the first floor");
        var entry=g.FindChildren("*","LineEdit",true,false).OfType<LineEdit>().Single(e=>e.IsVisibleInTree());
        entry.Text="Wine"; PressPartyButton("Answer");
        Check(g.Page=="world-riddle" && !g.Journal.Events.EventDisabled(281,4),"An incorrect word leaves the passage closed");
        entry.Text="fAtHeR aNtHoNy"; PressPartyButton("Answer");
        Check(g.Page=="map-story","Speaking Father Anthony’s name answers the riddle");
        await Tap(Key.Enter);
        Check(g.Journal.Events.EventDisabled(281,4),"The original continuation opens the wall and disables the answered riddle");
        await Approach(()=>new(3,4),true); await Tap(Key.Space);
        Check(g.MapId==282,"Climbed the original stairway to the second floor");
        await ApproachPerson("PartyMember",10); await Tap(Key.Space);
        Check(g.Page=="greeting","Met Nelvin upstairs");
        await Capture("nelvin-greeting");
        PressPartyButton("Ask to join"); await Tap(Key.Enter);
        Check(g.Journal.Party.Contains(10) && g.Journal.Variable(80),"Nelvin joins and his original global 80 is set");
    }

    private async Task CheckSylphs()
    {
        var g=_game;
        await PrepareRescue();
        Check(g.GoTo(155,new(39,18),0),"Stand beside the tree that hides the Weird Stone");
        await Tap(Key.Space);
        if (g.Page=="map-story") await Tap(Key.Enter);
        Check(g.Page=="chest","Searching the tree opens its original hidden stock");
        PressPartyButton("Take");
        if (g.Page!="") await Tap(Key.Escape);
        Check(g.Journal.Inventory.HasItem(283),"Recovered the Weird Stone from the tree");
        await Approach(()=>new(37,14),true);
        if (g.MapId==155) await Tap(Key.Space);
        Check(g.MapId==279,"The overworld opens the Sylph Cave");
        g.Journal.ActivateLightSpell(34);
        g.UpdateWorldLight();
        Check(g.Journal.BuffLevel(0)>0,"The party carries light into the dark Sylph Cave");
        await Approach(()=>new(15,3),true); await Tap(Key.Space);
        Check(g.Page=="locked","The sealed Sylph Cave accepts the stone as its key");
        await Tap(Key.Enter);
        await Approach(()=>new(15,5),false);
        Check(!g.Journal.Events.CharacterHidden(279,0,true),"Approaching the cavern reveals Sariel through the map event");
        await ApproachPerson("NPC",17); await Tap(Key.Space);
        Check(g.Page=="greeting","Met Sariel in the cavern");
        PressPartyButton("Sister"); await Tap(Key.Enter);
        if (g.Page!="") await Tap(Key.Enter);
        Check(g.Journal.Party.SpeaksTo(9) && g.Journal.Variable(78) && g.Journal.Knows(50),"Sariel teaches Sylphic and the Orc Cave password Oknard");
        await Approach(()=>new(21,23),true); if (g.MapId==279) await Tap(Key.Space);
        Check(g.MapId==155,"Leave Sariel’s cave by its entrance");
        await WalkOverland([new(541,466),new(541,465),new(543,465),new(543,464),new(544,464),new(544,463),
            new(545,463),new(545,451),new(541,451),new(541,450),new(537,450),new(537,449),new(534,449),
            new(534,446),new(533,446),new(533,437)],"Orc Cave");
        await Tap(Key.W); if (g.MapId==139) await Tap(Key.Space);
        Check(g.MapId==280,"Walked from the Sylph Cave overland into the Orc Cave");
        await RescueRegEncounter();
        await ApproachPerson("PartyMember",9);
        Checkpoint.Save(g);
        await Tap(Key.Space); await Tap(Key.Enter); await Tap(Key.Enter);
        Check(!g.Journal.Party.Contains(9) && g.Journal.Variable(79) && g.Journal.Events.CharacterHidden(280,0,false)
            && !g.Journal.Events.CharacterHidden(279,2,true),"Leaving without recruiting releases Selena to the Sylph Cave");
        await Tap(Key.F9);
        await Tap(Key.Space);
        PressPartyButton("Ask to join"); await Tap(Key.Enter);
        Check(g.Journal.Party.Contains(9) && g.Journal.Variable(79) && g.Journal.Events.CharacterHidden(280,0,false),
            "Selena's authored rescue adds her to the party and removes her cave actor");
        Checkpoint.Save(g); await Tap(Key.F9);
        Check(g.Journal.Party.Members.SequenceEqual(new[]{1,8,10,9}) && g.Journal.Party.SpeaksTo(9),
            "Egil, Nelvin, Selena and the learned language survive reloading");
    }

    void PressPartyButton(string label)
    {
        var button=_game.FindChildren("*","Button",true,false).OfType<Button>().Single(b=>
            b.IsVisibleInTree() && !b.Disabled &&
            (b.Text.Equals(label,StringComparison.OrdinalIgnoreCase) ||
             (b.HasMeta("action_label") && b.GetMeta("action_label").AsString().Equals(label,StringComparison.OrdinalIgnoreCase))));
        button.EmitSignal(BaseButton.SignalName.Pressed);
    }

    Task ApproachPerson(string type,int id)=>Approach(()=>
    {
        var g=_game;
        var map=g.Journal.Events.Apply(WorldAtlas.Map(g.MapId));
        return map.ActiveActors.Single(a=>a.Type==type && a.ActorId==id && !a.Popup).At(g.Journal.Party.TimeSlot);
    },true);

    // Choose successive walkable tiles under the actual collision rules. Replan
    // after each tile because Egil and the trainers follow their daily schedules.
    async Task Approach(Func<Vector2I> target,bool face,bool stopAtReg=false,Action<Vector2I>? beforeStep=null)
    {
        var g=_game;
        Vector2 Feet()=>g.InTown ? g.Town!.Feet:g.World!.Feet;
        bool firstPerson=g.InTown || g.World!.Is3D;
        bool Clear(Vector2 p)=>g.InTown ? g.Town!.CanStand(p) : firstPerson ? g.World!.CanRestorePose(p,g.World.Heading) :
            g.World!.CanStep2D((Vector2I)p.Floor());
        void Face(Vector2 dir)
        {
            float yaw=Mathf.Atan2(dir.X,-dir.Y);
            if (g.InTown) g.Town!.Look(yaw-g.Town.Heading,0);
            else g.World!.Look(yaw-g.World.Heading,0);
        }
        for (int step=0;step<250;step++)
        {
            if(g.Page=="encounter") { await Tap(Key.Enter); continue; }
            if (g.CombatActive)
            {
                if (stopAtReg && g.ActiveBattle!.GroupId==30) return;
                await WinRegThroughOrders();
                if (g.Page=="battle-loot") await Tap(Key.Escape);
                continue;
            }
            if (g.Page=="map-story") { await Tap(Key.Enter); continue; }
            if (g.Page!="") throw new InvalidOperationException($"Approach interrupted by {g.Page} on map {g.MapId}");
            var start=(Vector2I)Feet().Floor();
            var goal=target();
            var delta=goal-start;
            if (face && Math.Abs(delta.X)+Math.Abs(delta.Y)==1)
            {
                if (firstPerson) Face(delta);
                else await Tap(PartyKeys[Array.IndexOf(PartyDirections,delta)]);
                return;
            }
            if (!face && start==goal) return;
            var map=WorldAtlas.Map(g.MapId);
            var queue=new Queue<Vector2I>(); queue.Enqueue(start);
            var from=new Dictionary<Vector2I,Vector2I>{{start,start}};
            Vector2I? found=null;
            while (queue.TryDequeue(out var here))
            {
                var distance=goal-here;
                if (face ? Math.Abs(distance.X)+Math.Abs(distance.Y)==1 : here==goal) {found=here;break;}
                foreach (var direction in PartyDirections)
                {
                    var n=here+direction;
                    if (from.ContainsKey(n) || !map.Contains(n) || face && n==goal || !Clear((Vector2)n+Vector2.One*.5f)) continue;
                    if (firstPerson && !Clear((Vector2)here+Vector2.One*.5f+(Vector2)direction*.5f)) continue;
                    if (WorldAtlas.ExitAt(g.MapId,n,g.Journal)!=null) continue;
                    from[n]=here; queue.Enqueue(n);
                }
            }
            if (found==null) throw new InvalidOperationException($"No route on {g.MapId} from {start} to {goal}");
            var next=found.Value;
            while (from[next]!=start) next=from[next];
            if (firstPerson)
            {
                Vector2 ahead=(Vector2)next+Vector2.One*.5f-Feet();
                Face(ahead);
                beforeStep?.Invoke(next);
                var end=(Vector2)next+Vector2.One*.5f;
                KeyState(Key.W,true);
                try { await Until(()=>g.Page!="" || (end-Feet()).Dot(ahead.Normalized())<.043f,$"Walking on {g.MapId} to {next}"); }
                finally { KeyState(Key.W,false); }
            }
            else
            {
                await Tap(PartyKeys[Array.IndexOf(PartyDirections,next-start)]);
                await Until(()=>Feet().DistanceTo((Vector2)next+Vector2.One*.5f)<.01f,"Walking through the training house");
            }
        }
        throw new InvalidOperationException("The actor continued beyond the approach route");
    }
}
