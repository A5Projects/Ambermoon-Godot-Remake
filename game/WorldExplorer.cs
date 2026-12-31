using System;
using System.Linq;
using Godot;

public partial class WorldExplorer : Node
{
    WorldMap? _map;
    WorldPlace? _place;
    WorldLabyrinth? _street;
    WorldInterior? _room;
    Artwork _art2D=Artwork.Redrawn, _art3D=Artwork.Redrawn, _artScenery=Artwork.Redrawn;
    float _leftGutterPx;
    FirstPersonView _viewSettings;
    Vector2 _start, _end;
    float _fraction=1;
    bool _travelling;
    internal bool NoClip { get; set; }
    internal bool Flying { get; set; }
    internal Quest Journey { private get; set; } = null!;
    internal int MapId=>_map?.Id ?? 0;
    internal string PlaceName=>_place?.Name ?? "";
    internal void Light(JourneyLight state)
    {
        _street?.Light(state,Journey.Party.Elapsed);
        _room?.Light(state);
    }
    internal bool Is3D=>_place?.Is3D ?? false;
    internal bool IsSurface=>_place?.Surface ?? false;
    internal Vector2 MapPoint(Vector2 viewPoint)=>_room!.MapPoint(viewPoint);
    internal float Pitch {get; private set;}
    internal float Heading {get; private set;}
    internal Vector2 Feet {get; private set;}
    internal Vector2 CheckpointFeet => _street!=null || _fraction==1 ? Feet : _start;
    internal bool CanSaveHere => _street==null || _street.CanStand(Feet) && !Journey.Locks.Blocks(_map!, (Vector2I)Feet.Floor(), Journey.Events);
    internal int Facing=>Mathf.PosMod(Mathf.RoundToInt(Heading/(Mathf.Pi/2)),4);
    internal event Func<int,Vector2I,int,bool>? TravelRequested;
    internal event Func<int,Vector2I,bool>? Stepped;
    internal event Func<bool,bool>? ArrivedOnSurface;
    internal event Action<string>? Message;
    internal event Action<int>? MerchantRequested, ChestRequested, NPCRequested;
    static Vector2 Center(Vector2I cell)=>(Vector2)cell+Vector2.One*.5f;

