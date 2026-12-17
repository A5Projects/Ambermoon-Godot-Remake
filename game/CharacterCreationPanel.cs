using System;
using Godot;
using static Interface;

internal sealed partial class CharacterCreationPanel : Control
{
    private ExplorerPreferences _preferences = null!;
    private Func<HeroAppearance, Action<string>, bool> _onConfirm = null!;
    private Button _maleBtn = null!;
    private Button _femaleBtn = null!;
    private GenderSymbol _maleIcon = null!;
    private GenderSymbol _femaleIcon = null!;
    private CheckBox _artworkCheck = null!;
    private TextureRect _previewRect = null!;
    private Label _countLabel = null!;
    private Button[] _thumbButtons = null!;
    private TextureRect[] _thumbRects = null!;
    private LineEdit _nameEdit = null!;
    private Label _nameCount = null!;
    private Label _errorLabel = null!;
    private Button _backButton = null!;
    private Button _confirmButton = null!;

    private StyleBoxFlat _activeToggleStyle = null!;
    private StyleBoxFlat _inactiveToggleStyle = null!;
    private StyleBoxFlat _activeThumbStyle = null!;
    private StyleBoxFlat _inactiveThumbStyle = null!;

    private string _gender = "Male";
    private int _lastMale = HeroCreation.DefaultPortraitForGender("Male");
    private int _lastFemale = HeroCreation.DefaultPortraitForGender("Female");
    private int _portraitIndex = HeroCreation.DefaultPortraitForGender("Male");
    private bool _redrawn = true;

    internal static void Open(Control parent, ExplorerPreferences preferences, Action onBack,
        Func<HeroAppearance, Action<string>, bool> onConfirm, Action<Func<bool>?>? setSubEscape = null)
    {
        var host = new CharacterCreationPanel
        {
            Name = "CharacterCreationPanel",
            MouseFilter = MouseFilterEnum.Ignore
        };
        parent.AddChild(host);
        host.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        host.Build(preferences, onBack, onConfirm, setSubEscape);
    }

