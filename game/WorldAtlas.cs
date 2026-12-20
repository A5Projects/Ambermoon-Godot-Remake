using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

// Packed Original 1.22 JSON is deserialized into these fields by System.Text.Json.
#pragma warning disable CS0649

internal sealed record WorldPlace(int Id, string Name, bool Is3D, string Environment, string World, int Song, bool Surface)
{
    internal string EnglishName { get; init; } = Name;
}
internal sealed record WorldExit(int MapId, Vector2I Cell, int Facing);

internal sealed class WorldMap
{
    public int Id, Width, Height, Labdata, Tileset, Palette, SkyBackground, NpcGfxIndex, Ticks;
    public JsonElement Flags;
    public int FlagsInt;
    internal int MapFlags=>Flags.ValueKind==JsonValueKind.Number ? Flags.GetInt32() : FlagsInt;
    public string Name = "";
    public int[] Back = [], Front = [], Kind = [], Element = [], Event = [], DisabledEntries = [];
    public byte[] Walk = [], Pose = [];
    public WorldActor[] Characters = [];
    public string[] Texts = [];
    public WorldEvent[] Events = [];
    public WorldEntry[] EventEntries = [];
    public WorldGoto[] GotoPoints = [], Landings = [];
    internal WorldMap Copy() => (WorldMap)MemberwiseClone();
    public bool Contains(Vector2I p) => p.X>=0 && p.Y>=0 && p.X<Width && p.Y<Height;
    public int Index(Vector2I p) => p.X + p.Y*Width;
    internal string GetText(int? index)=>index is int i && (uint)i<Texts.Length ? Texts[i] : GameText.T("This text-block doesn't exist!");
    public IEnumerable<WorldActor> ActiveActors => Characters.Where(c=>!c.Hidden &&
        (c.Path is {Length:288} || Contains(new(c.X-1,c.Y-1))));
}
internal sealed record WorldEntry(int Index, int EventIndex);
internal sealed record WorldGoto(int X,int Y,string Direction,string Name);
internal sealed class WorldActor
{
    public int Slot, X, Y, GraphicIndex, ActorId, CombatBg, EventIndex;
    public string Type = "", Movement = "";
    public bool Hidden, UseTileset, Popup;
    public int[][]? Path;
    public Vector2I At(int timeSlot)=>Path is {Length:288} && Path[timeSlot] is {Length:2} p ?
        new(p[0]-1,p[1]-1) : new(X-1,Y-1);
    internal WorldActor WithVisibility(bool hidden)
    {
        var actor=(WorldActor)MemberwiseClone();
        actor.Hidden=hidden;
        return actor;
    }
}
internal sealed class WorldEvent
{
    public string Type = "", Direction = "", PlaceType = "", ConditionType = "", ActionType = "";
    public string Transition="", Ailment="", RewardType="", Operation="";
    public string? NewTravelType, TravelType;
    // The disk readers export symbolic trap targets and numeric reward targets.
    public JsonElement Target;
    public int Index, MonsterGroupIndex, Chance, BaseDamage, RewardTypeValue, DisallowedAilments, AffectedBuff, Duration;
    public bool Random, Add, TriggerIfBlind;
    public int? UnlockFailedEventIndex;
    public int FrontTileIndex, PopupTrigger, Flags, MusicIndex, FindChanceReduction;
    public int Milliseconds, Shakes;
    public int RiddleTextIndex, SolutionTextIndex, AnswerDictIndex1, AnswerDictIndex2;
    public int PlaceIndex,OpeningHour,ClosingHour;
    public int? ClosedTextIndex;
    public int? Next, FalseEventIndex, NoEventIndex, TextIndex, EventImageIndex;
    public int MapId, X, Y, MerchantDataIndex, RealChestIndex, DoorIndex, ObjectIndex, Value, Count, KeyIndex, LockpickingChanceReduction, ChestIndex;
}
internal sealed class WorldLab
{
    public int WallHeight, DefaultCombatBg;
    public string? FloorTexture, CeilingTexture;
    public string FloorColor = "", CeilingColor = "";
    public WorldWall[] Walls = [];
    public WorldGroup[] Objects = [];
    public WorldDrawing[] ObjectDescriptions = [];
}
internal sealed record WorldWall(int Index,int TextureIndex,string? Texture,bool Transparent,int AllowedCollisionClasses,string AutomapType,bool BlockSight=false,int ColorIndex=0);
internal sealed record WorldGroup(int Index,WorldPart[] Parts);
internal sealed record WorldPart(int X,int Y,int Z,int Description);
internal sealed record WorldDrawing(int Index,string? Texture,int FrameCount,int FrameWidth,int FrameHeight,
    int DisplayWidth,int DisplayHeight,bool IsFloorObject,bool WaveAnimation,int AllowedCollisionClasses);
