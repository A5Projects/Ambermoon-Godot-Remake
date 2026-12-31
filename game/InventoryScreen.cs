using System;
using System.Linq;
using Godot;

internal sealed partial class InventoryScreen
{
    private readonly Control _parent;
    private readonly InventoryState _state;
    private readonly bool _redrawn;
    private readonly Action _close;
    private readonly Quest? _journey;
    private readonly int _mapId;
    readonly Action<int, bool>? _openMember;
    readonly bool _characterTab;
    readonly Action<Func<bool>?>? _setSubEscape;
    readonly StoneHoverHost? _hoverHost;
    readonly Action? _onChanged;
    readonly bool _inCombat;
    readonly Action<int, bool, int>? _onCombatUseItem;
    private Control? _sheet;
    private bool _worn, _reading, _attributes, _chooseMemberWorn, _droppingFunds, _dropGold = true;
    private int _selected = -1, _row, _chooseMemberSlot = -1, _confirmDropSlot = -1, _dropAmount = 10;
    private string _message = "";
    internal bool IsChoosingTarget => _chooseMemberSlot >= 0;

    private InventoryScreen(Control parent, InventoryState state, bool redrawn, Action close, Quest? journey,
        int mapId, Action<int, bool>? openMember, bool sheet, Action<Func<bool>?>? setSubEscape,
        StoneHoverHost? hoverHost, Action? onChanged, bool inCombat, Action<int, bool, int>? onCombatUseItem) =>
        (_parent, _state, _redrawn, _close, _journey, _mapId, _openMember, _characterTab, _setSubEscape, _hoverHost, _onChanged, _inCombat, _onCombatUseItem) =
        (parent, state, redrawn, close, journey, mapId, openMember, sheet, setSubEscape, hoverHost, onChanged, inCombat, onCombatUseItem);

    internal static InventoryScreen Open(Control parent, InventoryState state, bool redrawn, Action close,
        Quest? journey = null, int mapId = 0, Action<int, bool>? openMember = null, bool sheet = false,
        Action<Func<bool>?>? setSubEscape = null, StoneHoverHost? hoverHost = null, Action? onChanged = null,
        bool inCombat = false, Action<int, bool, int>? onCombatUseItem = null)
    {
        var screen = new InventoryScreen(parent, state, redrawn, close, journey, mapId, openMember, sheet, setSubEscape, hoverHost, onChanged, inCombat, onCombatUseItem);
        screen.Render();
        return screen;
    }

    private bool IsCombatUsable(ItemDefinition def, InventorySlot slot)
    {
        if (slot.Empty || (slot.Flags & 2) != 0) return false;
        if (slot.Charges <= 0 && !def.Stackable) return false;
        if (!Enum.TryParse<CombatItemClass>(_state.Owner.Vocation, out var voc) || (def.Classes & (1 << (int)voc)) == 0)
            return false;
        return CombatBattle.Spellbook.TryGetValue(PartyVitals.ItemSpell(def), out var sp) && sp.Battle;
    }

    internal void Refit() => Render();

    internal void TransferItemTo(int targetMemberId, string key)
    {
        if (_journey == null || targetMemberId == _state.OwnerId) return;
        bool worn = key.StartsWith("Worn", StringComparison.Ordinal);
        if (!int.TryParse(key[(worn ? 4 : 3)..], out int slot)) return;
        _confirmDropSlot = -1;
        _droppingFunds = false;
        _message = _state.GiveTo(_journey.Vitals.InventoryFor(targetMemberId), worn, slot);
        _onChanged?.Invoke();
        Render();
    }

    private InventorySlot Selected => _selected < 0 ? default : (_worn ? _state.Worn : _state.Bag)[_selected];

    private void Pick(bool worn, int index)
    {
        _worn = worn;
        _selected = index;
        _reading = false;
        _chooseMemberSlot = -1;
        _confirmDropSlot = -1;
        _droppingFunds = false;
        _message = "";
        Render();
    }

    private void Scroll(int amount)
    {
        _row = Math.Clamp(_row + amount, 0, 4);
        Render();
    }

    private void Drop(string from, bool worn, int to)
    {
        bool fromWorn = from.StartsWith("Worn", StringComparison.Ordinal);
        if (!int.TryParse(from[(fromWorn ? 4 : 3)..], out int i)) return;
        if (fromWorn && worn) return;
        if (fromWorn) _message = _state.Unequip(i, to);
        else _message = worn ? _state.Equip(i, to) : _state.Move(i, to);
        _worn = worn;
        _selected = to;
        _reading = false;
        _chooseMemberSlot = -1;
        _confirmDropSlot = -1;
        _droppingFunds = false;
        _onChanged?.Invoke();
        Render();
    }

    internal bool PickTargetMember(int targetMemberId)
    {
        if (_chooseMemberSlot < 0 || _journey == null) return false;
        var arr = _chooseMemberWorn ? _state.Worn : _state.Bag;
        if ((uint)_chooseMemberSlot >= arr.Length || arr[_chooseMemberSlot].Empty)
        {
            _chooseMemberSlot = -1;
            Render();
            return false;
        }
        var item = Items.Get(arr[_chooseMemberSlot].Id);
        if (!_chooseMemberWorn && item.Type == "SpellScroll")
            _message = _journey.Vitals.LearnScroll(targetMemberId, _chooseMemberSlot, _state);
        else
            _message = _journey.Vitals.UseInventoryItem(_state, _chooseMemberWorn, _chooseMemberSlot, targetMemberId, _journey);
        _chooseMemberSlot = -1;
        _onChanged?.Invoke();
        Render();
        return true;
    }

    private void TriggerItemMagicOrConsumable(bool worn, int index)
    {
        if (_journey == null) return;
        var arr = worn ? _state.Worn : _state.Bag;
        if ((uint)index >= arr.Length || arr[index].Empty) return;
        var slot = arr[index];
        var item = Items.Get(slot.Id);
        if ((slot.Flags & 2) != 0) { _message = "This item is broken."; Render(); return; }
        if (slot.Id == 243 && slot.Charges == 0) { _message = "The lantern is empty."; Render(); return; }
        if (slot.Charges == 0 && item.Type != "Potion" && !item.Stackable) { _message = "No charges remaining."; Render(); return; }

        if (PartyVitals.NeedsTargetMember(item))
        {
            _chooseMemberSlot = index;
            _chooseMemberWorn = worn;
            _onChanged?.Invoke();
            Render();
            return;
        }
        _message = _journey.Vitals.UseInventoryItem(_state, worn, index, _state.OwnerId, _journey);
        _onChanged?.Invoke();
        Render();
    }

    private Expedition? FindHost()
    {
        for (Node? n = _parent; n != null; n = n.GetParent())
            if (n is Expedition exp) return exp;
        return null;
    }

