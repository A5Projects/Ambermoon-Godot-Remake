using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Interface;

public partial class Expedition
{
    internal const int PartyBackdropWidth = 70;
    internal const int PartyOverlayMargin = 74;
    private const int PartyTopMargin = 38;
    private const int PartyCardWidth = 66;
    private const int PartyCardHeight = 89;
    private const int PartyCardGap = 3;

    Panel? _partyBackdrop;
    Control? _partyRail;
    Control? _partyStatuses;
    int _selectedMember = 1;
    bool _pickingTalkTarget;
    bool _stoneFullScreen;
    Action<int>? _railPick;
    Action<int, string>? _railDropItem;
    Func<int, string?>? _railDimReason;
    int? _railActiveOverride;
    bool _dragHooksBound;
    string? _activeDragKey;
    string _activeDragPage = "";
    internal int SelectedMemberId => Journal.Party.Contains(_selectedMember) ? _selectedMember : 1;

    private static readonly Dictionary<(uint Bg, uint Border, int Width), StyleBoxFlat> PortraitCardStyles = new();
    private static StyleBoxFlat? _stoneRailBackdropStyle, _hudRailBackdropStyle;

    internal static void ReleasePartyStyles()
    {
        PortraitCardStyles.Clear();
        _stoneRailBackdropStyle = _hudRailBackdropStyle = null;
    }

    internal void SelectMember(int id, bool refresh = true)
    {
        _selectedMember = Journal.Party.Contains(id) ? id : 1;
        Journal.Party.TextLeader = _selectedMember;
        if (_railActiveOverride != null && !CombatActive) _railActiveOverride = _selectedMember;
        if (refresh) RefreshParty();
    }

    internal bool PartyHudHit(Vector2 point)
    {
        if (_partyBackdrop != null && _partyBackdrop.IsVisibleInTree() && _partyBackdrop.GetGlobalRect().HasPoint(point))
            return true;
        if (_partyStatuses != null && _partyStatuses.IsVisibleInTree())
        {
            foreach (Node child in _partyStatuses.GetChildren())
                if (child is Control c && c.IsVisibleInTree() && c.GetGlobalRect().HasPoint(point))
                    return true;
        }
        return false;
    }

    private static List<(string Kind, string Tip)> CollectMemberStatuses(CombatCondition cond, bool overloaded)
    {
        var list = new List<(string, string)>();
        if ((cond & (CombatCondition.DeadCorpse | CombatCondition.DeadAshes | CombatCondition.DeadDust)) != 0)
            list.Add(("dead", GameText.T("Dead — Needs revival")));
        if ((cond & CombatCondition.Petrified) != 0)
            list.Add(("petrified", GameText.T("Petrified — Turned to stone")));
        if ((cond & CombatCondition.Poisoned) != 0)
            list.Add(("poison", GameText.T("Poisoned — Loses health over time")));
        if ((cond & CombatCondition.Diseased) != 0)
            list.Add(("disease", GameText.T("Diseased — Weakened by illness")));
        if ((cond & CombatCondition.Crazy) != 0)
            list.Add(("confused", GameText.T("Crazy — Confused in combat")));
        if ((cond & CombatCondition.Sleep) != 0)
            list.Add(("sleep", GameText.T("Sleep — Asleep until woken")));
        if ((cond & CombatCondition.Blind) != 0)
            list.Add(("blind", GameText.T("Blind — Reduced accuracy")));
        if ((cond & CombatCondition.Lamed) != 0)
            list.Add(("lamed", GameText.T("Lamed — Cannot act")));
        if ((cond & CombatCondition.Panic) != 0)
            list.Add(("panic", GameText.T("Panic — Fleeing in fear")));
        if ((cond & CombatCondition.Drugged) != 0)
            list.Add(("drugged", GameText.T("Drugged — Disoriented")));
        if ((cond & CombatCondition.Exhausted) != 0)
            list.Add(("exhausted", GameText.T("Exhausted — Needs rest")));
        if ((cond & CombatCondition.Aging) != 0)
            list.Add(("aging", GameText.T("Aging — Drained by rapid aging")));
        if ((cond & CombatCondition.Irritated) != 0)
            list.Add(("irritated", GameText.T("Irritated — Distracted")));
        if ((cond & CombatCondition.Fleeing) != 0)
            list.Add(("fleeing", GameText.T("Fleeing — Escaping combat")));
        if (overloaded)
            list.Add(("overloaded", GameText.T("Overloaded — Carrying too much weight")));
        return list;
    }

    internal void BeginItemDrag(string key)
    {
        if (string.IsNullOrEmpty(key) || _partyRail == null) return;
        if (_railDropItem == null && _lootSheet is not { IsChest: true }) return;
        _activeDragKey = key;
        _activeDragPage = Page;
        ApplyDragPortraitMarkers(key);
    }

    internal void EndItemDrag()
    {
        _activeDragKey = null;
        _activeDragPage = "";
        if (_partyRail == null || !GodotObject.IsInstanceValid(_partyRail)) return;
        foreach (var btn in _partyRail.GetChildren().OfType<PartyPortraitButton>())
            btn.SetDragBlocked(DropRejectReason.None);
    }

    private bool ResolveDraggedSlot(string key, out InventorySlot slot, out int sourceMemberId, out bool cursedWorn)
    {
        slot = default;
        sourceMemberId = -1;
        cursedWorn = false;
        if (Page is "inventory" or "character-sheet" && _railDropItem != null)
        {
            sourceMemberId = _railActiveOverride ?? _selectedMember;
            var src = Journal.Vitals.InventoryFor(sourceMemberId);
            if (key.StartsWith("Bag", StringComparison.Ordinal) && int.TryParse(key[3..], out int b) && (uint)b < (uint)src.Bag.Length)
            {
                slot = src.Bag[b];
                return !slot.Empty;
            }
            if (key.StartsWith("Worn", StringComparison.Ordinal) && int.TryParse(key[4..], out int w) && (uint)w < (uint)src.Worn.Length)
            {
                slot = src.Worn[w];
                cursedWorn = (slot.Flags & 4) != 0;
                return !slot.Empty;
            }
            return false;
        }
        if (Page == "camp" && _railDropItem != null)
        {
            sourceMemberId = _campPackMember;
            var src = Journal.Vitals.InventoryFor(sourceMemberId);
            if (key.StartsWith("CampSlot", StringComparison.Ordinal) && int.TryParse(key[8..], out int c) && (uint)c < (uint)src.Bag.Length)
            {
                slot = src.Bag[c];
                return !slot.Empty;
            }
            return false;
        }
        if (Page is "chest" or "battle-loot" && _lootSheet is { IsChest: true })
        {
            if (key.StartsWith("Stock", StringComparison.Ordinal) && int.TryParse(key[5..], out int s))
            {
                var slots = _activeLootSpoils?.Slots ?? (_activeLootChestId > 0 ? Journal.Inventory.Chest(_activeLootChestId).Slots : null);
                if (slots != null && (uint)s < (uint)slots.Length)
                {
                    slot = slots[s];
                    return !slot.Empty;
                }
            }
            return false;
        }
        return false;
    }

