using System;
using System.Linq;
using Godot;

internal sealed class FramePacingGuard
{
    private ulong _lastTickUs;
    private ulong _graceUntilUs;
    private ulong _lastStepDownUs;
    private double _stallScore;
    private int _burstFrames;
    private int _ceiling;

    internal int ActiveCeiling => _ceiling;

    internal void NotifyTransition(double graceSeconds = 1.5)
    {
        _graceUntilUs = Time.GetTicksUsec() + (ulong)(Math.Max(0.1, graceSeconds) * 1_000_000.0);
        _lastTickUs = 0;
        _burstFrames = 0;
    }

    internal void Reset()
    {
        _ceiling = 0;
        _stallScore = 0;
        _burstFrames = 0;
        _lastTickUs = 0;
        _lastStepDownUs = 0;
    }

    // Minimal-overhead per-frame monitor: one monotonic timestamp read, zero allocations, zero threads.
    // Detects runaway >555 FPS bursts and repeated >180 ms DWM/present stalls, stepping down MaxFps cleanly.
    internal bool Sample(bool focused, int currentMaxFps, int displayHz) =>
        SampleTick(Time.GetTicksUsec(), focused, currentMaxFps, displayHz);

    internal bool SampleTick(ulong nowUs, bool focused, int currentMaxFps, int displayHz)
    {
        if (!focused)
        {
            _lastTickUs = 0;
            _burstFrames = 0;
            return false;
        }
        if (_lastTickUs == 0 || nowUs < _graceUntilUs || nowUs <= _lastTickUs)
        {
            _lastTickUs = nowUs;
            return false;
        }

        double wallMs = (nowUs - _lastTickUs) * 0.001;
        _lastTickUs = nowUs;

        // Ignore OS sleep/hibernate pauses (>10s) so waking a PC never trips the guard.
        if (wallMs > 10_000.0) return false;

        if (wallMs < 1.8) _burstFrames++;
        else if (_burstFrames > 0) _burstFrames = Math.Max(0, _burstFrames - 2);

        if (wallMs > 180.0) _stallScore = Math.Min(10.0, _stallScore + (wallMs > 450.0 ? 3.0 : 2.0));
        else if (_stallScore > 0) _stallScore = Math.Max(0.0, _stallScore - 0.12);

        if (_burstFrames >= 90 || _stallScore >= 6.0)
        {
            int reference = _ceiling > 0 ? _ceiling : (currentMaxFps > 0 ? currentMaxFps : ExplorerPreferences.HardFpsCeiling);
            int next = reference > 240 ? 240 : reference > 120 ? 120 : 60;
            _stallScore = 0;
            _burstFrames = 0;
            _lastStepDownUs = nowUs;
            if (next != _ceiling)
            {
                _ceiling = next;
                GD.PushWarning($"Frame pacing safeguard stepped FPS ceiling down to {_ceiling} fps (frame={wallMs:F1} ms, display={displayHz} Hz).");
                return true;
            }
            return false;
        }

        // Gently relax one step after 30s of completely smooth frames.
        if (_ceiling > 0 && _stallScore == 0 && _burstFrames == 0 && nowUs - _lastStepDownUs > 30_000_000UL)
        {
            _ceiling = _ceiling < 120 ? 120 : _ceiling < 240 ? 240 : 0;
            _lastStepDownUs = nowUs;
            return true;
        }
        return false;
    }
}

internal enum GraphicsPreset { Low = 0, Medium = 1, High = 2, Custom = 3 }

