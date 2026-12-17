using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckSwimming()
    {
        var g=_game;
        var q=g.Journal;
        var v=q.Vitals;
        var shore=new Vector2I(41,36); // Lyramion 156, native position 42,37.
        int Hp(int id=1)=>v.Current(id).Hp;
        void SetSkill(int value)
        {
            v.Reward(1,"MaxSkill","Increase",2,Math.Max(0,99-v.Development(1).MaxSkills[2]),false);
            v.Reward(1,"Skill","Decrease",2,65535,false);
            v.Reward(1,"Skill","Increase",2,value,false);
        }
        void Step(Vector2I dir){ double h=House.WalkSeconds*WorldExplorer.SurfaceWalkScale*0.5; g.World!.Step(new(dir.X,-dir.Y),0,h); g.World!.Step(new(dir.X,-dir.Y),0,h); }
        void ToShore(int skill)
        {
            Check(g.GoTo(156,shore,1) && q.Travel.Mode==TravelMode.Walk,"Stand on dry ground at 42,37");
            SetSkill(skill);
            v.Rest(1);
        }
        g.SetProcess(false);
        ToShore(0);
        q.Party.Elapsed=0;
        int initialSlot=q.Party.TimeSlot;
        Step(Vector2I.Right);
        Check(g.World!.Feet.Floor()==shore+Vector2I.Right && q.Travel.Mode==TravelMode.Swim &&
            Hp()==5 && q.Party.TimeSlot==initialSlot,"42,37 → 43,37 · Swim 0 · HP 10 → 5 on entry");
        Step(Vector2I.Right);
        Check(g.World.Feet.Floor()==shore+2*Vector2I.Right && Hp()==3 && q.Party.TimeSlot==initialSlot+1,
            "43,37 → 44,37 · HP 5 → 3 as five minutes pass, with one charge");
        g._Process(8);
        Check(Hp()==2 && q.Party.TimeSlot==initialSlot+2,"Stationary at 44,37 · HP 3 → 2 after five more minutes");
        g._Process(3);
        Checkpoint.Save(g);
        await Tap(Key.I);
        double savedClock=q.Party.Elapsed;
        g._Process(80);
        Check(Hp()==2 && q.Party.Elapsed==savedClock,"Inventory pauses both the clock and water damage");
        await Tap(Key.Escape);
        v.Reward(1,"Conditions","Add",6,1,false);
        g._Process(16);
        Check(g.Page=="game-over" && g.Sound.Song==Expedition.GameOverSong && Hp()==0 && v.Current(1).Conditions==CombatCondition.DeadCorpse,
            "Exhausted last swimmer drowns, becomes a corpse and opens Game Over with song 32");
        await Tap(Key.F9);
        Check(g.Page=="" && Hp()==2 && q.Travel.Mode==TravelMode.Swim && q.Party.Elapsed==savedClock,
            "F9 restores the saved HP, clock fraction and swim pose without an entry hit");
        g._Process(4);
        Check(Hp()==2 && g.Sound.Song!=Expedition.GameOverSong,
            "Four more seconds keep the saved partial clock below its next tick and restore map music");
        g._Process(1);
        Check(Hp()==1,"The first five-minute boundary after reloading charges exactly once");

        ToShore(98);
        Step(Vector2I.Right);
        Check(Hp()==9,"43,37 · Swim 98 · HP 10 → 9");
        ToShore(99);
        Step(Vector2I.Right);
        g._Process(8);
        Check(Hp()==10,"43,37 · Swim 99 · HP 10 on entry and after a time tick");

        ToShore(0);
        q.Inventory.TryGiveItem(271,1,out _);
        q.Inventory.Equip(Array.FindIndex(q.Inventory.Bag,s=>s.Id==271));
        Check(v.SwimmingSkill(1)==99,"Wearing the original Swim 99 item grants immunity");
        Step(Vector2I.Right);
        Check(Hp()==10,"The item protects on the same shoreline without training");
        q.Inventory.Unequip(Array.FindIndex(q.Inventory.Worn,s=>s.Id==271));
        q.Party.Join(2); // Netsrak has 99 Swim.
        q.Party.Join(8); // Egil has 5 Swim.
        q.Party.Join(9); // Selena has 0 Swim.
        q.Party.Join(11); // Sabine has 46 HP and 90 Swim before the one-hour wait.
        v.Reward(8,"Conditions","Add",10,1,false);
        int expertHp=Hp(2),stoneHp=Hp(8),selenaHp=Hp(9);
        g.ExecuteCommand("godmode 1");
        Step(Vector2I.Right);
        Check(Hp()==10 && Hp(9)==selenaHp,"Godmode suppresses swimming damage for the entire party");
        g.ExecuteCommand("godmode 0");
        await Tap(Key.Key5);
        Check(g.Page=="wait","The wait key opens the wait control while swimming");
        ((SpinBox)g.FindChild("WaitHours",true,false)).Value=1;
        ((BaseButton)g.FindChild("WaitConfirm",true,false)).EmitSignal(BaseButton.SignalName.Pressed);
        Check(g.Page=="swim-loss" && Hp()==0 && Hp(9)==0 && Hp(11)==30 && Hp(8)==stoneHp && Hp(2)==expertHp,
            "An hour of waiting applies twelve compounding hits: Sabine 46 → 30, Netsrak and petrified Egil unharmed");
        await Tap(Key.Space);
        Check(g.GoTo(156,shore) && v.Heal(1,"DeadCorpse") && Hp()==1 &&
            v.Swim(9,12)==0 && v.Current(9).Conditions==CombatCondition.DeadCorpse,
            "A companion survives to reach shore; a healer revives the drowned hero at 1 HP and corpses take no further damage");
        SetSkill(98); v.Rest(1);

        var raft=q.Travel.Parked.Single(t=>t.Type=="Raft");
        var dock=new Vector2I(raft.X,raft.Y);
        var map=WorldAtlas.Map(raft.Map);
        var dir=new[]{Vector2I.Up,Vector2I.Right,Vector2I.Down,Vector2I.Left}.First(d=>
            map.Pose[map.Index(dock+d)]==7 && q.Travel.CanMove(map,dock+d));
        Check(g.GoTo(map.Id,dock) && Hp()==10 && q.Travel.Mode==TravelMode.Walk,"The parked raft is a safe deck");
        Step(dir);
        Step(-dir);
        Check(Hp()==9 && q.Travel.Mode==TravelMode.Walk,"Stepping from the raft into water charges once; swimming back onto its deck is safe");
        await Tap(Key.T);
        Step(dir);
        g._Process(16);
        await Tap(Key.T);
        Check(Hp()==9 && q.Travel.Mode==TravelMode.Walk && q.Travel.At(map.Id,dock.X+dir.X,dock.Y+dir.Y)?.Type=="Raft",
            "Boating, waiting aboard and stepping onto the parked hull preserve HP");
        Check(q.Travel.Summon("MagicalDisc",map.Id),"Call a flying disc from the deck");
        Step(-dir);
        await Tap(Key.T);
        Check(Hp()==8 && q.Travel.Mode==TravelMode.Swim,"Leaving a magical disc over open water incurs the entry hit");
        var neighbor=WorldAtlas.Map(WorldAtlas.Adjacent(WorldAtlas.Find(map.Id)!,Vector2I.Right)!.Value);
        int y=Enumerable.Range(0,map.Height).First(y=>
            map.Pose[map.Index(new(map.Width-1,y))]==7 && neighbor.Pose[neighbor.Index(new(0,y))]==7 &&
            q.Travel.CanMove(map,new(map.Width-1,y)) && q.Travel.CanMove(neighbor,new(0,y)));
        Check(g.GoTo(map.Id,new(map.Width-1,y),1),"Reach a sea crossing on the world map");
        int before=Hp();
        Step(Vector2I.Right);
        Check(g.MapId==neighbor.Id && Hp()==before-1,"Swimming across a real world section boundary charges exactly once");
        Check(g.GoTo(156,shore),"Return to dry ground before a scripted landing");
        before=Hp();
        Check(g.GoTo(156,shore+Vector2I.Right,arrivalMode:"Ship") && q.Travel.Mode==TravelMode.Ship && Hp()==before,
            "A passage assigning a vehicle checks its final transport before charging for water");
    }
}
