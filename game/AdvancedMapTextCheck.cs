using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckAdvancedMapTexts()
    {
        var g=_game;
        var q=g.Journal;
        var batEvent=At(18,3);
        Vector2I[] bats=[At(18,4),At(18,6),At(21,6),At(21,5),At(23,5),At(23,8),At(20,8)];
        var cave=WorldAtlas.Map(465);
        int BatTile(Vector2I cell)=>q.Events.Front(cave.Id,cell,cave.Element[cave.Index(cell)]);

        Check(g.GoTo(465,At(19,3),3),"Approach the bat passage without the Magic Parchment");
        await WalkToBatEvent();
        Check(g.Page=="" && !q.Events.EventDisabled(465,30) && bats.All(cell=>BatTile(cell)!=30),
            "The passage stays quiet and available without the parchment");

        await StepQuestTile(464,36,18);
        Check(q.Events.EventDisabled(464,18) && !q.Events.CharacterHidden(464,0,true),
            "The authored warning reveals Pyrdacor in the eastern room");
        var pyrdacor=q.Events.Apply(WorldAtlas.Map(464)).ActiveActors.Single(actor=>actor.Type=="Monster" && actor.ActorId==116);
        await FaceQuestTile(464,pyrdacor.At(q.Party.TimeSlot));
        if (g.Page=="") await Tap(Key.Space);
        if (g.Page=="encounter") await Tap(Key.Enter);
        Check(g.CombatActive && QuestText(GameText.T("Choose orders, then press OK.")),
            "The original encounter opens with localized combat controls");
        await Capture("pyrdacor-combat");
        await FinishQuestBattle(116);
        await TakeQuestStock(431);
        if (g.Page=="battle-loot") await Tap(Key.Escape);
        Check(q.PartyItemCount(431)==1,"Pyrdacor's actual battle loot supplies the Magic Parchment");

        await StepQuestTile(464,36,2);
        Check(g.MapId==465 && (Vector2I)g.World!.Feet.Floor()==At(20,3),"The original staircase lands beside the bat passage");
        // The staircase faces south. Set the test camera west before walking along the arrival corridor.
        g.World!.Look(-Mathf.Pi/2-g.World.Heading,0);
        await WalkToBatEvent();
        Check(g.Page=="map-story" && (GameText.German ? QuestText("Fledermäusen") && QuestText("Gewölbe") :
            QuestText("parchment in your pack") && QuestText("swarm settles across the ceiling")),
            "Walking in with the parchment opens the localized bat-swarm message");
        Check(!q.Events.EventDisabled(465,30) && bats.All(cell=>BatTile(cell)!=30),
            "The bat tiles and event state wait for acknowledgement");
        await ReadQuestPopups();
        Check(q.Events.EventDisabled(465,30) && bats.All(cell=>BatTile(cell)==30) && q.PartyItemCount(431)==1,
            "Acknowledging the message places all seven bat tiles and keeps the parchment");

        var afterBats=Checkpoint.Capture(g);
        Check(g.RestoreJourney(afterBats) && g.GoTo(465,At(19,3),3),"Reload and return to the bat passage");
        await WalkToBatEvent();
        Check(g.Page=="" && bats.All(cell=>BatTile(cell)==30),"The bats remain and their message does not repeat after reload");

        // Make the normal pick-lock action fail consistently so each chest calls its own guards.
        q.Vitals.Reward(1,"Skill","Decrease",6,65535,false);
        q.Vitals.Reward(1,"Attribute","Decrease",2,65535,false);
        Check(q.Vitals.Skill(1,6)==0 && q.Vitals.Attribute(1,2)==0,"Prepare a deterministic lock and trap roll");
        var beforeTraps=Checkpoint.Capture(g);
        (int X,int Chest)[] compartments=[(14,220),(16,214),(18,213)];
        for (int guard=0;guard<compartments.Length;guard++)
        {
            Check(g.RestoreJourney(beforeTraps),"Reload the separate trial for this wall compartment");
            var (x,chest)=compartments[guard];
            await FaceQuestTile(369,At(x,19));
            await Tap(Key.Space);
            Check(g.Page=="locked","The wall compartment is locked");
            await QuestLabel("Examine lock");
            await PressQuestButton(b=>b.Text.StartsWith(GameText.T("Pick the lock"),StringComparison.Ordinal));
            Check(g.Page=="map-story" && (GameText.German ? QuestText("Wächter erscheinen") && QuestText("Wandfach") :
                QuestText("ancient machinery") && QuestText("guards appear behind you")),
                $"The failed lock at ({x},19) shows the localized guard warning");
            Check(q.Events.CharacterHidden(369,guard,true),"The guards wait until the warning is read");
            await ReadQuestPopups();
            Check(!q.Events.CharacterHidden(369,guard,true) && !q.Locks.ChestOpen(chest),
                $"The warning summons guard patrol {guard+1} while leaving the chest locked");
        }
        if (GameText.German)
        {
            Check(g.RestoreJourney(NativeSave.InitialCheckpoint()),"Start Gunbar's statue route from the unplayed German campaign");
            await CheckAdvancedChestCondition();
        }

        async Task WalkToBatEvent()
        {
            KeyState(Key.W,true);
            try { await Until(()=>(Vector2I)g.World!.Feet.Floor()==batEvent,"Walk west into the bat passage"); }
            finally { KeyState(Key.W,false); }
            await Frames(2);
        }
    }
}
