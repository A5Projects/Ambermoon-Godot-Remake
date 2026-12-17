using System.Text.Json;
using Ambermoon.Data;
using Ambermoon.Data.Enumerations;
using Ambermoon.Data.Legacy;
using Ambermoon.Data.Legacy.Serialization;

if (args.Length != 3) throw new ArgumentException("WorldExtract <raw language files> <Lab maps directory or export option> <output>");
string raw = Path.GetFullPath(args[0]), output = Directory.CreateDirectory(args[2]).FullName;
var data = new GameData(GameData.LoadPreference.ForceExtracted, null, stopAtFirstError:false);
data.Load(raw);
if (args[1]=="--title-art")
{
    var intro=data.IntroData;
    const IntroGraphic key=IntroGraphic.MainMenuBackground;
    var map=intro.Graphics[key];
    var palette=intro.IntroPalettes[IntroData.GraphicPalettes[key]];
    // The menu displays the top 200 rows of the 320 × 256 source image.
    IndexedPng.Write(Path.Combine(output,"lyramion.png"),map.Width,200,map.Data,palette,false,false);
    return;
}
if (args[1]=="--language-texts") { WorldLocalization.Write(data,output); return; }
if (args[1]=="--save-template")
{
    using var file=File.Create(Path.Combine(output,"original-save.bin"));
    using var archive=new System.IO.Compression.ZipArchive(file,System.IO.Compression.ZipArchiveMode.Create);
    foreach(string name in SavegameManager.SaveFileNames)
    {
        using var entry=archive.CreateEntry(name).Open();
        if (name.EndsWith(".sav",StringComparison.OrdinalIgnoreCase))
        {
            using var native=File.OpenRead(Path.Combine(raw,"Save.00",name));
            native.CopyTo(entry);
            continue;
        }
        // Save.00 may ship as AMPC. SavegameManager writes uncompressed AMBR when the player saves.
        var records=data.Files["Save.00/"+name].Files;
        int count=records.Keys.Max();
        byte[] directory=new byte[6+4*count];
        "AMBR"u8.CopyTo(directory);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(directory.AsSpan(4),checked((ushort)count));
        for(int i=1;i<=count;i++)
            if(records.TryGetValue(i,out var record))
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(directory.AsSpan(6+4*(i-1)),(uint)record.Size);
        entry.Write(directory);
        foreach(var record in records.OrderBy(pair=>pair.Key)) entry.Write(record.Value.ToArray());
    }
    using var points=archive.CreateEntry("goto.json").Open();
    JsonSerializer.Serialize(points,data.MapManager.Maps.SelectMany(map=>(map.GotoPoints??[]).Select(p=>
        new { Map=map.Index,p.X,p.Y,Bit=p.Index })).ToArray());
    return;
}
if (args[1]=="--overhead-residents") { OverheadResidents.Write(data,output); return; }
if (args[1]=="--map-colours")
{
    var provider=(IGraphicProvider)data.GraphicInfoProvider;
    // Each entry contains the sixteen colours used by the original Map View.
    var colours=new SortedDictionary<string,string[]>();
    foreach(var m in data.MapManager.Maps)
    {
        var kind=m.Type==MapType.Map3D ? "3d" : m.IsWorldMap ? "surface" : "2d";
        string key=$"{kind}-{m.PaletteIndex}";
        if(colours.ContainsKey(key)) continue;
        var palette=provider.Palettes[(int)m.PaletteIndex];
        colours[key]=Enumerable.Range(0,16).Select(index=>{
            int i=4*provider.PaletteIndexFromColorIndex(m,(byte)index);
            return Convert.ToHexString(palette.Data,i,3);
        }).ToArray();
    }
    File.WriteAllText(Path.Combine(output,"map-colours.json"),JsonSerializer.Serialize(colours));
    var compass=provider.GetGraphics(GraphicType.UIElements)[Enum.GetValues<UICustomGraphic>().Length+(int)UIGraphic.Compass];
    IndexedPng.Write(Path.Combine(output,"magical-compass.png"),compass.Width,compass.Height,compass.Data,
        provider.Palettes[provider.PrimaryUIPaletteIndex],true,false);
    return;
}
var initial = new SavegameManager(raw).LoadInitial(data,new SavegameSerializer());
if (args[1]=="--transport") { TransportExport.Write(data,initial,output); return; }
OverheadResidents.Write(data,output);
var banks = new HashSet<string>();
int mapCount = 0;
foreach (string file in Directory.EnumerateFiles(args[1],"map_*.json"))
{
    using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
    var reference = doc.RootElement;
    var map = data.MapManager.GetMap((uint)reference.GetProperty("id").GetInt32());
    bool flat = map.Type == MapType.Map2D;
    string first = flat ? "back" : "kind", second = flat ? "front" : "element";
    var a = reference.GetProperty(first).EnumerateArray().Select(e=>e.GetInt32()).ToArray();
    var b = reference.GetProperty(second).EnumerateArray().Select(e=>e.GetInt32()).ToArray();
    var ev = reference.GetProperty("event").EnumerateArray().Select(e=>e.GetInt32()).ToArray();
    var types = new byte[a.Length];
    var walk = new byte[a.Length];
    for (int y=0;y<map.Height;y++)
    for (int x=0;x<map.Width;x++)
    {
        int i=x+y*map.Width;
        if (flat)
        {
            var tile = map.Tiles[x,y];
            if (a[i]!=tile.BackTileIndex || b[i]!=tile.FrontTileIndex || ev[i]!=tile.MapEventId)
                throw new InvalidDataException($"Map {map.Index} cell {i} does not match release");
            walk[i] = (byte)(tile.AllowMovement(data.MapManager.GetTilesetForMap(map),TravelType.Walk,true,map.Flags.HasFlag(MapFlags.WorldSurface)) ? 1:0);
            types[i] = (byte)tile.Type;
        }
        else
        {
            var c = map.Blocks[x,y];
            int kind = c.WallIndex>0 ? 2 : c.ObjectIndex>0 ? 1 : c.MapBorder ? 3 : 0;
            if (a[i]!=kind || b[i]!=(c.WallIndex>0 ? c.WallIndex+100 : c.ObjectIndex) || ev[i]!=c.MapEventId)
                throw new InvalidDataException($"Map {map.Index} cell {i} does not match release");
        }
    }
    var actors = map.CharacterReferences.Select((r,slot)=>(r,slot)).Where(p=>p.r!=null).Select(p => new {
        slot = p.slot+1, tileset = p.r.CharacterFlags.HasFlag(Map.CharacterReference.Flags.UseTileset),
        popup = p.r.CharacterFlags.HasFlag(Map.CharacterReference.Flags.TextPopup), id = p.r.Index,
        hidden = initial.GetCharacterBit(map.Index,(uint)p.slot),
        x = p.r.Positions[0].X, y=p.r.Positions[0].Y
    });
    var timing = map.Events.Select((e,index)=>(e,index)).Where(p=>p.e is DelayEvent or ShakeEvent)
        .ToDictionary(p=>p.index,p=>new {
            milliseconds = (p.e as DelayEvent)?.Milliseconds,
            shakes = (p.e as ShakeEvent)?.Shakes
        });
    File.WriteAllText(Path.Combine(output,$"map-{map.Index}.json"),JsonSerializer.Serialize(new {
        actors, timing, walk = flat ? walk : null, pose = flat ? types : null, ticks = map.TicksPerAnimationFrame,
        sky = !flat && map.Flags.HasFlag(MapFlags.Sky) ? data.LightEffectProvider.GetSkyParts(map,12,0)
            .Select(s=>new { y=s.Y, height=s.Height, color=$"#{s.Color:X6}" }).ToArray() : null
    }));
    if (!flat)
    {
        string bank = $"{map.TilesetOrLabdataIndex}-{map.PaletteIndex}";
        if (banks.Add(bank))
        {
            var lab = data.MapManager.GetLabdataForMap(map);
            var pal = data.GraphicInfoProvider.Palettes[(int)map.PaletteIndex];
            if (lab.CeilingGraphic is {} g)
                IndexedPng.Write(Path.Combine(output,$"ceiling-{bank}.png"),g.Width,g.Height,g.Data,pal,false,false);
        }
    }
    mapCount++;
}
Console.WriteLine($"Verified {mapCount} complete map grids against production reader. Exported walking, pose and actor flags and {banks.Count} bank references.");

var travel = ((IGraphicProvider)data.GraphicInfoProvider).GetGraphics(GraphicType.TravelGfx);
foreach (var type in new[]{TravelType.Swim, TravelType.Fly})
foreach (int p in new[]{1,2,3})
{
    const int size=48;
    var bytes=new byte[size*size*4];
    for (int d=0;d<4;d++)
    {
        var g=travel[(int)type*4+d];
        var info=data.GetTravelGraphicInfo(type,(Ambermoon.CharacterDirection)d);
        for (int y=0;y<g.Height;y++)
        for (int x=0;x<g.Width;x++)
        {
            long col=info.OffsetX+x,row=info.OffsetY+y;
            if (col<size && row<size) bytes[row*size*4+d*size+col]=g.Data[y*g.Width+x];
        }
    }
    IndexedPng.Write(Path.Combine(output,$"travel-{type.ToString().ToLowerInvariant()}-{p}.png"),
        size*4,size,bytes,data.GraphicInfoProvider.Palettes[p],true,true);
}
