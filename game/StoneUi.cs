using System;
using System.Collections.Generic;
using Godot;

// Palette A ("Dusk Stone") full-screen dialog UI library.
// Subtle tileable marble surfaces, carved 3px rock bevels with brass corners,
// icon-only 3x3 action grids with non-overlapping floating hover tags, and crisp slim typography.
internal static class StoneUi
{
    internal const string UiArt = "res://art/interface/ui/";
    internal const string QuickArt = "res://art/interface/quick/";

    internal static readonly Color Gap = new("#23251f");
    internal static readonly Color PanelBg = new("#3b3e34");
    internal static readonly Color InsetBg = new("#2a2c25");
    internal static readonly Color TileBg = new("#404338");
    internal static readonly Color HoverBg = new("#525444");
    internal static readonly Color PressedBg = new("#282a23");
    internal static readonly Color DisabledBg = new("#2f3129");
    internal static readonly Color BevelHi = new("#9a9a82");
    internal static readonly Color BevelMid = new("#737461");
    internal static readonly Color BevelLo = new("#1f2119");
    internal static readonly Color OuterRim = new("#141611");
    internal static readonly Color InnerRim = new("#2c2e26");
    internal static readonly Color Brass = new("#ba9b67");
    internal static readonly Color Amber = new("#f1cf83");
    internal static readonly Color Ivory = new("#f3ebd7");
    internal static readonly Color Muted = new("#aba894");
    internal static readonly Color Sage = new("#b8d49c");
    internal static readonly Color Good = new("#8fd87a");
    internal static readonly Color Mana = new("#7dc4f2");
    internal static readonly Color Warn = new("#e8806a");
    internal static readonly Color Curse = new("#c882ea");

    private static readonly Dictionary<string, Texture2D?> Textures = new();
    private static readonly Dictionary<(uint Bg, uint Border, bool Sunken, int RightMargin), StyleBoxFlat> BarStyles = new();
    private static StyleBoxEmpty? _emptyStyle;
    private static StyleBoxFlat? _topBarStyle, _listPanelStyle, _listSelStyle, _listHovStyle, _editNormStyle, _editFocusStyle;
    private static StyleBoxFlat? _scrollTrackStyle, _scrollGrabberStyle, _scrollGrabberHoverStyle;
    private static ImageTexture? _checkOffIcon, _checkOnIcon;

    internal static StyleBoxEmpty EmptyStyle => _emptyStyle ??= new StyleBoxEmpty();

    internal static void Release()
    {
        Textures.Clear();
        BarStyles.Clear();
        _emptyStyle = null;
        _topBarStyle = _listPanelStyle = _listSelStyle = _listHovStyle = _editNormStyle = _editFocusStyle = null;
        _scrollTrackStyle = _scrollGrabberStyle = _scrollGrabberHoverStyle = null;
        _checkOffIcon?.Dispose();
        _checkOnIcon?.Dispose();
        _checkOffIcon = _checkOnIcon = null;
    }

    internal static Texture2D? Tex(string path)
    {
        if (Textures.TryGetValue(path, out var cached)) return cached;
        var tex = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
        Textures[path] = tex;
        return tex;
    }

    internal static Texture2D? UiIcon(string name) => Tex(UiArt + name + ".png");
    internal static Texture2D? QuickIcon(string name) => Tex(QuickArt + name + ".png");
    internal static Texture2D? Marble(string kind) => Tex(UiArt + "marble_" + kind + ".png");

    internal static StoneSurface Panel(Control parent, int x, int y, int w, int h, bool inset = false, bool brass = true) =>
        Interface.Put(parent, new StoneSurface(inset ? "inset" : "panel", inset, brass), x, y, w, h);

    internal static StoneSurface Well(Control parent, int x, int y, int w, int h) =>
        Interface.Put(parent, new StoneSurface("inset", true, false), x, y, w, h);

    internal static StoneSurface GapCanvas(Control parent)
    {
        var canvas = new StoneSurface("gap", false, false, drawBorder: false) { Name = "StoneGapBackdrop" };
        parent.AddChild(canvas);
        canvas.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return canvas;
    }

    internal static Label Heading(Control parent, string text, int x, int y, int w, int h, int size = 14,
        Color? color = null, HorizontalAlignment align = HorizontalAlignment.Left, bool translate = true)
    {
        // ambermoon.fnt is native size=7; snap to exact integer multiples (14 or 21) so every pixel glyph & umlaut stays razor-sharp!
        int snapped = size >= 18 ? 21 : 14;
        var label = Interface.Put(parent, new Label
        {
            Text = translate ? GameText.T(text) : text,
            HorizontalAlignment = align,
            VerticalAlignment = VerticalAlignment.Center,
            ClipText = true,
            MouseFilter = Control.MouseFilterEnum.Ignore
        }, x, y, w, h);
        label.AddThemeFontOverride("font", InventorySurface.Glyph);
        label.AddThemeFontSizeOverride("font_size", snapped);
        label.AddThemeColorOverride("font_color", color ?? Amber);
        label.AddThemeColorOverride("font_shadow_color", new Color("#151610"));
        label.AddThemeConstantOverride("shadow_offset_x", 2);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
        return label;
    }

