using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Godot;

public partial class Expedition
{
    private async Task SaveScreenshot()
    {
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var frame = GetWindow().GetTexture().GetImage();
            var png = frame.SavePngToBuffer();
            if (png.Length == 0) throw new IOException("Could not encode the current game window.");

            var gameFolder = PortableSaves.WritableBaseDirectory();
            var folder = Directory.CreateDirectory(Path.Combine(gameFolder, "screenshots")).FullName;
            var stem = "shot_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
            // Write the complete PNG before giving it the final name. Two game
            // windows can take screenshots in the same folder and millisecond.
            string temporary = Path.Combine(folder, Path.GetRandomFileName());
            var stream = new FileStream(temporary, FileMode.CreateNew, System.IO.FileAccess.Write, FileShare.None);
            try
            {
                using (stream) stream.Write(png);
                for (int i = 0; ; ++i)
                {
                    string path = Path.Combine(folder, (i == 0 ? stem : $"{stem}_{i}") + ".png");
                    try { File.Move(temporary, path); break; }
                    catch (IOException) when (File.Exists(path)) { }
                }
            }
            finally { File.Delete(temporary); }
            Notify("Screenshot saved to screenshots/");
        }
        catch (Exception error)
        {
            Notify("Could not save screenshot");
            GD.PushWarning("Screenshot: " + error.Message);
        }
    }
}
