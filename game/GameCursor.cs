using System.Collections.Generic;
using Godot;

internal enum CursorContext
{
    Default,
    Interact,
    Talk,
    Inspect,
    MagicTarget,
    Move
}

// Manages the custom Ambermoon steel-dagger mouse pointer and keeps a clean context hook
// so contextual cursors (e.g. talk, look, magic targeting, move arrows) can be registered later.
// Native PointingHand / Ibeam shapes on interactive controls remain active unless overridden.
internal static class GameCursor
{
    internal const string DefaultCursorPath = "res://art/interface/ui/cursor_dagger.png";
    internal static readonly Vector2 DefaultHotspot = new(2, 2);

    private static Texture2D? _defaultTexture;
    private static CursorContext _current = CursorContext.Default;
    private static readonly Dictionary<CursorContext, (Texture2D Texture, Vector2 Hotspot)> ContextOverrides = new();

    internal static CursorContext Current => _current;
    internal static Texture2D? DefaultTexture => _defaultTexture;

    internal static void ApplyDefault()
    {
        if (DisplayServer.GetName() == "headless") return;
        _defaultTexture ??= ResourceLoader.Exists(DefaultCursorPath) ? GD.Load<Texture2D>(DefaultCursorPath) : null;
        if (_defaultTexture == null) return;
        _current = CursorContext.Default;
        Input.SetCustomMouseCursor(_defaultTexture, Input.CursorShape.Arrow, DefaultHotspot);
    }

    internal static void RegisterContext(CursorContext context, Texture2D texture, Vector2 hotspot)
    {
        ContextOverrides[context] = (texture, hotspot);
        if (_current == context && DisplayServer.GetName() != "headless")
            Input.SetCustomMouseCursor(texture, Input.CursorShape.Arrow, hotspot);
    }

    internal static void ClearContext(CursorContext context)
    {
        ContextOverrides.Remove(context);
        if (_current == context) ApplyCurrent();
    }

    internal static void SetContext(CursorContext context)
    {
        if (_current == context) return;
        _current = context;
        ApplyCurrent();
    }

    private static void ApplyCurrent()
    {
        if (DisplayServer.GetName() == "headless") return;
        if (ContextOverrides.TryGetValue(_current, out var custom))
        {
            Input.SetCustomMouseCursor(custom.Texture, Input.CursorShape.Arrow, custom.Hotspot);
            return;
        }
        if (_defaultTexture != null)
            Input.SetCustomMouseCursor(_defaultTexture, Input.CursorShape.Arrow, DefaultHotspot);
    }

    internal static void Release()
    {
        if (DisplayServer.GetName() != "headless")
            Input.SetCustomMouseCursor(null, Input.CursorShape.Arrow);
        ContextOverrides.Clear();
        _defaultTexture = null;
        _current = CursorContext.Default;
    }
}
