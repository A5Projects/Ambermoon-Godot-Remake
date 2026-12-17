using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

internal sealed record BattleScenery(int Graphic,int Palette)
{
    sealed record Scene(int Graphic,int[] Palettes);
    static readonly EditionResource<Dictionary<string,Scene[]>> Banks=new(()=>JsonSerializer.Deserialize<Dictionary<string,Scene[]>>(
        FileAccess.GetFileAsString(CampaignEdition.Path(CombatViewArt.Art+"backgrounds.json")),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!);

    internal static BattleScenery FromIndex(bool labyrinth,int index,int timeSlot)
    {
        int hour=timeSlot/12;
        var scene=Banks.Value[labyrinth?"Labyrinth":"Flat"][index];
        int light=hour is >=7 and <19 ? 0 : hour is <5 or >=21 ? 2 : 1;
        return new(scene.Graphic,scene.Palettes[light]);
    }

    internal static BattleScenery For(int mapId,Vector2I triggerCell,int timeSlot,WorldActor? actor=null,JourneyEvents? events=null)
    {
        var place=WorldAtlas.Find(mapId)??throw new ArgumentOutOfRangeException(nameof(mapId));
        if (actor!=null) return FromIndex(place.Is3D,actor.CombatBg,timeSlot);
        var original=WorldAtlas.Map(mapId);
        var map=events?.Apply(original)??original;
        if (place.Is3D)
        {
            var lab=WorldAtlas.Read<WorldLab>($"labs/{map.Labdata}-{map.Palette}.json");
            return FromIndex(true,lab.DefaultCombatBg,timeSlot);
        }
        int fallback=place.World switch {"ForestMoon"=>6,"Morag"=>4,_=>0};
        if (!map.Contains(triggerCell)) return FromIndex(false,fallback,timeSlot);
        int i=map.Index(triggerCell),tile=map.Back[i]==0?map.Front[i]:map.Back[i];
        if (tile==0) return FromIndex(false,fallback,timeSlot);
        var tiles=WorldAtlas.Read<WorldTiles>($"tiles/{map.Tileset}-{map.Palette}.json");
        var icon=tiles.Icons.Single(t=>t.Index==tile);
        return FromIndex(false,(int)(icon.Flags>>28),timeSlot);
    }
}
