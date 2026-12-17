using System;
using System.Linq;
using Godot;

internal sealed class TradeScreen
{
    private readonly Control _parent;
    private readonly InventoryState _state;
    private InventoryState _recipient;
    private readonly Func<int, int>? _charisma;
    private readonly int _id;
    private readonly Action _close;
    private readonly bool _chest;
    private readonly StoneHoverHost? _hoverHost;
    private readonly Action? _onFundsChanged;
    private bool _closeWhenEmpty;
    private InventoryChestStock? _spoils;
    private readonly Action<InventoryChestStock>? _updateSpoils;
    private Control? _sheet;
    private bool _buy = true;
    private int _selected, _row, _packRow, _amount = 1;
    private string _message = "";
    internal bool IsChest => _chest;

    internal static TradeScreen Open(Control parent, InventoryState state, int merchantId, Action close,
        InventoryState? recipient = null, Func<int, int>? charisma = null,
        StoneHoverHost? hoverHost = null, Action? onFundsChanged = null)
    {
        var screen = new TradeScreen(parent, state, merchantId, close, false,
            charisma: charisma, hoverHost: hoverHost, onFundsChanged: onFundsChanged);
        screen.ReceiveWith(recipient ?? state);
        return screen;
    }

    internal static TradeScreen OpenChest(Control parent, InventoryState state, int chestId, Action close,
        bool closeWhenEmpty = false, InventoryState? recipient = null, InventoryChestStock? spoils = null,
        Action<InventoryChestStock>? update = null, StoneHoverHost? hoverHost = null, Action? onFundsChanged = null)
    {
        var screen = new TradeScreen(parent, state, chestId, close, true, spoils, update,
            hoverHost: hoverHost, onFundsChanged: onFundsChanged) { _closeWhenEmpty = closeWhenEmpty };
        screen.ReceiveWith(recipient ?? state);
        return screen;
    }

    private TradeScreen(Control parent, InventoryState state, int id, Action close, bool chest,
        InventoryChestStock? spoils = null, Action<InventoryChestStock>? update = null,
        Func<int, int>? charisma = null, StoneHoverHost? hoverHost = null, Action? onFundsChanged = null)
    {
        (_parent, _state, _id, _close, _chest, _charisma, _hoverHost, _onFundsChanged) =
            (parent, state, id, close, chest, charisma, hoverHost, onFundsChanged);
        _recipient = state;
        _spoils = spoils;
        _updateSpoils = update;
        _selected = Array.FindIndex(Slots, s => !s.Empty);
    }

    private InventoryChestStock Stock => _spoils ?? _state.Chest(_id);
    private InventorySlot[] Slots => _chest ? Stock.Slots : _buy ? _state.Store(_id) : _recipient.Bag;
    private InventorySlot Selected => _selected < 0 || _selected >= Slots.Length ? default : Slots[_selected];
    private int ActiveCharisma => _charisma?.Invoke(_recipient.OwnerId) ?? -1;

    internal void ReceiveWith(InventoryState recipient)
    {
        _recipient = recipient;
        _packRow = 0;
        if (!_chest && !_buy)
        {
            // Keep Sell mode active — just switch cleanly to the newly picked companion's pack!
            _row = 0;
            _selected = Array.FindIndex(Slots, s => !s.Empty);
        }
        Pick(_selected);
    }

    internal void Refit() => Render();

    internal void LootSlotTo(int slotIndex, InventoryState recipient)
    {
        if (!_chest || slotIndex < 0 || slotIndex >= Stock.Slots.Length || Stock.Slots[slotIndex].Empty) return;
        _recipient = recipient;
        int amount = Stock.Slots[slotIndex].Amount;
        _message = _state.Loot(Stock.Slots, slotIndex, amount, _recipient);
        _selected = Stock.Slots[slotIndex].Empty ? Array.FindIndex(Slots, s => !s.Empty) : slotIndex;
        _amount = Math.Max(1, Selected.Amount);
        FinishTransfer();
    }

