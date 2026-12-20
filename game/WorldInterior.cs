using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

internal partial class WorldInterior : Node2D
{
    enum DrawKind : byte { FrontTile, TilesetActor, PeopleActor, LootPile, ParkedVehicle, Player }
    readonly struct DrawCmd(float depth,int order,DrawKind kind,int id=0,int frame=0,Vector2I cell=default,Rect2 dest=default,Rect2 src=default,Texture2D? tex=null)
    {
        public readonly float Depth=depth;
        public readonly int Order=order;
        public readonly DrawKind Kind=kind;
        public readonly int Id=id;
        public readonly int Frame=frame;
        public readonly Vector2I Cell=cell;
        public readonly Rect2 Dest=dest;
        public readonly Rect2 Src=src;
        public readonly Texture2D? Tex=tex;
    }
    static readonly Comparison<DrawCmd> CompareDraws=(a,b)=>{int d=a.Depth.CompareTo(b.Depth);return d!=0 ? d:a.Order.CompareTo(b.Order);};
    readonly List<DrawCmd> _draws=[];
    readonly WorldMap _map;
    readonly WorldPlace _place;
    readonly PartyRoster _party;
    readonly Quest _journey;
    readonly WorldTiles _tiles;
    readonly Dictionary<Vector2I,WorldMap> _chunks=[];
    readonly Dictionary<(Artwork,string),Texture2D> _textures=[];
    readonly Dictionary<int,WorldIcon> _icons;
    Texture2D _atlas=null!, _walker=null!;
    Texture2D? _people, _vehicles;
    Vector2 _feet;
    int _facing, _tick, _frame;
    bool _moving;
    internal bool Flying;
    internal EncounterPatrols? Patrols;
    (Vector2I Cell,Texture2D Icon)[] _piles=[];
    internal void SetLootMarkers(IEnumerable<EncounterLootSave> piles)
    {
        _piles=piles.Select(p=>(new Vector2I(p.X,p.Y),EncounterMarkers.Icon(p))).ToArray();
        QueueRedraw();
    }
    double _seconds;
    float _zoom = 1f;
    float _leftGutterPx;
    bool SmallPlayer => _place.Surface || (_map.MapFlags & 0x100) != 0;
    bool _redrawnSurface, _hdWalker;
    bool _hasScheduledActors;
    readonly bool _hasMonsters;
    bool _drawnOnce, _lastFlying, _wasWalkWindow;
    TravelMode _lastTravelMode;
    int _lastParkedHash, _lastTimeSlot, _lastPartyHash, _lastPatrolHash;
    double _lastElapsed;
    Vector2 _lastViewSize;
    readonly Vector2 _worldOrigin;
    readonly int _worldKind;
    internal float Zoom => _zoom;
    internal string WalkerResourcePath => _walker?.ResourcePath ?? "";
    internal string AtlasResourcePath => _atlas?.ResourcePath ?? "";
    internal int AtlasTilePixels => _atlas == null ? 0 : _atlas.GetWidth() / _tiles.Columns;
    internal void SetLeftGutter(float pixels)
    {
        float clamped = Math.Max(0f, pixels);
        if (Mathf.IsEqualApprox(_leftGutterPx, clamped)) return;
        _leftGutterPx = clamped;
        QueueRedraw();
    }
    internal void SetZoom(float value)
    {
        float next = Math.Clamp(value, 0.65f, 1.55f);
        if (Mathf.IsEqualApprox(_zoom, next)) return;
        _zoom = next;
        QueueRedraw();
    }
    internal WorldInterior(WorldMap map,WorldPlace place,Quest journey)
    {
        _map=map; _place=place; _party=journey.Party; _journey=journey;
        _tiles=WorldAtlas.Read<WorldTiles>($"tiles/{map.Tileset}-{map.Palette}.json");
        _icons=_tiles.Icons.ToDictionary(t=>t.Index);
        _chunks[Vector2I.Zero]=map;
        if (place.Surface)
        {
            var (first, dim) = place.World switch { "Lyramion" => (1, 16), "ForestMoon" => (300, 6), "Morag" => (513, 4), _ => (0, 0) };
            if (dim > 0)
            {
                int n = place.Id - first;
                _worldOrigin = new Vector2((n % dim) * map.Width, (n / dim) * map.Height);
            }
            _worldKind = place.World switch { "ForestMoon" => 1, "Morag" => 2, _ => 0 };
            for (int y=-1;y<=1;y++)
            for (int x=-1;x<=1;x++)
            {
                var offset=new Vector2I(x,y);
                if (offset!=Vector2I.Zero && WorldAtlas.Adjacent(place,offset) is {} next)
                    _chunks[offset]=journey.Events.Apply(WorldAtlas.Map(next));
            }
        }
        _hasScheduledActors=AnyScheduledActors();
        _hasMonsters=map.Characters.Any(a=>!a.Hidden && a.Type=="Monster");
    }

