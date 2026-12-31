using Godot;
using System;
using System.Linq;
using static Interface;

public partial class Expedition
{
    internal bool InWorld { get; private set; }
    internal WorldExplorer? World => _world;
    WorldExplorer? _world;
    SubViewport? _worldView;
    TextureRect? _worldImage;
    bool _noClip;
    internal bool TownFromWorld { get; set; }

    private WorldExplorer LoadWorld()
    {
        if (_world != null) return _world;
        (_worldView,_worldImage) = WorldView(_down.Size,true);
        _worldView.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        _worldImage.Visible = false;
        _world = new WorldExplorer { Journey = Journal };
        _worldView.AddChild(_world);
        _world.SetViewSettings(_preferences.View);
        _world.SetArtwork(_artwork2D, _artwork3D, SceneryArtwork);
        var windowVisible = GetWindow().GetVisibleRect().Size;
        _world.SetLeftGutter(PartyOverlayMargin * _worldView.Size.X / Math.Max(1f, windowVisible.X));
        _world.NoClip = _noClip;
        _world.ArrivedOnSurface+=SurfaceArrival;
        _world.Stepped += (id,cell) => {
            ObserveExploration(id,cell);
            return TryStoryStep(id,cell);
        };
        _world.TravelRequested += (id,cell,facing) => {
            bool crossing = WorldAtlas.Find(MapId)?.Surface == true && WorldAtlas.Find(id)?.Surface == true;
            bool keepPointer = crossing && _followingPointer;
            Vector2 pointer = _walkPointer;
            if (!GoTo(id,cell,facing,walked:crossing))
            {
                Notify("The landing is blocked.");
                return false;
            }
            if(Page!="") return true;
            if (crossing)
            {
                _awaitNeutral=false;
                if (keepPointer)
                {
                    _followingPointer=true;
                    _walkPointer=pointer;
                }
                TryStoryStep(id,cell);
            }
            else TryStoryStep(id,(Vector2I)CurrentFeet.Floor());
            return true;
        };
        _world.Message += words => {
            ShowPage("map-text",LocationName,Journal.FormatText(words),null,"Continue",ClosePage);
        };
        _world.MerchantRequested += OpenTrader;
        _world.NPCRequested += TalkTo;
        _world.ChestRequested += OpenChest;
        return _world;
    }

    private Vector2 CurrentFeet => InWorld ? _world!.Feet : InTown ? Town!.Feet : Below ? Cellar.Feet :
        (Vector2)House.PlayerCell + new Vector2(.5f,.5f);
    private int CurrentFacing => AtHouse ? House.Facing : Mathf.PosMod(Mathf.RoundToInt(
        (InWorld ? _world!.Heading : InTown ? Town!.Heading : Cellar.Heading) / (Mathf.Pi/2)),4);

    internal bool GoTo(int id, Vector2I? cell=null, int facing=-1,bool walked=false,string? arrivalMode=null)
    {
        if (WorldAtlas.Find(id) == null) return false;
        if (facing < 0) facing = CurrentFacing;
        if (facing > 3) return false;
        var center = (Vector2)cell.GetValueOrDefault() + new Vector2(.5f,.5f);
        switch (id)
        {
            case 258:
                var room = cell ?? new Vector2I(1,14);
                if (!House.IsWalkable(room)) return false;
                House.RestorePose(room,facing);
                break;
            case 259:
                if (cell.HasValue) {
                    if (!Cellar.RestorePose(center,facing*Mathf.Pi/2,Journal.StoneOpened)) return false;
                } else Cellar.Enter();
                break;
            case 263:
                var town = LoadTown();
                if (!town.RestorePose(cell.HasValue ? center : new Vector2(15.5f,28.5f),facing*Mathf.Pi/2,0)) return false;
                break;
            default:
                if (!LoadWorld().Open(id,cell,facing)) return false;
                break;
        }
        if (Page.Length != 0) ClosePage();
        TownFromWorld = false;
        SwitchView(id == 259,id == 263,id is not (258 or 259 or 263));
        if(arrivalMode!=null && CampaignTransport.Uses(id))
        {
            Journal.Travel.SetMode(arrivalMode);
            Journal.Travel.Arrive(Journal.Events.Apply(WorldAtlas.Map(id)),(Vector2I)CurrentFeet.Floor());
        }
        Journal.ObserveVisit(id,(Vector2I)CurrentFeet.Floor());
        if(!walked) _swimMoveTicks=0;
        SurfaceArrival(walked);
        return true;
    }