    private void Pick(int index)
    {
        _selected = index;
        _amount = _chest ? Math.Max(1, Selected.Amount) : 1;
        _message = "";
        Render();
    }

    private void Switch(bool buy, int? selectSlot = null)
    {
        bool changed = _buy != buy;
        _buy = buy;
        if (changed) _row = 0;
        if (selectSlot.HasValue)
            Pick(selectSlot.Value);
        else
            Pick(Array.FindIndex(Slots, s => !s.Empty));
    }

    private void ScrollActive(int delta, int maxRows)
    {
        _row = Math.Clamp(_row + delta, 0, maxRows);
        Render();
    }

    private void ScrollSecondary(int delta, int maxRows)
    {
        _packRow = Math.Clamp(_packRow + delta, 0, maxRows);
        Render();
    }

    private void Amount(int n)
    {
        _amount = Math.Clamp(_amount + n, 1, Math.Max(1, Math.Min(99, Selected.Amount)));
        Render();
    }

    private void Exchange()
    {
        if (Selected.Empty) return;
        _message = _chest
            ? _state.Loot(Stock.Slots, _selected, _amount, _recipient)
            : _state.Trade(_id, _selected, _amount, _buy, _recipient, ActiveCharisma);
        if (Selected.Empty)
        {
            _selected = -1;
            _amount = 1;
        }
        else _amount = Math.Min(Selected.Amount, _amount);
        FinishTransfer();
    }

    private void FinishTransfer()
    {
        if (_spoils != null) _updateSpoils!(_spoils);
        _onFundsChanged?.Invoke();
        Render();
    }

    private string TakeFunds(bool coins) => _state.TakeFunds(Stock, coins, changed =>
    {
        if (_spoils == null) _state.RestoreChest(_id, changed);
        else _spoils = changed;
    }, _recipient);

    private void TakeAll()
    {
        var before = Stock;
        int taken = _state.LootAllItems(before.Slots, _recipient);
        if (before.Gold > 0) TakeFunds(true);
        if (before.Food > 0) TakeFunds(false);
        int gold = before.Gold - Stock.Gold, food = before.Food - Stock.Food;
        var totals = new System.Collections.Generic.List<string>();
        if (taken > 0) totals.Add(taken + " " + GameText.T(taken == 1 ? "item" : "items"));
        if (gold > 0) totals.Add(gold + " " + GameText.T("gold"));
        if (food > 0) totals.Add(food + " " + GameText.T(food == 1 ? "ration" : "rations"));
        _message = totals.Count == 0
            ? "This pack cannot carry any more."
            : GameText.F($"Took {string.Join(", ", totals)}.");
        if (totals.Count > 0 && (Stock.Slots.Any(s => !s.Empty) || Stock.Gold + Stock.Food > 0))
            _message += " " + GameText.T("Some treasure remains.");
        _selected = Array.FindIndex(Slots, s => !s.Empty);
        _amount = Math.Max(1, Selected.Amount);
        FinishTransfer();
    }

