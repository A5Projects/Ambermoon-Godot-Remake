using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

internal sealed record PatrolRecord(int Collision,bool ChaseOnly);
internal sealed record InnRecord(string Name,int Cost,int X,int Y,int Map,int Healing);
internal sealed record EncounterRecords(Dictionary<int,PatrolRecord> Patrols,Dictionary<int,bool> Camp,
    Dictionary<int,InnRecord> Inns,int Awake)
{
    static readonly EditionResource<EncounterRecords> CachedData=new(()=>JsonSerializer.Deserialize<EncounterRecords>(
        FileAccess.GetFileAsString(CampaignEdition.Path("res://art/combat/encounters.json")),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!);
    internal static EncounterRecords Data=>CachedData.Value;
}

// Monster positions are local to the current visit. The original, persistent character
// bits determine which patrols are present after a return or a load.
internal sealed class EncounterPatrols
{
    WorldMap? _map;
    internal WorldLab? Lab { get; private set; }
    Dictionary<int,WorldDrawing> _drawings=new();
    Dictionary<int,WorldGroup> _groups=new();
    Dictionary<int,WorldWall> _walls=new();
    readonly Dictionary<int,Vector2> _feet=new(),_destinations=new();
    readonly Random _random=OS.GetCmdlineUserArgs().Any(a=>a.StartsWith("--check=")) ? new Random(31) : new Random();
    int _slot=-1;
    Vector2I _lastPlayer=new(-1,-1);
    float _grace;
    internal bool SeesPlayer {get;private set;}
    internal Vector2 Position(WorldActor actor)=>_feet.GetValueOrDefault(actor.Slot,new Vector2(actor.X-.5f,actor.Y-.5f));
    internal void AllowRetreat()=>_grace=4;
    internal void Reset()
    {
        _map=null; _feet.Clear(); _destinations.Clear(); _slot=-1; SeesPlayer=false;
        _lastPlayer=new(-1,-1); _grace=0;
    }
    internal void Visit(WorldMap map)
    {
        if (ReferenceEquals(map,_map)) return;
        if (_map?.Id!=map.Id)
        {
            Reset();
            Lab=map.Labdata!=0 && map.Characters.Any(a=>a.Type=="Monster") ? WorldAtlas.Read<WorldLab>($"labs/{map.Labdata}-{map.Palette}.json"):null;
            _drawings=Lab?.ObjectDescriptions.ToDictionary(o=>o.Index)??new();
            _groups=Lab?.Objects.ToDictionary(o=>o.Index)??new();
            _walls=Lab?.Walls.ToDictionary(o=>o.Index)??new();
        }
        _map=map;
    }
    internal WorldActor? Step(Quest quest,Vector2 player,float delta)
    {
        var map=_map!;
        int now=quest.Party.TimeSlot;
        bool newSlot=_slot>=0 && now!=_slot;
        var cell=(Vector2I)player.Floor();
        bool playerMoved=cell!=_lastPlayer;
        _slot=now; _lastPlayer=cell;
        _grace=Math.Max(0,_grace-delta);
        SeesPlayer=false;
        foreach (var actor in map.ActiveActors)
        {
            if (actor.Type!="Monster") continue;
            var rule=EncounterRecords.Data.Patrols[(map.Id-1)*32+actor.Slot-1];
            var position=Position(actor);
            var from=(Vector2I)position.Floor();
            bool visible=Visible(from,cell);
            if(visible) SeesPlayer=true;
            if (_grace>0) continue;
            bool Clear(Vector2I next)
            {
                if (!map.Contains(next) || quest.Locks.Blocks(map,next,quest.Events)) return false;
                var type=WorldAtlas.EventAt(map.Id,next,quest.Events)?.Type;
                if(type is "Door" or "Chest" or "EnterPlace" or "Teleport" or "Riddlemouth") return false;
                var index=map.Index(next);
                if(Lab==null) return map.Walk[index]!=0 && map.Pose[index]!=7;
                if(map.Kind[index]==3) return false;
                int mask=1<<rule.Collision;
                int element=map.Element[index];
                if(map.Kind[index]==2) return (_walls[element].AllowedCollisionClasses&mask)!=0;
                if(map.Kind[index]==1 && _groups.TryGetValue(element,out var group))
                    return group.Parts.All(p=>!_drawings.TryGetValue(p.Description,out var d) || d.DisplayWidth<102 || (d.AllowedCollisionClasses&mask)!=0);
                return true;
            }
            if (visible && Lab!=null) _destinations[actor.Slot]=player;
            else if (visible && (newSlot || playerMoved))
            {
                var direction=(cell-from).Sign();
                foreach(var step in new[]{direction,new Vector2I(0,direction.Y),new Vector2I(direction.X,0)})
                    if(step!=Vector2I.Zero && Clear(from+step)) { _destinations[actor.Slot]=Center(from+step); break; }
            }
            else if(!visible && newSlot && !rule.ChaseOnly && actor.Movement=="Random")
            {
                for(int attempt=0;attempt<10;attempt++)
                {
                    var target=from+new Vector2I(_random.Next(-1,2),_random.Next(-1,2));
                    if(Clear(target)) { _destinations[actor.Slot]=Center(target); break; }
                }
            }
            if (_destinations.TryGetValue(actor.Slot,out var goal))
            {
                var next=Lab==null?goal:position.MoveToward(goal,delta*.5f);
                var nextCell=(Vector2I)next.Floor();
                if(nextCell==from || Clear(nextCell)) _feet[actor.Slot]=position=next;
                if(position==goal || !visible && !Clear((Vector2I)goal.Floor())) _destinations.Remove(actor.Slot);
            }
            if (!visible) continue;
            if(Lab==null && (Vector2I)position.Floor()==cell) return actor;
            if(Lab!=null && _groups.TryGetValue(actor.GraphicIndex,out var shape) && shape.Parts.Length>0 &&
                _drawings.TryGetValue(shape.Parts[0].Description,out var size) &&
                position.DistanceTo(player)<=.5f+.5f*size.DisplayWidth/512f) return actor;
        }
        return null;
    }
    static Vector2 Center(Vector2I field)=>(Vector2)field+Vector2.One*.5f;
    bool Visible(Vector2I source,Vector2I target)
    {
        // The 3D release tests wall BlockSight. On overhead maps invisibility
        // and impassable terrain obscure the traveller.
        var map=_map!;
        int count=(int)Math.Ceiling(source.DistanceTo(target)*3);
        for(int i=1;i<=count;i++)
        {
            var p=(Vector2I)Center(source).Lerp(Center(target),(float)i/count).Floor();
            if(!map.Contains(p)) return false;
            int k=map.Index(p);
            if(Lab==null ? map.Pose[k]==6 || map.Walk[k]==0 : map.Kind[k]==3 ||
                map.Kind[k]==2 && _walls.TryGetValue(map.Element[k],out var wall) && wall.BlockSight) return false;
        }
        return true;
    }
}
