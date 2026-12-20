using System.Text;
using Godot;

// Maps ~RUN1~..~NORM~ spans to Unicode Private Use Area codepoints U+E100..U+E11D backed
// by the authentic 1993 Thalion Ambermoon 5x5 rune glyphs (indices 64..93 in glyphs.png).
internal static class RuneText
{
    internal const char FirstRune = '\uE100';
    internal const char LastRune = '\uE11D';
    const int BaseFontSize = 14;
    const int PixelScale = 2; // 5x5 original glyph -> crisp 10x10 pixel rune at 14px UI size
    const int GlyphW = 5 * PixelScale;
    const int GlyphH = 5 * PixelScale;
    const int CellSize = 12; // 10x10 glyph + 1px transparent padding on all sides

    // Exact 5x5 bitmasks (bit py*5+px) extracted from res://art/inventory/glyphs.png (glyphs 64..93).
    static readonly int[] GlyphMasks =
    [
        0x1BDBCE3, // A (64)
        0x1B7EDE7, // B (65)
        0x1B79C63, // C (66)
        0x135DD67, // D (67)
        0x1B9FF3B, // E (68)
        0x18E7B7E, // F (69)
        0x037CDF3, // G (70)
        0x077E1E7, // H (71)
        0x0718C67, // I (72)
        0x0BB8D77, // J (73)
        0x037FE73, // K (74)
        0x0E2BA8E, // L (75)
        0x0F9AE6F, // M (76)
        0x0E23B71, // N (77)
        0x1B7115B, // O (78)
        0x033BF6F, // P (79)
        0x1B7109B, // Q (80)
        0x0E255C4, // R (81)
        0x1BE6318, // S (82)
        0x031EDE7, // T (83)
        0x1B7114E, // U (84)
        0x1BF6FDC, // V (85)
        0x0E23B6E, // W (86)
        0x04654C4, // X (87)
        0x19DFF73, // Y (88)
        0x19D775C, // Z (89)
        0x15AB9C4, // Ö (90)
        0x1B76DDB, // Ü (91)
        0x1BFEDE7, // Ä (92)
        0x18E6B98, // ß (93)
    ];

    static FontFile? _font;
    static bool _installed;

    internal static FontFile? Font
    {
        get
        {
            EnsureFontInstalled();
            return _font;
        }
    }

    internal static bool ContainsRunes(string? text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        foreach (char c in text)
            if (c is >= FirstRune and <= LastRune) return true;
        return false;
    }

    internal static char ToRune(char c) => c switch
    {
        >= 'A' and <= 'Z' => (char)(FirstRune + (c - 'A')),
        >= 'a' and <= 'z' => (char)(FirstRune + (c - 'a')),
        'Ö' or 'ö' => (char)(FirstRune + 26),
        'Ü' or 'ü' => (char)(FirstRune + 27),
        'Ä' or 'ä' => (char)(FirstRune + 28),
        'ß' => (char)(FirstRune + 29),
        _ => c
    };

    internal static string Encode(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        EnsureFontInstalled();
        var sb = new StringBuilder(text.Length);
        foreach (char c in text) sb.Append(ToRune(c));
        return sb.ToString();
    }

    internal static void EnsureFontInstalled()
    {
        if (_installed) return;
        _installed = true;
        _font = BuildRuneFont();
        AttachFallback(ThemeDB.FallbackFont, _font);
        AttachFallback(InventorySurface.Glyph, _font);
    }

    static void AttachFallback(Font? target, FontFile runeFont)
    {
        if (target == null) return;
        var list = target.Fallbacks;
        if (list.Contains(runeFont)) return;
        list.Add(runeFont);
        target.Fallbacks = list;
    }

    static FontFile BuildRuneFont()
    {
        const int cols = 16;
        const int rows = 2;
        var atlas = Image.CreateEmpty(cols * CellSize, rows * CellSize, false, Image.Format.Rgba8);
        var white = new Color(1f, 1f, 1f, 1f);

        for (int i = 0; i < GlyphMasks.Length; i++)
        {
            int mask = GlyphMasks[i];
            int dx0 = (i % cols) * CellSize + 1;
            int dy0 = (i / cols) * CellSize + 1;
            for (int py = 0; py < 5; py++)
            {
                for (int px = 0; px < 5; px++)
                {
                    if ((mask & (1 << (py * 5 + px))) == 0) continue;
                    for (int sy = 0; sy < PixelScale; sy++)
                        for (int sx = 0; sx < PixelScale; sx++)
                            atlas.SetPixel(dx0 + px * PixelScale + sx, dy0 + py * PixelScale + sy, white);
                }
            }
        }

        var font = new FontFile
        {
            FixedSize = BaseFontSize,
            FixedSizeScaleMode = TextServer.FixedSizeScaleMode.Enabled,
            Antialiasing = TextServer.FontAntialiasing.None,
            SubpixelPositioning = TextServer.SubpixelPositioning.Disabled,
            AllowSystemFallback = false,
            GenerateMipmaps = false
        };
        var sizeKey = new Vector2I(BaseFontSize, 0);
        font.SetCacheAscent(0, BaseFontSize, 11f);
        font.SetCacheDescent(0, BaseFontSize, 3f);
        font.SetTextureImage(0, sizeKey, 0, atlas);

        for (int i = 0; i < GlyphMasks.Length; i++)
        {
            int glyph = FirstRune + i;
            int gx = (i % cols) * CellSize + 1;
            int gy = (i / cols) * CellSize + 1;
            font.SetGlyphTextureIdx(0, sizeKey, glyph, 0);
            font.SetGlyphUVRect(0, sizeKey, glyph, new Rect2(gx, gy, GlyphW, GlyphH));
            font.SetGlyphSize(0, sizeKey, glyph, new Vector2(GlyphW, GlyphH));
            font.SetGlyphOffset(0, sizeKey, glyph, new Vector2(0f, -GlyphH));
            font.SetGlyphAdvance(0, BaseFontSize, glyph, new Vector2(GlyphW + 2, 0f));
        }

        return font;
    }
}
