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
    private readonly Action<Func<bool>?>? _setSubEscape;
    private bool _closeWhenEmpty;
    private InventoryChestStock? _spoils;
    private readonly Action<InventoryChestStock>? _updateSpoils;
    private Control? _sheet;
    private bool _buy = true;
    private bool _chestTake = true;
    private bool _storingFunds;
    private bool _storeGold = true;
    private int _storeAmount = 1;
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
        Action<InventoryChestStock>? update = null, StoneHoverHost? hoverHost = null, Action? onFundsChanged = null,
        Action<Func<bool>?>? setSubEscape = null)
    {
        var screen = new TradeScreen(parent, state, chestId, close, true, spoils, update,
            hoverHost: hoverHost, onFundsChanged: onFundsChanged, setSubEscape: setSubEscape) { _closeWhenEmpty = closeWhenEmpty };
        screen.ReceiveWith(recipient ?? state);
        return screen;
    }

    private TradeScreen(Control parent, InventoryState state, int id, Action close, bool chest,
        InventoryChestStock? spoils = null, Action<InventoryChestStock>? update = null,
        Func<int, int>? charisma = null, StoneHoverHost? hoverHost = null, Action? onFundsChanged = null,
        Action<Func<bool>?>? setSubEscape = null)
    {
        (_parent, _state, _id, _close, _chest, _charisma, _hoverHost, _onFundsChanged, _setSubEscape) =
            (parent, state, id, close, chest, charisma, hoverHost, onFundsChanged, setSubEscape);
        _recipient = state;
        _spoils = spoils;
        _updateSpoils = update;
        _selected = Array.FindIndex(Slots, s => !s.Empty);
    }

    private InventoryChestStock Stock => _spoils ?? _state.Chest(_id);
    private InventorySlot[] Slots => _chest
        ? (_chestTake ? Stock.Slots : _recipient.Bag)
        : (_buy ? _state.Store(_id) : _recipient.Bag);
    private InventorySlot Selected => _selected < 0 || _selected >= Slots.Length ? default : Slots[_selected];
    private int ActiveCharisma => _charisma?.Invoke(_recipient.OwnerId) ?? -1;

    private void UpdateStock(InventoryChestStock changed)
    {
        if (_spoils == null) _state.RestoreChest(_id, changed);
        else _spoils = changed;
    }

    private void CloseSheet()
    {
        _setSubEscape?.Invoke(null);
        _close();
    }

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
        else if (_chest && !_chestTake)
        {
            // Keep Put-in-chest mode active — reselect cleanly in the newly picked companion's pack!
            _selected = Array.FindIndex(_recipient.Bag, s => !s.Empty);
        }
        Pick(_selected);
    }

    internal void Refit() => Render();

    internal void LootSlotTo(int slotIndex, InventoryState recipient)
    {
        if (!_chest || slotIndex < 0 || slotIndex >= Stock.Slots.Length || Stock.Slots[slotIndex].Empty) return;
        _recipient = recipient;
        _chestTake = true;
        _storingFunds = false;
        int amount = Stock.Slots[slotIndex].Amount;
        _message = _state.Loot(Stock.Slots, slotIndex, amount, _recipient);
        _selected = Stock.Slots[slotIndex].Empty ? Array.FindIndex(Stock.Slots, s => !s.Empty) : slotIndex;
        _amount = Math.Max(1, Selected.Amount);
        FinishTransfer();
    }

    private void DropPackItemOnChest(string fromKey, int targetSlot)
    {
        if (!_chest || !fromKey.StartsWith("Pack", StringComparison.Ordinal) ||
            !int.TryParse(fromKey.AsSpan(4), out int packIndex)) return;
        if ((uint)packIndex >= (uint)_recipient.Bag.Length || _recipient.Bag[packIndex].Empty) return;
        _storingFunds = false;
        _chestTake = false;
        int amount = _recipient.Bag[packIndex].Amount;
        _message = _state.StoreInChest(Stock, packIndex, amount, UpdateStock, _recipient,
            allowImportant: _spoils == null, targetSlot: targetSlot);
        if (_recipient.Bag[packIndex].Empty)
        {
            _selected = Array.FindIndex(_recipient.Bag, s => !s.Empty);
            if (_selected < 0)
            {
                _chestTake = true;
                _selected = Array.FindIndex(Stock.Slots, s => !s.Empty);
            }
        }
        else _selected = packIndex;
        _amount = Math.Max(1, Selected.Amount);
        FinishTransfer();
    }

    private void DropChestItemOnPack(string fromKey)
    {
        if (!_chest || !fromKey.StartsWith("Stock", StringComparison.Ordinal) ||
            !int.TryParse(fromKey.AsSpan(5), out int stockIndex)) return;
        LootSlotTo(stockIndex, _recipient);
    }

    private void Pick(int index)
    {
        _selected = index;
        _amount = _chest ? Math.Max(1, Selected.Amount) : 1;
        _message = "";
        Render();
    }

    private void PickChestSide(bool takeFromChest, int index)
    {
        _storingFunds = false;
        _chestTake = takeFromChest;
        Pick(index);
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
        _row = Math.Clamp(_row + delta, 0, Math.Max(0, maxRows));
        Render();
    }

    private void ScrollSecondary(int delta, int maxRows)
    {
        _packRow = Math.Clamp(_packRow + delta, 0, Math.Max(0, maxRows));
        Render();
    }

    private void Amount(int n)
    {
        _amount = Math.Clamp(_amount + n, 1, Math.Max(1, Math.Min(99, Selected.Amount)));
        Render();
    }

    private void SetAmount(int n)
    {
        if (Selected.Empty) return;
        _amount = Math.Clamp(n, 1, Math.Max(1, Math.Min(99, Selected.Amount)));
        Render();
    }

    private static void BindRightClick(Button btn, Action onRight)
    {
        btn.GuiInput += ev =>
        {
            if (btn.Disabled || ev is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
            btn.AcceptEvent();
            onRight();
        };
    }

    private void Exchange()
    {
        if (Selected.Empty) return;
        if (_chest)
        {
            _message = _chestTake
                ? _state.Loot(Stock.Slots, _selected, _amount, _recipient)
                : _state.StoreInChest(Stock, _selected, _amount, UpdateStock, _recipient, allowImportant: _spoils == null);
        }
        else
        {
            _message = _state.Trade(_id, _selected, _amount, _buy, _recipient, ActiveCharisma);
        }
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

    private string TakeFunds(bool coins) => _state.TakeFunds(Stock, coins, UpdateStock, _recipient);

    private void OpenStoreFunds(bool gold)
    {
        var purse = _state.Purse(_recipient.OwnerId);
        int avail = gold ? purse.Gold : purse.Food;
        if (avail <= 0)
        {
            _message = gold ? "No gold to store." : "No rations to store.";
            Render();
            return;
        }
        _storingFunds = true;
        _storeGold = gold;
        int existing = gold ? Stock.Gold : Stock.Food;
        int maxStore = Math.Max(1, Math.Min(avail, ushort.MaxValue - existing));
        _storeAmount = Math.Min(gold ? 50 : 10, maxStore);
        _message = "";
        Render();
    }

    private void TakeAll()
    {
        _storingFunds = false;
        _chestTake = true;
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
        _selected = Array.FindIndex(Stock.Slots, s => !s.Empty);
        _amount = Math.Max(1, Selected.Amount);
        FinishTransfer();
    }

    private void Render()
    {
        if (_closeWhenEmpty && Stock.Slots.All(s => s.Empty) && Stock is { Gold: 0, Food: 0 }) { CloseSheet(); return; }
        if (_sheet != null) { _sheet.Hide(); _sheet.QueueFree(); }

        if (_chest && _storingFunds)
            _setSubEscape?.Invoke(() => { _storingFunds = false; _message = ""; Render(); return true; });
        else
            _setSubEscape?.Invoke(null);

        var store = _chest ? null : Items.Catalog.Shops[_id];
        var chest = _chest ? Stock : null;
        bool library = store?.Library == true;
        int pic = store?.Image ?? (Stock.Slots.Any(s => !s.Empty) || chest!.Gold + chest.Food > 0 ? 10 : 2);

        int w = Math.Max(886, Mathf.RoundToInt(_parent.Size.X));
        int h = Math.Max(574, Mathf.RoundToInt(_parent.Size.Y));

        _sheet = new Control { Name = "TradeSheet", MouseFilter = Control.MouseFilterEnum.Ignore };
        _parent.AddChild(_sheet);
        _sheet.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var thisSheet = _sheet;
        thisSheet.TreeExited += () =>
        {
            if (_sheet == thisSheet) _setSubEscape?.Invoke(null);
        };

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
        StoneUi.Rule(infoPanel, 16, 43, infoW - 32);

        // Selected item inspection well (shares full item-detail formatting with InventoryScreen)
        var inspectWell = StoneUi.Well(infoPanel, 16, 48, infoW - 32, 118);
        var selected = Selected;
        if (!selected.Empty)
        {
            var item = Items.Get(selected.Id);
            var iconWell = StoneUi.Well(inspectWell, 10, 10, 60, 60);
            InventorySurface.Image(iconWell, InventorySurface.Icon(item.GraphicIndex), 6, 6, 48, 48);
            StoneUi.Heading(inspectWell, item.Title, 80, 7, infoW - 224, 22, 13, StoneUi.Ivory, translate: false);

            int unitPrice = _buy ? item.Price : InventoryState.SellPrice(selected.Id, ActiveCharisma);
            if (!_chest)
            {
                string priceTag = $"{unitPrice} G";
                StoneUi.Heading(inspectWell, priceTag, infoW - 144, 7, 100, 22, 12,
                    _buy ? StoneUi.Amber : StoneUi.Good, HorizontalAlignment.Right, translate: false);
            }

            bool buyShopItem = !_chest && _buy;
            var details = InventoryScreen.DescribeItem(item, selected, _recipient.Owner,
                treatAsIdentified: buyShopItem, hideUnidentifiedMagic: !buyShopItem, includePrice: false);

            var detailScroll = Interface.Put(inspectWell, new ScrollContainer
            {
                Name = "TradeItemScroll",
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                VerticalScrollMode = ScrollContainer.ScrollMode.Auto
            }, 80, 30, infoW - 122, 84);
            StoneUi.StyleScrollBar(detailScroll);
            var detailStack = new VBoxContainer { Name = "TradeItemDetails", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            detailStack.AddThemeConstantOverride("separation", 2);
            detailScroll.AddChild(detailStack);

            void AddDetailLine(string name, string text, int fontSize, Color color)
            {
                var lbl = new Label
                {
                    Name = name,
                    Text = text,
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                lbl.AddThemeFontSizeOverride("font_size", fontSize);
                lbl.AddThemeColorOverride("font_color", color);
                lbl.AddThemeConstantOverride("line_spacing", 1);
                detailStack.AddChild(lbl);
            }

            string metaText = details.FlagsLine.Length > 0 ? $"{details.MetaLine}  ·  {details.FlagsLine}" : details.MetaLine;
            bool warnFlag = (selected.Flags & 6) != 0;
            AddDetailLine("TradeItemMeta", metaText, 12, warnFlag ? StoneUi.Warn : StoneUi.Muted);
            if (details.StatsLine.Length > 0)
                AddDetailLine("TradeItemStats", details.StatsLine, 12, StoneUi.Ivory);
            if (details.SpellLine.Length > 0)
                AddDetailLine("TradeItemSpell", details.SpellLine, 12, details.SpellColor);
            if (details.ClassesLine.Length > 0)
                AddDetailLine("TradeItemClasses", details.ClassesLine, 11, details.OwnerEligible ? StoneUi.Sage : StoneUi.Warn);
        }
        else
        {
            StoneUi.Body(inspectWell, _chest
                ? "Select an item to take or put in chest, or drag between panels and portraits."
                : _buy ? "Select an item from the shelves, or click an item in your pack to sell it."
                : "Select an item from your pack, or click a merchant item to buy.",
                14, 34, infoW - 60, 56, 13, StoneUi.Muted);
        }

        // Recipient + load row (preserves LootRecipient Name!)
        string load = $"{_recipient.CarriedWeight / 1000.0:0.0} / {_recipient.WeightLimit / 1000} kg";
        string who = _chest
            ? (_chestTake
                ? GameText.F($"Receiving  ·  {_recipient.Owner.Title}")
                : GameText.F($"Storing from  ·  {_recipient.Owner.Title}"))
            : GameText.F($"Trading  ·  {_recipient.Owner.Title}");
        var recLbl = StoneUi.Body(infoPanel, who + "   ·   " + load, 16, 171, infoW - 32, 20, 12, StoneUi.Amber, wrap: false, translate: false);
        recLbl.Name = "LootRecipient";

        // Status message line
        string status = _message.Length > 0
            ? _message
            : _chest
                ? GameText.F($"{GameText.T(_spoils == null ? "In chest" : "Battle spoils")}   ·   {chest!.Gold} gold   ·   {chest.Food} rations")
                : _buy ? "Choose an item and quantity. Click any portrait on the left to switch companions."
                : "The trader buys undamaged goods of value. Switch portraits on the left without leaving Sell mode.";
        var statusLbl = StoneUi.Body(infoPanel, status, 16, 192, infoW - 32, 28, 12,
            _message.Length > 0 ? StoneUi.Ivory : StoneUi.Muted, translate: true);
        statusLbl.AddThemeConstantOverride("line_spacing", 1);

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
            CloseSheet, hover, name: "Leave", shortcut: "Esc", hoverAnchor: rightPanel);

        for (int c = 0; c < 3; c++)
            StoneUi.EmptyTile(rightPanel, 12 + c * (tileW + tileGap), row1Y, tileW, 44);

        StoneUi.Rule(rightPanel, 14, row1Y + 54, rightW - 28);

        // Quantity stepper + Exchange action button
        int stepY = row1Y + 66;
        int maxQty = Math.Max(1, Math.Min(99, selected.Amount));
        var downBtn = StoneUi.BarButton(rightPanel, "-", 14, stepY, 44, 38, () => Amount(-1),
            name: "AmountDown", disabled: selected.Empty || _amount <= 1, tip: "Decrease (Right-click: 1)", fontSize: 16, translate: false);
        BindRightClick(downBtn, () => SetAmount(1));

        var qtyWell = StoneUi.Well(rightPanel, 64, stepY, rightW - 128, 38);
        var qty = StoneUi.Heading(qtyWell, GameText.F($"Qty {_amount}"), 4, 0, rightW - 136, 38, 12,
            StoneUi.Ivory, HorizontalAlignment.Center, translate: false);
        qty.Name = "Quantity";

        var upBtn = StoneUi.BarButton(rightPanel, "+", rightW - 58, stepY, 44, 38, () => Amount(1),
            name: "AmountUp", disabled: selected.Empty || _amount >= maxQty, tip: "Increase (Right-click: Max)", fontSize: 16, translate: false);
        BindRightClick(upBtn, () => SetAmount(maxQty));

        int price = selected.Empty ? 0 : _buy ? Items.Get(selected.Id).Price : InventoryState.SellPrice(selected.Id, ActiveCharisma);
        string actionTxt = $"{GameText.T(_buy ? "Buy" : "Sell")}   {price * _amount} G";
        StoneUi.BarButton(rightPanel, actionTxt, 14, stepY + 50, rightW - 28, 44, Exchange,
            name: "Exchange", disabled: selected.Empty, accent: true, fontSize: 14, translate: false);
    }

    private void DrawGrid4x3(Control panel, int panelW, int panelH, string title, bool active,
        InventorySlot[] slots, int row, string slotPrefix, string scrollPrefix, int selectedIndex,
        Action<int> onPick, Action<int> onScroll, Action<int> onDoubleClick,
        bool draggable = false, Func<string, bool>? canDrop = null, Action<string, int>? onDrop = null)
    {
        StoneUi.Heading(panel, title, 12, 10, panelW - 24, 22, 12, active ? StoneUi.Amber : StoneUi.Muted, translate: false);
        StoneUi.Rule(panel, 12, 34, panelW - 24);

        const int scrollW = 20, cellGap = 5;
        int gridX = 10, gridY = 42;
        int availW = panelW - 20 - scrollW - 6;
        int cellW = Math.Clamp((availW - cellGap * 3) / 4, 48, 72);
        int cellH = Math.Clamp((panelH - 54 - cellGap * 2) / 3, 66, 86);
        int gridStartX = gridX + Math.Max(0, (availW - (cellW * 4 + cellGap * 3)) / 2);
        int maxRows = Math.Max(0, (slots.Length + 3) / 4 - 3);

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
                onDoubleClick: !slot.Empty ? () => onDoubleClick(captured) : null,
                onDrop: onDrop != null ? from => onDrop(from, captured) : null,
                draggable: draggable,
                canDrop: canDrop);
        }

        StoneUi.ScrollBar(panel, panelW - 10 - scrollW, gridY, cellH * 3 + cellGap * 2, row, maxRows,
            onScroll, prefix: scrollPrefix);
    }

    private void RenderChestBottom(Control root, StoneHoverHost hover, InventoryChestStock chest,
        int pad, int botY, int leftW, int rightW, int botH, int gap, InventorySlot selected)
    {
        // Side-by-side dual 4x3 grids: Chest / Battle spoils (left) + Active Party Member's Pack (right)
        int halfGap = 8;
        int halfW = (leftW - halfGap) / 2;

        var lootPanel = StoneUi.Panel(root, pad, botY, halfW, botH, inset: false, brass: true);
        if (_chestTake && !_storingFunds) lootPanel.AmberGlow = true;
        var packPanel = StoneUi.Panel(root, pad + halfW + halfGap, botY, leftW - halfW - halfGap, botH, inset: false, brass: true);
        if (!_chestTake && !_storingFunds) packPanel.AmberGlow = true;

        var chestSlots = chest.Slots;
        var packSlots = _recipient.Bag;
        int chestMaxRows = Math.Max(0, (chestSlots.Length + 3) / 4 - 3);
        _row = Math.Clamp(_row, 0, chestMaxRows);
        int usedSlots = chestSlots.Count(s => !s.Empty);
        string chestTitle = _spoils != null
            ? GameText.F($"Battle spoils ({usedSlots}/{chestSlots.Length})")
            : GameText.F($"Chest ({usedSlots}/{chestSlots.Length})");

        DrawGrid4x3(
            lootPanel, halfW, botH,
            title: chestTitle,
            active: _chestTake && !_storingFunds,
            slots: chestSlots,
            row: _row,
            slotPrefix: "Stock",
            scrollPrefix: "",
            selectedIndex: _chestTake ? _selected : -1,
            onPick: idx => PickChestSide(true, idx),
            onScroll: delta => ScrollActive(delta, chestMaxRows),
            onDoubleClick: idx =>
            {
                if (chestSlots[idx].Empty) return;
                _storingFunds = false;
                _chestTake = true;
                _selected = idx;
                _amount = chestSlots[idx].Amount;
                Exchange();
            },
            draggable: true,
            canDrop: key => key.StartsWith("Pack", StringComparison.Ordinal),
            onDrop: DropPackItemOnChest);

        DrawGrid4x3(
            packPanel, leftW - halfW - halfGap, botH,
            title: GameText.F($"{_recipient.Owner.Title} · Pack"),
            active: !_chestTake && !_storingFunds,
            slots: packSlots,
            row: _packRow,
            slotPrefix: "Pack",
            scrollPrefix: "Pack",
            selectedIndex: !_chestTake ? _selected : -1,
            onPick: idx => PickChestSide(false, idx),
            onScroll: delta => ScrollSecondary(delta, 3),
            onDoubleClick: idx =>
            {
                if (packSlots[idx].Empty) return;
                _storingFunds = false;
                _chestTake = false;
                _selected = idx;
                _amount = packSlots[idx].Amount;
                Exchange();
            },
            draggable: true,
            canDrop: key => key.StartsWith("Stock", StringComparison.Ordinal),
            onDrop: (from, _) => DropChestItemOnPack(from));

        var rightPanel = StoneUi.Panel(root, pad + leftW + gap, botY, rightW, botH, inset: false, brass: true);
        if (_storingFunds)
        {
            DrawStoreFunds(rightPanel, rightW, botH, chest);
            return;
        }

        void Funds(bool coins)
        {
            _message = TakeFunds(coins);
            FinishTransfer();
        }

        // Row 1: Take gold & Take rations icon counters (from chest)
        int btnHalfW = (rightW - 34) / 2;
        StoneUi.BarButton(rightPanel, chest.Gold.ToString(), 14, 12, btnHalfW, 38, () => Funds(true),
            name: "TakeGold", disabled: chest.Gold == 0, iconUiName: "gold",
            textColor: chest.Gold == 0 ? StoneUi.Muted : StoneUi.Ivory,
            tip: GameText.F($"Take gold ({chest.Gold})"), fontSize: 14, translate: false);

        StoneUi.BarButton(rightPanel, chest.Food.ToString(), 20 + btnHalfW, 12, rightW - 34 - btnHalfW, 38, () => Funds(false),
            name: "TakeFood", disabled: chest.Food == 0, iconUiName: "rations",
            textColor: chest.Food == 0 ? StoneUi.Muted : StoneUi.Sage,
            tip: GameText.F($"Take food ({chest.Food})"), fontSize: 14, translate: false);

        // Row 2: Store gold & Store rations (from active party member into chest)
        var recPurse = _state.Purse(_recipient.OwnerId);
        StoneUi.BarButton(rightPanel, "Store gold", 14, 56, btnHalfW, 32, () => OpenStoreFunds(true),
            name: "StoreGold", disabled: recPurse.Gold == 0,
            tip: GameText.F($"Store gold ({_recipient.Owner.Title}: {recPurse.Gold})"), fontSize: 11);

        StoneUi.BarButton(rightPanel, "Store rations", 20 + btnHalfW, 56, rightW - 34 - btnHalfW, 32, () => OpenStoreFunds(false),
            name: "StoreFood", disabled: recPurse.Food == 0,
            tip: GameText.F($"Store rations ({_recipient.Owner.Title}: {recPurse.Food})"), fontSize: 11);

        StoneUi.Rule(rightPanel, 14, 96, rightW - 28);

        // Row 3: Quantity stepper (applies to both Take and Put in chest!)
        int stepY = 106;
        int maxQty = Math.Max(1, Math.Min(99, selected.Amount));
        var downBtn = StoneUi.BarButton(rightPanel, "-", 14, stepY, 44, 38, () => Amount(-1),
            name: "AmountDown", disabled: selected.Empty || _amount <= 1, tip: "Decrease (Right-click: 1)", fontSize: 16, translate: false);
        BindRightClick(downBtn, () => SetAmount(1));
        var qtyWell = StoneUi.Well(rightPanel, 64, stepY, rightW - 128, 38);
        var qty = StoneUi.Heading(qtyWell, GameText.F($"Qty {_amount}"), 4, 0, rightW - 136, 38, 12,
            StoneUi.Ivory, HorizontalAlignment.Center, translate: false);
        qty.Name = "Quantity";
        var upBtn = StoneUi.BarButton(rightPanel, "+", rightW - 58, stepY, 44, 38, () => Amount(1),
            name: "AmountUp", disabled: selected.Empty || _amount >= maxQty, tip: "Increase (Right-click: Max)", fontSize: 16, translate: false);
        BindRightClick(upBtn, () => SetAmount(maxQty));

        // Row 4: Take / Put in chest & Take all
        int actY = 154;
        int primaryW = _chestTake ? btnHalfW : 140;
        int takeAllW = rightW - 34 - primaryW;
        StoneUi.BarButton(rightPanel, _chestTake ? "Take" : "Put in chest", 14, actY, primaryW, 42, Exchange,
            name: "Exchange", disabled: selected.Empty, accent: true, fontSize: _chestTake ? 14 : 13);
        StoneUi.BarButton(rightPanel, "Take all", 20 + primaryW, actY, takeAllW, 42, TakeAll,
            name: "TakeAll", disabled: chestSlots.All(s => s.Empty) && chest.Gold + chest.Food == 0,
            tip: "Take everything this adventurer can carry", fontSize: _chestTake ? 13 : 12);

        StoneUi.Body(rightPanel, "Drag between grids or onto portraits.", 14, 206, rightW - 28, 36, 11, StoneUi.Muted);

        // Row 5: Dusk Stone Exit icon tile (aligned bottom-right matching all 3x3 grids!)
        StoneUi.ActionTile(rightPanel, rightW - 98, botH - 68, 84, 54, StoneUi.UiIcon("exit"),
            "Leave", CloseSheet, hover, name: "Leave", shortcut: "Esc");
    }

    private void DrawStoreFunds(Control panel, int w, int h, InventoryChestStock chest)
    {
        var purse = _state.Purse(_recipient.OwnerId);
        if (_storeGold && purse.Gold == 0 && purse.Food > 0) _storeGold = false;
        else if (!_storeGold && purse.Food == 0 && purse.Gold > 0) _storeGold = true;

        int avail = _storeGold ? purse.Gold : purse.Food;
        int inChest = _storeGold ? chest.Gold : chest.Food;
        int room = Math.Max(0, ushort.MaxValue - inChest);
        int maxStore = Math.Max(1, Math.Min(avail, room));
        _storeAmount = Math.Clamp(_storeAmount, 1, maxStore);

        StoneUi.Heading(panel, _storeGold ? "Store gold" : "Store rations", 14, 12, w - 28, 24, 14, StoneUi.Amber);
        StoneUi.Rule(panel, 14, 40, w - 28);

        var infoWell = StoneUi.Well(panel, 14, 48, w - 28, 56);
        string unitName = GameText.T(_storeGold ? "gold" : "rations");
        StoneUi.Body(infoWell, $"{_recipient.Owner.Title}: {avail} {unitName}", 10, 6, w - 48, 22, 12,
            StoneUi.Ivory, wrap: false, translate: false, align: HorizontalAlignment.Center);
        StoneUi.Body(infoWell, $"{GameText.T(_spoils != null ? "Battle spoils" : "In chest")}: {inChest} {unitName}", 10, 30, w - 48, 22, 12,
            StoneUi.Sage, wrap: false, translate: false, align: HorizontalAlignment.Center);

        int halfW = (w - 34) / 2;
        StoneUi.BarButton(panel, "Gold", 14, 112, halfW, 34, () =>
        {
            _storeGold = true;
            _storeAmount = Math.Min(50, Math.Max(1, Math.Min(purse.Gold, ushort.MaxValue - chest.Gold)));
            _message = "";
            Render();
        }, name: "StoreSelectGold", accent: _storeGold, disabled: purse.Gold == 0, iconUiName: "gold", fontSize: 12);
        StoneUi.BarButton(panel, "Rations", 20 + halfW, 112, w - 34 - halfW, 34, () =>
        {
            _storeGold = false;
            _storeAmount = Math.Min(10, Math.Max(1, Math.Min(purse.Food, ushort.MaxValue - chest.Food)));
            _message = "";
            Render();
        }, name: "StoreSelectFood", accent: !_storeGold, disabled: purse.Food == 0, iconUiName: "rations", fontSize: 12);

        int big = _storeGold ? 50 : 10;
        const int small = 1;
        bool canStore = avail > 0 && room > 0;
        void Step(int delta) { _storeAmount = Math.Clamp(_storeAmount + delta, 1, maxStore); _message = ""; Render(); }

        const int stepY = 156;
        int x = 14;
        void SetStore(int value) { _storeAmount = Math.Clamp(value, 1, maxStore); _message = ""; Render(); }
        var bigDown = StoneUi.BarButton(panel, $"-{big}", x, stepY, 42, 34, () => Step(-big), name: "StoreAmountBigDown", disabled: !canStore, tip: "Decrease (Right-click: 1)", fontSize: 11, translate: false); x += 48;
        var smallDown = StoneUi.BarButton(panel, $"-{small}", x, stepY, 36, 34, () => Step(-small), name: "StoreAmountDown", disabled: !canStore, tip: "Decrease (Right-click: 1)", fontSize: 12, translate: false); x += 42;
        BindRightClick(bigDown, () => SetStore(1));
        BindRightClick(smallDown, () => SetStore(1));
        int amtW = w - 28 - (42 + 36 + 36 + 42 + 24);
        var amtWell = StoneUi.Well(panel, x, stepY, amtW, 34);
        var amtLbl = StoneUi.Heading(amtWell, (canStore ? _storeAmount : 0).ToString(), 2, 0, amtW - 4, 34, 13,
            StoneUi.Amber, HorizontalAlignment.Center, translate: false);
        amtLbl.Name = "StoreFundsAmount";
        x += amtW + 6;
        var smallUp = StoneUi.BarButton(panel, $"+{small}", x, stepY, 36, 34, () => Step(small), name: "StoreAmountUp", disabled: !canStore, tip: "Increase (Right-click: Max)", fontSize: 12, translate: false); x += 42;
        var bigUp = StoneUi.BarButton(panel, $"+{big}", x, stepY, w - 14 - x, 34, () => Step(big), name: "StoreAmountBigUp", disabled: !canStore, tip: "Increase (Right-click: Max)", fontSize: 11, translate: false);
        BindRightClick(smallUp, () => SetStore(maxStore));
        BindRightClick(bigUp, () => SetStore(maxStore));

        StoneUi.BarButton(panel, "Max", 14, 198, 96, 30, () => { _storeAmount = maxStore; _message = ""; Render(); },
            name: "StoreFundsMax", disabled: !canStore, fontSize: 12, translate: false);

        int unitWeight = _storeGold ? Items.GoldWeight : Items.FoodWeight;
        long freed = canStore ? (long)_storeAmount * unitWeight : 0;
        StoneUi.Body(panel, GameText.F($"Frees {freed / 1000.0:0.0} kg"), 118, 202, w - 132, 22, 12, StoneUi.Muted,
            wrap: false, translate: false, align: HorizontalAlignment.Right);

        StoneUi.Rule(panel, 14, h - 62, w - 28);
        int btnY = h - 52;
        StoneUi.BarButton(panel, "Cancel", 14, btnY, halfW, 38, () => { _storingFunds = false; _message = ""; Render(); },
            name: "StoreFundsCancel", fontSize: 13);
        StoneUi.BarButton(panel, "Store", 20 + halfW, btnY, w - 34 - halfW, 38, () =>
        {
            _message = _state.StoreFunds(Stock, _storeGold, _storeAmount, UpdateStock, _recipient);
            var after = _state.Purse(_recipient.OwnerId);
            if ((_storeGold ? after.Gold : after.Food) == 0) _storingFunds = false;
            FinishTransfer();
        }, name: "ConfirmStoreFunds", disabled: !canStore, accent: true, fontSize: 13);
    }
}
