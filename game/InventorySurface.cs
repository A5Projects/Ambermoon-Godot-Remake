using System;
using Godot;
using static Interface;

// The two original layouts are 320×163, below the 37-pixel party bar.
// All slots use the original coordinates and all symbols use nearest sampling.
internal static class InventorySurface
{
    internal static readonly Color Ivory = new("#fff4d2"), Amber = new("#ffcf72"), Sage = new("#d4d7b8");
    private static readonly Color Stone = new("#656554"), Shadow = new("#27291f");
    private static Font? _glyph;
    internal static Font Glyph => _glyph ??= GD.Load<Font>(Items.Art + "ambermoon.fnt");
    internal static void Release() => _glyph = null;

    internal static Control Create(Control parent, string title, int layout, InventoryState state, Action close,bool memberHeader=false)
    {
        var root = Put(parent,new ColorRect { Color = new("#32352b"), TextureFilter = CanvasItem.TextureFilterEnum.Nearest },0,0,960,600);
        var head = Panel(root,0,0,960,111,new("#393c32"),new("#171a16"));
        Rule(head,0,3,960,3,"#8c8d75");
        Rule(head,0,104,960,3,"#a4a083");
        if(!memberHeader)
        {
            Label(head,title,29,25,516,55,28,Amber);
            Label(head,GameText.F($"Gold {state.Gold}"),544,17,192,32,14,Ivory);
            Label(head,GameText.F($"Food {state.Food}"),544,51,192,32,14,Sage);
            StoneButton(head,"Leave",764,30,162,48,close,"Close (Esc)").Name = "Leave";
        }
        var body = Put(root,new ColorRect { Color = new("#525448") },0,111,960,489);
        Picture(body,Items.Art + (layout == 7 ? "conversation.png" : $"layout_{layout:00}.png"),0,0,960,489);
        return root;
    }

    internal static Label Label(Control p, string s,int x,int y,int w,int h,int size,Color color)
    {
        var label = Interface.Text(p,s,x,y,w,h,size,color);
        label.AddThemeFontOverride("font",Glyph);
        label.AddThemeColorOverride("font_shadow_color",new("#29281c"));
        label.AddThemeConstantOverride("shadow_offset_x",size >= 21 ? 3 : 2);
        label.AddThemeConstantOverride("shadow_offset_y",size >= 21 ? 3 : 2);
        label.ClipText = true;
        return label;
    }

    internal static Label Detail(Control p,string s,int x,int y,int w,int h,int size=15)
    {
        var label = Interface.Text(p,s,x,y,w,h,size,Ivory);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.VerticalAlignment = VerticalAlignment.Top;
        label.AddThemeConstantOverride("line_spacing",2);
        label.Size = new Vector2(w, h);
        return label;
    }

    private static StyleBoxFlat Relief(Color face,bool pressed)
    {
        var box = Box(face,Shadow,3);
        box.BorderColor = pressed ? new("#ded5a8") : new("#a6a68c");
        box.ShadowColor = Shadow;
        box.ShadowSize = 1;
        box.ShadowOffset = new(2,2);
        return box;
    }
    internal static Button StoneButton(Control p,string text,int x,int y,int w,int h,Action action,string tip="")
    {
        var b = Interface.Button(p,text,x,y,w,h,action);
        b.AddThemeFontOverride("font",Glyph);
        int fontSize = 14;
        if (b.Text.Length > 0)
        {
            float needed = Glyph.GetStringSize(b.Text, HorizontalAlignment.Left, -1, fontSize).X;
            if (needed > w - 12) fontSize = needed * 11f / 14f <= w - 10 ? 11 : 10;
        }
        b.AddThemeFontSizeOverride("font_size",fontSize);
        b.ClipText = true;
        b.AddThemeColorOverride("font_color",Ivory);
        b.AddThemeStyleboxOverride("normal",Relief(Stone,false));
        b.AddThemeStyleboxOverride("hover",Relief(new("#777b61"),false));
        b.AddThemeStyleboxOverride("pressed",Relief(Shadow,true));
        b.AddThemeStyleboxOverride("disabled",Relief(new("#46483a"),false));
        b.TooltipText = GameText.T(tip);
        return b;
    }

