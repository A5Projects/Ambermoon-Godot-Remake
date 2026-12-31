using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Interface;

public partial class Expedition
{
    bool _inPartyMenu;
    Button _menuButton = null!;
    Label? _menuStatus;
    int _formationMember;

    void BuildMenuButton()
    {
        _menuButton = Button(this, "Menu", 0, 0, 58, 25, OpenExplorationMenu);
        _menuButton.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _menuButton.OffsetLeft = -58; _menuButton.OffsetRight = 0;
        _menuButton.OffsetTop = 0; _menuButton.OffsetBottom = 25;
        _menuButton.Name = "ExplorationMenuButton";
        _menuButton.TooltipText = GameText.T("Party menu (Esc)");
        var norm = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0), BorderColor = new Color(.68f, .61f, .45f, .22f), BorderWidthLeft = 1 };
        var hov = new StyleBoxFlat { BgColor = new Color(.20f, .17f, .10f, .65f), BorderColor = new Color(.94f, .81f, .51f, .55f), BorderWidthLeft = 1 };
        _menuButton.AddThemeStyleboxOverride("normal", norm);
        _menuButton.AddThemeStyleboxOverride("hover", hov);
        _menuButton.AddThemeStyleboxOverride("pressed", hov);
        _menuButton.AddThemeColorOverride("font_color", new Color(.84f, .81f, .73f, .90f));
        _menuButton.AddThemeFontSizeOverride("font_size", 14);
    }

    internal void OpenExplorationMenu()
    {
        if (CombatActive || Page != "" && !_inPartyMenu && Page != "context") return;
        _inPartyMenu = true;
        string location = WorldAtlas.Find(MapId)?.Name ?? "";

        var (stage, w, h, _) = BeginStoneOverlay(
            "explore-menu",
            "Party menu",
            Items.Title(location),
            onRailPick: id => SelectMember(id),
            activeRailId: SelectedMemberId,
            showFundsInTopBar: true,
            onResize: OpenExplorationMenu);

        void Act(Action action) { ClosePage(); action(); }

        const int pad = 10, gap = 10;
        int leftW = (w - pad * 2 - gap) / 2;
        int rightW = w - pad * 2 - gap - leftW;
        int mainH = h - pad * 2 - 60;

        // Left Card: Journey (Save / Load / Travel Points / Wait / Companions / Console)
        var journeyPanel = StoneUi.Panel(stage, pad, pad, leftW, mainH, inset: false, brass: true);
        StoneUi.Heading(journeyPanel, "Journey", 18, 14, leftW - 36, 24, 14, StoneUi.Amber);
        StoneUi.Rule(journeyPanel, 18, 44, leftW - 36);

        (string Label, Action Run, bool Enabled, bool Accent)[] actions =
        [
            ("Save", () => OpenSaveExchange(false, local: true), true, true),
            ("Load", OpenNativeLoadBrowser, true, true),
            ("Travel points", OpenTravelPoints, FirstPerson, false),
            ("Wait", OpenWait, true, false),
            ("Companions", OpenParty, true, false),
            ("Talk", () => OpenTalkPick([], onCancel: OpenExplorationMenu), Journal.Party.Members.Count > 1, false)
        ];

        int colGap = 10;
        int btnW = (leftW - 36 - colGap) / 2;
        for (int i = 0; i < actions.Length; i++)
        {
            var a = actions[i];
            int bx = 18 + (i % 2) * (btnW + colGap);
            int by = 58 + (i / 2) * 52;
            string? tip = a.Label == "Talk"
                ? (a.Enabled ? "Speak with a companion or transfer gold & rations" : "No companions in your party yet")
                : null;
            var b = StoneUi.BarButton(journeyPanel, a.Label, bx, by, btnW, 42, a.Run,
                name: "Action" + a.Label.Replace(" ", ""), disabled: !a.Enabled, accent: a.Accent, tip: tip);
            _ = b;
        }

        StoneUi.BarButton(journeyPanel, "Other save folders…", 18, 224, leftW - 36, 38,
            () => OpenSaveExchange(false), name: "NativeSaves");

        // Compact reminder that the 9-block quick actions live on the HUD / radial wheel
        var tipWell = StoneUi.Well(journeyPanel, 18, 276, leftW - 36, Math.Max(68, mainH - 294));
        var bindings = _preferences.Bindings;
        StoneUi.Body(tipWell, GameText.F($"Quick actions (Look, Use, Talk, Magic, Rest, Map, Mounts) are available on the HUD quick bar ({bindings.PrimaryLabel(BindAction.ToggleQuickMenu)} / Num 1–9) and action wheel ({bindings.CombinedLabel(BindAction.RadialMenu)})."),
            12, 10, leftW - 60, Math.Max(48, mainH - 314), 12, StoneUi.Muted, translate: false);

        // Right Card: split cleanly into VIEW section (2D / 3D / Scenery + Lock checkboxes, B / P) + DEV section
        var viewPanel = StoneUi.Panel(stage, pad + leftW + gap, pad, rightW, mainH, inset: false, brass: true);
        int innerRightW = rightW - 36;
        StoneUi.Heading(viewPanel, "View", 18, 10, innerRightW, 22, 14, StoneUi.Amber);
        StoneUi.Rule(viewPanel, 18, 34, innerRightW);

        static string ArtModeLabel(Artwork a) => a switch
        {
            Artwork.Redrawn => GameText.T("New"),
            Artwork.Classic2x => GameText.T("Classic 2×"),
            _ => GameText.T("Classic")
        };

        int lockW = 92;
        int modeBtnW = innerRightW - lockW - 8;

        StoneUi.BarButton(viewPanel, $"2D: {ArtModeLabel(_artwork2D)}", 18, 42, modeBtnW, 32, () =>
        {
            SetArtwork2D(_artwork2D == Artwork.Redrawn ? _lastClassic2D : Artwork.Redrawn);
            OpenExplorationMenu();
        }, name: "View2DMode", fontSize: 13, translate: false,
            tip: "Switch 2D artwork between New and Classic");
        StoneUi.CheckBox(viewPanel, "Lock", 18 + modeBtnW + 8, 42, lockW, 32, _preferences.LockArtwork2D, on =>
        {
            _preferences.LockArtwork2D = on;
            _preferences.Save();
        }, name: "Lock2DMode", tip: "Prevent B from changing 2D artwork");

        StoneUi.BarButton(viewPanel, $"3D: {ArtModeLabel(_artwork3D)}", 18, 78, modeBtnW, 32, () =>
        {
            SetArtwork3D(_artwork3D == Artwork.Redrawn ? _lastClassic3D : Artwork.Redrawn);
            OpenExplorationMenu();
        }, name: "View3DMode", fontSize: 13, translate: false,
            tip: "Switch 3D artwork between New and Classic");
        StoneUi.CheckBox(viewPanel, "Lock", 18 + modeBtnW + 8, 78, lockW, 32, _preferences.LockArtwork3D, on =>
        {
            _preferences.LockArtwork3D = on;
            _preferences.Save();
        }, name: "Lock3DMode", tip: "Prevent B from changing 3D artwork");

        string artKey = bindings.PrimaryLabel(BindAction.ToggleArtwork);
        string sceneryKey = bindings.PrimaryLabel(BindAction.ToggleScenery);
        string sceneryLabel = $"{GameText.T("Scenery")}: {GameText.T(SceneryNew ? "New" : "Classic")} · {sceneryKey}";
        StoneUi.BarButton(viewPanel, sceneryLabel, 18, 114, modeBtnW, 32, () =>
        {
            SetSceneryNew(!SceneryNew);
            OpenExplorationMenu();
        }, name: "ViewSceneryMode", fontSize: 13, translate: false,
            tip: "Toggle 3D scenery sprites (bushes, trees, props) between New 2D and Classic 2D");
        StoneUi.CheckBox(viewPanel, "Lock", 18 + modeBtnW + 8, 114, lockW, 32, _preferences.LockScenery, on =>
        {
            _preferences.LockScenery = on;
            _preferences.Save();
        }, name: "LockSceneryMode", tip: "Prevent V from changing scenery mode");

        StoneUi.BarButton(viewPanel, $"{GameText.T("Portraits")}: {ArtModeLabel(_artworkPortraits)}", 18, 150, modeBtnW, 32, () =>
        {
            SetArtworkPortraits(_artworkPortraits == Artwork.Redrawn ? _lastClassicPortraits : Artwork.Redrawn);
            OpenExplorationMenu();
        }, name: "ViewPortraitsMode", fontSize: 13, translate: false,
            tip: "Switch character portraits between New and Classic");
        StoneUi.CheckBox(viewPanel, "Lock", 18 + modeBtnW + 8, 150, lockW, 32, _preferences.LockArtworkPortraits, on =>
        {
            _preferences.LockArtworkPortraits = on;
            _preferences.Save();
        }, name: "LockPortraitsMode", tip: "Prevent B from changing portraits");

        int pixW = Math.Clamp(innerRightW / 3, 108, 136);
        int worldBtnW = innerRightW - pixW - colGap;
        StoneUi.BarButton(viewPanel, $"{GameText.T("Switch unlocked")} · {artKey}", 18, 186, worldBtnW, 30, () =>
        {
            ToggleArtwork(allowInPage: true);
            OpenExplorationMenu();
        }, name: "ViewWorldMode", fontSize: 12, translate: false,
            tip: "Toggle New / Classic for all unlocked modes (B)");
        StoneUi.BarButton(viewPanel, "Pixels · P", 18 + worldBtnW + colGap, 186, pixW, 30, () =>
        {
            ToggleClassicPixels(allowInPage: true);
            OpenExplorationMenu();
        }, name: "ViewPixelsMode", fontSize: 12);

        int statusY;
        if (_preferences.EffectiveDevTools)
        {
            // DEV Section below View
            StoneUi.Heading(viewPanel, "Dev", 18, 224, innerRightW, 22, 14, StoneUi.Amber);
            StoneUi.Rule(viewPanel, 18, 248, innerRightW);

            (string Label, string Name, Action Run, bool Enabled, string? Tip)[] devTools =
            [
                ("Console", "ActionConsole", OpenConsole, true, "Open developer console (F11)"),
                ("Teleport", "ActionTeleport", OpenAtlas, true, "Open teleport atlas (Ctrl+M)"),
                ("Town", "DevTown", () => Act(ToggleTown), true, null),
                ("Landmark", "DevLandmark", () => Act(VisitNextView), InTown, null)
            ];

            int dBtnW = (innerRightW - colGap) / 2;
            for (int i = 0; i < devTools.Length; i++)
            {
                var d = devTools[i];
                int bx = 18 + (i % 2) * (dBtnW + colGap);
                int by = 256 + (i / 2) * 40;
                StoneUi.BarButton(viewPanel, d.Label, bx, by, dBtnW, 34, d.Run,
                    name: d.Name, disabled: !d.Enabled, tip: d.Tip, fontSize: 13);
            }
            statusY = 338;
        }
        else
        {
            statusY = 226;
        }

        var statusWell = StoneUi.Well(viewPanel, 18, statusY, innerRightW, Math.Max(56, mainH - statusY - 14));
        _menuStatus = StoneUi.Body(statusWell, "", 12, 10, innerRightW - 24, Math.Max(36, mainH - statusY - 34), 13, StoneUi.Amber, translate: false);
        _menuStatus.Name = "LoadStatus";

        // Bottom Session Bar: Quit, Main menu & Resume
        int footY = h - pad - 50;
        var footPanel = StoneUi.Panel(stage, pad, footY, w - pad * 2, 50, inset: false, brass: true);
        int footW = w - pad * 2;
        int quitW = footW < 640 ? 124 : 142;
        int titleW = footW < 640 ? 168 : 196;
        int resumeW = footW < 640 ? 168 : 190;
        StoneUi.BarButton(footPanel, "Quit", 14, 7, quitW, 36, ConfirmQuitGame, name: "MenuQuit", danger: true);
        StoneUi.BarButton(footPanel, "Main menu", 14 + quitW + 10, 7, titleW, 36, ConfirmReturnToTitle,
            name: "MenuMainMenu", tip: "Return to the title screen");
        StoneUi.BarButton(footPanel, "Resume   Esc", footW - resumeW - 14, 7, resumeW, 36, ClosePage, name: "MenuResume", accent: true);
    }

    void ReturnFromMenuPage()
    {
        if (_inPartyMenu) OpenExplorationMenu();
        else ClosePage();
    }

    static bool IsMenuNavPage(string page) => page is "explore-menu" or "journal" or "inventory" or "character-sheet"
        or "field-magic" or "formation" or "options" or "menu-info" or "atlas" or "automap" or "party"
        or "camp" or "camp-rest" or "wait" or "travel-points" or "console" or "spell-reading" or "save-exchange";

    (string Label, string Page, Action Run)[] MenuTabPages() =>
    [
        ("Menu", "explore-menu", OpenExplorationMenu),
        ("Journal", "journal", ShowCampaignJournal),
        ("Inventory", "inventory", () => OpenMemberInventory(SelectedMemberId)),
        ("Character", "character-sheet", () => OpenMemberSheet(SelectedMemberId)),
        ("Formation", "formation", OpenFormation),
        ("Magic", "field-magic", OpenFieldMagic),
        ("Settings", "options", OpenOptions),
        ("Info", "menu-info", OpenMenuInfo)
    ];

    internal bool StepMenuTab(int delta)
    {
        if (!_inPartyMenu || Page == "") return false;
        var pages = MenuTabPages();
        int idx = Array.FindIndex(pages, p => p.Page == Page);
        int next = idx < 0
            ? (delta > 0 ? 1 : pages.Length - 1)
            : (idx + delta + pages.Length) % pages.Length;
        pages[next].Run();
        return true;
    }

    bool AddStoneMenuNavigation(Control root, string page)
    {
        if (!_inPartyMenu) return false;
        if (!IsMenuNavPage(page)) { _inPartyMenu = false; return false; }

        var bar = new Control { Name = "StoneMenuTabs", MouseFilter = MouseFilterEnum.Ignore };
        root.AddChild(bar);
        bar.AnchorLeft = 0; bar.AnchorRight = 1;
        bar.OffsetLeft = PartyOverlayMargin; bar.OffsetRight = 0;
        bar.OffsetTop = 26; bar.OffsetBottom = 62;

        var barBg = new ColorRect { Color = new Color("#262821"), MouseFilter = MouseFilterEnum.Ignore };
        bar.AddChild(barBg);
        barBg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var hbox = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        hbox.AddThemeConstantOverride("separation", 5);
        bar.AddChild(hbox);
        hbox.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        hbox.OffsetLeft = 10; hbox.OffsetRight = -10;
        hbox.OffsetTop = 4; hbox.OffsetBottom = -3;

        Button MakeShoulderButton(string name, string caption, string tip, Action onClick)
        {
            var sb = new Button
            {
                Name = name,
                Text = caption,
                TooltipText = GameText.T(tip),
                FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new Vector2(34, 0),
                MouseDefaultCursorShape = CursorShape.PointingHand
            };
            sb.AddThemeFontSizeOverride("font_size", 12);
            sb.AddThemeColorOverride("font_color", StoneUi.Amber);
            sb.AddThemeColorOverride("font_hover_color", StoneUi.Ivory);
            sb.AddThemeStyleboxOverride("normal", StoneUi.MakeBarStyle(new Color("#2f3229"), StoneUi.Brass, false));
            sb.AddThemeStyleboxOverride("hover", StoneUi.MakeBarStyle(StoneUi.HoverBg, StoneUi.Amber, false));
            sb.AddThemeStyleboxOverride("pressed", StoneUi.MakeBarStyle(StoneUi.PressedBg, StoneUi.Amber, true));
            sb.AddThemeStyleboxOverride("focus", StoneUi.EmptyStyle);
            sb.Pressed += onClick;
            return sb;
        }

        // Shoulder-style Q / E tab cycle buttons on the left and right edges (controller & keyboard friendly)
        hbox.AddChild(MakeShoulderButton("TabPrev", "Q", "Previous tab (Q)", () => StepMenuTab(-1)));

        var pages = MenuTabPages();
        for (int i = 0; i < pages.Length; i++)
        {
            var p = pages[i];
            bool active = page == p.Page;
            string tabText = GameText.T(p.Label);
            var b = new Button
            {
                Name = "Tab" + p.Label,
                Text = tabText,
                Disabled = active,
                FocusMode = active ? FocusModeEnum.None : FocusModeEnum.All,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsStretchRatio = Math.Max(4.5f, tabText.Length + 2.5f),
                MouseDefaultCursorShape = CursorShape.PointingHand,
                ClipText = true
            };
            b.AddThemeFontSizeOverride("font_size", 12);
            b.AddThemeColorOverride("font_color", StoneUi.Ivory);
            b.AddThemeColorOverride("font_hover_color", StoneUi.Amber);
            b.AddThemeColorOverride("font_disabled_color", StoneUi.Amber);
            b.AddThemeStyleboxOverride("normal", StoneUi.MakeBarStyle(StoneUi.TileBg, new Color("#656757"), false, rightMargin: 4, leftMargin: 4));
            b.AddThemeStyleboxOverride("hover", StoneUi.MakeBarStyle(StoneUi.HoverBg, StoneUi.Amber, false, rightMargin: 4, leftMargin: 4));
            b.AddThemeStyleboxOverride("pressed", StoneUi.MakeBarStyle(StoneUi.PressedBg, StoneUi.Amber, true, rightMargin: 4, leftMargin: 4));
            b.AddThemeStyleboxOverride("disabled", StoneUi.MakeBarStyle(new Color("#4e4a36"), StoneUi.Amber, true, rightMargin: 4, leftMargin: 4));
            b.AddThemeStyleboxOverride("focus", StoneUi.MakeBarStyle(StoneUi.HoverBg, StoneUi.Amber, false, rightMargin: 4, leftMargin: 4));
            b.Pressed += p.Run;
            hbox.AddChild(b);
        }

        hbox.AddChild(MakeShoulderButton("TabNext", "E", "Next tab (E)", () => StepMenuTab(1)));

        // Allow keyboard Tab navigation across controls inside party menu pages
        Callable.From(() =>
        {
            var content = _overlay;
            if (content == null || !GodotObject.IsInstanceValid(content)) return;
            foreach (var button in content.FindChildren("*", "BaseButton", true, false).OfType<BaseButton>())
                if (!button.Disabled) button.FocusMode = FocusModeEnum.All;
        }).CallDeferred();
        return true;
    }

    void AddMenuNavigation(string page)
    {
        if (!_inPartyMenu) return;
        if (!IsMenuNavPage(page)) { _inPartyMenu = false; return; }
        _overlay!.Scale = new Vector2(.9f, .9f);
        _overlay.PivotOffset = new Vector2(480, 600);
        var tabs = new Control { MouseFilter = MouseFilterEnum.Ignore };
        _veil!.AddChild(tabs);
        tabs.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        tabs.OffsetLeft = -450; tabs.OffsetTop = -289; tabs.OffsetRight = 450; tabs.OffsetBottom = -253;
        (string Label, string Page, Action Run)[] pages =
        [
            ("Menu", "explore-menu", OpenExplorationMenu),
            ("Journal", "journal", ShowCampaignJournal),
            ("Inventory", "inventory", () => OpenMemberInventory(SelectedMemberId)),
            ("Character", "character-sheet", () => OpenMemberSheet(SelectedMemberId)),
            ("Formation", "formation", OpenFormation),
            ("Magic", "field-magic", OpenFieldMagic),
            ("Settings", "options", OpenOptions),
            ("Info", "menu-info", OpenMenuInfo)
        ];
        for (int i = 0; i < pages.Length; i++)
        {
            var p = pages[i];
            var b = StoneUi.BarButton(tabs, p.Label, i * 113, 0, 109, 33, p.Run, name: "Tab" + p.Label, disabled: page == p.Page, accent: page == p.Page);
            b.FocusMode = FocusModeEnum.All;
        }
        var content = _overlay;
        Callable.From(() =>
        {
            if (content == null || !GodotObject.IsInstanceValid(content) || content != _overlay) return;
            foreach (var button in content.FindChildren("*", "BaseButton", true, false).OfType<BaseButton>())
                if (!button.Disabled) button.FocusMode = FocusModeEnum.All;
        }).CallDeferred();
    }

    private UpdateCheckResult? _infoUpdateResult;
    private int _infoTab;

    void OpenMenuInfo() => OpenMenuInfo(preserveTab: false);

    void OpenMenuInfo(bool preserveTab)
    {
        if (!preserveTab) _infoTab = 0;
        var (stage, w, h, hover) = BeginStoneOverlay(
            "menu-info",
            "Controls",
            Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
            activeRailId: SelectedMemberId,
            onResize: () => OpenMenuInfo(preserveTab: true));

        const int pad = 10;
        int pw = w - pad * 2, ph = h - pad * 2;
        var panel = StoneUi.Panel(stage, pad, pad, pw, ph, inset: false, brass: true);
        StoneUi.Heading(panel, "Controls", 20, 14, 240, 26, 14, StoneUi.Amber);
        StoneUi.Rule(panel, 20, 46, pw - 40);

        const int linkFontSize = 12;
        var repoLink = new Button
        {
            Name = "InfoGithubLink",
            Text = TitleMenu.ProjectRepoLabel,
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            Alignment = HorizontalAlignment.Right,
            TooltipText = TitleMenu.ProjectRepoUrl
        };
        panel.AddChild(repoLink);
        repoLink.AddThemeFontSizeOverride("font_size", linkFontSize);
        int linkW = Math.Max(316, Mathf.CeilToInt(repoLink.GetThemeFont("font").GetStringSize(TitleMenu.ProjectRepoLabel, HorizontalAlignment.Left, -1, linkFontSize).X) + 18);
        int linkX = pw - 20 - linkW;
        repoLink.Position = new Vector2(linkX, 13);
        repoLink.Size = new Vector2(linkW, 28);
        repoLink.AddThemeColorOverride("font_color", StoneUi.Amber);
        repoLink.AddThemeColorOverride("font_hover_color", StoneUi.Ivory);
        repoLink.AddThemeColorOverride("font_pressed_color", StoneUi.Ivory);
        repoLink.AddThemeColorOverride("font_focus_color", StoneUi.Ivory);
        var linkHover = new StyleBoxFlat
        {
            BgColor = new Color(0, 0, 0, 0),
            BorderColor = StoneUi.Amber,
            BorderWidthBottom = 1,
            ContentMarginLeft = 4,
            ContentMarginRight = 4
        };
        repoLink.AddThemeStyleboxOverride("normal", StoneUi.EmptyStyle);
        repoLink.AddThemeStyleboxOverride("hover", linkHover);
        repoLink.AddThemeStyleboxOverride("pressed", linkHover);
        repoLink.AddThemeStyleboxOverride("focus", linkHover);
        repoLink.Pressed += () => OS.ShellOpen(TitleMenu.ProjectRepoUrl);

        var versionLbl = StoneUi.Body(panel, UpdateChecker.CurrentVersionLabel, linkX - 144, 13, 124, 28, 12,
            StoneUi.Ivory, wrap: false, align: HorizontalAlignment.Right, valign: VerticalAlignment.Center, translate: false);
        versionLbl.Name = "InfoVersionLabel";
        StoneUi.Body(panel, "·", linkX - 16, 13, 12, 28, 12,
            StoneUi.Muted, wrap: false, align: HorizontalAlignment.Center, valign: VerticalAlignment.Center, translate: false);

        var b = _preferences.Bindings;
        string moveStr = $"{b.PrimaryLabel(BindAction.MoveForward)}{b.PrimaryLabel(BindAction.StrafeLeft)}{b.PrimaryLabel(BindAction.MoveBack)}{b.PrimaryLabel(BindAction.StrafeRight)}";
        string moveKey = moveStr == "WASD" ? "WASD / arrows" : GameText.German ? $"{moveStr} / Pfeiltasten" : $"{moveStr} / arrows";
        string turnL = b.PrimaryLabel(BindAction.TurnLeft), turnR = b.PrimaryLabel(BindAction.TurnRight);
        string lookKey = turnL == "Q" && turnR == "E" ? "Mouse / Q or E" : GameText.German ? $"Maus / {turnL} oder {turnR}" : $"Mouse / {turnL} or {turnR}";
        string interactRaw = b.PrimaryLabel(BindAction.Interact);
        string interactKey = interactRaw == "SPACE" ? "Space / Enter" : GameText.German ? $"{interactRaw} / Eingabe" : $"{interactRaw} / Enter";
        bool dev = _preferences.EffectiveDevTools;
        (string Key, string Command)[] keys =
        [
            (moveKey, "Walk"), ("Hold left mouse", "Walk toward pointer in 2D"), (lookKey, "Look / turn in first person"),
            ("Right mouse", "Context actions"), (interactKey, "Interact or continue"), ("Esc", "Party menu / back"),
            ("Q / E", "Switch menu tabs"), ("1–6 / Click portrait", "Select party member"), ("Right-click portrait", "Open member inventory"), ("Drag item to portrait", "Give item to companion"),
            ($"{b.PrimaryLabel(BindAction.Inventory)} / {b.PrimaryLabel(BindAction.Party)}", "Inventory / party"),
            ("Alt+1–6", "Open character inventory"),
            (b.CombinedLabel(BindAction.Journal), "Quest journal"),
            dev ? ($"{b.PrimaryLabel(BindAction.Automap)} / Ctrl+M", "Local map / Atlas") : (b.PrimaryLabel(BindAction.Automap), "Local map"),
            ($"{b.PrimaryLabel(BindAction.Rest)} / {b.PrimaryLabel(BindAction.Wait)}", "Rest / wait"),
            (b.PrimaryLabel(BindAction.Transport), "Board or leave transport"),
            ($"{b.CombinedLabel(BindAction.Quicksave)} · {b.PrimaryLabel(BindAction.QuickLoad)}", "Quicksave / load"),
            (b.CombinedLabel(BindAction.RadialMenu), "Action wheel"),
            ($"{b.PrimaryLabel(BindAction.FreeMouseHold)} / {b.PrimaryLabel(BindAction.FreeMouseToggle)}", "Free mouse (hold) / toggle"),
            (b.CombinedLabel(BindAction.ToggleQuickMenu), "Toggle quick menu"), ("Num 1–9", "Quick actions"),
            dev ? ("F10 / F11", "Settings / console") : ("F10", "Settings"),
            ($"{b.PrimaryLabel(BindAction.ToggleArtwork)} / P / {b.PrimaryLabel(BindAction.ToggleScenery)}", "Artwork / pixels / scenery"), ("F12", "Save screenshot")
        ];

        const int infoTabY = 52;
        const int infoTabH = 28;
        int infoTabW = Math.Clamp((pw - 42) / 2, 150, 210);
        int lw = pw - 36;
        int lh = Math.Max(220, ph - 156);
        var listWell = StoneUi.Well(panel, 18, 86, lw, lh);
        var wellBody = Put(listWell, new Control { Name = "InfoTabBody", MouseFilter = MouseFilterEnum.Ignore }, 0, 0, lw, lh);

        Button? kbTabBtn = null;
        Button? padTabBtn = null;
        void SelectInfoTab(int tab)
        {
            _infoTab = tab;
            for (int i = 0; i < 2; i++)
            {
                var btn = i == 0 ? kbTabBtn : padTabBtn;
                if (btn == null || !GodotObject.IsInstanceValid(btn)) continue;
                bool isSel = tab == i;
                btn.Disabled = isSel;
                btn.FocusMode = isSel ? FocusModeEnum.None : FocusModeEnum.All;
                btn.AddThemeStyleboxOverride("disabled", StoneUi.MakeBarStyle(new Color("#4e4a36"), StoneUi.Amber, true));
                btn.AddThemeColorOverride("font_disabled_color", StoneUi.Amber);
            }
            foreach (Node child in wellBody.GetChildren()) { wellBody.RemoveChild(child); child.QueueFree(); }

            if (tab == 0)
            {
                int rows = (keys.Length + 1) / 2;
                int totalKbH = rows * 22 + 16;
                bool needsScroll = totalKbH > lh;
                Control kbHost = wellBody;
                int kbW = lw;
                if (needsScroll)
                {
                    var kbScroll = Put(wellBody, new ScrollContainer
                    {
                        Name = "InfoKeyboardScroll",
                        HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                        VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
                        FollowFocus = true
                    }, 0, 0, lw, lh);
                    StoneUi.StyleScrollBar(kbScroll);
                    kbW = lw - 18;
                    var kbContent = new Control
                    {
                        CustomMinimumSize = new Vector2(kbW, totalKbH),
                        Size = new Vector2(kbW, totalKbH),
                        MouseFilter = MouseFilterEnum.Ignore
                    };
                    kbScroll.AddChild(kbContent);
                    kbHost = kbContent;
                }
                int colW = (kbW - 32) / 2;
                int rowH = needsScroll ? 22 : Math.Clamp((lh - 16) / Math.Max(1, rows), 22, 32);
                int fontSz = rowH < 24 ? 11 : 12;
                int leftKeyColW = Math.Clamp(colW * 44 / 100, 148, 174);
                int rightKeyColW = Math.Clamp(colW * 28 / 100, 96, 118);
                int topPad = Math.Max(6, (lh - rows * rowH) / 2);
                if (needsScroll) topPad = 8;
                for (int i = 0; i < keys.Length; i++)
                {
                    int col = i / rows;
                    int row = i % rows;
                    int x = 14 + col * (colW + 12);
                    int y = topPad + row * rowH;
                    int keyColW = col == 0 ? leftKeyColW : rightKeyColW;
                    var kLbl = StoneUi.Body(kbHost, keys[i].Key, x, y, keyColW, rowH - 2, fontSz, StoneUi.Amber, wrap: false, valign: VerticalAlignment.Center);
                    kLbl.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                    var cLbl = StoneUi.Body(kbHost, keys[i].Command, x + keyColW + 6, y, colW - keyColW - 8, rowH - 2, fontSz, StoneUi.Ivory, wrap: false, valign: VerticalAlignment.Center);
                    cLbl.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                }
            }
            else
            {
                int statusBandH = 30;
                int diagramH = Math.Max(180, lh - statusBandH);
                var diagram = Put(wellBody, new XboxControllerDiagram(lw, diagramH), 0, 0, lw, diagramH);
                diagram.Name = "XboxControllerDiagram";
                StoneUi.Rule(wellBody, 14, lh - statusBandH, lw - 28, new Color(StoneUi.Brass.R, StoneUi.Brass.G, StoneUi.Brass.B, 0.26f));
                bool padOn = _preferences.ControllerEnabled;
                string statusKey = padOn
                    ? "Controller support: On · Change in Options → Controls"
                    : "Controller support: Off · Change in Options → Controls";
                var padStatus = StoneUi.Body(wellBody, statusKey, 14, lh - statusBandH + 4, lw - 28, 22, 11,
                    padOn ? StoneUi.Muted : new Color("#e0b868"),
                    wrap: false, align: HorizontalAlignment.Center, valign: VerticalAlignment.Center);
                padStatus.Name = "InfoControllerStatus";
                padStatus.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            }
        }

        kbTabBtn = StoneUi.BarButton(panel, "Keyboard", 18, infoTabY, infoTabW, infoTabH, () => SelectInfoTab(0),
            name: "InfoKeyboardTab", fontSize: 13);
        padTabBtn = StoneUi.BarButton(panel, "Controller", 18 + infoTabW + 6, infoTabY, infoTabW, infoTabH, () => SelectInfoTab(1),
            name: "InfoControllerTab", fontSize: 13);
        SelectInfoTab(_infoTab);

        int footBtnX = 18;
        if (dev)
        {
            StoneUi.BarButton(panel, "Console   F11", footBtnX, ph - 56, 142, 38, OpenConsole);
            footBtnX += 150;
        }
        int kbW = dev ? 148 : 160;
        StoneUi.BarButton(panel, "Keybindings", footBtnX, ph - 56, kbW, 38, () => OpenOptions(initialTab: 2), name: "OpenKeybindings", accent: true);
        footBtnX += kbW + 8;

        int updW = 176;
        Button? updateBtn = null;
        Button? statusBtn = null;
        string openReleaseUrl = "";

        void ApplyInfoUpdateState(UpdateCheckResult? result, bool checking)
        {
            if (updateBtn == null || statusBtn == null ||
                !GodotObject.IsInstanceValid(updateBtn) || !GodotObject.IsInstanceValid(statusBtn))
                return;
            updateBtn.Disabled = checking;
            updateBtn.Text = checking ? GameText.T("Checking…") : GameText.T("Check for updates");

            if (checking || result == null)
            {
                statusBtn.Visible = false;
                statusBtn.Disabled = true;
                statusBtn.Text = "";
                openReleaseUrl = "";
                return;
            }

            statusBtn.Visible = true;
            if (result.Status == UpdateStatus.UpdateAvailable)
            {
                string msg = GameText.F($"Update available: {result.LatestTag} — Open");
                statusBtn.Text = msg;
                statusBtn.Disabled = false;
                statusBtn.MouseDefaultCursorShape = CursorShape.PointingHand;
                statusBtn.TooltipText = GameText.F($"Open release {result.LatestTag} on GitHub");
                statusBtn.AddThemeColorOverride("font_color", StoneUi.Amber);
                statusBtn.AddThemeColorOverride("font_hover_color", StoneUi.Ivory);
                statusBtn.AddThemeColorOverride("font_pressed_color", StoneUi.Ivory);
                openReleaseUrl = result.ReleaseUrl;
            }
            else if (result.Status == UpdateStatus.UpToDate)
            {
                string msg = GameText.F($"Up to date (v{UpdateChecker.CurrentVersion})");
                statusBtn.Text = msg;
                statusBtn.Disabled = true;
                statusBtn.MouseDefaultCursorShape = CursorShape.Arrow;
                statusBtn.TooltipText = msg;
                statusBtn.AddThemeColorOverride("font_disabled_color", StoneUi.Good);
                openReleaseUrl = "";
            }
            else
            {
                string msg = GameText.T("Could not check for updates");
                statusBtn.Text = msg;
                statusBtn.Disabled = true;
                statusBtn.MouseDefaultCursorShape = CursorShape.Arrow;
                statusBtn.TooltipText = msg;
                statusBtn.AddThemeColorOverride("font_disabled_color", new Color("#e0b868"));
                openReleaseUrl = "";
            }
        }

        updateBtn = StoneUi.BarButton(panel, "Check for updates", footBtnX, ph - 56, updW, 38, () =>
        {
            if (UpdateChecker.IsChecking) return;
            ApplyInfoUpdateState(null, checking: true);
            UpdateChecker.CheckAsync(panel, res =>
            {
                _infoUpdateResult = res;
                ApplyInfoUpdateState(res, checking: false);
            });
        }, name: "InfoCheckUpdates", tip: "Check GitHub for a newer release", fontSize: 12);

        int statusX = footBtnX + updW + 10;
        int statusW = Math.Max(120, pw - 108 - statusX);
        statusBtn = Put(panel, new Button
        {
            Name = "InfoUpdateStatus",
            Text = "",
            Visible = false,
            Disabled = true,
            ClipText = true,
            FocusMode = FocusModeEnum.None,
            Alignment = HorizontalAlignment.Left,
            MouseDefaultCursorShape = CursorShape.Arrow
        }, statusX, ph - 52, statusW, 30);
        statusBtn.AddThemeFontSizeOverride("font_size", 12);
        statusBtn.AddThemeStyleboxOverride("normal", StoneUi.EmptyStyle);
        statusBtn.AddThemeStyleboxOverride("disabled", StoneUi.EmptyStyle);
        statusBtn.AddThemeStyleboxOverride("hover", linkHover);
        statusBtn.AddThemeStyleboxOverride("pressed", linkHover);
        statusBtn.AddThemeStyleboxOverride("focus", StoneUi.EmptyStyle);
        statusBtn.Pressed += () => { if (!string.IsNullOrEmpty(openReleaseUrl)) UpdateChecker.OpenReleaseUrl(openReleaseUrl); };

        ApplyInfoUpdateState(_infoUpdateResult, UpdateChecker.IsChecking);

        StoneUi.ActionTile(panel, pw - 98, ph - 64, 80, 52, StoneUi.UiIcon("exit"),
            "Return", ReturnFromMenuPage, hover, name: "Leave", shortcut: "Esc");
    }

    void OpenFormation()
    {
        var party = Journal.Party;
        if (!party.Contains(_formationMember)) _formationMember = SelectedMemberId;

        var (stage, w, h, hover) = BeginStoneOverlay(
            "formation",
            "Combat formation",
            Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
            onRailPick: id => { _formationMember = id; SelectMember(id); OpenFormation(); },
            activeRailId: _formationMember,
            onResize: OpenFormation);

        const int pad = 10;
        int pw = w - pad * 2, ph = h - pad * 2;
        var panel = StoneUi.Panel(stage, pad, pad, pw, ph, inset: false, brass: true);
        StoneUi.Heading(panel, "Combat formation", 20, 14, pw - 40, 26, 14, StoneUi.Amber);
        StoneUi.Body(panel, "Choose a portrait, then its starting square. Two occupied squares exchange places.", 20, 44, pw - 40, 22, 13, StoneUi.Muted, wrap: false);
        StoneUi.Rule(panel, 20, 72, pw - 40);

        // Top member strip (preserving FormationMember{id} names!)
        int mGap = 8;
        int mCount = Math.Max(1, party.Members.Count);
        int mW = Math.Clamp((pw - 40 - mGap * 5) / 6, 112, 148);
        int index = 0;
        foreach (int id in party.Members)
        {
            var member = party.Describe(id);
            bool active = id == _formationMember;
            var b = StoneUi.BarButton(panel, "", 20 + index++ * (mW + mGap), 86, mW, 68, () => { _formationMember = id; OpenFormation(); },
                name: "FormationMember" + id, accent: active, tip: GameText.F($"Select {member.Title}"), translate: false);
            Picture(b, MemberPortrait(id, PortraitsRedrawn), (mW - 34) / 2, 5, 34, 36);
            StoneUi.Body(b, member.Title, 4, 44, mW - 8, 20, 12, active ? StoneUi.Amber : StoneUi.Ivory,
                wrap: false, translate: false, align: HorizontalAlignment.Center);
        }

        // Tactical 2x6 Dusk Stone Grid
        var gridWell = StoneUi.Well(panel, 20, 170, pw - 40, ph - 246);
        int gw = pw - 40, gh = ph - 246;
        int labelW = 82;
        int cellGap = 8;
        int cellW = Math.Clamp((gw - labelW - 24 - cellGap * 5) / 6, 102, 136);
        int cellH = Math.Clamp((gh - 42 - cellGap) / 2, 74, 104);
        int gridTop = (gh - (cellH * 2 + cellGap)) / 2;

        StoneUi.Heading(gridWell, "Front", 12, gridTop, labelW - 14, cellH, 14, StoneUi.Amber);
        StoneUi.Heading(gridWell, "Rear", 12, gridTop + cellH + cellGap, labelW - 14, cellH, 14, StoneUi.Sage);

        var positions = party.BattlePositions();
        for (int cell = 0; cell < 12; cell++)
        {
            int destination = cell;
            int id = positions.FirstOrDefault(pair => pair.Value == cell).Key;
            int cx = labelW + (cell % 6) * (cellW + cellGap);
            int cy = gridTop + (cell / 6) * (cellH + cellGap);
            bool isSelected = id == _formationMember;
            var b = StoneUi.BarButton(gridWell, "", cx, cy, cellW, cellH, () =>
            {
                party.PositionMember(_formationMember, destination);
                OpenFormation();
            }, name: "FormationCell" + cell, accent: isSelected,
                tip: id == 0 ? GameText.F($"Place {party.Describe(_formationMember).Title}") : GameText.F($"Exchange with {party.Describe(id).Title}"),
                translate: false);

            if (id != 0)
            {
                Picture(b, MemberPortrait(id, PortraitsRedrawn), (cellW - 38) / 2, Math.Max(6, (cellH - 60) / 2), 38, 40);
                StoneUi.Body(b, party.Describe(id).Title, 4, cellH - 24, cellW - 8, 20, 12,
                    isSelected ? StoneUi.Amber : StoneUi.Ivory, wrap: false, translate: false, align: HorizontalAlignment.Center);
            }
        }

        StoneUi.ActionTile(panel, pw - 98, ph - 64, 80, 52, StoneUi.UiIcon("exit"),
            "Return", ReturnFromMenuPage, hover, name: "Leave", shortcut: "Esc");
    }
}

