using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task WalkOverland(Vector2I[] turns,string destination)
    {
        var g=_game;
        Vector2 Feet()
        {
            int sector=g.MapId-1;
            return new Vector2(sector%16*50,sector/16*50)+g.World!.Feet;
        }
        foreach (var corner in turns)
        {
            var start=(Vector2I)Feet().Floor();
            if (start==corner) continue;
            var direction=(corner-start).Sign();
            var key=PartyKeys[Array.IndexOf(PartyDirections,direction)];
            for (var tile=start;tile!=corner;)
            {
                tile+=direction;
                await Tap(key);
                await WalkUntil(()=>Feet().DistanceTo((Vector2)tile+Vector2.One*.5f)<.01f,"Walking to "+destination);
                while(g.CombatActive || g.Page is "encounter" or "map-story" or "battle-loot")
                {
                    if(g.CombatActive) await WinRegThroughOrders();
                    else await Tap(g.Page=="battle-loot"?Key.Escape:Key.Enter);
                }
            }
        }
    }

    async Task RescueDifficulty(CombatDifficulty level)
    {
        var g=_game;
        await Tap(Key.F10);
        if (!g.CombatActive) PressPartyButton("Gameplay");
        for (int click=0;click<3 && g.CurrentDifficulty!=level;click++) CombatClick("CombatdifficultyPrevious");
        await Tap(Key.Escape);
        Check(g.CurrentDifficulty==level && !g.BattleGodMode,level+" combat selected in settings, godmode off");
    }

    async Task PrepareRescue()
    {
        var g=_game;
        await RescueDifficulty(CombatDifficulty.Story);
        async Task OpenChest(int map,Vector2I cell)
        {
            bool faced=Enumerable.Range(0,4).Any(d=>g.GoTo(map,cell-WorldAtlas.Neighbor(d),d) &&
                (map!=258 || g.House.Prompt.Length==0));
            Check(faced,"Stand outside the equipment chest");
            await Frames(3); await Tap(Key.Space);
            if (g.Page=="locked") await Tap(Key.Enter);
            Check(g.Page=="chest","Open the original stock");
        }
        async Task TakeStock(int id)
        {
            var button=g.FindChildren("Stock*","Button",true,false).OfType<Button>().First(b=>b.IsVisibleInTree() && b.TooltipText==Items.Get(id).Title);
            button.EmitSignal(BaseButton.SignalName.Pressed); await Frames(2); PressPartyButton("Take"); await Frames(2);
        }
        await OpenChest(258,new(5,12)); await TakeStock(166); await TakeStock(175); await TakeStock(213); await Tap(Key.Escape);
        await OpenChest(258,new(27,23)); await TakeStock(138); await Tap(Key.Escape);
        await OpenChest(275,new(1,8)); await TakeStock(276); await Tap(Key.Escape);
        var pack=g.Journal.Inventory;
        foreach (int id in new[]{166,175,276})
        {
            int slot=Array.FindIndex(pack.Bag,i=>i.Id==id);
            Check(slot>=0,"Retrieved "+Items.Get(id).Title); pack.Equip(slot);
            Check(pack.Worn.Any(i=>i.Id==id),"Equipped "+Items.Get(id).Title);
        }
    }

    async Task RescueRegEncounter()
    {
        var g=_game;
        var q=g.Journal;
        async Task Activate(int x,int y)
        {
            await Approach(()=>new(x-1,y-1),true);
            await Tap(Key.Space);
        }
        await Activate(23,8);
        Check(g.Page=="world-riddle","The orcs ask for their god’s name at the sealed wall");
        var entry=g.FindChildren("*","LineEdit",true,false).OfType<LineEdit>().Single(e=>e.IsVisibleInTree());
        entry.Text="Oknard"; PressPartyButton("Answer"); await Tap(Key.Enter);
        Check(q.Events.EventDisabled(280,5),"Sariel’s password opens the original stone wall");
        await Activate(16,5);
        Check(q.Events.EventDisabled(280,11),"Open the inside cave door");
        await Activate(6,13);
        Check(g.Page=="locked" && !q.Inventory.HasItem(284),"The prison door requires the key before Reg falls");
        await Tap(Key.Escape);
        await Activate(9,17);
        await Activate(10,9);
        Check(g.Page=="map-decision","The brass gong offers its authored decision");
        await Tap(Key.Enter); await Tap(Key.Enter);
        Check(q.Events.EventDisabled(280,14),"The gong opens the secret passage to Reg’s room");
        async Task Ambush(Action<Vector2I>? onApproach=null)
        {
            await Approach(()=>new(14,9),false,true,onApproach);
            while(g.Page=="map-story") await Tap(Key.Enter);
            await MeetReg();
        }
        bool saved=false;
        int preRegSpoils=0;
        await Ambush(next=>{
            if (saved || next.X!=14 || next.Y is <8 or >10) return;
            preRegSpoils=q.Spoils.OnMap(280).Count();
            Checkpoint.Save(g);
            System.IO.File.WriteAllText(System.IO.Path.Combine(_out,"before-reg.json"),
                System.Text.Json.JsonSerializer.Serialize(Checkpoint.Capture(g) with {NativeFiles=null}));
            saved=true;
        });
        bool NoRegSpoils()=>q.Spoils.OnMap(280).Count()==preRegSpoils &&
            q.Spoils.OnMap(280).All(p=>!p.Stock.Slots.Any(s=>s.Id==284));
        Check(saved,"Recorded the prepared journey facing the threshold of Reg’s room");
        await Tap(Key.F9);
        Check(!g.CombatActive && !q.Events.EventDisabled(280,9) && !q.Inventory.HasItem(284) && NoRegSpoils(),
            "Loading during the ambush restores the pre-fight checkpoint without loot or progression");
        await Ambush();
        await RescueDifficulty(CombatDifficulty.Original);
        var attempt=g.ActiveBattle!;
        var startingVitals=attempt.Units.Where(u=>!u.Enemy).ToDictionary(u=>u.Id,u=>(u.Hp,u.Sp));
        // Pass the rounds without assigning orders to exercise the real loss/retry path.
        for(int round=0;round<60 && attempt.Outcome==CombatOutcome.Ongoing;round++)
        {
            CombatClick("Round"); await Frames(1); await Tap(Key.Enter);
        }
        Check(attempt.Outcome==CombatOutcome.Defeat,"Reg defeats the party on Original when it gives no orders");
        CombatClick("CombatContinue"); await Frames(2);
        Check(g.Page=="game-over" && g.Sound.Song==Expedition.GameOverSong && !q.Events.CharacterHidden(280,5,true) && NoRegSpoils(),
            "Combat defeat opens the Game Over screen with song 32 and leaves Reg alive");
        await Capture("game-over-combat");
        await Tap(Key.F10); await Tap(Key.Escape);
        Check(g.Page=="game-over" && g.Sound.Song==Expedition.GameOverSong,
            "Closing settings from Game Over returns cleanly to Game Over with song 32 still playing");
        await Tap(Key.F9); await Frames(2);
        Check(g.Page=="" && !g.CombatActive && g.Sound.Song!=Expedition.GameOverSong && !q.Events.EventDisabled(280,9) && NoRegSpoils(),
            "Quick Load (F9) from Game Over reloads the pre-fight Quicksave and restores map music");
        await Ambush();
        Check(g.ActiveBattle?.Round==1 && g.ActiveBattle.Units.Where(u=>!u.Enemy).All(u=>(u.Hp,u.Sp)==startingVitals[u.Id]),
            "Re-entering the ambush after Quick Load carries full starting health and spell points");
        await RescueDifficulty(CombatDifficulty.Story);
        Check(g.ActiveBattle!.GroupId==30 && !g.ActiveBattle.GodMode,"Fight Reg’s own four-monster group in the cave");
        await Capture("reg-battle");
        await WinRegThroughOrders();
        Check(g.Page=="battle-loot" && q.Events.CharacterHidden(280,5,true) && !q.Inventory.HasItem(284),"Reg is defeated and his key is still in the battle spoils");
        await Tap(Key.Escape);
        Checkpoint.Save(g); await Tap(Key.F9);
        Check(!g.CombatActive && q.Events.CharacterHidden(280,5,true) && q.Spoils.OnMap(280).Any(p=>p.Stock.Slots.Any(s=>s.Id==284)),
            "Leaving the spoils and loading preserves both the defeated boss and his unclaimed key");
        var keyStock=q.Spoils.OnMap(280).Single(p=>p.Stock.Slots.Any(s=>s.Id==284)).Stock.Slots;
        var fullPack=new InventoryState();
        Array.Fill(fullPack.Bag,new InventorySlot(138,1,0,0));
        Check(fullPack.Loot(keyStock,Array.FindIndex(keyStock,s=>s.Id==284),1)=="Your pack is full." && keyStock.Any(s=>s.Id==284),
            "A full pack leaves the real key available to collect later");
        await Tap(Key.Space);
        var key=g.FindChildren("Stock*","Button",true,false).OfType<Button>().Single(b=>b.IsVisibleInTree() && b.TooltipText==Items.Get(284).Title);
        key.EmitSignal(BaseButton.SignalName.Pressed); await Frames(2); await Capture("reg-prison-key"); PressPartyButton("Take"); await Frames(2);
        Check(q.Inventory.CountItem(284)==1 && q.Spoils.OnMap(280).All(p=>!p.Stock.Slots.Any(s=>s.Id==284)),
            "Taking Reg’s actual prison key transfers exactly one to Thalion");
        if (g.Page=="battle-loot") await Tap(Key.Escape);
        q.Inventory.GiveTo(q.Vitals.InventoryFor(8),false,Array.FindIndex(q.Inventory.Bag,s=>s.Id==284));
        Checkpoint.Save(g); await Tap(Key.F9);
        Check(q.PartyItemCount(284)==1 && !q.Inventory.HasItem(284) && q.Vitals.ReadSlots(8).Any(s=>s.Id==284),
            "After reloading, Egil holds the sole Prison Key recovered from Reg");
        await Activate(6,13); await Tap(Key.Enter);
        Check(q.Events.EventDisabled(280,3) && !q.HasPartyItem(284),"Reg’s key opens Selena’s prison door from Egil’s pack and is consumed once");
    }
}
