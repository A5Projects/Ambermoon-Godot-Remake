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
                Cycle(0, "Window", new[] { "Windowed", "Fullscreen" }, preferences.Fullscreen ? 1 : 0, v => preferences.Fullscreen = v == 1);
                Cycle(1, "Aspect ratio", new[] { "Full", "16:9" }, preferences.Aspect16x9 ? 1 : 0, v => preferences.Aspect16x9 = v == 1);
                Cycle(2, "Vertical sync", new[] { "Off", "On" }, preferences.Vsync ? 1 : 0, v => preferences.Vsync = v == 1);
                string autoCapLabel = GameText.German
                    ? $"Auto (≤{ExplorerPreferences.SafeUncappedCeiling} FPS)"
                    : $"Auto (≤{ExplorerPreferences.SafeUncappedCeiling} fps)";
                Cycle(3, "Frame limit", ExplorerPreferences.Caps.Select(v => v == 0 ? autoCapLabel : $"{v} fps").ToArray(), preferences.Cap, v => preferences.Cap = v);
                Cycle(4, "3D resolution", new[] { "75%", "100% · native", "125%", "150%" }, preferences.Scale, v => preferences.Scale = v);
                Cycle(5, "Edge antialiasing", new[] { "Off", "2× MSAA", "4× MSAA" }, preferences.Edges, v => preferences.Edges = v);
                Cycle(6, "Field of view", ["90%", "95%", "100%", "105%", "110%"], preferences.View.FovSteps + 2, v =>
                {
                    preferences.View = preferences.View with { FovSteps = v - 2 };
                    applyFirstPersonView?.Invoke();
                });
                Cycle(7, "Town haze", ["Off", "Light", "Medium", "Heavy"], preferences.TownFog, v => preferences.TownFog = v);
                Cycle(8, "Dungeon GI", ["Standard", "High (SDFGI)"], preferences.DungeonGi ? 1 : 0, v => preferences.DungeonGi = v == 1);
            }
            if (tab == 1)
            {
                Level(0, "Mouse sensitivity", .25f, 2.5f, .05f, preferences.Look, v => preferences.Look = v);
                Cycle(1, "Vertical mouse look", new[] { "Normal", "Inverted" }, preferences.Invert ? 1 : 0, v => preferences.Invert = v == 1);
                Cycle(2, "Interaction hints", new[] { "Off", "On" }, preferences.InteractionHints ? 1 : 0, v => preferences.InteractionHints = v == 1);
                Cycle(3, "Quick menu HUD", new[] { "Off", "On" }, preferences.ShowQuickMenu ? 1 : 0, v =>
                {
                    preferences.ShowQuickMenu = v == 1;
                    applyHud?.Invoke();
                });
                Cycle(4, "Quick menu scale", new[] { "1.0×", "1.5×" }, preferences.QuickUiScale, v =>
                {
                    preferences.QuickUiScale = v;
                    applyHud?.Invoke();
                });
                Cycle(5, "Vertical look range", ["Free", "Fixed", "±20°"], (int)preferences.View.Pitch, v =>
                {
                    preferences.View = preferences.View with { Pitch = (PitchLimit)v };
                    applyFirstPersonView?.Invoke();
                });
                if (hasMouseModeToggle)
                {
                    int top = RowTop(6);
                    int h = RowStep() - 4;
                    CaptionAt(top, h, "First-person mouse");
                    int ctrlLeft = Math.Max(220, innerW - 386);
                    int btnW = innerW - ctrlLeft;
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
                    mouseBtn = StoneUi.BarButton(body, initialFree ? "Free cursor (click mode)" : "Mouse look (3D)",
                        ctrlLeft, top + 1, btnW, h - 2, () =>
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
                    StoneUi.Body(body, GameText.F($"Hotkey: {toggleKey} in 3D view — switch back to Mouse look anytime."),
                        0, top + h + 5, innerW, 16, 11, StoneUi.Muted, wrap: false, translate: false);
                }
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
                var levels = new[] { CombatDifficulty.Story, CombatDifficulty.Original, CombatDifficulty.Hard };
                static string DifficultySummary(CombatDifficulty d) => d switch
                {
                    CombatDifficulty.Story => "Weak enemies · 0% weapon break & spell fail · 2.0 kg/STR carry limit.",
                    CombatDifficulty.Hard => "Stronger enemies (+25%) · Higher miss, break & classic spell fail · 0.5 kg/STR.",
                    _ => "Base enemies · Low miss & break chance · Half spell fail · 1.0 kg/STR carry."
                };
                var diffSummary = StoneUi.Body(body, DifficultySummary(preferences.Difficulty), 0, 28, innerW, 24, 11, StoneUi.Muted);
                diffSummary.Name = "DifficultySummary";
                CycleAt(0, 26, "Combat difficulty", new[] { "Story", "Normal", "Hard" }, Array.IndexOf(levels, preferences.Difficulty),
                    v =>
                    {
                        preferences.Difficulty = levels[v];
                        preferences.ApplyGameplay();
                        diffSummary.Text = GameText.T(DifficultySummary(levels[v]));
                        for (Node? n = parent; n != null; n = n.GetParent())
                            if (n is Expedition exp) { exp.RefreshParty(); break; }
                    });

                CycleAt(54, 26, "Combat speed", ExplorerPreferences.BattleSpeedLabels,
                    Math.Clamp(preferences.BattleSpeed, 0, ExplorerPreferences.BattleSpeedLabels.Length - 1),
                    v => preferences.BattleSpeed = v);
                StoneUi.Body(body, "Adjusts combat playback and animation speed.", 0, 82, innerW, 14, 11, StoneUi.Muted, wrap: false);

                CycleAt(100, 26, "Auto-battle rounds", new[] { "Off", "5 rounds", "10 rounds", "15 rounds", "Unlimited" }, preferences.AutoBattleRounds,
                    v => preferences.AutoBattleRounds = v);
                StoneUi.Body(body, "Number of consecutive rounds Auto-Battle plays before pausing.", 0, 128, innerW, 14, 11, StoneUi.Muted, wrap: false);

                CycleAt(146, 26, "Autosave", new[] { "Off", "10 min", "20 min", "30 min" }, preferences.AutosaveChoiceIndex,
                    v => preferences.AutosaveMinutes = ExplorerPreferences.AutosaveChoices[v]);
                StoneUi.Body(body, "Automatically saves during safe exploration.", 0, 174, innerW, 14, 11, StoneUi.Muted, wrap: false);

                CycleAt(192, 26, "Shared gold & rations", new[] { "Off", "On" }, preferences.GlobalFunds ? 1 : 0, v =>
                {
                    preferences.GlobalFunds = v == 1;
                    preferences.ApplyGameplay();
                });
                StoneUi.Body(body, "Traders split gold roughly equally across the party and camping shares all carried rations.",
                    0, 220, innerW, 24, 11, StoneUi.Muted);

                CycleAt(246, 26, "Developer tools", new[] { "Off", "On" }, preferences.DevTools ? 1 : 0, v =>
                {
                    preferences.DevTools = v == 1;
                    Callable.From(() => { if (active == 4 && GodotObject.IsInstanceValid(body)) Choose(4, force: true); }).CallDeferred();
                });

                if (openConsole != null && preferences.EffectiveDevTools)
                {
                    int consoleY = Math.Min(308, Math.Max(280, innerH - 34));
                    StoneUi.Body(body, "Developer console", 0, consoleY, Math.Min(250, innerW / 2 - 20), 30, 14, StoneUi.Ivory,
                        wrap: false, valign: VerticalAlignment.Center);
                    StoneUi.BarButton(body, "Console   F11", innerW - 196, consoleY, 196, 30, openConsole,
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
            if (active == 3) preferences.ApplyVolume();
            if (preferences.Save() != Error.Ok) report("Could not save options");
        }

        int RowStep() => active == 0 ? Math.Clamp((bh - 24) / 9, 28, 40)
            : active == 1 ? (hasMouseModeToggle ? Math.Clamp((bh - 42) / 7, 34, 41) : Math.Clamp((bh - 24) / 6, 36, 46))
            : 46;
        int RowTop(int row) => row * RowStep();

        void CaptionAt(int top, int h, string title)
        {
            StoneUi.Body(body, title, 0, top, Math.Min(250, innerW / 2 - 20), h, 14, StoneUi.Ivory, wrap: false, valign: VerticalAlignment.Center);
            StoneUi.Rule(body, 0, top + h + 2, innerW, new Color(StoneUi.Brass.R, StoneUi.Brass.G, StoneUi.Brass.B, 0.20f));
        }

        void Caption(int top, string title) => CaptionAt(top, RowStep() - 4, title);

        void CycleAt(int top, int h, string name, string[] choices, int selected, Action<int> change)
        {
            CaptionAt(top, h, name);
            int ctrlLeft = Math.Max(220, innerW - 386);
            int btnSz = Math.Min(36, h - 2);
            int valW = innerW - ctrlLeft - btnSz * 2 - 12;
            var value = StoneUi.Body(body, choices[selected], ctrlLeft + btnSz + 6, top, valW, h, 14, StoneUi.Amber,
                wrap: false, align: HorizontalAlignment.Center, valign: VerticalAlignment.Center);
            value.Name = name.Replace(" ", "") + "Value";
            void Adjust(int direction)
            {
                selected = (selected + direction + choices.Length) % choices.Length;
                value.Text = GameText.T(choices[selected]);
                change(selected);
                Changed();
            }
            StoneUi.BarButton(body, "‹", ctrlLeft, top + (h - btnSz) / 2, btnSz, btnSz, () => Adjust(-1),
                name: name.Replace(" ", "") + "Previous", fontSize: 16, translate: false);
            StoneUi.BarButton(body, "›", innerW - btnSz, top + (h - btnSz) / 2, btnSz, btnSz, () => Adjust(1),
                name: name.Replace(" ", "") + "Next", fontSize: 16, translate: false);
        }

        void Cycle(int row, string name, string[] choices, int selected, Action<int> change) =>
            CycleAt(RowTop(row), RowStep() - 4, name, choices, selected, change);

        void Level(int row, string name, float low, float high, float increment, float initial, Action<float> change)
        {
            int top = RowTop(row);
            int h = RowStep() - 4;
            Caption(top, name);
            int ctrlLeft = Math.Max(220, innerW - 386);
            int sliderW = innerW - ctrlLeft - 84;
            var slider = Put(body, new HSlider
            {
                MinValue = low, MaxValue = high, Step = increment, Value = initial,
                FocusMode = Control.FocusModeEnum.Click
            }, ctrlLeft, top + (h - 22) / 2, sliderW, 22);
            slider.Name = name.Replace(" ", "") + "Slider";
            slider.AddThemeStyleboxOverride("slider", Box(new Color("#1d1f19"), new Color("#656757")));
            slider.AddThemeStyleboxOverride("grabber_area", Box(new Color("#8f7843"), StoneUi.Amber));
            var value = StoneUi.Body(body, $"{initial:P0}", innerW - 76, top, 76, h, 14, StoneUi.Amber,
                wrap: false, translate: false, align: HorizontalAlignment.Right, valign: VerticalAlignment.Center);
            slider.ValueChanged += amount => { value.Text = $"{amount:P0}"; change((float)amount); Changed(); };
        }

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
