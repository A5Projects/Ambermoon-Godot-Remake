using System.IO.Compression;
using System.Text.Json;
using Ambermoon.Data;
using Ambermoon.Data.Enumerations;
using Ambermoon.Data.Legacy;

internal static class WorldLocalization
{
    static string Clean(string? text) => (text ?? "").Replace("\0","").Trim();
    static string[] Lines(IEnumerable<string>? texts) => texts?.Select(Clean).ToArray() ?? [];

    static string? ReadItemText(GameData data,Item item)
    {
        if (item.Type != ItemType.TextScroll || item.SpecialValue == 0) return null;
        try { return Clean(data.ItemManager.GetText(item.SpecialValue,item.TextSubIndex)); }
        catch (KeyNotFoundException) { return null; }
        catch (IndexOutOfRangeException) { return null; }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    public static void Write(GameData data,string output)
    {
        var index = new {
            Maps = data.MapManager.Maps.OrderBy(m=>m.Index).ToDictionary(m=>m.Index,m=>new {
                Name = m.IsWorldMap || m.Index<256 ? "" : Clean(m.Texts?.FirstOrDefault()),
                Texts = Lines(m.Texts),
                GotoPoints = m.GotoPoints.Select(p=>new { p.X,p.Y,Direction=p.Direction.ToString(),Name=Clean(p.Name) }).ToArray()
            }),
            Npcs = data.CharacterManager.NPCs.ToDictionary(n=>n.Index,n=>new { Name=Clean(n.Name),Texts=Lines(n.Texts) }),
            Party = data.CharacterManager.InitialPartyMembers.ToDictionary(n=>n.Index,n=>new { Name=Clean(n.Name),Texts=Lines(n.Texts) }),
            Items = data.ItemManager.Items.ToDictionary(i=>i.Index,i=>new { Name=Clean(i.Name),ReadText=ReadItemText(data,i) }),
            Places = data.Places.Entries.Select((p,i)=>(p,i)).ToDictionary(x=>x.i+1,x=>Clean(x.p.Name)),
            Dictionary = data.Dictionary.Entries.Select((word,index)=>new { index,word=Clean(word) }).ToArray(),
            Spells = Enumerable.Range(1,120).Concat(Enumerable.Range(181,21))
                .ToDictionary(i=>i,i=>Clean(data.DataNameProvider.GetSpellName((Spell)i))),
            Monsters = data.CharacterManager.Monsters.ToDictionary(m=>m.Index,m=>Clean(m.Name))
        };
        using (var file = File.Create(Path.Combine(output,"strings.json"))) JsonSerializer.Serialize(file,index);
        WriteEnding(data.OutroData,output);
    }

    static object Font(IReadOnlyDictionary<char,Glyph> glyphs,int width,int height,int space)
    {
        // The German release adds umlauts and ß to the ending's bitmap fonts.
        int count = Math.Max(96,glyphs.Keys.Max(c=>c-31));
        var advances = new int[count];
        advances[0] = space;
        var mask = new byte[count*width*height];
        foreach (var (letter,glyph) in glyphs)
        {
            int index=letter-32;
            if (index<0) continue;
            advances[index]=glyph.Advance;
            glyph.Graphic.Data.CopyTo(mask,index*width*height);
        }
        return new {Width=width,Height=height,Advances=advances,Mask=mask};
    }

    static void WriteEnding(IOutroData ending,string output)
    {
        var pictures=ending.GraphicInfos.Values.OrderBy(p=>p.GraphicIndex).Select(p=>new {
            p.Width,p.Height,Indices=ending.Graphics[(int)p.GraphicIndex].Data,
            Palette=ending.OutroPalettes[(int)p.PaletteIndex].Data
        });
        var variants=ending.OutroActions.OrderBy(p=>p.Key).Select(p=>p.Value.Select(a=>new[] {
            (int)a.Command,a.ImageOffset is uint image ? (int)ending.GraphicInfos[image].GraphicIndex : -1,
            a.TextIndex??-1,a.LargeText?1:0,a.TextDisplayX,a.ScrollAmount
        }));
        using var file=File.Create(Path.Combine(output,"epilogue.bin"));
        using var gzip=new GZipStream(file,CompressionLevel.Optimal);
        JsonSerializer.Serialize(gzip,new {
            Pictures=pictures,Texts=ending.Texts,
            Fonts=new[] {Font(ending.Glyphs,16,11,6),Font(ending.LargeGlyphs,32,22,10)},Variants=variants
        });
    }
}