    internal static Label Body(Control parent, string text, int x, int y, int w, int h, int size = 13,
        Color? color = null, bool wrap = true, bool translate = true,
        HorizontalAlignment align = HorizontalAlignment.Left, VerticalAlignment valign = VerticalAlignment.Top)
    {
        var label = Interface.Put(parent, new Label
        {
            Text = translate ? GameText.T(text) : text,
            HorizontalAlignment = align,
            VerticalAlignment = valign,
            AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
            ClipText = !wrap,
            MouseFilter = Control.MouseFilterEnum.Ignore
        }, x, y, w, h);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? Ivory);
        label.AddThemeConstantOverride("line_spacing", 3);
        return label;
    }

    internal static void Rule(Control parent, int x, int y, int w, Color? color = null)
    {
        Interface.Put(parent, new ColorRect
        {
            Color = color ?? new Color(Brass.R, Brass.G, Brass.B, 0.34f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        }, x, y, w, 1);
    }

    internal static StoneHoverHost CreateHoverHost(Control stage)
    {
        var host = new StoneHoverHost { Name = "StoneHoverHost", MouseFilter = Control.MouseFilterEnum.Ignore, ZIndex = 100 };
        stage.AddChild(host);
        host.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return host;
    }

    internal static StoneTopBar TopBar(Control parent, string title, string? subtitle, int timeSlot,
        int? partyGold = null, int? partyFood = null)
    {
        var bar = new StoneTopBar(title, subtitle, timeSlot, partyGold, partyFood) { Name = "StoneTopBar" };
        parent.AddChild(bar);
        bar.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        bar.OffsetLeft = 0; bar.OffsetTop = 0; bar.OffsetBottom = 26;
        return bar;
    }

    internal static Control CounterChip(Control parent, string iconName, int amount, int x, int y, int w, int h,
        Color? valueColor = null, string? tip = null)
    {
        var chip = Well(parent, x, y, w, h);
        if (!string.IsNullOrEmpty(tip)) chip.TooltipText = GameText.T(tip);
        var tex = UiIcon(iconName);
        if (tex != null)
        {
            int ic = Math.Min(h - 4, 20);
            Interface.Put(chip, new TextureRect
            {
                Texture = tex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = CanvasItem.TextureFilterEnum.Linear,
                MouseFilter = Control.MouseFilterEnum.Ignore
            }, 6, (h - ic) / 2, ic, ic);
        }
        var lbl = Body(chip, amount.ToString(), 28, 0, w - 34, h, 13, valueColor ?? Ivory,
            wrap: false, translate: false, align: HorizontalAlignment.Right, valign: VerticalAlignment.Center);
        lbl.AddThemeColorOverride("font_shadow_color", new Color("#000000"));
        lbl.AddThemeConstantOverride("shadow_offset_x", 1);
        lbl.AddThemeConstantOverride("shadow_offset_y", 1);
        lbl.Name = "CounterValue";
        return chip;
    }

    internal static StoneActionTile ActionTile(Control parent, int x, int y, int w, int h,
        Texture2D? icon, string englishActionLabel, Action onClick, StoneHoverHost? hover = null,
        string? name = null, string? shortcut = null, bool active = false, bool disabled = false,
        string? displayHoverOverride = null, Control? hoverAnchor = null)
    {
        var tile = Interface.Put(parent, new StoneActionTile(icon, englishActionLabel,
            displayHoverOverride ?? GameText.T(englishActionLabel), shortcut, hover, active, hoverAnchor), x, y, w, h);
        if (!string.IsNullOrEmpty(name)) tile.Name = name;
        tile.Disabled = disabled;
        tile.Pressed += onClick;
        return tile;
    }

    internal static StoneEmptySlot EmptyTile(Control parent, int x, int y, int w, int h) =>
        Interface.Put(parent, new StoneEmptySlot(), x, y, w, h);

    internal static Button BarButton(Control parent, string text, int x, int y, int w, int h, Action onClick,
        string? name = null, bool disabled = false, bool accent = false, bool danger = false, string? iconUiName = null,
        Color? textColor = null, string? tip = null, int fontSize = 13, bool translate = true)
    {
        var btn = Interface.Put(parent, new Button
        {
            Text = translate ? GameText.T(text) : text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            ClipText = true,
            Disabled = disabled
        }, x, y, w, h);
        if (!string.IsNullOrEmpty(name)) btn.Name = name;
        if (!string.IsNullOrEmpty(tip)) btn.TooltipText = GameText.T(tip);
        btn.SetMeta("action_label", text);
        btn.AddThemeFontSizeOverride("font_size", fontSize);
        btn.AddThemeColorOverride("font_color", textColor ?? (danger ? new Color("#f7deda") : accent ? Amber : Ivory));
        btn.AddThemeColorOverride("font_hover_color", danger ? new Color("#ffffff") : Amber);
        btn.AddThemeColorOverride("font_pressed_color", danger ? new Color("#ffffff") : Amber);
        btn.AddThemeColorOverride("font_disabled_color", new Color("#797969"));
        bool hasIcon = !string.IsNullOrEmpty(iconUiName) && UiIcon(iconUiName) is not null;
        bool centerWideIcon = hasIcon && w >= 165;
        int rightMargin = hasIcon ? 10 : 6;
        int leftMargin = centerWideIcon ? 32 : 6;
        var normBg = danger ? new Color("#5c2623") : accent ? new Color("#4a4835") : TileBg;
        var normBorder = danger ? new Color("#c25c52") : accent ? Brass : BevelHi;
        var hovBg = danger ? new Color("#79312d") : HoverBg;
        var hovBorder = danger ? new Color("#f08275") : Amber;
        var pressBg = danger ? new Color("#411a18") : PressedBg;
        btn.AddThemeStyleboxOverride("normal", MakeBarStyle(normBg, normBorder, false, rightMargin, leftMargin));
        btn.AddThemeStyleboxOverride("hover", MakeBarStyle(hovBg, hovBorder, false, rightMargin, leftMargin));
        btn.AddThemeStyleboxOverride("pressed", MakeBarStyle(pressBg, hovBorder, true, rightMargin, leftMargin));
        btn.AddThemeStyleboxOverride("disabled", MakeBarStyle(DisabledBg, new Color("#4c4e41"), false, rightMargin, leftMargin));
        btn.AddThemeStyleboxOverride("focus", EmptyStyle);
        if (hasIcon && UiIcon(iconUiName!) is { } tex)
        {
            int ic = Math.Min(h - 8, 22);
            Interface.Put(btn, new TextureRect
            {
                Texture = tex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = CanvasItem.TextureFilterEnum.Linear,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Modulate = disabled ? new Color(0.60f, 0.60f, 0.58f, 0.78f) : Colors.White
            }, centerWideIcon ? 12 : 8, (h - ic) / 2, ic, ic);
            btn.Alignment = centerWideIcon ? HorizontalAlignment.Center : HorizontalAlignment.Right;
        }
        btn.Pressed += onClick;
        return btn;
    }

    internal static StyleBoxFlat MakeBarStyle(Color bg, Color border, bool sunken, int rightMargin = 6, int leftMargin = 6)
    {
        var key = (bg.ToRgba32(), border.ToRgba32(), sunken, rightMargin * 100 + leftMargin);
        if (BarStyles.TryGetValue(key, out var cached)) return cached;
        var sb = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            ContentMarginLeft = leftMargin,
            ContentMarginRight = rightMargin,
            ContentMarginTop = 2,
            ContentMarginBottom = 2,
            ShadowColor = sunken ? new Color(0, 0, 0, 0) : new Color(0, 0, 0, 0.35f),
            ShadowSize = sunken ? 0 : 1,
            ShadowOffset = new Vector2(1, 1)
        };
        sb.SetCornerRadiusAll(2);
        BarStyles[key] = sb;
        return sb;
    }

    private static (ImageTexture Off, ImageTexture On) CheckIcons()
    {
        if (_checkOffIcon != null && _checkOnIcon != null) return (_checkOffIcon, _checkOnIcon);
        static ImageTexture Make(bool ticked)
        {
            const int s = 14;
            using var img = Image.CreateEmpty(s, s, false, Image.Format.Rgba8);
            var bg = ticked ? new Color("#4c462f") : new Color("#1d1f19");
            var rim = ticked ? Amber : new Color("#918f78");
            var inner = ticked ? new Color("#6e643f") : new Color("#36382f");
            img.Fill(bg);
            for (int i = 0; i < s; i++)
            {
                img.SetPixel(i, 0, rim); img.SetPixel(i, s - 1, rim);
                img.SetPixel(0, i, rim); img.SetPixel(s - 1, i, rim);
            }
            for (int i = 1; i < s - 1; i++)
            {
                img.SetPixel(i, 1, inner); img.SetPixel(1, i, inner);
            }
            if (ticked)
            {
                (int X, int Y)[] mark =
                [
                    (3, 7), (4, 8), (5, 9), (6, 8), (7, 7), (8, 6), (9, 5), (10, 4),
                    (3, 8), (4, 9), (5, 10), (6, 9), (7, 8), (8, 7), (9, 6), (10, 5)
                ];
                foreach (var (x, y) in mark) img.SetPixel(x, y, Ivory);
            }
            return ImageTexture.CreateFromImage(img);
        }
        _checkOffIcon = Make(false);
        _checkOnIcon = Make(true);
        return (_checkOffIcon, _checkOnIcon);
    }

    internal static CheckBox CheckBox(Control parent, string text, int x, int y, int w, int h, bool checkedState,
        Action<bool> onToggled, string? name = null, string? tip = null, int fontSize = 12, bool translate = true)
    {
        var (offIcon, onIcon) = CheckIcons();
        var cb = Interface.Put(parent, new CheckBox
        {
            Text = translate ? GameText.T(text) : text,
            ButtonPressed = checkedState,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            ClipText = true
        }, x, y, w, h);
        if (!string.IsNullOrEmpty(name)) cb.Name = name;
        if (!string.IsNullOrEmpty(tip)) cb.TooltipText = GameText.T(tip);
        cb.AddThemeIconOverride("unchecked", offIcon);
        cb.AddThemeIconOverride("checked", onIcon);
        cb.AddThemeConstantOverride("h_separation", 6);
        cb.AddThemeFontSizeOverride("font_size", fontSize);
        cb.AddThemeColorOverride("font_color", Ivory);
        cb.AddThemeColorOverride("font_pressed_color", Amber);
        cb.AddThemeColorOverride("font_hover_color", Amber);
        cb.AddThemeColorOverride("font_hover_pressed_color", Amber);
        cb.AddThemeStyleboxOverride("normal", MakeBarStyle(InsetBg, new Color("#6c6e5b"), false, 6));
        cb.AddThemeStyleboxOverride("hover", MakeBarStyle(HoverBg, Brass, false, 6));
        cb.AddThemeStyleboxOverride("pressed", MakeBarStyle(new Color("#4b4631"), Amber, true, 6));
        cb.AddThemeStyleboxOverride("hover_pressed", MakeBarStyle(new Color("#565038"), Amber, true, 6));
        cb.AddThemeStyleboxOverride("focus", EmptyStyle);
        cb.Toggled += on => onToggled(on);
        return cb;
    }

    internal static void StyleOptionButton(OptionButton opt, int fontSize = 13)
    {
        opt.FocusMode = Control.FocusModeEnum.None;
        opt.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        opt.AddThemeFontSizeOverride("font_size", fontSize);
        opt.AddThemeColorOverride("font_color", Ivory);
        opt.AddThemeColorOverride("font_hover_color", Amber);
        opt.AddThemeColorOverride("font_pressed_color", Amber);
        opt.AddThemeStyleboxOverride("normal", MakeBarStyle(InsetBg, new Color("#7c7c66"), false));
        opt.AddThemeStyleboxOverride("hover", MakeBarStyle(HoverBg, Amber, false));
        opt.AddThemeStyleboxOverride("pressed", MakeBarStyle(PressedBg, Amber, true));
        opt.AddThemeStyleboxOverride("focus", EmptyStyle);
    }

    internal static void StyleItemList(ItemList list, int fontSize = 13)
    {
        list.FocusMode = Control.FocusModeEnum.None;
        list.AddThemeFontSizeOverride("font_size", fontSize);
        list.AddThemeColorOverride("font_color", Ivory);
        list.AddThemeColorOverride("font_selected_color", Amber);
        list.AddThemeColorOverride("font_hovered_color", Amber);
        list.AddThemeColorOverride("guide_color", new Color(Brass.R, Brass.G, Brass.B, 0.14f));
        if (_listPanelStyle == null)
        {
            _listPanelStyle = new StyleBoxFlat
            {
                BgColor = InsetBg,
                BorderColor = new Color("#6e6e5b"),
                ContentMarginLeft = 6,
                ContentMarginRight = 6,
                ContentMarginTop = 4,
                ContentMarginBottom = 4
            };
            _listPanelStyle.SetBorderWidthAll(2);
            _listSelStyle = new StyleBoxFlat
            {
                BgColor = new Color("#55513b"),
                BorderColor = Amber,
                ContentMarginLeft = 5,
                ContentMarginRight = 5,
                ContentMarginTop = 2,
                ContentMarginBottom = 2
            };
            _listSelStyle.SetBorderWidthAll(1);
            _listHovStyle = new StyleBoxFlat
            {
                BgColor = new Color("#444638"),
                BorderColor = new Color(Brass.R, Brass.G, Brass.B, 0.6f),
                ContentMarginLeft = 5,
                ContentMarginRight = 5,
                ContentMarginTop = 2,
                ContentMarginBottom = 2
            };
            _listHovStyle.SetBorderWidthAll(1);
        }
        list.AddThemeStyleboxOverride("panel", _listPanelStyle);
        list.AddThemeStyleboxOverride("selected", _listSelStyle!);
        list.AddThemeStyleboxOverride("selected_focus", _listSelStyle!);
        list.AddThemeStyleboxOverride("hovered", _listHovStyle!);
        list.AddThemeStyleboxOverride("focus", EmptyStyle);
    }

    internal static void StyleLineEdit(LineEdit edit, int fontSize = 13)
    {
        edit.AddThemeFontSizeOverride("font_size", fontSize);
        edit.AddThemeColorOverride("font_color", Ivory);
        edit.AddThemeColorOverride("font_placeholder_color", new Color("#888673"));
        edit.AddThemeColorOverride("caret_color", Amber);
        if (_editNormStyle == null)
        {
            _editNormStyle = new StyleBoxFlat
            {
                BgColor = InsetBg,
                BorderColor = new Color("#757662"),
                ContentMarginLeft = 8,
                ContentMarginRight = 8,
                ContentMarginTop = 4,
                ContentMarginBottom = 4
            };
            _editNormStyle.SetBorderWidthAll(2);
            _editFocusStyle = new StyleBoxFlat
            {
                BgColor = new Color("#303329"),
                BorderColor = Amber,
                ContentMarginLeft = 8,
                ContentMarginRight = 8,
                ContentMarginTop = 4,
                ContentMarginBottom = 4
            };
            _editFocusStyle.SetBorderWidthAll(2);
        }
        edit.AddThemeStyleboxOverride("normal", _editNormStyle);
        edit.AddThemeStyleboxOverride("focus", _editFocusStyle!);
    }

    internal static void StyleScrollBar(ScrollContainer scroll)
    {
        _scrollTrackStyle ??= Interface.Box(new Color("#1d1f19"), new Color("#565848"));
        _scrollGrabberStyle ??= Interface.Box(Brass, Amber);
        _scrollGrabberHoverStyle ??= Interface.Box(Amber, Ivory);

        static void Apply(Godot.ScrollBar? bar, Vector2 minSize)
        {
            if (bar == null) return;
            bar.CustomMinimumSize = minSize;
            bar.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
            bar.AddThemeStyleboxOverride("scroll", _scrollTrackStyle!);
            bar.AddThemeStyleboxOverride("scroll_focus", _scrollTrackStyle!);
            bar.AddThemeStyleboxOverride("grabber", _scrollGrabberStyle!);
            bar.AddThemeStyleboxOverride("grabber_highlight", _scrollGrabberHoverStyle!);
            bar.AddThemeStyleboxOverride("grabber_pressed", _scrollGrabberHoverStyle!);
        }

        Apply(scroll.GetVScrollBar(), new Vector2(14, 0));
        Apply(scroll.GetHScrollBar(), new Vector2(0, 14));
    }

    internal static StyleBoxFlat TopBarStyle => _topBarStyle ??= new StyleBoxFlat
    {
        BgColor = new Color("#1d1f19"),
        BorderColor = new Color(Brass.R, Brass.G, Brass.B, 0.45f),
        BorderWidthBottom = 1
    };

    internal static InventoryCell ItemCell(Control parent, InventorySlot slot, int x, int y, int w, int h,
        string key, string tip, bool selected, Action onSelect,
        Action<int>? onScroll = null, Action? onDoubleClick = null, Action? onRightClick = null,
        Action<string>? onDrop = null, bool draggable = false, bool eligible = false, bool dimmed = false,
        Action? onHoverEnter = null, Action? onHoverExit = null, bool showUnidentifiedMark = false,
        int maxIconSize = 44, Func<string, bool>? canDrop = null)
    {
        var cell = Interface.Put(parent, new StoneItemCell(selected, eligible, dimmed)
        {
            Name = key,
            SlotKey = key,
            DropItem = onDrop,
            CanAcceptDrop = canDrop,
            CanDrag = (draggable || onDrop != null) && !slot.Empty && !slot.Immovable,
            TooltipText = GameText.T(tip),
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            FocusMode = Control.FocusModeEnum.None
        }, x, y, w, h);

        cell.Pressed += onSelect;
        if (onHoverEnter != null) cell.MouseEntered += onHoverEnter;
        if (onHoverExit != null) cell.MouseExited += onHoverExit;
        cell.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true } m)
            {
                if (m.ButtonIndex == MouseButton.Left && m.DoubleClick && onDoubleClick != null)
                {
                    cell.AcceptEvent();
                    onDoubleClick();
                    return;
                }
                if (m.ButtonIndex == MouseButton.Right && onRightClick != null)
                {
                    cell.AcceptEvent();
                    onRightClick();
                    return;
                }
                if (m.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp && onScroll != null)
                {
                    cell.AcceptEvent();
                    onScroll(m.ButtonIndex == MouseButton.WheelDown ? 1 : -1);
                }
            }
        };

        if (!slot.Empty)
        {
            var def = Items.Get(slot.Id);
            var texture = InventorySurface.Icon(def.GraphicIndex);
            cell.ItemImage = texture;
            int fit = Math.Min(w - 8, h - 14);
            int iconSize = Math.Min(maxIconSize, fit);
            if (maxIconSize > 44)
                iconSize = iconSize >= 64 ? 64 : iconSize >= 48 ? 48 : iconSize;
            var img = Interface.Put(cell, new TextureRect
            {
                Texture = texture,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Modulate = dimmed ? new Color(0.45f, 0.45f, 0.42f, 0.65f) : Colors.White
            }, (w - iconSize) / 2, Math.Max(3, (h - iconSize) / 2 - 4), iconSize, iconSize);
            _ = img;

            if (slot.Amount > 1)
            {
                var qty = Body(cell, slot.Amount == 255 ? "∞" : slot.Amount.ToString(), 2, h - 18, w - 5, 16, 11,
                    dimmed ? Muted : Ivory, wrap: false, translate: false, align: HorizontalAlignment.Right, valign: VerticalAlignment.Bottom);
                qty.AddThemeColorOverride("font_outline_color", new Color("#000000"));
                qty.AddThemeConstantOverride("outline_size", 3);
                qty.Name = "CellQty";
            }

            // Compact charges readout for magical charged items
            if (def.MaxCharges > 0 && def.SpellIndex > 0)
            {
                string chTxt = slot.Charges == 255 ? "∞" : $"{slot.Charges}/{def.MaxCharges}";
                var ch = Body(cell, chTxt, 3, h - 16, w - 6, 14, 10,
                    slot.Charges < def.MaxCharges ? Amber : Mana, wrap: false, translate: false);
                ch.AddThemeColorOverride("font_outline_color", new Color("#000000"));
                ch.AddThemeConstantOverride("outline_size", 3);
            }

            // Tiny status marker top-left for Broken / Cursed (and Unidentified only when Identification ritual is active)
            string mark = "";
            Color markCol = Amber;
            if ((slot.Flags & 2) != 0) { mark = "!"; markCol = Warn; }
            else if ((slot.Flags & 4) != 0) { mark = "×"; markCol = Curse; }
            else if (showUnidentifiedMark && (slot.Flags & 1) == 0) { mark = "?"; markCol = Amber; }
            if (mark.Length > 0)
            {
                var ml = Body(cell, mark, 4, 1, 14, 14, 11, markCol, wrap: false, translate: false);
                ml.AddThemeColorOverride("font_outline_color", new Color("#000000"));
                ml.AddThemeConstantOverride("outline_size", 3);
            }
        }
        return cell;
    }

    internal static void ScrollBar(Control parent, int x, int y, int h, int row, int max, Action<int> scroll,
        string prefix = "")
    {
        const int w = 20;
        const int btnH = 24;
        void OnWheel(InputEvent ev, Control c)
        {
            if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } m)
            {
                scroll(m.ButtonIndex == MouseButton.WheelDown ? 1 : -1);
                c.AcceptEvent();
            }
        }

        var up = Interface.Put(parent, new StoneScrollArrow(up: true)
        {
            Name = prefix + "ScrollUp",
            Disabled = row <= 0,
            TooltipText = GameText.T("Scroll up")
        }, x, y, w, btnH);
        up.Pressed += () => scroll(-1);
        up.GuiInput += ev => OnWheel(ev, up);
        var down = Interface.Put(parent, new StoneScrollArrow(up: false)
        {
            Name = prefix + "ScrollDown",
            Disabled = row >= max,
            TooltipText = GameText.T("Scroll down")
        }, x, y + h - btnH, w, btnH);
        down.Pressed += () => scroll(1);
        down.GuiInput += ev => OnWheel(ev, down);

        int trackH = Math.Max(20, h - btnH * 2 - 4);
        var track = Well(parent, x, y + btnH + 2, w, trackH);
        track.Name = prefix + "ScrollTrack";
        track.MouseFilter = Control.MouseFilterEnum.Stop;
        track.MouseDefaultCursorShape = Control.CursorShape.PointingHand;

        int innerH = Math.Max(12, trackH - 6);
        int thumbH = max <= 0 ? innerH : Math.Max(20, innerH / (max + 1));
        int thumbY = max <= 0 ? 3 : 3 + (innerH - thumbH) * row / max;
        var thumb = Interface.Put(track, new ColorRect
        {
            Color = max <= 0 ? new Color("#484b3e") : Brass,
            MouseFilter = Control.MouseFilterEnum.Ignore
        }, 4, thumbY, w - 8, thumbH);
        _ = thumb;

        void JumpTo(float localY)
        {
            if (max <= 0) return;
            float usable = Math.Max(1f, trackH - thumbH - 6f);
            float frac = Math.Clamp((localY - 3f - thumbH * 0.5f) / usable, 0f, 1f);
            int target = Math.Clamp(Mathf.RoundToInt(frac * max), 0, max);
            if (target != row) scroll(target - row);
        }

        bool dragging = false;
        track.GuiInput += ev =>
        {
            OnWheel(ev, track);
            if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
            {
                dragging = mb.Pressed;
                if (mb.Pressed) JumpTo(mb.Position.Y);
                track.AcceptEvent();
            }
            else if (ev is InputEventMouseMotion mm && (dragging || (mm.ButtonMask & MouseButtonMask.Left) != 0))
            {
                JumpTo(mm.Position.Y);
                track.AcceptEvent();
            }
        };
    }

    internal static Control Grid3x3(Control panel, int x, int y, int w, int h, StoneTileSpec?[] slots, StoneHoverHost? hover)
    {
        const int gap = 6;
        int tileW = (w - gap * 2) / 3;
        int tileH = (h - gap * 2) / 3;
        var container = Interface.Put(panel, new Control { MouseFilter = Control.MouseFilterEnum.Ignore }, x, y, w, h);
        for (int i = 0; i < 9; i++)
        {
            int col = i % 3;
            int row = i / 3;
            int tx = col * (tileW + gap);
            int ty = row * (tileH + gap);
            var spec = i < slots.Length ? slots[i] : null;
            if (spec == null)
                EmptyTile(container, tx, ty, tileW, tileH);
            else
                ActionTile(container, tx, ty, tileW, tileH, spec.Icon, spec.EnglishActionLabel, spec.OnClick,
                    hover, spec.Name, spec.Shortcut, spec.Active, spec.Disabled, spec.DisplayHoverOverride, hoverAnchor: panel);
        }
        return container;
    }

    internal static void DrawBevelFrame(CanvasItem item, Vector2 size, bool inset, bool brass, bool amberGlow = false)
    {
        float w = size.X, h = size.Y;
        if (w < 4 || h < 4) return;
        Color hi = inset ? BevelLo : BevelHi;
        Color lo = inset ? BevelHi : BevelLo;

        // 1px outer rim
        item.DrawRect(new Rect2(0, 0, w, 1), OuterRim);
        item.DrawRect(new Rect2(0, h - 1, w, 1), OuterRim);
        item.DrawRect(new Rect2(0, 0, 1, h), OuterRim);
        item.DrawRect(new Rect2(w - 1, 0, 1, h), OuterRim);

        // Carved 3px rock bevel (2px for inset wells)
        int bw = inset ? 2 : 3;
        for (int i = 0; i < bw; i++)
        {
            float t = i / (float)bw;
            Color topCol = hi.Lerp(BevelMid, t * 0.45f);
            Color botCol = lo.Lerp(InnerRim, t * 0.35f);
            int o = 1 + i;
            item.DrawRect(new Rect2(o, o, w - o * 2, 1), topCol);
            item.DrawRect(new Rect2(o, o, 1, h - o * 2), topCol);
            item.DrawRect(new Rect2(o, h - 1 - o, w - o * 2, 1), botCol);
            item.DrawRect(new Rect2(w - 1 - o, o, 1, h - o * 2), botCol);
        }

        // Subtle deterministic stone grain along top/left bevel for non-flat chiseled look
        if (!inset && w > 24 && h > 24)
        {
            Color grainDark = new(0.18f, 0.20f, 0.14f, 0.26f);
            Color grainLight = new(0.84f, 0.84f, 0.72f, 0.24f);
            for (int px = 10; px < (int)w - 10; px += 11)
            {
                uint hash = (uint)(px * 2654435761u ^ ((int)w * 37));
                item.DrawRect(new Rect2(px, 1 + (hash % 3), 2, 1), (hash & 4) == 0 ? grainDark : grainLight);
                item.DrawRect(new Rect2(px, h - 2 - (hash % 2), 2, 1), grainDark);
            }
        }

        // 1px inner hairline
        int ih = 1 + bw;
        Color inner = amberGlow ? new Color(Amber.R, Amber.G, Amber.B, 0.92f) : InnerRim;
        item.DrawRect(new Rect2(ih, ih, w - ih * 2, 1), inner);
        item.DrawRect(new Rect2(ih, h - 1 - ih, w - ih * 2, 1), inner);
        item.DrawRect(new Rect2(ih, ih, 1, h - ih * 2), inner);
        item.DrawRect(new Rect2(w - 1 - ih, ih, 1, h - ih * 2), inner);

        if (amberGlow)
        {
            item.DrawRect(new Rect2(1, 1, w - 2, h - 2), Amber, filled: false, width: 2f);
        }

        // Brass L-shaped corner brackets on primary Dusk Stone panels
        if (brass && w > 30 && h > 30)
        {
            const float arm = 8f;
            item.DrawRect(new Rect2(1, 1, arm, 2), Brass);
            item.DrawRect(new Rect2(1, 1, 2, arm), Brass);
            item.DrawRect(new Rect2(1, 1, 2, 2), Amber);

            item.DrawRect(new Rect2(w - 1 - arm, 1, arm, 2), Brass);
            item.DrawRect(new Rect2(w - 3, 1, 2, arm), Brass);
            item.DrawRect(new Rect2(w - 3, 1, 2, 2), Amber);

            item.DrawRect(new Rect2(1, h - 3, arm, 2), Brass);
            item.DrawRect(new Rect2(1, h - 1 - arm, 2, arm), Brass);
            item.DrawRect(new Rect2(1, h - 3, 2, 2), Amber);

            item.DrawRect(new Rect2(w - 1 - arm, h - 3, arm, 2), Brass);
            item.DrawRect(new Rect2(w - 3, h - 1 - arm, 2, arm), Brass);
            item.DrawRect(new Rect2(w - 3, h - 3, 2, 2), Amber);
        }
    }
}

