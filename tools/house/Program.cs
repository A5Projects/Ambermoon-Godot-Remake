using System.Text.Json;
using Ambermoon.Data;
using Ambermoon.Data.Enumerations;
using Ambermoon.Data.Legacy;
using Ambermoon.Data.Legacy.Serialization;

if (args.Length != 2)
    throw new ArgumentException("HouseData <Original English extraction> <game/art/house>");
var raw = Path.GetFullPath(args[0]);
var output = Directory.CreateDirectory(args[1]).FullName;
var data = new GameData(GameData.LoadPreference.ForceExtracted, null, stopAtFirstError: false);
data.Load(raw);
var initial = new SavegameManager(raw).LoadInitial(data, new SavegameSerializer());
var map = data.MapManager.GetMap(258);
var cellar = data.MapManager.GetMap(259);
var tileset = data.MapManager.GetTilesetForMap(map);
var graphics = (IGraphicProvider)data.GraphicInfoProvider;
var palette = graphics.Palettes[(int)map.PaletteIndex];
var tiles = graphics.GetGraphics(GraphicType.Tileset1 + (int)tileset.Index - 1);
var npc = data.CharacterManager.GetNPC(1);
var grandpa = map.CharacterReferences.First(c => c?.Type == CharacterType.NPC && c.Index == npc.Index);
var mapCharacter = grandpa.Positions.First();
var player = data.CharacterManager.GetInitialPartyMember(1);
var used = new SortedSet<uint> { grandpa.GraphicIndex };
int cellCount = map.Width * map.Height;
var back = new int[cellCount];
var front = new int[cellCount];
var entry = new int[cellCount];
var walk = new int[cellCount];
var pose = new int[cellCount];
for (int y = 0; y < map.Height; ++y)
for (int x = 0; x < map.Width; ++x)
{
    var cell = map.Tiles[x,y];
    int i = x + y * map.Width;
    back[i] = (int)cell.BackTileIndex;
    front[i] = (int)cell.FrontTileIndex;
    entry[i] = (int)cell.MapEventId;
    walk[i] = cell.AllowMovement(tileset, TravelType.Walk) ? 1 : 0;
    pose[i] = (int)cell.Type;
    used.Add(cell.BackTileIndex);
    used.Add(cell.FrontTileIndex);
}
used.Remove(0);
var atlasFrames = new List<Graphic>();
var iconRows = new List<object>();
foreach (uint id in used)
{
    var t = tileset.Tiles[id - 1];
    int count = Math.Max(1, t.NumAnimationFrames);
    iconRows.Add(new { id, slot = atlasFrames.Count, count, source = t.GraphicIndex, flags = (uint)t.Flags });
    for (int frame = 0; frame < count; ++frame)
        atlasFrames.Add(tiles[(int)t.GraphicIndex - 1 + frame]);
}
void Sheet(string name, List<Graphic> frames, int columns, Graphic pal)
{
    int w = frames[0].Width, h = frames[0].Height;
    int width = w * columns, height = h * ((frames.Count + columns - 1) / columns);
    var bytes = new byte[width * height];
    for (int i = 0; i < frames.Count; ++i)
    for (int row = 0; row < h; ++row)
        Array.Copy(frames[i].Data, row * w, bytes, (i / columns * h + row) * width + (i % columns * w), w);
    IndexedPng.Write(Path.Combine(output, name + ".png"), width, height, bytes, pal,
        transparent: true, keepOpaqueZero: true);
}
Sheet("tiles", atlasFrames, 16, palette);
Sheet("walker", graphics.GetGraphics(GraphicType.Player).Take(17).ToList(), 17, palette);
var portraits = graphics.GetGraphics(GraphicType.Portrait);
var portraitPal = graphics.Palettes[graphics.PrimaryUIPaletteIndex];
Sheet("hero", [portraits[(int)player.PortraitIndex - 1]], 1, portraitPal);
Sheet("grandfather", [portraits[(int)npc.PortraitIndex - 1]], 1, portraitPal);

var down = map.EventList.OfType<TeleportEvent>().Single(e => e.MapIndex == cellar.Index);
var up = cellar.EventList.OfType<TeleportEvent>().Single(e => e.MapIndex == map.Index);
void Write(string name, object value) =>
    File.WriteAllText(Path.Combine(output, name + ".json"), JsonSerializer.Serialize(value));
Write("house", new {
    map = map.Index, width = map.Width, height = map.Height, tileset = tileset.Index,
    palette = map.PaletteIndex, ticksPerFrame = map.TicksPerAnimationFrame,
    clearColor = Convert.ToHexString(palette.Data.AsSpan(0, 3)),
    spawn = new[] { (int)initial.CurrentMapX - 1, (int)initial.CurrentMapY - 1, (int)initial.CharacterDirection },
    grandfather = new[] { mapCharacter.X - 1, mapCharacter.Y - 1, (int)grandpa.GraphicIndex },
    stairsEntry = map.EventList.IndexOf(down) + 1,
    returnPose = new[] { (int)up.X - 1, (int)up.Y - 1, (int)up.Direction },
    back, front, entry, walk, pose, icons = iconRows,
});
var events = npc.Events.Select((e, index) => new {
    index, type = e.Type.ToString(), next = e.Next == null ? (int?)null : npc.Events.IndexOf(e.Next),
    operands = e switch {
        ConversationEvent c => (object)new { interaction = c.Interaction.ToString(), value = c.Value },
        ConditionEvent c => new { condition = c.TypeOfCondition.ToString(), c.ObjectIndex, c.Value, c.Count,
            otherwise = c.ContinueIfFalseWithMapEventIndex == 65535 ? (uint?)null : c.ContinueIfFalseWithMapEventIndex },
        PrintTextEvent p => new { text = p.NPCTextIndex },
        ActionEvent a => new { action = a.TypeOfAction.ToString(), a.ObjectIndex, a.Value, a.Count },
        _ => null
    }
});
Write("dialogue", new { npc = npc.Index, portrait = npc.PortraitIndex, topics = data.Dictionary.Entries.Take(2),
    bedside = map.Texts[1], texts = npc.Texts, entries = npc.EventList.Select(e => npc.Events.IndexOf(e)), events });
Console.WriteLine($"Exported map {map.Index}, {used.Count} icons, {atlasFrames.Count} frames and NPC {npc.Index}.");
