using System.Text.Json;
using Ambermoon.Data;
using Ambermoon.Data.Enumerations;
using Ambermoon.Data.Legacy;
using Ambermoon.Data.Legacy.Serialization;
using Tiles = Ambermoon.Data.Tileset.TileFlags;

if (args.Length != 2)
    throw new ArgumentException("Supply the extracted Original 1.22 English data and the destination assets/cellar directory.");
var data = new GameData(GameData.LoadPreference.ForceExtracted, null, stopAtFirstError: false);
data.Load(Path.GetFullPath(args[0]));
var output = Directory.CreateDirectory(args[1]).FullName;
var house = data.MapManager.GetMap(258);
var map = data.MapManager.GetMap(259);
var entrance = house.EventList.OfType<TeleportEvent>().Single(e => e.MapIndex == map.Index);
var exit = map.EventList.OfType<TeleportEvent>().Single(e => e.MapIndex == house.Index);
var riddle = map.EventList.OfType<RiddlemouthEvent>().Single();
if (riddle.Next is not ConditionEvent condition || condition.Next is not ChangeTileEvent opening ||
    opening.Next is not ActionEvent bit || bit.TypeOfAction != ActionEvent.ActionType.SetEventBit)
    throw new InvalidDataException("Unexpected riddle event chain.");
var mapId = (int)map.TilesetOrLabdataIndex;
var lab = data.MapManager.GetLabdataForMap(map);
var palette = ((GraphicProvider)data.GraphicInfoProvider).Palettes[(int)map.PaletteIndex];
if (map.Width != 19 || map.Height != 19 || map.PaletteIndex != 6 || !map.Texts[0].StartsWith("GRANDFATHER"))
    throw new InvalidDataException("Map 259 must be the English Original cellar.");

int width = map.Width;
var cells = new List<object>(width * map.Height);
var groups = new SortedSet<int>();
var usedWalls = new SortedSet<int>();
int stairs = -1, riddleWall = -1;
for (int y = 0; y < map.Height; y++)
for (int x = 0; x < width; x++)
{
    var block = map.Blocks[x, y];
    if (block.ObjectIndex != 0) groups.Add((int)block.ObjectIndex);
    if (block.WallIndex != 0) usedWalls.Add((int)block.WallIndex);
    if (block.MapEventId != 0)
    {
        var entry = map.EventList[(int)block.MapEventId - 1];
        if (entry == exit) stairs = x + width * y;
        if (entry == riddle) riddleWall = x + width * y;
    }
    cells.Add(new { wall = block.WallIndex, group = block.ObjectIndex, border = block.MapBorder, entry = block.MapEventId });
}
string WriteImage(string name, Graphic graphic, bool alpha)
{
    IndexedPng.Write(Path.Combine(output, name + ".png"), graphic.Width, graphic.Height,
        graphic.Data, palette, alpha, keepOpaqueZero: false);
    return name + ".png";
}
string FallbackColor(byte index) => "#" + Convert.ToHexString(palette.Data, index * 4, 3);
var walls = usedWalls.Select(id =>
{
    var w = lab.Walls[id - 1];
    bool alpha = w.Flags.HasFlag(Tiles.Transparency);
    return new { id, source = w.TextureIndex, texture = WriteImage($"wall_{id:D2}", lab.WallGraphics[id - 1], alpha),
        alpha, solid = w.Flags.HasFlag(Tiles.BlockAllMovement) || !w.Flags.HasFlag(Tiles.AllowMovementWalk),
        passageDoor = w.AutomapType == AutomapType.DoorOpen,
        overlayCount = w.Overlays?.Length ?? 0 };
}).ToList();
var textures = new Dictionary<int, object>();
var objects = groups.Select(id => new
{
    id,
    parts = lab.Objects[id - 1].SubObjects.Select(p =>
    {
        int infoId = lab.ObjectInfos.IndexOf(p.Object) + 1;
        var info = p.Object;
        if (!textures.ContainsKey(infoId))
            textures[infoId] = new { id = infoId, source = info.TextureIndex,
                texture = WriteImage($"object_{infoId:D2}", lab.ObjectGraphics[infoId - 1], true),
                frames = info.NumAnimationFrames, width = info.MappedTextureWidth, height = info.MappedTextureHeight,
                pixelHeight = info.TextureHeight, floor = info.Flags.HasFlag(Tiles.Floor), wave = info.Flags.HasFlag(Tiles.WaveAnimation),
                solid = info.Flags.HasFlag(Tiles.BlockAllMovement) || !info.Flags.HasFlag(Tiles.AllowMovementWalk) };
        return new { x = p.X, y = p.Y, z = p.Z, info = infoId };
    }).ToArray()
}).ToArray();
if (stairs < 0 || riddleWall < 0 || (opening.X - 1) + (opening.Y - 1) * width != riddleWall)
    throw new InvalidDataException("Missing map entrance or riddle wall.");
var fixture = new
{
    edition = "Original 1.22 English", map = map.Index, width, height = map.Height, palette = map.PaletteIndex,
    lab = mapId, wallHeight = lab.WallHeight,
    floor = lab.FloorGraphic == null ? "" : WriteImage("floor", lab.FloorGraphic, false),
    ceiling = lab.CeilingGraphic == null ? "" : WriteImage("ceiling", lab.CeilingGraphic, false),
    floorColor = FallbackColor(lab.FloorColorIndex), ceilingColor = FallbackColor(lab.CeilingColorIndex),
    entrance = new { x = entrance.X - 1, y = entrance.Y - 1, direction = (int)entrance.Direction },
    stairs, exit = new { map = exit.MapIndex, x = exit.X - 1, y = exit.Y - 1, direction = (int)exit.Direction },
    riddleWall, riddleText = map.Texts[(int)riddle.RiddleTextIndex], solutionText = map.Texts[(int)riddle.SolutionTextIndex],
    answerId = riddle.CorrectAnswerDictionaryIndex1, answer = data.Dictionary.Entries[(int)riddle.CorrectAnswerDictionaryIndex1],
    eventBit = bit.ObjectIndex, cells, walls, objects, textures = textures.Values,
};
File.WriteAllText(Path.Combine(output, "map.json"), JsonSerializer.Serialize(fixture));
Console.WriteLine($"Map {map.Index}: {width}x{map.Height}. Lab {mapId}, palette {map.PaletteIndex}, {walls.Count} walls and {textures.Count} object sheets. Stairs {stairs}, riddle {riddleWall}, answer {fixture.answer}.");
