using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static Interface;

public partial class Expedition
{
    readonly List<string> _consoleHistory = new();
    Action? _refreshConsole;
    const string ConsoleHelp =
        "maps [name]     items [name]     where     clear\n" +
        "teleport <map> [x y [direction]]     noclip [0/1]     fly [0/1]\n" +
        "give <item, gold or food> [amount]     gold <n>     food <n>     carryweight <extra kg>\n" +
        "notired [0/1]     noencounters [0/1]     godmode [0/1]     win\n" +
        "heal     cure     revive     xp <n>     level [n]     netsrak\n" +
        "light [0–3]     clairvoyance [0–3]     time <0–23>     explore     unlock     berserk";
    static readonly string[] CurableAilments =
    [
        "Irritated", "Crazy", "Sleep", "Panic", "Blind", "Drugged",
        "Exhausted", "Fleeing", "Lamed", "Poisoned", "Petrified", "Diseased", "Aging"
    ];

    int ConsoleLightLevel() => Math.Clamp(Journal.BuffLevel(0), 0, 3);
    int ConsoleClairvoyanceLevel() => Math.Clamp((Journal.BuffLevel(4) + 19) / 20, 0, 3);

    private void OpenConsole()
    {
        if (CombatActive) _inPartyMenu = false;
        string heading = CombatActive ? "Battle console" : "Exploration console";
        var (stage, w, h, _) = BeginStoneOverlay(
            "console",
            heading,
            Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
            activeRailId: CombatActive ? (_fighter?.Id ?? SelectedMemberId) : SelectedMemberId,
            onResize: OpenConsole);

        const int pad = 10;
        int pw = w - pad * 2, ph = h - pad * 2;
        var panel = StoneUi.Panel(stage, pad, pad, pw, ph, inset: false, brass: true);
        StoneUi.Heading(panel, heading, 20, 12, pw - 40, 26, 14, StoneUi.Amber);
        StoneUi.Rule(panel, 20, 42, pw - 40);

        int inputY = ph - 104;
        int bodyY = 50;
        int innerW = pw - 40;
        int colGap = 14;
        int leftW = Math.Clamp((int)(innerW * 0.50f), 360, 560);
        int rightX = 20 + leftW + colGap;
        int rightW = Math.Max(220, innerW - leftW - colGap);
        int wellY = bodyY + 26;
        int wellH = Math.Max(140, inputY - wellY - 12);

        StoneUi.Heading(panel, "Commands", 20, bodyY, 102, 22, 14, StoneUi.Amber);
        StoneUi.Body(panel, "Click to toggle, run, or pre-fill", 124, bodyY + 2, Math.Max(120, leftW - 104), 20, 11, StoneUi.Muted,
            wrap: false, align: HorizontalAlignment.Right, valign: VerticalAlignment.Center);
        StoneUi.Heading(panel, "Output", rightX, bodyY, rightW, 22, 14, StoneUi.Amber);

        var cmdWell = StoneUi.Well(panel, 20, wellY, leftW, wellH);
        var cmdScroll = Put(cmdWell, new ScrollContainer
        {
            Name = "ConsoleCommandsScroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto
        }, 8, 8, leftW - 16, wellH - 16);
        StoneUi.StyleScrollBar(cmdScroll);

        var cmdMargin = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        cmdMargin.AddThemeConstantOverride("margin_left", 2);
        cmdMargin.AddThemeConstantOverride("margin_right", 14);
        cmdMargin.AddThemeConstantOverride("margin_top", 2);
        cmdMargin.AddThemeConstantOverride("margin_bottom", 6);
        cmdScroll.AddChild(cmdMargin);

        var cmdList = new VBoxContainer
        {
            Name = "ConsoleCommandsList",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        cmdList.AddThemeConstantOverride("separation", 4);
        cmdMargin.AddChild(cmdList);

        var logWell = StoneUi.Well(panel, rightX, wellY, rightW, wellH);
        var log = Put(logWell, new RichTextLabel
        {
            Name = "ConsoleOutput",
            ScrollFollowing = true,
            SelectionEnabled = true
        }, 12, 10, rightW - 24, wellH - 20);
        log.AddThemeFontSizeOverride("normal_font_size", 14);
        log.AddThemeColorOverride("default_color", StoneUi.Ivory);
        log.AddThemeStyleboxOverride("normal", StoneUi.EmptyStyle);
        var vbar = log.GetVScrollBar();
        if (vbar != null)
        {
            vbar.CustomMinimumSize = new Vector2(14, 0);
            vbar.MouseDefaultCursorShape = CursorShape.PointingHand;
            vbar.AddThemeStyleboxOverride("scroll", Box(new Color("#1d1f19"), new Color("#565848")));
            vbar.AddThemeStyleboxOverride("grabber", Box(StoneUi.Brass, StoneUi.Amber));
            vbar.AddThemeStyleboxOverride("grabber_highlight", Box(StoneUi.Amber, StoneUi.Ivory));
            vbar.AddThemeStyleboxOverride("grabber_pressed", Box(StoneUi.Amber, StoneUi.Ivory));
        }

        var entry = Put(panel, new LineEdit
        {
            Name = "ConsoleInput",
            PlaceholderText = GameText.T("Enter command…"),
            MaxLength = 160,
            KeepEditingOnTextSubmit = true
        }, 20, inputY, pw - 180, 38);
        StoneUi.StyleLineEdit(entry, 14);

        var badgeOffStyle = MakeBadgeStyle(new Color("#24261f"), new Color("#4d4f41"));
        var badgeOnStyle = MakeBadgeStyle(new Color("#253a20"), StoneUi.Good);
        var badgeAmberStyle = MakeBadgeStyle(new Color("#3f3820"), StoneUi.Amber);
        var stateUpdaters = new List<Action>();

        void RefreshOutput()
        {
            bool empty = _consoleHistory.Count == 0;
            log.AddThemeColorOverride("default_color", empty ? StoneUi.Muted : StoneUi.Ivory);
            log.Text = empty ? GameText.T("Select a command on the left or type below.") : string.Join("\n\n", _consoleHistory);
        }

        void RefreshState()
        {
            foreach (var update in stateUpdaters) update();
        }

        void Submit(string command)
        {
            if (string.IsNullOrWhiteSpace(command)) return;
            string result = GameText.T(ExecuteCommand(command));
            if (command.Trim().Equals("clear", StringComparison.OrdinalIgnoreCase)) _consoleHistory.Clear();
            else _consoleHistory.Add("› " + command.Trim() + "\n" + result);
            if (_consoleHistory.Count > 64) _consoleHistory.RemoveAt(0);
            if (Page != "console") { Notify(result); return; }
            RefreshOutput();
            RefreshState();
            entry.Clear();
            entry.GrabFocus();
        }

        void Prefill(string command)
        {
            entry.Text = command + " ";
            entry.CaretColumn = entry.Text.Length;
            entry.GrabFocus();
        }

        void AddSectionHeader(string title, bool first = false)
        {
            if (!first)
                cmdList.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6), MouseFilter = Control.MouseFilterEnum.Ignore });
            var hdr = new Label
            {
                Text = GameText.T(title),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            hdr.AddThemeFontSizeOverride("font_size", 12);
            hdr.AddThemeColorOverride("font_color", StoneUi.Amber);
            cmdList.AddChild(hdr);
            cmdList.AddChild(new ColorRect
            {
                CustomMinimumSize = new Vector2(0, 1),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                Color = new Color(StoneUi.Brass.R, StoneUi.Brass.G, StoneUi.Brass.B, 0.34f),
                MouseFilter = Control.MouseFilterEnum.Ignore
            });
        }