    internal static AtlasTexture Icon(int graphic) => new() { Atlas = GD.Load<Texture2D>(CampaignEdition.Path(Items.Art+"items_atlas.png")),
        Region = new Rect2(graphic%16*16,graphic/16*16,16,16) };
    internal static void Image(Control p, Texture2D texture,int x,int y,int w,int h)
    {
        Put(p,new TextureRect { Texture = texture, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest },x,y,w,h);
    }

    internal static InventoryCell Cell(Control root,InventorySlot slot,int x,int y,int w,int h,string key,
        string tip,bool selected,Action select,Action? activate = null,Action<int>? scroll = null,
        Action<string>? drop = null, bool blocked = false,Action? doubleClick = null,bool draggable = false)
    {
        var cell = Put(root,new InventoryCell { Name = key, SlotKey = key, DropItem = drop,
            CanDrag = (draggable || drop != null) && !slot.Empty && !slot.Immovable, TooltipText = GameText.T(tip),
            MouseDefaultCursorShape = Control.CursorShape.PointingHand, FocusMode = Control.FocusModeEnum.None },x,y,w,h);
        cell.AddThemeStyleboxOverride("normal",Box(selected ? new Color("#736b45") : new Color(0,0,0,0),Amber,selected ? 2 : 0));
        cell.AddThemeStyleboxOverride("hover",Box(new Color(.67f,.63f,.38f,.37f),Amber,2));
        cell.AddThemeStyleboxOverride("pressed",Box(new("#625d41"),Amber,2));
        cell.Pressed += select;
        cell.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true } m)
            {
                if (m.ButtonIndex == MouseButton.Left && m.DoubleClick && doubleClick != null)
                {
                    cell.AcceptEvent();
                    doubleClick();
                    return;
                }
                if (m.ButtonIndex == MouseButton.Right && activate != null) { activate(); cell.AcceptEvent(); }
                if (m.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp && scroll != null)
                { scroll(m.ButtonIndex == MouseButton.WheelDown ? 1 : -1); cell.AcceptEvent(); }
            }
        };
        if (!slot.Empty || blocked)
        {
            var texture = Icon(blocked ? 0 : Items.Get(slot.Id).GraphicIndex);
            cell.ItemImage = texture;
            Image(cell,texture,(w-48)/2,Math.Max(0,(h-48)/2-(h>55?6:0)),48,48);
            if (slot.Amount > 1)
            {
                var qty = Label(cell,slot.Amount == 255 ? "*" : slot.Amount.ToString(),0,h-21,w-2,20,14,Ivory);
                qty.HorizontalAlignment = HorizontalAlignment.Right;
            }
        }
        return cell;
    }
    internal static string NameOf(InventorySlot slot) => slot.Empty ? "Empty" : Items.Get(slot.Id).Title;
}

internal partial class InventoryCell : Button
{
    internal static event Action<string>? DragStarted;
    internal static event Action? DragEnded;
    internal static void NotifyDragStarted(string slotKey) => DragStarted?.Invoke(slotKey);
    internal static void NotifyDragEnded() => DragEnded?.Invoke();
    internal string SlotKey = "";
    internal bool CanDrag;
    internal Texture2D? ItemImage;
    internal Action<string>? DropItem;
    internal Func<string, bool>? CanAcceptDrop;
    public override Variant _GetDragData(Vector2 position)
    {
        if (!CanDrag || ItemImage == null) return default;
        var preview = new TextureRect { Texture = ItemImage, CustomMinimumSize = new(48,48),
            TextureFilter = TextureFilterEnum.Nearest, MouseFilter = MouseFilterEnum.Ignore };
        SetDragPreview(preview);
        DragStarted?.Invoke(SlotKey);
        return SlotKey;
    }
    public override void _Notification(int what)
    {
        if (what == NotificationDragEnd)
            DragEnded?.Invoke();
    }
    public override bool _CanDropData(Vector2 position, Variant data) => DropItem != null &&
        data.VariantType == Variant.Type.String &&
        (CanAcceptDrop != null
            ? CanAcceptDrop(data.AsString())
            : data.AsString().StartsWith("Bag") || data.AsString().StartsWith("Worn"));
    public override void _DropData(Vector2 position, Variant data) => DropItem?.Invoke(data.AsString());
}