    internal bool Open(int id, Vector2I? cell=null, int facing=0, Vector2? exactFeet=null, bool restoring=false)
    {
        var place=WorldAtlas.Find(id);
        if (place==null || facing is < -1 or > 3) return false;
        var map=Journey.Events.Apply(WorldAtlas.Map(id));
        if (exactFeet is {} f)
        {
            if (!f.IsFinite() || cell.HasValue && cell.Value!=(Vector2I)f.Floor()) return false;
            cell=(Vector2I)f.Floor();
        }
        if (cell.HasValue && !map.Contains(cell.Value)) return false;
        Vector2 LandingPose(WorldLabyrinth? scene,Vector2 feet)
        {
            if (scene==null) return feet;
            if (restoring && !NoClip && !Journey.Locks.Blocks(map,(Vector2I)feet.Floor(),Journey.Events))
                feet=Checkpoint.ResolveFeet(feet,p=>scene.CanStand(scene.FitDoorPose(p)));
            return scene.FitDoorPose(feet);
        }
        if (id==MapId && ReferenceEquals(map,_map) && cell.HasValue)
            return RestorePose(LandingPose(_street,exactFeet ?? Center(cell.Value)),(facing<0 ? Facing:facing)*Mathf.Pi/2);
        WorldInterior? room=place.Is3D ? null:new WorldInterior(map,place,Journey);
        WorldLabyrinth? street=place.Is3D ? new WorldLabyrinth(map,place,Journey.Party,c=>Journey.Locks.Blocks(map,c,Journey.Events)):null;
        Node candidate=(Node?)room ?? street!;
        AddChild(candidate); // Register geometry to validate precise billboard footprints before committing travel.
        bool ignore=place.Is3D ? NoClip : place.Surface && Flying;
        bool Clear(Vector2I p)=>map.Contains(p) && (ignore || !Journey.Locks.Blocks(map,p,Journey.Events) &&
            (room?.CanStand(p) ?? street!.CanStand(Center(p))));
        Vector2I? landing=cell;
        int direction=facing<0 ? Facing:facing;
        if (landing==null)
        {
            foreach (var original in map.Landings.Concat(map.GotoPoints))
            {
                var test=new Vector2I(original.X-1,original.Y-1);
                if (!Clear(test)) continue;
                // Some arrivals deliberately seal the party in a teleporter booth.
                // Atlas visits should show a navigable aisle. Exact event arrivals
                // still use the authored position and facing above.
                int facingFromSource=WorldAtlas.Direction(original.Direction);
                int best=-1,bestScore=0;
                for (int d=0;d<4;d++)
                {
                    var step=WorldAtlas.Neighbor(d);
                    int steps=0;
                    while (steps<6 && Clear(test+step*(steps+1)) &&
                           (!place.Is3D || map.Kind[map.Index(test+step*(steps+1))]!=2)) steps++;
                    int score=steps==0 ? 0 : steps+(d==facingFromSource ? 3:0);
                    if (score>bestScore) {bestScore=score;best=d;}
                }
                if (best<0) continue;
                landing=test;
                direction=best;
                break;
            }
            if (landing==null)
            {
                var center=new Vector2I(map.Width/2,map.Height/2);
                landing=Enumerable.Range(0,map.Width*map.Height).Select(i=>new Vector2I(i%map.Width,i/map.Width))
                    .OrderBy(p=>p.DistanceSquaredTo(center)).Where(p=>Clear(p) && (place.Is3D ? map.Kind[map.Index(p)]!=2 : true))
                    .Cast<Vector2I?>().FirstOrDefault();
                if (landing is {} p)
                    for (int d=0;d<4;d++) if (Clear(p+WorldAtlas.Neighbor(d))) {direction=d;break;}
            }
        }
        Vector2 position=LandingPose(street,exactFeet ?? Center(landing.GetValueOrDefault()));
        if (landing==null || !(ignore || !Journey.Locks.Blocks(map,landing.Value,Journey.Events) &&
            (room?.CanArrive(landing.Value) ?? street!.CanStand(position))))
        {
            candidate.Free();
            _street?.MakeCurrent();
            return false;
        }
        _street?.Free(); _room?.Free();
        _room=room; _street=street; _place=place; _map=map;
        _room?.SetZoom(_surfaceZoom);
        _room?.SetLeftGutter(_leftGutterPx);
        _street?.SetViewSettings(_viewSettings);
        RefreshLootMarkers();
        SetArtwork(_art2D, _art3D, _artScenery);
        return RestorePose(position,Math.Max(0,direction)*Mathf.Pi/2);
    }