        void AddToggleRow(string key, string desc, Func<bool> isActive, Func<string> badgeText, Action onPress)
        {
            var btn = new Button
            {
                Name = $"ConsoleCmd_{key}",
                CustomMinimumSize = new Vector2(0, 30),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = CursorShape.PointingHand
            };
            btn.SetMeta("command_key", key);
            btn.AddThemeStyleboxOverride("focus", StoneUi.EmptyStyle);
            btn.Pressed += onPress;
            cmdList.AddChild(btn);

            var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            row.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            row.OffsetLeft = 2; row.OffsetTop = 2; row.OffsetRight = -8; row.OffsetBottom = -2;
            row.AddThemeConstantOverride("separation", 8);
            btn.AddChild(row);

            var stripe = new ColorRect
            {
                CustomMinimumSize = new Vector2(4, 0),
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            row.AddChild(stripe);

            var cmdLabel = new Label
            {
                Text = key,
                CustomMinimumSize = new Vector2(112, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ClipText = true,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            cmdLabel.AddThemeFontSizeOverride("font_size", 13);
            row.AddChild(cmdLabel);

            var descLabel = new Label
            {
                Text = GameText.T(desc),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center,
                ClipText = true,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            descLabel.AddThemeFontSizeOverride("font_size", 12);
            row.AddChild(descLabel);

            var badgePanel = new PanelContainer
            {
                CustomMinimumSize = new Vector2(54, 20),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            row.AddChild(badgePanel);

            var badgeLabel = new Label
            {
                Name = $"ConsoleBadge_{key}",
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            badgeLabel.AddThemeFontSizeOverride("font_size", 11);
            badgePanel.AddChild(badgeLabel);

            stateUpdaters.Add(() =>
            {
                bool on = isActive();
                btn.AddThemeStyleboxOverride("normal", StoneUi.MakeBarStyle(
                    on ? new Color("#3a442f") : new Color("#33362c"),
                    on ? new Color("#88bd6f") : new Color("#595b4c"), false, 0, 0));
                btn.AddThemeStyleboxOverride("hover", StoneUi.MakeBarStyle(
                    on ? new Color("#475438") : StoneUi.HoverBg, StoneUi.Amber, false, 0, 0));
                btn.AddThemeStyleboxOverride("pressed", StoneUi.MakeBarStyle(StoneUi.PressedBg, StoneUi.Amber, true, 0, 0));
                stripe.Color = on ? StoneUi.Good : new Color("#4d4f41");
                cmdLabel.AddThemeColorOverride("font_color", on ? StoneUi.Amber : StoneUi.Ivory);
                descLabel.AddThemeColorOverride("font_color", on ? StoneUi.Ivory : StoneUi.Muted);
                badgePanel.AddThemeStyleboxOverride("panel", on ? badgeOnStyle : badgeOffStyle);
                badgeLabel.Text = badgeText();
                badgeLabel.AddThemeColorOverride("font_color", on ? StoneUi.Good : StoneUi.Muted);
            });
        }

        // Section 1: Toggles
        AddSectionHeader("Toggles", first: true);
        AddToggleRow("godmode", "Invulnerable", () => BattleGodMode,
            () => GameText.T(BattleGodMode ? "On" : "Off"), () => Submit("godmode"));
        AddToggleRow("notired", "No fatigue", () => NoTired,
            () => GameText.T(NoTired ? "On" : "Off"), () => Submit("notired"));
        AddToggleRow("noencounters", "No patrols", () => NoEncounters,
            () => GameText.T(NoEncounters ? "On" : "Off"), () => Submit("noencounters"));
        AddToggleRow("noclip", "Walk through walls", () => _noClip,
            () => GameText.T(_noClip ? "On" : "Off"), () => Submit("noclip"));
        AddToggleRow("fly", "World flight", () => _world?.Flying == true,
            () => GameText.T(_world?.Flying == true ? "On" : "Off"), () => Submit("fly"));
        AddToggleRow("light", "Dungeon light", () => ConsoleLightLevel() > 0,
            () => ConsoleLightLevel() is int lv && lv > 0 ? $"Lv {lv}" : GameText.T("Off"),
            () => Submit($"light {(ConsoleLightLevel() + 1) % 4}"));
        AddToggleRow("clairvoyance", "Reveal map & traps", () => ConsoleClairvoyanceLevel() > 0,
            () => ConsoleClairvoyanceLevel() is int lv && lv > 0 ? $"Lv {lv}" : GameText.T("Off"),
            () => Submit($"clairvoyance {(ConsoleClairvoyanceLevel() + 1) % 4}"));

        // Section 2: Instant actions
        AddSectionHeader("Instant actions");
        var actionGrid = new GridContainer
        {
            Columns = 3,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        actionGrid.AddThemeConstantOverride("h_separation", 6);
        actionGrid.AddThemeConstantOverride("v_separation", 5);
        cmdList.AddChild(actionGrid);

        (string Cmd, bool CombatOnly, bool ExploreOnly)[] instantActions =
        [
            ("heal", false, true),
            ("cure", false, true),
            ("revive", false, true),
            ("explore", false, true),
            ("unlock", false, true),
            ("berserk", false, true),
            ("netsrak", false, true),
            ("level", false, true),
            ("win", true, false),
            ("where", false, false),
            ("maps", false, false),
            ("items", false, false),
            ("clear", false, false)
        ];

        foreach (var (cmd, combatOnly, exploreOnly) in instantActions)
        {
            var btn = new Button
            {
                Name = $"ConsoleCmd_{cmd}",
                Text = cmd,
                CustomMinimumSize = new Vector2(0, 28),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                FocusMode = Control.FocusModeEnum.None,
                ClipText = true
            };
            btn.SetMeta("command_key", cmd);
            btn.AddThemeFontSizeOverride("font_size", 13);
            btn.AddThemeColorOverride("font_hover_color", StoneUi.Amber);
            btn.AddThemeColorOverride("font_pressed_color", StoneUi.Amber);
            btn.AddThemeColorOverride("font_disabled_color", new Color("#747566"));
            btn.AddThemeStyleboxOverride("hover", StoneUi.MakeBarStyle(StoneUi.HoverBg, StoneUi.Amber, false, 6, 6));
            btn.AddThemeStyleboxOverride("pressed", StoneUi.MakeBarStyle(StoneUi.PressedBg, StoneUi.Amber, true, 6, 6));
            btn.AddThemeStyleboxOverride("disabled", StoneUi.MakeBarStyle(StoneUi.DisabledBg, new Color("#484a3d"), false, 6, 6));
            btn.AddThemeStyleboxOverride("focus", StoneUi.EmptyStyle);
            string commandName = cmd;
            btn.Pressed += () => Submit(commandName);
            actionGrid.AddChild(btn);

            stateUpdaters.Add(() =>
            {
                bool enabled = combatOnly
                    ? ActiveBattle?.Outcome == CombatOutcome.Ongoing
                    : !exploreOnly || !CombatActive;
                bool accent = combatOnly && enabled;
                btn.Disabled = !enabled;
                btn.MouseDefaultCursorShape = enabled ? CursorShape.PointingHand : CursorShape.Arrow;
                btn.AddThemeColorOverride("font_color", accent ? StoneUi.Amber : StoneUi.Ivory);
                btn.AddThemeStyleboxOverride("normal", StoneUi.MakeBarStyle(
                    accent ? new Color("#4a4835") : StoneUi.TileBg,
                    accent ? StoneUi.Brass : StoneUi.BevelMid, false, 6, 6));
            });
        }

        // Section 3: Commands with input
        AddSectionHeader("Commands with input");
        (string Cmd, string Syntax, bool ExploreOnly, bool CarryBadge)[] inputCommands =
        [
            ("teleport", "teleport <map> [x y]", true, false),
            ("give", "give <item> [n]", false, false),
            ("gold", "gold <n>", false, false),
            ("food", "food <n>", false, false),
            ("xp", "xp <n>", true, false),
            ("time", "time <0-23>", true, false),
            ("carryweight", "carryweight <kg>", false, true)
        ];

        foreach (var (cmd, syntax, exploreOnly, carryBadge) in inputCommands)
        {
            var btn = new Button
            {
                Name = $"ConsoleCmd_{cmd}",
                CustomMinimumSize = new Vector2(0, 30),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                FocusMode = Control.FocusModeEnum.None
            };
            btn.SetMeta("command_key", cmd);
            btn.AddThemeStyleboxOverride("focus", StoneUi.EmptyStyle);
            string commandName = cmd;
            btn.Pressed += () => Prefill(commandName);
            cmdList.AddChild(btn);

            var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            row.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            row.OffsetLeft = 2; row.OffsetTop = 2; row.OffsetRight = -8; row.OffsetBottom = -2;
            row.AddThemeConstantOverride("separation", 8);
            btn.AddChild(row);

            var stripe = new ColorRect
            {
                CustomMinimumSize = new Vector2(4, 0),
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            row.AddChild(stripe);

            var syntaxLabel = new Label
            {
                Text = syntax,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center,
                ClipText = true,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            syntaxLabel.AddThemeFontSizeOverride("font_size", 13);
            row.AddChild(syntaxLabel);

            PanelContainer? badgePanel = null;
            Label? badgeLabel = null;
            if (carryBadge)
            {
                badgePanel = new PanelContainer
                {
                    CustomMinimumSize = new Vector2(54, 20),
                    SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                row.AddChild(badgePanel);

                badgeLabel = new Label
                {
                    Name = $"ConsoleBadge_{cmd}",
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                badgeLabel.AddThemeFontSizeOverride("font_size", 11);
                badgePanel.AddChild(badgeLabel);
            }
            else
            {
                var arrow = new Label
                {
                    Text = "›",
                    CustomMinimumSize = new Vector2(14, 0),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                arrow.AddThemeFontSizeOverride("font_size", 14);
                arrow.AddThemeColorOverride("font_color", StoneUi.Brass);
                row.AddChild(arrow);
            }

            stateUpdaters.Add(() =>
            {
                bool enabled = !exploreOnly || !CombatActive;
                bool activeCarry = carryBadge && InventoryState.ExtraCarryKg > 0;
                btn.Disabled = !enabled;
                btn.MouseDefaultCursorShape = enabled ? CursorShape.PointingHand : CursorShape.Arrow;
                btn.AddThemeStyleboxOverride("normal", StoneUi.MakeBarStyle(
                    activeCarry ? new Color("#47412b") : new Color("#33362c"),
                    activeCarry ? StoneUi.Amber : new Color("#595b4c"), false, 0, 0));
                btn.AddThemeStyleboxOverride("hover", StoneUi.MakeBarStyle(
                    activeCarry ? new Color("#544d32") : StoneUi.HoverBg, StoneUi.Amber, false, 0, 0));
                btn.AddThemeStyleboxOverride("pressed", StoneUi.MakeBarStyle(StoneUi.PressedBg, StoneUi.Amber, true, 0, 0));
                btn.AddThemeStyleboxOverride("disabled", StoneUi.MakeBarStyle(StoneUi.DisabledBg, new Color("#484a3d"), false, 0, 0));
                stripe.Color = !enabled ? new Color("#3e4035") : activeCarry ? StoneUi.Amber : StoneUi.Brass;
                syntaxLabel.AddThemeColorOverride("font_color",
                    !enabled ? new Color("#747566") : activeCarry ? StoneUi.Amber : StoneUi.Ivory);
                if (badgePanel != null && badgeLabel != null)
                {
                    badgePanel.AddThemeStyleboxOverride("panel", activeCarry ? badgeAmberStyle : badgeOffStyle);
                    badgeLabel.Text = activeCarry ? $"+{InventoryState.ExtraCarryKg} kg" : GameText.T("Off");
                    badgeLabel.AddThemeColorOverride("font_color", activeCarry ? StoneUi.Amber : StoneUi.Muted);
                }
            });
        }

        _refreshConsole = () =>
        {
            if (Page != "console" || !GodotObject.IsInstanceValid(panel)) { _refreshConsole = null; return; }
            RefreshState();
        };
        RefreshOutput();
        RefreshState();

        entry.TextSubmitted += Submit;
        StoneUi.BarButton(panel, "Run", pw - 150, inputY, 130, 38, () => Submit(entry.Text), name: "ConsoleRun", accent: true);
        StoneUi.Body(panel, "Map coordinates start at 1.", 20, ph - 54, pw - 210, 34, 13, StoneUi.Muted,
            wrap: false, valign: VerticalAlignment.Center);
        StoneUi.BarButton(panel, "Return   Esc", pw - 186, ph - 58, 166, 38, ReturnFromMenuPage, name: "ConsoleReturn");
        entry.GrabFocus();

        static StyleBoxFlat MakeBadgeStyle(Color bg, Color border)
        {
            var sb = new StyleBoxFlat
            {
                BgColor = bg,
                BorderColor = border,
                ContentMarginLeft = 6,
                ContentMarginRight = 6,
                ContentMarginTop = 1,
                ContentMarginBottom = 1
            };
            sb.SetBorderWidthAll(1);
            sb.SetCornerRadiusAll(3);
            return sb;
        }
    }

    internal string ExecuteCommand(string command)
    {
        string result = ExecuteCommandCore(command);
        if (Page == "console") _refreshConsole?.Invoke();
        return result;
    }

    private string ExecuteCommandCore(string command)
    {
        string[] args = command.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if (args.Length==0) return "";
        string rest = string.Join(" ",args.Skip(1));
        if (CombatActive && args[0].Equals("teleport",StringComparison.OrdinalIgnoreCase))
            return "Load a journey or finish the encounter before travelling.";
        switch (args[0].ToLowerInvariant())
        {
            case "help": return ConsoleHelp;
            case "win":
                if (ActiveBattle?.Outcome!=CombatOutcome.Ongoing || args.Length!=1) return "Use win during an ongoing battle.";
                WinCombat();
                return "Battle won.";
            case "godmode":
                if (args.Length>2 || args.Length==2 && args[1] is not ("0" or "1")) return "Use godmode [0/1].";
                BattleGodMode=args.Length==1 ? !BattleGodMode : args[1]=="1";
                return BattleGodMode ? "Combat and swimming godmode enabled." : "Combat and swimming godmode disabled.";
            case "notired":
                if (args.Length>2 || args.Length==2 && args[1] is not ("0" or "1")) return "Use notired [0/1].";
                NoTired = args.Length==1 ? !NoTired : args[1]=="1";
                if (NoTired)
                {
                    ResetFatigueToFresh();
                    foreach (int m in Journal.Party.Members) Journal.Vitals.Heal(m, "Exhausted");
                    RefreshParty();
                }
                return NoTired ? "Fatigue disabled. The party is rested." : "Fatigue enabled.";
            case "noencounters":
                if (args.Length>2 || args.Length==2 && args[1] is not ("0" or "1")) return "Use noencounters [0/1].";
                NoEncounters = args.Length==1 ? !NoEncounters : args[1]=="1";
                return NoEncounters ? "Random encounters disabled." : "Random encounters enabled.";
            case "heal":
                if (args.Length!=1) return "Use heal.";
                if (CombatActive) return "Finish the encounter before using this command.";
                foreach (int m in Journal.Party.Members) Journal.Vitals.Rest(m, 100);
                ResetFatigueToFresh();
                RefreshParty();
                return "Party HP and SP restored.";
            case "cure":
            case "cleanse":
                if (args.Length!=1) return "Use cure.";
                if (CombatActive) return "Finish the encounter before using this command.";
                foreach (int m in Journal.Party.Members)
                    foreach (string ailment in CurableAilments) Journal.Vitals.Heal(m, ailment);
                ResetFatigueToFresh();
                RefreshParty();
                return "All ailments cured.";
            case "revive":
            {
                if (args.Length!=1) return "Use revive.";
                if (CombatActive) return "Finish the encounter before using this command.";
                const CombatCondition deadMask = CombatCondition.DeadCorpse | CombatCondition.DeadAshes | CombatCondition.DeadDust;
                int revived = 0;
                foreach (int m in Journal.Party.Members)
                {
                    var cur = Journal.Vitals.Current(m);
                    if (cur.Hp==0 || (cur.Conditions & deadMask)!=0)
                    {
                        Journal.Vitals.SetRemains(m, CombatCondition.None, true);
                        revived++;
                    }
                }
                if (revived==0) return "No fallen companions to revive.";
                RefreshParty();
                return "All fallen companions revived.";
            }
            case "gold":
            case "food":
            {
                bool isGold = args[0].Equals("gold", StringComparison.OrdinalIgnoreCase);
                if (args.Length!=2 || !int.TryParse(args[1], out int qty) || qty is <1 or >65535)
                    return isGold ? "Use gold <1–65535>." : "Use food <1–65535>.";
                var inv = Journal.Inventory;
                bool ok = isGold ? inv.TryGiveGold(qty) : inv.TryGiveFood(qty);
                if (!ok) return isGold ? "Gold limit reached." : "Food limit reached.";
                RefreshParty();
                return isGold
                    ? GameText.F($"{Journal.Party.Describe(1).Title} now carries {inv.Gold} gold.")
                    : GameText.F($"{Journal.Party.Describe(1).Title} now carries {inv.Food} rations.");
            }
            case "xp":
            {
                if (args.Length!=2 || !int.TryParse(args[1], out int xp) || xp is <1 or >1000000)
                    return "Use xp <1–1000000>.";
                if (CombatActive) return "Finish the encounter before using this command.";
                foreach (int m in Journal.Party.Members)
                    if (Journal.Vitals.Current(m).Hp>0)
                        Journal.Vitals.Reward(m, "Experience", "Increase", 0, xp, false);
                RefreshParty();
                return GameText.F($"Awarded {xp} XP to the party.");
            }
            case "level":
            {
                int levels = 1;
                if (args.Length>2 || args.Length==2 && (!int.TryParse(args[1], out levels) || levels is <1 or >50))
                    return "Use level [1–50].";
                if (CombatActive) return "Finish the encounter before using this command.";
                foreach (int m in Journal.Party.Members)
                    if (Journal.Vitals.Current(m).Hp>0)
                        Journal.Vitals.Reward(m, "Level", "Increase", 0, levels, false);
                RefreshParty();
                return GameText.F($"Party gained {levels} {(levels==1 ? GameText.T("level") : GameText.T("levels"))}.");
            }
            case "light":
            {
                int lv = 3;
                if (args.Length>2 || args.Length==2 && (!int.TryParse(args[1], out lv) || lv is <0 or >3))
                    return "Use light [0–3].";
                if (lv > 0 && Journal.BuffLevel(0) > lv) Journal.ChangeBuffs(0, false, 0, 0);
                Journal.ChangeBuffs(0, lv>0, lv, 180);
                UpdateWorldLight();
                return lv==0 ? "Light buff cleared." : GameText.F($"Light level {lv} enabled.");
            }
            case "clairvoyance":
            {
                int lv = 3;
                if (args.Length>2 || args.Length==2 && (!int.TryParse(args[1], out lv) || lv is <0 or >3))
                    return "Use clairvoyance [0–3].";
                if (lv > 0 && Journal.BuffLevel(4) > lv*20) Journal.ChangeBuffs(4, false, 0, 0);
                Journal.ChangeBuffs(4, lv>0, lv*20, 180);
                return lv==0 ? "Clairvoyance cleared." : GameText.F($"Clairvoyance level {lv} enabled.");
            }
            case "time":
            {
                if (args.Length!=2 || !int.TryParse(args[1], out int hour) || hour is <0 or >23)
                    return "Use time <0–23>.";
                if (CombatActive) return "Finish the encounter before using this command.";
                int deltaSlots = (hour*12 - Journal.Party.TimeSlot + 288) % 288;
                Journal.Party.Elapsed += deltaSlots * 8;
                if (NoTired) ResetFatigueToFresh();
                UpdateWorldLight();
                return GameText.F($"Time set to {hour:00}:00.");
            }
            case "explore":
            case "reveal":
            {
                if (args.Length!=1) return "Use explore.";
                if (CombatActive) return "Finish the encounter before using this command.";
                if (WorldAtlas.Find(MapId) is not { Is3D: true }) return "Automap reveal is only available on 3D maps.";
                var map = WorldAtlas.Map(MapId);
                int total = map.Width * map.Height;
                var marks = Journal.Automap.Capture();
                var bits = new byte[(total + 7) / 8];
                for (int idx = 0; idx < total; idx++) bits[idx / 8] |= (byte)(1 << (idx % 8));
                marks[MapId] = bits;
                Journal.Automap.Restore(marks);
                return GameText.F($"Revealed automap for {LocationName}.");
            }
            case "unlock":
            {
                if (args.Length!=1) return "Use unlock.";
                if (CombatActive) return "Finish the encounter before using this command.";
                var map = WorldAtlas.Map(MapId);
                int opened = 0;
                foreach (var ev in map.Events)
                {
                    if (ev.Type=="Door" && Journal.Locks.Locked(ev))
                    {
                        Journal.Locks.Unlock(ev);
                        opened++;
                    }
                }
                if (opened==0) return "No locked doors on this map.";
                RefreshStoryMaps();
                return GameText.F($"Unlocked {opened} {(opened==1 ? GameText.T("door") : GameText.T("doors"))}.");
            }
            case "berserk":
            {
                if (args.Length!=1) return "Use berserk.";
                if (CombatActive) return "Finish the encounter before using this command.";
                var map = WorldAtlas.Map(MapId);
                int cleared = 0;
                foreach (var ch in map.Characters)
                {
                    if (ch.Type!="Monster") continue;
                    int slot = ch.Slot - 1;
                    if (!Journal.Events.CharacterHidden(MapId, slot, ch.Hidden))
                    {
                        Journal.Events.SetCharacterBit((MapId - 1) * 32 + slot, true);
                        cleared++;
                    }
                }
                if (cleared==0) return "No active monsters on this map.";
                VisitEncounters();
                return GameText.F($"Cleared {cleared} {(cleared==1 ? GameText.T("monster") : GameText.T("monsters"))} on this map.");
            }
            case "netsrak":
            {
                if (args.Length!=1) return "Use netsrak.";
                if (CombatActive) return "Finish the encounter before using this command.";
                const CombatCondition deadMask = CombatCondition.DeadCorpse | CombatCondition.DeadAshes | CombatCondition.DeadDust;
                foreach (int m in Journal.Party.Members)
                {
                    var cur = Journal.Vitals.Current(m);
                    if (cur.Hp==0 || (cur.Conditions & deadMask)!=0)
                        Journal.Vitals.SetRemains(m, CombatCondition.None, true);
                    foreach (string ailment in CurableAilments) Journal.Vitals.Heal(m, ailment);
                    Journal.Vitals.Rest(m, 100);
                    for (int a = 0; a < 8; a++) Journal.Vitals.Reward(m, "Attribute", "Fill", a, 0, false);
                    for (int s = 0; s < 10; s++) Journal.Vitals.Reward(m, "Skill", "Fill", s, 0, false);
                    for (int b = 0; b < 8; b++)
                    {
                        Journal.Vitals.Reward(m, "Languages", "Add", b, 1, false);
                        Journal.Party.LearnLanguage(b);
                    }
                    for (int sp = 1; sp <= 30; sp++) Journal.Vitals.Reward(m, "Spells", "Add", sp, 1, false);
                }
                ResetFatigueToFresh();
                RefreshParty();
                return "Party stats, spells, and languages maxed.";
            }
            case "clear": return "";
            case "where":
                var cell = (Vector2I)CurrentFeet.Floor() + Vector2I.One;
                return GameText.F($"Map {MapId} · {LocationName} · {cell.X}, {cell.Y}");
            case "maps":
                return Results(WorldAtlas.Maps.Where(p=>Match(p.Id,p.Name,rest)).Select(p=>$"{p.Id}   {p.Name}"));
            case "items":
                return Results(Items.All.Where(i=>Match(i.Id,i.Name,rest)).Select(i=>$"{i.Id}   {i.Title}"));
            case "teleport": return TeleportCommand(args);
            case "fly":
                if (args.Length>2 || args.Length==2 && args[1] is not ("0" or "1")) return "Use fly [0/1].";
                var explorer=LoadWorld();
                bool flight=args.Length==2 ? args[1]=="1" : !explorer.Flying;
                if (!flight && InWorld && WorldAtlas.Find(MapId)?.Surface==true)
                {
                    var m=Journal.Events.Apply(WorldAtlas.Map(MapId));
                    var foot=(Vector2I)explorer.Feet.Floor();
                    if (!m.Contains(foot) || m.Walk[m.Index(foot)]==0) return "Fly to walkable ground before landing.";
                }
                explorer.Flying=flight;
                return flight ? "Flight enabled on the world maps." : "Travelling on foot.";
            case "noclip":
                if (args.Length>2 || args.Length==2 && args[1] is not ("0" or "1")) return "Use noclip [0/1].";
                _noClip = args.Length==2 ? args[1]=="1" : !_noClip;
                Cellar.NoClip = _noClip;
                if (Town!=null) Town.NoClip = _noClip;
                if (_world!=null) _world.NoClip = _noClip;
                return GameText.F($"3D wall collision {(_noClip ? "off" : "on")}.");
            case "carryweight":
                if (args.Length==1) return GameText.F($"Extra carry capacity: {InventoryState.ExtraCarryKg} kg.");
                if (args.Length!=2 || !int.TryParse(args[1],out var kg) || kg is <0 or >10000) return "Use carryweight <0–10000 kg>.";
                InventoryState.ExtraCarryKg=kg;
                return GameText.F($"Extra carry capacity: {kg} kg.");
            case "give":
                if (args.Length<2) return "Use give <item, gold or food> [amount].";
                int amount=1;
                int end=args.Length;
                if (args.Length>2 && int.TryParse(args[^1],out var count)) { amount=count; end--; }
                if (amount<=0 || amount>65535) return "Amount must be between 1 and 65535.";
                string what=string.Join(" ",args,1,end-1);
                var inventory = Journal.Inventory;
                if (what.Equals("gold",StringComparison.OrdinalIgnoreCase))
                {
                    if (!inventory.TryGiveGold(amount)) return "Gold limit reached.";
                    RefreshParty();
                    return GameText.F($"{Journal.Party.Describe(1).Title} now carries {inventory.Gold} gold.");
                }
                if (what.Equals("food",StringComparison.OrdinalIgnoreCase))
                {
                    if (!inventory.TryGiveFood(amount)) return "Food limit reached.";
                    RefreshParty();
                    return GameText.F($"{Journal.Party.Describe(1).Title} now carries {inventory.Food} rations.");
                }
                int id;
                if (!int.TryParse(what,out id))
                {
                    var choices=Items.All.Where(i=>i.Name.Contains(what,StringComparison.OrdinalIgnoreCase)).ToArray();
                    var exact=choices.FirstOrDefault(i=>i.Name.Equals(what,StringComparison.OrdinalIgnoreCase));
                    if (exact==null && choices.Length!=1) return Results(choices.Select(i=>$"{i.Id}   {i.Title}"));
                    id=(exact ?? choices[0]).Id;
                }
                if (!Items.Exists(id)) return "Unknown item.";
                inventory.TryGiveItem(id,amount,out var message);
                RefreshParty();
                return message;
            default: return "Unknown command. Type help for commands.";
        }

        static bool Match(int id,string name,string search) => name.Contains(search,StringComparison.OrdinalIgnoreCase) || id.ToString()==search;
        static string Results(IEnumerable<string> lines)
        {
            var result=string.Join("\n",lines);
            return result.Length==0 ? "No matches." : result;
        }
    }

    private string TeleportCommand(string[] args)
    {
        if (args.Length is not (2 or 4 or 5)) return "Use teleport <map id or world> [x y [direction]].";
        Vector2I? cell=null;
        if (args.Length>=4)
        {
            if (!int.TryParse(args[2],out int x) || !int.TryParse(args[3],out int y) || x<1 || y<1)
                return "Coordinates must be positive whole numbers.";
            cell=new(x-1,y-1);
        }
        if (!int.TryParse(args[1],out int map))
        {
            var (offset,size)=args[1].ToLowerInvariant() switch { "lyramion"=>(1,16),"forestmoon"=>(300,6),"morag"=>(513,4),_=>(0,0) };
            if (size==0 || cell==null) return "Unknown map. Use maps <name> or supply world coordinates.";
            var p=cell.Value;
            map=offset+p.X/50%size+(p.Y/50%size)*size;
            cell=new Vector2I(p.X%50,p.Y%50);
        }
        int facing = args.Length==5 ? args[4].ToLowerInvariant() switch {
            "up" or "north" or "0"=>0,"right" or "east" or "1"=>1,"down" or "south" or "2"=>2,"left" or "west" or "3"=>3,_=>-2
        } : -1;
        if (facing == -2) return "Use up, right, down or left.";
        return GoTo(map,cell,facing) ? GameText.F($"Arrived at {LocationName}.") : "Map or landing unavailable.";
    }
}