    internal bool RestoreWorld(int id,WorldVisit visit,bool enter)
    {
        if (!float.IsFinite(visit.X) || !float.IsFinite(visit.Y) || !float.IsFinite(visit.Heading) ||
            !float.IsFinite(visit.Pitch) || WorldAtlas.Find(id)==null || id is 258 or 259 or 263) return false;
        var explorer = LoadWorld();
        int previousMap = explorer.MapId;
        var previousFeet = explorer.Feet;
        float previousHeading = explorer.Heading, previousPitch = explorer.Pitch;
        bool previousFlight = explorer.Flying;
        explorer.Flying = visit.Flying;
        var feet = new Vector2(visit.X,visit.Y);
        if (!explorer.Open(id,(Vector2I)feet.Floor(),Mathf.PosMod(Mathf.RoundToInt(visit.Heading/(Mathf.Pi/2)),4),feet,restoring:true)) {
            explorer.Flying = previousFlight;
            return false;
        }
        if (!explorer.RestorePose(explorer.Feet,visit.Heading,visit.Pitch))
        {
            explorer.Flying = previousFlight;
            if (previousMap > 0 && (explorer.Open(previousMap,(Vector2I)previousFeet.Floor(),
                Mathf.PosMod(Mathf.RoundToInt(previousHeading/(Mathf.Pi/2)),4),previousFeet) || explorer.Open(previousMap)))
                explorer.RestorePose(previousFeet,previousHeading,previousPitch);
            return false;
        }
        if (enter) SwitchView(false,false,true,reveal:false);
        return true;
    }

    readonly System.Collections.Generic.HashSet<(int,Vector2I)> _landingEvents=new();

    void FollowStoryPassage(WorldMap origin,Vector2I cell,WorldEvent passage)
    {
        if (passage.Transition=="Outro") { ShowCampaignEnding(); return; }
        if (passage.Transition=="WindGate" && !Journal.Travel.CanWindGate) { Notify("The wind gate is still."); return; }
        int destination=passage.MapId==0 ? origin.Id : passage.MapId;
        if (Journal.Travel.BlocksPassage && !CampaignTransport.Uses(destination)) { Notify("Dismount before entering."); return; }
        var landing=new Vector2I(passage.X==0 ? cell.X : passage.X-1,passage.Y==0 ? cell.Y : passage.Y-1);
        if (!_landingEvents.Add((origin.Id,cell))) return;
        try
        {
            if (_landingEvents.Contains((destination,landing)) ||
                !GoTo(destination,landing,WorldAtlas.Direction(passage.Direction),arrivalMode:passage.NewTravelType) || Page!="") return;
            TryStoryStep(destination,landing);
        }
        finally { _landingEvents.Remove((origin.Id,cell)); }
    }

    private bool TryExitAt(int id,Vector2I cell)
    {
        var exit = WorldAtlas.ExitAt(id,cell,Journal);
        return exit!=null && TakePassage(exit);
    }

    bool TakePassage(WorldExit exit)
    {
        if (!GoTo(exit.MapId,exit.Cell,exit.Facing)) return false;
        if(Page=="") TryStoryStep(exit.MapId,exit.Cell);
        return true;
    }

    private Action? NearbyInteraction()
    {
        var tile = (Vector2I)CurrentFeet.Floor();
        var ahead = tile + WorldAtlas.Neighbor(CurrentFacing);
        foreach (var target in new[]{ahead,tile})
        {
            if (WorldAtlas.ChestAt(MapId,target,Journal.Events) is int chest) return () => OpenChest(chest);
            if (WorldAtlas.MerchantAt(MapId,target) is int store) return () => OpenTrader(store);
            if (WorldAtlas.ExitAt(MapId,target,Journal,use:true) is {} exit) return () => TakePassage(exit);
        }
        return null;
    }

    private void OpenInventory()=>OpenMemberInventory(SelectedMemberId);

    internal void OpenMemberInventory(int id, Action? returnTo = null)=>OpenMemberPage(id,false,returnTo);
    internal void OpenMemberSheet(int id)=>OpenMemberPage(id,true);

    InventoryScreen? _inventorySheet;

