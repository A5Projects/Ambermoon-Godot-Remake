using Godot;

// Inspect only side-effect-free predicates leading directly to a teleport.
// Stepping and the port's explicit Enter action share quest checks. Only the
// latter satisfies an authored Hand condition. Other event owners retain
// branches that require text, locks, spells, rewards, combat or map changes.
internal static class WorldPassages
{
    internal static WorldExit? Resolve(WorldMap map,WorldEvent? ev,Vector2I cell,Quest quest,bool use)
    {
        for (int steps=0;ev!=null && steps<=map.Events.Length;steps++)
        {
            if (ev.Type=="Teleport" && ev.Transition is not ("WindGate" or "Outro"))
            {
                int destination=ev.MapId>0 ? ev.MapId : map.Id;
                if (quest.Travel.IgnoresEvents || quest.Travel.BlocksPassage && !CampaignTransport.Uses(destination)) return null;
                return new(destination,
                    new(ev.X>0 ? ev.X-1 : cell.X,ev.Y>0 ? ev.Y-1 : cell.Y),WorldAtlas.Direction(ev.Direction));
            }
            if (ev.Type!="Condition") return null;
            bool? passed = ev.ConditionType switch {
                "Hand" => use==(ev.Value!=0),
                "GlobalVariable" => quest.Variable(ev.ObjectIndex)==(ev.Value!=0),
                "ItemOwned" => ev.Value==0 ? quest.PartyItemCount(ev.ObjectIndex)==0 :
                    quest.PartyItemCount(ev.ObjectIndex)>=System.Math.Max(1,ev.Count),
                _ => null
            };
            if (passed==null) return null;
            int? index=passed.Value ? ev.Next : ev.FalseEventIndex;
            if (index is not int i || (uint)i>=map.Events.Length) return null;
            ev=map.Events[i];
            // After a successful condition the release promotes the trigger to
            // Always, except for an immediately following gesture condition.
            if (passed.Value && ev.ConditionType!="Hand") use=false;
        }
        return null;
    }
}
