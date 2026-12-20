using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class Expedition
{
    private readonly record struct CampRecovery(int MemberId, bool Unconscious, bool NoRations, int GainedHp, int GainedSp, bool ClearedExhaustion);

    bool _campInn;
    int _campHealing = 50;
    bool _campReadingScroll;
    bool _campTooEarly;
    int _campPackMember = 1;
    int _campScrollReader = 1;
    int _campPackRow;
    int _campPackSelected = -1;
    string _campStatus = "";
    bool _campStatusWarn;
    string _campHoverDetail = "";

    private string CampPicturePath()
    {
        if (_campInn) return Items.Art + "pic80_017.png";
        var env = WorldAtlas.Find(MapId)?.Environment;
        return Items.Art + (env == "Outdoor" ? "pic80_019.png" : "pic80_018.png");
    }

    internal void OpenCamp(bool inn = false, int healing = 50) => OpenCampInternal(inn, healing, keepState: false);

    private int CampCooldownHoursRemaining()
    {
        if (_campInn) return 0;
        const int secondsPerHour = 8 * 12;
        double remaining = 8 * secondsPerHour - (Journal.Party.Elapsed - Journal.Party.LastSleep + EncounterRecords.Data.Awake * secondsPerHour);
        return remaining > 0 ? Math.Max(1, (int)Math.Ceiling(remaining / secondsPerHour)) : 0;
    }

    private string? CampRestBlockReason()
    {
        if (_campInn) return null;
        if (MonsterWatching) return "Monsters are nearby — resting is not possible here.";
        if (InWorld && _world!.Flying) return "You cannot rest while flying.";
        if (!Journal.Travel.CanCamp)
            return Journal.Travel.Mode is TravelMode.Swim or TravelMode.Raft or TravelMode.Ship
                ? "You cannot rest while travelling on water."
                : "You cannot rest while mounted.";
        if (!EncounterRecords.Data.Camp.ContainsKey(MapId))
            return "Resting is not possible here.";
        if (CampCooldownHoursRemaining() > 0)
            return "Resting now would have no effect.";
        return null;
    }

    private void OpenCampInternal(bool inn, int healing, bool keepState)
    {
        if (!keepState)
        {
            _campInn = inn;
            _campHealing = healing;
            _campReadingScroll = false;
            _campTooEarly = false;
            _campPackMember = SelectedMemberId;
            _campScrollReader = DefaultScrollReader(_campPackMember);
            _campPackRow = 0;
            _campPackSelected = -1;
            _campStatus = "";
            _campStatusWarn = false;
            _campHoverDetail = "";
        }
        if (!Journal.Party.Contains(_campPackMember)) _campPackMember = SelectedMemberId;
        if (!Journal.Party.Contains(_campScrollReader)) _campScrollReader = DefaultScrollReader(_campPackMember);
        DrawCamp();
    }

    internal void OpenCampInventory(int id) =>
        OpenMemberInventory(id, () =>
        {
            _campPackMember = SelectedMemberId;
            _campPackSelected = -1;
            _campHoverDetail = "";
            OpenCampInternal(_campInn, _campHealing, keepState: true);
        });

    private void TransferCampItemTo(int targetMemberId, string key)
    {
        if (targetMemberId == _campPackMember || !Journal.Party.Contains(targetMemberId)) return;
        if (!key.StartsWith("CampSlot", StringComparison.Ordinal) || !int.TryParse(key[8..], out int slot)) return;
        var fromInv = Journal.Vitals.InventoryFor(_campPackMember);
        var toInv = Journal.Vitals.InventoryFor(targetMemberId);
        var before = (uint)slot < fromInv.Bag.Length ? fromInv.Bag[slot] : default;
        string result = fromInv.GiveTo(toInv, fromGear: false, slot);
        bool moved = !before.Empty && ((uint)slot >= fromInv.Bag.Length || fromInv.Bag[slot].Empty);
        _campStatus = GameText.T(result);
        _campStatusWarn = !moved;
        _campPackSelected = -1;
        _campHoverDetail = "";
        RefreshParty();
        DrawCamp();
    }

    private void DropCampItem(string from, int to)
    {
        if (!from.StartsWith("CampSlot", StringComparison.Ordinal) || !int.TryParse(from[8..], out int fromIdx)) return;
        if (fromIdx == to) return;
        var inv = Journal.Vitals.InventoryFor(_campPackMember);
        string msg = inv.Move(fromIdx, to);
        _campPackSelected = to;
        _campStatus = msg.Length > 0 ? GameText.T(msg) : "";
        _campStatusWarn = false;
        _campHoverDetail = "";
        RefreshParty();
        DrawCamp();
    }

    private int DefaultScrollReader(int preferred)
    {
        if (Journal.Party.Contains(preferred) && Journal.Vitals.Development(preferred).Mastery != 0)
            return preferred;
        foreach (int id in Journal.Party.Members)
            if (Journal.Vitals.Development(id).Mastery != 0 && Journal.Vitals.Current(id).Hp > 0)
                return id;
        return Journal.Party.Contains(preferred) ? preferred : SelectedMemberId;
    }

    private void SleepInCamp()
    {
        if (CampRestBlockReason() is { } blockedReason)
        {
            _campStatus = GameText.T(blockedReason);
            _campStatusWarn = true;
            _campTooEarly = blockedReason == "Resting now would have no effect.";
            _campReadingScroll = false;
            DrawCamp();
            return;
        }
        var data = EncounterRecords.Data;
        var party = Journal.Party;

        int now = party.TimeSlot;
        bool dawn = !_campInn && data.Camp[MapId] && (now >= 20 * 12 || now < 4 * 12);
        party.Elapsed += 8 * (dawn ? (7 * 12 - now + 288) % 288 : 8 * 12);
        party.LastSleep = party.Elapsed;
        ResetFatigueTracking();

        var recoveries = new List<CampRecovery>();
        foreach (int id in party.Members)
        {
            var person = party.Describe(id);
            var before = Journal.Vitals.Current(id);
            if (before.Hp == 0)
            {
                recoveries.Add(new CampRecovery(id, Unconscious: true, NoRations: false, 0, 0, false));
                continue;
            }
            bool wasExhausted = (before.Conditions & CombatCondition.Exhausted) != 0;
            if (!_campInn && person.Race != "Animal" && !Journal.Inventory.TrySpendMemberFood(id, InventoryState.UseGlobalFunds))
            {
                Journal.Vitals.Rest(id, 0);
                recoveries.Add(new CampRecovery(id, Unconscious: false, NoRations: true, 0, 0, wasExhausted));
            }
            else
            {
                Journal.Vitals.Rest(id, _campHealing);
                var after = Journal.Vitals.Current(id);
                recoveries.Add(new CampRecovery(id, Unconscious: false, NoRations: false,
                    Math.Max(0, after.Hp - before.Hp), Math.Max(0, after.Sp - before.Sp), wasExhausted));
            }
        }
        if (Journal.Spoils.PruneExpired(Journal.Party.Elapsed)) RefreshEncounterLoot();
        RefreshParty();
        DrawCampResult(recoveries, dawn);
    }

    private void DrawCamp()
    {
        var (stage, w, h, hover) = BeginStoneOverlay(
            "camp",
            _campInn ? "Bedroom" : "Camp",
            Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
            onRailPick: id =>
            {
                _campPackMember = id;
                _campPackRow = 0;
                _campPackSelected = -1;
                _campHoverDetail = "";
                if (_campReadingScroll && Journal.Vitals.Development(id).Mastery != 0)
                    _campScrollReader = id;
                SelectMember(id);
                DrawCamp();
            },
            onRailDropItem: TransferCampItemTo,
            activeRailId: _campPackMember,
            showFundsInTopBar: true,
            onResize: DrawCamp);

        string? restBlocked = CampRestBlockReason();
        _primary = _campReadingScroll ? null : (_campTooEarly || restBlocked != null) ? ClosePage : SleepInCamp;
        if (_campReadingScroll)
            _subEscape = () => { _campReadingScroll = false; _campStatus = ""; DrawCamp(); return true; };

        const int pad = 10, gap = 8;
        const int artW = 264, rightW = 286;
        int topH = Math.Clamp((int)(h * 0.46f), 248, 274);
        int botY = pad + topH + gap;
        int botH = h - botY - pad;
        int infoX = pad + artW + gap;
        int infoW = w - infoX - pad;
        int packW = w - pad * 2 - rightW - gap;

        // Top-left: Campfire / Dungeon camp / Inn hearth illustration
        var artPanel = StoneUi.Panel(stage, pad, pad, artW, topH, inset: false, brass: true);
        int artBox = Math.Min(artW - 24, topH - 24);
        var artWell = StoneUi.Well(artPanel, (artW - artBox) / 2, (topH - artBox) / 2, artBox, artBox);
        var pic = Interface.Picture(artWell, CampPicturePath(), 4, 4, artBox - 8, artBox - 8);
        pic.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;

        // Top-right: Camp status, rest summary & scroll instructions
        var infoPanel = StoneUi.Panel(stage, infoX, pad, infoW, topH, inset: false, brass: true);
        StoneUi.Heading(infoPanel, _campReadingScroll ? "Read spell scroll" : _campInn ? "Bedroom" : "Camp",
            18, 14, infoW - 36, 26, 15, StoneUi.Amber);
        StoneUi.Rule(infoPanel, 18, 44, infoW - 36);

        string mainText;
        Color mainColor = StoneUi.Ivory;
        if (_campStatus.Length > 0)
        {
            mainText = _campStatus;
            mainColor = _campStatusWarn ? StoneUi.Warn : StoneUi.Amber;
        }
        else if (_campReadingScroll)
        {
            mainText = GameText.T("Which spell scroll should be read? Click a highlighted scroll below, or select another companion on the left to check their pack.");
        }
        else if (restBlocked != null)
        {
            mainText = $"{GameText.T(restBlocked)}\n{GameText.T("You can still cast camp magic or read spell scrolls here.")}";
            mainColor = StoneUi.Warn;
        }
        else
        {
            mainText = GameText.T(_campInn
                ? "The party can sleep comfortably here and recover full strength without using rations."
                : "The party can sleep here. Click any companion on the left to inspect their backpack, cast camp magic, or read a spell scroll.");
        }
        var msgWell = StoneUi.Well(infoPanel, 18, 54, infoW - 36, topH - 122);
        var statusLbl = StoneUi.Body(msgWell, mainText, 12, 10, infoW - 60, topH - 142, 13, mainColor, translate: false);
        statusLbl.Name = "CampStatusText";

        // Rest metadata strip at bottom of top-right panel
        int livingEaters = Journal.Party.Members.Count(id =>
            Journal.Party.Describe(id).Race != "Animal" && Journal.Vitals.Current(id).Hp > 0);
        int partyFood = Journal.Inventory.Food;
        int metaY = topH - 58;
        if (_campInn)
        {
            StoneUi.Body(infoPanel, GameText.F($"Inn healing: {_campHealing}%   ·   No rations required"),
                18, metaY + 12, infoW - 36, 28, 13, StoneUi.Good, wrap: false, translate: false);
        }
        else if (restBlocked != null)
        {
            int cooldownHours = restBlocked == "Resting now would have no effect." ? CampCooldownHoursRemaining() : 0;
            string blockedMeta = cooldownHours > 0
                ? GameText.F($"Too soon to rest ({cooldownHours} h)   ·   Magic & scrolls available")
                : GameText.T("Resting unavailable here   ·   Magic & scrolls available");
            StoneUi.CounterChip(infoPanel, "rations", partyFood, 18, metaY + 8, 104, 30, StoneUi.Sage, "Party rations");
            StoneUi.Body(infoPanel, blockedMeta,
                132, metaY + 14, infoW - 150, 28, 13, StoneUi.Warn, wrap: true, translate: false);
        }
        else
        {
            bool globalFood = InventoryState.UseGlobalFunds;
            int hungryCount = globalFood ? 0 : Journal.Party.Members.Count(id =>
                Journal.Party.Describe(id).Race != "Animal" && Journal.Vitals.Current(id).Hp > 0 && Journal.Inventory.Purse(id).Food < 1);
            bool enoughFood = globalFood ? partyFood >= livingEaters : hungryCount == 0;
            StoneUi.CounterChip(infoPanel, "rations", partyFood, 18, metaY + 8, 104, 30,
                enoughFood ? StoneUi.Sage : StoneUi.Warn, "Party rations");
            string foodLine = enoughFood
                ? GameText.F($"Sleeping consumes {livingEaters} {(livingEaters == 1 ? GameText.T("ration") : GameText.T("rations"))}   ·   Restores {_campHealing}% HP/SP")
                : !globalFood
                    ? GameText.F($"Warning: {hungryCount} {(hungryCount == 1 ? GameText.T("companion carries") : GameText.T("companions carry"))} no personal rations")
                    : GameText.F($"Warning: needs {livingEaters} {GameText.T("rations")} (only {partyFood} carried)");
            StoneUi.Body(infoPanel, foodLine, 132, metaY + 14, infoW - 150, 28, 13,
                enoughFood ? StoneUi.Muted : StoneUi.Warn, wrap: true, translate: false);
        }

        // Bottom-left: Active companion's scrollable 24-slot backpack
        var packPanel = StoneUi.Panel(stage, pad, botY, packW, botH, inset: false, brass: true);
        if (_campReadingScroll) packPanel.AmberGlow = true;
        var ownerInv = Journal.Vitals.InventoryFor(_campPackMember);
        var ownerDesc = Journal.Party.Describe(_campPackMember);
        string loadStr = $"{ownerInv.CarriedWeight / 1000.0:0.0} / {ownerInv.WeightLimit / 1000} kg";
        StoneUi.Heading(packPanel, GameText.F($"{ownerDesc.Title} · Backpack"), 16, 12,
            _campReadingScroll ? packW - 274 : packW - 140, 22, 14, StoneUi.Amber, translate: false);

        if (_campReadingScroll)
        {
            int readerSlp = Journal.Vitals.Development(_campScrollReader).Slp;
            StoneUi.Body(packPanel, GameText.T("Reader:"), packW - 256, 13, 52, 22, 12, StoneUi.Muted, wrap: false, translate: false);
            var readerOpt = Interface.Put(packPanel, new OptionButton { Name = "CampScrollReader" }, packW - 202, 9, 114, 26);
            StoneUi.StyleOptionButton(readerOpt, 12);
            foreach (int id in Journal.Party.Members)
                readerOpt.AddItem(Journal.Party.Describe(id).Title, id);
            readerOpt.Select(readerOpt.GetItemIndex(_campScrollReader));
            readerOpt.ItemSelected += idx =>
            {
                _campScrollReader = readerOpt.GetItemId((int)idx);
                _campStatus = "";
                DrawCamp();
            };
            var slpLbl = StoneUi.Body(packPanel, $"{readerSlp} SLP", packW - 84, 13, 70, 22, 12, StoneUi.Mana, wrap: false, translate: false, align: HorizontalAlignment.Right);
            slpLbl.AddThemeColorOverride("font_shadow_color", new Color("#000000"));
            slpLbl.AddThemeConstantOverride("shadow_offset_x", 1);
            slpLbl.AddThemeConstantOverride("shadow_offset_y", 1);
        }
        else
        {
            StoneUi.Body(packPanel, loadStr, packW - 134, 14, 118, 20, 12, StoneUi.Muted, wrap: false, translate: false, align: HorizontalAlignment.Right);
        }
        StoneUi.Rule(packPanel, 16, 40, packW - 32);

        // 6x2 scrollable backpack grid (24 slots = 4 rows of 6 -> _campPackRow in 0..2)
        int gridX = 16, gridY = 48;
        int scrollW = 20;
        int availGridW = packW - 32 - scrollW - 8;
        int cellGap = 6;
        int cellW = Math.Clamp((availGridW - cellGap * 5) / 6, 56, 78);
        int cellH = Math.Clamp((botH - 96 - cellGap) / 2, 68, 86);
        int gridTotalW = cellW * 6 + cellGap * 5;
        int gridPadX = gridX + Math.Max(0, (availGridW - gridTotalW) / 2);

        var footerLbl = StoneUi.Body(packPanel, "", 16, botH - 30, packW - 32, 22, 12, StoneUi.Muted, wrap: false, translate: false);
        footerLbl.Name = "CampPackFooter";

        string DescribePackSlot(int index)
        {
            if (index < 0 || index >= ownerInv.Bag.Length || ownerInv.Bag[index].Empty)
                return _campReadingScroll ? GameText.T("Click a spell scroll to learn it.") : GameText.T("Drag items onto a portrait to give · Right-click portrait for inventory");
            var slot = ownerInv.Bag[index];
            var def = Items.Get(slot.Id);
            if (def.Type == "SpellScroll")
            {
                int spId = PartyVitals.ItemSpell(def);
                if (CombatBattle.Spellbook.TryGetValue(spId, out var sp))
                    return GameText.F($"{def.Title}   ·   {sp.Learn} SLP   ·   {sp.Cost} SP");
            }
            return GameText.F($"{def.Title}   ·   {def.Kind}   ·   {def.Weight} g");
        }
        footerLbl.Text = _campHoverDetail.Length > 0 ? _campHoverDetail : DescribePackSlot(_campPackSelected);

        var readerDev = Journal.Vitals.Development(_campScrollReader);
        for (int i = 0; i < 12; i++)
        {
            int index = _campPackRow * 6 + i;
            var slot = ownerInv.Bag[index];
            bool isScroll = !slot.Empty && Items.Get(slot.Id).Type == "SpellScroll";
            bool canLearn = false;
            if (isScroll)
            {
                var def = Items.Get(slot.Id);
                int spId = PartyVitals.ItemSpell(def);
                int school = (spId - 1) / 30;
                canLearn = spId > 0 && school >= 0 && (readerDev.Mastery & (1 << school)) != 0
                    && !readerDev.Spells.Contains(spId)
                    && CombatBattle.Spellbook.TryGetValue(spId, out var sp) && readerDev.Slp >= sp.Learn;
            }
            int cx = gridPadX + (i % 6) * (cellW + cellGap);
            int cy = gridY + (i / 6) * (cellH + cellGap);
            int captured = index;
            StoneUi.ItemCell(
                packPanel, slot, cx, cy, cellW, cellH,
                "CampSlot" + index,
                InventorySurface.NameOf(slot),
                selected: index == _campPackSelected,
                onSelect: () =>
                {
                    _campPackSelected = captured;
                    if (_campReadingScroll && !slot.Empty && Items.Get(slot.Id).Type == "SpellScroll")
                    {
                        _campStatus = GameText.T(Journal.Vitals.LearnScroll(_campScrollReader, captured, ownerInv));
                        _campStatusWarn = false;
                        RefreshParty();
                        DrawCamp();
                    }
                    else
                    {
                        _campHoverDetail = DescribePackSlot(captured);
                        DrawCamp();
                    }
                },
                onScroll: delta =>
                {
                    int next = Math.Clamp(_campPackRow + delta, 0, 2);
                    if (next != _campPackRow) { _campPackRow = next; DrawCamp(); }
                },
                onDoubleClick: !slot.Empty && isScroll ? () =>
                {
                    _campStatus = GameText.T(Journal.Vitals.LearnScroll(_campScrollReader, captured, ownerInv));
                    _campStatusWarn = false;
                    RefreshParty();
                    DrawCamp();
                } : null,
                onDrop: from => DropCampItem(from, captured),
                draggable: true,
                eligible: _campReadingScroll && isScroll && canLearn,
                dimmed: _campReadingScroll && (!isScroll || !canLearn),
                onHoverEnter: () => footerLbl.Text = DescribePackSlot(captured),
                onHoverExit: () => footerLbl.Text = DescribePackSlot(_campPackSelected),
                canDrop: key => key.StartsWith("CampSlot", StringComparison.Ordinal));
        }

        StoneUi.ScrollBar(packPanel, packW - 14 - scrollW, gridY, cellH * 2 + cellGap, _campPackRow, 2,
            delta => { _campPackRow = Math.Clamp(_campPackRow + delta, 0, 2); DrawCamp(); }, prefix: "CampPack");

        // Bottom-right: Original 3x3 Icon-Only Dusk Stone Action Grid (NO text under icons!)
        int rightX = pad + packW + gap;
        var gridPanel = StoneUi.Panel(stage, rightX, botY, rightW, botH, inset: false, brass: true);
        int innerGridH = Math.Min(botH - 24, 210);
        int innerGridY = (botH - innerGridH) / 2;

        bool anyScroll = Journal.Party.Members.Any(id =>
            Journal.Vitals.ReadSlots(id).Any(s => !s.Empty && Items.Get(s.Id).Type == "SpellScroll"));

        var tiles = new StoneTileSpec?[9];
        // (0,0) Camp Magic
        tiles[0] = new StoneTileSpec(StoneUi.QuickIcon("magic"), "Use magic",
            () => OpenFieldMagic(() => OpenCampInternal(_campInn, _campHealing, keepState: true)),
            Name: "CampMagic");
        // (0,1) Open full party Inventory (returns cleanly to Camp on Esc / Leave)
        tiles[1] = new StoneTileSpec(StoneUi.UiIcon("give"), "Inventory",
            () => OpenCampInventory(_campPackMember),
            Name: "CampInventory",
            DisplayHoverOverride: GameText.T("Open inventory (or right-click portrait)"));
        // (0,2) Exit
        tiles[2] = new StoneTileSpec(StoneUi.UiIcon("exit"), "Leave", ClosePage, Name: "Leave", Shortcut: "Esc");
        // (1,0) Read Spell Scroll
        tiles[3] = new StoneTileSpec(StoneUi.UiIcon("read_scroll"), "Read spell scroll", () =>
        {
            _campReadingScroll = !_campReadingScroll;
            _campTooEarly = false;
            _campStatus = "";
            if (_campReadingScroll)
            {
                _campScrollReader = DefaultScrollReader(_campPackMember);
                if (!Journal.Vitals.ReadSlots(_campPackMember).Any(s => !s.Empty && Items.Get(s.Id).Type == "SpellScroll"))
                {
                    int holder = Journal.Party.Members.FirstOrDefault(id =>
                        Journal.Vitals.ReadSlots(id).Any(s => !s.Empty && Items.Get(s.Id).Type == "SpellScroll"), _campPackMember);
                    _campPackMember = holder;
                    _campPackRow = 0;
                }
            }
            DrawCamp();
        }, Name: "CampReadScroll", Active: _campReadingScroll,
            DisplayHoverOverride: anyScroll ? GameText.T("Read spell scroll") : GameText.T("Read spell scroll (none in pack)"));
        // (2,0) Sleep (disabled with inline reason when resting is unavailable, while keeping Camp Magic & Scroll Learning open!)
        tiles[6] = new StoneTileSpec(StoneUi.QuickIcon("rest"), "Sleep", SleepInCamp, Name: "CampSleep",
            Shortcut: _campReadingScroll || restBlocked != null ? null : "↵",
            Disabled: restBlocked != null,
            DisplayHoverOverride: restBlocked != null ? GameText.T(restBlocked) : null);

        StoneUi.Grid3x3(gridPanel, 12, innerGridY, rightW - 24, innerGridH, tiles, hover);
    }

    private void DrawCampResult(List<CampRecovery> recoveries, bool dawn)
    {
        var (stage, w, h, hover) = BeginStoneOverlay(
            "camp-rest",
            "After resting",
            Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
            activeRailId: SelectedMemberId,
            showFundsInTopBar: true,
            onResize: () => DrawCampResult(recoveries, dawn));

        _primary = ClosePage;

        const int pad = 10, gap = 8;
        const int artW = 264, rightW = 286;
        int topH = Math.Clamp((int)(h * 0.56f), 296, 336);
        int botY = pad + topH + gap;
        int botH = h - botY - pad;
        int infoX = pad + artW + gap;
        int infoW = w - infoX - pad;
        int summaryW = w - pad * 2 - rightW - gap;

        // Top-left: Campfire / Inn art
        var artPanel = StoneUi.Panel(stage, pad, pad, artW, topH, inset: false, brass: true);
        int artBox = Math.Min(artW - 24, topH - 24);
        var artWell = StoneUi.Well(artPanel, (artW - artBox) / 2, (topH - artBox) / 2, artBox, artBox);
        var pic = Interface.Picture(artWell, CampPicturePath(), 4, 4, artBox - 8, artBox - 8);
        pic.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;

        // Top-right: Recovery report with portrait chips & restored +LP / +SP values
        var reportPanel = StoneUi.Panel(stage, infoX, pad, infoW, topH, inset: false, brass: true);
        int slot = Journal.Party.TimeSlot;
        string clockText = $"{slot / 12:00}:{slot % 12 * 5:00}";
        StoneUi.Heading(reportPanel, "After resting", 18, 14, infoW - 320, 26, 14, StoneUi.Amber);
        StoneUi.Body(reportPanel, dawn ? GameText.F($"Slept until dawn ({clockText})") : GameText.F($"Rested 8 hours ({clockText})"),
            infoW - 308, 16, 290, 22, 12, StoneUi.Muted, wrap: false, translate: false, align: HorizontalAlignment.Right);
        StoneUi.Rule(reportPanel, 18, 44, infoW - 36);

        var rowsWell = StoneUi.Well(reportPanel, 18, 54, infoW - 36, topH - 72);
        var scroll = Interface.Put(rowsWell, new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled },
            8, 8, infoW - 52, topH - 88);
        StoneUi.StyleScrollBar(scroll);
        var vbox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        vbox.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(vbox);

        foreach (var rec in recoveries)
        {
            var person = Journal.Party.Describe(rec.MemberId);
            var row = new PanelContainer { CustomMinimumSize = new Vector2(0, 38), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            var rowStyle = new StyleBoxFlat
            {
                BgColor = rec.NoRations ? new Color("#332320") : new Color("#34372d"),
                BorderColor = rec.NoRations ? new Color("#8a4b40") : new Color("#555849"),
                ContentMarginLeft = 8, ContentMarginRight = 10, ContentMarginTop = 4, ContentMarginBottom = 4
            };
            rowStyle.SetBorderWidthAll(1);
            row.AddThemeStyleboxOverride("panel", rowStyle);
            vbox.AddChild(row);

            var hbox = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            hbox.AddThemeConstantOverride("separation", 10);
            row.AddChild(hbox);

            string pPath = MemberPortrait(rec.MemberId, PortraitsRedrawn);
            var pTex = StoneUi.Tex(pPath);
            if (pTex != null)
            {
                hbox.AddChild(new TextureRect
                {
                    Texture = pTex,
                    CustomMinimumSize = new Vector2(28, 30),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    TextureFilter = Interface.PortraitFilter(pTex, pPath)
                });
            }

            var nameLbl = new Label
            {
                Text = person.Title,
                CustomMinimumSize = new Vector2(118, 28),
                VerticalAlignment = VerticalAlignment.Center,
                ClipText = true
            };
            nameLbl.AddThemeFontSizeOverride("font_size", 13);
            nameLbl.AddThemeColorOverride("font_color", StoneUi.Ivory);
            hbox.AddChild(nameLbl);

            string summary;
            Color col;
            if (rec.Unconscious)
            {
                summary = GameText.T("Unconscious — no recovery");
                col = StoneUi.Muted;
            }
            else if (rec.NoRations)
            {
                summary = GameText.T("No rations — no recovery");
                col = StoneUi.Warn;
            }
            else if (rec.GainedHp == 0 && rec.GainedSp == 0)
            {
                summary = rec.ClearedExhaustion
                    ? GameText.T("Fully rested · Exhaustion cleared")
                    : GameText.T("Fully rested");
                col = StoneUi.Sage;
            }
            else
            {
                var parts = new List<string>();
                if (rec.GainedHp > 0) parts.Add($"+{rec.GainedHp} {GameText.T("HP")}");
                if (rec.GainedSp > 0) parts.Add($"+{rec.GainedSp} SP");
                if (rec.ClearedExhaustion) parts.Add(GameText.T("Exhaustion cleared"));
                summary = string.Join("   ·   ", parts);
                col = rec.GainedHp > 0 ? StoneUi.Good : StoneUi.Mana;
            }

            var resLbl = new Label
            {
                Name = "CampRecovery" + rec.MemberId,
                Text = summary,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            resLbl.AddThemeFontSizeOverride("font_size", 13);
            resLbl.AddThemeColorOverride("font_color", col);
            hbox.AddChild(resLbl);
        }

        // Bottom-left: Party summary after rest
        var footPanel = StoneUi.Panel(stage, pad, botY, summaryW, botH, inset: false, brass: true);
        StoneUi.Heading(footPanel, "Journey continues", 18, 16, summaryW - 36, 24, 14, StoneUi.Amber);
        StoneUi.Rule(footPanel, 18, 44, summaryW - 36);
        string footMsg = _campInn
            ? GameText.T("The party rises refreshed from the inn.")
            : GameText.F($"Remaining party rations: {Journal.Inventory.Food}. Press Enter or click Exit to continue.");
        StoneUi.Body(footPanel, footMsg, 18, 56, summaryW - 36, botH - 76, 13, StoneUi.Ivory, translate: false);

        // Bottom-right: 3x3 grid with Exit/Continue + clear Continue button
        int rightX = pad + summaryW + gap;
        var gridPanel = StoneUi.Panel(stage, rightX, botY, rightW, botH, inset: false, brass: true);
        int innerGridH = Math.Min(botH - 22, 198);
        int innerGridY = (botH - innerGridH) / 2;
        var tiles = new StoneTileSpec?[9];
        tiles[2] = new StoneTileSpec(StoneUi.UiIcon("exit"), "Continue", ClosePage, Name: "Leave", Shortcut: "↵");
        StoneUi.Grid3x3(gridPanel, 12, innerGridY, rightW - 24, innerGridH, tiles, hover);
    }

    internal void EnterInn(WorldEvent e)
    {
        if (!EncounterRecords.Data.Inns.TryGetValue(e.PlaceIndex, out var inn)) return;
        var living = Journal.Party.Members.Count(id => Journal.Party.Describe(id).Race != "Animal" &&
            (Journal.Vitals.Get(id)?.Hp ?? Journal.Party.Describe(id).Hp) > 0);
        int cost = Math.Max(1, living) * inn.Cost;
        int target = inn.Map == 0 ? MapId : inn.Map;
        string innName = Items.Title(inn.Name);

        void DrawInn(string error = "")
        {
            int availableGold = Journal.Inventory.AvailableGoldFor(SelectedMemberId);
            var (stage, w, h, hover) = BeginStoneOverlay(
                "inn",
                innName,
                Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
                onRailPick: id => { SelectMember(id); DrawInn(""); },
                activeRailId: SelectedMemberId,
                showFundsInTopBar: true,
                onResize: () => DrawInn(error));

            void Stay()
            {
                if (Journal.Inventory.AvailableGoldFor(SelectedMemberId) < cost)
                {
                    DrawInn(GameText.T(InventoryState.UseGlobalFunds ? "The party has too little gold." : "You do not have enough gold."));
                    return;
                }
                var targetCell = new Vector2I(inn.X - 1, inn.Y - 1);
                bool entered = GoTo(target, targetCell, CurrentFacing);
                if (!entered)
                {
                    foreach (var offset in new[] { Vector2I.Up, Vector2I.Down, Vector2I.Left, Vector2I.Right })
                        if (GoTo(target, targetCell + offset, CurrentFacing)) { entered = true; break; }
                }
                if (!entered)
                {
                    Notify("The bedroom cannot be reached.");
                    return;
                }
                Journal.Inventory.TrySpendGoldFor(SelectedMemberId, cost);
                OpenCamp(true, inn.Healing);
            }

            _primary = error.Length > 0 ? ClosePage : Stay;

            const int pad = 10, gap = 8;
            const int artW = 264, rightW = 286;
            int topH = 266;
            int botY = pad + topH + gap;
            int botH = h - botY - pad;
            int infoX = pad + artW + gap;
            int infoW = w - infoX - pad;
            int leftBotW = w - pad * 2 - rightW - gap;

            var artPanel = StoneUi.Panel(stage, pad, pad, artW, topH, inset: false, brass: true);
            var artWell = StoneUi.Well(artPanel, 12, 12, artW - 24, topH - 24);
            var pic = Interface.Picture(artWell, Items.Art + "pic80_017.png", 4, 4, artW - 32, topH - 32);
            pic.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;

            var infoPanel = StoneUi.Panel(stage, infoX, pad, infoW, topH, inset: false, brass: true);
            StoneUi.Heading(infoPanel, innName, 18, 16, infoW - 36, 26, 15, StoneUi.Amber, translate: false);
            StoneUi.Rule(infoPanel, 18, 46, infoW - 36);
            var well = StoneUi.Well(infoPanel, 18, 58, infoW - 36, 130);
            StoneUi.Body(well, error.Length > 0 ? error : GameText.F($"A stay for the party costs {cost} gold."),
                14, 14, infoW - 64, 102, 14, error.Length > 0 ? StoneUi.Warn : StoneUi.Ivory, translate: false);

            StoneUi.CounterChip(infoPanel, "gold", availableGold, 18, 202, 124, 34,
                availableGold >= cost ? StoneUi.Ivory : StoneUi.Warn,
                InventoryState.UseGlobalFunds ? "Party gold" : "Personal gold");
            StoneUi.Body(infoPanel, GameText.F($"Restores {inn.Healing}% HP & SP · No rations consumed"),
                154, 210, infoW - 172, 24, 13, StoneUi.Sage, translate: false);

            var botLeft = StoneUi.Panel(stage, pad, botY, leftBotW, botH, inset: false, brass: true);
            StoneUi.Heading(botLeft, "Room rate", 18, 16, leftBotW - 36, 24, 14, StoneUi.Amber);
            StoneUi.Rule(botLeft, 18, 44, leftBotW - 36);
            StoneUi.Body(botLeft, GameText.F($"{living} {(living == 1 ? GameText.T("guest") : GameText.T("guests"))}   ×   {inn.Cost} {GameText.T("gold")}   =   {cost} {GameText.T("gold")}"),
                18, 58, leftBotW - 36, 40, 13, StoneUi.Ivory, translate: false);
            if (error.Length == 0)
            {
                StoneUi.BarButton(botLeft, "Stay   ↵", 18, botH - 56, 180, 38, Stay,
                    name: "InnStay", accent: true, disabled: availableGold < cost);
            }
            else
            {
                StoneUi.BarButton(botLeft, "Return   ↵", 18, botH - 56, 180, 38, ClosePage, name: "InnReturn", accent: true);
            }

            var gridPanel = StoneUi.Panel(stage, pad + leftBotW + gap, botY, rightW, botH, inset: false, brass: true);
            int innerGridH = Math.Min(botH - 24, 210);
            int innerGridY = (botH - innerGridH) / 2;
            var tiles = new StoneTileSpec?[9];
            tiles[2] = new StoneTileSpec(StoneUi.UiIcon("exit"), "Leave", ClosePage, Name: "Leave", Shortcut: "Esc");
            if (error.Length == 0)
                tiles[6] = new StoneTileSpec(StoneUi.QuickIcon("rest"), "Stay", Stay, Name: "InnStayTile", Shortcut: "↵", Disabled: availableGold < cost);
            StoneUi.Grid3x3(gridPanel, 12, innerGridY, rightW - 24, innerGridH, tiles, hover);
        }

        DrawInn();
    }
}
