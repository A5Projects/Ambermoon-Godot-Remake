using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckCityCaveVisuals()
    {
        var g = _game;
        var q = g.Journal;
        g.SetProcess(false);

        // Verify all new painted sky/horizon, Illien wall/pole, and remaining cave resources exist
        foreach (string res in new[] {
            "res://art/town/redrawn/summer-sky.png",
            "res://art/world/sky/horizon0_hd.png",
            "res://art/world/sky/horizon1_hd.png",
            "res://art/world/sky/horizon2_hd.png",
            "res://art/world/surfaces/p05/object101.png",
            "res://art/world/surfaces/p05/object102.png",
            "res://art/world/surfaces/p05/object103.png",
            "res://art/world/surfaces/p05/object143.png",
            "res://art/world/lab_walls/p05/lab31_wall101.png",
            "res://art/world/lab_walls/p05/lab31_wall102.png",
            "res://art/world/lab_walls/p05/lab31_wall103.png",
            "res://art/world/lab_walls/p05/lab31_wall104.png",
            "res://art/world/lab_walls/p05/lab31_wall105.png",
            "res://art/world/lab_walls/p06/lab29_wall101.png",
            "res://art/world/lab_walls/p06/lab29_wall105.png",
            "res://art/world/lab_walls/p06/lab36_wall101.png",
            "res://art/world/lab_walls/p06/lab36_wall111.png",
            "res://art/world/lab_walls/p04/lab37_wall101.png",
            "res://art/world/lab_walls/p04/lab37_wall102.png",
            "res://art/world/lab_walls/p51/lab41_wall101.png",
            "res://art/world/lab_walls/p51/lab41_wall107.png",
            "res://art/world/lab_walls/p11/lab14_wall101.png",
            "res://art/world/lab_walls/p20/lab14_wall101.png",
            "res://art/world/lab_walls/p12/lab14_wall125.png",
        })
            Check(ResourceLoader.Exists(res), $"Resource exists: {res}");

        async Task SnapWorld(string name, int mapId, float yawOffset = 0f, float pitch = 0.06f, int lightSpell = 0, bool noon = true)
        {
            q.ClearActiveBuffs();
            if (lightSpell > 0) q.ActivateLightSpell(lightSpell);
            Check(g.GoTo(mapId), $"Enter map {mapId} for {name}.");
            if (noon) SetLightingHour(12);
            if (g.World != null)
            {
                var pos = g.World.Feet;
                g.World.RestorePose(pos, g.World.Heading + yawOffset, pitch);
            }
            g.UpdateWorldLight();
            await Frames(3);
            if (!Rendered) return;
            var vp = g.World != null ? g.World.GetViewport() : g.Town!.GetViewport();
            using var image = await TownFrame(vp);
            Check(image.SavePng(Path.Combine(_out, name + ".png")) == Error.Ok, "Captured " + name);
        }

        if (!CampaignEdition.Advanced)
        {
            // 1. Snakesign: roof corners + painted clouds + distant alpine mountains (matching user screenshot angle)
            await SnapWorld("cc-snakesign-roofs", 420, yawOffset: -0.32f, pitch: 0.14f);
            await SnapWorld("cc-snakesign-sky-high", 420, yawOffset: 0.20f, pitch: 0.36f);

            // 2. Burnville: roof corners + painted clouds + distant alpine mountains
            await SnapWorld("cc-burnville-roofs", 285, yawOffset: 0.28f, pitch: 0.14f);

            // 3. Spannenberg (TownEnvironment skyline.gdshader): clouds + Lyramion alpine horizon + zero zenith disc
            Check(g.GoTo(263), "Enter Spannenberg for sky check.");
            SetLightingHour(12);
            g.UpdateWorldLight();
            await Frames(3);
            if (Rendered)
            {
                using var img = await TownFrame(g.Town!.GetViewport());
                Check(img.SavePng(Path.Combine(_out, "cc-spannenberg-sky.png")) == Error.Ok, "Captured cc-spannenberg-sky");
            }

            // 4. Forest Moon (Dor Kiredon 343) & Morag (S'Angrila 441) horizons + roofs
            await SnapWorld("cc-dorkiredon-forest", 343, yawOffset: 0.25f, pitch: 0.14f);
            await SnapWorld("cc-sangrila-desert", 441, yawOffset: -0.25f, pitch: 0.14f);

            // 5. Illien (416): HD Elven stone walls, arched emerald doors, golden spiral/carved columns
            await SnapWorld("cc-illien-boulevard", 416, yawOffset: 0.0f, pitch: 0.06f);
            await SnapWorld("cc-illien-angle", 416, yawOffset: 0.42f, pitch: 0.08f);
            // Switch to Classic (B) and confirm Classic look remains untouched
            await Tap(Key.B);
            await Frames(3);
            if (Rendered)
            {
                using var imgC = await TownFrame(g.World!.GetViewport());
                Check(imgC.SavePng(Path.Combine(_out, "cc-illien-classic.png")) == Error.Ok, "Captured cc-illien-classic");
            }
            await Tap(Key.B);
            await Frames(2);

            // 6. Old Dwarf Labyrinth (438, lab29-p06): new HD granite boulder cavern + Lab HD floor/ceiling
            await SnapWorld("cc-old-dwarf-lab29", 438, yawOffset: 0.0f, pitch: -0.02f, lightSpell: 34, noon: false);
        }
        else
        {
            // Advanced edition cities & caves
            await SnapWorld("cc-cavetown-roofs", 374, yawOffset: -0.30f, pitch: 0.15f);
            await SnapWorld("cc-wasps-nest-lab14p11", 378, yawOffset: 0.0f, pitch: -0.02f, lightSpell: 34, noon: false);
            await SnapWorld("cc-exit-lab14p20", 384, yawOffset: 0.0f, pitch: -0.02f, lightSpell: 34, noon: false);
            await SnapWorld("cc-black-mountains-lab36", 465, yawOffset: 0.0f, pitch: -0.02f, lightSpell: 34, noon: false);
            await SnapWorld("cc-isdir-cave-lab37", 377, yawOffset: 0.0f, pitch: -0.02f, lightSpell: 34, noon: false);
            await SnapWorld("cc-krondir-cave-lab41", 382, yawOffset: 0.0f, pitch: -0.02f, lightSpell: 34, noon: false);
        }

        q.ClearActiveBuffs();
        g.SetProcess(true);
    }
}
