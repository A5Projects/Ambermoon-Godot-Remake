using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

internal enum TravelMode { Walk,Horse,Raft,Ship,MagicalDisc,Eagle,Fly,Swim,WitchBroom,SandLizard,SandShip,Wasp }
internal sealed record ParkedTransport(string Type,int Map,int X,int Y);
internal sealed record TransportSave(string Mode,ParkedTransport[] Parked,int[] ActiveItems);
internal sealed record TravelTile(int Mask,bool Back);
internal sealed record TravelItem(int Id,string Mode,string Special);
internal sealed record TravelCatalog(int[] Maps,int[] NoFlying,Dictionary<int,TravelTile[]> Sets,ParkedTransport[] Stored,TravelItem[] Calls);

internal sealed class CampaignTransport
{
    static readonly EditionResource<TravelCatalog> Catalog=new(()=>JsonSerializer.Deserialize<TravelCatalog>(
        FileAccess.GetFileAsString(CampaignEdition.Path("res://art/transport/transport.json")),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!);
    static TravelCatalog Native=>Catalog.Value;
    readonly List<ParkedTransport> _placed=[..Native.Stored];
    readonly HashSet<int> _items=[];
    internal IReadOnlyList<ParkedTransport> Parked=>_placed;
    internal TravelMode Mode { get; private set; }
    internal bool IgnoresEvents=>Mode is TravelMode.Eagle or TravelMode.Fly or TravelMode.WitchBroom or TravelMode.Wasp;
    internal bool BlocksPassage=>Mode is TravelMode.Horse or TravelMode.Raft or TravelMode.Ship or TravelMode.MagicalDisc or TravelMode.SandLizard or TravelMode.SandShip;
    internal bool CanWindGate=>_items.Contains(134);
    internal bool CanCamp=>Mode is not (TravelMode.Swim or TravelMode.WitchBroom or TravelMode.Eagle or TravelMode.Wasp);
    internal static TravelItem? Item(int id)=>Native.Calls.FirstOrDefault(c=>c.Id==id);
    internal static bool Uses(int map)=>Array.IndexOf(Native.Maps,map)>=0;
    internal static int ObjectFrame(string type)=>type switch {"Horse"=>0,"Raft"=>1,"Ship"=>2,"SandLizard"=>3,"SandShip"=>4,_=>-1};
    internal float WalkDurationScale=>Mode switch {TravelMode.Horse or TravelMode.Ship or TravelMode.SandLizard or TravelMode.SandShip=>.5f,
        TravelMode.Eagle or TravelMode.Wasp=>4f/15,TravelMode.Fly=>4f/30,TravelMode.WitchBroom=>.4f,_=>1};
    internal ParkedTransport? At(int map,int x,int y)=>_placed.FirstOrDefault(t=>t.Map==map && t.X==x && t.Y==y);
    internal bool CanSpawn(int map,int x,int y)=>_placed.Count<32 && Uses(map) && WorldAtlas.Map(map).Contains(new(x,y)) && At(map,x,y)==null;
    internal bool Spawn(string type,int map,int x,int y)
    {
        if(At(map,x,y)?.Type==type) return true;
        if(ObjectFrame(type)<0 || !CanSpawn(map,x,y)) return false;
        _placed.Add(new(type,map,x,y));
        return true;
    }
    internal void SetMode(string type)
    {
        if(Enum.TryParse<TravelMode>(type,true,out var result) && Enum.IsDefined(result)) Mode=result;
    }
    internal bool IsActive(int item)=>_items.Contains(item);
    internal bool ActivateSpecial(int item)=>Item(item) is {Special.Length:>0} && _items.Add(item);
    internal bool Summon(string type,int map)
    {
        if(!Uses(map) || Mode!=TravelMode.Walk) return false;
        var summon=type switch {"Eagle"=>TravelMode.Eagle,"FlyingDisc" or "MagicalDisc"=>TravelMode.MagicalDisc,"WitchBroom"=>TravelMode.WitchBroom,
            "Wasp" when CampaignEdition.Advanced && WorldAtlas.Find(map) is {World:"ForestMoon",Surface:true}=>TravelMode.Wasp,_=>TravelMode.Walk};
        if(summon==TravelMode.Walk || summon is TravelMode.Eagle or TravelMode.WitchBroom && Native.NoFlying.Contains(map)) return false;
        Mode=summon; return true;
    }
    internal bool Allows(WorldMap map,Vector2I cell,TravelMode type)
    {
        if(!map.Contains(cell) || !Native.Sets.TryGetValue(map.Tileset,out var tiles)) return false;
        int i=map.Index(cell),back=map.Back[i],front=map.Front[i];
        if(map.Pose[i] is >=1 and <=5 && type!=TravelMode.Swim) return true;
        if(type is TravelMode.Horse or TravelMode.SandLizard && map.Pose[i]==7) return false;
        int face=front>0 && (back==0 || !tiles[front-1].Back) ? front : back;
        return face>0 && (tiles[face-1].Mask&(1<<(int)type))!=0;
    }
    internal bool CanMove(WorldMap map,Vector2I p)=>Allows(map,p,Mode) ||
        Mode==TravelMode.Walk && Allows(map,p,TravelMode.Swim) || Mode==TravelMode.Swim && Allows(map,p,TravelMode.Walk);
    internal void Arrive(WorldMap map,Vector2I p)
    {
        bool water=map.Pose[map.Index(p)]==7 && At(map.Id,p.X,p.Y)?.Type is not ("Ship" or "Raft" or "SandShip");
        if(Mode is TravelMode.Walk or TravelMode.Swim) Mode=water ? TravelMode.Swim : TravelMode.Walk;
    }
    internal bool Board(ParkedTransport transport)
    {
        if(Mode!=TravelMode.Walk || !_placed.Remove(transport)) return false;
        SetMode(transport.Type);
        return true;
    }

    internal string? DismountFailure(WorldMap map,Vector2I cell)
    {
        if(Mode is TravelMode.Walk or TravelMode.Swim) return "There is no transport here.";
        bool requiresDryLand=Mode is TravelMode.Eagle or TravelMode.WitchBroom or TravelMode.Wasp;
        bool canLand=requiresDryLand
            ? map.Contains(cell) && Allows(map,cell,TravelMode.Walk) && map.Pose[map.Index(cell)]!=7
            : Allows(map,cell,TravelMode.Walk) || Allows(map,cell,TravelMode.Swim);
        if(At(map.Id,cell.X,cell.Y)!=null || !canLand)
            return "There is no landing here.";
        if(ObjectFrame(Mode.ToString())>=0 && !CanSpawn(map.Id,cell.X,cell.Y))
            return "There is no space to leave this transport.";
        return null;
    }

    internal static string DisplayName(string type)
    {
        if(GameText.German)
        {
            string translated=GameText.T(type);
            if(translated!=type) return translated;
        }
        return type switch {
            "SandLizard"=>"Sand Lizard",
            "SandShip"=>"Sand Ship",
            "MagicalDisc"=>"Magical Disc",
            "WitchBroom"=>"Witch Broom",
            _=>Items.Title(type)
        };
    }

    internal string Dismount(WorldMap map,Vector2I cell)
    {
        if(DismountFailure(map,cell) is {} failure) return failure;
        string previous=Mode.ToString();
        if(ObjectFrame(previous)>=0) Spawn(previous,map.Id,cell.X,cell.Y);
        Mode=TravelMode.Walk;
        Arrive(map,cell);
        return GameText.F($"Left {DisplayName(previous)}.");
    }
    internal TransportSave Capture()=>new(Mode.ToString(),_placed.ToArray(),_items.Order().ToArray());
    internal static bool Valid(TransportSave? s)=>s==null || Enum.TryParse<TravelMode>(s.Mode,out var mode) && Enum.IsDefined(mode) && (mode!=TravelMode.Wasp || CampaignEdition.Advanced) &&
        s.Parked is {Length:<=32} && s.Parked.All(p=>p!=null && ObjectFrame(p.Type)>=0 && Uses(p.Map) && WorldAtlas.Map(p.Map).Contains(new(p.X,p.Y))) &&
        s.Parked.Select(p=>(p.Map,p.X,p.Y)).Distinct().Count()==s.Parked.Length &&
        s.ActiveItems!=null && s.ActiveItems.All(id=>Item(id) is {Special.Length:>0});
    internal void Restore(TransportSave? s)
    {
        Mode=s==null ? TravelMode.Walk : Enum.Parse<TravelMode>(s.Mode); _placed.Clear(); _placed.AddRange(s?.Parked??Native.Stored);
        _items.Clear(); if(s!=null) _items.UnionWith(s.ActiveItems);
    }
}

public sealed partial class Quest
{
    internal CampaignTransport Travel { get; }=new();
}
