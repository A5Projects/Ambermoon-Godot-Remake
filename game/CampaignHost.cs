using System;
using System.IO;
using System.Linq;
using Godot;

public partial class CampaignHost : Control
{
    internal Expedition? ActiveExpedition { get; private set; }
    private GamepadController? _gamepad;

    public override void _Ready()
    {
        ExplorerPreferences.ApplyStartupCap();
        GameCursor.ApplyDefault();
        MouseFilter=MouseFilterEnum.Ignore;
        GetWindow().Title="Ambermoon";
        _gamepad = new GamepadController { Name = "GamepadController" };
        AddChild(_gamepad);
        var args=OS.GetCmdlineUserArgs();
        string? check=args.FirstOrDefault(arg=>arg.StartsWith("--check=",StringComparison.Ordinal));
        var language=GameText.Parse(args.FirstOrDefault(arg=>arg.StartsWith("--language=",StringComparison.Ordinal))?[11..]);
        if (language is null && (check is null or "--check=advanced-language" or "--check=title"))
            ChooseLanguage(check);
        else Start(language??GameLanguage.English,check,remember:false);
    }

    void ChooseLanguage(string? check)
    {
        var choice = new Control { Name = "LanguageSelection" };
        AddChild(choice);
        choice.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        StoneUi.GapCanvas(choice);

        var centre = new CenterContainer();
        choice.AddChild(centre);
        centre.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        const int pw = 484, ph = 232;
        var frame = new Control { CustomMinimumSize = new(pw, ph) };
        centre.AddChild(frame);
        var panel = StoneUi.Panel(frame, 0, 0, pw, ph, inset: false, brass: true);
        StoneUi.Heading(panel, "Ambermoon", 24, 22, pw - 48, 42, 21, StoneUi.Amber, HorizontalAlignment.Center, translate: false);
        StoneUi.Rule(panel, 24, 72, pw - 48);
        var subWell = StoneUi.Well(panel, 24, 84, pw - 48, 50);
        StoneUi.Body(subWell, "Choose language / Sprache wählen", 10, 0, pw - 68, 50, 15, StoneUi.Ivory,
            wrap: false, translate: false, align: HorizontalAlignment.Center, valign: VerticalAlignment.Center);

        bool preferGerman = GameText.Preferred() == GameLanguage.German;
        var english = StoneUi.BarButton(panel, "English", 24, 154, 210, 52, () => Select(GameLanguage.English),
            name: "English", accent: !preferGerman, fontSize: 16, translate: false);
        var german = StoneUi.BarButton(panel, "Deutsch", 250, 154, 210, 52, () => Select(GameLanguage.German),
            name: "Deutsch", accent: preferGerman, fontSize: 16, translate: false);
        var focusStyle = StoneUi.MakeBarStyle(StoneUi.HoverBg, StoneUi.Amber, false);
        foreach (var btn in new[] { english, german })
        {
            btn.FocusMode = FocusModeEnum.All;
            btn.AddThemeStyleboxOverride("focus", focusStyle);
            btn.AddThemeColorOverride("font_focus_color", StoneUi.Amber);
        }
        var preferred = preferGerman ? german : english;
        preferred.CallDeferred(Control.MethodName.GrabFocus);
#if !RELEASE_PACKAGE
        if (check == "--check=advanced-language") _ = RouteCheck.TestLanguagePicker(this, choice);
        if (check == "--check=title") AddChild(new TitleCheck(this, choice));
#endif

        void Select(GameLanguage selected)
        {
            if (choice.IsQueuedForDeletion()) return;
            choice.QueueFree();
            Start(selected, check, remember: true);
        }
    }

    void Start(GameLanguage language,string? check,bool remember)
    {
        var args=OS.GetCmdlineUserArgs();
        // Historical comparison replays have fixtures recorded in Original 1.22.
        // Every player entry point, including the Reg and Spannenberg shortcuts, uses Advanced.
        bool advanced=language==GameLanguage.German || check is null or "--check=title" || args.Contains("--advanced") ||
            check.StartsWith("--check=advanced-",StringComparison.Ordinal);
        GameText.Select(language,remember);
        CampaignEdition.Select(advanced);
        if (check=="--check=title" || check==null && !args.Contains("--town") && !args.Contains("--reg"))
        {
            ShowTitle();
            return;
        }
        var game=CreateJourney(advanced ? NativeSave.InitialCheckpoint() : null)
            ?? throw new InvalidDataException("Could not start the Advanced campaign at Grandfather’s House.");
#if !RELEASE_PACKAGE
        if (check=="--check=advanced-import") AddChild(new EditionCheck(game));
        else game.StartScenario(check);
#else
        game.StartScenario(check);
#endif
    }

    void ShowTitle()
    {
        var preferences=ExplorerPreferences.ForSession();
        var menu=new TitleMenu(preferences,Enter) {Name="TitleMenu"};
        AddChild(menu);

        bool Enter(TitleMenu menu,NativeSlot? slot,HeroAppearance? hero)
        {
            var state=slot==null
                ? (hero!=null ? NativeSave.InitialCheckpoint() with { HeroAppearance=hero } : NativeSave.InitialCheckpoint())
                : PortableSaves.Read(slot.Directory);
            var game=CreateJourney(state,preferences);
            if (game==null)
            {
                GetWindow().Title="Ambermoon";
                Input.MouseMode=Input.MouseModeEnum.Visible;
                return false;
            }
            RemoveChild(menu);
            menu.QueueFree();
            if (slot!=null) game.RememberLocalSlot(slot);
            game.StartScenario(null);
            return true;
        }
    }

    internal void ReturnToTitle(Expedition game)
    {
        if (ActiveExpedition == game) ActiveExpedition = null;
        game.PrepareReturnToTitle();
        RemoveChild(game);
        game.QueueFree();
        ShowTitle();
    }

    Expedition? CreateJourney(Checkpoint? state,ExplorerPreferences? preferences=null)
    {
        var game=new Expedition { Name="Expedition",AnchorRight=1,AnchorBottom=1,SessionPreferences=preferences };
        AddChild(game);
        bool started=false;
        try
        {
            started=state==null || game.RestoreJourney(state);
            if (started) ActiveExpedition = game;
            return started ? game : null;
        }
        finally
        {
            if (!started)
            {
                if (ActiveExpedition == game) ActiveExpedition = null;
                RemoveChild(game);
                game.QueueFree();
            }
        }
    }

    public override void _ExitTree()
    {
        SceneLighting.OnGiActivated = null;
        StoneUi.Release();
        AutomapIcons.Release();
        InventorySurface.Release();
        GameCursor.Release();
        Expedition.ReleasePartyStyles();
        CombatViewArt.Release();
        WorldAtlas.Close();
        // Drain queued Godot resource finalizers before the native bindings shut down.
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }
}