internal sealed record StoneTileSpec(
    Texture2D? Icon,
    string EnglishActionLabel,
    Action OnClick,
    string? Name = null,
    string? Shortcut = null,
    bool Active = false,
    bool Disabled = false,
    string? DisplayHoverOverride = null);

internal sealed partial class StoneSurface : Control
{
    private readonly string _marbleKind;
    private readonly bool _inset;
    private readonly bool _brass;
    private readonly bool _drawBorder;
    internal bool AmberGlow { get; set; }

    public StoneSurface(string marbleKind, bool inset, bool brass, bool drawBorder = true)
    {
        _marbleKind = marbleKind;
        _inset = inset;
        _brass = brass;
        _drawBorder = drawBorder;
        TextureRepeat = TextureRepeatEnum.Enabled;
        MouseFilter = MouseFilterEnum.Pass;
    }

    public override void _Draw()
    {
        var rect = new Rect2(Vector2.Zero, Size);
        var tex = StoneUi.Marble(_marbleKind);
        if (tex != null)
            DrawTextureRect(tex, rect, tile: true);
        else
            DrawRect(rect, _marbleKind switch
            {
                "gap" => StoneUi.Gap,
                "inset" => StoneUi.InsetBg,
                "tile" => StoneUi.TileBg,
                "hover" => StoneUi.HoverBg,
                _ => StoneUi.PanelBg
            });
        if (_drawBorder)
            StoneUi.DrawBevelFrame(this, Size, _inset, _brass, AmberGlow);
    }
}

