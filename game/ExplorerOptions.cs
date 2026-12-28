using System;
using System.Linq;
using Godot;
using static Interface;

public partial class Expedition
{
    private readonly ExpeditionAudio _sound = new();
    private ExplorerPreferences _preferences = null!;
    internal ExplorerPreferences? SessionPreferences { get; init; }
    internal ExpeditionAudio Sound => _sound;
    internal CombatDifficulty CurrentDifficulty
    {
        get => _preferences.Difficulty;
        set => _preferences.Difficulty = value;
    }
    internal KeyBindings GetBindings() => _preferences.Bindings;
    internal bool BattleGodMode { get; private set; }
    bool _returnToDefeat;

    private void InitializePreferences()
    {
        AddChild(_sound);
        Journal.Inventory.CoinsExchanged += PlayCoinSound;
        Journal.Inventory.EquipmentMoved += PlayEquipSound;
        _preferences=SessionPreferences ?? ExplorerPreferences.ForSession();
        Journal.Vitals.DifficultyProvider = () => _preferences.Difficulty;
        Items.DifficultyProvider = () => _preferences.Difficulty;
        var window = GetWindow();
        _preferences.ApplyDisplay(window, menuContext: Page != "" && Page != "combat", unfocused: !window.HasFocus());
        _preferences.ApplyVolume();
    }

    private void ConfigureView(SubViewport viewport) => _preferences.ApplyView(viewport);
    private void ApplyFirstPersonView()
    {
        Cellar.SetViewSettings(_preferences.View);
        Town?.SetViewSettings(_preferences.View);
        _world?.SetViewSettings(_preferences.View);
    }

    private Vector2 LookMotion(InputEventMouseMotion motion) =>
        motion.ScreenRelative * new Vector2(1, _preferences.Invert ? 1 : -1) * (.003f * _preferences.Look);
    private void UpdateAudio(int map, Vector2 feet)
    {
        if (Page == "game-over" || _returnToGameOver || _returnToDefeat) return;
        _sound.Update(map, feet, Page, InWorld && World!.Flying);
    }
    internal void PlayCoinSound() => _sound.PlayEffect("coin");
    internal void PlayEquipSound() => _sound.PlayEffect("equip");

    internal void LoadJourney()=>LoadJourney(false);
    internal void LoadJourney(bool fromGong)
    {
        try
        {
            var slot=fromGong ? null : QuickLoadSlot();
            if (slot==null)
            {
                if (Checkpoint.RegPractice && Checkpoint.Read(true) is {} practice && RestoreJourney(practice)) return;
                Report("No saved journey yet"); return;
            }
            if (!LoadNativeJourney(slot.Directory)) { Report("This journey could not be loaded"); return; }
            RememberLocalSlot(slot);
            Notify(NativeSaveSlots.LoadedToast(slot, Journal.Goal));
        }
        catch (Exception e) { Report("Could not load this journey"); GD.PushWarning(e.Message); }

        void Report(string message)
        {
            if (_overlay?.FindChild("LoadStatus",true,false) is Label label) label.Text=GameText.T(message);
            Notify(message);
        }
    }

    internal bool RestoreJourney(Checkpoint state)
    {
        if (!state.Apply(this)) return false;
        ResetFatigueTracking();
        CancelStorySequence();
        _lastMovementEvent=null;
        AbandonCombat();
        BattleGodMode=false;
        NoTired=false;
        NoEncounters=false;
        ResetEncounterOnLoad();
        _returnToDefeat=false;
        _returnToGameOver=false;
        _gameOverCause="";
        ResetAutosaveTimer();
        _sound.ResetMapMusic();
        _afterStoryWindowClosed=null;
        _pendingReply=null;
        if (Page!="") ClosePage();
        if (state.Map is 258 or 259 or 263)
            SwitchView(state.Map==259 || state.Town?.ReturnToCellar==true,state.Map==263,reveal:false);
        return true;
    }

    private Control? _quitConfirmModal;

    internal void PrepareReturnToTitle()
    {
        StopAutoBattle();
        AbandonCombat();
        CancelStorySequence();
        KeybindCapture.Cancel();
        _sound.StopMusic();
        FirstPersonWalk.SprintToggled = false;
        BattleGodMode = false;
        NoTired = false;
        NoEncounters = false;
        _freeMouseHold = false;
        _freeMouseToggled = false;
        _returnToDefeat = false;
        _returnToGameOver = false;
        _gameOverCause = "";
        ResetAutosaveTimer();
        if (_quitConfirmModal != null && GodotObject.IsInstanceValid(_quitConfirmModal))
        {
            _quitConfirmModal.QueueFree();
            _quitConfirmModal = null;
        }
        Input.MouseMode = Input.MouseModeEnum.Visible;
        GameCursor.ApplyDefault();
        GetWindow().Title = "Ambermoon";
    }

    internal void ReturnToMainMenu()
    {
        if (GetParent() is CampaignHost host)
            host.ReturnToTitle(this);
    }

    internal void ConfirmQuitGame() => ShowSessionConfirmModal(
        modalName: "QuitConfirmModal",
        heading: "Quit game",
        message: "Do you really want to quit the game?",
        cancelName: "CancelQuit",
        confirmLabel: "Quit",
        confirmName: "ConfirmQuit",
        danger: true,
        onConfirm: () => GetTree().Quit());

    internal void ConfirmReturnToTitle() => ShowSessionConfirmModal(
        modalName: "MainMenuConfirmModal",
        heading: "Main menu",
        message: "Return to the main menu? Unsaved progress will be lost.",
        cancelName: "CancelMainMenu",
        confirmLabel: "Main menu",
        confirmName: "ConfirmMainMenu",
        danger: false,
        onConfirm: ReturnToMainMenu);