    private void Use(bool worn, int index)
    {
        var cell = (worn ? _state.Worn : _state.Bag)[index];
        if (cell.Empty) return;
        _selected = index;
        _worn = worn;
        _confirmDropSlot = -1;
        _droppingFunds = false;
        var def = Items.Get(cell.Id);
        if (_inCombat)
        {
            if (!worn && def.EquipmentSlot == "None" && IsCombatUsable(def, cell))
            {
                _onCombatUseItem?.Invoke(_state.OwnerId, false, index);
                return;
            }
            if (!worn && def.EquipmentSlot != "None") { EquipFromPack(index); return; }
            if (worn)
            {
                _message = _state.Unequip(index);
                if (_state.Worn[index].Empty)
                {
                    _worn = false;
                    _selected = Array.FindIndex(_state.Bag, s => s.Matches(cell));
                    if (_selected >= 0) _row = Math.Clamp(_selected / 3 - 2, 0, 4);
                }
                _onChanged?.Invoke();
                Render();
                return;
            }
            if (!worn && def.ReadText != null) { _reading = true; Render(); return; }
            _message = "This item cannot be used in combat.";
            Render();
            return;
        }
        if (!worn && (cell.Flags & 2) == 0 && FindHost() is { } host && host.TryUseItemOnMap(cell.Id))
            return;
        if (!worn && cell.Id == 243 && _journey != null) { TriggerItemMagicOrConsumable(false, index); return; }
        if (!worn && _journey != null && CampaignTransport.Item(cell.Id) is { } travelItem)
        {
            if ((cell.Flags & 2) != 0) _message = "This item is broken.";
            else if (travelItem.Special != "")
            {
                if (_journey.Travel.IsActive(cell.Id)) _message = "Already active.";
                else if (_state.TakeOffered(index, cell.Id))
                {
                    _journey.Travel.ActivateSpecial(cell.Id);
                    _journey.ObserveSpecialItem(cell.Id);
                    _message = GameText.F($"{Items.Get(cell.Id).Title} activated.");
                }
            }
            else if (travelItem.Mode == "Eagle" && (cell.Charges == 0 || WorldAtlas.Find(_mapId)?.World != "Lyramion"))
                _message = "The flute cannot call the eagle here.";
            else if (_journey.Travel.Summon(travelItem.Mode, _mapId))
            {
                if (travelItem.Mode == "Eagle") { PartyVitals.UseCharge(_state.Bag, index); _state.SaveMemberItems(); }
                _close();
                return;
            }
            else _message = "Dismount and use this item on open ground.";
            Render();
            return;
        }
        if (!worn && _journey != null && def.Type == "SpellScroll")
        {
            _chooseMemberSlot = index;
            _chooseMemberWorn = false;
            _onChanged?.Invoke();
            Render();
            return;
        }
        if (!worn && _journey != null && def.EquipmentSlot == "None" && PartyVitals.IsUsableInInventory(def, cell, false))
        {
            TriggerItemMagicOrConsumable(false, index);
            return;
        }
        if (!worn && def.ReadText != null) _reading = true;
        else if (!worn) { EquipFromPack(index); return; }
        else
        {
            _message = _state.Unequip(index);
            if (_state.Worn[index].Empty)
            {
                _worn = false;
                _selected = Array.FindIndex(_state.Bag, s => s.Matches(cell));
                if (_selected >= 0) _row = Math.Clamp(_selected / 3 - 2, 0, 4);
            }
        }
        _onChanged?.Invoke();
        Render();
    }

    private bool IsPackSlotUsable(InventorySlot s, ItemDefinition def)
    {
        if (s.Empty) return false;
        if (_inCombat)
            return IsCombatUsable(def, s) || def.ReadText != null;
        bool canUseOnMap = (s.Flags & 2) == 0 && FindHost()?.CanUseItemOnMap(def.Id) == true;
        bool isLantern = s.Id == 243 && _journey != null;
        bool isScroll = _journey != null && def.Type == "SpellScroll";
        bool isSpecial = _journey != null && CampaignTransport.Item(def.Id) != null;
        bool isFieldUsable = _journey != null && PartyVitals.IsUsableInInventory(def, s, false);
        bool isReadable = def.ReadText != null;
        return canUseOnMap || isLantern || isScroll || isSpecial || isFieldUsable || isReadable;
    }

    private Action? PackDoubleClickAction(int index, InventorySlot s)
    {
        if (s.Empty) return null;
        var def = Items.Get(s.Id);
        // Outside combat, double-clicking a carried torch lights it (or uses it on map, e.g. cobwebs)
        // rather than replacing the character's main-hand weapon.
        if (!_inCombat && s.Id == 130 && _journey != null)
        {
            return () =>
            {
                if ((s.Flags & 2) == 0 && FindHost() is { } host && host.TryUseItemOnMap(s.Id)) return;
                _selected = index;
                _worn = false;
                TriggerItemMagicOrConsumable(false, index);
            };
        }
        // Equippable gear (including weapons/armor/rings with charges) equips on double-click without wasting charges.
        if (def.EquipmentSlot != "None") return () => EquipFromPack(index);
        if (IsPackSlotUsable(s, def)) return () => Use(false, index);
        return null;
    }

    private void EquipFromPack(int index)
    {
        _message = _state.Equip(index, out int gear);
        _worn = gear >= 0;
        _selected = _worn ? gear : index;
        _reading = false;
        _chooseMemberSlot = -1;
        _confirmDropSlot = -1;
        _droppingFunds = false;
        _onChanged?.Invoke();
        Render();
    }

