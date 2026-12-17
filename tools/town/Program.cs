using System.Text.Json;
using Ambermoon.Data;
using Ambermoon.Data.Enumerations;
using Ambermoon.Data.Legacy;
using Ambermoon.Data.Legacy.Serialization;
using Tiles = Ambermoon.Data.Tileset.TileFlags;

if (args.Length != 2) throw new ArgumentException("TownExport <Original English extraction> <game/art/town/original>");
var raw = Path.GetFullPath(args[0]);
var output = Directory.CreateDirectory(args[1]).FullName;
var data = new GameData(GameData.LoadPreference.ForceExtracted, null, stopAtFirstError: false);
data.Load(raw);
var initial = new SavegameManager(raw).LoadInitial(data, new SavegameSerializer());
var map = data.MapManager.GetMap(263);
var lab = data.MapManager.GetLabdataForMap(map);
var palette = data.GraphicInfoProvider.Palettes[(int)map.PaletteIndex];
if (!map.Name.Contains("SPANNENBERG", StringComparison.OrdinalIgnoreCase) || map.TilesetOrLabdataIndex != 3 || map.PaletteIndex != 5)
    throw new InvalidDataException("Expected Spannenberg from the English release.");
string Png(string filename, Graphic graphic, bool alpha, bool maskSwapped = false, byte transparentIndex = 0)
{
    IndexedPng.Write(Path.Combine(output, filename), graphic.Width, graphic.Height, graphic.Data, palette, alpha, maskSwapped, transparentIndex);
    return filename;
}
string Color(byte index) => "#" + Convert.ToHexString(palette.Data, index * 4, 3);
var cells = new List<object>();
var usedWalls = new SortedSet<int>();
var groups = new SortedSet<int>();
int Classes(Tiles flags) => flags.HasFlag(Tiles.BlockAllMovement) ? 0 : (int)((uint)flags >> 8 & 0x7fff);
for (int y = 0; y < map.Height; y++)
for (int x = 0; x < map.Width; x++)
{
    var b = map.Blocks[x,y];
    if (b.WallIndex != 0) usedWalls.Add((int)b.WallIndex);
    if (b.ObjectIndex != 0) groups.Add((int)b.ObjectIndex);
    int residentPass = b.MapBorder ? 0 : 0x7fff;
    if (b.WallIndex > 0) residentPass &= Classes(lab.Walls[(int)b.WallIndex-1].Flags);
    if (b.ObjectIndex > 0)
        foreach (var p in lab.Objects[(int)b.ObjectIndex-1].SubObjects)
            if (p.Object.MappedTextureWidth >= 512 / 5) residentPass &= Classes(p.Object.Flags);
    if (b.MapEventId > 0 && initial.IsEventActive(map.Index, b.MapEventId-1)
        && map.EventList[(int)b.MapEventId-1].Type is EventType.Door or EventType.EnterPlace or EventType.Riddlemouth or EventType.Teleport)
        residentPass = 0;
    cells.Add(new { wall = b.WallIndex, group = b.ObjectIndex, border = b.MapBorder, entry = b.MapEventId, residentPass });
}
var people = map.CharacterReferences.Select((r, slot) => (r, slot)).Where(p => p.r != null).Select(p => {
    var r = p.r;
    groups.Add((int)r.GraphicIndex);
    bool popup = r.CharacterFlags.HasFlag(Map.CharacterReference.Flags.TextPopup);
    string name = r.Type switch {
        CharacterType.NPC when popup => "Townsperson",
        CharacterType.NPC => data.CharacterManager.GetNPC(r.Index).Name,
        CharacterType.PartyMember => data.CharacterManager.GetInitialPartyMember(r.Index).Name,
        CharacterType.Monster => string.Join(", ", data.CharacterManager.GetMonsterGroup(r.Index).Monsters
            .Cast<Monster?>().OfType<Monster>().Select(m => m.Name).Distinct()),
        _ => r.Type.ToString()
    };
    return new { slot = p.slot, index = r.Index, name, type = r.Type.ToString(), group = r.GraphicIndex,
        active = !initial.GetCharacterBit(map.Index, (uint)p.slot), flags = r.CharacterFlags.ToString(),
        collisionClass = r.CollisionClass,
        popupText = popup ? map.Texts[(int)r.Index] : null,
        path = r.Positions.Select(pos => new[] { pos.X - 1, pos.Y - 1 }) };
}).ToArray();
var walls = usedWalls.Select(id => {
    var w = lab.Walls[id-1];
    // The solid hedge's crown is painted against outdoor sky index 9. The
    // hedge arch already uses key 0. Index 0 on the solid hedge is real ink.
    bool skyKey = w.TextureIndex == 169;
    bool alpha = skyKey || w.Flags.HasFlag(Tiles.Transparency);
    return new { id, source = w.TextureIndex, texture = Png($"wall_{id:D2}.png",lab.WallGraphics[id-1],alpha,
            transparentIndex: skyKey ? lab.CeilingColorIndex : (byte)0),
        alpha, solid = w.Flags.HasFlag(Tiles.BlockAllMovement) || !w.Flags.HasFlag(Tiles.AllowMovementWalk),
        overlays = w.Overlays?.Select(o => new { source = o.TextureIndex, x = o.PositionX, y = o.PositionY,
            width = o.TextureWidth, height = o.TextureHeight, blend = o.Blend }), automap = w.AutomapType.ToString() };
}).ToArray();
var textures = new SortedDictionary<int,object>();
var objects = groups.Select(id => new { id, parts = lab.Objects[id-1].SubObjects.Select(p => {
    var info = p.Object;
    var key = lab.ObjectInfos.IndexOf(info) + 1;
    if (!textures.ContainsKey(key))
        textures[key] = new { id = key, source = info.TextureIndex,
            texture = Png($"object_{key:D2}.png",lab.ObjectGraphics[key-1],true),
            frames = info.NumAnimationFrames, width = info.MappedTextureWidth, height = info.MappedTextureHeight,
            pixelHeight = info.TextureHeight, floor = info.Flags.HasFlag(Tiles.Floor), wave = info.Flags.HasFlag(Tiles.WaveAnimation),
            still = info.Flags.HasFlag(Tiles.No3DAnimation), solid = info.Flags.HasFlag(Tiles.BlockAllMovement) || !info.Flags.HasFlag(Tiles.AllowMovementWalk) };
    return new { x = p.X, y = p.Y, z = p.Z, info = key };
}).ToArray() }).ToArray();
var entrance = data.MapManager.Maps.Where(m => m.IsWorldMap).SelectMany(m => m.Events.OfType<TeleportEvent>())
    .First(t => t.MapIndex == map.Index);