internal sealed record WorldTiles(string Atlas,int Columns,WorldIcon[] Icons,string BgColor0);
internal sealed record WorldIcon(int Index,int AtlasSlot,int NumFrames,uint Flags,int ColorIndex=0);

// Keep map/entity and event data independent of the scene tree. The player can
// inspect the same original entrances in the bespoke house, cellar and town.
internal static class WorldAtlas
{
    private static readonly JsonSerializerOptions Json = new(){PropertyNameCaseInsensitive=true,IncludeFields=true};
    private static Lazy<ZipReader> Original = NewReader("res://art/world/world.bin"), Advanced = NewReader("res://art/advanced/world/world.bin");
    private static Lazy<ZipReader> NewReader(string path) => new(() => {
        var archive = new ZipReader();
        if (archive.Open(path)!=Error.Ok)
            throw new InvalidOperationException($"Could not open {path}");
        return archive;
    });
    private sealed record MapText(string Name,string[] Texts,WorldGoto[] GotoPoints);
    private static readonly Lazy<Dictionary<int,MapText>> GermanTexts = new(()=>JsonSerializer.Deserialize<Dictionary<int,MapText>>(
        FileAccess.GetFileAsString(CampaignEdition.GermanArt+"world/map-texts.json"),Json)!);
    private static readonly EditionResource<(WorldPlace[] List, Dictionary<int, WorldPlace> ById)> Places = new(() =>
    {
        var records=JsonSerializer.Deserialize<WorldPlace[]>(
            FileAccess.GetFileAsString(CampaignEdition.Path("res://art/world/places.json")),Json)!;
        if (CampaignEdition.German)
            for(int i=0;i<records.Length;i++)
            {
                string english=records[i].Name;
                string localized=GermanTexts.Value.TryGetValue(records[i].Id,out var gt) && gt.Name is {Length:>0} name
                    ? name : GameText.T(english);
                if (localized!=english) records[i]=records[i] with {Name=localized,EnglishName=english};
            }
        return (records, records.ToDictionary(m=>m.Id));
    });
    internal static IReadOnlyList<WorldPlace> Maps => Places.Value.List;
    internal static WorldPlace? Find(int id) => Places.Value.ById.GetValueOrDefault(id);
    private static byte[] Bytes(string path) => CampaignEdition.Advanced && Advanced.Value.FileExists(path)
        ? Advanced.Value.ReadFile(path) : Original.Value.ReadFile(path);
    internal static bool HasAdvancedEntry(string path) => CampaignEdition.Advanced && Advanced.Value.FileExists(path);
    private static readonly Dictionary<(bool,string),Vector2I> PngSizes = new();
    internal static Vector2I PngSize(string path)
    {
        var key=(CampaignEdition.Advanced,path);
        if (PngSizes.TryGetValue(key,out var size)) return size;
        byte[] bytes=Bytes(path);
        if (bytes.Length<24 || bytes[0]!=0x89 || bytes[1]!=0x50 || bytes[2]!=0x4E || bytes[3]!=0x47)
            return Vector2I.Zero;
        int w=(bytes[16]<<24)|(bytes[17]<<16)|(bytes[18]<<8)|bytes[19];
        int h=(bytes[20]<<24)|(bytes[21]<<16)|(bytes[22]<<8)|bytes[23];
        return PngSizes[key]=new Vector2I(w,h);
    }
    internal static T Read<T>(string path) => JsonSerializer.Deserialize<T>(Bytes(path),Json)!;
    private static readonly Dictionary<(bool,bool,int),WorldMap> MapCache = new();
    private static readonly Queue<(bool,bool,int)> MapOrder = new();
    internal static WorldMap Map(int id)
    {
        var key=(CampaignEdition.Advanced,CampaignEdition.German,id);
        if (MapCache.TryGetValue(key,out var map)) return map;
        map = Read<WorldMap>($"maps/{id}.json");
        if (CampaignEdition.German)
        {
            var local=GermanTexts.Value[id];
            if (local.Name.Length>0) map.Name=local.Name;
            else if (map.Name.Length>0) map.Name=GameText.T(map.Name);
            map.Texts=local.Texts;
            map.GotoPoints=local.GotoPoints;
        }
        if (MapOrder.Count>=16) MapCache.Remove(MapOrder.Dequeue());
        MapOrder.Enqueue(key);
        MapCache[key]=map;
        return map;
    }