    private void Render()
    {
        if (_sheet != null) { _sheet.Hide(); _sheet.QueueFree(); }
        _setSubEscape?.Invoke(_chooseMemberSlot >= 0
            ? () => { _chooseMemberSlot = -1; _onChanged?.Invoke(); Render(); return true; }
            : _confirmDropSlot >= 0
                ? () => { _confirmDropSlot = -1; Render(); return true; }
                : _droppingFunds
                    ? () => { _droppingFunds = false; Render(); return true; }
                    : _reading
                        ? () => { _reading = false; Render(); return true; }
                        : null);

        int w = Math.Max(886, Mathf.RoundToInt(_parent.Size.X));
        int h = Math.Max(538, Mathf.RoundToInt(_parent.Size.Y));

        _sheet = new Control { Name = "InventorySheet", MouseFilter = Control.MouseFilterEnum.Ignore };
        _parent.AddChild(_sheet);
        _sheet.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var hover = _hoverHost;
        if (hover == null)
        {
            StoneUi.GapCanvas(_sheet);
            hover = StoneUi.CreateHoverHost(_sheet);
        }

        const int pad = 10, gap = 8;
        int headH = 48;
        int bodyY = pad + headH + gap;
        int bodyH = h - bodyY - pad;

        var member = _state.Owner;
        int id = _state.OwnerId;

        // Top Dusk Stone Header Strip: Pack / Character tabs + Purse Gold/Rations + Load + Exit tile
        var headPanel = StoneUi.Panel(_sheet, pad, pad, w - pad * 2, headH, inset: false, brass: true);
        int headW = w - pad * 2;
        var purse = _journey != null ? _journey.Inventory.Purse(id) : new MemberPurse(_state.Gold, _state.Food);
        bool canDropFunds = !_inCombat && !_characterTab && _journey != null && (purse.Gold > 0 || purse.Food > 0);
        if (_openMember != null)
        {
            StoneUi.BarButton(headPanel, "Pack", 12, 8, 108, 32, () => _openMember(id, false),
                name: "PackTab", accent: !_characterTab);
            StoneUi.BarButton(headPanel, "Character", 126, 8, 128, 32, () => _openMember(id, true),
                name: "CharacterTab", accent: _characterTab);
            StoneUi.Heading(headPanel, member.Title, 268, 8, Math.Max(90, headW - (canDropFunds ? 730 : 640)), 32, 14, StoneUi.Amber, translate: false);
        }
        else
        {
            StoneUi.Heading(headPanel, "Inventory", 16, 8, 220, 32, 14, StoneUi.Amber);
        }

        int rightCursor = headW - 12;
        // Compact Exit bar button with exit icon (named "Leave" for InventoryCheck & PartyPacksCheck!)
        StoneUi.BarButton(headPanel, "Leave", rightCursor - 98, 8, 98, 32, _close,
            name: "Leave", iconUiName: "exit", tip: "Return (Esc)", fontSize: 12);
        rightCursor -= 106;
        StoneUi.CounterChip(headPanel, "rations", purse.Food, rightCursor - 94, 9, 94, 30, StoneUi.Sage, "Rations");
        rightCursor -= 102;
        StoneUi.CounterChip(headPanel, "gold", purse.Gold, rightCursor - 106, 9, 106, 30, StoneUi.Ivory, "Gold");
        if (canDropFunds)
        {
            rightCursor -= 114;
            bool overloaded = _state.CarriedWeight > _state.WeightLimit;
            StoneUi.BarButton(headPanel, "Drop funds", rightCursor - 112, 9, 112, 30, () =>
            {
                _droppingFunds = !_droppingFunds;
                _confirmDropSlot = -1;
                _reading = false;
                _chooseMemberSlot = -1;
                if (_droppingFunds)
                {
                    _dropGold = purse.Gold > 0;
                    _dropAmount = _dropGold ? Math.Min(100, Math.Max(1, purse.Gold)) : Math.Min(10, Math.Max(1, purse.Food));
                }
                _message = "";
                Render();
            }, name: "DropFunds", accent: _droppingFunds || overloaded, tip: "Drop excess gold or rations", fontSize: 12);
        }

        if (_characterTab && _journey != null)
        {
            DrawCharacterSheet(_sheet, pad, bodyY, w - pad * 2, bodyH, member);
            return;
        }

        // 3-Column Full-Screen Dusk Stone Inventory:
        // Left: Equipment (9 Worn slots) | Center: Backpack (3x4 scrollable 24 slots) | Right: Character + Inspector / Reader
        int leftW = 248;
        int centerW = Math.Clamp((int)((w - pad * 2 - leftW - gap * 2) * 0.45f), 262, 314);
        int rightW = w - pad * 2 - leftW - centerW - gap * 2;
        int centerX = pad + leftW + gap;
        int rightX = centerX + centerW + gap;

        var hero = Items.Catalog.Hero;
        var vitals = _journey?.Vitals.Current(id);
        var growth = vitals?.Development;
        var selected = Selected;

        // LEFT PANEL: Equipment Paper Doll (9 Worn slots)
        var gearPanel = StoneUi.Panel(_sheet, pad, bodyY, leftW, bodyH, inset: false, brass: true);
        StoneUi.Heading(gearPanel, "Equipment", 14, 12, leftW - 28, 22, 14, StoneUi.Amber);
        StoneUi.Rule(gearPanel, 14, 38, leftW - 28);

        var dollWell = StoneUi.Well(gearPanel, 14, 48, leftW - 28, bodyH - 134);
        int dw = leftW - 28, dh = bodyH - 134;
        // Subtle body-slot connector guide lines inside the recessed stone doll well
        Interface.Put(dollWell, new PaperDollGuide { MouseFilter = Control.MouseFilterEnum.Ignore }, 0, 0, dw, dh);

        int slotSz = Math.Clamp(Math.Min((dw - 36) / 3, (dh - 78) / 3), 56, 66);
        int colGap = Math.Max(8, (dw - slotSz * 3) / 4);
        int col0 = colGap, col1 = colGap * 2 + slotSz, col2 = colGap * 3 + slotSz * 2;
        int row0 = Math.Max(14, (dh - slotSz * 3 - 66) / 2);
        int row1 = row0 + slotSz + 30;
        int row2 = row1 + slotSz + 30;

        (int X, int Y)[] gearPos =
        {
            (col0, row0), (col1, row0), (col2, row0), // Neck, Head, Chest
            (col0, row1), (col1, row1), (col2, row1), // Right hand, Body, Left hand
            (col0, row2), (col1, row2), (col2, row2), // Right ring, Feet, Left ring
        };

        for (int i = 0; i < 9; ++i)
        {
            int index = i;
            var s = _state.Worn[i];
            var (gx, gy) = gearPos[i];
            bool blocked = i == 5 && _state.OffHandOccupied;
            StoneUi.ItemCell(
                dollWell, s, gx, gy, slotSz, slotSz, "Worn" + i,
                GameText.T(GearLabel(i)) + " · " + InventorySurface.NameOf(s),
                selected: _worn && _selected == i,
                onSelect: () => Pick(true, index),
                onDoubleClick: s.Empty ? null : () => Use(true, index),
                onRightClick: () => Use(true, index),
                onDrop: from => Drop(from, true, index),
                draggable: true,
                dimmed: blocked);
            var tag = StoneUi.Body(dollWell, GameText.T(ShortGearLabel(i)), gx - 6, gy + slotSz + 2, slotSz + 12, 16, 10,
                StoneUi.Muted, wrap: false, translate: false, align: HorizontalAlignment.Center);
            _ = tag;
        }

        // Compact ATK / DEF / Load footer inside Equipment panel
        var profile = _journey?.Vitals.BattleProfile(CombatBattle.Profiles[id]);
        int atk = profile?.Attack ?? _state.Damage;
        int def = profile?.Defense ?? _state.Defense;
        int eqFootY = bodyH - 76;
        var eqStatWell = StoneUi.Well(gearPanel, 14, eqFootY, leftW - 28, 62);
        StoneUi.Body(eqStatWell, GameText.F($"ATK {atk}   ·   DEF {def}"), 10, 8, leftW - 48, 22, 13, StoneUi.Amber,
            wrap: false, translate: false, align: HorizontalAlignment.Center);
        StoneUi.Body(eqStatWell, GameText.F($"Load  {_state.CarriedWeight / 1000.0:0.0} / {_state.WeightLimit / 1000} kg"),
            10, 32, leftW - 48, 22, 12,
            _state.CarriedWeight > _state.WeightLimit ? StoneUi.Warn : StoneUi.Ivory,
            wrap: false, translate: false, align: HorizontalAlignment.Center);

        // CENTER PANEL: Scrollable 24-Slot Backpack (3x4 visible = 12 slots, _row in 0..4)
        var packPanel = StoneUi.Panel(_sheet, centerX, bodyY, centerW, bodyH, inset: false, brass: true);
        StoneUi.Heading(packPanel, "Backpack", 14, 12, centerW - 114, 22, 14, StoneUi.Amber);
        StoneUi.BarButton(packPanel, "Sort", centerW - 98, 7, 84, 26, () =>
        {
            _message = _state.SortAndStack();
            _row = 0;
            _selected = -1;
            _worn = false;
            _reading = false;
            _chooseMemberSlot = -1;
            _confirmDropSlot = -1;
            _droppingFunds = false;
            _onChanged?.Invoke();
            Render();
        }, name: "SortPack", disabled: _state.Bag.All(s => s.Empty), tip: "Stack identical items and sort backpack", fontSize: 11);
        StoneUi.Rule(packPanel, 14, 38, centerW - 28);

        const int scrollW = 20, cellGap = 6;
        int availW = centerW - 28 - scrollW - 8;
        int cellW = Math.Clamp((availW - cellGap * 2) / 3, 56, 82);
        int cellH = Math.Clamp((bodyH - 96 - cellGap * 3) / 4, 70, 100);
        int gridX = 14 + Math.Max(0, (availW - (cellW * 3 + cellGap * 2)) / 2);
        int gridY = 48;

        for (int i = 0; i < 12; i++)
        {
            int index = _row * 3 + i;
            var s = _state.Bag[index];
            int cx = gridX + (i % 3) * (cellW + cellGap);
            int cy = gridY + (i / 3) * (cellH + cellGap);
            int captured = index;
            StoneUi.ItemCell(
                packPanel, s, cx, cy, cellW, cellH, "Bag" + index,
                s.Empty ? "Empty pack slot" : InventorySurface.NameOf(s),
                selected: !_worn && _selected == index,
                onSelect: () => Pick(false, captured),
                onScroll: Scroll,
                onDoubleClick: PackDoubleClickAction(captured, s),
                onRightClick: () => Use(false, captured),
                onDrop: from => Drop(from, false, captured),
                draggable: true,
                maxIconSize: 64);
        }

        StoneUi.ScrollBar(packPanel, centerW - 14 - scrollW, gridY, cellH * 4 + cellGap * 3, _row, 4, Scroll);
        string packHint = _inCombat
            ? "Drag to equip or onto portrait · Double-click or right-click to use."
            : "Double-click to equip/use · Drag onto portrait to give.";
        StoneUi.Body(packPanel, packHint, 14, bodyH - 38, centerW - 28, 32, 11, StoneUi.Muted, wrap: true, valign: VerticalAlignment.Center);

        // RIGHT PANEL: Character Summary + Selected Item Inspector (or Document Reader / Drink-Learn Chooser)
        var rightPanel = StoneUi.Panel(_sheet, rightX, bodyY, rightW, bodyH, inset: false, brass: true);

        var targetArr = _chooseMemberWorn ? _state.Worn : _state.Bag;
        if (_chooseMemberSlot >= 0 && _journey != null && (uint)_chooseMemberSlot < targetArr.Length && !targetArr[_chooseMemberSlot].Empty)
        {
            rightPanel.AmberGlow = true;
            DrawChooseMember(rightPanel, rightW, bodyH, _chooseMemberSlot, _chooseMemberWorn);
            return;
        }

        if (!_inCombat && _confirmDropSlot >= 0 && (uint)_confirmDropSlot < _state.Bag.Length && !_state.Bag[_confirmDropSlot].Empty)
        {
            rightPanel.AmberGlow = true;
            DrawConfirmDrop(rightPanel, rightW, bodyH, _confirmDropSlot);
            return;
        }

        if (!_inCombat && _droppingFunds && _journey != null)
        {
            rightPanel.AmberGlow = true;
            DrawDropFunds(rightPanel, rightW, bodyH, id);
            return;
        }

        if (_reading && !selected.Empty)
        {
            var docItem = Items.Get(selected.Id);
            StoneUi.Heading(rightPanel, docItem.Title, 16, 12, rightW - 32, 24, 14, StoneUi.Amber, translate: false);
            StoneUi.Rule(rightPanel, 16, 40, rightW - 32);
            var readWell = StoneUi.Well(rightPanel, 16, 50, rightW - 32, bodyH - 114);
            var box = Interface.Put(readWell, new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled },
                12, 10, rightW - 56, bodyH - 134);
            StoneUi.StyleScrollBar(box);
            var text = new Label
            {
                Text = _journey?.FormatText(docItem.ReadText ?? "") ?? Quest.Typeset(docItem.ReadText ?? ""),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };
            text.AddThemeFontSizeOverride("font_size", 14);
            text.AddThemeColorOverride("font_color", StoneUi.Ivory);
            text.AddThemeConstantOverride("line_spacing", 3);
            box.AddChild(text);
            StoneUi.BarButton(rightPanel, "Back", rightW - 146, bodyH - 52, 130, 38, () => { _reading = false; Render(); }, accent: true);
            return;
        }