internal sealed partial class StoneEmptySlot : Control
{
    public StoneEmptySlot()
    {
        TextureRepeat = TextureRepeatEnum.Enabled;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        var rect = new Rect2(Vector2.Zero, Size);
        var tex = StoneUi.Marble("inset");
        if (tex != null)
            DrawTextureRect(tex, rect, tile: true, modulate: new Color(0.84f, 0.84f, 0.80f, 1f));
        else
            DrawRect(rect, new Color("#252720"));
        StoneUi.DrawBevelFrame(this, Size, inset: true, brass: false);
    }
}

internal sealed partial class StoneActionTile : Button
{
    private readonly Texture2D? _icon;
    private readonly string _hoverText;
    private readonly string? _shortcut;
    private readonly StoneHoverHost? _hoverHost;
    private readonly Control? _hoverAnchor;
    internal bool Active { get; }
    private bool _hovered;

    public StoneActionTile(Texture2D? icon, string englishActionLabel, string hoverText, string? shortcut,
        StoneHoverHost? hoverHost, bool active, Control? hoverAnchor = null)
    {
        _icon = icon;
        _hoverText = hoverText;
        _shortcut = shortcut;
        _hoverHost = hoverHost;
        _hoverAnchor = hoverAnchor;
        Active = active;
        Text = ""; // Icon-only tile — NO text underneath the icon!
        Flat = true;
        FocusMode = FocusModeEnum.None;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TextureRepeat = TextureRepeatEnum.Enabled;
        SetMeta("action_label", englishActionLabel);
        AddThemeStyleboxOverride("normal", StoneUi.EmptyStyle);
        AddThemeStyleboxOverride("hover", StoneUi.EmptyStyle);
        AddThemeStyleboxOverride("pressed", StoneUi.EmptyStyle);
        AddThemeStyleboxOverride("disabled", StoneUi.EmptyStyle);
        AddThemeStyleboxOverride("focus", StoneUi.EmptyStyle);

        MouseEntered += () =>
        {
            _hovered = true;
            QueueRedraw();
            _hoverHost?.ShowFor(this, _hoverText, _shortcut, Disabled, _hoverAnchor);
        };
        MouseExited += () =>
        {
            _hovered = false;
            QueueRedraw();
            _hoverHost?.HideFor(this);
        };
        ButtonDown += QueueRedraw;
        ButtonUp += QueueRedraw;
    }