    void OpenMemberPage(int id, bool sheet, Action? returnTo = null)
    {
        if (!Journal.Party.Contains(id)) return;
        bool inCombat = CombatActive;
        if (inCombat) _inPartyMenu = false;
        SelectMember(id, refresh: false);
        string page = sheet ? "character-sheet" : "inventory";
        string title = sheet ? "Character" : "Inventory";
        InventoryScreen? opened = null;
        var (stage, _, _, hover) = BeginStoneOverlay(
            page,
            title,
            Journal.Party.Describe(id).Title,
            onRailPick: memberId =>
            {
                if (opened is { IsChoosingTarget: true })
                {
                    opened.PickTargetMember(memberId);
                    return;
                }
                if (inCombat && ActiveBattle?.Units.FirstOrDefault(u => !u.Enemy && u.Id == memberId) is not { Alive: true })
                    return;
                OpenMemberPage(memberId, sheet, returnTo);
            },
            onRailDropItem: (targetId, key) =>
            {
                if (inCombat && ActiveBattle?.Units.FirstOrDefault(u => !u.Enemy && u.Id == targetId) is not { Alive: true, Fled: false })
                    return;
                opened?.TransferItemTo(targetId, key);
                if (inCombat) SyncCombatMemberInventory(targetId);
            },
            activeRailId: id,
            showFundsInTopBar: false,
            onResize: () => _inventorySheet?.Refit());
        Action closeAction = returnTo ?? ClosePage;
        Func<bool>? innerEscape = null;
        void SetInventorySubEscape(Func<bool>? fn)
        {
            innerEscape = fn;
            if (returnTo != null)
            {
                _subEscape = () =>
                {
                    if (innerEscape?.Invoke() == true) return true;
                    returnTo();
                    return true;
                };
            }
            else _subEscape = fn;
        }
        SetInventorySubEscape(null);
        var veil = _veil;
        opened = InventoryScreen.Open(stage, Journal.Vitals.InventoryFor(id), PortraitsRedrawn, closeAction,
            Journal, MapId, (mid, sh) => OpenMemberPage(mid, sh, returnTo), sheet, SetInventorySubEscape, hoverHost: hover,
            onChanged: () => { if (inCombat) SyncCombatMemberInventory(id); RefreshParty(); },
            inCombat: inCombat,
            onCombatUseItem: inCombat ? UseInventoryItemInCombat : null);
        if (_veil == veil) _inventorySheet = opened;
    }

    private void OpenTrader(int id)
    {
        if (!Items.Catalog.Shops.ContainsKey(id)) return;
        var store = Items.Catalog.Shops[id];
        string title = store.Library ? "Library" : "Trader";
        var (stage, _, _, hover) = BeginStoneOverlay(
            "trader",
            title,
            GameText.German ? Items.Title(store.Name) : store.Name,
            onRailPick: memberId =>
            {
                SelectMember(memberId);
                _railActiveOverride = memberId;
                _lootSheet?.ReceiveWith(Journal.Vitals.InventoryFor(memberId));
                RefreshParty();
            },
            activeRailId: SelectedMemberId,
            showFundsInTopBar: false,
            onResize: () => _lootSheet?.Refit());
        var veil = _veil;
        var opened = TradeScreen.Open(stage, Journal.Inventory, id, ClosePage,
            Journal.Vitals.InventoryFor(SelectedMemberId),
            memberId => Journal.Vitals.Attribute(memberId, 5),
            hoverHost: hover,
            onFundsChanged: RefreshParty);
        if (_veil == veil) _lootSheet = opened;
    }

    internal void OpenChest(int id)
    {
        if (!Items.Catalog.Chests.ContainsKey(id)) return;
        ShowLoot(id, false);
    }

    TradeScreen? _lootSheet;
    int _activeLootChestId;
    InventoryChestStock? _activeLootSpoils;
    internal void ShowLoot(int chestId, bool removable, InventoryChestStock? stock = null, Action<InventoryChestStock>? update = null)
    {
        _activeLootChestId = stock == null ? chestId : 0;
        _activeLootSpoils = stock;
        string page = stock != null ? "battle-loot" : "chest";
        string title = stock != null ? "Battle spoils" : "Treasure chest";
        var (stage, _, _, hover) = BeginStoneOverlay(
            page,
            title,
            Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
            onRailPick: memberId =>
            {
                SelectMember(memberId);
                _railActiveOverride = memberId;
                _lootSheet?.ReceiveWith(Journal.Vitals.InventoryFor(memberId));
                RefreshParty();
            },
            activeRailId: SelectedMemberId,
            showFundsInTopBar: false,
            onResize: () => _lootSheet?.Refit());
        var veil = _veil;
        Action<InventoryChestStock>? trackedUpdate = update == null ? null : next => { _activeLootSpoils = next; update(next); };
        var opened = TradeScreen.OpenChest(stage, Journal.Inventory, chestId, ClosePage, removable,
            Journal.Vitals.InventoryFor(SelectedMemberId), stock, trackedUpdate,
            hoverHost: hover,
            onFundsChanged: RefreshParty,
            setSubEscape: fn => _subEscape = fn);
        if (_veil == veil) _lootSheet = opened;
    }

