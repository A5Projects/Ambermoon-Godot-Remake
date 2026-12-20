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
            "res://art/world/lab_walls/p06/lab05_wall101.png",
            "res://art/world/lab_walls/p06/lab05_wall103.png",
            "res://art/world/lab_walls/p06/lab05_wall110.png",
            "res://art/world/lab_walls/p06/lab05_wall113.png",
            "res://art/world/lab_walls/p06/lab32_wall103.png",
            "res://art/world/lab_walls/p04/lab32_wall103.png",
            "res://art/world/surfaces/p06/object117.png",
            "res://art/world/surfaces/p06/object118.png",
            "res://art/world/surfaces/p06/object141.png",
            "res://art/world/surfaces/p06/object036.png",
            "res://art/world/surfaces/p06/object092.png",
            "res://art/world/surfaces/p06/object095.png",
            "res://art/world/surfaces/p06/object151.png",
            "res://art/world/surfaces/p06/object180.png",
            "res://art/world/surfaces/p06/object083.png",
            "res://art/world/surfaces/p06/object108.png",
            "res://art/world/surfaces/p06/object115.png",
            "res://art/world/surfaces/p06/object139.png",
            "res://art/world/surfaces/p06/object165.png",
            "res://art/world/surfaces/p06/object153.png",
            "res://art/house/redrawn_walker.png",
            "res://art/world/overworld/ts05_p08_hd.png",
            "res://art/world/overworld/ts06_p09_hd.png",
            "res://art/world/overworld/ts07_p09_hd.png",
            "res://art/world/overworld/ts08_p10_hd.png",
        })
            Check(ResourceLoader.Exists(res), $"Resource exists: {res}");

        async Task SnapWorld(string name, int mapId, float yawOffset = 0f, float pitch = 0.06f, int lightSpell = 0, bool noon = true, Vector2I? tile = null, string? dir = null)
        {
            q.ClearActiveBuffs();
            if (lightSpell > 0) q.ActivateLightSpell(lightSpell);
            bool entered = tile is Vector2I t
                ? g.GoTo(mapId, t, dir != null ? WorldAtlas.Direction(dir) : 0)
                : g.GoTo(mapId);
            Check(entered, $"Enter map {mapId} for {name}.");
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

            // 2. Burnville: roof corners + painted clouds + distant alpine mountains + South main gate (Modern & Classic)
            await SnapWorld("cc-burnville-roofs", 285, yawOffset: 0.28f, pitch: 0.14f);
            await SnapWorld("cc-burnville-gate-modern", 285, yawOffset: 0.0f, pitch: 0.0f, tile: new(15, 22), dir: "Down");
            if (Rendered)
            {
                // Verify through Burnville's open south gate arch (15,23) that the extended ground road
                // reaches cleanly to the horizon with ZERO vertically-stretched green/blue skybox smear below eye level.
                using var gateImg = Image.LoadFromFile(Path.Combine(_out, "cc-burnville-gate-modern.png"));
                int gw = gateImg.GetWidth(), gh = gateImg.GetHeight();
                double vertDiff = 0; int samples = 0;
                for (int x = gw * 42 / 100; x <= gw * 58 / 100; x += 4)
                for (int y = gh * 52 / 100; y <= gh * 62 / 100; y += 2)
                {
                    var a = gateImg.GetPixel(x, y);
                    var b = gateImg.GetPixel(x, y + 6);
                    vertDiff += Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
                    samples++;
                }
                // Also verify the road right below the horizon is warm sandy road/fog, NOT dark smeared teal-green cliff!
                double gMinusR = 0; int cSamples = 0;
                for (int x = gw * 44 / 100; x <= gw * 56 / 100; x += 4)
                for (int y = gh * 54 / 100; y <= gh * 64 / 100; y += 2)
                {
                    var p = gateImg.GetPixel(x, y);
                    gMinusR += p.G - p.R;
                    cSamples++;
                }
                double avgGMinusR = gMinusR / Math.Max(1, cSamples);
                Check(avgGMinusR < 0.05, $"Burnville south gate lower archway shows extended road/mist, not dark green skybox smear (avg G-R={avgGMinusR:F3}, vertVar={vertDiff / Math.Max(1, samples):F3}).");
            }
            await Tap(Key.B);
            await Frames(3);
            if (Rendered)
            {
                using var imgBgC = await TownFrame(g.World!.GetViewport());
                Check(imgBgC.SavePng(Path.Combine(_out, "cc-burnville-gate-classic.png")) == Error.Ok, "Captured cc-burnville-gate-classic");
            }
            await Tap(Key.B);
            await Frames(2);

            // 2b. Newlake (425) & Gemstone Ruins (406): verify open south town gate archways also show seamless extended ground
            await SnapWorld("cc-newlake-gate", 425, yawOffset: 0.0f, pitch: 0.0f, tile: new(15, 28), dir: "Down");
            await SnapWorld("cc-gemstone-gate", 406, yawOffset: 0.0f, pitch: 0.0f, tile: new(12, 22), dir: "Down");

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

            // 7. Temple of Gala (277, lab05-p06): seamless mossy ashlar walls, rose window, bronze double doors, gothic windows
            await SnapWorld("cc-temple-gala-nave", 277, yawOffset: 0.0f, pitch: 0.03f, lightSpell: 0, noon: false, tile: new(15, 34), dir: "Down");
            await SnapWorld("cc-temple-gala-rose", 277, yawOffset: -0.25f, pitch: 0.03f, lightSpell: 0, noon: false, tile: new(14, 37), dir: "Down");
            await Tap(Key.B);
            await Frames(3);
            if (Rendered)
            {
                using var imgT = await TownFrame(g.World!.GetViewport());
                Check(imgT.SavePng(Path.Combine(_out, "cc-temple-gala-classic.png")) == Error.Ok, "Captured cc-temple-gala-classic");
            }
            await Tap(Key.B);
            await Frames(2);

            // 8. Orc Cave (280, lab06-p06): clean empty cage (117), HD skeleton cage (118), 4f stone-ring campfire (141), floor skeleton (036)
            await SnapWorld("cc-orc-cave-cages", 280, yawOffset: 0.42f, pitch: -0.02f, lightSpell: 34, noon: false, tile: new(4, 7), dir: "Down");
            await SnapWorld("cc-orc-cave-skeleton", 280, yawOffset: 0.0f, pitch: -0.14f, lightSpell: 34, noon: false, tile: new(3, 11), dir: "Left");

            // 9. Old Cave (260, lab02-p06): HD hanging ceiling bats with ZERO orange light emission
            await SnapWorld("cc-old-cave-bats", 260, yawOffset: 0.0f, pitch: 0.16f, lightSpell: 34, noon: false, tile: new(27, 4), dir: "Up");

            // 10. Item #4: Consistent Modern 2D HD player sprite + 4x crisp interior tilesets in Burnville (286) & Luminor's Torture Chamber / Folterkeller (293)
            foreach (var (mapId, capName, label) in new[] {
                (286, "cc-burnville-interior-2d", "Burnville House of the Healers"),
                (293, "cc-luminor-folterkeller-2d", "Luminor's Torture Chamber (Folterkeller)"),
            })
            {
                Check(g.GoTo(mapId), $"Enter 2D interior {label} (Map {mapId}).");
                await Frames(3);
                var room = g.World!.GetChildren().OfType<WorldInterior>().Single();
                Check(room.WalkerResourcePath == "res://art/house/redrawn_walker.png" && room.AtlasTilePixels == 64,
                    $"{label} uses Modern HD player sprite ({room.WalkerResourcePath}) and 4x higher-density tiles ({room.AtlasTilePixels}px).");
                if (Rendered)
                {
                    using var img2d = await TownFrame(g.World.GetViewport());
                    Check(img2d.SavePng(Path.Combine(_out, capName + ".png")) == Error.Ok, "Captured " + capName);
                }
                await Tap(Key.B);
                await Frames(2);
                Check(room.WalkerResourcePath == "" && room.AtlasTilePixels == 16,
                    $"{label} Classic mode (B) restores original player sprite and 16px tiles ({room.AtlasTilePixels}px).");
                await Tap(Key.B);
                await Frames(2);
                Check(room.WalkerResourcePath == "res://art/house/redrawn_walker.png" && room.AtlasTilePixels == 64,
                    $"{label} restores Modern HD player sprite and 64px tiles after B toggle.");
            }

            // 11. Item #5: Burnville & 3D town hollow-shell trader doors trigger from outside and never let player step into hollow void
            bool prevBurnvilleRepaired = q.Variable(32);
            try
            {
                q.SetVariable(32, true);
                Check(g.GoTo(285, new(26, 10), WorldAtlas.Direction("Down")), "Stand outside Burnville Merchant door (26,11).");
                SetLightingHour(12);
                var burnLab = g.World!.GetChildren().OfType<WorldLabyrinth>().Single();
                Check(burnLab.IsHollowServiceDoor(new(26, 11)) && !burnLab.CanStand(new(26.5f, 11.2f)),
                    "Burnville Merchant door (26,11) blocks walking into the hollow building shell.");
                g.SetProcess(true);
                await Frames(2);
                KeyState(Key.W, true);
                try
                {
                    await Until(() => g.Page != "", "Walking into Burnville Merchant door opens Trader UI from outside");
                }
                finally { KeyState(Key.W, false); }
                Check(g.World.Feet.Y < 10.75f, $"Player stayed comfortably outside Merchant doorway on doorstep while opening trade (Y={g.World.Feet.Y:F2}).");
                await Tap(Key.Escape);
                await Frames(3);
                g.SetProcess(false);
                Check(g.Page == "" && g.World.Feet.Y < 10.75f,
                    $"Closing Burnville Merchant UI leaves player standing outside facing closed door (Y={g.World.Feet.Y:F2}).");
                if (Rendered)
                {
                    using var imgDoor = await TownFrame(g.World.GetViewport());
                    Check(imgDoor.SavePng(Path.Combine(_out, "cc-burnville-trader-door.png")) == Error.Ok, "Captured cc-burnville-trader-door");
                }

                // Verify other 3D town hollow-shell trader doors (Snakesign & Illien) also block stepping into void
                Check(g.GoTo(420), "Enter Snakesign to verify hollow-shell shop doors.");
                var snakeLab = g.World.GetChildren().OfType<WorldLabyrinth>().Single();
                Check(snakeLab.IsHollowServiceDoor(new(4, 3)) && !snakeLab.CanStand(new(4.5f, 3.2f)),
                    "Snakesign Merchant door (4,3) blocks stepping into hollow shell.");
                Check(g.GoTo(416), "Enter Illien to verify hollow-shell shop doors.");
                var illienLab = g.World.GetChildren().OfType<WorldLabyrinth>().Single();
                Check(illienLab.IsHollowServiceDoor(new(16, 6)) && !illienLab.CanStand(new(16.5f, 6.2f)),
                    "Illien Merchant door (16,6) blocks stepping into hollow shell.");
            }
            finally
            {
                q.SetVariable(32, prevBurnvilleRepaired);
                g.SetProcess(false);
            }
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