    // Surface packets are reused on adjacent maps. Keep a bounded cache of decoded
    // GPU surfaces so crossing a world chunk never uploads the same tileset again.
    private static readonly Dictionary<(bool,string,bool),Texture2D> Decoded = new();
    private static readonly Queue<((bool,string,bool) Key,long Bytes)> Loaded = new();
    private static long _decodedBytes;
    internal static void Close()
    {
        foreach (var texture in Decoded.Values) texture.Dispose();
        Decoded.Clear();
        Loaded.Clear();
        PngSizes.Clear();
        _decodedBytes=0;
        foreach (var reader in new[]{Original,Advanced})
            if (reader.IsValueCreated) { reader.Value.Close(); reader.Value.Dispose(); }
        Original=NewReader("res://art/world/world.bin");
        Advanced=NewReader("res://art/advanced/world/world.bin");
    }
    internal static Texture2D Texture(string path,bool mips)
    {
        var key=(CampaignEdition.Advanced,path,mips);
        if (Decoded.TryGetValue(key,out var texture)) return texture;
        byte[] bytes = Bytes(path);
        using var img = new Image();
        if (bytes.Length==0 || img.LoadPngFromBuffer(bytes)!=Error.Ok)
            throw new InvalidOperationException($"Missing or invalid world texture {path}");
        if (mips) { img.FixAlphaEdges(); img.GenerateMipmaps(); }
        _decodedBytes+=img.GetDataSize();
        Loaded.Enqueue((key,img.GetDataSize()));
        texture=Decoded[key]=ImageTexture.CreateFromImage(img);
        while (_decodedBytes>96*1024*1024 && Loaded.Count>1)
        {
            var old=Loaded.Dequeue();
            Decoded.Remove(old.Key);
            _decodedBytes-=old.Bytes;
        }
        return texture;
    }

    internal static int Direction(string value) => value switch {"Up"=>0,"Right"=>1,"Down"=>2,"Left"=>3,_=>-1};
    internal static Vector2I Neighbor(int facing) => (((facing%4)+4)%4) switch
    {
        0=>Vector2I.Up, 1=>Vector2I.Right, 2=>Vector2I.Down, _=>Vector2I.Left
    };
    internal static int? Adjacent(WorldPlace place,Vector2I offset)
    {
        if (!place.Surface) return null;
        var (first,dim) = place.World switch {"Lyramion"=>(1,16),"ForestMoon"=>(300,6),"Morag"=>(513,4),_=>(0,0)};
        if (dim==0) return null;
        int n=place.Id-first;
        return first+Mathf.PosMod(n%dim+offset.X,dim)+dim*Mathf.PosMod(n/dim+offset.Y,dim);
    }
    internal static WorldEvent? EventAt(int id, Vector2I cell, JourneyEvents? state=null)
    {
        var map=Map(id);
        if (!map.Contains(cell)) return null;
        return Entry(map,map.Event[map.Index(cell)],state);
    }
    internal static WorldEvent? Entry(WorldMap map,int entry,JourneyEvents? state)
    {
        if (entry<1 || entry>map.EventEntries.Length) return null;
        bool disabled=Array.IndexOf(map.DisabledEntries,entry)>=0;
        if (state?.EventDisabled(map.Id,entry,disabled)??disabled) return null;
        int index=map.EventEntries[entry-1].EventIndex;
        return index>=0 && index<map.Events.Length ? map.Events[index] : null;
    }
    internal static WorldExit? ExitAt(int id,Vector2I cell,Quest quest,bool use=false) =>
        WorldPassages.Resolve(Map(id),EventAt(id,cell,quest.Events),cell,quest,use);
    internal static int? MerchantAt(int id,Vector2I cell) => EventAt(id,cell) is {Type:"EnterPlace",PlaceType:"Merchant" or "Library"} ev ? ev.MerchantDataIndex+1 : null;
    internal static int? ChestAt(int id,Vector2I cell,JourneyEvents? state=null) => EventAt(id,cell,state) is {Type:"Chest"} ev &&
        (ev.KeyIndex==0 && ev.LockpickingChanceReduction==0 || ChestUnlocked(ev.ChestIndex)) ? ev.RealChestIndex : null;
    private sealed record Initial(string ChestUnlockHex, string ExtChestUnlockHex);
    private static readonly EditionResource<(byte[] Base, byte[] Ext)> ChestBits = new(() =>
    {
        var init=Read<Initial>("initial.json");
        return (Convert.FromHexString(init.ChestUnlockHex), Convert.FromHexString(init.ExtChestUnlockHex));
    });
    internal static bool ChestUnlocked(int idx)
    {
        var (baseBytes, extBytes)=ChestBits.Value;
        var bytes=idx<256 ? baseBytes : extBytes;
        int bit=idx<256 ? idx : idx-256;
        return bit>=0 && bit/8<bytes.Length && (bytes[bit/8] & (1<<(bit%8)))!=0;
    }
    internal static Color Colour(string argb,Color fallback) => argb.Length==9
        ? Color.FromString("#"+argb[3..],fallback) : fallback;
}