        // Top Card: Portrait + Character Identity + Vitals/Attributes
        var pWell = StoneUi.Well(rightPanel, 14, 14, 72, 78);
        Interface.Picture(pWell, _journey?.MemberPortrait(id, _redrawn) ?? member.Portrait, 4, 4, 64, 70);
        StoneUi.Heading(rightPanel, member.Title, 96, 14, rightW - 110, 24, 14, StoneUi.Amber, translate: false);
        StoneUi.Body(rightPanel, GameText.F($"{GameText.T(member.Vocation)}  ·  Level {growth?.Level ?? member.Level}\n{GameText.T(member.Race)}, age {member.Age}"),
            96, 42, rightW - 110, 48, 12, StoneUi.Ivory, translate: false);

        var statsWell = StoneUi.Well(rightPanel, 14, 98, rightW - 28, 98);
        int sw = rightW - 28;
        if (_attributes)
        {
            int idx = 0;
            string[] keys = { "Strength", "Intelligence", "Dexterity", "Speed", "Stamina", "Charisma", "Luck", "AntiMagic" };
            foreach (var attribute in hero.Attributes.Take(8))
            {
                int k = Array.IndexOf(keys, attribute.Key);
                int val = _journey?.Vitals.Attribute(id, k) ?? attribute.Value;
                int col = idx % 2, row = idx / 2;
                int sx = 12 + col * ((sw - 24) / 2);
                int sy = 7 + row * 21;
                int colW = (sw - 32) / 2;
                StoneUi.Body(statsWell, GameText.T(ShortAttribute(attribute.Key)), sx, sy, colW - 36, 18, 12, StoneUi.Sage, wrap: false, translate: false);
                StoneUi.Body(statsWell, val.ToString(), sx + colW - 36, sy, 36, 18, 12, StoneUi.Ivory, wrap: false, translate: false, align: HorizontalAlignment.Right);
                idx++;
            }
        }
        else
        {
            int maxHp = _journey?.Vitals.MaxHp(id) ?? _state.MaxHp;
            int maxSp = _journey?.Vitals.MaxSp(id) ?? _state.MaxSp;
            int curHp = Math.Min(vitals?.Hp ?? member.Hp, maxHp);
            int curSp = Math.Min(vitals?.Sp ?? member.Sp, maxSp);
            int half = (sw - 32) / 2;
            StoneUi.Body(statsWell, GameText.F($"HP {curHp}/{maxHp}"), 12, 9, half, 20, 13, curHp <= 0 ? StoneUi.Warn : StoneUi.Good, wrap: false, translate: false);
            StoneUi.Body(statsWell, $"SP {curSp}/{maxSp}", 20 + half, 9, half, 20, 13, StoneUi.Mana, wrap: false, translate: false);
            StoneUi.Body(statsWell, GameText.F($"ATK {atk}"), 12, 34, half, 20, 13, StoneUi.Ivory, wrap: false, translate: false);
            StoneUi.Body(statsWell, GameText.F($"DEF {def}"), 20 + half, 34, half, 20, 13, StoneUi.Ivory, wrap: false, translate: false);
            string cond = vitals == null || vitals.Conditions == CombatCondition.None
                ? GameText.T("Healthy") : GameText.Conditions(vitals.Conditions);
            StoneUi.Body(statsWell, cond, 12, 62, sw - 24, 30, 12,
                vitals == null || vitals.Conditions == CombatCondition.None ? StoneUi.Sage : StoneUi.Warn, translate: false);
        }