    private void Build(ExplorerPreferences preferences, Action onBack,
        Func<HeroAppearance, Action<string>, bool> onConfirm, Action<Func<bool>?>? setSubEscape)
    {
        _preferences = preferences;
        _onConfirm = onConfirm;
        _gender = "Male";
        _lastMale = HeroCreation.DefaultPortraitForGender("Male");
        _lastFemale = HeroCreation.DefaultPortraitForGender("Female");
        _portraitIndex = _lastMale;
        _redrawn = preferences.ArtworkPortraits == Artwork.Redrawn;

        const int pw = 668, ph = 492;
        const int pad = 24, innerW = pw - pad * 2;
        var panel = StoneUi.Panel(this, (960 - pw) / 2, (600 - ph) / 2, pw, ph, inset: false, brass: true);

        StoneUi.Heading(panel, "Choose a character", pad, 14, innerW, 28, 21, StoneUi.Amber, HorizontalAlignment.Center);
        StoneUi.Rule(panel, pad, 48, innerW);

        // Left column: Gender toggles + HD/Classic portrait preview toggle
        const int leftW = 174;
        StoneUi.Body(panel, "Gender", pad, 58, leftW, 18, 12, StoneUi.Muted, wrap: false);

        _activeToggleStyle = StoneUi.MakeBarStyle(new Color("#4e4a36"), StoneUi.Amber, false, rightMargin: 10, leftMargin: 32);
        _inactiveToggleStyle = StoneUi.MakeBarStyle(StoneUi.TileBg, StoneUi.BevelHi, false, rightMargin: 10, leftMargin: 32);
        var toggleHoverStyle = StoneUi.MakeBarStyle(StoneUi.HoverBg, StoneUi.Amber, false, rightMargin: 10, leftMargin: 32);
        var togglePressedStyle = StoneUi.MakeBarStyle(StoneUi.PressedBg, StoneUi.Amber, true, rightMargin: 10, leftMargin: 32);

        _maleBtn = StoneUi.BarButton(panel, "Male", pad, 80, leftW, 42,
            () => SetGender("Male"), name: "CharacterMale", accent: true, fontSize: 14);
        _femaleBtn = StoneUi.BarButton(panel, "Female", pad, 128, leftW, 42,
            () => SetGender("Female"), name: "CharacterFemale", accent: false, fontSize: 14);
        foreach (var btn in new[] { _maleBtn, _femaleBtn })
        {
            btn.AddThemeStyleboxOverride("hover", toggleHoverStyle);
            btn.AddThemeStyleboxOverride("pressed", togglePressedStyle);
        }
        _maleIcon = Put(_maleBtn, new GenderSymbol(male: true) { MouseFilter = MouseFilterEnum.Ignore }, 18, 10, 22, 22);
        _femaleIcon = Put(_femaleBtn, new GenderSymbol(male: false) { MouseFilter = MouseFilterEnum.Ignore }, 18, 10, 22, 22);

        StoneUi.Rule(panel, pad, 182, leftW, new Color(StoneUi.Brass.R, StoneUi.Brass.G, StoneUi.Brass.B, 0.25f));
        _artworkCheck = StoneUi.CheckBox(panel, "HD portraits", pad, 194, leftW, 34, _redrawn,
            SetRedrawn, name: "CharacterArtwork",
            tip: "Switch portrait style between HD and Classic (B)", fontSize: 12);

        // Right showcase well: Prev | Large Portrait | Next + counter
        const int showX = pad + leftW + 14;
        const int showW = pw - pad - showX;
        const int showH = 190;
        var showcase = StoneUi.Well(panel, showX, 58, showW, showH);

        const int frameW = 132, frameH = 140;
        int frameX = (showW - frameW) / 2;
        var portraitFrame = StoneUi.Panel(showcase, frameX, 12, frameW, frameH, inset: false, brass: true);
        var portraitWell = StoneUi.Well(portraitFrame, 6, 6, frameW - 12, frameH - 12);
        _previewRect = Put(portraitWell, new TextureRect
        {
            Name = "CharacterPortraitPreview",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore
        }, 4, 4, frameW - 20, frameH - 20);

        StoneUi.BarButton(showcase, "◀", 54, 54, 52, 56, () => StepPortrait(-1),
            name: "CharacterPrevPortrait", tip: "Previous portrait (←)", fontSize: 18, translate: false);
        StoneUi.BarButton(showcase, "▶", showW - 54 - 52, 54, 52, 56, () => StepPortrait(1),
            name: "CharacterNextPortrait", tip: "Next portrait (→)", fontSize: 18, translate: false);

        _countLabel = StoneUi.Body(showcase, "", 16, 158, showW - 32, 24, 12, StoneUi.Muted,
            wrap: false, translate: false, align: HorizontalAlignment.Center, valign: VerticalAlignment.Center);
        _countLabel.Name = "CharacterPortraitCount";

        // Quick-pick single-row 9-portrait thumbnail strip
        var stripWell = StoneUi.Well(panel, pad, 258, innerW, 72);
        const int tileW = 58, tileH = 60, tileGap = 8, slotCount = 9;
        int stripStartX = (innerW - (slotCount * tileW + (slotCount - 1) * tileGap)) / 2;
        _activeThumbStyle = StoneUi.MakeBarStyle(new Color("#55513b"), StoneUi.Amber, false, 2, 2);
        _inactiveThumbStyle = StoneUi.MakeBarStyle(StoneUi.InsetBg, new Color("#616352"), false, 2, 2);
        var hoverThumbStyle = StoneUi.MakeBarStyle(StoneUi.HoverBg, StoneUi.Brass, false, 2, 2);
        var pressedThumbStyle = StoneUi.MakeBarStyle(StoneUi.PressedBg, StoneUi.Amber, true, 2, 2);

        _thumbButtons = new Button[slotCount];
        _thumbRects = new TextureRect[slotCount];
        for (int i = 0; i < slotCount; i++)
        {
            int slot = i;
            var btn = Put(stripWell, new Button
            {
                Name = "CharacterPortrait" + slot,
                FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = CursorShape.PointingHand,
                TooltipText = GameText.F($"Select portrait {slot + 1}")
            }, stripStartX + slot * (tileW + tileGap), 6, tileW, tileH);
            btn.AddThemeStyleboxOverride("normal", _inactiveThumbStyle);
            btn.AddThemeStyleboxOverride("hover", hoverThumbStyle);
            btn.AddThemeStyleboxOverride("pressed", pressedThumbStyle);
            btn.AddThemeStyleboxOverride("focus", StoneUi.EmptyStyle);
            btn.Pressed += () => SelectSlot(slot);

            var rect = Put(btn, new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = MouseFilterEnum.Ignore
            }, 5, 5, tileW - 10, tileH - 10);

            _thumbButtons[slot] = btn;
            _thumbRects[slot] = rect;
        }