    private void Render()
    {
        if (_closeWhenEmpty && Slots.All(s => s.Empty) && Stock is { Gold: 0, Food: 0 }) { _close(); return; }
        if (_sheet != null) { _sheet.Hide(); _sheet.QueueFree(); }

        var store = _chest ? null : Items.Catalog.Shops[_id];
        var chest = _chest ? Stock : null;
        bool library = store?.Library == true;
        int pic = store?.Image ?? (Slots.Any(s => !s.Empty) || chest!.Gold + chest.Food > 0 ? 10 : 2);

        int w = Math.Max(886, Mathf.RoundToInt(_parent.Size.X));
        int h = Math.Max(574, Mathf.RoundToInt(_parent.Size.Y));

        _sheet = new Control { Name = "TradeSheet", MouseFilter = Control.MouseFilterEnum.Ignore };
        _parent.AddChild(_sheet);
        _sheet.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        // Standalone callers (e.g. InventoryCheck) have no external StoneStage backdrop or hover host.
        var hover = _hoverHost;
        if (hover == null)
        {
            StoneUi.GapCanvas(_sheet);
            hover = StoneUi.CreateHoverHost(_sheet);
        }

        const int pad = 10, gap = 8;
        const int artW = 224, rightW = 286;
        int topH = 224;
        int botY = pad + topH + gap;
        int botH = h - botY - pad;
        int infoX = pad + artW + gap;
        int infoW = w - infoX - pad;
        int leftBotW = w - pad * 2 - rightW - gap;

        // Top-Left: Merchant / Library / Chest original Amiga art in carved stone frame
        var artPanel = StoneUi.Panel(_sheet, pad, pad, artW, topH, inset: false, brass: true);
        int artBox = Math.Min(artW - 22, topH - 22);
        var artWell = StoneUi.Well(artPanel, (artW - artBox) / 2, (topH - artBox) / 2, artBox, artBox);
        var picNode = Interface.Picture(artWell, Items.Art + $"pic80_{pic:000}.png", 4, 4, artBox - 8, artBox - 8);
        picNode.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;

        // Top-Right: Title, Party Gold/Food counters, Selected Item Card, Recipient Load & Status
        var infoPanel = StoneUi.Panel(_sheet, infoX, pad, infoW, topH, inset: false, brass: true);
        string title = store == null
            ? GameText.T(_spoils == null ? "Chest contents" : "Recovered from the battle")
            : GameText.German ? Items.Title(store.Name) : store.Name;
        StoneUi.Heading(infoPanel, title, 16, 12, infoW - 246, 26, title.Length > 26 ? 12 : 15, StoneUi.Amber, translate: false);
        bool personalPurse = !_chest && !InventoryState.UseGlobalFunds;
        int shownGold = personalPurse ? _state.Purse(_recipient.OwnerId).Gold : _state.Gold;
        string goldTip = personalPurse
            ? GameText.F($"{_recipient.Owner.Title}: {shownGold} gold (party total {_state.Gold})")
            : "Party gold";
        StoneUi.CounterChip(infoPanel, "gold", shownGold, infoW - 224, 10, 102, 28, StoneUi.Ivory, goldTip);
        StoneUi.CounterChip(infoPanel, "rations", _state.Food, infoW - 116, 10, 100, 28, StoneUi.Sage, "Party rations");
        StoneUi.Rule(infoPanel, 16, 44, infoW - 32);

        // Selected item inspection well
        var inspectWell = StoneUi.Well(infoPanel, 16, 52, infoW - 32, 82);
        var selected = Selected;
        if (!selected.Empty)
        {
            var item = Items.Get(selected.Id);
            var iconWell = StoneUi.Well(inspectWell, 10, 11, 60, 60);
            InventorySurface.Image(iconWell, InventorySurface.Icon(item.GraphicIndex), 6, 6, 48, 48);
            StoneUi.Heading(inspectWell, item.Title, 80, 10, infoW - 220, 22, 13, StoneUi.Ivory, translate: false);

            int unitPrice = _buy ? item.Price : InventoryState.SellPrice(selected.Id, ActiveCharisma);
            if (!_chest)
            {
                string priceTag = _buy ? $"{unitPrice} G" : $"{unitPrice} G";
                StoneUi.Heading(inspectWell, priceTag, infoW - 134, 10, 92, 22, 12,
                    _buy ? StoneUi.Amber : StoneUi.Good, HorizontalAlignment.Right, translate: false);
            }

            string itemInfo = GameText.F($"{item.Kind}   ·   {item.Weight} g");
            if (item.Damage != 0 || item.Defense != 0)
                itemInfo += GameText.F($"   ·   Attack {item.Damage} / Defence {item.Defense}");
            if (item.MaxCharges > 0 && item.SpellIndex > 0)
                itemInfo += $"   ·   {selected.Charges}/{item.MaxCharges}";
            StoneUi.Body(inspectWell, itemInfo, 80, 36, infoW - 124, 40, 12, StoneUi.Muted, translate: false);
        }
        else
        {
            StoneUi.Body(inspectWell, _chest
                ? "Select something to take, or drag an item directly onto a companion portrait on the left."
                : _buy ? "Select an item from the shelves, or click an item in your pack to sell it."
                : "Select an item from your pack, or click a merchant item to buy.",
                14, 20, infoW - 60, 48, 13, StoneUi.Muted);
        }

        // Recipient + load row (preserves LootRecipient Name!)
        string load = $"{_recipient.CarriedWeight / 1000.0:0.0} / {_recipient.WeightLimit / 1000} kg";
        string who = _chest
            ? GameText.F($"Receiving  ·  {_recipient.Owner.Title}")
            : GameText.F($"Trading  ·  {_recipient.Owner.Title}");
        var recLbl = StoneUi.Body(infoPanel, who + "   ·   " + load, 16, 142, infoW - 32, 22, 13, StoneUi.Amber, wrap: false, translate: false);
        recLbl.Name = "LootRecipient";

        // Status message line
        string status = _message.Length > 0
            ? _message
            : _chest
                ? GameText.F($"{GameText.T(_spoils == null ? "In chest" : "Battle spoils")}   ·   {chest!.Gold} gold   ·   {chest.Food} rations")
                : _buy ? "Choose an item and quantity. Click any portrait on the left to switch companions."
                : "The trader buys undamaged goods of value. Switch portraits on the left without leaving Sell mode.";
        StoneUi.Body(infoPanel, status, 16, 168, infoW - 32, 46, 13,
            _message.Length > 0 ? StoneUi.Ivory : StoneUi.Muted, translate: true);

        // Bottom-Left & Bottom-Right panels
        if (_chest)
            RenderChestBottom(_sheet, hover, chest!, pad, botY, leftBotW, rightW, botH, gap, selected);
        else
            RenderTraderBottom(_sheet, hover, library, pad, botY, leftBotW, rightW, botH, gap, selected);
    }

