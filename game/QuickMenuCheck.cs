using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckQuickMenu()
    {
        var g = _game;
        var q = g.Journal;

        async Task SnapScreen(string name)
        {
            await Frames(3);
            if (!Rendered) return;
            using var image = await TownFrame(g.GetViewport());
            Check(image.SavePng(Path.Combine(_out, name + ".png")) == Error.Ok, "Captured " + name);
        }

        // Verify all 9 custom high-res icons exist and load
        foreach (string icon in new[] {
            "inspect.png", "use.png", "talk.png", "magic.png", "quicksave.png",
            "rest.png", "mounts.png", "map.png", "formation.png"
        })
            Check(ResourceLoader.Exists("res://art/interface/quick/" + icon), "Quick icon exists: " + icon);

        // 1. Enter Illien at noon (bright daylight architecture + golden columns) to inspect Option B HUD + Radial
        Check(g.GoTo(416), "Enter Illien for daylight quick-menu verification.");
        SetLightingHour(12);
        if (g.World != null) g.World.RestorePose(g.World.Feet, g.World.Heading + 0.42f, 0.08f);
        g.UpdateWorldLight();
        await Frames(4);

        var bar = (Control)g.FindChild("QuickActionBar", true, false);
        Check(bar.IsVisibleInTree(), "Bottom-right 9-block quick menu is visible during exploration.");
        var rect = bar.GetGlobalRect();
        Check(rect.Size.X > rect.Size.Y * 1.35f, $"9-block is compact wide rectangular ({rect.Size.X:F0}x{rect.Size.Y:F0}).");
        Check(rect.End.X <= g.Size.X && rect.End.Y <= g.Size.Y && rect.Position.X > g.Size.X * 0.65f && rect.Position.Y > g.Size.Y * 0.65f,
            "9-block sits cleanly in the bottom-right corner.");
        await SnapScreen("qm-bar-daylight");

        // Hover over Magic slot on 9-block to capture smoked-glass hover & tooltip pill
        var magicBtn = (Button)g.FindChild("QuickSlotMagic", true, false);
        var magicCenter = magicBtn.GetGlobalRect().GetCenter();
        GetViewport().PushInput(new InputEventMouseMotion { Position = magicCenter, GlobalPosition = magicCenter }, true);
        magicBtn.EmitSignal(Control.SignalName.MouseEntered);
        await Frames(2);
        var tip = (Control)g.FindChild("QuickActionTip", true, false);
        Check(tip.IsVisibleInTree(), "Hovering a 9-block icon shows its floating label pill.");
        await SnapScreen("qm-bar-hover");
        magicBtn.EmitSignal(Control.SignalName.MouseExited);

        // 2. Verify bottom-right gap & always-visible "H - Toggle Menu" hint (even when 9-block is hidden!)
        var toggleHint = (Label)g.FindChild("QuickToggleHint", true, false);
        var toggleRect = toggleHint.GetGlobalRect();
        Check(toggleHint.IsVisibleInTree() && toggleHint.Text.Contains("H") && toggleRect.End.Y >= g.Size.Y - 3f,
            $"Always-visible bottom-right toggle hint sits flush at bottom edge ('{toggleHint.Text}', bottomGap={g.Size.Y - toggleRect.End.Y:F1}px).");
        float rightGap = g.Size.X - rect.End.X;
        float bottomGapBar = g.Size.Y - rect.End.Y;
        Check(MathF.Abs(bottomGapBar - rightGap) <= 6f,
            $"9-block bottom gap ({bottomGapBar:F0}px) closely matches right gap ({rightGap:F0}px).");

        // Toggle 9-block HUD off and back on with Num 0 and H; toggle hint MUST stay visible when hidden!
        await Tap(Key.Kp0);
        await Frames(2);
        Check(!bar.IsVisibleInTree() && !g.QuickBarVisible && toggleHint.IsVisibleInTree(),
            "Num 0 toggles the bottom-right 9-block HUD off while keeping 'H - Toggle Menu' visible.");
        await SnapScreen("qm-bar-hidden-hint");
        await Tap(Key.H);
        await Frames(2);
        Check(bar.IsVisibleInTree() && g.QuickBarVisible, "H toggles the bottom-right 9-block HUD back on.");

        // 2.5 Verify 1.5x Accessibility Quick UI Scale in Controls settings (upscales BOTH 9-block and circular radial wheel!)
        float baseBarW = bar.GetGlobalRect().Size.X;
        await Tap(Key.F10);
        await Frames(2);
        var ctrlTab = g.FindChildren("ControlsSettings", "", true, false).OfType<Button>().Single(c => c.IsVisibleInTree());
        ctrlTab.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(2);
        var scaleNext = g.FindChildren("QuickmenuscaleNext", "", true, false).OfType<Button>().Single(c => c.IsVisibleInTree());
        scaleNext.EmitSignal(BaseButton.SignalName.Pressed); // 1.0x -> 1.5x
        await Frames(2);
        await Tap(Key.Escape);
        await Frames(2);
        float largeBarW = bar.GetGlobalRect().Size.X;
        Check(MathF.Abs(largeBarW / baseBarW - 1.5f) < 0.08f,
            $"1.5x Quick menu scale enlarges 9-block cleanly ({baseBarW:F0} -> {largeBarW:F0}px).");
        await SnapScreen("qm-bar-scale-15");
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Tab, Pressed = true }, true);
        await Frames(3);
        await SnapScreen("qm-radial-scale-15");
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Tab, Pressed = false }, true);
        await Frames(2);
        // Restore Quick menu scale back to default 1.0x
        await Tap(Key.F10);
        await Frames(2);
        ctrlTab = g.FindChildren("ControlsSettings", "", true, false).OfType<Button>().Single(c => c.IsVisibleInTree());
        ctrlTab.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(2);
        var scalePrev = g.FindChildren("QuickmenuscalePrevious", "", true, false).OfType<Button>().Single(c => c.IsVisibleInTree());
        scalePrev.EmitSignal(BaseButton.SignalName.Pressed); // 1.5x -> 1.0x
        await Frames(2);
        await Tap(Key.Escape);
        await Frames(2);
        Check(MathF.Abs(bar.GetGlobalRect().Size.X - baseBarW) < 2f, "Restored Quick menu scale to default 1.0x.");

        // 3. Direct Numpad triggers in town (Num 4 Magic, Num 2 Map, Num 3 Formation, Num 5 Quicksave)
        await Tap(Key.Kp4);
        await Frames(2);
        Check(g.Page == "field-magic" && !bar.IsVisibleInTree(), "Num 4 opens Field Magic and hides the 9-block HUD.");
        await Tap(Key.Escape);
        await Frames(2);
        Check(g.Page == "" && bar.IsVisibleInTree(), "Closing Field Magic restores the 9-block HUD.");

        await Tap(Key.Kp2);
        await Frames(2);
        Check(g.Page == "automap", "Num 2 opens the Local Automap.");
        await Tap(Key.Escape);
        await Frames(2);

        await Tap(Key.Kp3);
        await Frames(2);
        Check(g.Page == "formation", "Num 3 opens Battle Formation.");
        await Tap(Key.Escape);
        await Frames(2);

        await Tap(Key.Kp5);
        await Frames(2);
        Check(g.Page == "" && Checkpoint.Read() != null, "Num 5 performs Quicksave without leaving exploration.");

        // 4. Hold-to-Open Option B Circular Radial Menu (Tab hold)
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Tab, Pressed = true }, true);
        await Frames(3);
        Check(g.RadialOpen && !bar.IsVisibleInTree(), "Holding Tab opens the circular radial menu and hides the 9-block HUD.");
        var center = g.RadialCenter();
        GetViewport().PushInput(new InputEventMouseMotion { Position = center, GlobalPosition = center }, true);
        await Frames(2);
        await SnapScreen("qm-radial-center");

        // Move mouse Left (9:00 = Magic) and capture
        var magicPos = center + new Vector2(-105, 0);
        GetViewport().PushInput(new InputEventMouseMotion { Position = magicPos, GlobalPosition = magicPos }, true);
        await Frames(2);
        await SnapScreen("qm-radial-magic");

        // Release Tab while hovering Magic -> closes radial & opens Field Magic!
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Tab, Pressed = false }, true);
        await Frames(3);
        Check(!g.RadialOpen && g.Page == "field-magic", "Releasing Tab on the Magic wedge closes the radial wheel and opens Field Magic.");
        await Tap(Key.Escape);
        await Frames(2);

        // Open radial again, keep cursor in center empty hub, release -> cancels with NO action!
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Tab, Pressed = true }, true);
        await Frames(2);
        GetViewport().PushInput(new InputEventMouseMotion { Position = center, GlobalPosition = center }, true);
        await Frames(1);
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Tab, Pressed = false }, true);
        await Frames(2);
        Check(!g.RadialOpen && g.Page == "", "Releasing Tab in the empty center hub closes the radial menu with no action.");

        // Middle mouse hold radial check -> select Formation (4:30 SE)
        GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Middle, Pressed = true, Position = center, GlobalPosition = center }, true);
        await Frames(2);
        Check(g.RadialOpen, "Holding Middle Mouse also opens the circular radial menu.");
        var formPos = center + new Vector2(85, 85);
        GetViewport().PushInput(new InputEventMouseMotion { Position = formPos, GlobalPosition = formPos }, true);
        await Frames(1);
        GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Middle, Pressed = false, Position = formPos, GlobalPosition = formPos }, true);
        await Frames(2);
        Check(!g.RadialOpen && g.Page == "formation", "Releasing Middle Mouse on 4:30 SE opens Battle Formation.");
        await Tap(Key.Escape);
        await Frames(2);

        // 5. Capture dark dungeon view (Old Crypt 283) + test Num 6 Rest & Radial Rest where camping is allowed!
        Check(g.GoTo(283), "Enter Old Crypt for dark dungeon quick-menu & Rest check.");
        await Frames(4);
        await SnapScreen("qm-bar-dungeon");

        await Tap(Key.Kp6);
        await Frames(2);
        Check(g.Page == "camp", "Num 6 opens Rest/Camp inside a dungeon.");
        await Tap(Key.Escape);
        await Frames(2);

        GetViewport().PushInput(new InputEventKey { Keycode = Key.Tab, Pressed = true }, true);
        await Frames(2);
        var restPos = center + new Vector2(105, 0);
        GetViewport().PushInput(new InputEventMouseMotion { Position = restPos, GlobalPosition = restPos }, true);
        await Frames(2);
        await SnapScreen("qm-radial-rest");
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Tab, Pressed = false }, true);
        await Frames(2);
        Check(!g.RadialOpen && g.Page == "camp", "Releasing Tab on 3:00 Rest wedge opens Camp inside a dungeon.");
        await Tap(Key.Escape);
        await Frames(2);

        // Leave quick menu toggled ON for subsequent tests
        Check(g.QuickBarVisible, "Quick menu preference remains persisted ON.");

        // 6. Verify continuous flush-top HUD bar, flush-left full-6 portrait symmetry, free-floating status badges, and free-mouse bindings
        var topBg = (Control)g.FindChild("TopBarBackground", true, false);
        Check(topBg.IsVisibleInTree() && topBg.GetGlobalRect().Position.Y <= 0.5f && topBg.GetGlobalRect().Size.X >= g.Size.X - 1f,
            $"Flush-top full-width bar spans entire screen ({topBg.GetGlobalRect().Size.X:F0}x{topBg.GetGlobalRect().Size.Y:F0}).");

        // Test Free Mouse Hold (X) & Toggle (C) + dynamic hint text rebinding (including Mouse Thumb Button 4!)
        var mouseHint = (Label)g.FindChild("QuickMouseHint", true, false);
        Check(mouseHint.IsVisibleInTree() && mouseHint.Text.Contains("X"), $"Default mouse hint displays X ('{mouseHint.Text}').");
        GetViewport().PushInput(new InputEventKey { Keycode = Key.X, Pressed = true }, true);
        await Frames(2);
        Check(g.FreeMouseActive, "Holding X activates temporary free-mouse mode.");
        GetViewport().PushInput(new InputEventKey { Keycode = Key.X, Pressed = false }, true);
        await Frames(2);
        Check(!g.FreeMouseActive, "Releasing X returns to mouse-look.");

        await Tap(Key.C);
        await Frames(2);
        Check(g.FreeMouseActive && mouseHint.Text.Contains("C"), $"Pressing C toggles free-mouse mode on ('{mouseHint.Text}').");
        await Tap(Key.C);
        await Frames(2);
        Check(!g.FreeMouseActive, "Pressing C again toggles free-mouse mode off.");

        // Rebind FreeMouseHold to Mouse Thumb Button 1 (M4) and confirm hint updates dynamically + works!
        var binds = g.GetBindings();
        binds.Set(BindAction.FreeMouseHold, InputBinding.OfMouse(MouseButton.Xbutton1));
        await Frames(1);
        Check(mouseHint.Text.Contains("M4"), $"Rebinding FreeMouseHold to thumb button updates hint live ('{mouseHint.Text}').");
        GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Xbutton1, Pressed = true }, true);
        await Frames(1);
        Check(g.FreeMouseActive, "Holding rebound Mouse Thumb Button 4 activates temporary free-mouse mode.");
        GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Xbutton1, Pressed = false }, true);
        await Frames(1);
        Check(!g.FreeMouseActive, "Releasing Mouse Thumb Button 4 returns to mouse-look.");
        binds.ResetDefaults();

        // Populate all 6 companions + varied status effects to verify full-6 flush-left symmetry & free-floating status badges!
        Check(g.GoTo(416), "Return to Illien for full-6 flush-left portrait & status visual capture.");
        SetLightingHour(12);
        if (g.World != null) g.World.RestorePose(g.World.Feet, g.World.Heading + 0.42f, 0.08f);
        q.Travel.ActivateSpecial(132); // Compass
        q.Travel.ActivateSpecial(137); // Clock
        foreach (int cid in new[] { 8, 9, 2, 11, 12 }) q.Party.Join(cid);
        q.Vitals.ApplyExhaustion(1);
        q.Vitals.Reward(8, "Conditions", "Add", 9, 1, false);   // Poisoned (1 << 9)
        q.Vitals.Reward(9, "Conditions", "Add", 1, 1, false);   // Crazy (1 << 1)
        q.Vitals.Reward(9, "Conditions", "Add", 9, 1, false);   // Poisoned (1 << 9)
        q.Vitals.Reward(9, "Conditions", "Add", 6, 1, false);   // Exhausted (1 << 6)
        q.Vitals.Reward(11, "Conditions", "Add", 4, 1, false);  // Blind (1 << 4)
        q.Vitals.Reward(11, "Conditions", "Add", 11, 1, false); // Diseased (1 << 11)
        q.Vitals.Reward(12, "Conditions", "Add", 2, 1, false);  // Sleep (1 << 2)
        g.RefreshParty();
        g.UpdateWorldLight();
        await Frames(4);

        var backdrop = (Control)g.FindChild("PartyBackdrop", true, false);
        var bRect = backdrop.GetGlobalRect();
        float topGap = bRect.Position.Y - topBg.GetGlobalRect().End.Y;
        float bottomGap = g.Size.Y - bRect.End.Y;
        Check(bRect.Position.X <= 0.5f, $"Party portrait backdrop is flush with left edge (x={bRect.Position.X:F1}).");
        Check(MathF.Abs(topGap - bottomGap) <= 3f, $"Full 6-party stack is vertically symmetrical below top bar (topGap={topGap:F1}, bottomGap={bottomGap:F1}).");
        var poisonBadge = (Control)g.FindChild("Status_8_poison", true, false);
        Check(poisonBadge.GetGlobalRect().Position.X >= bRect.End.X,
            $"Status icon floats outside portrait backdrop (badge.X={poisonBadge.GetGlobalRect().Position.X:F1} >= backdrop.End.X={bRect.End.X:F1}).");
        Check(!string.IsNullOrEmpty(poisonBadge.TooltipText), $"Status badge carries descriptive hover tooltip ('{poisonBadge.TooltipText}').");
        await SnapScreen("qm-full6-daylight");

        // Verify compact global tooltip theme & Lamed status icon
        Check(g.Theme != null && g.Theme.GetFontSize("font_size", "TooltipLabel") <= 12,
            $"Compact tooltip theme is installed (TooltipLabel font_size={g.Theme?.GetFontSize("font_size", "TooltipLabel")}).");
        q.Vitals.Reward(8, "Conditions", "Add", 8, 1, false); // Lamed (1 << 8)
        g.RefreshParty();
        await Frames(2);
        Check(g.FindChild("Status_8_lamed", true, false) is Control, "Lamed (Hinkend) renders its dedicated status badge.");

        // Capture HD 2D overworlds (Spannenberg + Horse + active Mounts button, riding horse, Shoreline HD vs Classic, Forest Moon, Morag)
        Check(g.GoTo(156, new(35, 29), 2), "Visit Spannenberg overworld road.");
        q.Travel.Spawn("Horse", 156, 37, 29);
        g.World!.RefreshEvents();
        SetLightingHour(12);
        await Frames(8);
        await SnapScreen("ow-lyramion-beside-horse-hd");

        Check(g.GoTo(156, new(37, 29), 2), "Step onto parked horse outside Spannenberg.");
        await Frames(8);
        Check(g.World!.CanQuickToggleTransport, "Standing over parked horse activates Mounts quick-menu button.");
        var mountsBtn = (Button)g.FindChild("QuickSlotMounts", true, false);
        Check(mountsBtn.IsVisibleInTree(), "Mounts quick button is visible and highlighted over horse.");
        await SnapScreen("ow-lyramion-horse-hd");

        // Pressing Num 1 mounts the horse immediately, and pressing Num 1 again dismounts cleanly!
        await Tap(Key.Kp1);
        await Frames(4);
        Check(q.Travel.Mode == TravelMode.Horse, "Pressing Num 1 over parked horse mounts the horse.");
        await SnapScreen("ow-lyramion-riding-hd");
        await Tap(Key.Kp1);
        await Frames(4);
        Check(q.Travel.Mode == TravelMode.Walk, "Pressing Num 1 again dismounts the horse cleanly.");

        // Shoreline HD vs Classic side-by-side verification (verifies Classic mode untouched + HD animated water/beach!)
        Check(g.GoTo(156, new(41, 36)), "Visit 2D overworld shoreline to verify full-width HD overworld.");
        SetLightingHour(12);
        await Frames(6);
        await SnapScreen("qm-full6-overworld2d");
        await Tap(Key.B); // Toggle to Classic Original
        await Frames(4);
        Check(!g.RestoredArtwork, "Switched to Original classic artwork mode.");
        await SnapScreen("ow-lyramion-shore-classic");
        await Tap(Key.B); // Back to Redrawn HD
        await Frames(4);

        // Forest Moon & Morag HD overworlds
        Check(g.GoTo(300, new(25, 25)), "Visit Forest Moon overworld in HD mode.");
        SetLightingHour(12);
        await Frames(6);
        await SnapScreen("ow-forest-moon-hd");

        Check(g.GoTo(513, new(25, 25)), "Visit Morag desert overworld in HD mode.");
        SetLightingHour(12);
        await Frames(6);
        await SnapScreen("ow-morag-hd");

        // 6.5 Verify Valdyn's feline Lionheart portrait in Redrawn mode (Classic portrait_084 untouched)
        Check(q.MemberPortrait(12, true).EndsWith("redrawn_valdyn.png"),
            "Valdyn uses custom feline Lionheart portrait in Redrawn mode.");
        Check(q.MemberPortrait(12, false).EndsWith("portrait_084.png"),
            "Valdyn keeps original Amiga portrait_084.png in Classic mode.");
        var dlg = new Dialogue(q);
        Check((dlg.Portrait(-12, true) ?? "").EndsWith("redrawn_valdyn.png")
            && (dlg.Portrait(-12, false) ?? "").EndsWith("portrait_084.png"),
            "Dialogue portrait resolves Redrawn Lionheart Valdyn vs Classic portrait_084.");

        // 7. Classic 3D town distant mountains (Spannenberg noon + night, and Burnville)
        Check(g.GoTo(263), "Enter Spannenberg for skyline & fog check.");
        Check(g.Town != null && g.Town.RestorePose(new(21.5f, 28.5f), 0, 0), "Position camera down Spannenberg east lane.");
        await Tap(Key.B); // Switch to Classic Original
        await Frames(4);
        Check(!g.RestoredArtwork, "Switched to Classic artwork mode for Spannenberg mountain check.");
        SetLightingHour(12);
        g.UpdateWorldLight();
        await Frames(6);
        await SnapScreen("classic-spannenberg-mountains-noon");
        if (Rendered)
        {
            using var classicImg = await TownFrame(g.GetViewport());
            // Sample across horizon mountain strip (row ~51..69 of 72 -> y ≈ 0.36..0.46) to confirm mountains render (not a flat band)
            int yMin = (int)(classicImg.GetHeight() * 0.36f);
            int yMax = (int)(classicImg.GetHeight() * 0.45f);
            int xMin = (int)(classicImg.GetWidth() * 0.35f);
            int xMax = (int)(classicImg.GetWidth() * 0.65f);
            float minLum = 1f, maxLum = 0f;
            for (int py = yMin; py <= yMax; py += 2)
            for (int px = xMin; px <= xMax; px += 4)
            {
                var c = classicImg.GetPixel(px, py);
                float lum = c.R * 0.3f + c.G * 0.59f + c.B * 0.11f;
                if (lum < minLum) minLum = lum;
                if (lum > maxLum) maxLum = lum;
            }
            Check(maxLum - minLum > 0.08f, $"Classic Spannenberg skyline shows distant mountain contrast (lum spread={maxLum - minLum:F3}).");
        }
        SetLightingHour(21);
        g.UpdateWorldLight();
        await Frames(6);
        await SnapScreen("classic-spannenberg-mountains-night");

        Check(g.GoTo(285), "Enter Burnville in Classic mode to check WorldLabyrinth distant mountains.");
        SetLightingHour(12);
        g.UpdateWorldLight();
        await Frames(6);
        await SnapScreen("classic-burnville-mountains");

        // Switch back to Redrawn mode for Display Options & Town haze live preview checks
        await Tap(Key.B);
        await Frames(4);
        Check(g.RestoredArtwork, "Returned to Redrawn artwork mode.");
        Check(g.GoTo(263), "Return to Spannenberg in Redrawn mode for Town haze check.");
        Check(g.Town != null && g.Town.RestorePose(new(21.5f, 28.5f), 0, 0), "Position camera down Spannenberg east lane for Town haze comparison.");
        SetLightingHour(12);
        g.UpdateWorldLight();
        await Frames(6);

        // Open Display options (F10) and capture all 7 rows including 'Town haze' ('Stadt-Nebel')
        await Tap(Key.F10);
        await Frames(3);
        Check(g.Page == "options", "F10 opens Options dialog on Display tab.");
        var hazePrev = (Button)g.FindChild("TownhazePrevious", true, false);
        var hazeNext = (Button)g.FindChild("TownhazeNext", true, false);
        Check(hazePrev.IsVisibleInTree() && hazeNext.IsVisibleInTree(), "Town haze option buttons are visible in Display settings.");
        Check(SceneLighting.TownFogLevel == 2, "Default Town haze level is Medium (2).");
        await SnapScreen("options-town-haze");

        // Cycle down to Off (2 -> 1 -> 0) and capture crystal-clear Spannenberg
        hazePrev.EmitSignal(BaseButton.SignalName.Pressed);
        hazePrev.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(2);
        Check(SceneLighting.TownFogLevel == 0, "Town haze cycles down to Off (0).");
        await Tap(Key.Escape);
        await Frames(4);
        await SnapScreen("town-haze-off");
        Image? offImg = Rendered ? await TownFrame(g.GetViewport()) : null;

        // Open Options and cycle up to Heavy (0 -> 1 -> 2 -> 3) and capture misty Spannenberg
        await Tap(Key.F10);
        await Frames(2);
        hazeNext = (Button)g.FindChild("TownhazeNext", true, false);
        hazeNext.EmitSignal(BaseButton.SignalName.Pressed);
        hazeNext.EmitSignal(BaseButton.SignalName.Pressed);
        hazeNext.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(2);
        Check(SceneLighting.TownFogLevel == 3, "Town haze cycles up to Heavy (3).");
        await Tap(Key.Escape);
        await Frames(4);
        await SnapScreen("town-haze-heavy");
        if (offImg != null)
        {
            using var heavyImg = await TownFrame(g.GetViewport());
            double diffSum = 0; int samples = 0;
            int cx0 = (int)(offImg.GetWidth() * 0.42f), cx1 = (int)(offImg.GetWidth() * 0.58f);
            int cy0 = (int)(offImg.GetHeight() * 0.48f), cy1 = (int)(offImg.GetHeight() * 0.56f);
            for (int py = cy0; py <= cy1; py += 2)
            for (int px = cx0; px <= cx1; px += 4)
            {
                var a = offImg.GetPixel(px, py); var b = heavyImg.GetPixel(px, py);
                diffSum += Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
                samples++;
            }
            offImg.Dispose();
            double avgDiff = diffSum / Math.Max(1, samples);
            Check(avgDiff > 0.08, $"Heavy town haze visibly shifts distant town geometry vs Off (avgDiff={avgDiff:F3}).");
        }

        // Restore Town haze back to default Medium (2) and persist
        await Tap(Key.F10);
        await Frames(2);
        hazePrev = (Button)g.FindChild("TownhazePrevious", true, false);
        hazePrev.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(2);
        Check(SceneLighting.TownFogLevel == 2, "Town haze restored to default Medium (2).");
        await Tap(Key.Escape);
        await Frames(2);

        // Restore solo party for cleanliness
        foreach (int cid in new[] { 8, 9, 2, 11, 12 }) q.Party.Leave(cid);
    }
}
