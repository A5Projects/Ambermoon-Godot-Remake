using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckFloorEffects()
    {
        var g = _game;
        var q = g.Journal;
        g.SetProcess(false);

        async Task Snap(string name, int mapId, Vector2I stand, int facing, float pitch, int lightSpell = 34)
        {
            q.ClearActiveBuffs();
            if (lightSpell > 0) q.ActivateLightSpell(lightSpell);
            Check(g.GoTo(mapId, stand, facing), $"Enter map {mapId} at {stand} facing {facing} for {name}.");
            g.World!.RestorePose(new(stand.X + 0.5f, stand.Y + 0.5f), facing * Mathf.Pi / 2f, pitch);
            g.UpdateWorldLight();
            await Frames(3);
            if (!Rendered) return;
            using var image = await TownFrame(g.World.GetViewport());
            Check(image.SavePng(Path.Combine(_out, name + ".png")) == Error.Ok, "Captured " + name);
        }

        // 1. Old Cave (260, Lab floor p06/floor006): floor hole, ceiling hole, moss puddles
        await Snap("fx-oldcave-floor-hole", 260, new(7, 3), 0, -0.26f, 0);
        await Snap("fx-oldcave-ceiling-hole", 260, new(27, 7), 0, 0.24f, 0);
        await Snap("fx-oldcave-moss", 260, new(29, 5), 0, -0.26f, 0);

        // 2. Dorina's Cave (346, Lab floor p11/floor012): pit hole, rope+hole, ceiling hole, firepit
        await Snap("fx-dorina-pit-hole", 346, new(16, 27), 0, -0.28f, 34);
        await Snap("fx-dorina-rope-hole", 346, new(17, 21), 0, -0.22f, 34);
        await Snap("fx-dorina-ceiling-hole", 346, new(13, 3), 0, 0.26f, 34);
        await Snap("fx-dorina-firepit", 346, new(22, 4), 0, -0.20f, 0);

        // 3. Temple of Gala (277, Lab floor p06/floor016): floor medallions
        await Snap("fx-temple-gala-floor", 277, new(6, 31), 0, -0.24f, 0);

        // 4. Luminor's Tower - 2 (295, lab 9): lava pools (object089/090/091) + trap trigger check
        await Snap("fx-luminor-lava", 295, new(6, 5), 0, -0.26f, 34);
        // Step forward onto (6,4) to test lava geyser MapText -> Trap(dmg=200)
        var healthyVitals = q.Vitals.Capture();
        q.ClearActiveBuffs();
        Check(g.GoTo(295, new(6, 5), 0), "Prepare to step into Luminor's Tower lava trap.");
        for (int i = 0; i < 35 && g.Page == ""; i++)
        {
            g.World!.Step(Vector2.Down, 0, 1.0 / 30.0);
            await Frames(1);
        }
        GD.Print($"  Luminor lava step result: page='{g.Page}', feet={g.World!.Feet}");
        Check(g.Page == "map-story", $"Stepping onto Luminor's Tower lava triggers geyser warning (page='{g.Page}').");
        await Tap(Key.Enter);
        await Frames(2);
        GD.Print($"  Luminor lava after warning: page='{g.Page}'");
        Check(g.Page == "map-trap", $"Dismissing lava warning triggers lava Trap damage (page='{g.Page}').");
        await Tap(Key.Escape);
        await Frames(2);
        q.Vitals.Restore(healthyVitals);

        // 5. Tornak Cave (356, Lab floor p12/floor012): floor hole trap (object223) + trigger test
        await Snap("fx-tornak-hole-trap", 356, new(2, 8), 0, -0.26f, 34);
        // Check stepping onto (2,7) triggers pitfall Trap -> Teleport to 355
        var robust = q.Vitals.Capture();
        foreach (int id in q.Party.Members)
            robust[id] = new CombatVitals(250, 50);
        q.Vitals.Restore(robust);
        q.ClearActiveBuffs();
        Check(g.GoTo(356, new(2, 8), 0), "Prepare to step onto Tornak Cave hole trap.");
        for (int i = 0; i < 35 && g.Page == "" && g.MapId == 356; i++)
        {
            g.World!.Step(Vector2.Down, 0, 1.0 / 30.0);
            await Frames(1);
        }
        GD.Print($"  Tornak hole step result: page='{g.Page}', mapId={g.MapId}, feet={g.World!.Feet}");
        Check(g.Page == "map-trap", $"Stepping onto Tornak Cave floor hole triggers Trap (page='{g.Page}').");
        await Tap(Key.Enter);
        await Frames(3);
        GD.Print($"  Tornak hole after trap dialog: page='{g.Page}', mapId={g.MapId}");
        Check(g.MapId == 355, $"Falling through Tornak Cave floor hole teleports into Ferrin's Storage Cellar (355, got {g.MapId}).");
        q.Vitals.Restore(healthyVitals);

        // 6. Antique Area 3 (368, lab 19): animated floor+ceiling fire vent (object276) & open shaft (object311)
        async Task SnapNear(string name, int mapId, Vector2I target, float pitch, int lightSpell = 34)
        {
            foreach (var (d, f) in new[] { (Vector2I.Down, 0), (Vector2I.Up, 2), (Vector2I.Left, 1), (Vector2I.Right, 3) })
            {
                if (g.GoTo(mapId, target + d, f))
                {
                    await Snap(name, mapId, target + d, f, pitch, lightSpell);
                    return;
                }
            }
            GD.Print($"  Note: no open neighbor for {name} around {target} on map {mapId}");
        }
        await SnapNear("fx-antique-fire-vent", 367, new(10, 3), -0.10f, 0);
        await SnapNear("fx-old-ruins-grate", 350, new(11, 3), -0.24f, 34);

        // 7. Dynamic ChangeTile check on Dorina's Cave (346): spawn a floor hole (obj#38 = object223) dynamically!
        await Snap("fx-dorina-before-changetile", 346, new(16, 28), 0, -0.24f, 34);
        int spritesBefore = g.World!.GetChildren().OfType<WorldLabyrinth>().Single().GetChildren().OfType<Sprite3D>().Count();
        q.Events.SetFront(346, new(16, 27), 38);
        await Frames(3);
        int spritesAfter = g.World!.GetChildren().OfType<WorldLabyrinth>().Single().GetChildren().OfType<Sprite3D>().Count();
        GD.Print($"  Dynamic ChangeTile floor hole sprites: {spritesBefore} -> {spritesAfter}");
        Check(spritesAfter == spritesBefore + 1, $"ChangeTile dynamically spawns floor hole Sprite3D ({spritesBefore} -> {spritesAfter}).");
        g.World!.RestorePose(new(16.5f, 28.5f), 0, -0.24f);
        g.UpdateWorldLight();
        await Frames(3);
        if (Rendered)
        {
            using var img = await TownFrame(g.World.GetViewport());
            Check(img.SavePng(Path.Combine(_out, "fx-dorina-after-changetile.png")) == Error.Ok, "Captured fx-dorina-after-changetile");
        }

        // 8. Advanced-only lava & floor effect maps (when run with --advanced)
        if (CampaignEdition.Advanced)
        {
            // Map 465 (Black Mountains - 2, lab 36, Lab floor p06/floor014): 158 overlapping lava pools!
            await Snap("fx-adv-black-mountains-lava", 465, new(5, 3), 3, -0.26f, 34);
            // Also capture WITHOUT torchlight to see if lava glows in dark caves!
            await Snap("fx-adv-black-mountains-lava-dark", 465, new(5, 3), 3, -0.26f, 0);
            // Step into (4,3) to verify lava trap fires
            q.Vitals.Restore(healthyVitals);
            Check(g.GoTo(465, new(5, 3), 3), "Prepare to step into Black Mountains lava.");
            for (int i = 0; i < 35 && g.Page == ""; i++)
            {
                g.World!.Step(Vector2.Down, 0, 1.0 / 30.0);
                await Frames(1);
            }
            GD.Print($"  Black Mountains lava step result: page='{g.Page}'");
            Check(g.Page == "map-story", $"Stepping into Black Mountains lava triggers burn text (page='{g.Page}').");
            await Tap(Key.Enter);
            await Frames(2);
            Check(g.Page == "map-trap", $"Black Mountains lava triggers Trap damage (page='{g.Page}').");
            await Tap(Key.Escape);
            await Frames(2);
            q.Vitals.Restore(healthyVitals);

            // Map 382 (Krondir Cave, lab 41, Lab floor p12/floor012): object398 pool + object395 pad
            await Snap("fx-adv-krondir-lava", 382, new(15, 5), 0, -0.26f, 34);
            await Snap("fx-adv-krondir-pad", 382, new(2, 4), 0, -0.24f, 34);

            // Map 469 (Desert Temple, lab 35, Lab floor p06/floor014): object376 lava pool
            foreach (var (d, f) in new[] { (Vector2I.Down, 0), (Vector2I.Up, 2), (Vector2I.Left, 1), (Vector2I.Right, 3) })
            {
                if (g.GoTo(469, new Vector2I(12, 2) + d, f))
                {
                    await Snap("fx-adv-desert-temple-lava", 469, new Vector2I(12, 2) + d, f, -0.26f, 34);
                    break;
                }
            }
        }

        // 9. Classic (Original) mode verification: visual purity + identical trap/hole/lava/ChangeTile mechanics!
        Check(g.RestoredArtwork, "Starting Classic verification from Redrawn mode.");
        await Tap(Key.B);
        await Frames(3);
        Check(!g.RestoredArtwork, "Switched to Classic (Original) artwork via B.");

        // Visual checks in Classic mode
        await Snap("fx-classic-oldcave-floor-hole", 260, new(7, 3), 0, -0.26f, 0);
        await Snap("fx-classic-dorina-pit-hole", 346, new(16, 27), 0, -0.28f, 34);
        await Snap("fx-classic-dorina-firepit", 346, new(22, 4), 0, -0.20f, 0);
        await Snap("fx-classic-luminor-lava", 295, new(6, 5), 0, -0.26f, 34);

        // Luminor's Tower lava trap in Classic mode
        q.Vitals.Restore(healthyVitals);
        q.ClearActiveBuffs();
        Check(g.GoTo(295, new(6, 5), 0), "Classic: prepare to step into Luminor's Tower lava trap.");
        for (int i = 0; i < 35 && g.Page == ""; i++)
        {
            g.World!.Step(Vector2.Down, 0, 1.0 / 30.0);
            await Frames(1);
        }
        Check(g.Page == "map-story", $"Classic: Luminor's Tower lava triggers geyser warning (page='{g.Page}').");
        await Tap(Key.Enter);
        await Frames(2);
        Check(g.Page == "map-trap", $"Classic: Luminor's Tower lava triggers Trap damage (page='{g.Page}').");
        await Tap(Key.Escape);
        await Frames(2);
        q.Vitals.Restore(healthyVitals);

        // Tornak Cave floor hole trap + teleport in Classic mode
        q.Vitals.Restore(robust);
        q.ClearActiveBuffs();
        Check(g.GoTo(356, new(2, 8), 0), "Classic: prepare to step onto Tornak Cave hole trap.");
        for (int i = 0; i < 35 && g.Page == "" && g.MapId == 356; i++)
        {
            g.World!.Step(Vector2.Down, 0, 1.0 / 30.0);
            await Frames(1);
        }
        Check(g.Page == "map-trap", $"Classic: Tornak Cave floor hole triggers Trap (page='{g.Page}').");
        await Tap(Key.Enter);
        await Frames(3);
        Check(g.MapId == 355 && !g.RestoredArtwork, $"Classic: Tornak Cave pitfall teleports to 355 and preserves Classic mode (mapId={g.MapId}, restored={g.RestoredArtwork}).");
        q.Vitals.Restore(healthyVitals);

        // Dynamic ChangeTile floor hole spawn in Classic mode (use another open cell (16,28) -> spawn at (16,27) cleared then re-set)
        q.Events.SetFront(346, new(16, 27), 0);
        await Snap("fx-classic-dorina-before-ct", 346, new(16, 28), 0, -0.24f, 34);
        int classicSpritesBefore = g.World!.GetChildren().OfType<WorldLabyrinth>().Single().GetChildren().OfType<Sprite3D>().Count();
        q.Events.SetFront(346, new(16, 27), 38);
        await Frames(3);
        int classicSpritesAfter = g.World!.GetChildren().OfType<WorldLabyrinth>().Single().GetChildren().OfType<Sprite3D>().Count();
        Check(classicSpritesAfter == classicSpritesBefore + 1 && !g.RestoredArtwork,
            $"Classic: ChangeTile dynamically spawns floor hole and stays in Classic mode ({classicSpritesBefore} -> {classicSpritesAfter}).");
        q.Events.SetFront(346, new(16, 27), 0);

        if (CampaignEdition.Advanced)
        {
            await Snap("fx-classic-black-mountains-lava", 465, new(5, 3), 3, -0.26f, 0);
            q.Vitals.Restore(healthyVitals);
            Check(g.GoTo(465, new(5, 3), 3), "Classic: prepare to step into Black Mountains lava.");
            for (int i = 0; i < 35 && g.Page == ""; i++)
            {
                g.World!.Step(Vector2.Down, 0, 1.0 / 30.0);
                await Frames(1);
            }
            Check(g.Page == "map-story", $"Classic: Black Mountains lava triggers burn text (page='{g.Page}').");
            await Tap(Key.Enter);
            await Frames(2);
            Check(g.Page == "map-trap", $"Classic: Black Mountains lava triggers Trap damage (page='{g.Page}').");
            await Tap(Key.Escape);
            await Frames(2);
            q.Vitals.Restore(healthyVitals);
        }

        await Tap(Key.B);
        await Frames(2);
        Check(g.RestoredArtwork, "Returned cleanly to Redrawn mode.");

        // 10. Spinner trap rotation animation check in Old Crypt (283) — both Redrawn AND Classic!
        async Task CheckSpinnerMode(string tag)
        {
            q.ClearActiveBuffs();
            Check(g.GoTo(283, new(11, 19), 0), $"{tag}: stand south of Old Crypt spinner (11,18).");
            for (int i = 0; i < 35 && g.Page == ""; i++)
            {
                g.World!.Step(Vector2.Down, 0, 1.0 / 30.0);
                await Frames(1);
            }
            Check(g.Page == "story-sequence" && g.StorySpinning,
                $"{tag}: stepping onto Old Crypt spinner starts animated spin sequence (page='{g.Page}', spinning={g.StorySpinning}).");
            float prev = g.World!.Heading;
            double totalRotated = 0;
            int steps = 0;
            bool sawMidSpin = false;
            while (g.Page == "story-sequence" && steps < 180)
            {
                g.StepStorySequence(1.0 / 60.0);
                float cur = g.World!.Heading;
                float diff = Mathf.PosMod(cur - prev, Mathf.Tau);
                if (diff > 0.001f && diff < Mathf.Pi) totalRotated += diff;
                prev = cur;
                steps++;
                if (steps == 20 && g.Page == "story-sequence") sawMidSpin = true;
            }
            float finalDeg = Mathf.PosMod(Mathf.RadToDeg(g.World!.Heading), 360f);
            float cardinalErr = MathF.Min(MathF.Abs(finalDeg % 90f), 90f - MathF.Abs(finalDeg % 90f));
            GD.Print($"  {tag} spinner: steps={steps}, totalDeg={Mathf.RadToDeg((float)totalRotated):F1}, finalDeg={finalDeg:F1}");
            Check(sawMidSpin && totalRotated >= Mathf.Tau * 1.9,
                $"{tag}: spinner smoothly rotated >700 deg across {steps} frames (total={Mathf.RadToDeg((float)totalRotated):F1} deg).");
            Check(g.Page == "" && !g.StorySpinning && cardinalErr < 0.5f,
                $"{tag}: spinner settled cleanly onto cardinal facing ({finalDeg:F1} deg, page='{g.Page}').");

            // Adjacent spinner tile (12,18) shares the same event entry and must also trigger!
            g.World!.RestorePose(new(11.5f, 18.5f), Mathf.Pi / 2f, 0);
            for (int i = 0; i < 35 && g.Page == ""; i++)
            {
                g.World!.Step(Vector2.Down, 0, 1.0 / 30.0);
                await Frames(1);
            }
            Check(g.Page == "story-sequence" && g.StorySpinning,
                $"{tag}: stepping onto adjacent spinner square (12,18) also triggers animated spin.");
            for (int i = 0; i < 180 && g.Page == "story-sequence"; i++) g.StepStorySequence(1.0 / 60.0);
            Check(g.Page == "", $"{tag}: second spin finished cleanly.");
        }

        await CheckSpinnerMode("Redrawn");
        await Tap(Key.B);
        await Frames(2);
        await CheckSpinnerMode("Classic");
        await Tap(Key.B);
        await Frames(2);

        // 11. Animated CellarDoor check in Rogue's Wine Cellar (265): locked door stays shut, unlocked door swings open!
        await Snap("fx-wine-cellar-door", 265, new(4, 4), 0, -0.04f, 34);
        var cellarLab = g.World!.GetChildren().OfType<WorldLabyrinth>().Single();
        var lockedLeaf = cellarLab.GetNodeOrNull<MeshInstance3D>("Door_4_3/Leaf");
        var unlockedLeaf = cellarLab.GetNodeOrNull<MeshInstance3D>("Door_21_3/Leaf");
        Check(lockedLeaf != null && unlockedLeaf != null,
            "Wine Cellar builds animated CellarDoor meshes for lab01_wall103 aisles (Door_4_3 and Door_21_3).");
        // Stand close to locked Door_4_3: must remain shut!
        g.World.RestorePose(new(4.5f, 4.10f), 0f, -0.04f);
        await Frames(2);
        Check(Mathf.Abs(lockedLeaf!.Rotation.Y) < 0.05f,
            $"Locked Wine Cellar door stays closed on approach (rotY={lockedLeaf.Rotation.Y:F3}).");
        // Stand just west of unlocked Door_21_3 (1.30 tiles away -> closed), then approach (0.78 tiles -> swings open)!
        Check(g.GoTo(265, new(20, 3), 1), "Stand west of unlocked Wine Cellar door (21,3).");
        cellarLab = g.World!.GetChildren().OfType<WorldLabyrinth>().Single();
        unlockedLeaf = cellarLab.GetNode<MeshInstance3D>("Door_21_3/Leaf");
        g.World.RestorePose(new(20.20f, 3.5f), Mathf.Pi / 2f, -0.04f);
        await Frames(2);
        Check(Mathf.Abs(unlockedLeaf.Rotation.Y) < 0.05f,
            $"Unlocked Wine Cellar door stays closed at 1.30 tiles away (rotY={unlockedLeaf.Rotation.Y:F3}).");
        g.World.RestorePose(new(20.72f, 3.5f), Mathf.Pi / 2f, -0.04f);
        g.UpdateWorldLight();
        await Frames(3);
        GD.Print($"  Wine Cellar unlocked door swing angle at 0.78 tiles: {Mathf.RadToDeg(unlockedLeaf.Rotation.Y):F1} deg");
        Check(Mathf.Abs(unlockedLeaf.Rotation.Y) > 1.0f,
            $"Unlocked Wine Cellar door swings wide open on approach (rotY={Mathf.RadToDeg(unlockedLeaf.Rotation.Y):F1} deg).");
        if (Rendered)
        {
            // Pull back slightly to 0.92 tiles for a clear mid-swing framing shot
            g.World.RestorePose(new(20.58f, 3.5f), Mathf.Pi / 2f, -0.04f);
            g.UpdateWorldLight();
            await Frames(3);
            using var img = await TownFrame(g.World.GetViewport());
            Check(img.SavePng(Path.Combine(_out, "fx-wine-cellar-door-swing.png")) == Error.Ok, "Captured fx-wine-cellar-door-swing");
        }

        // 12. HD Normal-Mapped Walls & Matched Doors visual captures across the game (Redrawn + Classic check)
        await Snap("fx-orc-cave-door-closed", 280, new(14, 4), 1, -0.04f, 34);
        await Snap("fx-orc-cave-door-open", 280, new(11, 4), 1, -0.04f, 34);
        await Snap("fx-hd-barons-palace-door", 427, new(7, 15), 0, -0.04f, 34);
        await Snap("fx-hd-barons-palace-window", 427, new(17, 11), 1, -0.02f, 34);
        await Snap("fx-hd-mine-door-closed", 345, new(14, 5), 1, -0.04f, 34);
        await Snap("fx-hd-mine-door-open", 348, new(11, 6), 1, -0.04f, 34);
        await Snap("fx-hd-morag-palace-gate", 444, new(5, 7), 0, -0.04f, 34);
        await Snap("fx-hd-morag-palace-arch", 444, new(5, 7), 2, -0.04f, 34);
        await Snap("fx-hd-gemstone-window", 406, new(12, 9), 0, -0.04f, 0);
        await Snap("fx-hd-gemstone-door", 406, new(2, 2), 1, -0.04f, 0);
        await Snap("fx-hd-gemstone-hedge", 406, new(3, 15), 2, -0.04f, 0);

        // Verify Classic (B) leaves Baron's Palace walls 100% original!
        await Tap(Key.B);
        await Frames(3);
        Check(!g.RestoredArtwork, "Switched to Classic mode for Baron's Palace wall check.");
        await Snap("fx-classic-barons-palace-door", 427, new(7, 15), 0, -0.04f, 34);
        await Tap(Key.B);
        await Frames(2);

        // 13. Escape menu Quit button check (both Escape party menu AND Settings tab, non-destructive)
        await Tap(Key.Escape);
        await Frames(3);
        Check(g.Page == "explore-menu", $"Pressing Escape opens the party/escape menu (page='{g.Page}').");
        var menuQuit = g.FindChild("MenuQuit", true, false) as Button;
        var menuResume = g.FindChild("MenuResume", true, false) as Button;
        var menuSaves = g.FindChild("NativeSaves", true, false) as Button;
        Check(menuQuit != null && menuQuit.Visible && menuQuit.Text == "Quit",
            "Escape menu contains a visible Quit button named MenuQuit.");
        Check(menuResume != null && menuSaves != null &&
              !menuQuit!.GetGlobalRect().Intersects(menuResume.GetGlobalRect()) &&
              !menuQuit.GetGlobalRect().Intersects(menuSaves.GetGlobalRect()),
            "Escape menu Quit button sits cleanly beside Resume without overlap.");
        if (Rendered)
        {
            using var uiImg = await TownFrame(g.GetViewport());
            Check(uiImg.SavePng(Path.Combine(_out, "fx-escape-menu-quit.png")) == Error.Ok, "Captured fx-escape-menu-quit");
        }
        // Also verify Settings (F10 / TabSettings) has its Quit button neatly placed
        var settingsTab = g.FindChild("TabSettings", true, false) as Button;
        Check(settingsTab != null, "Settings tab is present on the Escape menu.");
        settingsTab!.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(3);
        Check(g.Page == "options", $"Clicking Settings tab opens options screen (page='{g.Page}').");
        var quitBtn = g.FindChild("QuitGame", true, false) as Button;
        var savesBtn = g.FindChild("NativeSaves", true, false) as Button;
        Check(quitBtn != null && quitBtn.Visible && quitBtn.Text == "Quit",
            "Settings screen also contains a visible Quit button named QuitGame.");
        Check(savesBtn != null && !quitBtn!.GetGlobalRect().Intersects(savesBtn.GetGlobalRect()),
            "Settings Quit button sits cleanly beside Save slots without overlap.");
        if (Rendered)
        {
            using var uiImg = await TownFrame(g.GetViewport());
            Check(uiImg.SavePng(Path.Combine(_out, "fx-options-quit.png")) == Error.Ok, "Captured fx-options-quit");
        }
        await Tap(Key.Escape);
        await Frames(2);
        await Tap(Key.Escape);
        await Frames(2);
        Check(g.Page == "", $"Pressing Escape closes back to gameplay cleanly (page='{g.Page}').");

        q.ClearActiveBuffs();
        g.SetProcess(true);
    }
}
