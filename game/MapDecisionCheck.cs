using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    // Alternate, mutually exclusive outcomes use the same untouched encounter.
    // Start next to the trigger so this fixture can run independently of the equipment journey.
    async Task CheckMapDecision()
    {
        var g=_game;
        var state=g.Journal.Events;
        var before=state.Capture();
        foreach (bool peace in new[]{true,false})
        {
            state.Restore(before);
            Check(g.GoTo(276,new(7,17),3),"Stand one pace east of Nagier’s meeting point");
            await Frames(3);
            Input.ActionPress("move_up");
            try { await Until(()=>g.Page=="map-story","Enter the bandit master's chamber on foot"); }
            finally { Input.ActionRelease("move_up"); }
            await Tap(Key.Enter);
            Check(g.Page=="map-decision" && g.FindChildren("*","Label",true,false).OfType<Label>().Any(l=>
                l.IsVisibleInTree() && l.Text.Contains("make peace",System.StringComparison.OrdinalIgnoreCase)),
                "The original encounter offers peace");
            await Tap(peace ? Key.Enter : Key.Escape);
            Check(g.Page=="map-story","Read the selected outcome");
            await Tap(Key.Enter);
            Check(g.Page=="","Return to the chamber");
            var map=WorldAtlas.Map(276);
            bool SpannenbergBanditsCleared() => state.EventDisabled(263,35) &&
                Enumerable.Range(2,5).All(slot=>state.CharacterHidden(263,slot,slot==2)) &&
                state.Apply(WorldAtlas.Map(263)).ActiveActors.All(a=>a.Type!="Monster" || a.Slot==1);
            bool Outcome() => state.EventDisabled(276,28) && state.EventDisabled(263,36) &&
                state.CharacterHidden(276,4,true)==peace && state.CharacterHidden(276,5,true)!=peace &&
                state.Apply(map).Characters.Single(c=>c.Slot==7).Hidden==peace &&
                (peace ? SpannenbergBanditsCleared() && !state.EventDisabled(263,24)
                    : !state.EventDisabled(263,35) && !state.CharacterHidden(263,3,false));
            Check(Outcome(),peace ? "Peace reveals Nagier and dismisses all Spannenberg and hideout bandits" : "Declining reveals the hostile bandits");
            g._Input(new InputEventKey{Keycode=Key.S,CtrlPressed=true,Pressed=true});
            state.Restore(before);
            await Tap(Key.F9);
            Check(g.MapId==276 && Outcome(),"Loading preserves the choice and the original encounter bits");
            if (!peace)
            {
                state.SetCharacterBit((276-1)*32+4,true);
                state.SyncSpannenbergBandits();
                Check(SpannenbergBanditsCleared(),"Defeating hostile Nagier also clears all Spannenberg bandits");
            }
        }
        // Verify pre-fix legacy post-deal save (only 276:28 + 263:36 disabled) clears Spannenberg bandits on load
        state.Restore(new JourneyEventSave(
            new(){[(276-1)*64+27]=true,[(263-1)*64+35]=true},
            new(){[(276-1)*32+5]=false},
            []));
        Check(state.EventDisabled(263,35) && Enumerable.Range(2,5).All(slot=>state.CharacterHidden(263,slot,slot==2)),
            "Loading a legacy post-peace save automatically clears Spannenberg street and alley bandits");
        state.Restore(before);

        // Verify TownPeople.RefreshVisibility hides disabled Spannenberg NPCs (e.g. Sandire slot 12)
        Check(g.GoTo(263,new(15,28),0),"Visit Spannenberg to verify NPC visibility refresh");
        await Frames(2);
        Check(g.Town!.People.Residents.Any(r=>r.Slot==12),"Sandire (slot 12) starts visible in Spannenberg");
        state.SetCharacterBit((263-1)*32+11,true);
        g.Town.RefreshEvents(state);
        Check(!g.Town.People.Residents.Any(r=>r.Slot==12),"Hiding Sandire removes her from active Spannenberg residents");
        state.Restore(before);
        g.Town.RefreshEvents(state);
        var sample=WorldAtlas.Map(258);
        var cell=new Vector2I(3,2);
        int i=sample.Index(cell);
        var tiles=new JourneyEvents();
        tiles.SetFront(258,cell,0);
        var open=tiles.Apply(sample);
        Check(open.Front[i]==0 && open.Walk[i]!=0 && sample.Front[i]!=0,
            "Removing a house obstacle updates 2D collision without altering the source map");
        tiles.SetFront(258,cell,sample.Front[i]);
        var closed=tiles.Apply(sample);
        Check(closed.Back[i]==sample.Back[i] && closed.Front[i]==sample.Front[i] &&
            closed.Walk[i]==sample.Walk[i] && closed.Pose[i]==sample.Pose[i],"Restoring the obstacle restores its movement and pose");
        tiles.SetFront(258,cell,64);
        tiles.SetFront(258,cell,0);
        var blocked=tiles.Apply(sample);
        Check(blocked.Back[i]==64 && blocked.Front[i]==0 && blocked.Walk[i]==0,
            "Changing the background then clearing the foreground preserves both layer edits");
        var save=tiles.Capture();
        Check(JourneyEvents.Valid(save) && !JourneyEvents.Valid(save with {Tiles=[new(276,0,0,65535)]}),
            "Checkpoint validation rejects missing lab art");
        tiles.Restore(save);
        var restored=tiles.Apply(sample);
        Check(restored.Front[i]==0 && restored.Back[i]==64 && restored.Walk[i]==0,"Changed 2D layers and collision survive a checkpoint");
    }
}
