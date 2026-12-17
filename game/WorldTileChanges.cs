using System.Collections.Generic;
using System.Linq;
using Godot;

// Map.UpdateTile in Ambermoon.net selects which 2D layer to change from the
// incoming icon's flags. Travel permissions can come from the other layer.
internal static class WorldTileChanges
{
    const uint Background=4, UseBackgroundFlags=32, Blocked=128, Walk=256, Swim=32768, Invisible=1u<<26;
    static readonly Dictionary<(bool,int Bank,int Palette),Dictionary<int,uint>> TileFlags=new();
    static readonly Dictionary<(bool,int Bank,int Palette),HashSet<int>> LabTiles=new();
    static Dictionary<int,uint> Flags(WorldMap map)
    {
        var key=(CampaignEdition.Advanced,map.Tileset,map.Palette);
        if (!TileFlags.TryGetValue(key,out var flags))
            TileFlags[key]=flags=WorldAtlas.Read<WorldTiles>($"tiles/{map.Tileset}-{map.Palette}.json").Icons.ToDictionary(i=>i.Index,i=>i.Flags);
        return flags;
    }
    internal static bool Contains(WorldMap map,int tile)
    {
        if (tile==0) return true;
        if (tile<0) return false;
        if (map.Front.Length!=0) return Flags(map).ContainsKey(tile);
        var key=(CampaignEdition.Advanced,map.Labdata,map.Palette);
        if (!LabTiles.TryGetValue(key,out var tiles))
        {
            var lab=WorldAtlas.Read<WorldLab>($"labs/{map.Labdata}-{map.Palette}.json");
            LabTiles[key]=tiles=lab.Walls.Select(w=>w.Index).Concat(lab.Objects.Select(o=>o.Index)).ToHashSet();
        }
        return tiles.Contains(tile);
    }
    internal static bool Valid(WorldMap map,JourneyTile tile) => map.Contains(new(tile.X,tile.Y)) &&
        Contains(map,tile.Front) && (tile.Back is not int back || map.Front.Length!=0 && Contains(map,back));

    internal static JourneyTile Overhead(WorldMap map,JourneyTile change,JourneyTile? previous)
    {
        int i=map.Index(new(change.X,change.Y));
        int front=previous?.Front??map.Front[i],back=previous?.Back??map.Back[i];
        if (change.Front==0 || (Flags(map)[change.Front]&Background)!=0) front=change.Front;
        else back=change.Front;
        return change with {Front=front,Back=back};
    }
    internal static void ApplyOverhead(WorldMap map,JourneyTile change)
    {
        int i=map.Index(new(change.X,change.Y));
        int back=map.Back[i]=change.Back!.Value,front=map.Front[i]=change.Front;
        var flags=Flags(map);
        uint appearance=flags.GetValueOrDefault(front==0 ? back : front);
        uint movement=front!=0 && back!=0 && (appearance&UseBackgroundFlags)!=0 ? flags[back] : appearance;
        bool swimming=(movement&(Swim|Blocked))==Swim;
        int pose=(int)((appearance>>23)&7);
        map.Pose[i]=(byte)(pose is >=1 and <=5 ? pose : (appearance&Invisible)!=0 ? 6 : swimming ? 7 : 0);
        map.Walk[i]=(byte)(pose is >=1 and <=5 || (movement&(Walk|Blocked))==Walk ||
            swimming && WorldAtlas.Find(map.Id)!.Surface ? 1 : 0);
    }
}
