using System;
using System.IO;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    private async Task CheckHedges()
    {
        SetLightingHour(12); // The colour-key check measures against the turquoise noon sky.
        if (!_game.InTown) { _game.ToggleTown(); await Frames(2); }
        var town = _game.Town!;
        _game.SetProcess(false);
        try
        {
            town.People.Elapsed = 0;
            if (_game.RestoredArtwork) await Tap(Key.B);
            foreach (bool doubled in new[] { false, true })
            {
                if (_game.Classic2x != doubled) await Tap(Key.P);
                Check(!_game.RestoredArtwork && _game.Classic2x == doubled,"Inspect the selected classic artwork");
                string scale = doubled ? "2x" : "1x";
                Check(town.RestorePose(new(9.38f,9.38f),.75f*Mathf.Pi,.11f),"View both faces of the park's northwest hedge corner");
                await Inspect("corner",13,scale);
                Check(town.RestorePose(new(15.5f,22.07f),0,.07f),"Look through the southern hedge opening towards Otram");
                await Inspect("opening",14,scale);
            }
        }
        finally { _game.SetProcess(true); }

        async Task Inspect(string name,int id,string scale)
        {
            var geometry = town.FindChild("OriginalTown",true,false);
            var wall = geometry.GetNode<MeshInstance3D>($"wall_{id}");
            var material = (ShaderMaterial)wall.Mesh.SurfaceGetMaterial(0);
            Check(material.GetShaderParameter("cutout").AsBool(),name + " uses its foliage mask");
            var view = town.GetViewport();
            using var actual = await TownFrame(view);
            if (actual.SavePng(Path.Combine(_out,$"hedge-{name}-{scale}.png")) != Error.Ok)
                throw new IOException("Hedge capture");
            try
            {
                // Where the opaque quad would cover the view, compare the ordinary
                // frame with the actual scenery behind it (sky or park path).
                material.SetShaderParameter("cutout",false);
                using var opaque = await TownFrame(view);
                wall.Hide();
                using var background = await TownFrame(view);
                var a = actual.GetData(); var o = opaque.GetData(); var b = background.GetData();
                int width = actual.GetWidth(), height = actual.GetHeight();
                var area = id == 13 ? new Rect2I(width/5,height/6,3*width/5,height/2)
                    : new Rect2I(2*width/5,height/2,width/5,height/3);
                int revealed = 0, leaves = 0, blue = 0;
                for (int y=area.Position.Y; y<area.End.Y; y++)
                for (int x=area.Position.X; x<area.End.X; x++)
                {
                    int i = 3*(y*width+x);
                    if (a[i+2] > a[i+1]+35 && a[i+1] > a[i]+30) blue++;
                    if (Difference(o,b,i) < 70) continue;
                    if (Difference(a,b,i) < 5) revealed++;
                    else if (Difference(a,o,i) < 5) leaves++;
                }
                Check(blue == 0,$"{name} {scale} has no opaque blue outline");
                Check(revealed > 200 && leaves > 200,
                    $"{name} {scale} shows {revealed} background pixels through the cutout alongside {leaves} opaque foliage pixels");
                if (id == 13) CheckCanopyEdge(wall,view.GetCamera3D(),a,b,width,height,scale);
            }
            finally
            {
                wall.Show();
                material.SetShaderParameter("cutout",true);
            }
        }

        void CheckCanopyEdge(MeshInstance3D wall,Camera3D eye,byte[] actual,byte[] backdrop,int width,int height,string scale)
        {
            using var source = GD.Load<Texture2D>("res://art/town/original/wall_13.png").GetImage();
            if (source.IsCompressed()) source.Decompress();
            int samples = 0, seams = 0;
            float top = wall.Mesh.GetAabb().End.Y;
            for (int i=2; i<source.GetWidth()-2; i++)
            {
                // Sample only clear stretches of the native crown, leaving a
                // two-texel margin around real leaf tips and their antialiasing.
                bool clear = true;
                for (int y=0; y<3 && clear; y++)
                for (int x=i-2; x<=i+2; x++) clear &= source.GetPixel(x,y).A < .5f;
                if (!clear) continue;
                float u = (i+.5f)/source.GetWidth();
                foreach (var vertex in new[] { new Vector3(10,top,10+u),new Vector3(11-u,top,10) })
                {
                    var point = eye.UnprojectPosition(wall.ToGlobal(vertex)).Floor();
                    int x = (int)point.X, y = (int)point.Y;
                    if (x<0 || x>=width || y<1 || y>=height-1) continue;
                    for (int row=y-1; row<=y+1; row++)
                    {
                        samples++;
                        if (Difference(actual,backdrop,3*(row*width+x)) > 3) seams++;
                    }
                }
            }
            Check(samples > 50 && seams == 0,
                $"{scale} has clear sky at all {samples} projected upper-edge samples on both hedge faces ({seams} seams)");
        }

        static int Difference(byte[] a,byte[] b,int i) =>
            Math.Abs(a[i]-b[i]) + Math.Abs(a[i+1]-b[i+1]) + Math.Abs(a[i+2]-b[i+2]);
    }
}
