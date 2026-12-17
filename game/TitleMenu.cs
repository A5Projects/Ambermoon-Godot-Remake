using System;
using System.IO;
using Godot;
using static Interface;

internal sealed partial class TitleMenu(ExplorerPreferences preferences,Func<TitleMenu,NativeSlot?,bool> start) : Control
{
    const string Panorama = "res://art/title/lyramion.png";
    const int MenuSong = 35;
    internal const float MusicLevelDb = -12;

    readonly ExpeditionAudio _sound = new() { Name="TitleAudio",MusicTrimDb=MusicLevelDb };
    Control _page = null!;
    Label _status = null!;
    VideoStreamPlayer? _intro;
    Func<bool>? _subEscape;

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
        var page=Page("TitleHome");
        NativeSlot? last=null;
        string problem="";
        try { last=PortableSaves.Latest(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException or InvalidOperationException or OverflowException)
        { problem=GameText.T("Could not load this journey"); }

        int height=last==null ? 425 : 472;
        var panel=Put(page,new Panel(),236,(600-height)/2,488,height);
        var edge=Box(new Color(.035f,.055f,.1f,.77f),new Color(.83f,.73f,.52f,.55f));
        edge.SetCornerRadiusAll(4);
        panel.AddThemeStyleboxOverride("panel",edge);
        var title=Text(panel,"Ambermoon",20,24,448,92,68,new Color("#f9e3b2"),true);
        title.HorizontalAlignment=HorizontalAlignment.Center;
        title.AddThemeColorOverride("font_shadow_color",new Color(.02f,.028f,.055f,.92f));
        title.AddThemeConstantOverride("shadow_offset_y",3);
        Rule(panel,180,118,128,1,"#bca177");

        int row=0;
        Button? first=null;
        void Entry(string name,string caption,Action action)
        {
            var button=Button(panel,caption,46,136+row++*47,396,43,action);
            button.Name=name;
            button.FocusMode=FocusModeEnum.All;
            button.AddThemeFontOverride("font",title.GetThemeFont("font"));
            button.AddThemeFontSizeOverride("font_size",25);
            button.AddThemeStyleboxOverride("normal",new StyleBoxEmpty());
            button.AddThemeStyleboxOverride("focus",Box(new Color(0,0,0,0),new Color(.83f,.73f,.52f,.55f)));
            button.AddThemeStyleboxOverride("hover",Box(new Color(.52f,.44f,.24f,.28f),new Color(.84f,.72f,.42f,.7f)));
            button.AddThemeStyleboxOverride("pressed",Box(new Color(.52f,.44f,.24f,.46f),Gold));
            button.AddThemeColorOverride("font_focus_color",Gold);
            button.AddThemeColorOverride("font_hover_color",Gold);
            button.AddThemeColorOverride("font_pressed_color",Gold);
            button.Text=button.Text.ToUpper(GameText.Culture);
            first??=button;
        }
        if (last!=null) Entry("TitleContinue","Continue journey",()=>Launch(last));
        Entry("TitleNewQuest","Start new quest",()=>Launch(null));
        Entry("TitleLoad","Load journey",()=>OpenLoad(last==null));
        Entry("TitleIntro","View intro",OpenIntro);
        Entry("TitleOptions","Settings",OpenSettings);
        Entry("TitleQuit","Quit",()=>GetTree().Quit());
        _status=Text(panel,problem,21,height-39,446,26,15,Gold);
        _status.HorizontalAlignment=HorizontalAlignment.Center;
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

    void Launch(NativeSlot? slot)
    {
        try
        {
            if (!start(this,slot)) _status.Text=GameText.T("This saved position or party could not be loaded.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException or InvalidOperationException or OverflowException)
        {
            _status.Text=GameText.T("Could not load this journey");
            GD.PushWarning(e.Message);
        }
    }

    void OpenLoad(bool includeOtherLanguage)
    {
        string folder=PortableSaves.Folder;
        if (includeOtherLanguage && Directory.GetParent(folder) is {Exists:true} root) folder=root.FullName;
        var page=Page("TitleLoadPage");
        NativeSaveBrowser.Open(page,folder,true,Home,(slot,_)=>start(this,slot),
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
