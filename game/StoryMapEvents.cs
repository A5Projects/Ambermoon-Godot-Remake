using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class Expedition
{
    enum Gesture { Move, Look, Touch, Item, Mouth, Levitate, Always }
    sealed record StorySource(WorldMap Map,Vector2I Cell,WorldEvent Event,Gesture Gesture,int Item=0);
    Action? _afterStoryWindowClosed;
    (int Map,int Entry,Vector2I Cell)? _lastMovementEvent;

    bool CanSeeStory(WorldMap map)=>!Journal.Vitals.Current(SelectedMemberId).Conditions.HasFlag(CombatCondition.Blind) &&
        ((map.MapFlags&4)==0 || Journal.BuffLevel(0)>0);

    bool CanOpenMapText(WorldMap map,WorldEvent e,Gesture gesture)=>
        !map.EventEntries.Any(entry=>entry.EventIndex==e.Index) ||
        (e.TriggerIfBlind || CanSeeStory(map)) && (gesture==Gesture.Always ||
            gesture==Gesture.Move && (e.PopupTrigger&1)!=0 || gesture==Gesture.Look && (e.PopupTrigger&2)!=0);

    StorySource? StoryTarget()
    {
        if (Below && !InTown && (Cellar.NearStairs || Cellar.NearRiddle) || AtHouse && House.Prompt.Length>0) return null;
        var cell=(Vector2I)CurrentFeet.Floor();
        var map=WorldAtlas.Map(MapId);
        StorySource? look=null;
        foreach (var target in new[]{cell+WorldAtlas.Neighbor(CurrentFacing),cell})
        {
            if (!map.Contains(target)) continue;
            var first=ObjectContact(map,target)??WorldAtlas.EventAt(map.Id,target,Journal.Events);
            if (first==null) continue;
            // Resolve the original conditions against this journey before choosing a gesture.
            // A switch can have separate Hand, Eye, and item branches on the very same square.
            var e=first;
            for (int steps=0;e!=null && steps<map.Events.Length;steps++)
            {
                StorySource Source(Gesture gesture,int item=0)=>new(map,target,first,gesture,item);
                switch (e.Type)
                {
                    case "Condition":
                        switch (e.ConditionType)
                        {
                            case "MultiCursor":
                                var actions=ContextStoryActions(map,target,first).Select(action=>action.Label).ToArray();
                                if(actions.Contains("Use")) return Source(Gesture.Touch);
                                if(actions.Contains("Talk")) return Source(Gesture.Mouth);
                                if(actions.Contains("Look")) look??=Source(Gesture.Look);
                                e=null;
                                break;
                            case "Hand": return Source(Gesture.Touch);
                            case "Eye": look??=Source(Gesture.Look); e=null; break;
                            case "SayWord": return Source(Gesture.Mouth);
                            case "EnterNumber": return Source(Gesture.Touch);
                            case "Levitating" when Journal.Party.Members.Any(Journal.Vitals.CanLevitate): return Source(Gesture.Levitate);
                        }
                        if (e==null) break;
                        bool pass=StoryCondition(e,Gesture.Touch,0,false,map,target);
                        var link=pass ? e.Next : e.FalseEventIndex;
                        e=link is int i && (uint)i<map.Events.Length ? map.Events[i] : null;
                        continue;
                    case "Riddlemouth": return Source(Gesture.Mouth);
                    case "Door": return Source(Gesture.Touch);
                    case "Chest": look??=Source(Gesture.Look); break;
                    case "Decision": return Source(Gesture.Touch);
                    case "MapText":
                        if (e.TextIndex is not int ti || (uint)ti>=map.Texts.Length)
                        {
                            e=StoryLink(map,e.Next);
                            continue;
                        }
                        if (CanOpenMapText(map,e,first==e ? Gesture.Look : Gesture.Always))
                            look??=Source(Gesture.Look);
                        break;
                    case "Teleport" when e.Transition is "WindGate" or "Outro": return Source(Gesture.Move);
                    case "EnterPlace": return Source(Gesture.Touch);
                }
                break;
            }
        }
        return look;
    }

    WorldEvent? ObjectContact(WorldMap map,Vector2I cell)
    {
        if (!map.Contains(cell)) return null;
        var actor=Journal.Events.Apply(map).ActiveActors.FirstOrDefault(a=>
            a.Type=="MapObject" && a.EventIndex>0 && a.At(Journal.Party.TimeSlot)==cell);
        return actor==null ? null : WorldAtlas.Entry(map,actor.EventIndex,Journal.Events);
    }

    bool StoryCondition(WorldEvent e,Gesture gesture,int item,bool last,WorldMap map,Vector2I cell)
    {
        int id=e.ObjectIndex;
        if (e.ConditionType=="UseItem") return gesture==Gesture.Item && item==id && Journal.HasPartyItem(id);
        bool? value=e.ConditionType switch {
            "MultiCursor"=>((gesture switch {Gesture.Touch=>1,Gesture.Look=>2,Gesture.Mouth=>4,_=>0})&id)!=0,
            "Attribute"=>Journal.Vitals.Attribute(SelectedMemberId,id)+(id==7 ? Journal.BuffLevel(3) : 0)>=e.Count,
            "CanSee"=>CanSeeStory(map),
            "ChestOpen"=>Journal.Locks.ChestOpen(id+1), // Script lock bits are zero-based; inventory chest IDs are one-based.
            "LeadClass"=>Enum.TryParse<CombatItemClass>(Journal.Party.Describe(SelectedMemberId).Vocation,out var vocation) && (int)vocation==id,
            "Skill"=>Journal.Vitals.Skill(SelectedMemberId,id)+(id==7 && CampaignEdition.Advanced ? Journal.BuffLevel(4) : 0)>=e.Count,
            "SpellEmpowered" when id is >=0 and <3=>(Journal.Vitals.Development(SelectedMemberId).Flags&(16<<id))!=0,
            "IsNight"=>Journal.Party.TimeSlot/12 is >=22 or <5,
            "TransportAtLocation"=>Journal.Travel.At(map.Id,cell.X,cell.Y) is {} craft &&
                (id==0 || Enum.TryParse<TravelMode>(craft.Type,out var mode) && (int)mode==id),
            "TravelType"=>(int)Journal.Travel.Mode==id,
            "Hand"=>gesture==Gesture.Touch, "Eye"=>gesture==Gesture.Look, "Mouth"=>gesture==Gesture.Mouth, "Levitating"=>gesture==Gesture.Levitate,
            "GlobalVariable"=>Journal.Variable(id),"LastEventResult"=>last,
            "ItemOwned"=>Journal.PartyItemCount(id)>=(e.Value==0 ? 1 : Math.Max(1,e.Count)),
            "CharacterBit"=>CharacterBit(id),"EventBit"=>EventBit(id),"DoorOpen"=>Journal.Locks.DoorOpen(id),
            "PartyMember"=>Journal.Party.Contains(id) && (((int)(Journal.Vitals.Get(id)?.Conditions??0))&e.DisallowedAilments)==0,
            _=>null
        };
        return value.HasValue && value.Value==(e.Value!=0);
    }

    bool EventBit(int bit)
    {
        int id=1+bit/64, entry=1+bit%64;
        return Journal.Events.EventDisabled(id,entry,Array.IndexOf(WorldAtlas.Map(id).DisabledEntries,entry)>=0);
    }
    bool CharacterBit(int bit)
    {
        int id=1+bit/32,slot=bit%32;
        return Journal.Events.CharacterHidden(id,slot,WorldAtlas.Map(id).Characters.FirstOrDefault(c=>c.Slot==slot+1)?.Hidden??false);
    }
    Action? StoryInteraction()
    {
        var story=StoryTarget();
        if (story?.Event.Type=="Door" && Journal.Locks.Locked(story.Event)) return () => RunStory(story);
        if (NearbySpoils(story) is {} pile) return () => OpenBattleLoot(pile);
        if (story==null) return null;
        return () =>
        {
            if (story.Gesture!=Gesture.Levitate || Journal.Party.Members.Any(Journal.Vitals.TryLevitate)) RunStory(story);
        };
    }
    internal bool TryStoryStep(int id,Vector2I cell)
    {
        if (Page!="" || id==258 && House.Prompt.Length>0) return false;
        Journal.ObserveVisit(id,cell);
        if (Journal.Travel.IgnoresEvents) return true;
        var map=WorldAtlas.Map(id);
        var actor=ObjectContact(map,cell);
        var e=actor??WorldAtlas.EventAt(id,cell,Journal.Events);
        if (e==null || e.Type=="Riddlemouth" || e.Type=="MapText" && (e.PopupTrigger&1)==0)
        {
            if (FirstPerson) _lastMovementEvent=null;
            return false;
        }
        RunMovementStory(map,cell,e,actor==null ? map.Event[map.Index(cell)] : -1-e.Index);
        return true;
    }

    void RunMovementStory(WorldMap map,Vector2I cell,WorldEvent e,int entry)
    {
        if (_lastMovementEvent is {} last && last.Map==map.Id && last.Entry==entry)
        {
            var next=e;
            bool random=false;
            int budget=map.Events.Length;
            while (next?.Type is "Condition" or "Dice100Roll" && budget-->0)
            {
                random|=next.Type=="Dice100Roll";
                next=StoryLink(map,next.Next);
            }
            bool hadText=next?.Type=="MapText";
            if (hadText)
            {
                next=StoryLink(map,next!.Next);
                if (next==null) return;
            }
            // Repeat transitions, ordinary pickups and repeatable encounters. A 3D
            // encounter should not roll again while the party is on the same square.
            bool same3DSquare=FirstPerson && last.Cell==cell;
            if (next!=null && next.Type switch {
                "Teleport" or "Chest" or "Door" or "EnterPlace" or "ChangeBuffs" or
                "Riddlemouth" or "Reward" or "Action" or "ChangeTile"=>false,
                "Trap" or "Spinner"=>same3DSquare,
                "StartBattle"=>random ? same3DSquare : !hadText,
                _=>true
            }) return;
        }
        _lastMovementEvent=(map.Id,entry,cell);
        RunStory(new(map,cell,e,Gesture.Move));
    }

    static WorldEvent? StoryLink(WorldMap map,int? link)=>
        link is int index && (uint)index<map.Events.Length ? map.Events[index] : null;

    static bool LeadsToRandomBattle(WorldMap map,WorldEvent? start)
    {
        var seen=new HashSet<WorldEvent>();
        var cur=start;
        while (cur!=null && seen.Add(cur))
        {
            if (cur.Type=="StartBattle") return true;
            if (cur.Type is not ("MapText" or "ChangeMusic" or "Condition" or "Dice100Roll")) return false;
            cur=StoryLink(map,cur.Next);
        }
        return false;
    }

    internal static string FilterStoryMapText(int mapId,int textIndex,string raw)
    {
        if (!CampaignEdition.Advanced || mapId!=262 || textIndex!=3) return raw;
        // Remove the Ambermoon Advanced balance-changes section (superseded by adjustable difficulty)
        // while keeping the Episode III title and new quest-line remarks intact in both EN and DE.
        (string startMarker,string contentMarker)=raw.Contains("GENERELLE ÄNDERUNGEN",StringComparison.OrdinalIgnoreCase)
            ? ("GENERELLE ÄNDERUNGEN","INHALT")
            : ("GENERAL CHANGES","CONTENT");
        int start=raw.IndexOf(startMarker,StringComparison.OrdinalIgnoreCase);
        int content=start>=0 ? raw.IndexOf(contentMarker,start+startMarker.Length,StringComparison.OrdinalIgnoreCase) : -1;
        if (start<0 || content<0) return raw;
        string prefix=raw[..start].TrimEnd('^',' ');
        string suffix=raw[(content+contentMarker.Length)..].TrimStart('^',' ');
        string combined=prefix+"^"+suffix;
        while (combined.Contains("^^",StringComparison.Ordinal))
            combined=combined.Replace("^^","^",StringComparison.Ordinal);
        return combined;
    }

    StorySource? MapUseItemTarget(int itemId)
    {
        if (CombatActive || itemId<=0 || !Journal.HasPartyItem(itemId)) return null;
        var map=WorldAtlas.Map(MapId);
        var feet=(Vector2I)CurrentFeet.Floor();
        // Match original Ambermoon TestUseItemMapEvent: check standing square first, then the square ahead.
        foreach (var target in new[]{feet,feet+WorldAtlas.Neighbor(CurrentFacing)})
        {
            if (!map.Contains(target)) continue;
            var first=ObjectContact(map,target)??WorldAtlas.EventAt(map.Id,target,Journal.Events);
            if (first==null) continue;
            var e=first;
            bool result=false;
            var trigger=Gesture.Item;
            for (int steps=0;e!=null && steps<map.Events.Length;steps++)
            {
                if (e.Type=="Condition" && e.ConditionType is not ("SayWord" or "EnterNumber"))
                {
                    if (e.ConditionType=="UseItem" && e.ObjectIndex==itemId && e.Value!=0)
                        return new(map,target,first,Gesture.Item,itemId);
                    result=StoryCondition(e,trigger,itemId,result,map,target);
                    var link=result ? e.Next : e.FalseEventIndex;
                    e=StoryLink(map,link);
                    if (result && e?.ConditionType is not ("Eye" or "Hand" or "Mouth")) trigger=Gesture.Always;
                    continue;
                }
                break;
            }
        }
        return null;
    }

    internal bool CanUseItemOnMap(int itemId)=>MapUseItemTarget(itemId)!=null;

    internal bool TryUseItemOnMap(int itemId)
    {
        if (MapUseItemTarget(itemId) is not {} target) return false;
        if (Page.Length!=0) ClosePage();
        RunStory(target);
        return true;
    }

    internal void ResumeStoneEvent()
    {
        var map=WorldAtlas.Map(259);
        var e=WorldAtlas.EventAt(259,Cellar.RiddleCell,Journal.Events);
        if (e?.Type=="Riddlemouth" && e.Next is int n)
            RunStory(new(map,Cellar.RiddleCell,map.Events[n],Gesture.Touch));
    }

    void RunStory(StorySource source)
    {
        if (_storySequenceContinuation!=null) return;
        var map=source.Map;
        var cell=source.Cell;
        int previousMusic=Sound.Song;
        bool usedItem=false;
        bool randomEncounter=false;
        bool isSurface=WorldAtlas.Find(map.Id)?.Surface==true;
        void Continue(WorldEvent? e,bool result,Gesture gesture=Gesture.Always)
        {
            using var batch=Journal.Events.Batch();
            try
            {
            var visited=new HashSet<WorldEvent>();
            while (e!=null && visited.Add(e))
            {
                var next=Link(e.Next);
                var failed=Link(e.UnlockFailedEventIndex);
                Action? trap=failed==null ? null : ()=>Continue(failed,true);
                if (e.Type=="MapText" && !CanOpenMapText(map,e,gesture))
                {
                    if (source.Gesture==Gesture.Move) _lastMovementEvent=null;
                    return;
                }
                Journal.ObserveMapEvent(map.Id,e);
                switch (e.Type)
                {
                    case "Condition":
                        if (e.ConditionType is "SayWord" or "EnterNumber")
                        {
                            if (e.ConditionType=="SayWord" && ReferenceEquals(e,source.Event) && gesture!=Gesture.Mouth) return;
                            var answer=e;
                            AskMapQuestion(map,answer,correct=>Continue(correct ? next : Link(answer.FalseEventIndex),true));
                            return;
                        }
                        if (!StoryCondition(e,gesture,source.Item,result,map,cell))
                        {
                            next=Link(e.FalseEventIndex);
                            if (next==null && source.Gesture==Gesture.Move)
                                _lastMovementEvent=null;
                            result=false;
                        }
                        else
                        {
                            if(!usedItem && e.ConditionType=="UseItem" && next!=null)
                            {
                                usedItem=true;
                                if(Items.Get(source.Item).DestroyedOnUse) Journal.RemovePartyItems(source.Item,1);
                            }
                            if (next?.ConditionType is not ("Eye" or "Hand" or "Mouth")) gesture=Gesture.Always;
                        }
                        break;
                    case "MapText":
                        if (NoEncounters && (randomEncounter || isSurface && source.Gesture==Gesture.Move) && LeadsToRandomBattle(map,next))
                        {
                            if (source.Gesture==Gesture.Move) _lastMovementEvent=null;
                            return;
                        }
                        if (e.TextIndex is not int ti || (uint)ti>=map.Texts.Length) break;
                        ShowStoryPage("map-story",Items.Title(map.Name),Journal.FormatText(FilterStoryMapText(map.Id,ti,map.GetText(ti))),e.EventImageIndex,() => {
                                ClosePage(); Continue(next,result);
                            });
                        return;
                    case "Decision":
                        var no=Link(e.NoEventIndex);
                        _afterStoryWindowClosed=()=>Continue(no,false);
                        ShowPage("map-decision",Items.Title(map.Name),Journal.FormatText(map.GetText(e.TextIndex)),
                            null,"Yes",()=> {
                                _afterStoryWindowClosed=null;
                                ClosePage();
                                Continue(next,true);
                            },"No   Esc",ClosePage);
                        return;
                    case "Action": ApplyAction(e); break;
                    case "ChangeMusic": Sound.PlaySong(e.MusicIndex==255 ? previousMusic : e.MusicIndex); break;
                    case "Delay":
                        StartStorySequence(e.Milliseconds*.001,0,()=>Continue(next,true));
                        return;
                    case "Shake" when e.Shakes>0:
                        StartStorySequence(e.Shakes*.1,e.Shakes,()=>Continue(next,true));
                        return;
                    case "ChangeTile":
                        Journal.Events.SetFront(e.MapId==0 ? map.Id : e.MapId,
                            new(e.X==0 ? cell.X : e.X-1,e.Y==0 ? cell.Y : e.Y-1),e.FrontTileIndex);
                        break;
                    case "Teleport":
                        if (gesture is Gesture.Always or Gesture.Move) FollowStoryPassage(map,cell,e);
                        return;
                    case "Riddlemouth":
                        if (gesture!=Gesture.Move) OpenWorldRiddle(map,e,()=>Continue(next,true));
                        return;
                    case "Dice100Roll":
                        if (NoEncounters && LeadsToRandomBattle(map,next))
                        {
                            result=false;
                            next=Link(e.FalseEventIndex);
                            if (next==null && source.Gesture==Gesture.Move) _lastMovementEvent=null;
                            break;
                        }
                        randomEncounter=true;
                        result=Random.Shared.Next(100)<e.Chance;
                        if (!result) next=Link(e.FalseEventIndex);
                        break;
                    case "StartBattle":
                        if (gesture is Gesture.Always or Gesture.Move)
                        {
                            if (NoEncounters && (randomEncounter || isSurface))
                            {
                                if (source.Gesture==Gesture.Move) _lastMovementEvent=null;
                                return;
                            }
                            StartStoryBattle(map.Id,cell,e.Index,e.MonsterGroupIndex,won=>Continue(next,won));
                        }
                        return;
                    case "EnterPlace": EnterStore(e); return;
                    case "Reward":
                        Journal.ApplyReward(e.RewardType,e.Operation,e.RewardTypeValue,e.Value,e.Random,e.Target.GetInt32(),SelectedMemberId);
                        if (!IsPartyAlive()) { RefreshParty(); ShowGameOver(); return; }
                        gesture=Gesture.Always;
                        break;
                    case "Trap":
                        if (gesture is Gesture.Always or Gesture.Move)
                        {
                            var hit=new List<string>();
                            int trapTarget=Journal.Party.Contains(SelectedMemberId) ? SelectedMemberId : Journal.Party.Members[0];
                            foreach (int id in e.Target.GetString()=="All" ? Journal.Party.Members : (IEnumerable<int>)[trapTarget])
                                if (Journal.Vitals.Trap(id,e.Ailment,e.BaseDamage)) hit.Add(Journal.Party.Describe(id).Title);
                            RefreshParty();
                            bool fallen=!IsPartyAlive();
                            string message=hit.Count==0 ? "The party avoids the trap." : GameText.F($"{string.Join(", ",hit)} caught in the trap.");
                            if (fallen) ShowGameOver(message);
                            else ShowPage("map-trap","Trap",message,null,"Continue",()=> {ClosePage(); Continue(next,result);});
                        }
                        return;
                    case "Spinner":
                        int direction=WorldAtlas.Direction(e.Direction);
                        int targetDir=direction<0 ? Random.Shared.Next(4) : direction;
                        var spinCell=(Vector2I)CurrentFeet.Floor();
                        if (InWorld && _world!.Is3D)
                        {
                            StartStorySpin(spinCell,targetDir,()=>Continue(next,true));
                            return;
                        }
                        GoTo(map.Id,spinCell,targetDir);
                        break;
                    case "ChangeBuffs":
                        Journal.ChangeBuffs(e.AffectedBuff,e.Add,e.Value,e.Duration);
                        break;
                    case "Spawn":
                        if(e.TravelType==null || !Journal.Travel.Spawn(e.TravelType,e.MapId==0 ? map.Id : e.MapId,
                            e.X==0 ? cell.X : e.X-1,e.Y==0 ? cell.Y : e.Y-1))
                        {
                            Notify("There is no room to place the transport.");
                            return;
                        }
                        result=true;
                        break;
                    case "Chest":
                        if (e.FindChanceReduction!=0 && Random.Shared.Next(100)>=Journal.Vitals.Skill(SelectedMemberId,7)+(CampaignEdition.Advanced ? Journal.BuffLevel(4) : 0))
                        {
                            Notify("You find nothing.");
                            return;
                        }
                        if (StoryLocked(e))
                        {
                            var chestEvent=e;
                            RequestUnlock(map,cell,chestEvent,()=>Continue(chestEvent,true),trap);
                            return;
                        }
                        int chestId=e.RealChestIndex, entry=map.Event[map.Index(cell)];
                        bool removable=(e.Flags&1)!=0, temporary=(e.Flags&2)!=0;
                        var original=Journal.Inventory.Chest(chestId);
                        if (removable && original.Gold==0 && original.Food==0 && original.Slots.All(s=>s.Empty))
                        {
                            if (!temporary && entry>0) Journal.Events.SetEventBit((map.Id-1)*64+entry-1,true);
                            return;
                        }
                        if (temporary) original=original with {Slots=(InventorySlot[])original.Slots.Clone()};
                        BeginOverlay("chest");
                        _afterStoryWindowClosed=() => {
                            var chest=Journal.Inventory.Chest(chestId);
                            bool removed=removable && chest.Gold==0 && chest.Food==0 && chest.Slots.All(s=>s.Empty);
                            if (temporary) Journal.Inventory.RestoreChest(chestId,original);
                            if (removed && !temporary && entry>0) Journal.Events.SetEventBit((map.Id-1)*64+entry-1,true);
                            Continue(next,removed);
                        };
                        ShowLoot(chestId,removable);
                        return;
                    case "Door":
                        if (StoryLocked(e)) RequestUnlock(map,cell,e,()=>Continue(next,true),trap);
                        else Continue(next,false);
                        return;
                }
                e=next;
            }
            }
            finally { Journal.Events.SyncSpannenbergBandits(); }
        }
        WorldEvent? Link(int? i) => StoryLink(map,i);
        Continue(source.Event,false,source.Gesture);
    }
    void ApplyAction(WorldEvent e)
    {
        static bool Bit(int op,bool old) => op switch { 0=>false, 1=>true, 2=>!old, _=>old };
        int id=e.ObjectIndex;
        switch (e.ActionType)
        {
            case "AddKeyword": Journal.Learn(id); break;
            case "AddItem":
                if (e.Value==0) Journal.RemovePartyItems(id,Math.Max(1,e.Count));
                else GivePartyItem(id,Math.Max(1,e.Count));
                break;
            case "LockDoor": Journal.Locks.SetDoorOpen(id,Bit(e.Value,Journal.Locks.DoorOpen(id))); break;
            case "SetGlobalVariable": Journal.SetVariable(id,Bit(e.Value,Journal.Variable(id))); break;
            case "SetEventBit":
                int map=1+id/64, entry=1+id%64;
                bool disabled=Array.IndexOf(WorldAtlas.Map(map).DisabledEntries,entry)>=0;
                Journal.Events.SetEventBit(id,Bit(e.Value,Journal.Events.EventDisabled(map,entry,disabled)));
                break;
            case "SetCharacterBit":
                int target=1+id/32, slot=id%32;
                bool hidden=WorldAtlas.Map(target).Characters.FirstOrDefault(c=>c.Slot==slot+1)?.Hidden??false;
                Journal.Events.SetCharacterBit(id,Bit(e.Value,Journal.Events.CharacterHidden(target,slot,hidden)));
                break;
        }
    }
    void GivePartyItem(int itemId,int count)
    {
        int primary=Journal.Party.Contains(SelectedMemberId) ? SelectedMemberId : 1;
        foreach (int memberId in Journal.Party.Members.Prepend(primary).Distinct())
        {
            var pack=Journal.Vitals.InventoryFor(memberId);
            if (!pack.TryGiveItem(itemId,count,out _)) continue;
            pack.SaveMemberItems();
            Journal.Campaign.Refresh();
            return;
        }
    }
    internal void FinishStoryWindow()
    {
        var closed=_afterStoryWindowClosed;
        _afterStoryWindowClosed=null;
        closed?.Invoke();
    }
    internal void RefreshStoryMaps()
    {
        Cellar.RefreshEvents(Journal.Events);
        Town?.RefreshEvents(Journal.Events);
        _world?.RefreshEvents();
        _hintUpdate=0;
    }
}