    private void RenderTraderBottom(Control root, StoneHoverHost hover, bool library,
        int pad, int botY, int leftW, int rightW, int botH, int gap, InventorySlot selected)
    {
        // Side-by-side dual 4x3 grids: Merchant Stock (left) + Active Companion's Pack (right)!
        // Both stay visible simultaneously; clicking an item in either panel switches Buy/Sell seamlessly!
        int halfGap = 8;
        int halfW = (leftW - halfGap) / 2;

        var shopPanel = StoneUi.Panel(root, pad, botY, halfW, botH, inset: false, brass: true);
        if (_buy) shopPanel.AmberGlow = true;
        var packPanel = StoneUi.Panel(root, pad + halfW + halfGap, botY, leftW - halfW - halfGap, botH, inset: false, brass: true);
        if (!_buy) packPanel.AmberGlow = true;

        var shopSlots = _state.Store(_id);
        var packSlots = _recipient.Bag;
        int shopRow = _buy ? _row : _packRow;
        int packRow = _buy ? _packRow : _row;

        DrawGrid4x3(
            shopPanel, halfW, botH,
            title: library ? GameText.T("Library shelves") : GameText.T("Merchant stock"),
            active: _buy,
            slots: shopSlots,
            row: shopRow,
            slotPrefix: _buy ? "Stock" : "Shop",
            scrollPrefix: _buy ? "" : "Shop",
            selectedIndex: _buy ? _selected : -1,
            onPick: idx =>
            {
                if (_buy) Pick(idx);
                else { _packRow = _row; _row = shopRow; Switch(true, idx); }
            },
            onScroll: delta =>
            {
                if (_buy) ScrollActive(delta, 3);
                else ScrollSecondary(delta, 3);
            },
            onDoubleClick: idx =>
            {
                if (shopSlots[idx].Empty) return;
                if (!_buy) { _packRow = _row; _row = shopRow; _buy = true; }
                _selected = idx; _amount = 1;
                Exchange();
            });

        DrawGrid4x3(
            packPanel, leftW - halfW - halfGap, botH,
            title: GameText.F($"{_recipient.Owner.Title} · Pack"),
            active: !_buy,
            slots: packSlots,
            row: packRow,
            slotPrefix: _buy ? "Pack" : "Stock",
            scrollPrefix: _buy ? "Pack" : "",
            selectedIndex: !_buy ? _selected : -1,
            onPick: idx =>
            {
                if (!_buy) Pick(idx);
                else if (!library) { _packRow = _row; _row = packRow; Switch(false, idx); }
            },
            onScroll: delta =>
            {
                if (!_buy) ScrollActive(delta, 3);
                else ScrollSecondary(delta, 3);
            },
            onDoubleClick: idx =>
            {
                if (library || packSlots[idx].Empty) return;
                if (_buy) { _packRow = _row; _row = packRow; _buy = false; }
                _selected = idx; _amount = 1;
                Exchange();
            });

        // Bottom-Right: Icon-Only Buy / Sell / Exit strip + Stepper + Exchange confirm bar
        var rightPanel = StoneUi.Panel(root, pad + leftW + gap, botY, rightW, botH, inset: false, brass: true);
        int tileGap = 6;
        int tileW = (rightW - 24 - tileGap * 2) / 3;
        int tileH = 58;
        int row0Y = 14;
        int row1Y = row0Y + tileH + tileGap;

        // Top 3x2 icon block (row 0: Buy, Sell, Leave; row 1: recessed empty slots preserving 3-col stone rhythm)
        StoneUi.ActionTile(rightPanel, 12, row0Y, tileW, tileH, StoneUi.UiIcon("buy"), "Buy",
            () => Switch(true), hover, name: "BuyMode", active: _buy, hoverAnchor: rightPanel);
        StoneUi.ActionTile(rightPanel, 12 + tileW + tileGap, row0Y, tileW, tileH, StoneUi.UiIcon("sell"), "Sell",
            () => Switch(false), hover, name: "SellMode", active: !_buy, disabled: library, hoverAnchor: rightPanel);
        StoneUi.ActionTile(rightPanel, 12 + (tileW + tileGap) * 2, row0Y, tileW, tileH, StoneUi.UiIcon("exit"), "Leave",
            _close, hover, name: "Leave", shortcut: "Esc", hoverAnchor: rightPanel);

        for (int c = 0; c < 3; c++)
            StoneUi.EmptyTile(rightPanel, 12 + c * (tileW + tileGap), row1Y, tileW, 44);

        StoneUi.Rule(rightPanel, 14, row1Y + 54, rightW - 28);

        // Quantity stepper + Exchange action button
        int stepY = row1Y + 66;
        var minus = StoneUi.BarButton(rightPanel, "-", 14, stepY, 44, 38, () => Amount(-1),
            name: "AmountDown", disabled: selected.Empty || _amount <= 1, fontSize: 16, translate: false);
        _ = minus;

        var qtyWell = StoneUi.Well(rightPanel, 64, stepY, rightW - 128, 38);
        var qty = StoneUi.Heading(qtyWell, GameText.F($"Qty {_amount}"), 4, 0, rightW - 136, 38, 12,
            StoneUi.Ivory, HorizontalAlignment.Center, translate: false);
        qty.Name = "Quantity";

        var plus = StoneUi.BarButton(rightPanel, "+", rightW - 58, stepY, 44, 38, () => Amount(1),
            name: "AmountUp", disabled: selected.Empty || _amount >= Math.Min(99, selected.Amount), fontSize: 16, translate: false);
        _ = plus;

        int price = selected.Empty ? 0 : _buy ? Items.Get(selected.Id).Price : InventoryState.SellPrice(selected.Id, ActiveCharisma);
        string actionTxt = $"{GameText.T(_buy ? "Buy" : "Sell")}   {price * _amount} G";
        StoneUi.BarButton(rightPanel, actionTxt, 14, stepY + 50, rightW - 28, 44, Exchange,
            name: "Exchange", disabled: selected.Empty, accent: true, fontSize: 14, translate: false);
    }