    public override void _ExitTree()
    {
        _hoverHost?.HideFor(this);
    }

    public override void _Draw()
    {
        bool pressed = ButtonPressed;
        var rect = new Rect2(Vector2.Zero, Size);
        string kind = Disabled ? "inset" : pressed ? "inset" : (_hovered || Active) ? "hover" : "tile";
        var bgTex = StoneUi.Marble(kind);
        Color mod = Disabled ? new Color(0.78f, 0.78f, 0.74f, 1f)
            : (_hovered && !pressed) ? new Color(1.08f, 1.05f, 0.98f, 1f) : Colors.White;
        if (bgTex != null)
            DrawTextureRect(bgTex, rect, tile: true, modulate: mod);
        else
            DrawRect(rect, Disabled ? StoneUi.DisabledBg : pressed ? StoneUi.PressedBg : (_hovered || Active) ? StoneUi.HoverBg : StoneUi.TileBg);

        if (Active && !Disabled)
            DrawRect(new Rect2(3, 3, Size.X - 6, Size.Y - 6), new Color(StoneUi.Amber.R, StoneUi.Amber.G, StoneUi.Amber.B, 0.14f));

        StoneUi.DrawBevelFrame(this, Size, inset: pressed || Disabled, brass: false, amberGlow: !Disabled && (_hovered || Active));

        if (_icon != null)
        {
            float pad = 7f;
            float maxSide = MathF.Min(Size.X - pad * 2f, Size.Y - pad * 2f);
            float sz = MathF.Max(20f, MathF.Min(maxSide, 48f));
            var pos = new Vector2((Size.X - sz) * 0.5f, (Size.Y - sz) * 0.5f + (pressed ? 1f : 0f));
            Color iconMod = Disabled ? new Color(0.58f, 0.58f, 0.54f, 0.74f)
                : (_hovered || Active) ? new Color(1.06f, 1.05f, 1.02f, 1f) : new Color(0.96f, 0.96f, 0.95f, 1f);
            // Subtle dark shadow behind icon for rich contrast against stone
            DrawTextureRect(_icon, new Rect2(pos + new Vector2(1.5f, 2f), new Vector2(sz, sz)), false, new Color(0, 0, 0, Disabled ? 0.18f : 0.42f));
            DrawTextureRect(_icon, new Rect2(pos, new Vector2(sz, sz)), false, iconMod);
        }
    }
}