internal sealed partial class XboxControllerDiagram : Control
{
    private readonly float _w;
    private readonly float _h;
    private readonly float _cx;
    private readonly float _cy;
    private readonly float _s;
    private readonly float _leftEdge;
    private readonly float _rightEdge;
    private readonly float _topCalloutMidY;

    private static readonly Color ColYRing = new("#d9a938");
    private static readonly Color ColYFill = new("#3d341c");
    private static readonly Color ColYText = new("#f7d87c");
    private static readonly Color ColXRing = new("#4e95d6");
    private static readonly Color ColXFill = new("#1d3042");
    private static readonly Color ColXText = new("#88c7fa");
    private static readonly Color ColBRing = new("#d65b53");
    private static readonly Color ColBFill = new("#40211f");
    private static readonly Color ColBText = new("#f5968f");
    private static readonly Color ColARing = new("#65b863");
    private static readonly Color ColAFill = new("#213822");
    private static readonly Color ColAText = new("#9ee69c");

    private Vector2 Pt(float x, float y) => new(_cx + x * _s, _cy + y * _s);

    public XboxControllerDiagram() : this(820, 330) { }

    internal XboxControllerDiagram(int width, int height)
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _w = Math.Max(460, width);
        _h = Math.Max(200, height);
        _cx = _w * 0.5f;
        _s = Math.Clamp(MathF.Min((_w - 404f) / 264f, (_h - 68f) / 212f), 0.72f, 1.04f);
        _cy = _h * 0.55f;
        _leftEdge = _cx - 144f * _s;
        _rightEdge = _cx + 144f * _s;
        _topCalloutMidY = Math.Max(22f, _cy - 134f * _s);