        // Lower Card: Rich Selected Item Inspector (Stats, Bonuses, Spell/Charges, Allowed Classes & Gender)
        int inspY = 204;
        int inspH = Math.Max(124, bodyH - inspY - 62);
        var inspWell = StoneUi.Well(rightPanel, 14, inspY, rightW - 28, inspH);
        string slotTitle = _selected < 0 ? GameText.T("Equipment and pack")
            : !selected.Empty ? Items.Get(selected.Id).Title
            : GameText.T(_worn ? GearLabel(_selected) : "Empty pack slot");
        bool showDropBtn = !_inCombat && !_worn && !selected.Empty;
        StoneUi.Heading(inspWell, slotTitle, 12, 10, showDropBtn ? sw - 120 : sw - 24, 24, 14, StoneUi.Amber, translate: false);
        if (showDropBtn)
        {
            bool canDrop = InventoryState.CanDropItem(selected);
            StoneUi.BarButton(inspWell, "Drop", sw - 100, 6, 88, 26, () =>
            {
                _confirmDropSlot = _selected;
                _droppingFunds = false;
                _reading = false;
                Render();
            }, name: "DropItem", disabled: !canDrop, danger: canDrop,
                tip: canDrop ? "Drop item permanently" : (selected.Immovable ? "That item cannot be removed." : "Important items cannot be dropped."),
                fontSize: 12);
        }
        StoneUi.Rule(inspWell, 12, 38, sw - 24);

        if (!selected.Empty)
        {
            var item = Items.Get(selected.Id);
            int msgH = _message.Length > 0 ? 32 : 0;
            var scroll = Interface.Put(inspWell, new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled },
                10, 44, sw - 20, Math.Max(60, inspH - 50 - msgH));
            StoneUi.StyleScrollBar(scroll);
            var stack = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            stack.AddThemeConstantOverride("separation", 6);
            scroll.AddChild(stack);

            // Top row: 52x52 item icon + core stats
            var topRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            topRow.AddThemeConstantOverride("separation", 10);
            stack.AddChild(topRow);

            var iconBox = new StoneSurface("inset", true, false) { CustomMinimumSize = new Vector2(52, 52) };
            topRow.AddChild(iconBox);
            InventorySurface.Image(iconBox, InventorySurface.Icon(item.GraphicIndex), 2, 2, 48, 48);

            var details = DescribeItem(item, selected, member, treatAsIdentified: false, hideUnidentifiedMagic: false, includePrice: true);
            var statParts = new System.Collections.Generic.List<string> { details.MetaLine };
            if (details.StatsLine.Length > 0) statParts.Add(details.StatsLine);
            if (details.FlagsLine.Length > 0) statParts.Add(details.FlagsLine);

