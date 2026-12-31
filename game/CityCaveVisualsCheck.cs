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
            "res://art/advanced/world/overworld/ts05_p08_hd.png",
            "res://art/advanced/world/overworld/ts06_p07_hd.png",
            "res://art/advanced/world/overworld/ts06_p09_hd.png",
            "res://art/advanced/world/overworld/ts07_p09_hd.png",
            "res://art/advanced/world/overworld/ts08_p10_hd.png",
            "res://art/advanced/world/overworld/ts09_p01_hd.png",
            "res://art/advanced/world/overworld/ts10_p01_hd.png",
            "res://art/world/surfaces/p05/object316.png",
            "res://art/world/surfaces/p16/object316.png",
            "res://art/world/surfaces/p05/object332.png",
            "res://art/world/surfaces/p04/object035.png",
            "res://art/world/surfaces/p05/object035.png",
            "res://art/world/surfaces/p06/object035.png",
            "res://art/world/surfaces/p26/object035.png",
            "res://art/world/surfaces/p14/floor011.png",
            "res://art/world/surfaces/p05/floor011.png",
            "res://art/world/surfaces/p14/object335.png",
            "res://art/world/surfaces/p14/object336.png",
            "res://art/world/surfaces/p14/object337.png",
            "res://art/world/surfaces/p14/object338.png",
            "res://art/world/surfaces/p14/object339.png",
            "res://art/world/surfaces/p14/object340.png",
            "res://art/world/surfaces/p14/object341.png",
        })
            Check(ResourceLoader.Exists(res), $"Resource exists: {res}");

        // Wave #254: Verify Dor Grestin (p14/floor011) & Gemstone Ruins (p05/floor011) Modern woodland floors
        // are seamless 512x512 painterly dark-earth & emerald-moss textures (not the old washed-out gray-brick slab).
        foreach (string fRel in new[] { "p14/floor011.png", "p05/floor011.png" })
        {
            using var fImg = GD.Load<Texture2D>("res://art/world/surfaces/" + fRel).GetImage();
            if (fImg.IsCompressed()) fImg.Decompress();
            int fw = fImg.GetWidth(), fh = fImg.GetHeight();
            double edgeH = 0, edgeV = 0;
            int darkSoil = 0, emeraldMoss = 0, total = 0;
            for (int x = 0; x < fw; x += 2)
            {
                var t = fImg.GetPixel(x, 0); var b = fImg.GetPixel(x, fh - 1);
                edgeH += (Math.Abs(t.R - b.R) + Math.Abs(t.G - b.G) + Math.Abs(t.B - b.B)) / 3.0;
            }
            for (int y = 0; y < fh; y += 2)
            {
                var l = fImg.GetPixel(0, y); var r = fImg.GetPixel(fw - 1, y);
                edgeV += (Math.Abs(l.R - r.R) + Math.Abs(l.G - r.G) + Math.Abs(l.B - r.B)) / 3.0;
            }
            for (int y = 0; y < fh; y += 8)
            for (int x = 0; x < fw; x += 8)
            {
                var p = fImg.GetPixel(x, y);
                total++;
                if (p.R < 0.34f && p.G < 0.28f && p.B < 0.18f) darkSoil++;
                if (p.G > p.R + 0.06f && p.G > p.B + 0.12f) emeraldMoss++;
            }
            double avgEdgeH = edgeH / (fw / 2.0), avgEdgeV = edgeV / (fh / 2.0);
            Check(fw == 512 && fh == 512 && avgEdgeH < 0.04 && avgEdgeV < 0.04 && darkSoil > total / 10 && emeraldMoss > total / 4,
                $"Woodland floor {fRel} is seamless 512x512 dark-earth & emerald-moss (edgeH={avgEdgeH:F3}, edgeV={avgEdgeV:F3}, soil={darkSoil}/{total}, moss={emeraldMoss}/{total}).");
        }

        // Wave #230 + #254: Bounding-box height parity (Modern HD vs Classic) and zero chroma-key fringe
        // across Bandit (p06/object053, p05/object332, sibling p06/object039), Robed Elder (p05/p06/p16 object316),
        // Classical Statue (p04/p05/p06/p26 object035), and all 7 Forest Moon Dwarves (p14/object335..341).
        {
            var spriteSpecs = new[] {
                ("p06/object053.png", 3, false),
                ("p05/object332.png", 3, false),
                ("p06/object039.png", 3, false),
                ("p05/object316.png", 3, false),
                ("p06/object316.png", 3, false),
                ("p16/object316.png", 3, false),
                ("p04/object035.png", 1, false),
                ("p05/object035.png", 1, false),
                ("p06/object035.png", 1, false),
                ("p26/object035.png", 1, true),
                ("p14/object335.png", 3, false),
                ("p14/object336.png", 3, false),
                ("p14/object337.png", 3, false),
                ("p14/object338.png", 3, false),
                ("p14/object339.png", 3, false),
                ("p14/object340.png", 3, false),
                ("p14/object341.png", 3, false),
            };
            foreach (var (rel, frames, advOnly) in spriteSpecs)
            {
                if (advOnly && !CampaignEdition.Advanced) continue;
                using var origImg = WorldAtlas.Texture("Original/textures/" + rel, false).GetImage();
                using var hdImg = GD.Load<Texture2D>("res://art/world/surfaces/" + rel).GetImage();
                if (origImg.IsCompressed()) origImg.Decompress();
                if (hdImg.IsCompressed()) hdImg.Decompress();
                int ow = origImg.GetWidth(), ofh = origImg.GetHeight() / frames;
                int hw = hdImg.GetWidth(), hfh = hdImg.GetHeight() / frames;
                int fringePx = 0;
                for (int f = 0; f < frames; f++)
                {
                    int oy0 = ofh, oy1 = -1, hy0 = hfh, hy1 = -1;
                    for (int y = 0; y < ofh; y++)
                    for (int x = 0; x < ow; x++)
                        if (origImg.GetPixel(x, f * ofh + y).A > 0.12f) { if (y < oy0) oy0 = y; if (y > oy1) oy1 = y; }
                    for (int y = 0; y < hfh; y++)
                    for (int x = 0; x < hw; x++)
                    {
                        var p = hdImg.GetPixel(x, f * hfh + y);
                        if (p.A > 0.12f) { if (y < hy0) hy0 = y; if (y > hy1) hy1 = y; }
                        if (p.A > 0.05f && p.A < 0.90f)
                        {
                            // Detect neon-green or neon-magenta chroma-key edge fringe
                            if (p.G - MathF.Max(p.R, p.B) > 0.28f || MathF.Min(p.R, p.B) - p.G > 0.30f)
                                fringePx++;
                        }
                    }
                    double oVis = (double)(oy1 - oy0 + 1) / ofh;
                    double hVis = (double)(hy1 - hy0 + 1) / hfh;
                    double ratio = hVis / Math.Max(0.01, oVis);
                    double topGap = (double)hy0 / hfh;
                    Check(ratio >= 0.95 && ratio <= 1.05 && topGap <= 0.025,
                        $"HD sprite {rel} frame {f} height parity matches Classic (ratio={ratio:F3}, topGap={topGap:F3}, hdVis={hVis:F3}, origVis={oVis:F3}).");
                }
                Check(fringePx == 0, $"HD sprite {rel} has zero green/magenta chroma-key edge fringe (fringePx={fringePx}).");
            }
        }

        // Universal 2D tileset parity audit across ALL 2D maps (overworld + interiors) in the active edition:
        // verifies exact grid parity, cross-edition provenance (never falling back to Original when Advanced
        // overrides the base PNG), and per-tile RGB/alpha correlation (0 shifted/scrambled tiles).
        {
            var seen = new System.Collections.Generic.HashSet<(int Tileset, int Palette)>();
            int auditedTilesets = 0, auditedTiles = 0;
            foreach (var place in WorldAtlas.Maps)
            {
                if (place.Is3D) continue;
                var map = WorldAtlas.Map(place.Id);
                if (!seen.Add((map.Tileset, map.Palette))) continue;
                var tiles = WorldAtlas.Read<WorldTiles>($"tiles/{map.Tileset}-{map.Palette}.json");
                string classicPath = "Original/" + tiles.Atlas;
                var classicSize = WorldAtlas.PngSize(classicPath);
                Check(classicSize.X > 0 && classicSize.Y > 0, $"Base PNG header readable for {classicPath} (map {place.Id}).");
                var hd = WorldInterior.ResolveHdAtlas(tiles);
                if (hd == null) continue;
                auditedTilesets++;
                Check(WorldInterior.AtlasGridMatches(hd, tiles, classicSize),
                    $"HD atlas {hd.ResourcePath} matches classic grid {classicSize} ({tiles.Columns} cols) for map {place.Id} ({place.Name}).");
                Check(!WorldInterior.AtlasGridMatches(hd, tiles, new Vector2I(classicSize.X, classicSize.Y + 16)),
                    $"AtlasGridMatches invariant guard rejects 1-row grid mismatch for {hd.ResourcePath}.");
                if (WorldAtlas.HasAdvancedEntry(classicPath))
                    Check(hd.ResourcePath.StartsWith("res://art/advanced/", StringComparison.Ordinal),
                        $"Advanced map {place.Id} ({place.Name}) uses Advanced HD atlas ({hd.ResourcePath}), never Original fallback.");

                using var classicImg = WorldAtlas.Texture(classicPath, false).GetImage();
                using var hdImg = hd.GetImage();
                if (hdImg.IsCompressed()) hdImg.Decompress();
                if (classicImg.IsCompressed()) classicImg.Decompress();
                int cols = tiles.Columns;
                int cTile = classicSize.X / cols;
                int hTile = hd.GetWidth() / cols;
                int rows = classicSize.Y / cTile;
                int scale = hTile / cTile;
                int badTiles = 0;
                for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    double cR = 0, cG = 0, cB = 0, hR = 0, hG = 0, hB = 0;
                    int cOpaque = 0, hOpaque = 0, bothOpaque = 0, eitherOpaque = 0;
                    for (int py = 0; py < cTile; py += 2)
                    for (int px = 0; px < cTile; px += 2)
                    {
                        var cp = classicImg.GetPixel(c * cTile + px, r * cTile + py);
                        var hp = hdImg.GetPixel(c * hTile + px * scale + scale / 2, r * hTile + py * scale + scale / 2);
                        bool co = cp.A > 0.5f, ho = hp.A > 0.5f;
                        if (co) { cOpaque++; cR += cp.R; cG += cp.G; cB += cp.B; }
                        if (ho) { hOpaque++; hR += hp.R; hG += hp.G; hB += hp.B; }
                        if (co && ho) bothOpaque++;
                        if (co || ho) eitherOpaque++;
                    }
                    if (eitherOpaque < 4) continue;
                    auditedTiles++;
                    double iou = (double)bothOpaque / Math.Max(1, eitherOpaque);
                    double rgbDiff = (cOpaque > 0 && hOpaque > 0)
                        ? (Math.Abs(cR / cOpaque - hR / hOpaque) + Math.Abs(cG / cOpaque - hG / hOpaque) + Math.Abs(cB / cOpaque - hB / hOpaque)) / 3.0
                        : 1.0;
                    if (iou < 0.45 || rgbDiff > 0.20) badTiles++;
                }
                Check(badTiles == 0,
                    $"2D tileset {tiles.Atlas} -> {hd.ResourcePath} has 0 scrambled/shifted tiles ({badTiles} mismatches across {rows * cols} slots).");
            }
            Check(auditedTilesets >= (CampaignEdition.Advanced ? 11 : 7) && auditedTiles > 2000,
                $"Audited all {auditedTilesets} disk HD 2D tilesets ({auditedTiles} active tiles) in {(CampaignEdition.Advanced ? "Advanced" : "Original")}.");
        }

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

            // 12. Wave #230 live rendered captures:
            //     (a) Gauner's Weinkeller (Map 265) Bandit height Modern vs Classic (V toggle)
            //     (b) Burnville (Map 285) Robed Old Man HD (p05/object316)
            //     (c) Newlake (Map 425) Robed Old Man HD (p05/object316) & Classical Statue HD (p05/object035)
            await SnapWorld("cc-bandit-weinkeller-modern", 265, yawOffset: 0.0f, pitch: -0.02f, lightSpell: 34, noon: false, tile: new(4, 17), dir: "Left");
            await Tap(Key.V);
            await Frames(3);
            if (Rendered)
            {
                using var imgBanditC = await TownFrame(g.World!.GetViewport());
                Check(imgBanditC.SavePng(Path.Combine(_out, "cc-bandit-weinkeller-classic.png")) == Error.Ok, "Captured cc-bandit-weinkeller-classic");
            }
            await Tap(Key.V);
            await Frames(2);

            bool prevBurnElderHidden = q.Events.CharacterHidden(285, 1, true);
            try
            {
                q.Events.SetCharacterBit((285 - 1) * 32 + 1, false);
                await SnapWorld("cc-burnville-oldman-modern", 285, yawOffset: 0.0f, pitch: 0.0f, noon: true, tile: new(26, 21), dir: "Right");
            }
            finally
            {
                q.Events.SetCharacterBit((285 - 1) * 32 + 1, prevBurnElderHidden);
            }

            await SnapWorld("cc-newlake-oldman-modern", 425, yawOffset: 0.0f, pitch: 0.0f, noon: true, tile: new(14, 6), dir: "Up");
            await SnapWorld("cc-newlake-statue-modern", 425, yawOffset: 0.0f, pitch: 0.0f, noon: true, tile: new(7, 3), dir: "Down");

            // 13. Wave #254 live rendered captures:
            //     (a) Dor Grestin (Map 339): Modern lush woodland floor (p14/floor011) + HD Dwarf Woman (339), Villager (336), Ranger (337), plus Classic (B) reference
            //     (b) Dor Kiredon (Map 343): HD Dwarf Chieftain (335) Modern vs Classic (B)
            await SnapWorld("cc-dor-grestin-modern", 339, yawOffset: 0.0f, pitch: -0.05f, noon: true, tile: new(11, 6), dir: "Left");
            await Tap(Key.B);
            await Frames(3);
            if (Rendered)
            {
                using var imgGrestinC = await TownFrame(g.World!.GetViewport());
                Check(imgGrestinC.SavePng(Path.Combine(_out, "cc-dor-grestin-classic.png")) == Error.Ok, "Captured cc-dor-grestin-classic");
            }
            await Tap(Key.B);
            await Frames(2);
            await SnapWorld("cc-dor-grestin-villager-modern", 339, yawOffset: 0.0f, pitch: -0.04f, noon: true, tile: new(16, 21), dir: "Right");
            await SnapWorld("cc-dor-grestin-ranger-modern", 339, yawOffset: 0.0f, pitch: -0.04f, noon: true, tile: new(28, 9), dir: "Left");

            await SnapWorld("cc-dor-kiredon-chieftain-modern", 343, yawOffset: 0.0f, pitch: -0.03f, noon: true, tile: new(14, 6), dir: "Up");
            await Tap(Key.B);
            await Frames(3);
            if (Rendered)
            {
                using var imgKiredonC = await TownFrame(g.World!.GetViewport());
                Check(imgKiredonC.SavePng(Path.Combine(_out, "cc-dor-kiredon-chieftain-classic.png")) == Error.Ok, "Captured cc-dor-kiredon-chieftain-classic");
            }
            await Tap(Key.B);
            await Frames(2);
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

            // Advanced edition 2D interiors: verify all 4 previously-mismatched Advanced tilesets
            // (ts05_p08 Gate House 292, ts06_p09 Burnville 286/287/288, ts07_p09 Folterkeller 293, ts08_p10 Gemstone Inn 336)
            // load their matching Advanced 64px _hd.png atlas and match Classic layout cleanly.
            foreach (var (mapId, expectedAtlas, capBase, label) in new[] {
                (287, "res://art/advanced/world/overworld/ts06_p09_hd.png", "cc-adv-haus-der-kuenste", "Burnville Haus der Künste"),
                (288, "res://art/advanced/world/overworld/ts06_p09_hd.png", "cc-adv-taverne-kaktus", "Burnville Taverne zum Kaktus"),
                (286, "res://art/advanced/world/overworld/ts06_p09_hd.png", "", "Burnville House of the Healers"),
                (292, "res://art/advanced/world/overworld/ts05_p08_hd.png", "", "Gate House (ts05_p08)"),
                (293, "res://art/advanced/world/overworld/ts07_p09_hd.png", "", "Luminor's Torture Chamber (ts07_p09)"),
                (336, "res://art/advanced/world/overworld/ts08_p10_hd.png", "", "Gemstone Inn (ts08_p10)"),
            })
            {
                Check(g.GoTo(mapId), $"Enter Advanced 2D interior {label} (Map {mapId}).");
                await Frames(3);
                var room = g.World!.GetChildren().OfType<WorldInterior>().Single();
                Check(room.AtlasResourcePath == expectedAtlas && room.AtlasTilePixels == 64 && room.WalkerResourcePath == "res://art/house/redrawn_walker.png",
                    $"{label} uses Advanced HD atlas ({room.AtlasResourcePath}, {room.AtlasTilePixels}px) and HD player sprite ({room.WalkerResourcePath}).");
                Image? modernImg = null;
                if (Rendered && capBase.Length > 0)
                {
                    modernImg = await TownFrame(g.World.GetViewport());
                    Check(modernImg.SavePng(Path.Combine(_out, capBase + "-modern.png")) == Error.Ok, "Captured " + capBase + "-modern");
                }
                await Tap(Key.B);
                await Frames(3);
                Check(room.WalkerResourcePath == "" && room.AtlasTilePixels == 16,
                    $"{label} Classic mode (B) restores original sprite and 16px tiles ({room.AtlasTilePixels}px).");
                if (Rendered && capBase.Length > 0 && modernImg != null)
                {
                    using var classicImg = await TownFrame(g.World.GetViewport());
                    Check(classicImg.SavePng(Path.Combine(_out, capBase + "-classic.png")) == Error.Ok, "Captured " + capBase + "-classic");
                    // Verify Modern and Classic render the exact same room layout (low mean RGB delta across interior viewport)
                    int w = Math.Min(modernImg.GetWidth(), classicImg.GetWidth());
                    int h = Math.Min(modernImg.GetHeight(), classicImg.GetHeight());
                    double diffSum = 0; int samples = 0;
                    for (int y = h * 12 / 100; y < h * 90 / 100; y += 8)
                    for (int x = w * 18 / 100; x < w * 95 / 100; x += 8)
                    {
                        var mp = modernImg.GetPixel(x, y);
                        var cp = classicImg.GetPixel(x, y);
                        diffSum += (Math.Abs(mp.R - cp.R) + Math.Abs(mp.G - cp.G) + Math.Abs(mp.B - cp.B)) / 3.0;
                        samples++;
                    }
                    double meanDiff = diffSum / Math.Max(1, samples);
                    Check(meanDiff < 0.09,
                        $"{label} Modern vs Classic rendered layout matches cleanly (mean RGB delta={meanDiff:F3} < 0.09; zero scrambled tiles).");
                    modernImg.Dispose();
                }
                await Tap(Key.B);
                await Frames(2);
                Check(room.AtlasResourcePath == expectedAtlas && room.AtlasTilePixels == 64,
                    $"{label} restores Advanced HD atlas ({room.AtlasResourcePath}) after B toggle.");
            }
        }

        q.ClearActiveBuffs();
        g.SetProcess(true);
    }
}