    private void ApplyDragPortraitMarkers(string key)
    {
        if (_partyRail == null || !GodotObject.IsInstanceValid(_partyRail)) return;
        if (!ResolveDraggedSlot(key, out var slot, out int sourceMemberId, out bool cursedWorn))
        {
            foreach (var btn in _partyRail.GetChildren().OfType<PartyPortraitButton>())
                btn.SetDragBlocked(DropRejectReason.None);
            return;
        }
        foreach (var btn in _partyRail.GetChildren().OfType<PartyPortraitButton>())
        {
            if (btn.MemberId == sourceMemberId)
            {
                btn.SetDragBlocked(DropRejectReason.None);
                continue;
            }
            if (cursedWorn || slot.Immovable)
            {
                btn.SetDragBlocked(DropRejectReason.Unavailable);
                continue;
            }
            if (CombatActive && Page is "inventory" or "character-sheet")
            {
                var u = ActiveBattle?.Units.FirstOrDefault(x => !x.Enemy && x.Id == btn.MemberId);
                if (u is not { Alive: true, Fled: false })
                {
                    btn.SetDragBlocked(DropRejectReason.Unavailable);
                    continue;
                }
            }
            btn.SetDragBlocked(Journal.Vitals.InventoryFor(btn.MemberId).CanAcceptItem(slot));
        }
    }

    private bool _deferLevelUpPopup;
    internal bool SuppressAutoLevelUpPopup { get; set; } = ExplorerPreferences.IsAutomatedCheck;
    internal bool LevelUpPopupEnabled { get => _preferences.LevelUpPopup; set => _preferences.LevelUpPopup = value; }

    internal bool TryShowPendingLevelUps()
    {
        if (_deferLevelUpPopup || SuppressAutoLevelUpPopup || Page != "" || CombatActive || _storySpinning || _radialOpen)
            return false;
        if (!Journal.Vitals.HasPendingLevelUps)
            return false;
        if (_preferences is { LevelUpPopup: false })
        {
            Journal.Vitals.ClearPendingLevelUps();
            return false;
        }
        var notices = Journal.Vitals.DrainLevelUps();
        if (notices.Length == 0) return false;
        OpenLevelUpDialog(notices);
        return true;
    }

