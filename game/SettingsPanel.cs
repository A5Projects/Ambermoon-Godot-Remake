using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Interface;

internal static class SettingsPanel
{
    internal static Control Create(Control parent, ExplorerPreferences preferences, ExpeditionAudio sound,
        bool combat, Action applyDisplay, Action<string> report,
        Action? applyFirstPersonView = null, Action? applyHud = null, Rect2I? bounds = null,
        Action? openConsole = null, int initialTab = -1, Control? modalHost = null,
        Action? onBindingsChanged = null, Action<int>? onTabChanged = null,
        Func<bool>? getFreeMouse = null, Action<bool>? setFreeMouse = null)
    {
        var rect = bounds ?? new Rect2I(118, 59, 724, 482);
        var panel = StoneUi.Panel(parent, rect.Position.X, rect.Position.Y, rect.Size.X, rect.Size.Y, inset: false, brass: true);
        int pw = rect.Size.X, ph = rect.Size.Y;

        StoneUi.Heading(panel, "Options", 22, 14, pw - 224, 26, 14, StoneUi.Amber);
        var versionLbl = StoneUi.Body(panel, UpdateChecker.CurrentVersionLabel, pw - 202, 14, 180, 26, 12, StoneUi.Muted,
            wrap: false, translate: false, align: HorizontalAlignment.Right, valign: VerticalAlignment.Center);
        versionLbl.Name = "SettingsVersionLabel";
        StoneUi.Rule(panel, 22, 44, pw - 44);

        var tabs = new[] { "Display", "Controls", "Keybindings", "Sound", "Gameplay" };
        var switches = new Button[tabs.Length];
        int tabGap = 6;
        int tabW = (pw - 44 - tabGap * (tabs.Length - 1)) / tabs.Length;

        int bodyY = 96;
        int bodyH = ph - bodyY - 92;
        var bodyWell = StoneUi.Well(panel, 22, bodyY, pw - 44, Math.Max(260, bodyH));
        int bw = pw - 44, bh = Math.Max(260, bodyH);
        var body = Put(bodyWell, new Control { MouseFilter = Control.MouseFilterEnum.Ignore }, 14, 10, bw - 28, bh - 20);
        int innerW = bw - 28;
        int innerH = bh - 20;
        int active = -1;
        bool hasMouseModeToggle = getFreeMouse != null && setFreeMouse != null;

        void Choose(int tab, bool force = false)
        {
            if (!force && active == tab) return;
            KeybindCapture.Cancel();
            active = tab;
            onTabChanged?.Invoke(tab);
            for (int i = 0; i < tabs.Length; i++)
            {
                bool isSel = tab == i;
                switches[i].Disabled = isSel;
                switches[i].AddThemeStyleboxOverride("disabled", StoneUi.MakeBarStyle(new Color("#4e4a36"), StoneUi.Amber, true));
                switches[i].AddThemeColorOverride("font_disabled_color", StoneUi.Amber);
            }
            foreach (Node child in body.GetChildren()) { body.RemoveChild(child); child.QueueFree(); }

            if (tab == 0)
            {
                const int rowH = 26;
                const int rowStep = 31;
                const int totalContentH = 10 * rowStep + 2;
                bool needsScroll = totalContentH > innerH;
                Control dispHost = body;
                int dispW = innerW;
                if (needsScroll)
                {
                    var dispScroll = Put(body, new ScrollContainer
                    {
                        Name = "DisplayScroll",
                        HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                        VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
                        FollowFocus = true
                    }, 0, 0, innerW, innerH);
                    StoneUi.StyleScrollBar(dispScroll);
                    dispW = innerW - 18;
                    var dispContent = new Control
                    {
                        Name = "DisplayContent",
                        CustomMinimumSize = new Vector2(dispW, totalContentH),
                        Size = new Vector2(dispW, totalContentH),
                        MouseFilter = Control.MouseFilterEnum.Ignore
                    };
                    dispScroll.AddChild(dispContent);
                    dispHost = dispContent;
                }

                int y = 0;
                CycleAt(y, rowH, "Window", new[] { "Windowed", "Fullscreen" }, preferences.Fullscreen ? 1 : 0, v => preferences.Fullscreen = v == 1, host: dispHost, hostWidth: dispW);
                y += rowStep;
                CycleAt(y, rowH, "Aspect ratio", new[] { "Full", "16:9" }, preferences.Aspect16x9 ? 1 : 0, v => preferences.Aspect16x9 = v == 1, host: dispHost, hostWidth: dispW);
                y += rowStep;
                CycleAt(y, rowH, "Vertical sync", new[] { "Off", "On" }, preferences.Vsync ? 1 : 0, v => preferences.Vsync = v == 1, host: dispHost, hostWidth: dispW);
                y += rowStep;
                string autoCapLabel = GameText.German
                    ? $"Auto (≤{ExplorerPreferences.SafeUncappedCeiling} FPS)"
                    : $"Auto (≤{ExplorerPreferences.SafeUncappedCeiling} fps)";
                CycleAt(y, rowH, "Frame limit", ExplorerPreferences.Caps.Select(v => v == 0 ? autoCapLabel : $"{v} fps").ToArray(), preferences.Cap, v => preferences.Cap = v, host: dispHost, hostWidth: dispW);
                y += rowStep;
                CycleAt(y, rowH, "Field of view", ["90%", "95%", "100%", "105%", "110%"], preferences.View.FovSteps + 2, v =>
                {
                    preferences.View = preferences.View with { FovSteps = v - 2 };
                    applyFirstPersonView?.Invoke();
                }, host: dispHost, hostWidth: dispW);
                y += rowStep;
                CycleAt(y, rowH, "Town haze", ["Off", "Light", "Medium", "Heavy"], preferences.TownFog, v => preferences.TownFog = v, host: dispHost, hostWidth: dispW);
                y += rowStep;

                string[] presetNames = ["Low", "Medium", "High", "Custom"];
                Action? refreshScale = null;
                Action? refreshEdges = null;
                Action? refreshDungeonGi = null;

                CaptionAt(y, rowH, "Quality preset", dispHost, dispW);
                int presetCtrlLeft = Math.Max(220, dispW - 386);
                int presetBtnSz = Math.Min(36, rowH - 2);
                int presetValW = dispW - presetCtrlLeft - presetBtnSz * 2 - 12;
                var presetVal = StoneUi.Body(dispHost, presetNames[(int)preferences.ResolvedGraphicsPreset],
                    presetCtrlLeft + presetBtnSz + 6, y, presetValW, rowH, 14, StoneUi.Amber,
                    wrap: false, align: HorizontalAlignment.Center, valign: VerticalAlignment.Center);
                presetVal.Name = "GraphicsPresetValue";
                void RefreshPreset()
                {
                    if (GodotObject.IsInstanceValid(presetVal))
                        presetVal.Text = GameText.T(presetNames[(int)preferences.ResolvedGraphicsPreset]);
                }
                void StepPreset(int direction)
                {
                    var cur = preferences.ResolvedGraphicsPreset;
                    GraphicsPreset next = cur == GraphicsPreset.Custom
                        ? (direction > 0 ? GraphicsPreset.High : GraphicsPreset.Low)
                        : (GraphicsPreset)(((int)cur + direction + 3) % 3);
                    preferences.ApplyGraphicsPreset(next);
                    RefreshPreset();
                    refreshScale?.Invoke();
                    refreshEdges?.Invoke();
                    refreshDungeonGi?.Invoke();
                    Changed();
                }
                StoneUi.BarButton(dispHost, "‹", presetCtrlLeft, y + (rowH - presetBtnSz) / 2, presetBtnSz, presetBtnSz, () => StepPreset(-1),
                    name: "GraphicsPresetPrevious", fontSize: 16, translate: false);
                StoneUi.BarButton(dispHost, "›", dispW - presetBtnSz, y + (rowH - presetBtnSz) / 2, presetBtnSz, presetBtnSz, () => StepPreset(1),
                    name: "GraphicsPresetNext", fontSize: 16, translate: false);
                y += rowStep;

                (_, refreshScale) = CycleLiveAt(y, rowH, "3D resolution", ["75%", "100% · native", "125%", "150%"],
                    () => preferences.Scale, v => { preferences.Scale = v; RefreshPreset(); }, host: dispHost, hostWidth: dispW);
                y += rowStep;
                (_, refreshEdges) = CycleLiveAt(y, rowH, "Edge antialiasing", ["Off", "2× MSAA", "4× MSAA"],
                    () => preferences.Edges, v => { preferences.Edges = v; RefreshPreset(); }, host: dispHost, hostWidth: dispW);
                y += rowStep;
                (_, refreshDungeonGi) = CycleLiveAt(y, rowH, "Dungeon GI", ["Standard", "High (SDFGI)"],
                    () => preferences.DungeonGi ? 1 : 0, v => { preferences.DungeonGi = v == 1; RefreshPreset(); }, host: dispHost, hostWidth: dispW);
            }
            if (tab == 1)
            {
                const int rowH = 26;
                const int rowStep = 31;
                int totalContentH = hasMouseModeToggle ? 320 : 268;
                bool needsScroll = totalContentH > innerH;
                Control ctrlHost = body;
                int ctrlW = innerW;
                if (needsScroll)
                {
                    var ctrlScroll = Put(body, new ScrollContainer
                    {
                        Name = "ControlsScroll",
                        HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                        VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
                        FollowFocus = true
                    }, 0, 0, innerW, innerH);
                    StoneUi.StyleScrollBar(ctrlScroll);
                    ctrlW = innerW - 18;
                    var ctrlContent = new Control
                    {
                        Name = "ControlsContent",
                        CustomMinimumSize = new Vector2(ctrlW, totalContentH),
                        Size = new Vector2(ctrlW, totalContentH),
                        MouseFilter = Control.MouseFilterEnum.Ignore
                    };
                    ctrlScroll.AddChild(ctrlContent);
                    ctrlHost = ctrlContent;
                }

                int y = 0;
                LevelAt(y, rowH, "Mouse sensitivity", .25f, 2.5f, .05f, preferences.Look, v => preferences.Look = v, host: ctrlHost, hostWidth: ctrlW);
                y += rowStep;
                CycleAt(y, rowH, "Vertical mouse look", new[] { "Normal", "Inverted" }, preferences.Invert ? 1 : 0, v => preferences.Invert = v == 1, host: ctrlHost, hostWidth: ctrlW);
                y += rowStep;
                CycleAt(y, rowH, "Interaction hints", new[] { "Off", "On" }, preferences.InteractionHints ? 1 : 0, v => preferences.InteractionHints = v == 1, host: ctrlHost, hostWidth: ctrlW);
                y += rowStep;
                CycleAt(y, rowH, "Quick menu HUD", new[] { "Off", "On" }, preferences.ShowQuickMenu ? 1 : 0, v =>
                {
                    preferences.ShowQuickMenu = v == 1;
                    applyHud?.Invoke();
                }, host: ctrlHost, hostWidth: ctrlW);
                y += rowStep;
                CycleAt(y, rowH, "Quick menu scale", new[] { "1.0×", "1.5×" }, preferences.QuickUiScale, v =>
                {
                    preferences.QuickUiScale = v;
                    applyHud?.Invoke();
                }, host: ctrlHost, hostWidth: ctrlW);
                y += rowStep;
                CycleAt(y, rowH, "Vertical look range", ["Free", "Fixed", "±20°"], (int)preferences.View.Pitch, v =>
                {
                    preferences.View = preferences.View with { Pitch = (PitchLimit)v };
                    applyFirstPersonView?.Invoke();
                }, host: ctrlHost, hostWidth: ctrlW);
                y += rowStep;

                if (hasMouseModeToggle)
                {
                    const int mouseRowH = 28;
                    CaptionAt(y, mouseRowH, "First-person mouse", ctrlHost, ctrlW, drawRule: false);
                    int ctrlLeft = Math.Max(220, ctrlW - 386);
                    int btnW = ctrlW - ctrlLeft;
                    Button? mouseBtn = null;
                    void RefreshMouseBtn(bool free)
                    {
                        if (mouseBtn == null || !GodotObject.IsInstanceValid(mouseBtn)) return;
                        mouseBtn.Text = GameText.T(free ? "Free cursor (click mode)" : "Mouse look (3D)");
                        var bg = free ? new Color("#4a4835") : StoneUi.TileBg;
                        var border = free ? StoneUi.Brass : StoneUi.BevelHi;
                        mouseBtn.AddThemeStyleboxOverride("normal", StoneUi.MakeBarStyle(bg, border, false));
                        mouseBtn.AddThemeColorOverride("font_color", free ? StoneUi.Amber : StoneUi.Ivory);
                    }
                    bool initialFree = getFreeMouse!();
                    mouseBtn = StoneUi.BarButton(ctrlHost, initialFree ? "Free cursor (click mode)" : "Mouse look (3D)",
                        ctrlLeft, y + 1, btnW, mouseRowH - 2, () =>
                        {
                            bool next = !getFreeMouse!();
                            setFreeMouse!(next);
                            RefreshMouseBtn(next);
                        },
                        name: "FirstPersonMouseToggle",
                        accent: initialFree,
                        tip: "Toggle between 3D mouse look and free cursor click mode",
                        fontSize: 13);
                    RefreshMouseBtn(initialFree);
                    string toggleKey = preferences.Bindings.PrimaryLabel(BindAction.FreeMouseToggle);
                    StoneUi.Body(ctrlHost, GameText.F($"Hotkey: {toggleKey} in 3D view — switch back to Mouse look anytime."),
                        0, y + mouseRowH + 2, ctrlW, 16, 11, StoneUi.Muted, wrap: false, translate: false);
                    StoneUi.Rule(ctrlHost, 0, y + mouseRowH + 20, ctrlW, new Color(StoneUi.Brass.R, StoneUi.Brass.G, StoneUi.Brass.B, 0.20f));
                    y += mouseRowH + 24;
                }

                static string ControllerSummaryText(bool enabled) => enabled
                    ? "LS Move/Cursor · RS Look/Scroll · LB Wheel · A Select · B Back · X Pick/Drop · Y Alt"
                    : "All controller inputs are ignored to prevent interference.";

                Label? ctrlSummary = null;
                Label? ctrlSensCaption = null;
                HSlider? ctrlSensSlider = null;
                Label? ctrlSensValue = null;
                void RefreshControllerState(bool enabled)
                {
                    if (ctrlSensSlider != null && GodotObject.IsInstanceValid(ctrlSensSlider))
                    {
                        ctrlSensSlider.Editable = enabled;
                        ctrlSensSlider.FocusMode = enabled ? Control.FocusModeEnum.Click : Control.FocusModeEnum.None;
                        ctrlSensSlider.Modulate = enabled ? Colors.White : new Color(1f, 1f, 1f, 0.38f);
                    }
                    if (ctrlSensCaption != null && GodotObject.IsInstanceValid(ctrlSensCaption))
                        ctrlSensCaption.AddThemeColorOverride("font_color", enabled ? StoneUi.Ivory : StoneUi.Muted);
                    if (ctrlSensValue != null && GodotObject.IsInstanceValid(ctrlSensValue))
                        ctrlSensValue.AddThemeColorOverride("font_color", enabled ? StoneUi.Amber : StoneUi.Muted);
                    if (ctrlSummary != null && GodotObject.IsInstanceValid(ctrlSummary))
                        ctrlSummary.Text = GameText.T(ControllerSummaryText(enabled));
                }

                CycleAt(y, rowH, "Controller support", new[] { "Off", "On" }, preferences.ControllerEnabled ? 1 : 0, v =>
                {
                    bool enabled = v == 1;
                    preferences.ControllerEnabled = enabled;
                    preferences.ApplyControls();
                    RefreshControllerState(enabled);
                }, host: ctrlHost, hostWidth: ctrlW, controlPrefix: "ControllerSupport");
                y += rowStep;

                (ctrlSensCaption, ctrlSensSlider, ctrlSensValue) = LevelAt(y, rowH, "Controller sensitivity",
                    0.35f, 2.50f, 0.05f, preferences.ControllerSensitivity, v =>
                    {
                        preferences.ControllerSensitivity = v;
                        preferences.ApplyControls();
                    }, host: ctrlHost, hostWidth: ctrlW, controlPrefix: "ControllerSensitivity");
                y += rowStep;

                ctrlSummary = StoneUi.Body(ctrlHost, ControllerSummaryText(preferences.ControllerEnabled),
                    0, y - 2, ctrlW, 18, 11, StoneUi.Muted, wrap: false);
                ctrlSummary.Name = "ControllerSummary";
                ctrlSummary.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                RefreshControllerState(preferences.ControllerEnabled);
            }
            if (tab == 2)
            {
                BuildKeybindingsTab();
            }
            if (tab == 3)
            {
                Level(0, "Master", 0, 1, .01f, preferences.Master, v => preferences.Master = v);
                Level(1, "Music", 0, 1, .05f, preferences.Music, v => preferences.Music = v);
                Level(2, "Effects", 0, 1, .05f, preferences.Effects, v => preferences.Effects = v);
                Level(3, "Footsteps", 0, 1, .05f, preferences.Steps, v => preferences.Steps = v);
                int ctrlX = Math.Max(220, innerW / 2 - 60);
                StoneUi.BarButton(body, "Hear effect", ctrlX, 198, 152, 34, () => sound.PlayEffect("equip"));
                StoneUi.BarButton(body, "Hear footstep", ctrlX + 162, 198, 162, 34, sound.StepSound);
                StoneUi.Body(body, "Playing", 0, 244, 180, 28, 13, StoneUi.Amber, wrap: false, valign: VerticalAlignment.Center);
                StoneUi.Body(body, sound.Title, ctrlX, 244, innerW - ctrlX, 28, 14, StoneUi.Ivory, wrap: false, translate: false, valign: VerticalAlignment.Center);
            }
            if (tab == 4)
            {
                bool showConsoleRow = openConsole != null && preferences.EffectiveDevTools;
                int totalContentH = showConsoleRow ? 342 : 302;
                bool needsScroll = totalContentH > innerH;
                Control gpHost = body;
                int gpW = innerW;
                if (needsScroll)
                {
                    var gpScroll = Put(body, new ScrollContainer
                    {
                        Name = "GameplayScroll",
                        HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                        VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
                        FollowFocus = true
                    }, 0, 0, innerW, innerH);
                    StoneUi.StyleScrollBar(gpScroll);
                    gpW = innerW - 18;
                    var gpContent = new Control
                    {
                        Name = "GameplayContent",
                        CustomMinimumSize = new Vector2(gpW, totalContentH),
                        Size = new Vector2(gpW, totalContentH),
                        MouseFilter = Control.MouseFilterEnum.Ignore
                    };
                    gpScroll.AddChild(gpContent);
                    gpHost = gpContent;
                }

                var levels = new[] { CombatDifficulty.Story, CombatDifficulty.Original, CombatDifficulty.Hard };
                static string DifficultySummary(CombatDifficulty d) => d switch
                {
                    CombatDifficulty.Story => "Weak enemies · 0% weapon break & spell fail · 2.0 kg/STR carry limit.",
                    CombatDifficulty.Hard => "Stronger enemies (+25%) · Higher miss, break & classic spell fail · 0.5 kg/STR.",
                    _ => "Base enemies · Low miss & break chance · Half spell fail · 1.0 kg/STR carry."
                };
                var diffSummary = StoneUi.Body(gpHost, DifficultySummary(preferences.Difficulty), 0, 27, gpW, 18, 11, StoneUi.Muted, wrap: false);
                diffSummary.Name = "DifficultySummary";
                diffSummary.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                CycleAt(0, 26, "Combat difficulty", new[] { "Story", "Normal", "Hard" }, Array.IndexOf(levels, preferences.Difficulty),
                    v =>
                    {
                        preferences.Difficulty = levels[v];
                        preferences.ApplyGameplay();
                        diffSummary.Text = GameText.T(DifficultySummary(levels[v]));
                        for (Node? n = parent; n != null; n = n.GetParent())
                            if (n is Expedition exp) { exp.RefreshParty(); break; }
                    }, host: gpHost, hostWidth: gpW);

                CycleAt(47, 26, "Combat speed", ExplorerPreferences.BattleSpeedLabels,
                    Math.Clamp(preferences.BattleSpeed, 0, ExplorerPreferences.BattleSpeedLabels.Length - 1),
                    v => preferences.BattleSpeed = v, host: gpHost, hostWidth: gpW);
                StoneUi.Body(gpHost, "Adjusts combat playback and animation speed.", 0, 74, gpW, 14, 11, StoneUi.Muted, wrap: false);

                CycleAt(92, 26, "Auto-battle rounds", new[] { "Off", "5 rounds", "10 rounds", "15 rounds", "Unlimited" }, preferences.AutoBattleRounds,
                    v => preferences.AutoBattleRounds = v, host: gpHost, hostWidth: gpW);
                StoneUi.Body(gpHost, "Number of consecutive rounds Auto-Battle plays before pausing.", 0, 119, gpW, 14, 11, StoneUi.Muted, wrap: false);

                CycleAt(137, 26, "Autosave", new[] { "Off", "10 min", "20 min", "30 min" }, preferences.AutosaveChoiceIndex,
                    v => preferences.AutosaveMinutes = ExplorerPreferences.AutosaveChoices[v], host: gpHost, hostWidth: gpW);
                StoneUi.Body(gpHost, "Automatically saves during safe exploration.", 0, 164, gpW, 14, 11, StoneUi.Muted, wrap: false);

                CycleAt(182, 26, "Level-up popup", new[] { "Off", "On" }, preferences.LevelUpPopup ? 1 : 0,
                    v => preferences.LevelUpPopup = v == 1, host: gpHost, hostWidth: gpW, controlPrefix: "LevelUpPopup");
                StoneUi.Body(gpHost, "Show celebratory level-up window after gaining a level.", 0, 209, gpW, 14, 11, StoneUi.Muted, wrap: false);

                CycleAt(227, 26, "Shared gold & rations", new[] { "Off", "On" }, preferences.GlobalFunds ? 1 : 0, v =>
                {
                    preferences.GlobalFunds = v == 1;
                    preferences.ApplyGameplay();
                }, host: gpHost, hostWidth: gpW);
                StoneUi.Body(gpHost, "Traders split gold roughly equally across the party and camping shares all carried rations.",
                    0, 254, gpW, 16, 11, StoneUi.Muted, wrap: false);

                CycleAt(274, 26, "Developer tools", new[] { "Off", "On" }, preferences.DevTools ? 1 : 0, v =>
                {
                    preferences.DevTools = v == 1;
                    Callable.From(() => { if (active == 4 && GodotObject.IsInstanceValid(body)) Choose(4, force: true); }).CallDeferred();
                }, host: gpHost, hostWidth: gpW);

                if (showConsoleRow)
                {
                    int consoleY = 310;
                    StoneUi.Body(gpHost, "Developer console", 0, consoleY, Math.Min(250, gpW / 2 - 20), 30, 14, StoneUi.Ivory,
                        wrap: false, valign: VerticalAlignment.Center);
                    StoneUi.BarButton(gpHost, "Console   F11", gpW - 196, consoleY, 196, 30, openConsole!,
                        name: "GameplayConsole", tip: "Open developer console (F11)");
                }
            }
        }

        void BuildKeybindingsTab()
        {
            var binds = preferences.Bindings;
            const int scrollBarReserve = 22;
            const int slotGap = 8;
            int listW = innerW - scrollBarReserve;
            int slotW = Math.Clamp((listW - 210) / 2, 138, 174);
            int col2X = listW - slotW - 4;
            int col1X = col2X - slotGap - slotW;
            int labelW = Math.Max(150, col1X - 18);

            // Pinned column headers
            StoneUi.Body(body, "Action", 8, 0, labelW, 22, 12, StoneUi.Muted, wrap: false, valign: VerticalAlignment.Center);
            StoneUi.Body(body, "Primary", col1X, 0, slotW, 22, 12, StoneUi.Amber, wrap: false, align: HorizontalAlignment.Center, valign: VerticalAlignment.Center);
            StoneUi.Body(body, "Secondary (Key / Pad)", col2X, 0, slotW, 22, 12, StoneUi.Muted, wrap: false, align: HorizontalAlignment.Center, valign: VerticalAlignment.Center);
            StoneUi.Rule(body, 0, 23, innerW, new Color(StoneUi.Brass.R, StoneUi.Brass.G, StoneUi.Brass.B, 0.42f));

            int footerH = 38;
            int listY = 27;
            int listH = Math.Max(140, innerH - listY - footerH - 4);

            var scroll = Put(body, new ScrollContainer
            {
                Name = "KeybindingsScroll",
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
                FollowFocus = true
            }, 0, listY, innerW, listH);

            StoneUi.StyleScrollBar(scroll);

            var content = new Control { Name = "KeybindingsList", MouseFilter = Control.MouseFilterEnum.Ignore };
            scroll.AddChild(content);

            // Pinned bottom status + Reset defaults button
            int footY = innerH - footerH + 4;
            StoneUi.Rule(body, 0, footY - 5, innerW, new Color(StoneUi.Brass.R, StoneUi.Brass.G, StoneUi.Brass.B, 0.28f));
            int resetW = 166;
            var statusLbl = StoneUi.Body(body, "Click a slot to assign a key, mouse thumb button (M4/M5), or gamepad.",
                4, footY, innerW - resetW - 14, 32, 11, StoneUi.Muted, valign: VerticalAlignment.Center);
            statusLbl.Name = "KeybindStatus";

            var slotButtons = new Dictionary<(BindAction Action, int Slot), Button>();

            void StyleSlotButton(Button btn, InputBinding binding, int slot)
            {
                btn.Text = binding.MenuLabel();
                Color col = binding.IsEmpty ? StoneUi.Muted : slot == 0 ? StoneUi.Amber : StoneUi.Ivory;
                btn.AddThemeColorOverride("font_color", col);
                btn.AddThemeColorOverride("font_hover_color", StoneUi.Amber);
                btn.AddThemeColorOverride("font_pressed_color", StoneUi.Ivory);
            }

            void RefreshAllButtons()
            {
                foreach (var ((act, slot), btn) in slotButtons)
                    StyleSlotButton(btn, binds.GetSlot(act, slot), slot);
            }

            void SetStatus(string text, Color color)
            {
                if (!GodotObject.IsInstanceValid(statusLbl)) return;
                statusLbl.Text = text;
                statusLbl.AddThemeColorOverride("font_color", color);
            }

            void OpenCapture(BindActionMeta meta, int slot)
            {
                var host = modalHost ?? parent;
                KeybindCapture.Begin(host, meta.Label, slot, binds.GetSlot(meta.Action, slot),
                    onBound: binding =>
                    {
                        binds.SetSlot(meta.Action, slot, binding, out var clearedFrom);
                        RefreshAllButtons();
                        if (preferences.Save() != Error.Ok) report("Could not save options");
                        onBindingsChanged?.Invoke();

                        string actName = GameText.T(meta.Label);
                        if (binding.IsEmpty)
                        {
                            SetStatus(GameText.German
                                ? $"{actName}: Belegung geleert."
                                : $"Cleared binding for {actName}.", StoneUi.Muted);
                        }
                        else if (clearedFrom is { } other)
                        {
                            string otherName = GameText.T(KeyBindings.MetaOf(other).Label);
                            SetStatus(GameText.German
                                ? $"{binding.MenuLabel()} → {actName} (von {otherName} entfernt)."
                                : $"Bound {binding.MenuLabel()} to {actName} (cleared from {otherName}).", StoneUi.Amber);
                        }
                        else
                        {
                            SetStatus(GameText.German
                                ? $"{binding.MenuLabel()} → {actName}."
                                : $"Bound {binding.MenuLabel()} to {actName}.", StoneUi.Good);
                        }
                    },
                    onCancel: () => { });
            }

            int y = 4;
            string? lastCat = null;
            int rowIdx = 0;
            foreach (var meta in KeyBindings.Catalog)
            {
                if (meta.Category != lastCat)
                {
                    if (lastCat != null) y += 8;
                    lastCat = meta.Category;
                    StoneUi.Heading(content, meta.Category, 8, y, listW - 12, 22, 14, StoneUi.Amber);
                    StoneUi.Rule(content, 6, y + 22, listW - 10, new Color(StoneUi.Brass.R, StoneUi.Brass.G, StoneUi.Brass.B, 0.30f));
                    y += 26;
                    rowIdx = 0;
                }

                const int rowH = 31;
                if (rowIdx % 2 == 1)
                {
                    Put(content, new ColorRect
                    {
                        Color = new Color(1f, 0.98f, 0.90f, 0.032f),
                        MouseFilter = Control.MouseFilterEnum.Ignore
                    }, 4, y, listW - 6, rowH);
                }
                StoneUi.Body(content, meta.Label, 10, y, labelW, rowH, 13, StoneUi.Ivory, wrap: false, valign: VerticalAlignment.Center);

                var capturedMeta = meta;
                for (int slot = 0; slot < 2; slot++)
                {
                    int sIdx = slot;
                    int bx = sIdx == 0 ? col1X : col2X;
                    string tip = sIdx == 0
                        ? "Click to assign primary key, mouse button (M4/M5/MMB/RMB), or gamepad"
                        : "Click to assign secondary key, mouse button (M4/M5/MMB/RMB), or controller";
                    var btn = StoneUi.BarButton(content, binds.GetSlot(meta.Action, sIdx).MenuLabel(),
                        bx, y + 2, slotW, rowH - 4,
                        () => OpenCapture(capturedMeta, sIdx),
                        name: $"Bind_{meta.Action}_{sIdx}",
                        tip: tip,
                        fontSize: 12,
                        translate: false);
                    StyleSlotButton(btn, binds.GetSlot(meta.Action, sIdx), sIdx);
                    slotButtons[(meta.Action, sIdx)] = btn;
                }

                y += rowH + 1;
                rowIdx++;
            }

            content.CustomMinimumSize = new Vector2(listW, y + 6);
            content.Size = content.CustomMinimumSize;

            StoneUi.BarButton(body, "Reset defaults", innerW - resetW, footY, resetW, 32, () =>
            {
                binds.ResetDefaults();
                RefreshAllButtons();
                if (preferences.Save() != Error.Ok) report("Could not save options");
                onBindingsChanged?.Invoke();
                SetStatus(GameText.T("Keybindings reset to defaults."), StoneUi.Amber);
            }, name: "ResetKeybinds", tip: "Restore all default keybindings (clears secondary slots)", fontSize: 12);
        }

        void Changed()
        {
            if (active == 0) applyDisplay();
            if (active == 1) preferences.ApplyControls();
            if (active == 3) preferences.ApplyVolume();
            if (preferences.Save() != Error.Ok) report("Could not save options");
        }

        int RowStep() => 46;
        int RowTop(int row) => row * RowStep();

        Label CaptionAt(int top, int h, string title, Control? host = null, int? hostWidth = null, bool drawRule = true)
        {
            var container = host ?? body;
            int w = hostWidth ?? innerW;
            var label = StoneUi.Body(container, title, 0, top, Math.Min(250, w / 2 - 20), h, 14, StoneUi.Ivory, wrap: false, valign: VerticalAlignment.Center);
            if (drawRule)
                StoneUi.Rule(container, 0, top + h + 2, w, new Color(StoneUi.Brass.R, StoneUi.Brass.G, StoneUi.Brass.B, 0.20f));
            return label;
        }

        (Label Value, Action Refresh) CycleLiveAt(int top, int h, string name, string[] choices, Func<int> getSelected, Action<int> change,
            Control? host = null, int? hostWidth = null, string? controlPrefix = null)
        {
            var container = host ?? body;
            int w = hostWidth ?? innerW;
            string prefix = controlPrefix ?? name.Replace(" ", "");
            CaptionAt(top, h, name, container, w);
            int ctrlLeft = Math.Max(220, w - 386);
            int btnSz = Math.Min(36, h - 2);
            int valW = w - ctrlLeft - btnSz * 2 - 12;
            var value = StoneUi.Body(container, choices[Math.Clamp(getSelected(), 0, choices.Length - 1)], ctrlLeft + btnSz + 6, top, valW, h, 14, StoneUi.Amber,
                wrap: false, align: HorizontalAlignment.Center, valign: VerticalAlignment.Center);
            value.Name = prefix + "Value";
            void Refresh()
            {
                if (GodotObject.IsInstanceValid(value))
                    value.Text = GameText.T(choices[Math.Clamp(getSelected(), 0, choices.Length - 1)]);
            }
            void Adjust(int direction)
            {
                int next = (getSelected() + direction + choices.Length) % choices.Length;
                change(next);
                Refresh();
                Changed();
            }
            StoneUi.BarButton(container, "‹", ctrlLeft, top + (h - btnSz) / 2, btnSz, btnSz, () => Adjust(-1),
                name: prefix + "Previous", fontSize: 16, translate: false);
            StoneUi.BarButton(container, "›", w - btnSz, top + (h - btnSz) / 2, btnSz, btnSz, () => Adjust(1),
                name: prefix + "Next", fontSize: 16, translate: false);
            return (value, Refresh);
        }

        void CycleAt(int top, int h, string name, string[] choices, int selected, Action<int> change,
            Control? host = null, int? hostWidth = null, string? controlPrefix = null) =>
            CycleLiveAt(top, h, name, choices, () => selected, v => { selected = v; change(v); }, host, hostWidth, controlPrefix);

        (Label Caption, HSlider Slider, Label Value) LevelAt(int top, int h, string name, float low, float high, float increment, float initial,
            Action<float> change, Control? host = null, int? hostWidth = null, string? controlPrefix = null)
        {
            var container = host ?? body;
            int w = hostWidth ?? innerW;
            string prefix = controlPrefix ?? name.Replace(" ", "");
            var caption = CaptionAt(top, h, name, container, w);
            int ctrlLeft = Math.Max(220, w - 386);
            int sliderW = w - ctrlLeft - 84;
            var slider = Put(container, new HSlider
            {
                MinValue = low, MaxValue = high, Step = increment, Value = initial,
                FocusMode = Control.FocusModeEnum.Click
            }, ctrlLeft, top + (h - 22) / 2, sliderW, 22);
            slider.Name = prefix + "Slider";
            slider.AddThemeStyleboxOverride("slider", Box(new Color("#1d1f19"), new Color("#656757")));
            slider.AddThemeStyleboxOverride("grabber_area", Box(new Color("#8f7843"), StoneUi.Amber));
            var value = StoneUi.Body(container, $"{initial:P0}", w - 76, top, 76, h, 14, StoneUi.Amber,
                wrap: false, translate: false, align: HorizontalAlignment.Right, valign: VerticalAlignment.Center);
            value.Name = prefix + "Value";
            slider.ValueChanged += amount => { value.Text = $"{amount:P0}"; change((float)amount); Changed(); };
            return (caption, slider, value);
        }

        void Level(int row, string name, float low, float high, float increment, float initial, Action<float> change) =>
            LevelAt(RowTop(row), RowStep() - 4, name, low, high, increment, initial, change);

        for (int i = 0; i < tabs.Length; i++)
        {
            int tab = i;
            switches[i] = StoneUi.BarButton(panel, tabs[i], 22 + i * (tabW + tabGap), 54, tabW, 34, () => Choose(tab),
                name: tabs[i] + "Settings", fontSize: 13);
        }
        int startTab = initialTab >= 0 && initialTab < tabs.Length ? initialTab : (combat ? 4 : 0);
        Choose(startTab);
        return panel;
    }
}
