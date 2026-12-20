using System;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    private async Task CheckAspect()
    {
        if (!Rendered) throw new InvalidOperationException("The aspect check samples the rendered game window");
        var window = GetWindow();
        var cellar = _game.Cellar;
        var initialSize = window.Size;
        var initialMode = window.Mode;
        House.RestorePose(new(2,3),3);
        await Tap(Key.A);
        await AcknowledgeCellarArrival();
        Check(_game.Below,"Enter the cellar through the stairs");
        Check(cellar.RestorePose(new(11.22f,9.62f),Mathf.Pi/2,false),"Face the closed cellar door near the well");
        var leaf = cellar.GetNode<MeshInstance3D>("Labyrinth/Door_12_9/Leaf");
        using var magenta = new StandardMaterial3D {
            AlbedoColor = Colors.Magenta, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled, DisableFog = true
        };
        try
        {
            foreach (string layout in new[]{"default","letterboxed","maximized"})
            {
                window.Mode = layout == "maximized" ? Window.ModeEnum.Maximized : Window.ModeEnum.Windowed;
                if (layout != "maximized") window.Size = layout == "default" ? new(960,600) : new(800,600);
                await Frames(18);

                await MeasureCamera(cellar.GetViewport(), "Cellar", layout);
                if (layout == "default") await CaptureArtwork("cellar-door");
                leaf.MaterialOverride = magenta;
                var planks = await DisplayedMarker();
                leaf.MaterialOverride = null;
                // 40/128 of a tile across, and 52/80 of a 341/512-tile wall high.
                const float sourceAspect = (52f / 80 * 341 / 512) / (40f / 128);
                Check(Math.Abs((float)planks.Y/planks.X - sourceAspect) < .035f,
                    $"{layout} door leaf on screen {planks.X} × {planks.Y} px, faithful to its painted panel");

                _game.ToggleTown(); await Frames(2);
                var town = _game.Town!;
                Check(town.RestorePose(new(15.5f,26.9f),0,0),"Face the tavern exterior");
                await MeasureCamera(town.GetViewport(), "Spannenberg", layout);
                if (layout == "default") await CaptureArtwork("tavern-door");
                _game.ToggleTown(); await Frames(2);
                Check(_game.Below && !_game.InTown,"Return to the same cellar door");
            }
        }
        finally
        {
            leaf.MaterialOverride = null;
            window.Mode = Window.ModeEnum.Windowed;
            window.Size = initialSize;
            window.Mode = initialMode;
        }

        async Task MeasureCamera(Viewport view, string place, string layout)
        {
            var camera = view.GetCamera3D();
            Check(view.GetVisibleRect().Size.Y == window.Size.Y,$"{place} fills the {window.Size.Y}-pixel window height");
            using var quad = new QuadMesh { Size = new(.13f,.13f), Material = magenta };
            var square = new MeshInstance3D { Mesh = quad, Position = new(0,0,-.4f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            camera.AddChild(square);
            try
            {
                var rendered = await DisplayedMarker();
                Check(rendered.X > 60 && Math.Abs(rendered.X-rendered.Y) <= 2,
                    $"{place} {layout}: client {window.Size}, world {view.GetVisibleRect().Size}, square {rendered.X} × {rendered.Y} output pixels");
            }
            finally { square.Free(); }
        }

        async Task CaptureArtwork(string subject)
        {
            foreach (bool redrawn in new[]{false,true})
            {
                if (_game.RestoredArtwork != redrawn) await Tap(Key.B);
                await Frames(2);
                await Capture(subject + (redrawn ? "-redrawn" : "-classic"));
            }
        }
    }

    // Sample the composited root window. Measuring only the 3D framebuffer would
    // miss a later stretch by the TextureRect below the portrait strip.
    private async Task<Vector2I> DisplayedMarker()
    {
        await Frames(3);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        using var frame = GetViewport().GetTexture().GetImage();
        frame.Convert(Image.Format.Rgb8);
        var rgb = frame.GetData();
        int width = frame.GetWidth(), minX = width, minY = frame.GetHeight(), maxX = -1, maxY = -1;
        for (int i=0; i<rgb.Length; i+=3)
        {
            if (rgb[i]<245 || rgb[i+1]>12 || rgb[i+2]<245) continue;
            int x = i/3 % width, y = i/3 / width;
            minX = Math.Min(x,minX); maxX = Math.Max(x,maxX);
            minY = Math.Min(y,minY); maxY = Math.Max(y,maxY);
        }
        if (maxX < minX) throw new InvalidOperationException("3D measurement target missing from the window");
        return new(maxX-minX+1,maxY-minY+1);
    }
}