    internal void OpenLevelUpDialog(IReadOnlyList<LevelUpNotice> notices, Action? onClose = null)
    {
        if (notices.Count == 0) { onClose?.Invoke(); return; }
        var snapshot = notices.ToArray();
        var (stage, w, h, _) = BeginStoneOverlay(
            "level-up",
            "Level up!",
            Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
            activeRailId: snapshot[0].MemberId,
            showFundsInTopBar: false,
            onResize: () => OpenLevelUpDialog(snapshot, onClose));

        void Dismiss()
        {
            ClosePage();
            onClose?.Invoke();
        }
        _primary = Dismiss;

        int contentH = 0;
        foreach (var n in snapshot)
            contentH += (n.NewApr > n.OldApr ? 104 : 84) + 8;
        contentH = Math.Max(92, contentH + 8);

        int pw = Math.Min(680, w - 40);
        int maxPh = Math.Min(520, h - 32);
        int ph = Math.Clamp(164 + contentH, 272, maxPh);
        int px = (w - pw) / 2;
        int py = (h - ph) / 2;

        var panel = StoneUi.Panel(stage, px, py, pw, ph, inset: false, brass: true);
        panel.Name = "LevelUpPanel";

        var titleLbl = StoneUi.Heading(panel, "Level up!", 20, 14, pw - 40, 30, 21, StoneUi.Amber, HorizontalAlignment.Center);
        titleLbl.Name = "LevelUpHeading";

        string subtitle = snapshot.Length == 1
            ? GameText.F($"{snapshot[0].Name} has grown stronger!")
            : GameText.F($"{snapshot.Length} party members have grown stronger!");
        StoneUi.Body(panel, subtitle, 20, 48, pw - 40, 22, 13, StoneUi.Ivory,
            wrap: false, translate: false, align: HorizontalAlignment.Center, valign: VerticalAlignment.Center);
        StoneUi.Rule(panel, 24, 74, pw - 48, new Color(StoneUi.Amber.R, StoneUi.Amber.G, StoneUi.Amber.B, 0.55f));

        int wellY = 84;
        int wellH = ph - wellY - 66;
        int wellW = pw - 40;
        var well = StoneUi.Well(panel, 20, wellY, wellW, wellH);

        var scroll = Put(well, new ScrollContainer
        {
            Name = "LevelUpScroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto
        }, 8, 8, wellW - 16, wellH - 16);
        StoneUi.StyleScrollBar(scroll);

        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(list);

        int cardW = wellW - 34;
        foreach (var n in snapshot)
        {
            bool aprUp = n.NewApr > n.OldApr;
            int cardH = aprUp ? 102 : 82;
            var card = new Panel
            {
                Name = $"LevelUpCard{n.MemberId}",
                CustomMinimumSize = new Vector2(cardW, cardH),
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            var cardStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.145f, 0.155f, 0.130f, 0.96f),
                BorderColor = aprUp ? StoneUi.Amber : new Color(StoneUi.Brass.R, StoneUi.Brass.G, StoneUi.Brass.B, 0.72f),
                CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4, CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4
            };
            cardStyle.SetBorderWidthAll(aprUp ? 2 : 1);
            card.AddThemeStyleboxOverride("panel", cardStyle);
            list.AddChild(card);

            // Portrait frame honoring New/Classic Portraits mode
            int pFrameW = 60, pFrameH = 64;
            int pY = (cardH - pFrameH) / 2;
            var pFrame = StoneUi.Well(card, 10, pY, pFrameW, pFrameH);
            string pPath = Companion.PortraitPath(Journal.PortraitIndex(n.MemberId), PortraitsRedrawn);
            var pPic = Picture(pFrame, pPath, 3, 3, pFrameW - 6, pFrameH - 6);
            if (n.MemberId == 1 && PortraitsClassic2x && Journal.PortraitIndex(1) == 2)
                pPic.Texture = ClassicPixels.Texture("house", "hero.png");

            int tx = 82;
            int tw = cardW - tx - 14;
            StoneUi.Heading(card, n.Name, tx, 10, tw - 170, 24, 15, StoneUi.Amber, translate: false);

            var lvlPill = new Panel { MouseFilter = MouseFilterEnum.Ignore };
            var lvlStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.24f, 0.20f, 0.10f, 0.95f),
                BorderColor = StoneUi.Amber,
                CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3
            };
            lvlStyle.SetBorderWidthAll(1);
            lvlPill.AddThemeStyleboxOverride("panel", lvlStyle);
            Put(card, lvlPill, cardW - 168, 9, 154, 24);
            var lvlLbl = StoneUi.Body(lvlPill, GameText.F($"Level {n.OldLevel} → {n.NewLevel}"),
                4, 0, 146, 24, 13, StoneUi.Amber, wrap: false, translate: false,
                align: HorizontalAlignment.Center, valign: VerticalAlignment.Center);
            lvlLbl.Name = $"LevelUpRank{n.MemberId}";

            // Gain stat chips
            var gains = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            gains.AddThemeConstantOverride("separation", 8);
            Put(card, gains, tx, 40, tw, 24);

            void AddChip(string text, Color borderCol, Color textCol, string chipName)
            {
                var chip = new PanelContainer { Name = chipName, MouseFilter = MouseFilterEnum.Ignore };
                var st = new StyleBoxFlat
                {
                    BgColor = new Color(0.09f, 0.10f, 0.085f, 0.94f),
                    BorderColor = new Color(borderCol.R, borderCol.G, borderCol.B, 0.65f),
                    ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 2, ContentMarginBottom = 2,
                    CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3
                };
                st.SetBorderWidthAll(1);
                chip.AddThemeStyleboxOverride("panel", st);
                var lbl = new Label
                {
                    Text = text,
                    VerticalAlignment = VerticalAlignment.Center,
                    MouseFilter = MouseFilterEnum.Ignore
                };
                lbl.AddThemeFontSizeOverride("font_size", 12);
                lbl.AddThemeColorOverride("font_color", textCol);
                chip.AddChild(lbl);
                gains.AddChild(chip);
            }

            if (n.HpGain > 0) AddChip($"+{n.HpGain} {GameText.T("HP")}", StoneUi.Good, StoneUi.Good, $"GainHp{n.MemberId}");
            if (n.SpGain > 0) AddChip($"+{n.SpGain} {GameText.T("SP")}", StoneUi.Mana, StoneUi.Mana, $"GainSp{n.MemberId}");
            if (n.SlpGain > 0) AddChip($"+{n.SlpGain} {GameText.T("SLP")}", new Color("#b89ef0"), new Color("#d5c2ff"), $"GainSlp{n.MemberId}");
            if (n.TpGain > 0) AddChip($"+{n.TpGain} {GameText.T("TP")}", StoneUi.Amber, StoneUi.Ivory, $"GainTp{n.MemberId}");

            if (aprUp)
            {
                var aprBar = new Panel { Name = $"LevelUpApr{n.MemberId}", MouseFilter = MouseFilterEnum.Ignore };
                var aprStyle = new StyleBoxFlat
                {
                    BgColor = new Color(0.28f, 0.22f, 0.08f, 0.96f),
                    BorderColor = StoneUi.Amber,
                    CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3
                };
                aprStyle.SetBorderWidthAll(1);
                aprBar.AddThemeStyleboxOverride("panel", aprStyle);
                Put(card, aprBar, tx, 70, tw, 24);
                StoneUi.Body(aprBar, GameText.F($"★ Attacks per round: {n.OldApr} → {n.NewApr}!"),
                    8, 0, tw - 16, 24, 12, StoneUi.Amber, wrap: false, translate: false,
                    align: HorizontalAlignment.Left, valign: VerticalAlignment.Center);
            }
        }

        StoneUi.BarButton(panel, "Continue   ↵", (pw - 216) / 2, ph - 52, 216, 38, Dismiss,
            name: "LevelUpContinue", accent: true);
    }

    internal void RefreshParty()
    {
        if (_partyRail == null || _partyBackdrop == null || _partyStatuses == null) return;
        if (!_dragHooksBound)
        {
            _dragHooksBound = true;
            InventoryCell.DragStarted += BeginItemDrag;
            InventoryCell.DragEnded += EndItemDrag;
            _partyRail.TreeExited += () =>
            {
                InventoryCell.DragStarted -= BeginItemDrag;
                InventoryCell.DragEnded -= EndItemDrag;
                _dragHooksBound = false;
                _activeDragKey = null;
                _activeDragPage = "";
            };
        }
        if (_activeDragKey != null && (Page != _activeDragPage || Page == "" || (_railDropItem == null && _lootSheet is not { IsChest: true })))
        {
            _activeDragKey = null;
            _activeDragPage = "";
        }
        if (!Journal.Party.Contains(_selectedMember)) _selectedMember = 1;
        foreach (Node child in _partyRail.GetChildren()) { _partyRail.RemoveChild(child); child.QueueFree(); }
        foreach (Node child in _partyStatuses.GetChildren()) { _partyStatuses.RemoveChild(child); child.QueueFree(); }

        int count = Journal.Party.Members.Count;
        // Symmetrical gap below flush-top bar (y=26): top gap 10px (y=36), bottom gap 11px (y=589..600) for full 6-party stack.
        int stackHeight = count > 0 ? count * PartyCardHeight + (count - 1) * PartyCardGap : 0;
        _partyBackdrop.Visible = count > 0 || _stoneFullScreen;
        if (_stoneFullScreen)
        {
            float viewH = MathF.Max(600f, GetViewportRect().Size.Y);
            _partyBackdrop.Position = new Vector2(0, 26);
            _partyBackdrop.Size = new Vector2(PartyOverlayMargin, MathF.Max(stackHeight + 20, viewH - 26));
            _stoneRailBackdropStyle ??= new StyleBoxFlat
            {
                BgColor = new Color("#272922"),
                BorderColor = new Color("#6e705c"),
                BorderWidthRight = 2
            };
            _partyBackdrop.AddThemeStyleboxOverride("panel", _stoneRailBackdropStyle);
        }
        else
        {
            _partyBackdrop.Position = new Vector2(0, PartyTopMargin - 2);
            _partyBackdrop.Size = new Vector2(PartyBackdropWidth, stackHeight + 4);
            _hudRailBackdropStyle ??= new StyleBoxFlat
            {
                BgColor = new Color(0.035f, 0.040f, 0.048f, 0.50f),
                BorderColor = new Color(0.68f, 0.61f, 0.45f, 0.24f),
                BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1, BorderWidthLeft = 0,
                CornerRadiusTopRight = 6, CornerRadiusBottomRight = 6
            };
            _partyBackdrop.AddThemeStyleboxOverride("panel", _hudRailBackdropStyle);
        }
        int activeId = _railActiveOverride ?? _selectedMember;
        bool inCombatScreen = CombatActive && Page == "combat" && ActiveBattle != null;
        _partyRail.Position = new Vector2(0, PartyTopMargin);
        _partyRail.Size = new Vector2(PartyOverlayMargin, Math.Max(1, stackHeight));
        // Keep status badges visible alongside portraits in both exploration and all full-screen Dusk Stone overlays
        // (Camp, Inventory, Trade, Field Magic, Combat, Menu, etc.), docked cleanly in the 16px rail-to-panel channel (69..83).
        _partyStatuses.Position = new Vector2(_stoneFullScreen ? PartyCardWidth + 3 : PartyBackdropWidth + 2, PartyTopMargin);
        _partyStatuses.Size = new Vector2(36, Math.Max(1, stackHeight));
        _partyStatuses.Visible = count > 0 && Page is not ("game-over" or "campaign-ending" or "drowned" or "campaign-complete");
        if (_stoneFullScreen && _partyStatuses.GetParent() == this)
            MoveChild(_partyStatuses, GetChildCount() - 1);
        int row = 0;
        foreach (int id in Journal.Party.Members)
        {
            var member = Journal.Party.Describe(id);
            var vitals = Journal.Vitals.Current(id);
            var combatUnit = CombatActive && ActiveBattle != null
                ? ActiveBattle.Units.FirstOrDefault(u => !u.Enemy && u.Id == id)
                : null;
            int dispHp = combatUnit != null ? (inCombatScreen ? DisplayUnit(combatUnit).Hp : combatUnit.Hp) : vitals.Hp;
            int dispMaxHp = combatUnit?.MaxHp ?? Journal.Vitals.MaxHp(id);
            int dispSp = combatUnit?.Sp ?? vitals.Sp;
            int dispMaxSp = combatUnit?.MaxSp ?? Journal.Vitals.MaxSp(id);
            var dispCond = combatUnit?.Conditions ?? vitals.Conditions;
            bool fled = combatUnit != null && (inCombatScreen ? HasFled(combatUnit) : combatUnit.Fled);
            bool deadInBattle = combatUnit != null && dispHp == 0;
            bool isDead = combatUnit != null
                ? dispHp <= 0 || (!Playback && (dispCond & (CombatCondition.DeadCorpse | CombatCondition.DeadAshes | CombatCondition.DeadDust)) != 0)
                : Journal.IsMemberDead(id);
            bool selected = id == activeId;
            string? dimReason = _stoneFullScreen ? _railDimReason?.Invoke(id) : null;
            bool dimmed = dimReason != null || (combatUnit != null && (deadInBattle || fled)) || (combatUnit == null && isDead);
            bool overloaded = !CombatActive && Journal.Vitals.CarriedWeightOf(id) > Journal.Vitals.WeightLimitOf(id);
            int cardY = row++ * (PartyCardHeight + PartyCardGap);

            bool combatCanTarget = inCombatScreen && combatUnit != null && combatUnit.Alive && CanCommand && !_spellList && (
                _blinkSource == -1 && ActiveBattle!.CanBlinkMember(combatUnit.Cell) ||
                _picking == CombatOrderKind.Cast && _fighter != null && ActiveBattle!.CanOrder(_fighter, CombatOrderKind.Cast, combatUnit.Cell, _spell));

            bool combatCanDropTarget = !CombatActive || combatUnit is { Alive: true, Fled: false };
            var button = Put(_partyRail, new PartyPortraitButton
            {
                Name = inCombatScreen ? "Fighter" + id : "PartyPortrait" + id,
                MemberId = id,
                FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = dimmed && !combatCanTarget ? CursorShape.Arrow : CursorShape.PointingHand,
                Disabled = inCombatScreen && (!CanCommand || combatUnit == null || !combatUnit.Alive),
                CanDropStock = () => _lootSheet is { IsChest: true },
                DropStock = index =>
                {
                    EndItemDrag();
                    if (_lootSheet is not { IsChest: true } sheet) return;
                    SelectMember(id);
                    sheet.LootSlotTo(index, Journal.Vitals.InventoryFor(id));
                },
                CanDropItem = () => _railDropItem != null && id != activeId && combatCanDropTarget,
                DropItem = key => { EndItemDrag(); _railDropItem?.Invoke(id, key); },
                OnDragEnded = EndItemDrag
            }, 2, cardY, PartyCardWidth, PartyCardHeight);

            bool pickingItemTarget = _inventorySheet is { IsChoosingTarget: true };
            string extraTip = "";
            if (dimReason != null) extraTip += "\n" + dimReason;
            if (overloaded) extraTip += "\n" + GameText.T("Overloaded");
            if (dispCond != CombatCondition.None) extraTip += "\n" + GameText.Conditions(dispCond);
            if (inCombatScreen && combatUnit != null)
            {
                string order = fled ? "Escaped" : combatUnit.Order?.Kind.ToString() ?? "No order";
                string health = GameText.F($"HP {dispHp}/{dispMaxHp}");
                string tail = combatCanTarget
                    ? "\n" + GameText.T("Click to target")
                    : CanCommand && combatUnit.Alive ? "\n" + GameText.T("Right-click for inventory") : "";
                button.TooltipText = $"{member.Title}   {health}   SP {dispSp}/{dispMaxSp}\n{GameText.T(order)}{tail}{extraTip}";
            }
            else
            {
                bool canDropToPortrait = (_railDropItem != null && !selected) || _lootSheet is { IsChest: true };
                string campInvTip = Page == "camp" ? "\n" + GameText.T("Right-click for inventory") : "";
                button.TooltipText = (_pickingTalkTarget && id != 1
                    ? member.Title + GameText.T(" · Click to talk")
                    : pickingItemTarget ? member.Title + GameText.T(" · Click to use item")
                    : _stoneFullScreen && canDropToPortrait ? member.Title + GameText.T(" · Select or drop items here")
                    : _stoneFullScreen ? member.Title
                    : member.Title + GameText.T(" · Select\nRight-click while exploring to open pack")) + campInvTip + extraTip;
            }

            bool talkGlow = (_pickingTalkTarget && id != 1) || pickingItemTarget || combatCanTarget;
            var normalCard = MakePortraitCardStyle(
                talkGlow ? new Color(0.24f, 0.21f, 0.12f, 0.78f)
                    : selected ? new Color(0.24f, 0.20f, 0.11f, _stoneFullScreen ? 0.92f : 0.72f)
                    : dimmed ? new Color(0.11f, 0.12f, 0.10f, 0.78f)
                    : _stoneFullScreen ? new Color(0.19f, 0.20f, 0.17f, 0.90f)
                    : new Color(0.06f, 0.065f, 0.075f, 0.45f),
                talkGlow || selected ? StoneUi.Amber : dimmed ? new Color(0.36f, 0.37f, 0.32f, 0.75f)
                    : overloaded ? new Color("#d87c5a") : new Color(0.68f, 0.61f, 0.45f, _stoneFullScreen ? 0.64f : 0.48f),
                talkGlow || selected ? 2 : 1);
            var hoverCard = MakePortraitCardStyle(
                dimmed ? new Color(0.14f, 0.15f, 0.12f, 0.84f) : new Color(0.28f, 0.24f, 0.14f, 0.92f),
                dimmed ? new Color(0.50f, 0.50f, 0.44f, 0.80f) : StoneUi.Amber, talkGlow || selected ? 2 : 1);
            var pressedCard = MakePortraitCardStyle(
                new Color(0.12f, 0.11f, 0.09f, 0.92f), StoneUi.Amber, 2);

            button.AddThemeStyleboxOverride("normal", normalCard);
            button.AddThemeStyleboxOverride("hover", hoverCard);
            button.AddThemeStyleboxOverride("pressed", pressedCard);
            button.AddThemeStyleboxOverride("disabled", normalCard);
            button.AddThemeStyleboxOverride("focus", StoneUi.EmptyStyle);

            button.Pressed += () =>
            {
                if (_pickingTalkTarget)
                {
                    if (id != 1) { _pickingTalkTarget = false; RefreshParty(); TalkTo(-id); }
                    else Notify("Choose a companion to speak with.");
                    return;
                }
                if (_railPick != null)
                {
                    _railPick(id);
                    return;
                }
                if (Page != "" && _lootSheet == null) return;
                SelectMember(id);
                _lootSheet?.ReceiveWith(Journal.Vitals.InventoryFor(id));
            };
            button.GuiInput += ev =>
            {
                if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
                {
                    if (Page == "")
                    {
                        button.AcceptEvent();
                        OpenMemberInventory(id);
                    }
                    else if (Page == "camp")
                    {
                        button.AcceptEvent();
                        OpenCampInventory(id);
                    }
                    else if (inCombatScreen && CanCommand && !_spellList && combatUnit is { Alive: true })
                    {
                        button.AcceptEvent();
                        StopAutoBattle();
                        OpenMemberInventory(id);
                    }
                }
            };

            // Tiny crisp nameplate along the top of the card (pixel-centered, clipped so it never touches portrait)
            Put(button, new PortraitNameplate(member.Title, selected ? StoneUi.Amber : dimmed ? StoneUi.Muted : Paper) {
                ClipContents = true,
                MouseFilter = MouseFilterEnum.Ignore
            }, 3, 2, PartyCardWidth - 6, 11);

            // Larger vertical portrait (52x53 matching natural 32:34 ratio cleanly)
            string portraitPath = isDead
                ? Companion.DeadPortraitPath(PortraitsRedrawn)
                : Companion.PortraitPath(Journal.PortraitIndex(id), PortraitsRedrawn);
            var portrait = Picture(button, portraitPath, 7, 14, 52, 53);
            if (!isDead && id == 1 && PortraitsClassic2x && Journal.PortraitIndex(1) == 2)
                portrait.Texture = ClassicPixels.Texture("house", "hero.png");
            if (dimmed && !isDead)
                portrait.Modulate = new Color(0.46f, 0.46f, 0.44f, 0.85f);

            if (dimReason is { Length: > 0 })
            {
                var badge = Put(button, new ColorRect { Color = new Color(0.08f, 0.09f, 0.07f, 0.86f), MouseFilter = MouseFilterEnum.Ignore }, 4, 49, PartyCardWidth - 8, 16);
                var bl = Put(badge, new Label
                {
                    Text = dimReason,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    ClipText = true,
                    MouseFilter = MouseFilterEnum.Ignore
                }, 0, 0, PartyCardWidth - 8, 16);
                bl.AddThemeFontSizeOverride("font_size", 9);
                bl.AddThemeColorOverride("font_color", StoneUi.Amber);
            }
            else if (inCombatScreen && combatUnit is { Alive: true, Order: not null })
            {
                // Tiny crisp amber order badge at bottom-right of portrait during combat so ready fighters stand out!
                string tag = combatUnit.Order.Kind switch
                {
                    CombatOrderKind.Attack => "ATK",
                    CombatOrderKind.Cast => "MAG",
                    CombatOrderKind.Move => "MOV",
                    CombatOrderKind.Parry => "PAR",
                    CombatOrderKind.Flee => "RUN",
                    _ => ""
                };
                if (tag.Length > 0)
                {
                    var badge = Put(button, new ColorRect { Color = new Color(0.08f, 0.08f, 0.06f, 0.92f), MouseFilter = MouseFilterEnum.Ignore }, PartyCardWidth - 30, 55, 26, 12);
                    var bl = Put(badge, new Label
                    {
                        Text = GameText.T(tag),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        MouseFilter = MouseFilterEnum.Ignore
                    }, 0, 0, 26, 12);
                    bl.AddThemeFontSizeOverride("font_size", 8);
                    bl.AddThemeColorOverride("font_color", StoneUi.Amber);
                }
            }

            button.AttachDragBlockOverlay();

            var statuses = CollectMemberStatuses(dispCond, overloaded);
            if (selected && _stoneFullScreen && statuses.Count < 2)
            {
                Put(_partyRail, new ActiveRailPointer { MouseFilter = MouseFilterEnum.Ignore }, PartyCardWidth + 1, cardY + 34, 7, 18);
            }

            // Thin crisp LP & SP bars right underneath portrait with mathematically centered outlined numbers!
            Put(button, new SlimMeter(dispHp, dispMaxHp,
                new Color("#241212"), new Color("#b83e35"), $"{dispHp}/{dispMaxHp}", dimmed: false) {
                MouseFilter = MouseFilterEnum.Ignore
            }, 3, 68, PartyCardWidth - 6, 9);
            Put(button, new SlimMeter(dispSp, dispMaxSp,
                new Color("#111b24"), new Color("#367ba6"), dispMaxSp > 0 ? $"{dispSp}/{dispMaxSp}" : "—", dimmed: dispMaxSp == 0) {
                MouseFilter = MouseFilterEnum.Ignore
            }, 3, 78, PartyCardWidth - 6, 9);

            // Free-floating status effect icons stacked vertically along the right edge of each portrait
            int perCol = _stoneFullScreen ? 5 : 4;
            int baseY = _stoneFullScreen && statuses.Count >= 5 ? 5 : 14;
            for (int s = 0; s < statuses.Count; s++)
            {
                int col = s / perCol;
                int srow = s % perCol;
                var badge = Put(_partyStatuses, new StatusBadge(statuses[s].Kind) {
                    Name = $"Status_{id}_{statuses[s].Kind}",
                    TooltipText = statuses[s].Tip,
                    MouseFilter = MouseFilterEnum.Stop
                }, col * 16, cardY + baseY + srow * 16, 14, 14);
                _ = badge;
            }
        }
        if (_activeDragKey != null) ApplyDragPortraitMarkers(_activeDragKey);
    }

    private static StyleBoxFlat MakePortraitCardStyle(Color bg, Color border, int borderW)
    {
        var key = (bg.ToRgba32(), border.ToRgba32(), borderW);
        if (PortraitCardStyles.TryGetValue(key, out var cached)) return cached;
        var sb = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        sb.SetBorderWidthAll(borderW);
        sb.SetCornerRadiusAll(4);
        PortraitCardStyles[key] = sb;
        return sb;
    }

    private sealed partial class ActiveRailPointer : Control
    {
        public override void _Draw()
        {
            DrawColoredPolygon([new(0, 1), new(Size.X, Size.Y * 0.5f), new(0, Size.Y - 1)], StoneUi.Amber);
            DrawPolyline([new(0, 1), new(Size.X, Size.Y * 0.5f), new(0, Size.Y - 1)], StoneUi.OuterRim, 1f);
        }
    }

    private sealed partial class PortraitNameplate : Control
    {
        private readonly string _text;
        private readonly Color _color;
        public PortraitNameplate(string text, Color color) { _text = text; _color = color; }

        public override void _Draw()
        {
            var font = ThemeDB.FallbackFont;
            const int fontSize = 9;
            float baseline = Size.Y * 0.5f + font.GetAscent(fontSize) * 0.34f;
            DrawStringOutline(font, new Vector2(0, baseline), _text, HorizontalAlignment.Center, Size.X, fontSize, 2, new Color(0f, 0f, 0f, 0.90f));
            DrawString(font, new Vector2(0, baseline), _text, HorizontalAlignment.Center, Size.X, fontSize, _color);
        }
    }

    private sealed partial class SlimMeter : Control
    {
        private readonly int _value;
        private readonly int _max;
        private readonly Color _trackColor;
        private readonly Color _fillColor;
        private readonly string _text;
        private readonly bool _dimmed;

        public SlimMeter(int value, int max, Color trackColor, Color fillColor, string text, bool dimmed)
        {
            _value = value; _max = max; _trackColor = trackColor; _fillColor = fillColor; _text = text; _dimmed = dimmed;
        }

        public override void _Draw()
        {
            DrawRect(new Rect2(0, 0, Size.X, Size.Y), _trackColor);
            if (_max > 0)
            {
                float fillW = Math.Clamp(Size.X * (_value / (float)_max), 0f, Size.X);
                if (fillW > 0.5f)
                    DrawRect(new Rect2(0, 0, fillW, Size.Y), _fillColor);
            }
            var font = ThemeDB.FallbackFont;
            const int fontSize = 8;
            float baseline = Size.Y * 0.5f + font.GetAscent(fontSize) * 0.37f;
            var fg = _dimmed ? new Color(0.62f, 0.66f, 0.70f, 0.62f) : new Color(0.98f, 0.96f, 0.91f, 0.98f);
            DrawStringOutline(font, new Vector2(0, baseline), _text, HorizontalAlignment.Center, Size.X, fontSize, 2, new Color(0f, 0f, 0f, 0.95f));
            DrawString(font, new Vector2(0, baseline), _text, HorizontalAlignment.Center, Size.X, fontSize, fg);
        }
    }

    private sealed partial class StatusBadge : Control
    {
        private readonly string _kind;
        public StatusBadge(string kind) => _kind = kind;

        public override void _Draw()
        {
            var (bg, fg) = _kind switch
            {
                "poison"     => (new Color(0.09f, 0.27f, 0.12f, 0.92f), new Color(0.46f, 0.93f, 0.44f)),
                "confused"   => (new Color(0.25f, 0.10f, 0.33f, 0.92f), new Color(0.84f, 0.57f, 1.00f)),
                "exhausted"  => (new Color(0.27f, 0.21f, 0.08f, 0.92f), new Color(0.96f, 0.83f, 0.45f)),
                "overloaded" => (new Color(0.32f, 0.15f, 0.07f, 0.92f), new Color(0.96f, 0.60f, 0.36f)),
                "blind"      => (new Color(0.17f, 0.18f, 0.21f, 0.92f), new Color(0.78f, 0.82f, 0.88f)),
                "disease"    => (new Color(0.24f, 0.25f, 0.09f, 0.92f), new Color(0.80f, 0.88f, 0.38f)),
                "sleep"      => (new Color(0.10f, 0.18f, 0.32f, 0.92f), new Color(0.54f, 0.78f, 1.00f)),
                "petrified"  => (new Color(0.22f, 0.22f, 0.24f, 0.92f), new Color(0.78f, 0.78f, 0.80f)),
                "dead"       => (new Color(0.28f, 0.07f, 0.07f, 0.94f), new Color(0.95f, 0.82f, 0.78f)),
                "panic" or "fleeing" => (new Color(0.32f, 0.12f, 0.09f, 0.92f), new Color(1.00f, 0.66f, 0.32f)),
                "lamed"      => (new Color(0.18f, 0.24f, 0.28f, 0.92f), new Color(0.60f, 0.86f, 0.96f)),
                "drugged"    => (new Color(0.28f, 0.12f, 0.26f, 0.92f), new Color(0.96f, 0.56f, 0.86f)),
                _            => (new Color(0.20f, 0.19f, 0.15f, 0.92f), new Color(0.92f, 0.85f, 0.68f)),
            };

            var center = Size * 0.5f;
            float r = MathF.Min(Size.X, Size.Y) * 0.5f - 0.5f;
            DrawCircle(center, r + 0.8f, new Color(0.05f, 0.06f, 0.05f, 0.94f));
            DrawCircle(center, r, bg);
            DrawArc(center, r, 0, Mathf.Tau, 24, fg, 1.1f, true);

            var font = ThemeDB.FallbackFont;
            switch (_kind)
            {
                case "poison":
                    DrawColoredPolygon([
                        new(center.X, center.Y - 4f),
                        new(center.X + 3.2f, center.Y + 1.2f),
                        new(center.X, center.Y + 4.2f),
                        new(center.X - 3.2f, center.Y + 1.2f)
                    ], fg);
                    break;
                case "exhausted":
                    DrawString(font, new Vector2(0, center.Y + 3f), "zZ", HorizontalAlignment.Center, Size.X, 7, fg);
                    break;
                case "overloaded":
                    DrawColoredPolygon([
                        new(center.X - 2.6f, center.Y - 1.5f),
                        new(center.X + 2.6f, center.Y - 1.5f),
                        new(center.X + 3.8f, center.Y + 3.6f),
                        new(center.X - 3.8f, center.Y + 3.6f)
                    ], fg);
                    DrawArc(new Vector2(center.X, center.Y - 2f), 2f, Mathf.Pi, Mathf.Tau, 10, fg, 1.1f, true);
                    break;
                case "confused":
                    DrawString(font, new Vector2(0, center.Y + 3.2f), "?", HorizontalAlignment.Center, Size.X, 9, fg);
                    break;
                case "blind":
                    DrawArc(center, 3.3f, 0, Mathf.Tau, 12, fg, 1.0f, true);
                    DrawLine(new Vector2(center.X - 3.6f, center.Y + 3.6f), new Vector2(center.X + 3.6f, center.Y - 3.6f), new Color(1f, 0.45f, 0.40f), 1.3f, true);
                    break;
                case "sleep":
                    DrawCircle(center, 3.3f, fg);
                    DrawCircle(center + new Vector2(1.8f, -1.2f), 2.8f, bg);
                    break;
                case "disease":
                    DrawCircle(center + new Vector2(-1.8f, -1.6f), 1.6f, fg);
                    DrawCircle(center + new Vector2(2.0f, 0.2f), 1.6f, fg);
                    DrawCircle(center + new Vector2(-0.8f, 2.2f), 1.4f, fg);
                    break;
                case "dead":
                    DrawString(font, new Vector2(0, center.Y + 3.2f), "†", HorizontalAlignment.Center, Size.X, 10, fg);
                    break;
                case "petrified":
                    DrawRect(new Rect2(center.X - 3f, center.Y - 3f, 6f, 6f), fg);
                    break;
                case "lamed":
                    // Distinct cracked-step / chain glyph for Lamed (Hinkend)
                    DrawLine(new Vector2(center.X - 2.4f, center.Y - 3.6f), new Vector2(center.X - 0.6f, center.Y + 2.8f), fg, 1.4f, true);
                    DrawLine(new Vector2(center.X - 0.6f, center.Y + 2.8f), new Vector2(center.X + 3.2f, center.Y + 2.8f), fg, 1.4f, true);
                    DrawLine(new Vector2(center.X - 3.0f, center.Y + 0.6f), new Vector2(center.X + 2.6f, center.Y - 1.8f), new Color(1f, 0.56f, 0.36f), 1.2f, true);
                    break;
                case "panic":
                case "fleeing":
                    DrawString(font, new Vector2(0, center.Y + 3.2f), "»", HorizontalAlignment.Center, Size.X, 10, fg);
                    break;
                case "drugged":
                    DrawArc(center, 3.0f, 0.4f, Mathf.Tau - 0.8f, 14, fg, 1.2f, true);
                    DrawCircle(center, 1.1f, fg);
                    break;
                case "aging":
                    DrawLine(new Vector2(center.X - 2.6f, center.Y - 3.2f), new Vector2(center.X + 2.6f, center.Y - 3.2f), fg, 1.1f, true);
                    DrawLine(new Vector2(center.X - 2.6f, center.Y + 3.2f), new Vector2(center.X + 2.6f, center.Y + 3.2f), fg, 1.1f, true);
                    DrawLine(new Vector2(center.X - 2.2f, center.Y - 3.0f), new Vector2(center.X + 2.2f, center.Y + 3.0f), fg, 1.0f, true);
                    DrawLine(new Vector2(center.X + 2.2f, center.Y - 3.0f), new Vector2(center.X - 2.2f, center.Y + 3.0f), fg, 1.0f, true);
                    break;
                default:
                    DrawString(font, new Vector2(0, center.Y + 3.2f), "!", HorizontalAlignment.Center, Size.X, 9, fg);
                    break;
            }
        }
    }

    internal string MemberPortrait(int id, bool redrawn) => Journal.MemberPortrait(id, redrawn);

    private void OpenParty()
    {
        var (stage, w, h, hover) = BeginStoneOverlay(
            "party",
            "Travelling companions",
            Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
            onRailPick: id => SelectMember(id),
            activeRailId: SelectedMemberId,
            onResize: OpenParty);

        const int pad = 10;
        int pw = w - pad * 2, ph = h - pad * 2;
        var panel = StoneUi.Panel(stage, pad, pad, pw, ph, inset: false, brass: true);
        StoneUi.Heading(panel, "Travelling companions", 20, 14, pw - 40, 26, 14, StoneUi.Amber);
        StoneUi.Rule(panel, 20, 48, pw - 40);

        int cardGap = 12;
        int cardW = (pw - 40 - cardGap) / 2;
        int cardH = Math.Clamp((ph - 134 - cardGap * 2) / 3, 96, 118);

        for (int i = 0; i < Journal.Party.Members.Count; i++)
        {
            int id = Journal.Party.Members[i];
            int cx = 20 + (i % 2) * (cardW + cardGap);
            int cy = 60 + (i / 2) * (cardH + cardGap);
            var p = Journal.Party.Describe(id);
            var card = StoneUi.Well(panel, cx, cy, cardW, cardH);
            if (id == SelectedMemberId) card.AmberGlow = true;

            int pSize = Math.Min(cardH - 22, 74);
            Picture(card, MemberPortrait(id, PortraitsRedrawn), 10, (cardH - pSize) / 2, (int)(pSize * 0.85f), pSize);
            int tx = (int)(pSize * 0.85f) + 22;
            int tw = cardW - tx - (id != 1 ? 94 : 14);
            StoneUi.Heading(card, p.Title, tx, 10, tw, 22, 14, StoneUi.Amber, translate: false);
            StoneUi.Body(card, GameText.F($"{GameText.T(p.Vocation)} · Level {Journal.Vitals.Level(id)}"), tx, 36, tw, 20, 13, StoneUi.Ivory, wrap: false, translate: false);
            var vitals = Journal.Vitals.Current(id);
            int maxHp = Journal.Vitals.MaxHp(id), maxSp = Journal.Vitals.MaxSp(id);
            StoneUi.Body(card, GameText.F($"HP {Math.Min(vitals.Hp, maxHp)}/{maxHp}    SP {Math.Min(vitals.Sp, maxSp)}/{maxSp}"), tx, 60, tw, 20, 12, StoneUi.Muted, wrap: false, translate: false);
            if (vitals is { BattleExperience: > 0 })
                StoneUi.Body(card, GameText.F($"Battle XP  {vitals.BattleExperience}"), tx, 80, tw, 18, 11, StoneUi.Sage, wrap: false, translate: false);
            if (id != 1)
                StoneUi.BarButton(card, "Talk", cardW - 86, (cardH - 34) / 2, 74, 34, () => TalkTo(-id), accent: true);
        }

        StoneUi.ActionTile(panel, pw - 98, ph - 64, 82, 52, StoneUi.UiIcon("exit"),
            "Return", ReturnFromMenuPage, hover, name: "Leave", shortcut: "Esc");
    }

    private void MembershipChoice()
    {
        AcknowledgeReply();
        int id = -_speaker;
        bool member = Journal.Party.Contains(id);
        Dialogue.Reply reply;
        if (member && WorldAtlas.Find(MapId)?.World != "Lyramion")
            reply = new("Your companion cannot return home from this moon.", [], () => { });
        else reply = _dialogue.Resolve(Journal, _speaker, member ? "LeaveParty" : "JoinParty");
        PresentReply("party-reply", reply, "Continue", () => { AcknowledgeReply(); ClosePage(); });
    }

    private void UpdateCompanionLocation(int id, bool wasMember)
    {
        bool member = Journal.Party.Contains(id);
        if (member == wasMember) return;
        if (member)
        {
            var actor = WorldAtlas.Map(MapId).Characters.FirstOrDefault(c => c.Type == "PartyMember" && !c.Popup && c.ActorId == id);
            if (actor != null) Journal.Events.SetCharacterBit((MapId - 1) * 32 + actor.Slot - 1, true);
        }
        else Journal.Events.SetCharacterBit(PartyRoster.Get(id).HomeBit, false);
        RefreshParty();
    }

    private void OpenTalkPick(FieldAction[] nearbyTalk, Action? onCancel = null)
    {
        BeginOverlay("talk-pick");
        _pickingTalkTarget = true;
        var veil = _veil!;
        veil.OffsetLeft = PartyOverlayMargin;
        var panel = StoneUi.Panel(_overlay!, 230, 185, 500, 216, inset: false, brass: true);
        StoneUi.Heading(panel, "Talk", 22, 16, 456, 26, 14, StoneUi.Amber);
        StoneUi.Rule(panel, 22, 48, 456);
        StoneUi.Body(panel, "Click a companion portrait on the left to talk or transfer gold & rations.", 22, 60, 456, 54, 13, StoneUi.Ivory);
        int y = 126;
        if (nearbyTalk.Length == 1)
        {
            StoneUi.BarButton(panel, nearbyTalk[0].Label, 22, y, 220, 36, () => { _pickingTalkTarget = false; RefreshParty(); ClosePage(); nearbyTalk[0].Apply(); }, name: "TalkWorldAction", accent: true);
        }
        else if (nearbyTalk.Length > 1)
        {
            StoneUi.BarButton(panel, "Speak to person ahead", 22, y, 240, 36, () => { _pickingTalkTarget = false; RefreshParty(); ClosePage(); OpenFacingContext(); }, name: "TalkWorldAction", accent: true);
        }
        void CancelTalkPick()
        {
            _pickingTalkTarget = false;
            RefreshParty();
            if (onCancel != null) onCancel();
            else ClosePage();
        }
        _subEscape = () => { CancelTalkPick(); return true; };
        StoneUi.BarButton(panel, "Cancel   Esc", 324, 162, 154, 36, CancelTalkPick, name: "TalkPickCancel");
        RefreshParty();
    }
}