internal sealed class ExplorerPreferences
{
    internal static readonly int[] Caps = {0, 60, 90, 120, 144, 165, 240, 360, 480};
    internal static readonly int[] AutoBattleRoundChoices = {0, 5, 10, 15, -1};
    internal static readonly int[] AutosaveChoices = {0, 10, 20, 30};
    internal static readonly string[] BattleSpeedLabels = {"Slow", "Normal", "Fast", "Very fast"};
    internal static readonly double[] ManualBeatDurations = {0.95, 0.62, 0.36, 0.18};
    internal static readonly double[] AutoBeatDurations = {0.36, 0.24, 0.15, 0.08};
    internal static readonly double[] AutoRoundGapDurations = {0.24, 0.16, 0.11, 0.06};
    internal static readonly float[] MonsterAnimSpeedScales = {0.75f, 1.0f, 1.45f, 2.1f};
    internal const int MinAutoFpsCeiling = 240;
    internal const int HardFpsCeiling = 480;
    internal const int MenuFpsCeiling = 120;
    internal const int UnfocusedFpsCap = 30;
    internal static readonly float[] Scales = {.75f, 1f, 1.25f, 1.5f};
    internal static readonly Viewport.Msaa[] Samples = {Viewport.Msaa.Disabled, Viewport.Msaa.Msaa2X, Viewport.Msaa.Msaa4X};
    internal float Master = 1, Music = .65f, Effects = .55f, Steps = .42f, Look = 1, ControllerSensitivity = 1f;
    internal bool Invert, Vsync = true, Fullscreen, Aspect16x9, InteractionHints = true, ShowQuickMenu = true, DungeonGi = true;
    internal bool SceneryNew = true, LockArtwork2D, LockArtwork3D, LockScenery, GlobalFunds = true, LevelUpPopup = true, ControllerEnabled = true;
    internal static bool ControllerInputEnabled { get; set; } = true;
    internal static ExplorerPreferences? ActiveSession { get; private set; }
    internal bool LockArtworkPortraits { get; set; } = false;
    public bool DevTools { get; set; } = false;
    internal Artwork Artwork2D = Artwork.Redrawn, Artwork3D = Artwork.Redrawn;
    internal Artwork ArtworkPortraits { get; set; } = Artwork.Redrawn;
    internal int Cap = 0, Scale = 1, Edges = 1, TownFog = 2, QuickUiScale = 0, AutoBattleRounds = 2;
    internal GraphicsPreset ResolvedGraphicsPreset => (Scale, Edges, DungeonGi) switch
    {
        (0, 0, false) => GraphicsPreset.Low,
        (1, 1, false) => GraphicsPreset.Medium,
        (1, 1, true) => GraphicsPreset.High,
        _ => GraphicsPreset.Custom
    };
    internal void ApplyGraphicsPreset(GraphicsPreset preset)
    {
        switch (preset)
        {
            case GraphicsPreset.Low:
                Scale = 0; Edges = 0; DungeonGi = false;
                break;
            case GraphicsPreset.Medium:
                Scale = 1; Edges = 1; DungeonGi = false;
                break;
            case GraphicsPreset.High:
                Scale = 1; Edges = 1; DungeonGi = true;
                break;
        }
    }
    internal int BattleSpeed { get; set; } = 1;
    internal int AutosaveMinutes { get; set; } = 10;
    internal int AutosaveChoiceIndex => Math.Max(0, Array.IndexOf(AutosaveChoices, AutosaveMinutes));
    internal double CombatBeatSeconds(bool autoBattle)
    {
        int idx = Math.Clamp(BattleSpeed, 0, BattleSpeedLabels.Length - 1);
        return autoBattle ? AutoBeatDurations[idx] : ManualBeatDurations[idx];
    }
    internal double AutoRoundGapSeconds => AutoRoundGapDurations[Math.Clamp(BattleSpeed, 0, BattleSpeedLabels.Length - 1)];
    internal float CombatAnimSpeedScale => MonsterAnimSpeedScales[Math.Clamp(BattleSpeed, 0, BattleSpeedLabels.Length - 1)];
    internal float QuickMenuScaleFactor => QuickUiScale == 1 ? 1.5f : 1.0f;
    internal int ResolvedAutoBattleRounds => AutoBattleRoundChoices[Math.Clamp(AutoBattleRounds, 0, AutoBattleRoundChoices.Length - 1)];
    internal FirstPersonView View;
    internal CombatDifficulty Difficulty = CombatDifficulty.Original;
    internal KeyBindings Bindings { get; } = new();
    internal FramePacingGuard PacingGuard { get; } = new();
    private readonly string _path;
    // Godot consumes its own command-line switches before constructing the
    // scene. Capture their effective state once at startup before we apply any cap.
    private static readonly bool ExternalCap = Engine.MaxFps > 0;
    private static readonly bool ExternalVsyncOff = DisplayServer.WindowGetVsyncMode() == DisplayServer.VSyncMode.Disabled;
    private static readonly bool AutomatedCheck = OS.GetCmdlineUserArgs().Any(arg => arg.StartsWith("--check=", StringComparison.Ordinal));
    private static readonly bool IsDevSession = OS.GetCmdlineUserArgs().Any(arg => arg == "--dev" || arg.StartsWith("--check=", StringComparison.Ordinal));
    private static int _cachedRefreshHz;
    internal static bool IsAutomatedCheck => AutomatedCheck;
    internal bool EffectiveDevTools => DevTools || IsDevSession;

    internal static void InvalidateDisplayRefreshRate() => _cachedRefreshHz = 0;

