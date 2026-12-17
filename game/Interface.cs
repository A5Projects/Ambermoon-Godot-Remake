using Godot;

// Fixed 960 x 600 composition. World pixels and the screen-space interface scale separately.
internal static class Interface
{
    public static readonly Color Ink = new("#242421");
    public static readonly Color Edge = new("#77735f");
    public static readonly Color Gold = new("#f1cf83");
    public static readonly Color Paper = new("#f3ebd7");
    public static readonly Color Muted = new("#c1beac");

    public static NinePatchRect Frame(Control parent, int x, int y, int w, int h)
    {
        return Put(parent, new NinePatchRect {
            Texture = GD.Load<Texture2D>("res://art/interface/frame.png"),
            PatchMarginLeft = 8, PatchMarginTop = 7, PatchMarginRight = 8, PatchMarginBottom = 8,
            AxisStretchHorizontal = NinePatchRect.AxisStretchMode.TileFit,
            AxisStretchVertical = NinePatchRect.AxisStretchMode.TileFit,
            DrawCenter = false, MouseFilter = Control.MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest
        }, x,y,w,h);
    }

    public static TextureRect Emblem(Control parent,int index,int x,int y,int w,int h)
    {
        var atlas = new AtlasTexture { Atlas = GD.Load<Texture2D>("res://art/interface/buttons.png"),
            Region = new Rect2(index % 8 * 32,index / 8 * 13,32,13) };
        return Put(parent,new TextureRect { Texture = atlas, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = Control.MouseFilterEnum.Ignore },x,y,w,h);
    }

    public static T Put<T>(Control parent, T child, float x, float y, float w, float h) where T : Control
    {
        child.Position = new Vector2(x, y);
        child.Size = new Vector2(w, h);
        parent.AddChild(child);
        return child;
    }

    public static StyleBoxFlat Box(Color face, Color line, int border = 1)
    {
        var box = new StyleBoxFlat { BgColor = face, BorderColor = line };
        box.SetBorderWidthAll(border);
        return box;
    }

    public static void Rule(Control parent,int x,int y,int width,int height,string color)
    {
        Put(parent,new ColorRect { Color = new Color(color), MouseFilter = Control.MouseFilterEnum.Ignore },
            x,y,width,height);
    }

    // Warm brass inset corners echo the small framed portraits in the original UI.
    public static void Mount(Control parent,int x,int y,int width,int height)
    {
        foreach (int side in new[] { -1, 1 })
        foreach (int end in new[] { -1, 1 })
        {
            int sx = side < 0 ? x : x + width - 8;
            int sy = end < 0 ? y : y + height - 2;
            Rule(parent,sx,sy,8,2,"#ba9b67");
            Rule(parent,side < 0 ? sx : sx+6,end < 0 ? sy+2 : sy-4,2,4,"#9f8257");
        }
    }

    public static Panel Panel(Control parent, int x, int y, int w, int h, Color fill, Color edge)
    {
        var panel = Put(parent, new Panel(), x, y, w, h);
        panel.AddThemeStyleboxOverride("panel", Box(fill, edge));
        return panel;
    }

    public static Label Text(Control parent, string text, int x, int y, int w, int h,
        int size, Color color, bool serif = false)
    {
        var label = Put(parent, new Label { Text = GameText.T(text), VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore }, x, y, w, h);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        if (serif) label.AddThemeFontOverride("font", new SystemFont { FontNames = new[] { "Georgia", "DejaVu Serif", "serif" } });
        return label;
    }

    public static CanvasItem.TextureFilterEnum PortraitFilter(Texture2D? texture, string path) =>
        texture != null && texture.GetWidth() >= 128 &&
        (path.Contains("/redrawn/", System.StringComparison.OrdinalIgnoreCase) ||
         path.Contains("/redrawn_", System.StringComparison.OrdinalIgnoreCase))
            ? CanvasItem.TextureFilterEnum.LinearWithMipmaps
            : CanvasItem.TextureFilterEnum.Nearest;

    public static TextureRect Picture(Control parent, string path, int x, int y, int w, int h)
    {
        var texture = GD.Load<Texture2D>(path);
        return Put(parent, new TextureRect { Texture = texture,
            TextureFilter = PortraitFilter(texture, path), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore }, x,y,w,h);
    }

    public static Button Button(Control parent, string text, int x, int y, int w, int h, System.Action action)
    {
        var button = Put(parent, new Button { Text = GameText.T(text), FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand }, x,y,w,h);
        button.AddThemeStyleboxOverride("normal", Box(new Color("#37372f"), Edge));
        button.AddThemeStyleboxOverride("hover", Box(new Color("#514b38"), Gold));
        button.AddThemeStyleboxOverride("pressed", Box(Ink, Gold));
        button.AddThemeFontSizeOverride("font_size", 16);
        button.AddThemeColorOverride("font_color", Paper);
        button.Pressed += action;
        return button;
    }
}