    private void ShowSessionConfirmModal(string modalName, string heading, string message,
        string cancelName, string confirmLabel, string confirmName, bool danger, Action onConfirm)
    {
        if (_quitConfirmModal != null && GodotObject.IsInstanceValid(_quitConfirmModal)) return;
        var host = _veil ?? (Control)this;
        var prevSubEscape = _subEscape;

        var modal = new ColorRect
        {
            Name = modalName,
            Color = new Color(0.02f, 0.024f, 0.02f, 0.72f),
            MouseFilter = MouseFilterEnum.Stop,
            ZIndex = 120
        };
        host.AddChild(modal);
        modal.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _quitConfirmModal = modal;

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        modal.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        const int mw = 468, mh = 192;
        var frame = new Control { CustomMinimumSize = new Vector2(mw, mh), MouseFilter = MouseFilterEnum.Stop };
        center.AddChild(frame);
        var panel = StoneUi.Panel(frame, 0, 0, mw, mh, inset: false, brass: true);
        StoneUi.Heading(panel, heading, 20, 14, mw - 40, 26, 14, danger ? StoneUi.Warn : StoneUi.Amber);
        StoneUi.Rule(panel, 20, 44, mw - 40, danger ? new Color(0.76f, 0.36f, 0.32f, 0.55f) : (Color?)null);
        var well = StoneUi.Well(panel, 20, 54, mw - 40, 68);
        StoneUi.Body(well, message, 14, 12, mw - 68, 44, 14, StoneUi.Ivory,
            align: HorizontalAlignment.Center, valign: VerticalAlignment.Center);

        void Dismiss()
        {
            if (_quitConfirmModal == modal && GodotObject.IsInstanceValid(modal))
                modal.QueueFree();
            _quitConfirmModal = null;
            _subEscape = prevSubEscape;
        }

        _subEscape = () => { Dismiss(); return true; };

        StoneUi.BarButton(panel, "Cancel   Esc", 20, mh - 52, 200, 38, Dismiss, name: cancelName);
        StoneUi.BarButton(panel, confirmLabel, mw - 220, mh - 52, 200, 38, () => { Dismiss(); onConfirm(); },
            name: confirmName, danger: danger, accent: !danger);
    }

    private void OpenOptions() => OpenOptions(-1);

    private void OpenOptions(int initialTab)
    {
        _returnToDefeat = Page is "combat-defeat" or "game-over";
        bool combatMode = CombatActive || _returnToDefeat;
        if (combatMode) StopAutoBattle();

        void ApplyAllDisplay()
        {
            var window = GetWindow();
            _preferences.ApplyDisplay(window, menuContext: Page != "" && Page != "combat", unfocused: !window.HasFocus());
            ResizeCellarView();
            CallDeferred(nameof(ResizeCellarView));
            foreach (var view in GetChildren().OfType<SubViewport>().Where(v => !v.Disable3D)) ConfigureView(view);
            UpdateWorldLight();
        }

        int currentTab = initialTab;
        if (combatMode) _inPartyMenu = false;
        var (stage, w, h, _) = BeginStoneOverlay(
            "options",
            "Options",
            Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
            activeRailId: CombatActive ? (_fighter?.Id ?? SelectedMemberId) : SelectedMemberId,
            onResize: () => OpenOptions(currentTab));
        int pw = w - 20, ph = h - 20;
        Button? quickLoadBtn = null;
        string QuickLoadText() => $"{GameText.T("Quick load")}   {_preferences.Bindings.PrimaryLabel(BindAction.QuickLoad)}";

        var panel = SettingsPanel.Create(stage, _preferences, _sound, combatMode, ApplyAllDisplay, Notify,
            ApplyFirstPersonView, ApplyQuickMenuPreference,
            bounds: new Rect2I(10, 10, pw, ph),
            openConsole: OpenConsole,
            initialTab: currentTab,
            modalHost: _veil ?? (Control)this,
            onBindingsChanged: () =>
            {
                if (quickLoadBtn != null && GodotObject.IsInstanceValid(quickLoadBtn))
                    quickLoadBtn.Text = QuickLoadText();
            },
            onTabChanged: tab => currentTab = tab,
            getFreeMouse: () => _freeMouseToggled,
            setFreeMouse: SetFreeMouseToggled);

        var status = StoneUi.Body(panel, "", 22, ph - 76, pw - 44, 22, 13, StoneUi.Amber, wrap: false, translate: false);
        status.Name = "LoadStatus";

        int footY = ph - 50;
        bool tight = pw < 760;
        int qlW = tight ? 128 : 162;
        int loadW = tight ? 84 : 112;
        int mainW = tight ? 132 : 154;
        int quitW = tight ? 90 : 114;
        int retW = tight ? 124 : 148;
        int gap = 8;
        quickLoadBtn = StoneUi.BarButton(panel, QuickLoadText(), 22, footY, qlW, 38, LoadJourney, translate: false);
        StoneUi.BarButton(panel, "Load", 22 + qlW + gap, footY, loadW, 38, () => OpenSaveExchange(true), name: "NativeSaves");
        StoneUi.BarButton(panel, "Main menu", 22 + qlW + gap + loadW + gap, footY, mainW, 38, ConfirmReturnToTitle,
            name: "OptionsMainMenu", tip: "Return to the title screen");
        StoneUi.BarButton(panel, "Quit", pw - 22 - retW - gap - quitW, footY, quitW, 38, ConfirmQuitGame, name: "QuitGame", danger: true);
        StoneUi.BarButton(panel, "Return   Esc", pw - 22 - retW, footY, retW, 38, ReturnFromMenuPage, accent: true);
    }
}