internal sealed partial class StoneItemCell : InventoryCell
{
    private readonly bool _selected;
    private readonly bool _eligible;
    private readonly bool _dimmed;
    private bool _hovered;

    public StoneItemCell(bool selected, bool eligible, bool dimmed)
    {
        _selected = selected;
        _eligible = eligible;
        _dimmed = dimmed;
        Flat = true;
        AddThemeStyleboxOverride("normal", StoneUi.EmptyStyle);
        AddThemeStyleboxOverride("hover", StoneUi.EmptyStyle);
        AddThemeStyleboxOverride("pressed", StoneUi.EmptyStyle);
        AddThemeStyleboxOverride("disabled", StoneUi.EmptyStyle);
        AddThemeStyleboxOverride("focus", StoneUi.EmptyStyle);
        MouseEntered += () => { _hovered = true; QueueRedraw(); };
        MouseExited += () => { _hovered = false; QueueRedraw(); };
    }

    public override void _Draw()
    {
        var rect = new Rect2(Vector2.Zero, Size);
        Color bg = _selected ? new Color("#555038")
            : _hovered && !Disabled ? new Color("#434538")
            : _eligible ? new Color("#383d2e")
            : _dimmed ? new Color("#23251e")
            : StoneUi.InsetBg;
        DrawRect(rect, bg);

        // Sunken slot rim
        DrawRect(new Rect2(0, 0, Size.X, 1), StoneUi.OuterRim);
        DrawRect(new Rect2(0, 0, 1, Size.Y), StoneUi.OuterRim);
        DrawRect(new Rect2(0, Size.Y - 1, Size.X, 1), new Color("#5b5d4e"));
        DrawRect(new Rect2(Size.X - 1, 0, 1, Size.Y), new Color("#5b5d4e"));

        if (_eligible && !_selected)
            DrawRect(new Rect2(1, 1, Size.X - 2, Size.Y - 2), new Color(StoneUi.Amber.R, StoneUi.Amber.G, StoneUi.Amber.B, 0.62f), false, 1.5f);

        if (_selected)
            DrawRect(new Rect2(1, 1, Size.X - 2, Size.Y - 2), StoneUi.Amber, false, 2f);
        else if (_hovered && !Disabled)
            DrawRect(new Rect2(1, 1, Size.X - 2, Size.Y - 2), new Color(StoneUi.Amber.R, StoneUi.Amber.G, StoneUi.Amber.B, 0.78f), false, 1.5f);
    }
}

