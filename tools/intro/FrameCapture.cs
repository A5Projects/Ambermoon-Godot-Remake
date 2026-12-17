using System;
using System.IO;
using Silk.NET.OpenGL;

namespace Ambermoon;

partial class GameWindow
{
    FileStream captureFrames;
    GL captureGl;
    byte[] capturePixels;
    int capturedFrames;

    void CaptureIntroFrame()
    {
        if (intro == null) return;
        if (captureFrames == null)
        {
            captureFrames = File.Create(Environment.GetEnvironmentVariable("AMBERMOON_INTRO_CAPTURE")!);
            captureGl = GL.GetApi(window.GLContext);
        }

        var view = renderView.RenderScreenArea;
        if (view.Width != 320 || view.Height != 200)
            throw new InvalidOperationException($"Expected a 320 × 200 intro frame, got {view.Width} × {view.Height}.");
        capturePixels ??= new byte[320*200*3];
        captureGl.ReadBuffer(GLEnum.Back);
        captureGl.PixelStore(PixelStoreParameter.PackAlignment,1);
        captureGl.ReadPixels<byte>(view.X,view.Y,320,200,GLEnum.Rgb,GLEnum.UnsignedByte,capturePixels);
        captureFrames.Write(capturePixels);
        capturedFrames++;

        // Advance the actual reference player by one Amiga tick per exported frame.
        intro.Update(1.0/50.0);
        if (intro == null)
        {
            captureFrames.Dispose();
            Console.WriteLine($"Captured {capturedFrames} intro frames.");
            window.Close();
        }
    }
}