    private void DrawGrid4x3(Control panel, int panelW, int panelH, string title, bool active,
        InventorySlot[] slots, int row, string slotPrefix, string scrollPrefix, int selectedIndex,
        Action<int> onPick, Action<int> onScroll, Action<int> onDoubleClick)
    {
        StoneUi.Heading(panel, title, 12, 10, panelW - 24, 22, 12, active ? StoneUi.Amber : StoneUi.Muted, translate: false);
        StoneUi.Rule(panel, 12, 34, panelW - 24);

        const int scrollW = 20, cellGap = 5;
        int gridX = 10, gridY = 42;
        int availW = panelW - 20 - scrollW - 6;
        int cellW = Math.Clamp((availW - cellGap * 3) / 4, 48, 72);
        int cellH = Math.Clamp((panelH - 54 - cellGap * 2) / 3, 66, 86);
        int gridStartX = gridX + Math.Max(0, (availW - (cellW * 4 + cellGap * 3)) / 2);

        for (int i = 0; i < 12; i++)
        {
            int index = row * 4 + i;
            if (index >= slots.Length) break;
            var slot = slots[index];
            int cx = gridStartX + (i % 4) * (cellW + cellGap);
            int cy = gridY + (i / 4) * (cellH + cellGap);
            int captured = index;
            StoneUi.ItemCell(
                panel, slot, cx, cy, cellW, cellH,
                slotPrefix + index,
                slot.Empty ? "Empty" : Items.Get(slot.Id).Title,
                selected: index == selectedIndex,
                onSelect: () => onPick(captured),
                onScroll: onScroll,
                onDoubleClick: !slot.Empty ? () => onDoubleClick(captured) : null);
        }

        StoneUi.ScrollBar(panel, panelW - 10 - scrollW, gridY, cellH * 3 + cellGap * 2, row, 3,
            onScroll, prefix: scrollPrefix);
    }