var horizon = data.GraphicInfoProvider.GetLabBackgroundGraphics()[(int)map.World];
var sky = Png("horizon.png", horizon, true, true);
var bands = data.LightEffectProvider.GetSkyParts(map,12,0).Select(s => new { y = s.Y, height = s.Height,
    color = $"#{s.Color:X6}" }).ToArray();
var fixture = new {
    edition = "Original 1.22 English", name = map.Name, map = map.Index, width = map.Width, height = map.Height,
    palette = map.PaletteIndex, lab = map.TilesetOrLabdataIndex, wallHeight = lab.WallHeight,
    floor = lab.FloorGraphic == null ? "" : Png("floor.png",lab.FloorGraphic,false),
    ceiling = "", floorColor = Color(lab.FloorColorIndex), ceilingColor = Color(lab.CeilingColorIndex),
    entrance = new { x = entrance.X-1, y = entrance.Y-1, direction = (int)entrance.Direction }, sky, skyBands = bands,
    landmarks = map.GotoPoints.Select(p => new { name = p.Name, x = p.X-1, y = p.Y-1, direction = (int)p.Direction }),
    cells, walls, objects, textures = textures.Values, people,
};
File.WriteAllText(Path.Combine(output,"map.json"), JsonSerializer.Serialize(fixture));
Console.WriteLine($"{map.Name} ({map.Index}) {map.Width}x{map.Height}. {walls.Length} walls, {textures.Count} sheets, {people.Length} character references. Entrance: {fixture.entrance}.");