        BuildCallouts();
    }

    private void AddCallout(string id, string keyText, string descKey, Color keyColor, float x, float y, float w, HorizontalAlignment align)
    {
        int ix = Mathf.RoundToInt(x);
        int iy = Mathf.RoundToInt(y);
        int iw = Math.Max(80, Mathf.RoundToInt(w));
        int keyFont = _s < 0.85f ? 11 : 12;
        int descFont = _s < 0.85f ? 10 : 11;

        var box = Put(this, new Control { Name = "PadCallout_" + id, MouseFilter = MouseFilterEnum.Ignore }, ix, iy, iw, 30);
        var kLbl = StoneUi.Body(box, keyText, 0, 0, iw, 15, keyFont, keyColor, wrap: false, align: align, valign: VerticalAlignment.Center, translate: false);
        kLbl.Name = "PadCalloutKey_" + id;
        kLbl.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        var dLbl = StoneUi.Body(box, descKey, 0, 14, iw, 16, descFont, StoneUi.Ivory, wrap: false, align: align, valign: VerticalAlignment.Center, translate: true);
        dLbl.Name = "PadCalloutDesc_" + id;
        dLbl.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
    }

    private void BuildCallouts()
    {
        const float outerPad = 14f;
        float leftW = Math.Max(110f, _leftEdge - 10f - outerPad);
        float rightX = _rightEdge + 10f;
        float rightW = Math.Max(110f, _w - outerPad - rightX);

        // Top-center callouts (Back & Start) — aligned dead-center with key title line
        float topY = _topCalloutMidY - 8f;
        float topHalfW = Math.Min(195f, _cx - 34f * _s - outerPad);
        AddCallout("Back", "Back", "Quest journal", StoneUi.Amber, _cx - 34f * _s - topHalfW, topY, topHalfW, HorizontalAlignment.Right);
        AddCallout("Start", "Start", "Party menu / Close", StoneUi.Amber, _cx + 34f * _s, topY, topHalfW, HorizontalAlignment.Left);

        // Left column callouts (4 rows, zero crossed lines)
        AddCallout("LT", "LT / RT", "Switch character / Precision", StoneUi.Amber, outerPad, _cy - 84f * _s - 8f, leftW, HorizontalAlignment.Right);
        AddCallout("LB", "LB", "Action wheel / Menu tabs", StoneUi.Amber, outerPad, _cy - 40f * _s - 8f, leftW, HorizontalAlignment.Right);
        AddCallout("LS", "LS · L3", "Move & Cursor · Toggle sprint", StoneUi.Amber, outerPad, _cy + 8f * _s - 8f, leftW, HorizontalAlignment.Right);
        AddCallout("DPad", "D-Pad", "Walk / Fine cursor", StoneUi.Amber, outerPad, _cy + 58f * _s - 8f, leftW, HorizontalAlignment.Right);

        // Right column callouts (6 rows, color-matched to Xbox face buttons, zero crossed lines)
        AddCallout("RB", "RB", "Context menu toggle / Tabs", StoneUi.Amber, rightX, _cy - 84f * _s - 8f, rightW, HorizontalAlignment.Left);
        AddCallout("Y", "Y", "Map / Right-click", ColYText, rightX, _cy - 50f * _s - 8f, rightW, HorizontalAlignment.Left);
        AddCallout("B", "B", "Cancel / Back", ColBText, rightX, _cy - 18f * _s - 8f, rightW, HorizontalAlignment.Left);
        AddCallout("A", "A", "Interact / Select", ColAText, rightX, _cy + 14f * _s - 8f, rightW, HorizontalAlignment.Left);
        AddCallout("X", "X", "Inventory / Pick & Drop", ColXText, rightX, _cy + 48f * _s - 8f, rightW, HorizontalAlignment.Left);
        AddCallout("RS", "RS · R3", "Look & Scroll · Quick double-click", StoneUi.Amber, rightX, _cy + 84f * _s - 8f, rightW, HorizontalAlignment.Left);
    }

    private static void AddCubic(List<Vector2> dst, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, int steps, bool includeStart)
    {
        for (int i = includeStart ? 0 : 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            float u = 1f - t;
            dst.Add(u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3);
        }
    }

    private Vector2[] BuildBodyPolygon(float inset = 0f, Vector2 offset = default)
    {
        float k = 1f - inset;
        var right = new List<Vector2>(40);
        AddCubic(right, new(0f, -68f), new(44f, -68f), new(86f, -66f), new(106f, -42f), 10, includeStart: true);
        AddCubic(right, new(106f, -42f), new(124f, -18f), new(132f, 34f), new(122f, 82f), 10, includeStart: false);
        AddCubic(right, new(122f, 82f), new(116f, 102f), new(96f, 110f), new(82f, 100f), 8, includeStart: false);
        AddCubic(right, new(82f, 100f), new(66f, 88f), new(52f, 60f), new(0f, 60f), 10, includeStart: false);

        var full = new Vector2[right.Count * 2 - 2];
        int idx = 0;
        for (int i = 0; i < right.Count; i++)
            full[idx++] = Pt(right[i].X * k, right[i].Y * k) + offset;
        for (int i = right.Count - 2; i >= 1; i--)
            full[idx++] = Pt(-right[i].X * k, right[i].Y * k) + offset;
        return full;
    }

    private Vector2[] ClosedLoop(Vector2[] poly)
    {
        var loop = new Vector2[poly.Length + 1];
        Array.Copy(poly, loop, poly.Length);
        loop[poly.Length] = poly[0];
        return loop;
    }

    private void DrawCenteredText(Font font, Vector2 center, string text, int fontSize, Color color)
    {
        var sz = font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
        float asc = font.GetAscent(fontSize);
        float dsc = font.GetDescent(fontSize);
        DrawString(font, new Vector2(center.X - sz.X * 0.5f, center.Y + (asc - dsc) * 0.5f), text, HorizontalAlignment.Left, -1, fontSize, color);
    }

    private void DrawTrigger(float sign, Font font)
    {
        Vector2[] trig =
        [
            Pt(sign * 56f, -66f),
            Pt(sign * 60f, -88f),
            Pt(sign * 84f, -88f),
            Pt(sign * 92f, -62f)
        ];
        DrawColoredPolygon(trig, new Color("#252720"));
        DrawPolyline(ClosedLoop(trig), new Color("#7f806c"), 1.3f, true);
        DrawLine(Pt(sign * 61f, -86.5f), Pt(sign * 83f, -86.5f), new Color(StoneUi.Brass.R, StoneUi.Brass.G, StoneUi.Brass.B, 0.55f), 1.3f, true);
        DrawCenteredText(font, Pt(sign * 73f, -77f), sign < 0 ? "LT" : "RT", Math.Max(8, Mathf.RoundToInt(9 * _s)), StoneUi.Muted);
    }

    private void DrawBumper(float sign, Font font)
    {
        Vector2[] bump =
        [
            Pt(sign * 49f, -72f),
            Pt(sign * 77f, -70f),
            Pt(sign * 103f, -56f),
            Pt(sign * 97f, -46f),
            Pt(sign * 73f, -58f),
            Pt(sign * 49f, -60f)
        ];
        DrawColoredPolygon(bump, new Color("#474a3d"));
        DrawPolyline(ClosedLoop(bump), StoneUi.BevelHi, 1.35f, true);
        DrawCenteredText(font, Pt(sign * 73f, -63f), sign < 0 ? "LB" : "RB", Math.Max(8, Mathf.RoundToInt(9 * _s)), StoneUi.Ivory);
    }

    private void DrawStick(Vector2 center, string label, Font font)
    {
        float rOuter = 20.5f * _s;
        float rCap = 15.5f * _s;
        float rInner = 10.5f * _s;
        DrawCircle(center, rOuter, new Color("#20221c"));
        DrawArc(center, rOuter, 0, Mathf.Tau, 32, new Color("#656757"), 1.2f, true);
        DrawCircle(center, rCap, new Color("#414438"));
        DrawArc(center, rCap, 0, Mathf.Tau, 32, StoneUi.Brass, 1.4f, true);
        DrawCircle(center, rInner, new Color("#2f3229"));
        DrawArc(center, rInner, 0, Mathf.Tau, 24, new Color("#595b4c"), 1.0f, true);
        DrawCenteredText(font, center, label, Math.Max(8, Mathf.RoundToInt(9.5f * _s)), StoneUi.Ivory);
    }

    private void DrawDPad(Vector2 center)
    {
        float dishR = 19.5f * _s;
        float arm = 15.5f * _s;
        float halfW = 5.2f * _s;
        DrawCircle(center, dishR, new Color("#22241e"));
        DrawArc(center, dishR, 0, Mathf.Tau, 32, new Color("#5b5d4e"), 1.2f, true);

        var fill = new Color("#484b3e");
        var rim = StoneUi.BevelHi;
        DrawRect(new Rect2(center.X - arm, center.Y - halfW, arm * 2f, halfW * 2f), fill);
        DrawRect(new Rect2(center.X - halfW, center.Y - arm, halfW * 2f, arm * 2f), fill);
        Vector2[] crossOutline =
        [
            new(center.X - halfW, center.Y - arm), new(center.X + halfW, center.Y - arm),
            new(center.X + halfW, center.Y - halfW), new(center.X + arm, center.Y - halfW),
            new(center.X + arm, center.Y + halfW), new(center.X + halfW, center.Y + halfW),
            new(center.X + halfW, center.Y + arm), new(center.X - halfW, center.Y + arm),
            new(center.X - halfW, center.Y + halfW), new(center.X - arm, center.Y + halfW),
            new(center.X - arm, center.Y - halfW), new(center.X - halfW, center.Y - halfW),
            new(center.X - halfW, center.Y - arm)
        ];
        DrawPolyline(crossOutline, rim, 1.2f, true);
        DrawCircle(center, 3.2f * _s, new Color("#34372d"));
    }

    private void DrawFaceButton(Vector2 center, string letter, Color fill, Color ring, Color textColor, Font font)
    {
        float r = 10.2f * _s;
        DrawCircle(center + new Vector2(0, 1.2f * _s), r, new Color(0, 0, 0, 0.35f));
        DrawCircle(center, r, fill);
        DrawArc(center, r, 0, Mathf.Tau, 28, ring, 1.8f, true);
        DrawCenteredText(font, center, letter, Math.Max(9, Mathf.RoundToInt(11f * _s)), textColor);
    }

    private void DrawLeader(Color lineColor, Color dotColor, params Vector2[] points)
    {
        if (points.Length < 2) return;
        DrawPolyline(points, lineColor, 1.25f, true);
        DrawCircle(points[0], 2.5f * _s, dotColor);
    }

    public override void _Draw()
    {
        var font = GetThemeFont("font", "Label") ?? ThemeDB.FallbackFont;

        // 1. Triggers behind shoulders
        DrawTrigger(-1f, font);
        DrawTrigger(1f, font);

        // 2. Controller shadow, sculpted Dusk Stone body & faceplate bevel
        var shadow = BuildBodyPolygon(0f, new Vector2(0f, 5f * _s));
        DrawColoredPolygon(shadow, new Color(0f, 0f, 0f, 0.34f));

        var bodyPoly = BuildBodyPolygon();
        DrawColoredPolygon(bodyPoly, new Color("#35382f"));

        var innerFace = BuildBodyPolygon(0.055f, new Vector2(0f, -1f * _s));
        DrawColoredPolygon(innerFace, new Color("#3d4036"));
        DrawPolyline(ClosedLoop(bodyPoly), new Color("#91927d"), 1.8f, true);
        DrawPolyline(ClosedLoop(innerFace), new Color(StoneUi.Brass.R, StoneUi.Brass.G, StoneUi.Brass.B, 0.22f), 1.0f, true);

        // 3. Curved Bumpers on shoulders
        DrawBumper(-1f, font);
        DrawBumper(1f, font);

        // 4. Central Ambermoon Home Medallion
        var home = Pt(0f, -46f);
        DrawCircle(home, 12.5f * _s, new Color("#252720"));
        DrawArc(home, 12.5f * _s, 0, Mathf.Tau, 28, StoneUi.Brass, 1.4f, true);
        DrawArc(home, 7.5f * _s, -Mathf.Pi * 0.72f, Mathf.Pi * 0.72f, 20, StoneUi.Amber, 1.7f, true);
        DrawCircle(home + new Vector2(1.5f * _s, 0f), 2.3f * _s, new Color(StoneUi.Amber.R, StoneUi.Amber.G, StoneUi.Amber.B, 0.55f));

        // 5. Back (View) & Start (Menu) center buttons
        var backPos = Pt(-26f, -24f);
        var startPos = Pt(26f, -24f);
        float pillR = 7.5f * _s;
        foreach (var p in new[] { backPos, startPos })
        {
            DrawCircle(p, pillR, new Color("#282b23"));
            DrawArc(p, pillR, 0, Mathf.Tau, 24, StoneUi.BevelHi, 1.2f, true);
        }
        // Miniature overlapping squares on Back
        float u = 2.6f * _s;
        DrawRect(new Rect2(backPos.X - u * 1.15f, backPos.Y - u * 1.0f, u * 1.5f, u * 1.3f), StoneUi.Ivory, false, 1.0f);
        DrawRect(new Rect2(backPos.X - u * 0.35f, backPos.Y - u * 0.3f, u * 1.5f, u * 1.3f), StoneUi.Ivory, false, 1.0f);
        // Miniature 3 menu lines on Start
        for (int i = -1; i <= 1; i++)
            DrawLine(new Vector2(startPos.X - u * 1.3f, startPos.Y + i * u * 0.9f),
                new Vector2(startPos.X + u * 1.3f, startPos.Y + i * u * 0.9f), StoneUi.Ivory, 1.15f, true);

        // 6. Asymmetric Sticks (Upper-Left LS, Lower-Right RS) & Lower-Left D-Pad
        DrawStick(Pt(-72f, -15f), "LS", font);
        DrawDPad(Pt(-40f, 38f));
        DrawStick(Pt(38f, 38f), "RS", font);

        // 7. Upper-Right Xbox Face Buttons (Y / X / B / A)
        DrawFaceButton(Pt(74f, -40f), "Y", ColYFill, ColYRing, ColYText, font);
        DrawFaceButton(Pt(53f, -19f), "X", ColXFill, ColXRing, ColXText, font);
        DrawFaceButton(Pt(95f, -19f), "B", ColBFill, ColBRing, ColBText, font);
        DrawFaceButton(Pt(74f, 2f), "A", ColAFill, ColARing, ColAText, font);

        // 8. Clean, non-crossing thin brass leader lines from every button to its callout
        var brassLine = new Color(StoneUi.Brass.R, StoneUi.Brass.G, StoneUi.Brass.B, 0.72f);
        var brassDot = StoneUi.Amber;

        // Top-Center: Back & Start
        DrawLeader(brassLine, brassDot, Pt(-26f, -31.5f), new Vector2(_cx - 26f * _s, _topCalloutMidY), new Vector2(_cx - 32f * _s, _topCalloutMidY));
        DrawLeader(brassLine, brassDot, Pt(26f, -31.5f), new Vector2(_cx + 26f * _s, _topCalloutMidY), new Vector2(_cx + 32f * _s, _topCalloutMidY));

        // Left side: LT / RT, LB, LS · L3, D-Pad
        DrawLeader(brassLine, brassDot, Pt(-88f, -80f), Pt(-114f, -84f), new Vector2(_leftEdge - 4f, _cy - 84f * _s));
        DrawLeader(brassLine, brassDot, Pt(-96f, -54f), Pt(-118f, -40f), new Vector2(_leftEdge - 4f, _cy - 40f * _s));
        DrawLeader(brassLine, brassDot, Pt(-92.5f, -15f), Pt(-116f, 8f), new Vector2(_leftEdge - 4f, _cy + 8f * _s));
        DrawLeader(brassLine, brassDot, Pt(-59.5f, 38f), Pt(-112f, 58f), new Vector2(_leftEdge - 4f, _cy + 58f * _s));

        // Right side: RB, Y, B, A, X (routed cleanly under A & above RS), RS · R3
        DrawLeader(brassLine, brassDot, Pt(96f, -54f), Pt(118f, -84f), new Vector2(_rightEdge + 4f, _cy - 84f * _s));
        DrawLeader(new Color(ColYRing.R, ColYRing.G, ColYRing.B, 0.78f), ColYText,
            Pt(84.2f, -42f), Pt(114f, -50f), new Vector2(_rightEdge + 4f, _cy - 50f * _s));
        DrawLeader(new Color(ColBRing.R, ColBRing.G, ColBRing.B, 0.78f), ColBText,
            Pt(105.2f, -19f), new Vector2(_rightEdge + 4f, _cy - 18f * _s));
        DrawLeader(new Color(ColARing.R, ColARing.G, ColARing.B, 0.78f), ColAText,
            Pt(84.2f, 2f), Pt(102f, 14f), new Vector2(_rightEdge + 4f, _cy + 14f * _s));
        DrawLeader(new Color(ColXRing.R, ColXRing.G, ColXRing.B, 0.78f), ColXText,
            Pt(53f, -8.8f), Pt(53f, 20f), Pt(114f, 20f), Pt(129f, 48f), new Vector2(_rightEdge + 4f, _cy + 48f * _s));
        DrawLeader(brassLine, brassDot, Pt(53f, 52f), Pt(112f, 84f), new Vector2(_rightEdge + 4f, _cy + 84f * _s));
    }
}