        // Name input + character counter + inline validation error
        StoneUi.Body(panel, "Name", pad, 338, 240, 20, 13, StoneUi.Amber, wrap: false);
        _nameCount = StoneUi.Body(panel, "", pw - pad - 120, 338, 120, 20, 12, StoneUi.Muted,
            wrap: false, translate: false, align: HorizontalAlignment.Right);
        _nameCount.Name = "CharacterNameCount";

        _nameEdit = Put(panel, new LineEdit
        {
            Name = "CharacterName",
            Text = HeroCreation.DefaultHeroName,
            MaxLength = HeroCreation.MaxHeroNameLength,
            SelectAllOnFocus = true,
            PlaceholderText = GameText.T("Enter a hero name.")
        }, pad, 360, innerW, 38);
        StoneUi.StyleLineEdit(_nameEdit, 16);

        _errorLabel = StoneUi.Body(panel, "", pad, 400, innerW, 20, 12, StoneUi.Warn,
            wrap: false, translate: false);
        _errorLabel.Name = "CharacterNameError";

        _nameEdit.TextChanged += text => UpdateNameStatus(text, showEmptyError: false);
        _nameEdit.TextSubmitted += _ => Confirm();
        UpdateNameStatus(_nameEdit.Text, showEmptyError: false);

        // Footer bar: Back Esc | Start journey ↵
        StoneUi.Rule(panel, pad, 426, innerW);
        _backButton = StoneUi.BarButton(panel, "Back   Esc", pad, 436, 174, 38, onBack,
            name: "CharacterBack", fontSize: 13);
        _confirmButton = StoneUi.BarButton(panel, "Start journey   ↵", pw - pad - 224, 436, 224, 38, Confirm,
            name: "CharacterConfirm", accent: true, fontSize: 13);

        var focusStyle = StoneUi.MakeBarStyle(StoneUi.HoverBg, StoneUi.Amber, false);
        foreach (var btn in new[] { _backButton, _confirmButton })
        {
            btn.FocusMode = FocusModeEnum.All;
            btn.AddThemeStyleboxOverride("focus", focusStyle);
            btn.AddThemeColorOverride("font_focus_color", StoneUi.Amber);
        }
        _confirmButton.CallDeferred(MethodName.GrabFocus);

        setSubEscape?.Invoke(() => { onBack(); return true; });
        TreeExited += () => setSubEscape?.Invoke(null);