    private void RenderChestBottom(Control root, StoneHoverHost hover, InventoryChestStock chest,
        int pad, int botY, int leftW, int rightW, int botH, int gap, InventorySlot selected)
    {
        var slots = chest.Slots;
        // Bottom-Left: 6x2 draggable Chest / Battle Spoils grid
        var lootPanel = StoneUi.Panel(root, pad, botY, leftW, botH, inset: false, brass: true);
        StoneUi.Heading(lootPanel, _spoils != null ? "Battle spoils" : "Chest contents", 16, 12, leftW - 32, 22, 13, StoneUi.Amber);
        StoneUi.Rule(lootPanel, 16, 38, leftW - 32);

        const int scrollW = 20, cellGap = 6;
        int gridX = 16, gridY = 48;
        int availW = leftW - 32 - scrollW - 8;
        int cellW = Math.Clamp((availW - cellGap * 5) / 6, 56, 82);
        int cellH = Math.Clamp((botH - 96 - cellGap) / 2, 74, 96);
        int gridStartX = gridX + Math.Max(0, (availW - (cellW * 6 + cellGap * 5)) / 2);

        for (int i = 0; i < 12; i++)
        {
            int index = _row * 6 + i;
            var slot = slots[index];
            int cx = gridStartX + (i % 6) * (cellW + cellGap);
            int cy = gridY + (i / 6) * (cellH + cellGap);
            int captured = index;
            StoneUi.ItemCell(
                lootPanel, slot, cx, cy, cellW, cellH,
                "Stock" + index,
                slot.Empty ? "Empty" : Items.Get(slot.Id).Title,
                selected: index == _selected,
                onSelect: () => Pick(captured),
                onScroll: delta => ScrollActive(delta, slots.Length / 6 - 2),
                onDoubleClick: !slot.Empty ? () =>
                {
                    _selected = captured;
                    _amount = Selected.Amount;
                    Exchange();
                } : null,
                draggable: true);
        }

        StoneUi.ScrollBar(lootPanel, leftW - 14 - scrollW, gridY, cellH * 2 + cellGap, _row, slots.Length / 6 - 2,
            delta => ScrollActive(delta, slots.Length / 6 - 2));

        StoneUi.Body(lootPanel, "Tip: Drag any item onto a companion portrait on the left to hand it over directly.",
            16, botH - 28, leftW - 32, 20, 12, StoneUi.Muted, wrap: false);

        // Bottom-Right: Colored icon counters TakeGold & TakeFood, Stepper, Take / Take all, Exit icon tile
        var rightPanel = StoneUi.Panel(root, pad + leftW + gap, botY, rightW, botH, inset: false, brass: true);

        void Funds(bool coins)
        {
            _message = TakeFunds(coins);
            FinishTransfer();
        }

        // Row 1: Colored icon-counter buttons (zero text overflow in German or English!)
        int btnHalfW = (rightW - 34) / 2;
        StoneUi.BarButton(rightPanel, chest.Gold.ToString(), 14, 16, btnHalfW, 40, () => Funds(true),
            name: "TakeGold", disabled: chest.Gold == 0, iconUiName: "gold",
            textColor: chest.Gold == 0 ? StoneUi.Muted : StoneUi.Ivory,
            tip: GameText.F($"Take gold ({chest.Gold})"), fontSize: 14, translate: false);

        StoneUi.BarButton(rightPanel, chest.Food.ToString(), 20 + btnHalfW, 16, rightW - 34 - btnHalfW, 40, () => Funds(false),
            name: "TakeFood", disabled: chest.Food == 0, iconUiName: "rations",
            textColor: chest.Food == 0 ? StoneUi.Muted : StoneUi.Sage,
            tip: GameText.F($"Take food ({chest.Food})"), fontSize: 14, translate: false);

        StoneUi.Rule(rightPanel, 14, 66, rightW - 28);

        // Row 2: Quantity stepper
        int stepY = 78;
        StoneUi.BarButton(rightPanel, "-", 14, stepY, 44, 38, () => Amount(-1),
            name: "AmountDown", disabled: selected.Empty || _amount <= 1, fontSize: 16, translate: false);
        var qtyWell = StoneUi.Well(rightPanel, 64, stepY, rightW - 128, 38);
        var qty = StoneUi.Heading(qtyWell, GameText.F($"Qty {_amount}"), 4, 0, rightW - 136, 38, 12,
            StoneUi.Ivory, HorizontalAlignment.Center, translate: false);
        qty.Name = "Quantity";
        StoneUi.BarButton(rightPanel, "+", rightW - 58, stepY, 44, 38, () => Amount(1),
            name: "AmountUp", disabled: selected.Empty || _amount >= Math.Min(99, selected.Amount), fontSize: 16, translate: false);

        // Row 3: Take & Take all
        int actY = 128;
        StoneUi.BarButton(rightPanel, "Take", 14, actY, btnHalfW, 42, Exchange,
            name: "Exchange", disabled: selected.Empty, accent: true, fontSize: 14);
        StoneUi.BarButton(rightPanel, "Take all", 20 + btnHalfW, actY, rightW - 34 - btnHalfW, 42, TakeAll,
            name: "TakeAll", disabled: slots.All(s => s.Empty) && chest.Gold + chest.Food == 0,
            tip: "Take everything this adventurer can carry", fontSize: 13);

        // Row 4: Dusk Stone Exit icon tile (aligned bottom-right matching all 3x3 grids!)
        StoneUi.ActionTile(rightPanel, rightW - 98, botH - 68, 84, 54, StoneUi.UiIcon("exit"),
            "Leave", _close, hover, name: "Leave", shortcut: "Esc");
    }
}
