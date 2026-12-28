using System;
using System.IO;
using Godot;
using static Interface;

internal sealed partial class TitleMenu(ExplorerPreferences preferences,Func<TitleMenu,NativeSlot?,HeroAppearance?,bool> start) : Control
{
    const string Panorama = "res://art/title/lyramion.png";
    const int MenuSong = 35;
    internal const float MusicLevelDb = -12;
    internal const string ProjectRepoLabel = "github.com/A5Projects/Ambermoon-Godot-Remake";
    internal const string ProjectRepoUrl = "https://github.com/A5Projects/Ambermoon-Godot-Remake";

    readonly ExpeditionAudio _sound = new() { Name="TitleAudio",MusicTrimDb=MusicLevelDb };
    Control _page = null!;
    Label _status = null!;
    VideoStreamPlayer? _intro;
    Func<bool>? _subEscape;
    UpdateCheckResult? _lastUpdateResult;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        GetWindow().Title="Ambermoon";
        Input.MouseMode=Input.MouseModeEnum.Visible;
        var ocean=new ColorRect{Color=new("#182b4b"),MouseFilter=MouseFilterEnum.Ignore};
        AddChild(ocean);
        ocean.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var map=Picture(this,Panorama,0,0,960,600);
        map.Name="LyramionPanorama";
        map.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var shade=new ColorRect{Color=new Color(.025f,.036f,.07f,.13f),MouseFilter=MouseFilterEnum.Ignore};
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        AddChild(_sound);
        var window = GetWindow();
        preferences.ApplyDisplay(window, menuContext: true, unfocused: !window.HasFocus());
        window.FocusEntered += OnTitleFocusChanged;
        window.FocusExited += OnTitleFocusChanged;
        preferences.ApplyVolume();
        _sound.PlaySong(MenuSong);
        Home();
    }

    private void OnTitleFocusChanged()
    {
        ExplorerPreferences.InvalidateDisplayRefreshRate();
        var window = GetWindow();
        if (window.HasFocus()) preferences.PacingGuard.NotifyTransition(1.0);
        preferences.ApplyFrameRate(menuContext: true, unfocused: !window.HasFocus());
    }

    public override void _Process(double delta) =>
        preferences.SampleFramePacing(GetWindow(), menuContext: true);

    public override void _ExitTree()
    {
        if (GetWindow() is { } window)
        {
            window.FocusEntered -= OnTitleFocusChanged;
            window.FocusExited -= OnTitleFocusChanged;
        }
    }

    Control Page(string name,bool fullScreen=false)
    {
        _subEscape=null;
        if (GodotObject.IsInstanceValid(_page)) { RemoveChild(_page); _page.QueueFree(); }
        _page=new Control{Name=name,MouseFilter=MouseFilterEnum.Ignore};
        AddChild(_page);
        if (fullScreen)
        {
            _page.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            return _page;
        }
        _page.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        _page.OffsetLeft=-480; _page.OffsetRight=480;
        _page.OffsetTop=-300; _page.OffsetBottom=300;
        return _page;
    }

    void Home()
    {
        var page=Page("TitleHome",fullScreen:true);
        NativeSlot? last=null;
        string problem="";
        try { last=PortableSaves.Latest(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException or InvalidOperationException or OverflowException)
        { problem=GameText.T("Could not load this journey"); }

        var serifFont=new SystemFont { FontNames=new[] { "Georgia","DejaVu Serif","serif" } };
        var stack=new Control { Name="TitleMenuStack",MouseFilter=MouseFilterEnum.Ignore };
        page.AddChild(stack);
        stack.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        const int stackW=780, stackH=540;
        stack.OffsetLeft=-stackW/2; stack.OffsetRight=stackW/2;
        stack.OffsetTop=-stackH/2; stack.OffsetBottom=stackH/2;

        var title=Put(stack,new Label
        {
            Text="Ambermoon",
            HorizontalAlignment=HorizontalAlignment.Center,
            VerticalAlignment=VerticalAlignment.Center,
            MouseFilter=MouseFilterEnum.Ignore
        },0,18,stackW,94);
        title.AddThemeFontOverride("font",serifFont);
        title.AddThemeFontSizeOverride("font_size",72);
        title.AddThemeColorOverride("font_color",new Color("#fae5b4"));
        title.AddThemeColorOverride("font_outline_color",new Color(.02f,.03f,.06f,.88f));
        title.AddThemeConstantOverride("outline_size",4);
        title.AddThemeColorOverride("font_shadow_color",new Color(.01f,.02f,.05f,.94f));
        title.AddThemeConstantOverride("shadow_offset_x",2);
        title.AddThemeConstantOverride("shadow_offset_y",4);
        title.AddThemeConstantOverride("shadow_outline_size",6);

        int entryCount=last!=null ? 6 : 5;
        const int menuFontSize=36, rowStep=56, btnH=50;
        int startY=last!=null ? 142 : 168;
        var normalInk=new Color("#f8f4ea");
        var activeInk=StoneUi.Amber;
        var normalOutline=new Color(.02f,.03f,.06f,.86f);
        var activeOutline=new Color(.06f,.04f,.01f,.94f);
        var transparent=new Color(0,0,0,0);

        int row=0;
        Button? first=null;
        void Entry(string name,string caption,Action action)
        {
            string upper=GameText.T(caption).ToUpper(GameText.Culture);
            float textW=serifFont.GetStringSize(upper,HorizontalAlignment.Center,-1,menuFontSize).X;
            int bw=Math.Clamp(Mathf.CeilToInt(textW)+56,220,stackW-20);
            int bx=(stackW-bw)/2;
            int by=startY+row++*rowStep;

            var button=Put(stack,new Button
            {
                Name=name,
                Text=upper,
                ClipText=true,
                FocusMode=FocusModeEnum.All,
                MouseDefaultCursorShape=CursorShape.PointingHand
            },bx,by,bw,btnH);
            button.AddThemeStyleboxOverride("normal",StoneUi.EmptyStyle);
            button.AddThemeStyleboxOverride("hover",StoneUi.EmptyStyle);
            button.AddThemeStyleboxOverride("pressed",StoneUi.EmptyStyle);
            button.AddThemeStyleboxOverride("focus",StoneUi.EmptyStyle);
            button.AddThemeStyleboxOverride("disabled",StoneUi.EmptyStyle);
            button.AddThemeColorOverride("font_color",transparent);
            button.AddThemeColorOverride("font_hover_color",transparent);
            button.AddThemeColorOverride("font_pressed_color",transparent);
            button.AddThemeColorOverride("font_focus_color",transparent);
            button.AddThemeColorOverride("font_disabled_color",transparent);
            button.Pressed+=action;

            var label=new Label
            {
                Name="Caption",
                Text=upper,
                HorizontalAlignment=HorizontalAlignment.Center,
                VerticalAlignment=VerticalAlignment.Center,
                MouseFilter=MouseFilterEnum.Ignore
            };
            button.AddChild(label);
            label.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            label.AddThemeFontOverride("font",serifFont);
            label.AddThemeFontSizeOverride("font_size",menuFontSize);
            label.AddThemeConstantOverride("outline_size",3);
            label.AddThemeColorOverride("font_shadow_color",new Color(.01f,.02f,.05f,.94f));
            label.AddThemeConstantOverride("shadow_offset_x",2);
            label.AddThemeConstantOverride("shadow_offset_y",3);
            label.AddThemeConstantOverride("shadow_outline_size",5);

            bool hovered=false, focused=false, pressed=false;
            void SyncTint()
            {
                bool active=hovered || focused || pressed;
                label.AddThemeColorOverride("font_color",active ? activeInk : normalInk);
                label.AddThemeColorOverride("font_outline_color",active ? activeOutline : normalOutline);
                label.AddThemeConstantOverride("shadow_offset_y",active ? 4 : 3);
            }
            button.MouseEntered+=()=>{ hovered=true; SyncTint(); };
            button.MouseExited+=()=>{ hovered=false; SyncTint(); };
            button.FocusEntered+=()=>{ focused=true; SyncTint(); };
            button.FocusExited+=()=>{ focused=false; SyncTint(); };
            button.ButtonDown+=()=>{ pressed=true; SyncTint(); };
            button.ButtonUp+=()=>{ pressed=false; SyncTint(); };
            SyncTint();
            first??=button;
        }
        if (last!=null) Entry("TitleContinue","Continue journey",()=>Launch(last));
        Entry("TitleNewQuest","Start new quest",OpenCharacterCreation);
        Entry("TitleLoad","Load journey",()=>OpenLoad(last==null));
        Entry("TitleIntro","View intro",OpenIntro);
        Entry("TitleOptions","Settings",OpenSettings);
        Entry("TitleQuit","Quit",()=>GetTree().Quit());

        int statusY=Math.Min(stackH-32,startY+entryCount*rowStep+12);
        _status=Put(stack,new Label
        {
            Text=problem,
            HorizontalAlignment=HorizontalAlignment.Center,
            VerticalAlignment=VerticalAlignment.Center,
            MouseFilter=MouseFilterEnum.Ignore
        },20,statusY,stackW-40,28);
        _status.AddThemeFontSizeOverride("font_size",15);
        _status.AddThemeColorOverride("font_color",StoneUi.Amber);
        _status.AddThemeColorOverride("font_outline_color",normalOutline);
        _status.AddThemeConstantOverride("outline_size",2);
        _status.AddThemeColorOverride("font_shadow_color",new Color(.01f,.02f,.05f,.92f));
        _status.AddThemeConstantOverride("shadow_offset_x",1);
        _status.AddThemeConstantOverride("shadow_offset_y",2);
        _status.AddThemeConstantOverride("shadow_outline_size",3);

        // Small unobtrusive bottom-right GitHub link floating cleanly over the panorama
        const int repoFontSize=12;
        var repoBtn=new Button
        {
            Name="TitleGithubLink",
            Text=ProjectRepoLabel,
            ClipText=true,
            FocusMode=FocusModeEnum.None,
            MouseDefaultCursorShape=CursorShape.PointingHand,
            TooltipText=ProjectRepoUrl
        };
        page.AddChild(repoBtn);
        repoBtn.AddThemeFontSizeOverride("font_size",repoFontSize);
        repoBtn.AddThemeStyleboxOverride("normal",StoneUi.EmptyStyle);
        repoBtn.AddThemeStyleboxOverride("hover",StoneUi.EmptyStyle);
        repoBtn.AddThemeStyleboxOverride("pressed",StoneUi.EmptyStyle);
        repoBtn.AddThemeStyleboxOverride("focus",StoneUi.EmptyStyle);
        repoBtn.AddThemeColorOverride("font_color",transparent);
        repoBtn.AddThemeColorOverride("font_hover_color",transparent);
        repoBtn.AddThemeColorOverride("font_pressed_color",transparent);
        repoBtn.Pressed+=()=>OS.ShellOpen(ProjectRepoUrl);

        var repoLbl=new Label
        {
            Text=ProjectRepoLabel,
            HorizontalAlignment=HorizontalAlignment.Right,
            VerticalAlignment=VerticalAlignment.Center,
            MouseFilter=MouseFilterEnum.Ignore
        };
        repoBtn.AddChild(repoLbl);
        repoLbl.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        repoLbl.AddThemeFontSizeOverride("font_size",repoFontSize);
        int linkW=Math.Max(310,Mathf.CeilToInt(repoLbl.GetThemeFont("font").GetStringSize(ProjectRepoLabel,HorizontalAlignment.Left,-1,repoFontSize).X)+24);
        repoBtn.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        repoBtn.OffsetLeft=-linkW-14; repoBtn.OffsetRight=-14;
        repoBtn.OffsetTop=-30; repoBtn.OffsetBottom=-6;
        var repoNormalInk=new Color(.96f,.94f,.88f,.92f);
        repoLbl.AddThemeColorOverride("font_color",repoNormalInk);
        repoLbl.AddThemeColorOverride("font_outline_color",new Color(.02f,.03f,.06f,.88f));
        repoLbl.AddThemeConstantOverride("outline_size",2);
        repoLbl.AddThemeColorOverride("font_shadow_color",new Color(.01f,.02f,.05f,.94f));
        repoLbl.AddThemeConstantOverride("shadow_offset_x",1);
        repoLbl.AddThemeConstantOverride("shadow_offset_y",2);
        repoLbl.AddThemeConstantOverride("shadow_outline_size",3);
        repoBtn.MouseEntered+=()=>repoLbl.AddThemeColorOverride("font_color",StoneUi.Amber);
        repoBtn.MouseExited+=()=>repoLbl.AddThemeColorOverride("font_color",repoNormalInk);

        // Unobtrusive bottom-left version + strictly manual "Check for updates" bar (boxless, matching bottom-right link)
        var updateRow=new HBoxContainer
        {
            Name="TitleUpdateBar",
            MouseFilter=MouseFilterEnum.Ignore
        };
        updateRow.AddThemeConstantOverride("separation",8);
        page.AddChild(updateRow);
        updateRow.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft);
        updateRow.OffsetLeft=14; updateRow.OffsetRight=604;
        updateRow.OffsetTop=-30; updateRow.OffsetBottom=-6;

        void StyleTitleShadowLabel(Label lbl,Color ink)
        {
            lbl.AddThemeFontSizeOverride("font_size",repoFontSize);
            lbl.AddThemeColorOverride("font_color",ink);
            lbl.AddThemeColorOverride("font_outline_color",new Color(.02f,.03f,.06f,.88f));
            lbl.AddThemeConstantOverride("outline_size",2);
            lbl.AddThemeColorOverride("font_shadow_color",new Color(.01f,.02f,.05f,.94f));
            lbl.AddThemeConstantOverride("shadow_offset_x",1);
            lbl.AddThemeConstantOverride("shadow_offset_y",2);
            lbl.AddThemeConstantOverride("shadow_outline_size",3);
        }

        var versionInk=new Color(.88f,.86f,.78f,.84f);
        var verLbl=new Label
        {
            Name="TitleVersionLabel",
            Text=UpdateChecker.CurrentVersionLabel,
            VerticalAlignment=VerticalAlignment.Center,
            MouseFilter=MouseFilterEnum.Ignore
        };
        StyleTitleShadowLabel(verLbl,versionInk);
        updateRow.AddChild(verLbl);

        var dotLbl=new Label
        {
            Text="·",
            VerticalAlignment=VerticalAlignment.Center,
            MouseFilter=MouseFilterEnum.Ignore
        };
        StyleTitleShadowLabel(dotLbl,versionInk);
        updateRow.AddChild(dotLbl);

        var checkBtn=new Button
        {
            Name="TitleCheckUpdates",
            Text=GameText.T("Check for updates"),
            FocusMode=FocusModeEnum.None,
            MouseDefaultCursorShape=CursorShape.PointingHand,
            TooltipText=GameText.T("Check GitHub for a newer release")
        };
        checkBtn.AddThemeFontSizeOverride("font_size",repoFontSize);
        checkBtn.AddThemeStyleboxOverride("normal",StoneUi.EmptyStyle);
        checkBtn.AddThemeStyleboxOverride("hover",StoneUi.EmptyStyle);
        checkBtn.AddThemeStyleboxOverride("pressed",StoneUi.EmptyStyle);
        checkBtn.AddThemeStyleboxOverride("focus",StoneUi.EmptyStyle);
        checkBtn.AddThemeStyleboxOverride("disabled",StoneUi.EmptyStyle);
        checkBtn.AddThemeColorOverride("font_color",transparent);
        checkBtn.AddThemeColorOverride("font_hover_color",transparent);
        checkBtn.AddThemeColorOverride("font_pressed_color",transparent);
        checkBtn.AddThemeColorOverride("font_focus_color",transparent);
        checkBtn.AddThemeColorOverride("font_disabled_color",transparent);
        updateRow.AddChild(checkBtn);

        var checkLbl=new Label
        {
            Text=checkBtn.Text,
            VerticalAlignment=VerticalAlignment.Center,
            MouseFilter=MouseFilterEnum.Ignore
        };
        StyleTitleShadowLabel(checkLbl,repoNormalInk);
        checkBtn.AddChild(checkLbl);
        checkLbl.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        bool checkHover=false;
        void SyncCheckTint() => checkLbl.AddThemeColorOverride("font_color",
            checkBtn.Disabled ? versionInk : checkHover ? StoneUi.Amber : repoNormalInk);
        checkBtn.MouseEntered+=()=>{ checkHover=true; SyncCheckTint(); };
        checkBtn.MouseExited+=()=>{ checkHover=false; SyncCheckTint(); };

        var statusSep=new Label
        {
            Text="·",
            VerticalAlignment=VerticalAlignment.Center,
            Visible=false,
            MouseFilter=MouseFilterEnum.Ignore
        };
        StyleTitleShadowLabel(statusSep,versionInk);
        updateRow.AddChild(statusSep);

        var statusBtn=new Button
        {
            Name="TitleUpdateStatus",
            Text="",
            Visible=false,
            Disabled=true,
            FocusMode=FocusModeEnum.None,
            MouseDefaultCursorShape=CursorShape.Arrow
        };
        statusBtn.AddThemeFontSizeOverride("font_size",repoFontSize);
        statusBtn.AddThemeStyleboxOverride("normal",StoneUi.EmptyStyle);
        statusBtn.AddThemeStyleboxOverride("hover",StoneUi.EmptyStyle);
        statusBtn.AddThemeStyleboxOverride("pressed",StoneUi.EmptyStyle);
        statusBtn.AddThemeStyleboxOverride("focus",StoneUi.EmptyStyle);
        statusBtn.AddThemeStyleboxOverride("disabled",StoneUi.EmptyStyle);
        statusBtn.AddThemeColorOverride("font_color",transparent);
        statusBtn.AddThemeColorOverride("font_hover_color",transparent);
        statusBtn.AddThemeColorOverride("font_pressed_color",transparent);
        statusBtn.AddThemeColorOverride("font_focus_color",transparent);
        statusBtn.AddThemeColorOverride("font_disabled_color",transparent);
        updateRow.AddChild(statusBtn);

        var statusLbl=new Label
        {
            Text="",
            VerticalAlignment=VerticalAlignment.Center,
            MouseFilter=MouseFilterEnum.Ignore
        };
        StyleTitleShadowLabel(statusLbl,StoneUi.Good);
        statusBtn.AddChild(statusLbl);
        statusLbl.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        string openReleaseUrl="";
        Color statusBaseColor=StoneUi.Good;
        statusBtn.MouseEntered+=()=>{ if (!statusBtn.Disabled) statusLbl.AddThemeColorOverride("font_color",new Color("#fff4d2")); };
        statusBtn.MouseExited+=()=>statusLbl.AddThemeColorOverride("font_color",statusBaseColor);
        statusBtn.Pressed+=()=>{ if (!string.IsNullOrEmpty(openReleaseUrl)) UpdateChecker.OpenReleaseUrl(openReleaseUrl); };

        void ApplyTitleUpdateState(UpdateCheckResult? result,bool checking)
        {
            if (!GodotObject.IsInstanceValid(checkBtn) || !GodotObject.IsInstanceValid(statusBtn)) return;
            checkBtn.Disabled=checking;
            checkBtn.MouseDefaultCursorShape=checking ? CursorShape.Arrow : CursorShape.PointingHand;
            string btnText=checking ? GameText.T("Checking…") : GameText.T("Check for updates");
            checkBtn.Text=btnText;
            checkLbl.Text=btnText;
            SyncCheckTint();

            if (checking || result==null)
            {
                statusSep.Visible=false;
                statusBtn.Visible=false;
                statusBtn.Disabled=true;
                openReleaseUrl="";
                return;
            }

            statusSep.Visible=true;
            statusBtn.Visible=true;
            if (result.Status==UpdateStatus.UpdateAvailable)
            {
                string msg=GameText.F($"Update available: {result.LatestTag} — Open");
                statusBtn.Text=msg;
                statusLbl.Text=msg;
                statusBtn.Disabled=false;
                statusBtn.MouseDefaultCursorShape=CursorShape.PointingHand;
                statusBtn.TooltipText=GameText.F($"Open release {result.LatestTag} on GitHub");
                openReleaseUrl=result.ReleaseUrl;
                statusBaseColor=StoneUi.Amber;
            }
            else if (result.Status==UpdateStatus.UpToDate)
            {
                string msg=GameText.F($"Up to date (v{UpdateChecker.CurrentVersion})");
                statusBtn.Text=msg;
                statusLbl.Text=msg;
                statusBtn.Disabled=true;
                statusBtn.MouseDefaultCursorShape=CursorShape.Arrow;
                statusBtn.TooltipText="";
                openReleaseUrl="";
                statusBaseColor=StoneUi.Good;
            }
            else
            {
                string msg=GameText.T("Could not check for updates");
                statusBtn.Text=msg;
                statusLbl.Text=msg;
                statusBtn.Disabled=true;
                statusBtn.MouseDefaultCursorShape=CursorShape.Arrow;
                statusBtn.TooltipText="";
                openReleaseUrl="";
                statusBaseColor=new Color("#e0b868");
            }
            statusLbl.AddThemeColorOverride("font_color",statusBaseColor);
        }

        ApplyTitleUpdateState(_lastUpdateResult,UpdateChecker.IsChecking);
        checkBtn.Pressed+=()=>
        {
            if (UpdateChecker.IsChecking) return;
            ApplyTitleUpdateState(null,checking:true);
            UpdateChecker.CheckAsync(page,res=>
            {
                _lastUpdateResult=res;
                ApplyTitleUpdateState(res,checking:false);
            });
        };

        first?.CallDeferred(Control.MethodName.GrabFocus);
    }

    void OpenIntro()
    {
        string path=GameText.German ? "res://art/title/intro-de.ogv" : "res://art/title/intro-en.ogv";
        var stream=GD.Load<VideoStream>(path);
        if (stream==null)
        {
            _status.Text=GameText.T("The intro could not be played.");
            return;
        }

        var page=Page("TitleIntroPage",fullScreen:true);
        var black=new ColorRect{Color=Colors.Black,MouseFilter=MouseFilterEnum.Ignore};
        page.AddChild(black);
        black.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var frame=new AspectRatioContainer{Ratio=1.6f,MouseFilter=MouseFilterEnum.Ignore};
        page.AddChild(frame);
        frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var player=_intro=new VideoStreamPlayer {
            Name="OriginalIntro",Stream=stream,Expand=true,TextureFilter=TextureFilterEnum.Nearest,
            MouseFilter=MouseFilterEnum.Ignore,Bus=ExpeditionAudio.MusicBus,VolumeDb=MusicLevelDb
        };
        frame.AddChild(player);
        var skip = StoneUi.BarButton(page, "Skip intro   Esc", 0, 0, 224, 34, CloseIntro,
            name: "SkipIntro", fontSize: 13);
        skip.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        skip.OffsetLeft = -236; skip.OffsetRight = -12;
        skip.OffsetTop = -46; skip.OffsetBottom = -12;
        player.Finished+=CloseIntro;
        _sound.StopMusic();
        player.Play();
        if (!player.IsPlaying())
        {
            CloseIntro();
            _status.Text=GameText.T("The intro could not be played.");
        }
    }

    void CloseIntro()
    {
        if (_intro==null) return;
        var player=_intro;
        _intro=null;
        player.Finished-=CloseIntro;
        player.Stop();
        Home();
        _sound.PlaySong(MenuSong);
    }

    public override void _Input(InputEvent input)
    {
        if (KeybindCapture.Handle(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (input is InputEventKey { Keycode: Key.Escape, Pressed: true, Echo: false })
        {
            if (_subEscape?.Invoke() == true)
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (_intro != null)
            {
                GetViewport().SetInputAsHandled();
                CloseIntro();
            }
        }
    }

    bool Launch(NativeSlot? slot,HeroAppearance? hero=null,Action<string>? reportError=null)
    {
        void Report(string msg)
        {
            string text=GameText.T(msg);
            if (reportError!=null) reportError(text);
            else if (GodotObject.IsInstanceValid(_status)) _status.Text=text;
        }
        try
        {
            if (start(this,slot,hero)) return true;
            Report("This saved position or party could not be loaded.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException or InvalidOperationException or OverflowException)
        {
            Report("Could not load this journey");
            GD.PushWarning(e.Message);
        }
        return false;
    }

    void OpenCharacterCreation()
    {
        var page=Page("TitleCharacterPage");
        CharacterCreationPanel.Open(page,preferences,Home,(hero,reportError)=>Launch(null,hero,reportError),
            setSubEscape:fn=>_subEscape=fn);
    }

    void OpenLoad(bool includeOtherLanguage)
    {
        string folder=PortableSaves.Folder;
        if (includeOtherLanguage && Directory.GetParent(folder) is {Exists:true} root) folder=root.FullName;
        var page=Page("TitleLoadPage");
        NativeSaveBrowser.Open(page,folder,true,Home,(slot,_)=>start(this,slot,null),
            setSubEscape:fn=>_subEscape=fn,modalHost:page);
    }

    void OpenSettings()
    {
        Label? status=null;
        var page=Page("TitleSettingsPage");
        var panel=SettingsPanel.Create(page,preferences,_sound,false,
            ()=>preferences.ApplyDisplay(GetWindow(),menuContext:true,unfocused:!GetWindow().HasFocus()),
            message=>status!.Text=GameText.T(message),
            modalHost:page);
        status=StoneUi.Body(panel,"",22,396,680,22,13,StoneUi.Amber,wrap:false,translate:false);
        var back=StoneUi.BarButton(panel,"Return   Esc",528,424,174,38,Home,name:"TitleBack",accent:true,fontSize:13);
        var focusStyle=StoneUi.MakeBarStyle(StoneUi.HoverBg,StoneUi.Amber,false);
        foreach (var child in panel.FindChildren("*","BaseButton",true,false))
        {
            var ctrl=(BaseButton)child;
            ctrl.FocusMode=FocusModeEnum.All;
            if (ctrl is Button btn && btn is not CheckBox)
            {
                btn.AddThemeStyleboxOverride("focus",focusStyle);
                btn.AddThemeColorOverride("font_focus_color",StoneUi.Amber);
            }
        }
        back.CallDeferred(Control.MethodName.GrabFocus);
    }

    public override void _UnhandledKeyInput(InputEvent input)
    {
        if (KeybindCapture.Handle(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (input is not InputEventKey {Pressed:true,Echo:false} key) return;
        if (key.Keycode==Key.Escape && _page.Name!="TitleHome" || key.Keycode==Key.F10 && _page.Name=="TitleSettingsPage") Home();
        else if (key.Keycode==Key.F10 && _page.Name=="TitleHome") OpenSettings();
        else return;
        GetViewport().SetInputAsHandled();
    }
}