            var coreLbl = new Label
            {
                Name = "ItemCoreStats",
                Text = string.Join("\n", statParts),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            coreLbl.AddThemeFontSizeOverride("font_size", 12);
            coreLbl.AddThemeColorOverride("font_color", StoneUi.Ivory);
            coreLbl.AddThemeConstantOverride("line_spacing", 2);
            topRow.AddChild(coreLbl);

            // Spell / Effect & Charges line (shows what charged items like Firebrand, Lantern, Rings, Potions, and Scrolls cast!)
            if (details.SpellLine.Length > 0)
            {
                var spLbl = new Label
                {
                    Name = "ItemSpellInfo",
                    Text = details.SpellLine,
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                spLbl.AddThemeFontSizeOverride("font_size", 12);
                spLbl.AddThemeColorOverride("font_color", details.SpellColor);
                spLbl.AddThemeConstantOverride("line_spacing", 2);
                stack.AddChild(spLbl);
            }

            // Allowed Classes & Gender (matching classic Ambermoon inspect)
            if (details.ClassesLine.Length > 0)
            {
                var clsLbl = new Label
                {
                    Name = "ItemClassesInfo",
                    Text = details.ClassesLine,
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                clsLbl.AddThemeFontSizeOverride("font_size", 12);
                clsLbl.AddThemeColorOverride("font_color", details.OwnerEligible ? StoneUi.Sage : StoneUi.Warn);
                clsLbl.AddThemeConstantOverride("line_spacing", 2);
                stack.AddChild(clsLbl);
            }
        }
        else
        {
            StoneUi.Body(inspWell, _message.Length > 0 ? GameText.T(_message) : GameText.T("Select an item to inspect it. Drag equipment between the figure and the pack."),
                12, 48, sw - 24, 92, 13, StoneUi.Muted, translate: false);
        }

        if (!selected.Empty && _message.Length > 0)
        {
            StoneUi.Body(inspWell, GameText.T(_message), 12, inspH - 34, sw - 24, 30, 12, StoneUi.Amber, translate: false);
        }

        // Bottom Action Buttons inside Right Panel
        int actY = bodyH - 52;
        int btnW = (rightW - 36) / 2;
        var selDef = selected.Empty ? null : Items.Get(selected.Id);
        bool isScroll = !_inCombat && !_worn && _journey != null && selDef?.Type == "SpellScroll";
        bool isSpecial = !_inCombat && !_worn && _journey != null && selDef != null && CampaignTransport.Item(selDef.Id) != null;
        bool isCombatUsable = _inCombat && selDef != null && IsCombatUsable(selDef, selected);
        bool isFieldUsable = !_inCombat && _journey != null && selDef != null && PartyVitals.IsUsableInInventory(selDef, selected, _worn);
        bool isUsable = isCombatUsable || isFieldUsable;
        bool isEquippable = selDef != null && selDef.EquipmentSlot != "None";
        bool isReadable = !_worn && selDef?.ReadText != null;
        bool isTorch = !_inCombat && selected.Id == 130 && _journey != null;
        bool isLantern = !_inCombat && !_worn && selected.Id == 243 && _journey != null;
        bool canUseOnMap = !_inCombat && selDef != null && (selected.Flags & 2) == 0
            && FindHost()?.CanUseItemOnMap(selDef.Id) == true;

        if (canUseOnMap && (isEquippable || _worn))
        {
            StoneUi.BarButton(rightPanel, "Use", 14, actY, btnW, 38, () => FindHost()?.TryUseItemOnMap(selected.Id), name: "UseMagicItem", accent: true);
        }
        else if (isTorch)
        {
            StoneUi.BarButton(rightPanel, "Light torch", 14, actY, btnW, 38, () => TriggerItemMagicOrConsumable(_worn, _selected), name: "LightItem");
        }
        else if (isUsable && (isEquippable || _worn))
        {
            StoneUi.BarButton(rightPanel, "Use", 14, actY, btnW, 38, () =>
            {
                if (_inCombat) _onCombatUseItem?.Invoke(_state.OwnerId, _worn, _selected);
                else TriggerItemMagicOrConsumable(_worn, _selected);
            }, name: "UseMagicItem", accent: _worn || _inCombat);
        }
        else
        {
            StoneUi.BarButton(rightPanel, _attributes ? "Vitals" : "Stats", 14, actY, btnW, 38, () => { _attributes = !_attributes; Render(); });
        }

        string useLabel = _worn ? "Remove"
            : canUseOnMap && !isEquippable ? "Use"
            : isLantern ? "Light lantern"
            : isScroll ? "Learn"
            : isReadable ? "Read"
            : isSpecial || (!isEquippable && isUsable) ? "Use"
            : "Equip";
        bool useDisabled = selected.Empty || !_worn && !canUseOnMap && !isLantern && !isScroll && !isReadable && !isUsable && !isSpecial && !isEquippable;

        StoneUi.BarButton(rightPanel, useLabel, 22 + btnW, actY, rightW - 36 - btnW, 38,
            () => { if (_selected >= 0) { if (!_worn && canUseOnMap && isEquippable) EquipFromPack(_selected); else Use(_worn, _selected); } },
            name: "UseItem", disabled: useDisabled, accent: true);
    }

    internal sealed record ItemInspectDetails(
        string MetaLine,
        string StatsLine,
        string FlagsLine,
        string SpellLine,
        Color SpellColor,
        string ClassesLine,
        bool OwnerEligible);

    internal static ItemInspectDetails DescribeItem(ItemDefinition item, InventorySlot slot, Companion owner,
        bool treatAsIdentified = false, bool hideUnidentifiedMagic = false, bool includePrice = true)
    {
        static string Signed(int v) => v > 0 ? "+" + v : v.ToString();

        string metaLine = includePrice
            ? GameText.F($"{item.Kind}  ·  {item.Weight} g  ·  {item.Price} {GameText.T("gold")}")
            : GameText.F($"{item.Kind}  ·  {item.Weight} g");

        bool hasGear = CombatBattle.Equipment.TryGetValue(item.Id, out var gear);
        bool hasMagic = item.Hp != 0 || item.Sp != 0
            || (item.SpellIndex > 0 && item.Type != "NormalItem")
            || item.MaxCharges > 0
            || (hasGear && (gear!.Attack != 0 || gear.Defense != 0 || gear.AttrValue != 0 || gear.SkillValue != 0));
        bool isIdentified = treatAsIdentified || (slot.Flags & 1) != 0;
        bool concealMagic = hideUnidentifiedMagic && !isIdentified
            && (item.EquipmentSlot != "None" || item.Type == "MagicalItem") && hasMagic;

        var stats = new System.Collections.Generic.List<string>();
        if (item.Damage != 0) stats.Add(GameText.F($"ATK {item.Damage}"));
        if (item.Defense != 0) stats.Add(GameText.F($"DEF {item.Defense}"));
        if (item.Hands == 2) stats.Add(GameText.T("2-handed"));
        else if (item.Hands == 1 && item.Type is "CloseRangeWeapon" or "LongRangeWeapon" or "Shield")
            stats.Add(GameText.T("1-handed"));
        if (item.Fingers == 1) stats.Add(GameText.T("1 finger"));
        else if (item.Fingers > 1) stats.Add(GameText.F($"{item.Fingers} fingers"));

        if (!concealMagic)
        {
            if (hasGear)
            {
                if (gear!.Attack != 0) stats.Add(GameText.F($"M-ATK {Signed(gear.Attack)}"));
                if (gear.Defense != 0) stats.Add(GameText.F($"M-DEF {Signed(gear.Defense)}"));
            }
            if (item.Hp != 0) stats.Add(GameText.F($"HP {Signed(item.Hp)}"));
            if (item.Sp != 0) stats.Add(GameText.F($"SP {Signed(item.Sp)}"));
            if (hasGear)
            {
                string[] attrLabels = ["Str", "Int", "Dex", "Spd", "Sta", "Cha", "Luc", "AntiM"];
                if (gear!.Attr >= 0 && gear.Attr < attrLabels.Length && gear.AttrValue != 0)
                    stats.Add($"{GameText.T(attrLabels[gear.Attr])} {Signed(gear.AttrValue)}");
                if (gear.Skill >= 0 && gear.Skill < CampaignServices.Skills.Length && gear.SkillValue != 0)
                    stats.Add($"{GameText.T(CampaignServices.Skills[gear.Skill])} {Signed(gear.SkillValue)}");
            }
        }
        if (hasGear)
        {
            if (gear!.Penalty1 >= 0 && gear.Penalty1 < CampaignServices.Skills.Length && gear.Value1 != 0)
                stats.Add($"{GameText.T(CampaignServices.Skills[gear.Penalty1])} -{Math.Abs(gear.Value1)}");
            if (gear.Penalty2 >= 0 && gear.Penalty2 < CampaignServices.Skills.Length && gear.Value2 != 0)
                stats.Add($"{GameText.T(CampaignServices.Skills[gear.Penalty2])} -{Math.Abs(gear.Value2)}");
        }

        var flags = new System.Collections.Generic.List<string>();
        if ((slot.Flags & 2) != 0) flags.Add(GameText.T("Broken"));
        if ((slot.Flags & 4) != 0) flags.Add(GameText.T("Cursed"));
        if (!isIdentified && (concealMagic || item.MaxCharges > 0 || item.Type == "MagicalItem"))
            flags.Add(GameText.T("Unidentified"));

        string spellLine = concealMagic
            ? GameText.T("Unidentified — magic properties hidden")
            : FormatItemSpell(item, slot);
        Color spellColor = concealMagic ? StoneUi.Amber
            : item.Type == "Potion" ? StoneUi.Good : StoneUi.Mana;

        bool showEligibility = item.EquipmentSlot != "None" || item.Type == "SpellScroll"
            || (item.Classes & 0x1FF) != 0x1FF || item.Genders != 3;
        string classesLine = "";
        bool eligible = true;
        if (showEligibility)
            (classesLine, eligible) = FormatItemEligibility(item, owner);

        return new(metaLine, string.Join("  ·  ", stats), string.Join("  ·  ", flags),
            spellLine, spellColor, classesLine, eligible);
    }

    private static string FormatItemSpell(ItemDefinition item, InventorySlot slot)
    {
        int spellId = PartyVitals.ItemSpell(item);
        CombatBattle.Spellbook.TryGetValue(spellId, out var spell);
        string school = string.IsNullOrEmpty(item.SpellSchool) || item.SpellSchool is "None" or "Function" or "Unknown1" or "Unknown2"
            ? "" : GameText.T(item.SpellSchool);

        if (item.Type == "SpellScroll" && spell != null)
        {
            string schoolPart = school.Length > 0 ? $" ({school})" : "";
            return GameText.F($"Spell: {Items.Title(spell.Name)}{schoolPart}  ·  {spell.Learn} SLP");
        }

        if (item.Type == "Potion" && spell != null)
        {
            return GameText.F($"Effect: {Items.Title(spell.Name)}");
        }

        string chargesPart = "";
        if (item.MaxCharges > 0)
        {
            string ch = slot.Charges == 255 ? "∞" : $"{slot.Charges}/{item.MaxCharges}";
            chargesPart = $"{GameText.T("Charges")}: {ch}";
        }
        else if (slot.Charges == 255 && spell != null)
        {
            chargesPart = $"{GameText.T("Charges")}: ∞";
        }

        if (spell != null)
        {
            bool inBattle = spell.Battle;
            bool inField = PartyVitals.IsFieldUsableSpell(spellId) || (spell.Areas & 19) != 0;
            string where = inBattle && inField ? GameText.T("Battle & field")
                : inBattle ? GameText.T("Battle")
                : inField ? GameText.T("Field") : "";
            var tags = new System.Collections.Generic.List<string>();
            if (school.Length > 0) tags.Add(school);
            if (where.Length > 0) tags.Add(where);
            string paren = tags.Count > 0 ? $" ({string.Join(" · ", tags)})" : "";
            string suffix = chargesPart.Length > 0 ? $"  ·  {chargesPart}" : "";
            return $"{GameText.T("Spell")}: {Items.Title(spell.Name)}{paren}{suffix}";
        }

        return chargesPart;
    }

    private static (string Text, bool OwnerEligible) FormatItemEligibility(ItemDefinition item, Companion owner)
    {
        int playable = item.Classes & 0x1FF;
        string classesText;
        if (playable == 0x1FF)
        {
            classesText = GameText.T("All");
        }
        else if (playable == 0 && (item.Classes & (1 << (int)CombatItemClass.Animal)) != 0)
        {
            classesText = GameText.T("Animal");
        }
        else
        {
            var names = new System.Collections.Generic.List<string>();
            for (int bit = 0; bit <= 8; bit++)
            {
                if ((playable & (1 << bit)) != 0)
                    names.Add(GameText.T(((CombatItemClass)bit).ToString()));
            }
            classesText = names.Count > 0 ? string.Join(", ", names) : GameText.T("None");
        }

        string genderSuffix = item.Genders switch
        {
            1 => "  ·  " + GameText.T("Male"),
            2 => "  ·  " + GameText.T("Female"),
            _ => ""
        };

        bool classOk = Enum.TryParse<CombatItemClass>(owner.Vocation, out var voc) && (item.Classes & (1 << (int)voc)) != 0;
        bool genderOk = (item.Genders & (owner.Gender == "Female" ? 2 : 1)) != 0;
        bool eligible = classOk && genderOk;
        return ($"{GameText.T("Classes")}: {classesText}{genderSuffix}", eligible);
    }

    private void DrawChooseMember(Control panel, int w, int h, int slot, bool worn)
    {
        var arr = worn ? _state.Worn : _state.Bag;
        var item = Items.Get(arr[slot].Id);
        bool learn = !worn && item.Type == "SpellScroll";
        StoneUi.Heading(panel, learn ? "Learn — who?" : "Use on whom?", 16, 12, w - 32, 24, 14, StoneUi.Amber);
        StoneUi.Body(panel, GameText.F($"{item.Title}  ·  Click a portrait on the left or choose below."),
            16, 40, w - 32, 34, 12, StoneUi.Sage, translate: false);
        StoneUi.Rule(panel, 16, 78, w - 32);

        var scroller = Interface.Put(panel, new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled },
            16, 88, w - 32, h - 152);
        StoneUi.StyleScrollBar(scroller);
        var vbox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        vbox.AddThemeConstantOverride("separation", 8);
        scroller.AddChild(vbox);

        foreach (int id in _journey!.Party.Members)
        {
            var profile = _journey.Party.Describe(id);
            var vital = _journey.Vitals.Current(id);
            string cond = vital.Conditions == CombatCondition.None ? "" : " · " + GameText.Conditions(vital.Conditions);
            string values = learn
                ? $"{_journey.Vitals.Development(id).Slp} SLP"
                : GameText.F($"HP {vital.Hp}/{_journey.Vitals.MaxHp(id)}   SP {vital.Sp}/{_journey.Vitals.MaxSp(id)}{cond}");
            var rowBtn = new Button
            {
                Name = "TargetMember" + id,
                Text = $"{profile.Title}   ·   {values}",
                CustomMinimumSize = new Vector2(0, 44),
                Alignment = HorizontalAlignment.Left,
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            rowBtn.AddThemeFontSizeOverride("font_size", 13);
            rowBtn.AddThemeColorOverride("font_color", StoneUi.Ivory);
            rowBtn.AddThemeColorOverride("font_hover_color", StoneUi.Amber);
            rowBtn.AddThemeStyleboxOverride("normal", StoneUi.MakeBarStyle(StoneUi.TileBg, StoneUi.BevelHi, false));
            rowBtn.AddThemeStyleboxOverride("hover", StoneUi.MakeBarStyle(StoneUi.HoverBg, StoneUi.Amber, false));
            rowBtn.AddThemeStyleboxOverride("pressed", StoneUi.MakeBarStyle(StoneUi.PressedBg, StoneUi.Amber, true));
            int captured = id;
            rowBtn.Pressed += () => PickTargetMember(captured);
            vbox.AddChild(rowBtn);
        }

        StoneUi.BarButton(panel, "Back", w - 146, h - 52, 130, 38, () => { _chooseMemberSlot = -1; _onChanged?.Invoke(); Render(); });
    }

    private void DrawConfirmDrop(Control panel, int w, int h, int slotIndex)
    {
        var slot = _state.Bag[slotIndex];
        var item = Items.Get(slot.Id);
        StoneUi.Heading(panel, "Drop item", 16, 12, w - 32, 24, 14, StoneUi.Amber);
        StoneUi.Rule(panel, 16, 40, w - 32);

        var card = StoneUi.Well(panel, 16, 52, w - 32, 148);
        var iconBox = new StoneSurface("inset", true, false) { Position = new Vector2(14, 14), Size = new Vector2(56, 56) };
        card.AddChild(iconBox);
        InventorySurface.Image(iconBox, InventorySurface.Icon(item.GraphicIndex), 4, 4, 48, 48);

        string qtyTitle = slot.Amount > 1 ? $"{item.Title} ×{slot.Amount}" : item.Title;
        StoneUi.Heading(card, qtyTitle, 82, 14, w - 128, 24, 14, StoneUi.Ivory, translate: false);
        long freedGrams = (long)item.Weight * slot.Amount;
        StoneUi.Body(card, GameText.F($"Frees {freedGrams / 1000.0:0.0} kg"), 82, 42, w - 128, 22, 12, StoneUi.Sage, wrap: false, translate: false);
        StoneUi.Body(card, "Are you sure? Dropped items are destroyed permanently.",
            14, 84, w - 60, 52, 13, StoneUi.Warn);

        int halfW = (w - 40) / 2;
        int btnY = h - 52;
        StoneUi.BarButton(panel, "Cancel", 16, btnY, halfW, 38, () => { _confirmDropSlot = -1; Render(); }, name: "CancelDrop");
        StoneUi.BarButton(panel, "Drop", 24 + halfW, btnY, halfW, 38, () =>
        {
            _message = _state.Drop(slotIndex);
            _confirmDropSlot = -1;
            _selected = -1;
            _onChanged?.Invoke();
            Render();
        }, name: "ConfirmDrop", danger: true);
    }

    private void DrawDropFunds(Control panel, int w, int h, int memberId)
    {
        var purse = _journey!.Inventory.Purse(memberId);
        if (_dropGold && purse.Gold == 0 && purse.Food > 0) _dropGold = false;
        else if (!_dropGold && purse.Food == 0 && purse.Gold > 0) _dropGold = true;

        int avail = _dropGold ? purse.Gold : purse.Food;
        int unitWeight = _dropGold ? Items.GoldWeight : Items.FoodWeight;
        int excessGrams = Math.Max(0, _state.CarriedWeight - _state.WeightLimit);
        int maxDrop = Math.Max(1, avail);
        _dropAmount = Math.Clamp(_dropAmount, 1, maxDrop);

        StoneUi.Heading(panel, "Drop gold / rations", 16, 12, w - 32, 24, 14, StoneUi.Amber);
        StoneUi.Rule(panel, 16, 40, w - 32);

        var infoWell = StoneUi.Well(panel, 16, 48, w - 32, 68);
        StoneUi.Body(infoWell, GameText.F($"Load  {_state.CarriedWeight / 1000.0:0.0} / {_state.WeightLimit / 1000} kg"),
            12, 8, w - 56, 22, 13, excessGrams > 0 ? StoneUi.Warn : StoneUi.Ivory, wrap: false, translate: false, align: HorizontalAlignment.Center);
        StoneUi.Body(infoWell, GameText.F($"Gold  {purse.Gold}     Rations  {purse.Food}"),
            12, 36, w - 56, 22, 12, StoneUi.Sage, wrap: false, translate: false, align: HorizontalAlignment.Center);

        int halfW = (w - 40) / 2;
        StoneUi.BarButton(panel, "Gold", 16, 126, halfW, 34, () =>
        {
            _dropGold = true;
            _dropAmount = Math.Min(100, Math.Max(1, purse.Gold));
            _message = "";
            Render();
        }, name: "DropSelectGold", accent: _dropGold, disabled: purse.Gold == 0, iconUiName: "gold");
        StoneUi.BarButton(panel, "Rations", 24 + halfW, 126, halfW, 34, () =>
        {
            _dropGold = false;
            _dropAmount = Math.Min(10, Math.Max(1, purse.Food));
            _message = "";
            Render();
        }, name: "DropSelectFood", accent: !_dropGold, disabled: purse.Food == 0, iconUiName: "rations");

        int big = _dropGold ? 100 : 10, small = _dropGold ? 10 : 1;
        void Step(int delta) { _dropAmount = Math.Clamp(_dropAmount + delta, 1, maxDrop); _message = ""; Render(); }
        void SetDrop(int value) { _dropAmount = Math.Clamp(value, 1, maxDrop); _message = ""; Render(); }
        static void BindRightClick(Button btn, Action onRight)
        {
            btn.GuiInput += ev =>
            {
                if (btn.Disabled || ev is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
                btn.AcceptEvent();
                onRight();
            };
        }

        int stepY = 172;
        int totalStepW = w - 32;
        int bW = Math.Clamp((totalStepW - 76) / 5, 38, 60);
        int x = 16;
        var bigDown = StoneUi.BarButton(panel, $"-{big}", x, stepY, bW, 32, () => Step(-big), name: "DropAmountBigDown", disabled: avail == 0, tip: "Decrease (Right-click: 1)", fontSize: 11, translate: false); x += bW + 4;
        var smallDown = StoneUi.BarButton(panel, $"-{small}", x, stepY, bW, 32, () => Step(-small), name: "DropAmountDown", disabled: avail == 0, tip: "Decrease (Right-click: 1)", fontSize: 11, translate: false); x += bW + 4;
        BindRightClick(bigDown, () => SetDrop(1));
        BindRightClick(smallDown, () => SetDrop(1));
        int amtW = Math.Max(54, totalStepW - bW * 5 - 20);
        var amtWell = StoneUi.Well(panel, x, stepY, amtW, 32);
        var dropAmtLbl = StoneUi.Heading(amtWell, (avail == 0 ? 0 : _dropAmount).ToString(), 2, 0, amtW - 4, 32, 13, StoneUi.Amber, HorizontalAlignment.Center, translate: false);
        dropAmtLbl.Name = "DropFundsAmount";
        x += amtW + 4;
        var smallUp = StoneUi.BarButton(panel, $"+{small}", x, stepY, bW, 32, () => Step(small), name: "DropAmountUp", disabled: avail == 0, tip: "Increase (Right-click: Max)", fontSize: 11, translate: false); x += bW + 4;
        var bigUp = StoneUi.BarButton(panel, $"+{big}", x, stepY, bW, 32, () => Step(big), name: "DropAmountBigUp", disabled: avail == 0, tip: "Increase (Right-click: Max)", fontSize: 11, translate: false); x += bW + 4;
        BindRightClick(smallUp, () => SetDrop(maxDrop));
        BindRightClick(bigUp, () => SetDrop(maxDrop));
        StoneUi.BarButton(panel, "Max", x, stepY, Math.Max(bW, w - 16 - x), 32, () => SetDrop(maxDrop), name: "DropFundsMax", disabled: avail == 0, fontSize: 11, translate: false);

        long freed = avail == 0 ? 0 : (long)_dropAmount * unitWeight;
        StoneUi.Body(panel, GameText.F($"Frees {freed / 1000.0:0.0} kg"), 16, 214, w - 32, 22, 12, StoneUi.Muted, wrap: false, translate: false, align: HorizontalAlignment.Center);

        int nextY = 244;
        if (excessGrams > 0 && avail > 0 && unitWeight > 0)
        {
            int needed = Math.Min(avail, (excessGrams + unitWeight - 1) / unitWeight);
            StoneUi.BarButton(panel, GameText.F($"Drop excess ({needed})"), 16, nextY, w - 32, 34, () =>
            {
                _message = _journey.Inventory.DropFunds(memberId, _dropGold, needed, _state);
                _onChanged?.Invoke();
                Render();
            }, name: "DropExcessFunds", danger: true, translate: false);
            nextY += 44;
        }

        if (_message.Length > 0)
            StoneUi.Body(panel, GameText.T(_message), 16, nextY, w - 32, Math.Max(32, h - 62 - nextY), 13, StoneUi.Good, translate: false);

        int btnY = h - 52;
        StoneUi.BarButton(panel, "Back", 16, btnY, halfW, 38, () => { _droppingFunds = false; _message = ""; Render(); }, name: "DropFundsBack");
        StoneUi.BarButton(panel, "Drop", 24 + halfW, btnY, halfW, 38, () =>
        {
            _message = _journey.Inventory.DropFunds(memberId, _dropGold, _dropAmount, _state);
            _onChanged?.Invoke();
            Render();
        }, name: "ConfirmDropFunds", disabled: avail == 0, danger: true);
    }

    private static string GearLabel(int i) => i switch
    {
        3 => "Right hand", 5 => "Left hand", 6 => "Right ring", 8 => "Left ring", _ => InventoryState.GearNames[i]
    };

    private static string ShortGearLabel(int i) => i switch
    {
        0 => "Neck", 1 => "Head", 2 => "Chest",
        3 => "R. Hand", 4 => "Body", 5 => "L. Hand",
        6 => "R. Ring", 7 => "Feet", 8 => "L. Ring", _ => ""
    };

    private static string ShortAttribute(string name) => name switch
    {
        "Intelligence" => "Int", "AntiMagic" => "AntiM", "Charisma" => "Cha", "Speed" => "Spd", _ => name[..3]
    };

    internal static void ScrollBar(Control parent, int x, int y, int h, int row, int max, Action<int> scroll) =>
        StoneUi.ScrollBar(parent, x, y, h, row, max, scroll);

    private sealed partial class PaperDollGuide : Control
    {
        public override void _Draw()
        {
            // Subtle architectural crosshairs connecting body slots behind the 9 worn cells
            var lineCol = new Color(StoneUi.Brass.R, StoneUi.Brass.G, StoneUi.Brass.B, 0.14f);
            float cx = Size.X * 0.5f;
            float cy = Size.Y * 0.46f;
            DrawLine(new Vector2(cx, 24), new Vector2(cx, Size.Y - 26), lineCol, 2f);
            DrawLine(new Vector2(26, cy), new Vector2(Size.X - 26, cy), lineCol, 2f);
            DrawArc(new Vector2(cx, cy), MathF.Min(Size.X, Size.Y) * 0.28f, 0, Mathf.Tau, 32, lineCol, 1.5f, true);
        }
    }
}
