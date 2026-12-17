using System.Text.Json;
using Ambermoon.Data;
using Ambermoon.Data.Enumerations;
using Ambermoon.Data.Legacy;

internal static class OverheadResidents
{
    internal static void Write(GameData data,string output)
    {
        var provider=(IGraphicProvider)data.GraphicInfoProvider;
        var records=provider.GetGraphics(GraphicType.NPC);
        const int columns=16, width=16, height=32;
        int count=provider.NPCGraphicFrameCounts.Values.Sum(bank=>bank.Sum());
        var pixels=new byte[columns*width*((count+columns-1)/columns)*height];
        var banks=new SortedDictionary<int,List<object>>();
        int slot=0;
        foreach (var (bank,first) in provider.NPCGraphicOffsets.OrderBy(pair=>pair.Key))
        {
            var groups=banks[bank]=[];
            var counts=provider.NPCGraphicFrameCounts[bank];
            for (int id=0;id<counts.Count;id++)
            {
                var strip=records[first+id];
                int frames=counts[id];
                if (strip.Width!=width*frames || strip.Height!=height)
                    throw new InvalidDataException($"NPC bank {bank} record {id} has invalid dimensions");
                groups.Add(new { first=slot, count=frames });
                for(int f=0;f<frames;f++,slot++)
                for(int y=0;y<height;y++)
                    Array.Copy(strip.Data,y*strip.Width+f*width,pixels,
                        ((slot/columns*height+y)*columns+slot%columns)*width,width);
            }
        }
        var maps=data.MapManager.Maps.Where(map=>map.Type==MapType.Map2D && map.NPCGfxIndex>0).ToArray();
        foreach (var palette in maps.Select(map=>(int)map.PaletteIndex).Distinct())
            IndexedPng.Write(Path.Combine(output,$"npc2d_p{palette:00}.png"),columns*width,
                pixels.Length/(columns*width),pixels,provider.Palettes[palette],true,false);
        // Map-character animation reads the placed character's tile flags, including
        // UseTileset actors, independently of the tile icon's default animation flags.
        var flags=maps.ToDictionary(map=>(int)map.Index,map=>map.CharacterReferences
            .Select(c=>c==null ? 0 : (int)(c.TileFlags &
                (Tileset.TileFlags.WaveAnimation|Tileset.TileFlags.RandomAnimationStart))).ToArray());
        File.WriteAllText(Path.Combine(output,"npc2d.json"),JsonSerializer.Serialize(new{columns,banks,flags}));
        Console.WriteLine($"Exported {records.Count} NPC records, {slot} complete cels and character animation flags for {maps.Length} maps.");
    }
}
