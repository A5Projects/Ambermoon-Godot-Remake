using System.Collections.Generic;
using Godot;

internal enum Artwork { Original, Classic2x, Redrawn }

internal static class ClassicPixels
{
    internal static Texture2D Texture(string area, string filename) =>
        GD.Load<Texture2D>($"res://art/classic2x/{area}/{filename}");
}

// Keep the source registration, animation frame and world size on the same sprite.
internal sealed class ClassicSprites
{
    private readonly List<(Sprite3D Sprite, Texture2D Native, Texture2D Twice, float PixelSize)> _sprites = new();

    internal void Add(Sprite3D sprite, Texture2D twice) =>
        _sprites.Add((sprite, sprite.Texture, twice, sprite.PixelSize));

    internal void SetDoubleResolution(bool twice)
    {
        foreach (var item in _sprites)
        {
            item.Sprite.Texture = twice ? item.Twice : item.Native;
            item.Sprite.PixelSize = twice ? item.PixelSize * .5f : item.PixelSize;
        }
    }
}