    internal bool CanRestorePose(Vector2 feet,float heading,float pitch=0) =>
        _map!=null && feet.IsFinite() && float.IsFinite(heading) && float.IsFinite(pitch) &&
        _map.Contains((Vector2I)feet.Floor()) && (_street!=null ? CanStep3D(_street.FitDoorPose(feet))
            : _place!.Surface && Flying || _room!.CanArrive((Vector2I)feet.Floor()) &&
                !Journey.Locks.Blocks(_map,(Vector2I)feet.Floor(),Journey.Events));
    internal bool RestorePose(Vector2 feet,float heading,float pitch=0)
    {
        if (_street!=null) feet=_street.FitDoorPose(feet);
        if (!CanRestorePose(feet,heading,pitch)) return false;
        _start=_end=Feet=feet;
        _fraction=1; Heading=Mathf.Wrap(heading,-Mathf.Pi,Mathf.Pi);
        Pitch=_viewSettings.ClampPitch(pitch);
        _street?.Camera(Feet,Heading,Pitch);
        _room?.Frame(Feet,Facing,false,0);
        if(CampaignTransport.Uses(MapId) && !Flying) Journey.Travel.Arrive(_map!,(Vector2I)feet.Floor());
        return true;
    }
    internal void SetArtwork(Artwork mode) => SetArtwork(mode, mode, mode);
    internal void SetArtwork(Artwork mode2D, Artwork mode3D, Artwork? modeScenery = null)
    {
        _art2D=mode2D;
        _art3D=mode3D;
        _artScenery=modeScenery ?? mode3D;
        _street?.SetArtwork(_art3D, _artScenery);
        _room?.SetArtwork(_art2D);
    }
    internal void SetScenery(Artwork modeScenery)
    {
        _artScenery=modeScenery;
        _street?.SetArtwork(_art3D, _artScenery);
    }
    internal void SetLeftGutter(float pixels)
    {
        _leftGutterPx=pixels;
        _room?.SetLeftGutter(pixels);
    }
    internal void Look(float yaw,float pitch)
    {
        if (_street==null) return;
        Heading=Mathf.Wrap(Heading+yaw,-Mathf.Pi,Mathf.Pi);
        Pitch=_viewSettings.ClampPitch(Pitch+pitch);
        _street.Camera(Feet,Heading,Pitch);
    }
    internal void SetViewSettings(FirstPersonView settings)
    {
        _viewSettings=settings;
        Pitch=settings.ClampPitch(Pitch);
        _street?.SetViewSettings(settings);
        _street?.Camera(Feet,Heading,Pitch);
    }
    internal void Step(Vector2 walk,float turn,double delta)
    {
        if (_map==null || _travelling) return;
        float seconds=(float)Math.Clamp(delta,0,.25);
        if (_street!=null)
        {
            float arc=turn*FirstPersonWalk.TurnSpeed*seconds;
            float travelHeading=FirstPersonWalk.TravelHeading(Heading,arc);
            Heading=Mathf.Wrap(Heading+arc,-Mathf.Pi,Mathf.Pi);
            var before=(Vector2I)Feet.Floor();
            Feet=FirstPersonWalk.Sweep(Feet,travelHeading,walk,FirstPersonWalk.CurrentWalkSpeed*seconds,CanStep3D);
            _street.Camera(Feet,Heading,Pitch);
            _street.Animate(seconds);
            var now=(Vector2I)Feet.Floor();
            if (before!=now)
            {
                if (Stepped?.Invoke(MapId,now)==true) return;
                if (WorldAtlas.ExitAt(MapId,now,Journey) is {} passage) { Travel(passage); return; }
            }
            return;
        }
        var dir=new Vector2I(Math.Sign(walk.X),-Math.Sign(walk.Y));
        float remaining=seconds;
        while (remaining>.000001f)
        {
            if (_fraction==1)
            {
                if (dir==Vector2I.Zero) break;
                var cell=(Vector2I)Feet.Floor();
                var step=dir;
                if (!CanStep2D(cell+step) && dir.X!=0 && dir.Y!=0)
                    step=CanStep2D(cell+new Vector2I(0,dir.Y)) ? new(0,dir.Y):new(dir.X,0);
                Heading=(step.Y<0 ? 0 : step.Y>0 ? 2 : step.X>0 ? 1:3)*Mathf.Pi/2;
                if (!CanStep2D(cell+step)) break;
                _start=Feet; _end=Center(cell+step); _fraction=0;
            }
            float duration=(float)(FirstPersonWalk.IsSprinting ? House.WalkSeconds*.70:House.WalkSeconds);
            if(_place!.Surface) duration*=SurfaceWalkScale;
            if(CampaignTransport.Uses(MapId)) duration*=Journey.Travel.WalkDurationScale;
            float elapsed=Math.Min(remaining,(1-_fraction)*duration);
            _fraction=Math.Min(1,_fraction+elapsed/duration);
            if (_fraction>.99999f) _fraction=1;
            remaining-=elapsed;
            Feet=_start.Lerp(_end,_fraction);
            if (_fraction==1)
            {
                var (map,cell)=_room!.Locate((Vector2I)Feet.Floor());
                if (map!=null && map.Id!=MapId) {Travel(new(map.Id,cell,Facing));return;}
                if(CampaignTransport.Uses(MapId) && !Flying)
                {
                    Journey.Travel.Arrive(_map,cell);
                    if(ArrivedOnSurface?.Invoke(true)==true) { _room.Frame(Feet,Facing,false,0);return; }
                }
                if(!Flying && !Journey.Travel.IgnoresEvents)
                {
                    if (Stepped?.Invoke(MapId,cell)==true) return;
                    if (WorldAtlas.ExitAt(MapId,cell,Journey) is {} passage) {Travel(passage);return;}
                }
            }
        }
        _room!.Flying=Flying;
        _room.Frame(Feet,Facing,_fraction<1,seconds);
    }
    bool CanStep3D(Vector2 feet)=>NoClip ? FirstPersonWalk.InsideMap(feet,_map!.Width,_map.Height) :
        _street!.CanStand(feet) && !Journey.Locks.Blocks(_map!, (Vector2I)feet.Floor(), Journey.Events);
    internal const float SurfaceWalkScale = 1.45f;
    float _surfaceZoom = 1f;
    internal float SurfaceZoom => _surfaceZoom;
    internal bool Zoom2D(float delta)
    {
        if (_room == null || _place?.Surface != true) return false;
        float next = Math.Clamp(_surfaceZoom + delta, 0.65f, 1.55f);
        if (Mathf.IsEqualApprox(_surfaceZoom, next)) return false;
        _surfaceZoom = next;
        _room.SetZoom(_surfaceZoom);
        return true;
    }
    internal bool CanStep2D(Vector2I p)=>_place!.Surface && Flying ? _room!.Locate(p).Map!=null :
        _room!.CanStand(p) && (!_map!.Contains(p) || !Journey.Locks.Blocks(_map,p,Journey.Events));
    bool CanUseTransport=>_room!=null && CampaignTransport.Uses(MapId) && _fraction==1 && !Flying;