    internal static int DisplayRefreshRate()
    {
        if (_cachedRefreshHz > 0) return _cachedRefreshHz;
        if (DisplayServer.GetName() == "headless") return _cachedRefreshHz = 60;
        int screen = DisplayServer.WindowGetCurrentScreen();
        float hz = DisplayServer.ScreenGetRefreshRate(screen);
        if (!float.IsFinite(hz) || hz < 24f || hz > 1000f) return _cachedRefreshHz = 60;
        return _cachedRefreshHz = Mathf.RoundToInt(hz);
    }

    internal static int AutoFpsCeilingFor(float refreshHz)
    {
        if (!float.IsFinite(refreshHz) || refreshHz <= 0f) return MinAutoFpsCeiling;
        return Math.Clamp(Mathf.RoundToInt(refreshHz * 4f), MinAutoFpsCeiling, HardFpsCeiling);
    }

    internal static int SafeUncappedCeiling => AutoFpsCeilingFor(DisplayRefreshRate());

    internal static void ApplyStartupCap()
    {
        // Touch static flags first, then prevent uncapped 5,000+ FPS Vulkan present floods on the language picker.
        if (!ExternalCap && DisplayServer.GetName() != "headless")
            Engine.MaxFps = MenuFpsCeiling;
    }

    internal ExplorerPreferences(string path = "user://options.cfg",CombatDifficulty defaultDifficulty = CombatDifficulty.Original)
    {
        _path = path;
        Difficulty=defaultDifficulty;
        using var cfg = new ConfigFile();
        if (cfg.Load(path) == Error.Ok)
        {
            int Choice(string name, int current, int length) =>
                Math.Clamp(cfg.GetValue("video",name,current).AsInt32(),0,length-1);
            float Amount(string section, string name, float fallback, float low, float high)
            {
                float value = cfg.GetValue(section,name,fallback).AsSingle();
                return float.IsFinite(value) ? Math.Clamp(value,low,high) : fallback;
            }
            Scale = Choice("resolution",Scale,Scales.Length);
            Cap = Choice("cap",Cap,Caps.Length);
            Edges = Choice("edges",Edges,Samples.Length);
            TownFog = Choice("town_fog",TownFog,4);
            DungeonGi = cfg.GetValue("video","dungeon_gi",DungeonGi).AsBool();
            Vsync = cfg.GetValue("video","vsync",Vsync).AsBool();
            Fullscreen = cfg.GetValue("video","fullscreen",Fullscreen).AsBool();
            Aspect16x9 = cfg.GetValue("video","aspect_16_9",Aspect16x9).AsBool();
            Artwork2D = (Artwork)Choice("artwork_2d",(int)Artwork2D,3);
            Artwork3D = (Artwork)Choice("artwork_3d",(int)Artwork3D,3);
            ArtworkPortraits = (Artwork)Choice("artwork_portraits",(int)ArtworkPortraits,3);
            SceneryNew = cfg.GetValue("video","scenery_new",SceneryNew).AsBool();
            LockArtwork2D = cfg.GetValue("video","lock_artwork_2d",LockArtwork2D).AsBool();
            LockArtwork3D = cfg.GetValue("video","lock_artwork_3d",LockArtwork3D).AsBool();
            LockArtworkPortraits = cfg.GetValue("video","lock_artwork_portraits",LockArtworkPortraits).AsBool();
            LockScenery = cfg.GetValue("video","lock_scenery",LockScenery).AsBool();
            Master = Amount("audio","master",Master,0,1);
            Music = Amount("audio","music",Music,0,1);
            Effects = Amount("audio","effects",Effects,0,1);
            Steps = Amount("audio","steps",Steps,0,1);
            Look = Amount("controls","look",Look,.25f,2.5f);
            Invert = cfg.GetValue("controls","invert",Invert).AsBool();
            ControllerEnabled = cfg.GetValue("controls","controller_enabled",ControllerEnabled).AsBool();
            ControllerSensitivity = Amount("controls","controller_sensitivity",ControllerSensitivity,0.35f,2.5f);
            InteractionHints = cfg.GetValue("controls","interaction_hints",InteractionHints).AsBool();
            ShowQuickMenu = cfg.GetValue("controls","quick_menu",ShowQuickMenu).AsBool();
            QuickUiScale = Math.Clamp(cfg.GetValue("controls","quick_ui_scale",QuickUiScale).AsInt32(),0,1);
            View = new((PitchLimit)Math.Clamp(cfg.GetValue("controls","pitch_limit",0).AsInt32(),0,2),
                Math.Clamp(cfg.GetValue("video","fov_steps",0).AsInt32(),-2,2));
            if (Enum.TryParse<CombatDifficulty>(cfg.GetValue("combat","difficulty",defaultDifficulty.ToString()).AsString(),out var difficulty)
                && Enum.IsDefined(difficulty)) Difficulty=difficulty;
            BattleSpeed = Math.Clamp(cfg.GetValue("combat","battle_speed",BattleSpeed).AsInt32(),0,BattleSpeedLabels.Length-1);
            GlobalFunds = cfg.GetValue("gameplay","global_funds",GlobalFunds).AsBool();
            LevelUpPopup = cfg.GetValue("gameplay","level_up_popup",LevelUpPopup).AsBool();
            DevTools = cfg.GetValue("gameplay","dev_tools",DevTools).AsBool();
            AutoBattleRounds = Math.Clamp(cfg.GetValue("gameplay","auto_battle_rounds",AutoBattleRounds).AsInt32(),0,AutoBattleRoundChoices.Length-1);
            int rawAutosave = cfg.GetValue("gameplay","autosave_minutes",AutosaveMinutes).AsInt32();
            AutosaveMinutes = AutosaveChoices.Contains(rawAutosave) ? rawAutosave : 10;
            Bindings.LoadFrom(cfg);
        }
        ApplyGameplay();
        ApplyControls();
    }