    private void OpenAtlas()
    {
        var (stage, w, h, _) = BeginStoneOverlay(
            "atlas",
            "Atlas of Lyramion",
            Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
            activeRailId: SelectedMemberId,
            onResize: OpenAtlas);

        const int pad = 10;
        int pw = w - pad * 2, ph = h - pad * 2;
        var panel = StoneUi.Panel(stage, pad, pad, pw, ph, inset: false, brass: true);
        StoneUi.Heading(panel, "Atlas of Lyramion", 20, 14, pw - 290, 26, 14, StoneUi.Amber);
        if (FirstPerson && WorldAtlas.Map(MapId).GotoPoints.Length != 0)
            StoneUi.BarButton(panel, $"Travel points   {_preferences.Bindings.PrimaryLabel(BindAction.TravelPoints)}", pw - 252, 10, 232, 34, OpenTravelPoints);
        StoneUi.Rule(panel, 20, 48, pw - 40);

        var search = Put(panel, new LineEdit { PlaceholderText = GameText.T("Find a place or map number…") }, 20, 58, pw - 310, 36);
        StoneUi.StyleLineEdit(search, 13);
        var category = Put(panel, new OptionButton(), pw - 280, 58, 260, 36);
        StoneUi.StyleOptionButton(category, 13);
        foreach (var label in new[] { "Towns and dungeons", "Overhead interiors", "World sections", "All maps" }) category.AddItem(GameText.T(label));

        var list = Put(panel, new ItemList { AllowReselect = true }, 20, 104, pw - 40, ph - 180);
        StoneUi.StyleItemList(list, 14);
        var detail = StoneUi.Body(panel, "", 20, ph - 62, pw - 350, 44, 13, StoneUi.Muted, translate: false);
        var visit = StoneUi.BarButton(panel, "Travel", pw - 170, ph - 58, 150, 40, Travel, accent: true);
        StoneUi.BarButton(panel, "Return", pw - 314, ph - 58, 132, 40, ReturnFromMenuPage);

        void Fill()
        {
            list.Clear();
            string query = search.Text.Trim();
            foreach (var place in WorldAtlas.Maps)
            {
                if (query.Length == 0 && !(category.Selected switch { 0 => place.Is3D, 1 => !place.Is3D && !place.Surface, 2 => place.Surface, _ => true })) continue;
                if (query.Length != 0 && !place.Name.Contains(query, StringComparison.OrdinalIgnoreCase) && !place.Id.ToString().Contains(query)) continue;
                int index = list.AddItem($"{place.Id,3}     {Items.Title(place.Name)}");
                list.SetItemMetadata(index, place.Id);
                if (place.Id == MapId) list.Select(index);
            }
            if (list.ItemCount > 0 && list.GetSelectedItems().Length == 0) list.Select(0);
            visit.Disabled = list.ItemCount == 0;
            Detail();
        }
        void Detail()
        {
            var selected = list.GetSelectedItems();
            if (selected.Length == 0) { detail.Text = GameText.T("No matching places"); return; }
            var p = WorldAtlas.Find(list.GetItemMetadata(selected[0]).AsInt32())!;
            detail.Text = $"{GameText.T(p.World)}  ·  {GameText.T(p.Is3D ? "First person" : "Overhead")}  ·  {GameText.T(p.Environment)}";
        }
        void Travel()
        {
            var selected = list.GetSelectedItems();
            if (selected.Length != 0 && !GoTo(list.GetItemMetadata(selected[0]).AsInt32()))
                detail.Text = GameText.T("No walkable landing. Enable fly in the console to explore open water.");
        }
        list.ItemSelected += _ => Detail();
        list.ItemActivated += _ => Travel();
        search.TextChanged += _ => Fill();
        search.TextSubmitted += _ => Travel();
        category.ItemSelected += _ => Fill();
        Fill();
    }
}