    ParkedTransport? BoardingTarget(Vector2I? pointed)
    {
        var travel=Journey.Travel;
        if(travel.Mode!=TravelMode.Walk) return null;
        var here=(Vector2I)Feet.Floor();
        if(pointed is {} hit)
            return Math.Abs(hit.X-here.X)+Math.Abs(hit.Y-here.Y)<=1 ? At(hit) : null;
        return At(here+WorldAtlas.Neighbor(Facing))??At(here);

        ParkedTransport? At(Vector2I position)
        {
            var (map,cell)=_room!.Locate(position);
            if(map==null || !CampaignTransport.Uses(map.Id) ||
                travel.At(map.Id,cell.X,cell.Y) is not {} parked) return null;
            if(position!=here && (!_room.CanStand(position) || Journey.Locks.Blocks(map,cell,Journey.Events))) return null;
            // A sector crossing also has to accept the mounted party at its arrival tile.
            if(map.Id!=MapId && !travel.Allows(map,cell,Enum.Parse<TravelMode>(parked.Type)) &&
                !map.Landings.Any(l=>l.X==cell.X+1 && l.Y==cell.Y+1)) return null;
            return parked;
        }
    }

    internal string? TransportOption(Vector2I? pointed=null)
    {
        if(!CanUseTransport) return null;
        if(BoardingTarget(pointed) is {} parked)
            return parked.Type is "Horse" or "SandLizard" ? "Mount" : "Board";
        var here=(Vector2I)Feet.Floor();
        var travel=Journey.Travel;
        if(pointed.HasValue && pointed!=here || travel.Mode is TravelMode.Walk or TravelMode.Swim ||
            travel.DismountFailure(_map!,here)!=null) return null;
        return travel.Mode is TravelMode.Horse or TravelMode.SandLizard or TravelMode.Eagle or TravelMode.WitchBroom or TravelMode.Wasp
            ? "Dismount" : "Disembark";
    }

    internal bool CanToggleTransport=>CanUseTransport && (BoardingTarget(null)!=null ||
        Journey.Travel.DismountFailure(_map!,(Vector2I)Feet.Floor())==null);

    ParkedTransport? NearbyBoardingTarget()
    {
        if (BoardingTarget(null) is {} direct) return direct;
        var here = (Vector2I)Feet.Floor();
        for (int d = 0; d < 4; d++)
            if (BoardingTarget(here + WorldAtlas.Neighbor(d)) is {} adj)
                return adj;
        return null;
    }

    internal bool CanQuickToggleTransport =>
        _room != null && CampaignTransport.Uses(MapId) && !Flying &&
        (NearbyBoardingTarget() != null || Journey.Travel.DismountFailure(_map!, (Vector2I)Feet.Floor()) == null);

    internal string QuickToggleTransport()
    {
        if (_room == null || !CampaignTransport.Uses(MapId) || Flying) return "Transport is unavailable here.";
        if (_fraction < 1)
        {
            var endCell = (Vector2I)_end.Floor();
            var (endMap, localized) = _room.Locate(endCell);
            _fraction = 1;
            if (endMap != null && endMap.Id != MapId)
            {
                if (!Travel(new(endMap.Id, localized, Facing))) { Feet = _start; return "There is no landing here."; }
            }
            else Feet = _end;
        }
        if (BoardingTarget(null) != null) return ToggleTransport(null);
        var here = (Vector2I)Feet.Floor();
        for (int d = 0; d < 4; d++)
        {
            var p = here + WorldAtlas.Neighbor(d);
            if (BoardingTarget(p) != null) return ToggleTransport(p);
        }
        return ToggleTransport(null);
    }