        RefreshVisuals();
    }

    private void ApplyPortrait(TextureRect target, int index)
    {
        string path = Companion.PortraitPath(index, _redrawn);
        var tex = StoneUi.Tex(path);
        target.Texture = tex;
        target.TextureFilter = PortraitFilter(tex, path);
    }

    private void RefreshVisuals()
    {
        bool isMale = _gender == "Male";
        _maleBtn.AddThemeStyleboxOverride("normal", isMale ? _activeToggleStyle : _inactiveToggleStyle);
        _maleBtn.AddThemeColorOverride("font_color", isMale ? StoneUi.Amber : StoneUi.Ivory);
        _maleIcon.Tint = isMale ? StoneUi.Amber : StoneUi.Ivory;
        _maleIcon.QueueRedraw();
        _femaleBtn.AddThemeStyleboxOverride("normal", isMale ? _inactiveToggleStyle : _activeToggleStyle);
        _femaleBtn.AddThemeColorOverride("font_color", isMale ? StoneUi.Ivory : StoneUi.Amber);
        _femaleIcon.Tint = isMale ? StoneUi.Ivory : StoneUi.Amber;
        _femaleIcon.QueueRedraw();

        var list = HeroCreation.PortraitsForGender(_gender);
        int currentSlot = Array.IndexOf(list, _portraitIndex);
        if (currentSlot < 0)
        {
            currentSlot = 0;
            _portraitIndex = list[0];
        }

        ApplyPortrait(_previewRect, _portraitIndex);
        _previewRect.SetMeta("portrait_index", _portraitIndex);
        _countLabel.Text = GameText.F($"Portrait {currentSlot + 1} / {list.Length}");

        for (int i = 0; i < _thumbButtons.Length; i++)
        {
            bool hasPortrait = i < list.Length;
            _thumbButtons[i].Visible = hasPortrait;
            if (!hasPortrait) continue;
            int pid = list[i];
            bool selected = i == currentSlot;
            _thumbButtons[i].SetMeta("portrait_index", pid);
            _thumbButtons[i].AddThemeStyleboxOverride("normal", selected ? _activeThumbStyle : _inactiveThumbStyle);
            ApplyPortrait(_thumbRects[i], pid);
        }
    }

    private void SetGender(string nextGender)
    {
        if (_gender == nextGender) return;
        _gender = nextGender;
        _portraitIndex = _gender == "Female" ? _lastFemale : _lastMale;
        RefreshVisuals();
    }

    private void SelectSlot(int slot)
    {
        var list = HeroCreation.PortraitsForGender(_gender);
        if ((uint)slot >= (uint)list.Length) return;
        _portraitIndex = list[slot];
        if (_gender == "Female") _lastFemale = _portraitIndex;
        else _lastMale = _portraitIndex;
        RefreshVisuals();
    }

    private void StepPortrait(int delta)
    {
        var list = HeroCreation.PortraitsForGender(_gender);
        int current = Math.Max(0, Array.IndexOf(list, _portraitIndex));
        SelectSlot((current + delta + list.Length) % list.Length);
    }

    private void SetRedrawn(bool nextRedrawn)
    {
        if (_redrawn == nextRedrawn) return;
        _redrawn = nextRedrawn;
        _preferences.ArtworkPortraits = _redrawn ? Artwork.Redrawn : Artwork.Original;
        _preferences.Save();
        RefreshVisuals();
    }

    private void UpdateNameStatus(string text, bool showEmptyError)
    {
        _nameCount.Text = $"{text.Length} / {HeroCreation.MaxHeroNameLength}";
        _nameCount.AddThemeColorOverride("font_color",
            text.Length >= HeroCreation.MaxHeroNameLength ? StoneUi.Amber : StoneUi.Muted);
        if (HeroCreation.ValidateHeroName(text, out _, out string err))
            _errorLabel.Text = "";
        else if (showEmptyError || text.Trim().Length > 0)
            _errorLabel.Text = GameText.T(err);
        else
            _errorLabel.Text = "";
    }

    private void Confirm()
    {
        if (!HeroCreation.ValidateHeroName(_nameEdit.Text, out string normalized, out string errorKey))
        {
            _errorLabel.Text = GameText.T(errorKey);
            _nameEdit.GrabFocus();
            return;
        }
        _errorLabel.Text = "";
        var hero = new HeroAppearance(normalized, _gender, _portraitIndex);
        _onConfirm(hero, msg => _errorLabel.Text = msg);
    }

    public override void _Input(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.AltPressed || key.CtrlPressed || key.MetaPressed || key.ShiftPressed) return;
        if (_nameEdit.HasFocus()) return;

        switch (key.Keycode)
        {
            case Key.Left:
                StepPortrait(-1);
                GetViewport().SetInputAsHandled();
                break;
            case Key.Right:
                StepPortrait(1);
                GetViewport().SetInputAsHandled();
                break;
            case Key.B:
                _artworkCheck.ButtonPressed = !_artworkCheck.ButtonPressed;
                GetViewport().SetInputAsHandled();
                break;
            case Key.Enter or Key.KpEnter when !_backButton.HasFocus() && !_confirmButton.HasFocus():
                Confirm();
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    private sealed partial class GenderSymbol(bool male) : Control
    {
        internal Color Tint { get; set; } = StoneUi.Ivory;

        public override void _Draw()
        {
            const float w = 1.8f;
            if (male)
            {
                var c = new Vector2(8.5f, 13.5f);
                DrawArc(c, 4.6f, 0f, Mathf.Tau, 24, Tint, w, antialiased: true);
                var tail = c + new Vector2(3.3f, -3.3f);
                var tip = new Vector2(16.8f, 5.2f);
                DrawLine(tail, tip, Tint, w, antialiased: true);
                DrawLine(tip, tip + new Vector2(-4.4f, 0f), Tint, w, antialiased: true);
                DrawLine(tip, tip + new Vector2(0f, 4.4f), Tint, w, antialiased: true);
            }
            else
            {
                var c = new Vector2(11f, 7.6f);
                DrawArc(c, 4.6f, 0f, Mathf.Tau, 24, Tint, w, antialiased: true);
                DrawLine(new Vector2(11f, 12.2f), new Vector2(11f, 19.2f), Tint, w, antialiased: true);
                DrawLine(new Vector2(7.6f, 15.8f), new Vector2(14.4f, 15.8f), Tint, w, antialiased: true);
            }
        }
    }
}