internal partial class PartyPortraitButton : Button
{
    internal int MemberId;
    internal Func<bool>? CanDropStock;
    internal Action<int>? DropStock;
    internal Func<bool>? CanDropItem;
    internal Action<string>? DropItem;
    internal Action? OnDragEnded;
    Control? _dragBlockOverlay;
    Label? _dragBlockLabel;
    internal DropRejectReason DragBlockReason { get; private set; }

    internal void AttachDragBlockOverlay()
    {
        var overlay = Put(this, new Control
        {
            Name = "DragBlockOverlay" + MemberId,
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        }, 7, 14, 52, 53);
        Put(overlay, new ColorRect
        {
            Color = new Color(0.28f, 0.05f, 0.05f, 0.64f),
            MouseFilter = MouseFilterEnum.Ignore
        }, 0, 0, 52, 53);
        var pill = Put(overlay, new Panel { MouseFilter = MouseFilterEnum.Ignore }, 2, 18, 48, 17);
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.11f, 0.07f, 0.07f, 0.94f),
            BorderColor = new Color("#e06c60"),
            CornerRadiusTopLeft = 2,
            CornerRadiusTopRight = 2,
            CornerRadiusBottomLeft = 2,
            CornerRadiusBottomRight = 2
        };
        style.SetBorderWidthAll(1);
        pill.AddThemeStyleboxOverride("panel", style);
        var lbl = Put(pill, new Label
        {
            Name = "DragBlockLabel" + MemberId,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            ClipText = true,
            MouseFilter = MouseFilterEnum.Ignore
        }, 1, 0, 46, 17);
        lbl.AddThemeFontSizeOverride("font_size", 9);
        lbl.AddThemeColorOverride("font_color", new Color("#ffd6cf"));
        _dragBlockOverlay = overlay;
        _dragBlockLabel = lbl;
    }

    internal void SetDragBlocked(DropRejectReason reason)
    {
        DragBlockReason = reason;
        if (_dragBlockOverlay == null || !GodotObject.IsInstanceValid(_dragBlockOverlay)) return;
        _dragBlockOverlay.Visible = reason != DropRejectReason.None;
        if (_dragBlockLabel != null && GodotObject.IsInstanceValid(_dragBlockLabel) && reason != DropRejectReason.None)
        {
            _dragBlockLabel.Text = reason switch
            {
                DropRejectReason.Full => GameText.T("FULL"),
                DropRejectReason.TooHeavy => GameText.T("HEAVY"),
                _ => "×"
            };
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationDragEnd)
            OnDragEnded?.Invoke();
    }

    private static bool TryParseStockSlot(Variant data, out int index)
    {
        index = -1;
        if (data.VariantType == Variant.Type.String)
        {
            string s = data.AsString();
            return s.StartsWith("Stock", StringComparison.Ordinal) && int.TryParse(s[5..], out index) && index >= 0;
        }
        if (data.VariantType == Variant.Type.Int)
        {
            index = data.AsInt32();
            return index >= 0;
        }
        return false;
    }

    private static bool TryParsePackItem(Variant data, out string key)
    {
        key = "";
        if (data.VariantType != Variant.Type.String) return false;
        string s = data.AsString();
        if (s.StartsWith("Bag", StringComparison.Ordinal) ||
            s.StartsWith("Worn", StringComparison.Ordinal) ||
            s.StartsWith("CampSlot", StringComparison.Ordinal))
        {
            key = s;
            return true;
        }
        return false;
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) =>
        (CanDropStock?.Invoke() == true && TryParseStockSlot(data, out _)) ||
        (CanDropItem?.Invoke() == true && TryParsePackItem(data, out _));

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        if (CanDropStock?.Invoke() == true && TryParseStockSlot(data, out int index))
            DropStock?.Invoke(index);
        else if (CanDropItem?.Invoke() == true && TryParsePackItem(data, out string key))
            DropItem?.Invoke(key);
    }
}