    bool AnyScheduledActors()
    {
        foreach (var chunk in _chunks.Values)
            foreach (var actor in chunk.Characters)
                if (!actor.Hidden && !actor.UseTileset && actor.Type is "NPC" or "PartyMember" && actor.Path is {Length:288})
                    return true;
        return false;
    }

    OverheadLighting _light=null!;
    public override void _Ready()
    {
        TextureFilter=TextureFilterEnum.Nearest;
        _light=new OverheadLighting(this);
        _light.ReadFixtures(_map);
    }
    internal void Light(JourneyLight state)
    {
        var (tile,offset)=Projection();
        _light.Update(state,_place.Environment,_feet,offset,tile,_party.Elapsed,
            _place.Surface && (_journey.Travel.Mode==TravelMode.Fly || Flying),
            _redrawnSurface,_worldOrigin,_worldKind);
    }
    internal void RefreshNeighbors(JourneyEvents events)
    {
        foreach (var offset in _chunks.Keys.Where(p=>p!=Vector2I.Zero).ToArray())
            _chunks[offset]=events.Apply(WorldAtlas.Map(_chunks[offset].Id));
        _hasScheduledActors=AnyScheduledActors();
        QueueRedraw();
    }
    static Texture2D? LoadOverworldHd(string fileName, bool allowFallbackToOriginal = true)
    {
        string basePath = "res://art/world/overworld/" + fileName;
        string editionPath = CampaignEdition.Path(basePath);
        if (ResourceLoader.Exists(editionPath)) return GD.Load<Texture2D>(editionPath);
        if (allowFallbackToOriginal && editionPath != basePath && ResourceLoader.Exists(basePath)) return GD.Load<Texture2D>(basePath);
        return null;
    }

    internal static bool AtlasGridMatches(Texture2D hd, WorldTiles tiles, Vector2I classicSize)
    {
        if (tiles.Columns <= 0 || classicSize.X <= 0 || classicSize.Y <= 0) return false;
        if (classicSize.X % tiles.Columns != 0) return false;
        int classicTilePx = classicSize.X / tiles.Columns;
        if (classicTilePx <= 0 || classicSize.Y % classicTilePx != 0) return false;
        int hdW = hd.GetWidth(), hdH = hd.GetHeight();
        if (hdW <= 0 || hdH <= 0 || hdW % tiles.Columns != 0) return false;
        int hdTilePx = hdW / tiles.Columns;
        return hdTilePx >= classicTilePx
            && (long)hdW * classicTilePx == (long)classicSize.X * hdTilePx
            && (long)hdH * classicTilePx == (long)classicSize.Y * hdTilePx;
    }

    internal static Texture2D? ResolveHdAtlas(WorldTiles tiles)
    {
        string stem = System.IO.Path.GetFileNameWithoutExtension(tiles.Atlas);
        string classicPath = "Original/" + tiles.Atlas;
        // Never fall back from an Advanced map to an Original _hd.png when Advanced supplies
        // its own base tileset PNG, because Advanced adds/reorders slots even at matching sizes.
        bool editionHasOwnBase = WorldAtlas.HasAdvancedEntry(classicPath);
        Texture2D? candidate = LoadOverworldHd(stem + "_hd.png", allowFallbackToOriginal: !editionHasOwnBase);
        if (candidate == null) return null;
        return AtlasGridMatches(candidate, tiles, WorldAtlas.PngSize(classicPath)) ? candidate : null;
    }

