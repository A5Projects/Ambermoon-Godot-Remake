using System;
using System.IO;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    private async Task CheckRoofs()
    {
        if (!_game.InTown) { _game.ToggleTown(); await Frames(2); }
        var town = _game.Town!;
        if (!_game.RestoredArtwork) await Tap(Key.B);
        town.SetModels(true); // Same scenery as the matching pre-change captures.
        var roof = town.FindChild("PaintedTown",true,false).GetNode<MeshInstance3D>("roof");
        var trim = roof.GetParent().GetNode<MeshInstance3D>("bargeboard");
        var classic = town.FindChild("OriginalTown",true,false);
        Check(classic.GetNodeOrNull<MeshInstance3D>("roof") == null,"Original art uses its published roofline");
        using var tileMarker = Marker(Colors.Magenta);
        using var trimMarker = Marker(Colors.Lime);
        _game.SetProcess(false);
        _game.SetProcessInput(false);
        try
        {
            town.People.Elapsed = 0;
            foreach (var (street,feet,heading,pitch) in new (string,Vector2,float,float)[] {
                ("tavern",new(21.3f,28.5f),-.40f*Mathf.Pi,.17f),
                ("south",new(26.55f,28.58f),-.17f*Mathf.Pi,.12f),
                ("palace",new(15.20f,9.81f),-.025f*Mathf.Pi,.20f),
                ("merchant",new(26.65f,20.48f),-.42f*Mathf.Pi,.26f)
            })
            {
                Check(town.RestorePose(feet,heading,pitch),"Stand in "+street+" street");
                using var covered = await TownFrame(town.GetViewport());
                Check(town.Feet == feet && Mathf.IsEqualApprox(town.Heading,heading) && Mathf.IsEqualApprox(town.Pitch,pitch),
                    street+" camera matches its recorded position and angles");
                if (covered.SavePng(Path.Combine(_out,street+".png")) != Error.Ok)
                    throw new IOException("Roof capture");
                roof.MaterialOverride = tileMarker; trim.MaterialOverride = trimMarker;
                using var marked = await TownFrame(town.GetViewport());
                roof.MaterialOverride = null; trim.MaterialOverride = null;
                var rgb = marked.GetData();
                int tilePixels = 0, timberPixels = 0;
                for (int i=0; i<rgb.Length; i+=3)
                {
                    if (rgb[i]>245 && rgb[i+1]<10 && rgb[i+2]>245) tilePixels++;
                    if (rgb[i]<10 && rgb[i+1]>245 && rgb[i+2]<10) timberPixels++;
                }
                Check(tilePixels>150 && timberPixels>150,
                    $"{street} shows {tilePixels} roof pixels and {timberPixels} timber pixels in the final street view");
            }
        }
        finally
        {
            roof.MaterialOverride = null; trim.MaterialOverride = null;
            _game.SetProcessInput(true);
            _game.SetProcess(true);
        }

        static StandardMaterial3D Marker(Color color) => new() {
            AlbedoColor = color, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled, DisableFog = true
        };
    }
}