    internal static ExplorerPreferences ForSession() => Checkpoint.RegPractice
        ? new("user://reg-options.cfg",CombatDifficulty.Story)
        : OS.GetCmdlineUserArgs().Any(arg=>arg.StartsWith("--check=",StringComparison.Ordinal))
            ? new("user://playtest-options.cfg") : new();

    internal Error Save()
    {
        ApplyGameplay();
        ApplyControls();
        using var cfg = new ConfigFile();
        cfg.SetValue("video","resolution",Scale);
        cfg.SetValue("video","cap",Cap);
        cfg.SetValue("video","edges",Edges);
        cfg.SetValue("video","town_fog",TownFog);
        cfg.SetValue("video","dungeon_gi",DungeonGi);
        cfg.SetValue("video","vsync",Vsync);
        cfg.SetValue("video","fullscreen",Fullscreen);
        cfg.SetValue("video","aspect_16_9",Aspect16x9);
        cfg.SetValue("video","fov_steps",View.FovSteps);
        cfg.SetValue("video","artwork_2d",(int)Artwork2D);
        cfg.SetValue("video","artwork_3d",(int)Artwork3D);
        cfg.SetValue("video","artwork_portraits",(int)ArtworkPortraits);
        cfg.SetValue("video","scenery_new",SceneryNew);
        cfg.SetValue("video","lock_artwork_2d",LockArtwork2D);
        cfg.SetValue("video","lock_artwork_3d",LockArtwork3D);
        cfg.SetValue("video","lock_artwork_portraits",LockArtworkPortraits);
        cfg.SetValue("video","lock_scenery",LockScenery);
        cfg.SetValue("audio","master",Master);
        cfg.SetValue("audio","music",Music);
        cfg.SetValue("audio","effects",Effects);
        cfg.SetValue("audio","steps",Steps);
        cfg.SetValue("controls","look",Look);
        cfg.SetValue("controls","invert",Invert);
        cfg.SetValue("controls","controller_enabled",ControllerEnabled);
        cfg.SetValue("controls","controller_sensitivity",Math.Clamp(ControllerSensitivity, 0.35f, 2.5f));
        cfg.SetValue("controls","interaction_hints",InteractionHints);
        cfg.SetValue("controls","quick_menu",ShowQuickMenu);
        cfg.SetValue("controls","quick_ui_scale",QuickUiScale);
        cfg.SetValue("controls","pitch_limit",(int)View.Pitch);
        cfg.SetValue("combat","difficulty",Difficulty.ToString());
        cfg.SetValue("combat","battle_speed",BattleSpeed);
        cfg.SetValue("gameplay","global_funds",GlobalFunds);
        cfg.SetValue("gameplay","level_up_popup",LevelUpPopup);
        cfg.SetValue("gameplay","dev_tools",DevTools);
        cfg.SetValue("gameplay","auto_battle_rounds",AutoBattleRounds);
        cfg.SetValue("gameplay","autosave_minutes",AutosaveMinutes);
        Bindings.SaveTo(cfg);
        return cfg.Save(_path);
    }

    internal void ApplyGameplay() => InventoryState.UseGlobalFunds = GlobalFunds;

