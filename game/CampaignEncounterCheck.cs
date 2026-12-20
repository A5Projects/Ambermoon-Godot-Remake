using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckCampaignEncounters()
    {
        var g=_game;
        var q=g.Journal;
        var pack=q.Inventory;
        const int road=139,machine=453;
        async Task Walk(Key key,Func<bool> arrived,string description)
        {
            await Frames(2);
            KeyState(key,true);
            try { await Until(arrived,description); }
            finally {KeyState(key,false);}
            await Frames(2);
        }
        async Task CrossRoad()
        {
            Check(g.GoTo(road,new(33,41),0),"Stand one field south of the orc ambush on Lyramion");
            await Walk(Key.W,()=>g.Page=="map-story","Enter the published outdoor ambush");
            await Tap(Key.Enter);
            Check(g.ActiveBattle?.GroupId==29,"The roadside text starts its original orc chieftain group");
        }
        async Task Victory()
        {
            var group=g.ActiveBattle!;
            g.ExecuteCommand("win");
            bool hasLoot=group.Loot.Count!=0 || group.Gold!=0 || group.Food!=0;
            await Tap(Key.Enter);
            Check(hasLoot ? g.Page=="battle-loot" : g.Page!="battle-loot" && !g.CombatActive,
                hasLoot?"Victory opens the enemy inventory":"Enemies carrying nothing leave no empty loot screen");
        }

        Check(g.GoTo(road,new(33,41),0),"Camp on original traversable wilderness");
        await Tap(Key.R);
        await Frames(2);
        var freshSleepTile=g.FindChildren("CampSleep","",true,false).OfType<Button>().Single(b=>b.IsVisibleInTree());
        Check(g.Page=="camp" && q.Party.LastSleep==0 && freshSleepTile.Disabled,
            "A fresh party sees Sleep disabled immediately on opening camp");
        await Tap(Key.Enter);
        Check(g.Page=="","Pressing Enter on cooldown-blocked camp closes cleanly");
        q.Party.Elapsed+=8*96;
        q.Vitals.Reward(1,"HitPoints","Decrease",0,8,false);
        pack.TryGiveFood(1);
        int food=pack.Food,hp=q.Vitals.Current(1).Hp;
        await Tap(Key.R); await Tap(Key.Enter);
        Check(g.Page=="camp-rest" && q.Party.LastSleep>0 && pack.Food==food-1 &&
            q.Vitals.Current(1).Hp==Math.Min(q.Vitals.MaxHp(1),hp+q.Vitals.MaxHp(1)/2),
            "Sleeping in the wilderness spends one ration and restores half of maximum HP");
        await Tap(Key.Enter);
        var sleep=q.Party.LastSleep;
        Checkpoint.Save(g);await Tap(Key.F9);
        Check(q.Party.LastSleep==sleep,"The original rest interval survives a checkpoint");
        Check(g.GoTo(264,new(23,13),2),"Reach the counter at the Inn of the Limping Rogue");
        await Tap(Key.Space);
        Check(g.Page=="inn","The inn counter offers its released room rate");
        int gold=pack.Gold;
        await Tap(Key.Enter);
        Check(g.Page=="camp" && pack.Gold==gold-15 && (Vector2I)g.World!.Feet.Floor()==new Vector2I(32,6),
            "Paying 15 gold places the party in the inn’s own bedroom");
        food=pack.Food;
        await Tap(Key.Enter);
        Check(g.Page=="camp-rest" && pack.Food==food && q.Vitals.Current(1).Hp==q.Vitals.MaxHp(1),
            "The inn heals to its native percentage without consuming rations");
        await Tap(Key.Enter);

        await CrossRoad();
        g.ExecuteCommand("godmode 1");
        var battle=g.ActiveBattle!;
        var hero=battle.Units.Single(u=>!u.Enemy);
        if(!battle.CanOrder(hero,CombatOrderKind.Flee))
        {
            int rear=Enumerable.Range(24,6).First(c=>battle.CanOrder(hero,CombatOrderKind.Move,c));
            CombatClick("OrderMove");CombatClick("Tile"+rear);CombatClick("Round");await Frames(1); await Tap(Key.Enter);
        }
        CombatClick("OrderFlee"); CombatClick("Round"); await Frames(1); await Tap(Key.Enter);
        Check(battle.Outcome==CombatOutcome.Retreat,"The back-row flee order allows the party to escape the ambush");
        CombatClick("CombatContinue"); await Frames(2);
        Check(g.Page=="" && !q.Events.EventDisabled(road,3) && !q.Spoils.OnMap(road).Any(),
            "An escaped group leaves its original roadside event active and grants no loot");
        g.ExecuteCommand("godmode 0");
        await CrossRoad(); await Victory();
        Check(!q.Events.EventDisabled(road,3),"The event chain waits for the party to finish searching");
        var drop=q.Spoils.OnMap(road).Single();
        var selected=drop.Stock.Slots.First(s=>!s.Empty);
        int count=pack.CountItem(selected.Id);
        PressPartyButton("Take"); await Frames(2);
        Check(pack.CountItem(selected.Id)==count+selected.Amount,"The whole selected stack transfers through the spoils window");
        if(g.Page=="battle-loot") await Tap(Key.Escape);
        Check(q.Events.EventDisabled(road,3),"The victory result disables the authored ambush");
        Checkpoint.Save(g);await Tap(Key.F9);
        Check(q.Events.EventDisabled(road,3) && q.Spoils.OnMap(road).Any(),"The cleared encounter and remaining loot reload together");

        foreach(var (id,slot) in new[]{(275,1),(259,2),(263,4)})
        {
            var actor=q.Events.Apply(WorldAtlas.Map(id)).ActiveActors.Single(a=>a.Slot==slot);
            if(id==259)
            {
                Check(g.GoTo(id,new(actor.X-1,actor.Y-2)),"Stand in sight of the cellar patrol");
                await Frames(2);
                await Tap(Key.R);
                await Frames(2);
                var sleepTile=g.FindChildren("CampSleep","",true,false).OfType<Button>().Single(b=>b.IsVisibleInTree());
                Check(g.Page=="camp" && g.MonsterWatching && sleepTile.Disabled,
                    "A visible hostile still opens the camp menu for magic/scrolls while disabling Sleep");
                await Tap(Key.Escape);
                await Frames(2);
            }
            Check(g.GoTo(id,new(actor.X-1,actor.Y-1)),"Reach an original enemy on map "+id);
            await Until(()=>g.Page=="encounter","The monster contacts the party on "+id);
            await Tap(Key.Enter);
            Check(g.ActiveBattle?.GroupId==actor.ActorId,"The overhead or first-person patrol opens source group "+actor.ActorId);
            await Victory(); if(g.Page=="battle-loot") await Tap(Key.Escape);
            Check(q.Events.CharacterHidden(id,slot-1,false),"Defeating the patrol removes its source actor "+id+"/"+slot);
        }
        // Stage a late party using recruitable original profiles, their real levels,
        // equipment and spell points. The endgame battle uses ordinary UI orders.
        foreach(int member in new[]{7,12,13,14,15}) q.Party.Join(member);
        await RescueDifficulty(CombatDifficulty.Story);
        Check(g.GoTo(machine,new(4,3),2),"Reach the Machine Room from the north passage");
        await Walk(Key.W,()=>g.Page!="","Walk into the machine’s approach");
        Check(g.Page=="map-story","The Machine Room triggers its authored warning");
        await Tap(Key.Enter);
        Check(g.ActiveBattle?.GroupId==84,"Approaching the machine starts the final battle group");
        await Capture("morag-machine");
        await WinRegThroughOrders();
        if(g.Page=="battle-loot")
        {
            Check(q.Events.Apply(WorldAtlas.Map(machine)).Kind[WorldAtlas.Map(machine).Index(new(4,7))]==2,
                "The exit is still sealed until the battle spoils are dismissed");
            await Tap(Key.Escape);
        }
        Check(g.Page=="map-story" && q.Events.Apply(WorldAtlas.Map(machine)).Kind[WorldAtlas.Map(machine).Index(new(4,7))]==0,
            "Final victory clears the original passage and displays the machine’s destruction");
        await Tap(Key.Enter);
        Check(q.Events.EventDisabled(machine,4),"The original machine encounter is permanently disabled");
        Check(g.GoTo(machine,new(4,7),2),"Stand at the passage opened by the final fight");
        Checkpoint.Save(g);
        await Tap(Key.Space);
        Check(g.Page=="campaign-ending" && g.Sound.Song==34,"The exit plays the original illustrated epilogue and music");
        var ending=(CampaignEnding)g.FindChild("Epilogue",true,false);
        Check(ending.Variant==0,"Valdyn selects the ending without the yellow sphere");
        await ToSignal(GetTree().CreateTimer(5),SceneTreeTimer.SignalName.Timeout);
        await Capture("original-epilogue");
        for(int tick=0;tick<1500 && g.Page=="campaign-ending";tick++)
        {
            ending.Click(false);
            ending._Process(1);
        }
        Check(g.Page=="campaign-complete","All original narrative and credits actions run to completion");
        await Tap(Key.F9);
        Check(g.Page=="" && g.MapId==machine && g.Sound.Song!=34 && q.Events.EventDisabled(machine,4),"Loading restores the final battle checkpoint and exploration music");
        q.SetGameOption(15,1);
        await Tap(Key.Space);
        Check(((CampaignEnding)g.FindChild("Epilogue",true,false)).Variant==1,"Valdyn with the yellow sphere selects his homeward ending");
        await Tap(Key.F9);
        q.Party.Leave(12);
        await Tap(Key.Space);
        Check(((CampaignEnding)g.FindChild("Epilogue",true,false)).Variant==2,"A party without Valdyn selects the third original sequence");
        await Tap(Key.Escape);
        Check(g.Page=="campaign-complete","Skipping the sequence also reaches the finished journey");
    }
}