    public void SetArtwork(Artwork mode)
    {
        Texture2D Get(string path)
        {
            if (!_textures.TryGetValue((mode,path),out var tex))
                _textures[(mode,path)]=tex=WorldAtlas.Texture(mode+"/"+path,false);
            return tex;
        }
        _redrawnSurface = mode == Artwork.Redrawn && _place.Surface;
        Texture2D? hdAtlas = mode == Artwork.Redrawn ? ResolveHdAtlas(_tiles) : null;
        _atlas = hdAtlas ?? Get(_tiles.Atlas);

        bool smallPlayer = SmallPlayer;
        Texture2D? hdWalker = null;
        if (mode == Artwork.Redrawn)
        {
            if (smallPlayer)
            {
                hdWalker = LoadOverworldHd($"travel_walk_p{_map.Palette:00}_hd.png")
                    ?? LoadOverworldHd("travel_walk_p01_hd.png");
            }
            else if (ResourceLoader.Exists("res://art/house/redrawn_walker.png"))
            {
                // Use the consistent Modern 2D player sprite across ALL 2D interiors
                // (Burnville houses, Luminor's Torture Chamber, Gemstone, Morag, etc.) so the player
                // never reverts to the classic pixel-art walker on palettes without a custom sheet.
                hdWalker = GD.Load<Texture2D>("res://art/house/redrawn_walker.png");
            }
        }
        _hdWalker = hdWalker != null && smallPlayer;
        _walker = hdWalker ?? Get($"textures/sprites2d/{(smallPlayer ? "travel_walk":"player2d")}_p{_map.Palette:00}.png");

        if (CampaignTransport.Uses(_map.Id))
        {
            string classicVehiclesPath = CampaignEdition.Path($"res://art/transport/vehicles-{_map.Palette}.png");
            Texture2D classicVehicles = GD.Load<Texture2D>(classicVehiclesPath);
            Texture2D? hdVehicles = null;
            if (mode == Artwork.Redrawn)
            {
                bool editionHasOwnVehicles = CampaignEdition.Advanced && ResourceLoader.Exists(classicVehiclesPath);
                Texture2D? candidate = LoadOverworldHd($"vehicles-{_map.Palette}_hd.png", allowFallbackToOriginal: !editionHasOwnVehicles);
                if (candidate != null && (long)candidate.GetWidth() * classicVehicles.GetHeight() == (long)classicVehicles.GetWidth() * candidate.GetHeight())
                    hdVehicles = candidate;
            }
            _vehicles = hdVehicles ?? classicVehicles;
        }
        _people=_map.NpcGfxIndex>0 ? Get($"textures/sprites2d/npc2d_p{_map.Palette:00}.png"):null;
        QueueRedraw();
    }
    public (WorldMap? Map,Vector2I Local) Locate(Vector2I p)
    {
        var offset=new Vector2I(Mathf.FloorToInt((float)p.X/_map.Width),Mathf.FloorToInt((float)p.Y/_map.Height));
        return (_chunks.GetValueOrDefault(offset), p-offset*new Vector2I(_map.Width,_map.Height));
    }
    public bool CanStand(Vector2I p)
    {
        var (map,cell)=Locate(p);
        if (map==null || !map.Contains(cell)) return false;
        bool usesTransport=CampaignTransport.Uses(map.Id);
        if(usesTransport)
        {
            if (!_journey.Travel.CanMove(map,cell)) return false;
            if (_journey.Travel.IgnoresEvents) return true;
            if (_journey.Travel.BlocksPassage && WorldAtlas.ExitAt(map.Id,cell,_journey) is {} door && !CampaignTransport.Uses(door.MapId)) return false;
        }
        return (usesTransport || map.Walk[map.Index(cell)]!=0) &&
            !map.ActiveActors.Any(c=>c.Type!="Monster" && c.At(_party.TimeSlot)==cell && (c.Type!="PartyMember" || c.Popup || !_party.Contains(c.ActorId)));
    }
    // Original map transitions force the authored landing, even when a person
    // is standing there or an interior places the player on furniture.
    public bool CanArrive(Vector2I p)=>_map.Contains(p) && ((CampaignTransport.Uses(_map.Id) ? _journey.Travel.CanMove(_map,p) : _map.Walk[_map.Index(p)]!=0) ||
        _map.Landings.Any(l=>l.X==p.X+1 && l.Y==p.Y+1));
    public void Frame(Vector2 feet,int facing,bool moving,double delta)
    {
        _seconds+=delta;
        int tick=(int)(_seconds*60/Math.Max(1,_map.Ticks));
        int frame=moving ? (int)(_seconds/House.WalkSeconds)%3:1;
        int timeSlot=_party.TimeSlot;
        int partyHash=0;
        var members=_party.Members;
        for (int i=0;i<members.Count;i++) partyHash=HashCode.Combine(partyHash,members[i]);
        TravelMode travelMode=_journey.Travel.Mode;
        int parkedHash=0;
        if (_vehicles!=null)
        {
            var parked=_journey.Travel.Parked;
            for (int i=0;i<parked.Count;i++)
            {
                var craft=parked[i];
                parkedHash=HashCode.Combine(parkedHash,craft.Map,craft.X,craft.Y,craft.Type);
            }
        }
        int patrolHash=0;
        if (_hasMonsters && Patrols!=null)
        {
            foreach (var actor in _map.Characters)
                if (!actor.Hidden && actor.Type=="Monster")
                {
                    var cell=(Vector2I)Patrols.Position(actor).Floor();
                    patrolHash=HashCode.Combine(patrolHash,actor.Slot,cell.X,cell.Y);
                }
        }
        var view=GetViewportRect().Size;
        bool walkWindow=false;
        if (_hasScheduledActors)
        {
            double mod=_party.Elapsed%8;
            walkWindow=mod<1 || mod>7;
        }
        bool dirty=!_drawnOnce || feet!=_feet || facing!=_facing || moving!=_moving ||
            tick!=_tick || frame!=_frame || Flying!=_lastFlying || travelMode!=_lastTravelMode ||
            parkedHash!=_lastParkedHash || timeSlot!=_lastTimeSlot || partyHash!=_lastPartyHash ||
            patrolHash!=_lastPatrolHash || view!=_lastViewSize ||
            (walkWindow || _wasWalkWindow) && _party.Elapsed!=_lastElapsed;
        _feet=feet; _facing=facing; _moving=moving; _tick=tick; _frame=frame;
        if (!dirty) return;
        _drawnOnce=true;
        _lastFlying=Flying;
        _lastTravelMode=travelMode;
        _lastParkedHash=parkedHash;
        _lastTimeSlot=timeSlot;
        _lastPartyHash=partyHash;
        _lastPatrolHash=patrolHash;
        _lastViewSize=view;
        _wasWalkWindow=walkWindow;
        _lastElapsed=_party.Elapsed;
        QueueRedraw();
    }
    (float Tile,Vector2 Origin) Projection()
    {
        var view=GetViewportRect().Size;
        float tile=Math.Max(16,Mathf.Round(view.Y/12.5f*(_place.Surface ? _zoom : 1f)));
        var origin=((view*.5f-_feet*tile)/tile);
        if (!_place.Surface)
        {
            var extent=new Vector2(_map.Width,_map.Height);
            var visible=view/tile;
            float gutter=Math.Clamp(_leftGutterPx/tile,0f,Math.Max(0f,visible.X-2f));
            float playX=Math.Max(1f,visible.X-gutter);
            origin.X=extent.X<playX
                ? gutter+(playX-extent.X)*.5f
                : Mathf.Clamp(gutter+playX*.5f-_feet.X,visible.X-extent.X,gutter);
            origin.Y=extent.Y<visible.Y
                ? (visible.Y-extent.Y)*.5f
                : Mathf.Clamp(origin.Y,visible.Y-extent.Y,0);
        }
        return (tile,(origin*tile).Round());
    }
    internal Vector2 MapPoint(Vector2 point)
    {
        var (tile,offset)=Projection();
        return (point-offset)/tile;
    }
    public override void _Draw()
    {
        if (_atlas==null) return;
        var view=GetViewportRect().Size;
        var (tile,pixelOrigin)=Projection();
        var origin=pixelOrigin/tile;
        DrawRect(new Rect2(Vector2.Zero,view),WorldAtlas.Colour(_tiles.BgColor0,Colors.Black));
        DrawSetTransform((origin*tile).Round(),0,Vector2.One*tile);
        var first=(Vector2I)(-origin).Floor()-Vector2I.One;
        var end=(Vector2I)(view/tile-origin).Ceil()+Vector2I.One;
        void Tile(int id,Vector2I cell,int? characterFrame=null)
        {
            if (id<=0 || !_icons.TryGetValue(id,out var icon)) return;
            int n=Math.Max(1,icon.NumFrames),phase=n>1 && (icon.Flags&1)!=0 ? _tick%(2*n-2):_tick%n;
            int slot=icon.AtlasSlot+(characterFrame ?? (phase<n ? phase : 2*n-2-phase));
            int k=_atlas.GetWidth()/_tiles.Columns;
            DrawTextureRectRegion(_atlas,new Rect2(cell,Vector2.One),
                new Rect2(slot%_tiles.Columns*k,slot/_tiles.Columns*k,k,k));
        }
        for (int y=first.Y;y<end.Y;y++)
        for (int x=first.X;x<end.X;x++)
        {
            var p=new Vector2I(x,y);
            var (map,c)=Locate(p);
            if (map!=null) Tile(map.Back[map.Index(c)],p);
        }
        // Tiles, NPCs and traveller share the same baseline order, including
        // front-layer carpets and overhead arches with release flag offsets.
        _draws.Clear();
        for (int y=first.Y;y<end.Y;y++)
        for (int x=first.X;x<end.X;x++)
        {
            var p=new Vector2I(x,y);
            var (map,c)=Locate(p);
            if (map==null) continue;
            int id=map.Front[map.Index(c)];
            if (!_icons.TryGetValue(id,out var icon)) continue;
            float depth=y+1+((icon.Flags&64)!=0 ? 2.125f:(icon.Flags&4)!=0 ? -1:0);
            _draws.Add(new(depth,0,DrawKind.FrontTile,id:id,cell:p));
        }
        foreach (var (off,map) in _chunks)
        foreach (var actor in map.Characters)
        {
            if (actor.Hidden) continue;
            if (actor.Path is not {Length:288} && !map.Contains(new(actor.X-1,actor.Y-1))) continue;
            if (actor.Type=="PartyMember" && !actor.Popup && _party.Contains(actor.ActorId)) continue;
            Vector2I local=actor.Type=="Monster" && Patrols!=null && map.Id==_map.Id ?
                (Vector2I)Patrols.Position(actor).Floor():actor.At(_party.TimeSlot);
            if (!map.Contains(local)) continue;
            Vector2I p=local+off*new Vector2I(_map.Width,_map.Height);
            if (p.X<first.X || p.Y<first.Y || p.X>=end.X || p.Y>=end.Y+1) continue;
            var (feet,progress)=!actor.UseTileset && actor.Type is "NPC" or "PartyMember"
                ? ResidentGait.Scheduled(actor,map,_party.TimeSlot,_party.Elapsed,diagonal:true) : ((Vector2)local,0f);
            Vector2 drawAt=feet+(p-local);
            if (actor.UseTileset)
            {
                if (_icons.TryGetValue(actor.GraphicIndex,out var icon))
                    _draws.Add(new(drawAt.Y+1.04f,1,DrawKind.TilesetActor,id:actor.GraphicIndex,
                        frame:OverheadNpcArt.Phase(map.Id,actor.Slot,local,_tick,icon.NumFrames),cell:p));
            }
            else if (_people!=null && map.Pose[map.Index(local)]!=6)
            {
                // Only the player uses player2d sitting/sleeping cels; 2D residents
                // always render their own npc2d sprites even when scheduled onto chairs or beds.
                var dest=new Rect2(drawAt+Vector2.Up,new Vector2(1,2));
                var src=OverheadNpcArt.Region(map.NpcGfxIndex,actor.GraphicIndex,map.Id,actor.Slot,local,_tick,_people);
                _draws.Add(new(drawAt.Y+1.04f,1,DrawKind.PeopleActor,dest:dest,src:src));
            }
        }
        foreach(var (cell,icon) in _piles)
            _draws.Add(new(cell.Y+.65f,0,DrawKind.LootPile,dest:new Rect2((Vector2)cell+new Vector2(.27f,.34f),new Vector2(.46f,.46f)),tex:icon));
        if(_vehicles!=null)
        {
            int vw = _vehicles.GetWidth() / 5;
            var parked = _journey.Travel.Parked;
            foreach(var (offset,chunk) in _chunks)
            for(int i=0;i<parked.Count;i++)
            {
                var craft=parked[i];
                if(craft.Map!=chunk.Id) continue;
                var p=new Vector2I(craft.X,craft.Y)+offset*new Vector2I(_map.Width,_map.Height);
                int frame=CampaignTransport.ObjectFrame(craft.Type);
                if(frame<0 || p.X<first.X-1 || p.X>end.X || p.Y<first.Y-1 || p.Y>end.Y) continue;
                _draws.Add(new(p.Y+.96f,1,DrawKind.ParkedVehicle,
                    dest:new Rect2((Vector2)p-Vector2.One,Vector2.One*3),
                    src:new Rect2(frame*vw,_vehicles.GetHeight()-vw,vw,vw)));
            }
        }
        _draws.Add(new(_feet.Y+.5f+.0625f,2,DrawKind.Player));
        _draws.Sort(CompareDraws);
        bool smallPlayer=SmallPlayer;
        for (int i=0;i<_draws.Count;i++)
        {
            var item=_draws[i];
            switch (item.Kind)
            {
                case DrawKind.FrontTile:
                    Tile(item.Id,item.Cell);
                    break;
                case DrawKind.TilesetActor:
                    Tile(item.Id,item.Cell,item.Frame);
                    break;
                case DrawKind.PeopleActor:
                    DrawTextureRectRegion(_people!,item.Dest,item.Src);
                    break;
                case DrawKind.LootPile:
                    DrawTextureRect(item.Tex!,item.Dest,false);
                    break;
                case DrawKind.ParkedVehicle:
                    DrawTextureRectRegion(_vehicles!,item.Dest,item.Src);
                    break;
                case DrawKind.Player:
                {
                    var (m,cell)=Locate((Vector2I)_feet.Floor());
                    int pose=m==null ? 0:m.Pose[m.Index(cell)];
                    TravelMode mode=Flying ? TravelMode.Fly : _journey.Travel.Mode;
                    if (mode!=TravelMode.Walk && _vehicles!=null)
                    {
                        int vw = _vehicles.GetWidth() / 5;
                        DrawTextureRectRegion(_vehicles,new Rect2(_feet-Vector2.One*1.5f,Vector2.One*3),new Rect2(_facing*vw,(int)mode*vw,vw,vw));
                        break;
                    }
                    if (pose==6 && !_moving) break;
                    int slot=smallPlayer ? _facing : !_moving && pose is >=1 and <=5 ? 11+pose:_facing*3+_frame;
                    int frames=smallPlayer ? 4:17, fw=_walker.GetWidth()/frames;
                    if (_hdWalker)
                    {
                        // Draw crisp HD Thalion sprite at balanced ~1.25 tile height matching his saddled horse cleanly
                        DrawTextureRectRegion(_walker,new Rect2(_feet+new Vector2(-.625f,-.80f),new Vector2(1.25f,1.25f)),
                            new Rect2(slot*fw,0,fw,_walker.GetHeight()));
                    }
                    else
                    {
                        float h=smallPlayer ? 1:2;
                        DrawTextureRectRegion(_walker,new Rect2(_feet+new Vector2(-.5f,.5f-h),new Vector2(1,h)),
                            new Rect2(slot*fw,0,fw,_walker.GetHeight()));
                    }
                    break;
                }
            }
        }
        _draws.Clear();
    }
}