internal sealed partial class StoneScrollArrow : Button
{
    private readonly bool _up;
    private bool _hovered;

    public StoneScrollArrow(bool up)
    {
        _up = up;
        Flat = true;
        FocusMode = FocusModeEnum.None;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        AddThemeStyleboxOverride("normal", StoneUi.EmptyStyle);
        AddThemeStyleboxOverride("hover", StoneUi.EmptyStyle);
        AddThemeStyleboxOverride("pressed", StoneUi.EmptyStyle);
        AddThemeStyleboxOverride("disabled", StoneUi.EmptyStyle);
        AddThemeStyleboxOverride("focus", StoneUi.EmptyStyle);
        MouseEntered += () => { _hovered = true; QueueRedraw(); };
        MouseExited += () => { _hovered = false; QueueRedraw(); };
        ButtonDown += QueueRedraw;
        ButtonUp += QueueRedraw;
    }

    public override void _Draw()
    {
        bool pressed = ButtonPressed;
        Color bg = Disabled ? StoneUi.DisabledBg : pressed ? StoneUi.PressedBg : _hovered ? StoneUi.HoverBg : StoneUi.TileBg;
        DrawRect(new Rect2(Vector2.Zero, Size), bg);
        StoneUi.DrawBevelFrame(this, Size, inset: pressed || Disabled, brass: false, amberGlow: !Disabled && _hovered);
        float cx = Size.X * 0.5f, cy = Size.Y * 0.5f + (pressed ? 1f : 0f);
        Color arrowCol = Disabled ? new Color("#5c5e50") : _hovered ? StoneUi.Amber : StoneUi.Ivory;
        Vector2[] pts = _up
            ? [new(cx, cy - 3.5f), new(cx + 4.5f, cy + 3f), new(cx - 4.5f, cy + 3f)]
            : [new(cx - 4.5f, cy - 3f), new(cx + 4.5f, cy - 3f), new(cx, cy + 3.5f)];
        DrawColoredPolygon(pts, arrowCol);
    }
}

internal sealed partial class StoneHoverHost : Control
{
    private Control? _owner;
    private Control? _anchor;
    private string _label = "";
    private string? _shortcut;
    private bool _disabled;

