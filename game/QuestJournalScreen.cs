using System;
using System.Linq;
using Godot;

public partial class Expedition
{
    string _journalGroup = "Grandfather";

    void ShowCampaignJournal()
    {
        var book = Journal.Campaign;
        book.Refresh();
        var groups = CampaignJournal.Stages.GroupBy(s => s.Group).Where(g => book.Group(g) != JournalStatus.Inactive)
            .OrderBy(g => book.Group(g) == JournalStatus.Completed).ToArray();
        var selected = groups.FirstOrDefault(g => g.Key == _journalGroup) ?? groups.First();
        _journalGroup = selected.Key;

        var (stage, w, h, hover) = BeginStoneOverlay(
            "journal",
            "Quest journal",
            Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
            onRailPick: id => SelectMember(id),
            activeRailId: SelectedMemberId,
            showFundsInTopBar: false,
            onResize: ShowCampaignJournal);

        const int pad = 10, gap = 8;
        int leftW = Math.Clamp((int)(w * 0.30f), 256, 300);
        int rightX = pad + leftW + gap;
        int rightW = w - rightX - pad;
        int panelH = h - pad * 2;

        // Left Dusk Stone Panel: Quest Chapters
        var leftPanel = StoneUi.Panel(stage, pad, pad, leftW, panelH, inset: false, brass: true);
        StoneUi.Heading(leftPanel, "Quests", 16, 14, leftW - 32, 22, 14, StoneUi.Amber);
        StoneUi.Rule(leftPanel, 16, 42, leftW - 32);

        var chapWell = StoneUi.Well(leftPanel, 14, 52, leftW - 28, panelH - 118);
        var chapters = Interface.Put(chapWell, new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled },
            8, 8, leftW - 44, panelH - 134);
        StoneUi.StyleScrollBar(chapters);
        var choices = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        choices.AddThemeConstantOverride("separation", 5);
        chapters.AddChild(choices);

        foreach (var group in groups)
        {
            string key = group.Key;
            var grpStatus = book.Group(group);
            bool active = key == _journalGroup;
            string prefix = grpStatus == JournalStatus.Completed ? "✓ " : grpStatus == JournalStatus.Blocked ? "! " : "";
            var button = new Button
            {
                Name = "Quest" + key,
                Text = prefix + group.First().GroupTitle,
                CustomMinimumSize = new Vector2(0, 32),
                FocusMode = Control.FocusModeEnum.Click,
                Disabled = active,
                Alignment = HorizontalAlignment.Left,
                ClipText = true,
                TooltipText = GameText.T(grpStatus.ToString()),
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            button.SetMeta("action_label", group.First().GroupTitle);
            button.AddThemeFontSizeOverride("font_size", 13);
            button.AddThemeColorOverride("font_color", grpStatus == JournalStatus.Completed ? StoneUi.Sage : StoneUi.Ivory);
            button.AddThemeColorOverride("font_hover_color", StoneUi.Amber);
            button.AddThemeColorOverride("font_disabled_color", StoneUi.Amber);
            button.AddThemeStyleboxOverride("normal", StoneUi.MakeBarStyle(StoneUi.TileBg, new Color("#5e6050"), false));
            button.AddThemeStyleboxOverride("hover", StoneUi.MakeBarStyle(StoneUi.HoverBg, StoneUi.Amber, false));
            button.AddThemeStyleboxOverride("disabled", StoneUi.MakeBarStyle(new Color("#514c37"), StoneUi.Amber, true));
            button.AddThemeStyleboxOverride("focus", StoneUi.EmptyStyle);
            choices.AddChild(button);
            button.Pressed += () => { _journalGroup = key; ShowCampaignJournal(); };
        }

        StoneUi.BarButton(leftPanel, "Travel notes", 14, panelH - 54, leftW - 28, 38,
            () => ShowPage("journal", "Travel notes", Journal.JournalText(), GrandfatherPortrait, "Quests", ShowCampaignJournal));

        // Right Dusk Stone Panel: Selected Chapter Objectives
        var rightPanel = StoneUi.Panel(stage, rightX, pad, rightW, panelH, inset: false, brass: true);
        StoneUi.Heading(rightPanel, selected.First().GroupTitle, 18, 14, rightW - 36, 24, 14, StoneUi.Amber, translate: false);
        StoneUi.Rule(rightPanel, 18, 42, rightW - 36);

        var objWell = StoneUi.Well(rightPanel, 16, 52, rightW - 32, panelH - 122);
        var scroll = Interface.Put(objWell, new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled },
            12, 10, rightW - 56, panelH - 142);
        StoneUi.StyleScrollBar(scroll);
        var entries = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        entries.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(entries);

        foreach (var st in selected.Where(s => book.Status(s) != JournalStatus.Inactive))
        {
            var state = book.Status(st);
            var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            var cs = new StyleBoxFlat
            {
                BgColor = state == JournalStatus.Completed ? new Color("#2c3027") : new Color("#34372d"),
                BorderColor = state == JournalStatus.Blocked ? StoneUi.Brass : new Color("#4f5244"),
                ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 6, ContentMarginBottom = 6
            };
            cs.SetBorderWidthAll(1);
            card.AddThemeStyleboxOverride("panel", cs);
            entries.AddChild(card);

            var entry = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            entry.AddThemeConstantOverride("separation", 2);
            card.AddChild(entry);
            string amount = st.Amount > 1 ? $"   {book.Count(st)}/{st.Amount}" : "";
            var label = new Label { Name = st.Key, Text = st.Title + amount, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            label.AddThemeFontSizeOverride("font_size", 14);
            label.AddThemeColorOverride("font_color", state switch
            {
                JournalStatus.Blocked => StoneUi.Amber,
                JournalStatus.Completed => StoneUi.Sage,
                _ => StoneUi.Ivory
            });
            entry.AddChild(label);
            var source = new Label { Text = $"{GameText.T(state.ToString())}  ·  {st.Source}", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            source.AddThemeFontSizeOverride("font_size", 12);
            source.AddThemeColorOverride("font_color", StoneUi.Muted);
            entry.AddChild(source);
        }

        string leaveShortcut = _inPartyMenu ? "Esc" : _preferences.Bindings.PrimaryLabel(BindAction.Journal);
        StoneUi.ActionTile(rightPanel, rightW - 98, panelH - 64, 82, 52, StoneUi.UiIcon("exit"),
            "Return", ReturnFromMenuPage, hover,
            name: "Leave", shortcut: leaveShortcut);
    }
}