    internal string ToggleTransport(Vector2I? pointed=null)
    {
        if(!CanUseTransport) return "Transport is unavailable here.";
        var cell=(Vector2I)Feet.Floor();
        var travel=Journey.Travel;
        if(BoardingTarget(pointed) is {} parked)
        {
            var landing=new Vector2I(parked.X,parked.Y);
            var previous=parked.Map==MapId ? null : travel.Capture();
            if(!travel.Board(parked)) return "There is no transport here.";
            if(previous!=null)
            {
                if(!Travel(new(parked.Map,landing,Facing)))
                {
                    travel.Restore(previous);
                    return "The landing is blocked.";
                }
            }
            else if(cell!=landing)
            {
                _start=_end=Feet=Center(landing);
                _room!.Frame(Feet,Facing,false,0);
                if(ArrivedOnSurface?.Invoke(true)!=true && Stepped?.Invoke(MapId,landing)!=true &&
                    WorldAtlas.ExitAt(MapId,landing,Journey) is {} exit) Travel(exit);
            }
            else _room!.QueueRedraw();
            return GameText.F($"Boarded {CampaignTransport.DisplayName(parked.Type)}.");
        }
        var old=travel.Mode;
        var text=travel.Dismount(_map!,cell);
        if(old!=travel.Mode)
        {
            _room!.QueueRedraw();
            if(ArrivedOnSurface?.Invoke(false)!=true) Stepped?.Invoke(MapId,cell);
        }
        return text;
    }
    internal void RefreshEvents()
    {
        if (_map==null) return;
        if (ReferenceEquals(Journey.Events.Apply(WorldAtlas.Map(MapId)),_map))
        {
            _room?.RefreshNeighbors(Journey.Events);
            _street?.Camera(Feet,Heading,Pitch);
            return;
        }
        var feet=Feet;
        float heading=Heading,pitch=Pitch;
        if (Open(MapId,(Vector2I)feet.Floor(),Facing,feet)) RestorePose(feet,heading,pitch);
    }
    bool Travel(WorldExit exit)
    {
        if (_travelling) return false;
        _travelling=true;
        try { return TravelRequested?.Invoke(exit.MapId,exit.Cell,exit.Facing<0 ? Facing : exit.Facing)==true; }
        finally { _travelling=false; }
    }
    internal sealed record Target(WorldExit? Exit=null,int? Npc=null,int? Merchant=null,int? Chest=null,string? Text=null,int PopupSlot=0);
    internal Target? InteractionTarget()
    {
        if (_map==null) return null;
        var cell=(Vector2I)Feet.Floor();
        foreach (var p in new[]{cell+WorldAtlas.Neighbor(Facing),cell})
        {
            if (!_map.Contains(p)) continue;
            var actor=_map.ActiveActors.FirstOrDefault(c=>c.At(Journey.Party.TimeSlot)==p &&
                (c.Type=="NPC" || c.Type=="PartyMember" && (c.Popup || !Journey.Party.Contains(c.ActorId))));
            if (actor!=null)
            {
                if (!actor.Popup) return new(Npc:actor.Type=="PartyMember" ? -actor.ActorId : actor.ActorId);
                return new(PopupSlot:actor.Slot,Text:_map.GetText(actor.ActorId));
            }
            if (WorldAtlas.ExitAt(MapId,p,Journey,use:true) is {} exit) return new(Exit:exit);
            if (WorldAtlas.MerchantAt(MapId,p) is int shop) return new(Merchant:shop);
            if (WorldAtlas.ChestAt(MapId,p,Journey.Events) is int chest) return new(Chest:chest);
            var ev=WorldAtlas.EventAt(MapId,p,Journey.Events);
            if (ev?.Type is "Chest" or "Door") return new(Text:"It is locked.");
        }
        return null;
    }
    internal void Interact(Target? target=null)
    {
        target??=InteractionTarget();
        if(target==null) return;
        if (target.Exit is {} exit) Travel(exit);
        else if (target.Npc is int npc) NPCRequested?.Invoke(npc);
        else if (target.Merchant is int shop) MerchantRequested?.Invoke(shop);
        else if (target.Chest is int chest) ChestRequested?.Invoke(chest);
        else if (target.Text is string text)
        {
            if (target.PopupSlot>0) Journey.ObservePopupActor(MapId,target.PopupSlot);
            Message?.Invoke(text);
        }
    }
}