    internal void ShowFor(Control owner, string label, string? shortcut, bool disabled, Control? anchor = null)
    {
        _owner = owner;
        _anchor = anchor;
        _label = label;
        _shortcut = shortcut;
        _disabled = disabled;
        QueueRedraw();
    }

    internal void HideFor(Control owner)
    {
        if (_owner != owner) return;
        _owner = null;
        _anchor = null;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_owner == null || !IsInstanceValid(_owner) || !_owner.IsVisibleInTree() || _label.Length == 0) return;

        var font = ThemeDB.FallbackFont;
        const int fontSize = 12;
        const int keySize = 10;
        string text = _label;
        float textW = font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize).X;
        float keyW = string.IsNullOrEmpty(_shortcut) ? 0f : font.GetStringSize(_shortcut, HorizontalAlignment.Left, -1, keySize).X + 10f;
        float padX = 10f;
        float pillW = MathF.Ceiling(textW + keyW + padX * 2f);
        float pillH = 24f;

        var ownerRect = _owner.GetGlobalRect();
        var myPos = GetGlobalRect().Position;
        var localPos = ownerRect.Position - myPos;

        // When inside a 3x3 action panel, float cleanly ABOVE the top border of the 3x3 panel so
        // ZERO sibling icons are ever covered! Otherwise place just above the hovered tile.
        float topY = localPos.Y;
        if (_anchor != null && IsInstanceValid(_anchor) && _anchor.IsVisibleInTree())
            topY = (_anchor.GetGlobalRect().Position - myPos).Y + 4f;

        float px = localPos.X + (ownerRect.Size.X - pillW) * 0.5f;
        px = Math.Clamp(px, 6f, MathF.Max(6f, Size.X - pillW - 6f));
        float py = topY - pillH - 5f;
        if (py < 4f) py = localPos.Y + ownerRect.Size.Y + 6f;
        py = Math.Clamp(py, 4f, MathF.Max(4f, Size.Y - pillH - 4f));

        var pillRect = new Rect2(MathF.Round(px), MathF.Round(py), pillW, pillH);
        DrawRect(new Rect2(pillRect.Position + new Vector2(2, 2), pillRect.Size), new Color(0, 0, 0, 0.55f));
        DrawRect(pillRect, new Color(0.085f, 0.095f, 0.075f, 0.96f));
        DrawRect(pillRect, _disabled ? new Color("#6e6d5d") : StoneUi.Amber, false, 1.2f);

        float baseline = pillRect.Position.Y + pillH * 0.5f + font.GetAscent(fontSize) * 0.36f;
        DrawString(font, new Vector2(pillRect.Position.X + padX, baseline), text, HorizontalAlignment.Left, -1, fontSize,
            _disabled ? StoneUi.Muted : StoneUi.Ivory);
        if (!string.IsNullOrEmpty(_shortcut))
        {
            float keyBase = pillRect.Position.Y + pillH * 0.5f + font.GetAscent(keySize) * 0.36f;
            DrawString(font, new Vector2(pillRect.Position.X + padX + textW + 8f, keyBase), _shortcut,
                HorizontalAlignment.Left, -1, keySize, StoneUi.Amber);
        }
    }
}

internal sealed partial class StoneTopBar : Control
{
    public StoneTopBar(string title, string? subtitle, int timeSlot, int? partyGold, int? partyFood)
    {
        MouseFilter = MouseFilterEnum.Stop;
        var bg = new Panel { MouseFilter = MouseFilterEnum.Ignore };
        bg.AddThemeStyleboxOverride("panel", StoneUi.TopBarStyle);
        AddChild(bg);
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        string titleDisplay = GameText.T(title);
        var titleLbl = StoneUi.Heading(this, titleDisplay, 12, 0, 320, 25, 13, StoneUi.Amber, translate: false);
        float titleW = InventorySurface.Glyph.GetStringSize(titleDisplay, HorizontalAlignment.Left, -1, 13).X;
        titleLbl.Size = new Vector2(MathF.Min(360, titleW + 14), 25);

        if (!string.IsNullOrEmpty(subtitle))
        {
            int sx = (int)titleLbl.Size.X + 16;
            var sub = StoneUi.Body(this, "·   " + subtitle, sx, 0, 340, 25, 12, StoneUi.Muted,
                wrap: false, translate: false, valign: VerticalAlignment.Center);
            sub.Name = "StoneBarSubtitle";
        }

        // Right-aligned live clock (+ optional Gold / Rations chips)
        var right = new HBoxContainer
        {
            Name = "StoneBarRight",
            Alignment = BoxContainer.AlignmentMode.End,
            MouseFilter = MouseFilterEnum.Ignore
        };
        right.AddThemeConstantOverride("separation", 10);
        AddChild(right);
        right.AnchorLeft = 1f; right.AnchorRight = 1f;
        right.OffsetLeft = -330; right.OffsetRight = -12;
        right.OffsetTop = 2; right.OffsetBottom = 24;

        if (partyGold.HasValue)
            AddInlineMetric(right, "gold", partyGold.Value.ToString(), StoneUi.Ivory);
        if (partyFood.HasValue)
            AddInlineMetric(right, "rations", partyFood.Value.ToString(), StoneUi.Sage);

        var clock = new Label
        {
            Name = "StoneBarClock",
            Text = $"{timeSlot / 12:00}:{timeSlot % 12 * 5:00}",
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            CustomMinimumSize = new Vector2(44, 22),
            MouseFilter = MouseFilterEnum.Ignore
        };
        clock.AddThemeFontSizeOverride("font_size", 12);
        clock.AddThemeColorOverride("font_color", StoneUi.Ivory);
        right.AddChild(clock);
    }

    private static void AddInlineMetric(HBoxContainer parent, string icon, string val, Color color)
    {
        var box = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 4);
        if (StoneUi.UiIcon(icon) is { } tex)
        {
            box.AddChild(new TextureRect
            {
                Texture = tex,
                CustomMinimumSize = new Vector2(18, 18),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = TextureFilterEnum.Linear,
                MouseFilter = MouseFilterEnum.Ignore
            });
        }
        var lbl = new Label
        {
            Text = val,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        lbl.AddThemeFontSizeOverride("font_size", 12);
        lbl.AddThemeColorOverride("font_color", color);
        lbl.AddThemeColorOverride("font_shadow_color", new Color("#000000"));
        lbl.AddThemeConstantOverride("shadow_offset_x", 1);
        lbl.AddThemeConstantOverride("shadow_offset_y", 1);
        box.AddChild(lbl);
        parent.AddChild(box);
    }
}