    internal void ApplyControls()
    {
        ControllerSensitivity = float.IsFinite(ControllerSensitivity) ? Math.Clamp(ControllerSensitivity, 0.35f, 2.5f) : 1f;
        ActiveSession = this;
        ControllerInputEnabled = ControllerEnabled;
        Bindings.SyncInputMap();
        GamepadController.ApplyEnabledState();
    }

    internal void ApplyVolume()
    {
        Set("Master",Master);
        Set(ExpeditionAudio.MusicBus,Music);
        Set(ExpeditionAudio.StepsBus,Steps);
        Set(ExpeditionAudio.EffectsBus,Effects);

        static void Set(string name, float value)
        {
            int bus = AudioServer.GetBusIndex(name);
            AudioServer.SetBusMute(bus,value <= .001f);
            AudioServer.SetBusVolumeDb(bus,Mathf.LinearToDb(Math.Max(.001f,value)));
        }
    }

    internal static int ComputeSafeMaxFps(int capIndex, bool menuContext = false, bool unfocused = false,
        float? refreshHzOverride = null, int guardCeiling = 0)
    {
        int chosen = Caps[Math.Clamp(capIndex, 0, Caps.Length - 1)];
        // Never allow truly infinite (0) FPS on Vulkan/Windows: on fast GPUs with VSync Off,
        // 5,000+ FPS immediate-mode presents starve Windows DWM and freeze desktop redrawing.
        // Auto scales up to 4x the display refresh rate with a hard ceiling of 480 FPS.
        int autoCeiling = refreshHzOverride.HasValue ? AutoFpsCeilingFor(refreshHzOverride.Value) : SafeUncappedCeiling;
        int target = chosen > 0 ? Math.Min(chosen, HardFpsCeiling) : autoCeiling;
        if (menuContext) target = Math.Min(target, MenuFpsCeiling);
        if (guardCeiling > 0) target = Math.Min(target, guardCeiling);
        if (unfocused) target = Math.Min(target, UnfocusedFpsCap);
        return target;
    }

    internal int ResolvedMaxFps(bool menuContext = false, bool unfocused = false)
    {
        if (DisplayServer.GetName() == "headless") return 0;
        return ComputeSafeMaxFps(Cap, menuContext, unfocused && !AutomatedCheck, guardCeiling: PacingGuard.ActiveCeiling);
    }

    internal void ApplyFrameRate(bool menuContext = false, bool unfocused = false)
    {
        if (!ExternalCap) Engine.MaxFps = ResolvedMaxFps(menuContext, unfocused);
    }

    internal void SampleFramePacing(Window? window, bool menuContext)
    {
        if (ExternalCap || AutomatedCheck || DisplayServer.GetName() == "headless") return;
        bool focused = window != null && window.HasFocus();
        if (PacingGuard.Sample(focused, Engine.MaxFps, DisplayRefreshRate()))
            ApplyFrameRate(menuContext, unfocused: !focused);
    }

    internal void ApplyDisplay(Window window, bool menuContext = false, bool unfocused = false)
    {
        InvalidateDisplayRefreshRate();
        SceneLighting.TownFogLevel = TownFog;
        SceneLighting.DungeonGiEnabled = DungeonGi;
        SceneLighting.OnGiActivated = () => PacingGuard.NotifyTransition(1.0);
        PacingGuard.Reset();
        PacingGuard.NotifyTransition(1.0);
        if (!ExternalVsyncOff)
            DisplayServer.WindowSetVsyncMode(Vsync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        ApplyFrameRate(menuContext, unfocused);
        if (Fullscreen && window.Mode != Window.ModeEnum.Fullscreen) window.Mode = Window.ModeEnum.Fullscreen;
        else if (!Fullscreen && window.Mode == Window.ModeEnum.Fullscreen) window.Mode = Window.ModeEnum.Windowed;
        var targetSize = Aspect16x9 ? new Vector2I(1067, 600) : new Vector2I(960, 600);
        var targetAspect = Aspect16x9 ? Window.ContentScaleAspectEnum.Keep : Window.ContentScaleAspectEnum.Expand;
        if (window.ContentScaleSize != targetSize) window.ContentScaleSize = targetSize;
        if (window.ContentScaleAspect != targetAspect) window.ContentScaleAspect = targetAspect;
    }

    internal void ApplyView(SubViewport view)
    {
        view.Msaa3D = Samples[Edges];
        view.Scaling3DScale = Scales[Scale];
        view.AnisotropicFilteringLevel = Viewport.AnisotropicFiltering.Anisotropy16X;
    }
}
