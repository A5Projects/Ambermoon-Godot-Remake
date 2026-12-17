using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    void CombatClick(string nodeName)
    {
        var b=_game.FindChildren(nodeName,"Button",true,false).OfType<Button>().SingleOrDefault(x=>x.IsVisibleInTree() && !x.Disabled);
        if (b==null) throw new InvalidOperationException($"Combat control {nodeName} is unavailable on {_game.Page}");
        b.EmitSignal(BaseButton.SignalName.Pressed);
    }

    async Task CheckCombatScreen()
    {
        var g=_game;
        g.Journal.Party.Join(8); g.Journal.Party.Join(10);
        var b=new CombatBattle(g.Journal,30,g.CurrentDifficulty,19);
        g.OpenCombat(b,_=>{});
        await Frames(3);
        await Capture("reg-redrawn");
        await Tap(Key.B); await Capture("reg-original");
        await Tap(Key.B);
        var egil=b.Units.Single(u=>!u.Enemy && u.Id==8);
        CombatClick("Fighter8"); CombatClick("OrderAttack"); CombatClick("Tile14");
        var order=egil.Order;
        Check(order?.Kind==CombatOrderKind.Attack && egil.OrderedTarget==b.At(14),"Egil’s sword targets the adjacent orc through the original 6×5 grid");
        await Capture("egil-sword-order");
        await Tap(Key.Escape);
        Check(g.Page=="options","Settings opens with an active target");
        while (g.CurrentDifficulty!=CombatDifficulty.Story) CombatClick("CombatdifficultyPrevious");
        await Tap(Key.Escape);
        Check(g.Page=="combat" && egil.Order==order,"Closing settings retains the chosen attack");
        CombatClick("Round"); await Frames(2);
        GD.Print("  "+string.Join(" ",b.LastBeats.Select(e=>e.Text)));
        Check(b.LastBeats.Any(e=>e.Actor==egil && e.Kind==CombatOrderKind.Attack),"The OK command executes Egil’s order");
        await Capture("reg-round");
        await Tap(Key.Enter);
        Check(egil.Alive && egil.Order==order && b.Outcome==CombatOutcome.Ongoing,"Both fighters hold position with the standing attack");
        CombatClick("Round");
        Check(b.LastBeats.Any(e=>e.Actor==egil && e.Kind==CombatOrderKind.Attack),"The next OK executes the standing attack without another target click");
        await Tap(Key.Enter);
        async Task Compare(int mapId,int group,int slot,Vector2I cell,int hour,string name)
        {
            g.AbandonCombat();
            var actor=WorldAtlas.Map(mapId).Characters.FirstOrDefault(c=>c.Slot==slot && c.Type=="Monster");
            if (slot>0) Check(actor?.ActorId==group,$"{name} uses the authored monster group");
            var scene=BattleScenery.For(mapId,cell,hour*12,actor);
            var fight=new CombatBattle(g.Journal,group,g.CurrentDifficulty,19);
            g.OpenCombat(fight,_=>{},scene);
            if (!g.RestoredArtwork) await Tap(Key.B);
            await Frames(3); await Capture(name+"-redrawn");
            await Tap(Key.B); await Capture(name+"-original");
            Check(g.ActiveBattle==fight && fight.Round==1,$"{name} renders in both modes with graphic {scene.Graphic}, palette {scene.Palette}");
        }
        await Compare(275,13,1,new(1,1),12,"nagier-house");
        await Compare(346,111,1,new(1,1),8,"dorina-cave");
        await Compare(444,68,1,new(1,1),8,"sriel-palace");
        await Compare(300,104,0,new(4,2),12,"forest-moon-day");
        await Compare(300,104,0,new(4,2),19,"forest-moon-twilight");
        await Compare(300,104,0,new(4,2),22,"forest-moon-night");
    }

    // Click through an actual fight in the rescue fixture. Retain valid orders
    // and close the result like a player. Only the animation may be fast-forwarded.
    async Task WinRegThroughOrders()
    {
        var g=_game;
        var b=g.ActiveBattle??throw new InvalidOperationException("The patrol did not enter battle");
        Check(!g.BattleGodMode,"The fight starts with godmode off");
        int Distance(int a,int c)=>Math.Max(Math.Abs(a%6-c%6),Math.Abs(a/6-c/6));
        for(int turns=0;b.Outcome==CombatOutcome.Ongoing && turns<160;turns++)
        {
            while (b.CanAdvance) CombatClick("Advance");
            var enemies=b.Units.Where(u=>u.Enemy && u.Alive).OrderBy(u=>u.Hp).ToArray();
            foreach(var hero in b.Units.Where(u=>!u.Enemy && u.Alive))
            {
                if (hero.Order?.Kind is CombatOrderKind.Attack or CombatOrderKind.Cast) continue;
                CombatClick("Fighter"+hero.Id);
                var spell=hero.Spells.OrderByDescending(s=>s.Id==106).ThenByDescending(s=>s.Id==109)
                    .FirstOrDefault(s=>s.Id!=100 && enemies.Any(e=>b.CanOrder(hero,CombatOrderKind.Cast,e.Cell,s.Id)));
                if (spell!=null)
                {
                    var target=enemies.Where(e=>b.CanOrder(hero,CombatOrderKind.Cast,e.Cell,spell.Id))
                        .OrderByDescending(e=>e.Id==18).ThenBy(e=>e.Hp).First();
                    CombatClick("OrderCast"); CombatClick("Spell"+spell.Id); CombatClick("Tile"+target.Cell); continue;
                }
                var opponent=enemies.FirstOrDefault(e=>b.CanOrder(hero,CombatOrderKind.Attack,e.Cell));
                if (opponent!=null)
                {
                    CombatClick("OrderAttack"); CombatClick("Tile"+opponent.Cell); continue;
                }
                var next=Enumerable.Range(18,12).Where(c=>b.CanOrder(hero,CombatOrderKind.Move,c) &&
                        !b.Units.Any(u=>u!=hero && u.Order?.Kind==CombatOrderKind.Move && u.Order.TargetCell==c))
                    .OrderBy(c=>enemies.Min(e=>Distance(c,e.Cell))).ThenBy(c=>c/6).FirstOrDefault(-1);
                if (next>=0 && enemies.Min(e=>Distance(next,e.Cell))<enemies.Min(e=>Distance(hero.Cell,e.Cell)))
                { CombatClick("OrderMove"); CombatClick("Tile"+next); }
                else if (b.CanOrder(hero,CombatOrderKind.Parry)) CombatClick("OrderParry");
            }
            CombatClick("Round");
            await Frames(1);
            await Tap(Key.Enter);
            if (turns%12==0) GD.Print($"  Combat group {b.GroupId}, round {turns+1}, party HP {string.Join("/",b.Units.Where(u=>!u.Enemy).Select(u=>u.Hp))}");
        }
        Check(b.Outcome==CombatOutcome.Victory && !g.BattleGodMode,$"The party defeated group {b.GroupId} with normal orders");
        await Capture("won-group-"+b.GroupId);
        CombatClick("CombatContinue"); await Frames(2);
    }
}
