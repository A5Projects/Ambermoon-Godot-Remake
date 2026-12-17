using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Interface;
using Art = CombatViewArt;

public partial class Expedition
{
    internal CombatBattle? ActiveBattle { get; private set; }
    internal bool CombatActive => ActiveBattle != null;
    internal bool AutoBattleActive => _autoBattle;
    Action<CombatOutcome>? _combatFinished;
    Combatant? _fighter;
    CombatOrderKind? _picking;
    int? _blinkSource;
    int _spell, _beat = -1, _playingRound, _returnSong, _impactDamage;
    bool _spellList, _introduceMonsters, _autoBattle;
    int _autoRoundsLeft;
    string _battleNote = "";
    BattleScenery _battleScenery = new(5, 20);
    readonly Dictionary<Combatant, (int Cell, int Hp)> _shownUnits = new();
    readonly HashSet<Combatant> _departed = new();

    internal void OpenCombat(CombatBattle battle, Action<CombatOutcome> finished, BattleScenery? scenery = null)
    {
        ActiveBattle = battle;
        _inPartyMenu = false;
        _introduceMonsters = true;
        _autoBattle = false;
        _autoRoundsLeft = 0;
        _battleScenery = scenery ?? new(5, 20); // Direct Reg comparison fixture.
        _returnSong = Sound.Song;
        Sound.PlaySong(11); // Sapphire Fireballs of Pure Love
        _combatFinished = finished;
        _fighter = battle.Units.FirstOrDefault(u => !u.Enemy && u.Alive);
        _picking = null; _blinkSource = null; _spellList = false; _beat = -1; _battleNote = "Choose orders, then press OK.";
        DrawCombat();
    }

    internal void AbandonCombat()
    {
        StopAutoBattle();
        if (CombatActive && _returnSong > 0) Sound.PlaySong(_returnSong);
        ActiveBattle = null; _combatFinished = null; _fighter = null;
        Art.Release();
        _shownUnits.Clear(); _departed.Clear(); _beat = -1; _spellList = false;
    }

    internal void StopAutoBattle()
    {
        _autoBattle = false;
        _autoRoundsLeft = 0;
    }

    internal void ToggleAutoBattle()
    {
        if (ActiveBattle is not { Outcome: CombatOutcome.Ongoing }) return;
        if (_autoBattle)
        {
            StopAutoBattle();
            _battleNote = "Auto-battle stopped.";
            DrawCombat();
            return;
        }
        int rounds = _preferences.ResolvedAutoBattleRounds;
        if (rounds == 0)
        {
            _battleNote = "Auto-battle is off (enable in Gameplay settings).";
            DrawCombat();
            return;
        }
        if (Playback || _spellList || _blinkSource != null) return;
        _autoBattle = true;
        _autoRoundsLeft = rounds;
        StartAutoBattleRound();
    }

    private void StartAutoBattleRound()
    {
        if (!_autoBattle || ActiveBattle is not { Outcome: CombatOutcome.Ongoing } battle)
        {
            StopAutoBattle();
            DrawCombat();
            return;
        }
        battle.PlanAutoOrders();
        if (_autoRoundsLeft > 0) _autoRoundsLeft--;
        ExecuteCombatRound(battle);
    }

    internal void SyncCombatMemberInventory(int memberId)
    {
        if (ActiveBattle == null) return;
        var unit = ActiveBattle.Units.FirstOrDefault(u => !u.Enemy && u.Id == memberId);
        if (unit == null) return;
        int prevWeapon = unit.Weapon;
        unit.SyncFromInventory(Journal);
        if (unit.Weapon != prevWeapon && unit.Order?.Kind == CombatOrderKind.Attack)
            ActiveBattle.ClearOrder(unit);
    }

    internal void SyncAllCombatInventories()
    {
        if (ActiveBattle == null) return;
        foreach (var unit in ActiveBattle.Units.Where(u => !u.Enemy))
            unit.SyncFromInventory(Journal);
    }

    internal void UseInventoryItemInCombat(int memberId, bool worn, int slotIndex)
    {
        if (ActiveBattle is not { Outcome: CombatOutcome.Ongoing } battle) return;
        SyncCombatMemberInventory(memberId);
        var member = battle.Units.FirstOrDefault(u => !u.Enemy && u.Id == memberId && u.Alive);
        if (member == null) { DrawCombat(); return; }
        int spellKey = member.CombatSpellKeyForSlot(worn, slotIndex);
        var spell = member.Spells.FirstOrDefault(s => s.Id == spellKey);
        if (spell == null) { DrawCombat(); return; }

        StopAutoBattle();
        _fighter = member;
        _spellList = false;
        _picking = CombatOrderKind.Cast;
        _spell = spell.Id;
        _blinkSource = null;
        if (spell.Target == "BattleField")
        {
            battle.ClearOrder(member);
            _blinkSource = -1;
            DrawCombat();
            return;
        }
        if (spell.Target == "None")
        {
            Assign(CombatOrderKind.Cast, member.Cell);
            return;
        }
        _battleNote = GameText.F($"{spell.Name} readied — choose a target.");
        DrawCombat();
    }

    void FinishCombat()
    {
        if (ActiveBattle is not {} battle || battle.Outcome == CombatOutcome.Ongoing) return;
        StopAutoBattle();
        var outcome = battle.Outcome;
        if (outcome != CombatOutcome.Defeat) Journal.Vitals.Record(battle);
        var finish = _combatFinished;
        AbandonCombat();
        ClosePage();
        finish?.Invoke(outcome);
    }

    internal void WinCombat()
    {
        if (ActiveBattle is not {} battle || battle.Outcome != CombatOutcome.Ongoing) return;
        StopAutoBattle();
        battle.Win();
        _beat = -1; _battleNote = ""; _picking = null; _spellList = false;
        DrawCombat();
    }

    bool Playback => _beat >= 0;
    bool CanCommand => ActiveBattle?.Outcome == CombatOutcome.Ongoing && !Playback && !_autoBattle;
    (int Cell, int Hp) DisplayUnit(Combatant unit) => Playback ? _shownUnits[unit] : (unit.Cell, unit.Hp);
    bool HasFled(Combatant unit) => Playback ? _departed.Contains(unit) : unit.Fled;
    bool VisibleUnit(Combatant unit) => DisplayUnit(unit).Hp > 0 && !HasFled(unit);

    void OnCombatPortraitClick(int memberId)
    {
        if (!CanCommand || ActiveBattle is not {} battle) return;
        var u = battle.Units.FirstOrDefault(x => !x.Enemy && x.Id == memberId && x.Alive);
        if (u == null) return;
        if (_blinkSource == -1)
        {
            SelectCell(u.Cell);
            return;
        }
        if (_picking == CombatOrderKind.Cast && _fighter != null && !_spellList &&
            battle.CanOrder(_fighter, CombatOrderKind.Cast, u.Cell, _spell))
        {
            SelectCell(u.Cell);
            return;
        }
        SelectFighter(u);
    }

    internal void DrawCombat()
    {
        if (ActiveBattle is not {} battle) return;
        if (!Playback && _fighter?.Alive != true) _fighter = battle.Units.FirstOrDefault(u => !u.Enemy && u.Alive);

        string roundBadge = Playback
            ? GameText.F($"Round {_playingRound}")
            : battle.Outcome switch
            {
                CombatOutcome.Victory => GameText.T("Victory"),
                CombatOutcome.Defeat => GameText.T("Party defeated"),
                CombatOutcome.Retreat => GameText.T("Retreat"),
                _ => GameText.F($"Round {battle.Round}")
            };
        string loc = Items.Title(WorldAtlas.Find(MapId)?.Name ?? "");
        string subtitle = loc.Length > 0 ? $"{loc}  ·  {roundBadge}" : roundBadge;

        var (stage, w, h, hover) = BeginStoneOverlay(
            "combat",
            "Combat",
            subtitle,
            onRailPick: OnCombatPortraitClick,
            activeRailId: _fighter?.Id,
            showFundsInTopBar: false,
            onResize: DrawCombat);

        const int pad = 10, gap = 8;
        int fullW = w - pad * 2;
        int maxViewH = Math.Clamp((int)(h * 0.48f), 220, 285);
        float availW = fullW - 16;
        float viewScale = MathF.Min(availW / 960f, maxViewH / 285f);
        int viewW = Mathf.RoundToInt(960f * viewScale);
        int viewH = Mathf.RoundToInt(285f * viewScale);
        int topPanelH = viewH + 16;

        // Top Card: Authentic 320:95 wide-aspect battle panorama framed in Dusk Stone (zero distortion!)
        var topPanel = StoneUi.Panel(stage, pad, pad, fullW, topPanelH, inset: false, brass: true);
        var artWell = StoneUi.Well(topPanel, (fullW - viewW - 6) / 2, 5, viewW + 6, viewH + 6);
        var clip = Put(artWell, new Control { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore }, 3, 3, viewW, viewH);
        var view = new Control
        {
            Name = "CombatBattlefieldView",
            Size = new Vector2(960, 285),
            Scale = new Vector2(viewScale, viewScale),
            MouseFilter = MouseFilterEnum.Ignore
        };
        clip.AddChild(view);

        Art.Background(view, _battleScenery, RestoredArtwork);
        var activeBeat = Playback ? battle.LastBeats[_beat] : null;
        var hurtEnemy = _impactDamage > 0 ? activeBeat?.Target : null;
        foreach (var u in battle.Units.Where(u => u.Enemy && (VisibleUnit(u) || hurtEnemy == u))
            .OrderBy(u => DisplayUnit(u).Cell))
        {
            int animation = hurtEnemy == u ? (activeBeat!.TargetHp == 0 && Art.HasAnimation(u, 5) ? 5 : 4) :
                activeBeat?.Actor == u ? activeBeat.Kind switch { CombatOrderKind.Attack => u.Ranged ? 2 : 1, CombatOrderKind.Cast => 3, _ => 0 } : 0;
            if (_introduceMonsters && Art.HasAnimation(u, 6)) animation = 6;
            Art.Monster(view, u, DisplayUnit(u).Cell, RestoredArtwork, _battleScenery.Palette, animation);
        }
        _introduceMonsters = false;

        // Bottom Row: Status & Log (Left) | 6x5 Tactical Grid (Center) | 3x3 Command Console + Auto-Battle (Right)
        int botY = pad + topPanelH + gap;
        int botH = Math.Max(224, h - botY - pad);
        const int cmdW = 268;
        int gridW = Math.Clamp(326, 300, fullW - cmdW - 220 - gap * 2);
        int statusW = fullW - cmdW - gridW - gap * 2;

        var statusPanel = StoneUi.Panel(stage, pad, botY, statusW, botH, inset: false, brass: true);
        var gridPanel = StoneUi.Panel(stage, pad + statusW + gap, botY, gridW, botH, inset: false, brass: true);
        var cmdPanel = StoneUi.Panel(stage, pad + statusW + gridW + gap * 2, botY, cmdW, botH, inset: false, brass: true);

        DrawCombatStatus(statusPanel, statusW, botH, battle, activeBeat);
        DrawBattleGrid(gridPanel, gridW, botH, battle);
        DrawCombatCommands(cmdPanel, cmdW, botH, battle, hover);

        if (_spellList && _fighter != null) DrawBattleSpells(stage, w, h, _fighter);
        _primary = OnCombatEnter;

        if (Playback)
        {
            var timer = new Timer { WaitTime = _autoBattle ? 0.26 : 0.62, OneShot = true };
            stage.AddChild(timer);
            timer.Timeout += () => { if (stage.IsVisibleInTree() && Page == "combat" && ActiveBattle == battle) NextCombatBeat(); };
            timer.Start();
        }
    }

    void DrawCombatCommands(Control panel, int pw, int ph, CombatBattle battle, StoneHoverHost hover)
    {
        bool orders = CanCommand && _fighter != null;
        bool ended = !Playback && battle.Outcome != CombatOutcome.Ongoing;
        int autoCap = _preferences.ResolvedAutoBattleRounds;

        const int padX = 12, padTop = 10, autoH = 34, autoGap = 8;
        int gridH = Math.Max(156, ph - padTop - autoH - autoGap - 10);

        var tiles = new StoneTileSpec?[9];
        tiles[0] = new StoneTileSpec(StoneUi.UiIcon("combat_flee"), "Flee",
            () => SelectOrder(CombatOrderKind.Flee),
            Name: "OrderFlee", Shortcut: "F",
            Disabled: !(orders && battle.CanOrder(_fighter!, CombatOrderKind.Flee)),
            DisplayHoverOverride: GameText.T("Flee from the back row (F)"));

        tiles[1] = new StoneTileSpec(StoneUi.UiIcon("combat_settings"), "Settings",
            OpenOptions,
            Name: "BattleSettings", Shortcut: "Esc",
            Disabled: false,
            DisplayHoverOverride: GameText.T("Settings and load (Esc / F10)"));

        tiles[2] = new StoneTileSpec(StoneUi.UiIcon("combat_ok"),
            ended ? "Continue" : Playback ? "Skip" : "Start round",
            OnCombatEnter,
            Name: ended ? "CombatContinue" : "Round", Shortcut: "↵",
            Active: ended,
            Disabled: _blinkSource != null || (_autoBattle && !ended),
            DisplayHoverOverride: GameText.T(ended ? "Continue" : Playback ? "Finish this round (Enter)" : "Start round with these orders (Enter)"));

        tiles[3] = new StoneTileSpec(StoneUi.QuickIcon("formation"), "Move",
            () => SelectOrder(CombatOrderKind.Move),
            Name: "OrderMove", Shortcut: "M",
            Active: _picking == CombatOrderKind.Move,
            Disabled: !orders,
            DisplayHoverOverride: GameText.T("Choose a field to move to (M)"));

        tiles[4] = new StoneTileSpec(StoneUi.UiIcon("combat_advance"), "Advance",
            () => { if (battle.Advance()) { _picking = null; _blinkSource = null; _battleNote = "The party advances."; DrawCombat(); } },
            Name: "Advance",
            Disabled: !(orders && battle.CanAdvance),
            DisplayHoverOverride: GameText.T("Advance the party toward the enemy"));

        tiles[5] = new StoneTileSpec(StoneUi.UiIcon("combat_clear"), "Clear order",
            ClearSelected,
            Name: "ClearOrder", Shortcut: "⌫",
            Disabled: !(orders && (_fighter!.Order != null || _blinkSource != null)),
            DisplayHoverOverride: GameText.T(_blinkSource != null ? "Cancel Blink (right-click or Backspace)" : "Clear the selected fighter’s standing order (Backspace)"));

        tiles[6] = new StoneTileSpec(StoneUi.UiIcon("combat_attack"), "Attack",
            () => SelectOrder(CombatOrderKind.Attack),
            Name: "OrderAttack", Shortcut: "A",
            Active: _picking == CombatOrderKind.Attack,
            Disabled: !orders,
            DisplayHoverOverride: GameText.T("Choose an enemy to attack (A)"));

        tiles[7] = new StoneTileSpec(StoneUi.UiIcon("combat_parry"), "Parry",
            () => SelectOrder(CombatOrderKind.Parry),
            Name: "OrderParry", Shortcut: "P",
            Disabled: !(orders && battle.CanOrder(_fighter!, CombatOrderKind.Parry)),
            DisplayHoverOverride: GameText.T("Parry (P)"));

        tiles[8] = new StoneTileSpec(StoneUi.QuickIcon("magic"), "Magic",
            () => SelectOrder(CombatOrderKind.Cast),
            Name: "OrderCast", Shortcut: "S",
            Active: _picking == CombatOrderKind.Cast,
            Disabled: !(orders && _fighter!.Spells.Count > 0),
            DisplayHoverOverride: GameText.T("Cast a spell or use item (S)"));

        StoneUi.Grid3x3(panel, padX, padTop, pw - padX * 2, gridH, tiles, hover);

        // Auto-Battle control bar directly below the 3x3 combat console
        int autoY = ph - autoH - 10;
        string autoText;
        if (_autoBattle)
        {
            autoText = _autoRoundsLeft < 0
                ? GameText.T("Stop Auto   Esc")
                : GameText.F($"Stop Auto ({_autoRoundsLeft + (Playback ? 1 : 0)})   Esc");
        }
        else if (autoCap == 0)
        {
            autoText = GameText.T("Auto-Battle (Off)");
        }
        else
        {
            string tag = autoCap < 0 ? "∞" : autoCap.ToString();
            string keyLbl = _preferences.Bindings.PrimaryLabel(BindAction.AutoBattle);
            autoText = $"{GameText.T("Auto-Battle")} ({tag})   {keyLbl}";
        }
        bool autoDisabled = !_autoBattle && (ended || Playback || autoCap == 0 || _spellList || _blinkSource != null);
        string autoKey = _preferences.Bindings.PrimaryLabel(BindAction.AutoBattle);
        StoneUi.BarButton(panel, autoText, padX, autoY, pw - padX * 2, autoH, ToggleAutoBattle,
            name: "AutoBattle",
            disabled: autoDisabled,
            accent: _autoBattle,
            iconUiName: "combat_auto",
            tip: autoCap == 0
                ? "Auto-battle is off (enable in Gameplay settings)"
                : _autoBattle ? "Stop automatic combat (Esc)" : GameText.F($"Toggle Auto-Battle ({autoKey})"),
            fontSize: 12,
            translate: false);
    }

    void DrawBattleGrid(Control panel, int pw, int ph, CombatBattle battle)
    {
        const int padX = 12, padY = 10, gap = 3;
        int cellW = Math.Max(36, (pw - padX * 2 - gap * 5) / 6);
        int availH = ph - padY * 2 - 8; // 8px for center divider between enemies (rows 0-2) and party (rows 3-4)
        int cellH = Math.Max(32, (availH - gap * 4) / 5);
        int gridTotalW = cellW * 6 + gap * 5;
        int gridTotalH = cellH * 5 + gap * 4 + 8;
        int startX = (pw - gridTotalW) / 2;
        int startY = (ph - gridTotalH) / 2;

        // Subtle brass dividing line mathematically centered between Enemy lines (rows 0-2) and Party lines (rows 3-4)
        int divY = startY + 3 * cellH + 2 * gap + 5;
        StoneUi.Rule(panel, startX, divY, gridTotalW, new Color(StoneUi.Brass.R, StoneUi.Brass.G, StoneUi.Brass.B, 0.55f));

        for (int cell = 0; cell < 30; cell++)
        {
            int key = cell;
            int col = cell % 6, row = cell / 6;
            int x = startX + col * (cellW + gap);
            int y = startY + row * (cellH + gap) + (row >= 3 ? 8 : 0);

            var u = battle.Units.FirstOrDefault(unit => VisibleUnit(unit) && DisplayUnit(unit).Cell == key);
            bool valid = _picking is {} kind && CanCommand && _fighter != null && !_spellList &&
                (_blinkSource == -1 ? battle.CanBlinkMember(cell) : battle.CanOrder(_fighter, kind, cell, _spell, _blinkSource ?? -1));
            bool blockedReserve = !valid && _blinkSource >= 0 && cell >= 18 && u == null && battle.ReservedByAlly(_fighter!, cell);
            bool orderedMark = !Playback && (_blinkSource == cell || _fighter?.Order is { TargetCell: >= 0 } order &&
                (order.TargetCell == cell && u != _fighter || order.BlinkSourceCell == cell));
            bool blinkPlay = Playback && battle.LastBeats[_beat] is { BlinkFrom: >= 0 } blink &&
                (cell == blink.BlinkFrom || cell == blink.TargetCell);
            bool impactHit = Playback && _impactDamage > 0 && battle.LastBeats[_beat].TargetCell == cell;
            bool isActiveFighter = u != null && u == _fighter && !Playback;

            var bg = impactHit ? new Color("#552620")
                : valid ? new Color("#4d4a2e")
                : row < 3 ? new Color("#2c302b") : new Color("#33372c");
            var border = impactHit ? new Color("#e75d3e")
                : isActiveFighter ? StoneUi.Amber
                : orderedMark ? new Color("#e08a4c")
                : blinkPlay ? new Color("#b0bcf2")
                : blockedReserve ? new Color("#b6564b")
                : valid ? new Color("#d4bc6c")
                : new Color("#515446");

            var tile = Put(panel, new Button
            {
                Name = "Tile" + cell,
                Text = "",
                FocusMode = FocusModeEnum.None,
                Disabled = !CanCommand,
                MouseDefaultCursorShape = CanCommand ? CursorShape.PointingHand : CursorShape.Arrow
            }, x, y, cellW, cellH);

            string tip = u == null
                ? GameText.F($"Field {col + 1},{row + 1}")
                : u.Name + "   " + GameText.F($"HP {DisplayUnit(u).Hp}/{u.MaxHp}");
            if (u != null && u.Conditions != CombatCondition.None) tip += "\n" + GameText.Conditions(u.Conditions);
            tile.TooltipText = tip;

            var normStyle = StoneUi.MakeBarStyle(bg, border, sunken: false, rightMargin: 2);
            var hovStyle = StoneUi.MakeBarStyle(new Color(bg.R + 0.10f, bg.G + 0.10f, bg.B + 0.07f), StoneUi.Amber, sunken: false, rightMargin: 2);
            tile.AddThemeStyleboxOverride("normal", normStyle);
            tile.AddThemeStyleboxOverride("hover", hovStyle);
            tile.AddThemeStyleboxOverride("pressed", StoneUi.MakeBarStyle(StoneUi.PressedBg, StoneUi.Amber, sunken: true, rightMargin: 2));
            tile.AddThemeStyleboxOverride("disabled", normStyle);
            tile.AddThemeStyleboxOverride("focus", StoneUi.EmptyStyle);
            tile.Pressed += () => SelectCell(key);

            if (u != null)
            {
                int tokW = Math.Min(cellW - 6, 40);
                int tokH = Math.Min(cellH - 6, 35);
                var pic = Picture(tile, CampaignEdition.Path(Art.Art + $"token_{(u.Enemy ? 9 + u.Graphic : u.Graphic)}.png"),
                    (cellW - tokW) / 2, (cellH - tokH) / 2, tokW, tokH);
                pic.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            }

            if (impactHit)
            {
                var dmgBg = Put(tile, new ColorRect { Color = new Color(0.12f, 0.04f, 0.03f, 0.78f), MouseFilter = MouseFilterEnum.Ignore },
                    2, (cellH - 22) / 2, cellW - 4, 22);
                var dmgLbl = Put(dmgBg, new Label
                {
                    Text = _impactDamage.ToString(),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    MouseFilter = MouseFilterEnum.Ignore
                }, 0, 0, cellW - 4, 22);
                dmgLbl.AddThemeFontSizeOverride("font_size", 15);
                dmgLbl.AddThemeColorOverride("font_color", new Color("#fff1ac"));
            }
        }
    }

    void DrawCombatStatus(Control panel, int pw, int ph, CombatBattle battle, CombatBeat? beat)
    {
        string heading = beat != null ? GameText.F($"Round {_playingRound}")
            : battle.Outcome switch
            {
                CombatOutcome.Victory => "Victory",
                CombatOutcome.Defeat => "Party defeated",
                CombatOutcome.Retreat => "Retreat",
                _ => GameText.F($"Round {battle.Round}")
            };
        StoneUi.Heading(panel, heading, 14, 12, pw - 28, 22, 14,
            battle.Outcome == CombatOutcome.Defeat ? StoneUi.Warn : StoneUi.Amber, translate: beat == null && battle.Outcome != CombatOutcome.Ongoing);
        StoneUi.Rule(panel, 14, 38, pw - 28);

        int wellH = ph - 74;
        var well = StoneUi.Well(panel, 14, 46, pw - 28, wellH);
        int iw = pw - 48;

        if (beat != null || battle.Outcome != CombatOutcome.Ongoing)
        {
            string result = beat?.Text ?? (battle.Outcome switch
            {
                CombatOutcome.Victory => GameText.F($"{battle.Experience} experience. Press OK to search the fallen."),
                CombatOutcome.Defeat => "Your party fell. Press OK to continue or open Settings to load.",
                _ => "Your party escaped. Press OK to return."
            });
            StoneUi.Body(well, result, 10, 10, iw, wellH - 20, 13, StoneUi.Ivory);
        }
        else if (_fighter != null)
        {
            string current = _fighter.Order?.Kind switch
            {
                CombatOrderKind.Attack => GameText.F($"Attack {_fighter.OrderedTarget?.Name}"),
                CombatOrderKind.Cast => _fighter.Spells.FirstOrDefault(s => s.Id == _fighter.Order.SpellId)?.Name,
                CombatOrderKind.Move => "Move to selected field",
                CombatOrderKind.Parry => "Parry",
                CombatOrderKind.Flee => "Flee",
                _ => "Awaiting orders"
            } ?? "Awaiting orders";

            StoneUi.Body(well, _fighter.Name, 10, 8, iw, 20, 13, StoneUi.Amber, wrap: false, translate: false);
            StoneUi.Body(well, GameText.T(current), 10, 28, iw, 42, 13, StoneUi.Ivory, translate: false);
            StoneUi.Rule(well, 10, 74, iw, new Color(StoneUi.Brass.R, StoneUi.Brass.G, StoneUi.Brass.B, 0.25f));

            string prompt = _picking switch
            {
                CombatOrderKind.Attack => "Choose an enemy on the grid.",
                CombatOrderKind.Move => "Choose a highlighted field.",
                CombatOrderKind.Cast when _blinkSource == -1 => "Who will blink? Choose a portrait or a party field.",
                CombatOrderKind.Cast when _blinkSource >= 0 => GameText.F($"Where should {battle.At(_blinkSource.Value)?.Name} blink? Choose a free party field."),
                CombatOrderKind.Cast => "Choose a target on the grid or a portrait on the left.",
                _ => _battleNote
            };
            if (_picking == null && _fighter.Order is { BlinkSourceCell: >= 0 } blink)
                prompt = GameText.F($"{_fighter.OrderedTarget?.Name} → field {blink.TargetCell % 6 + 1}, {blink.TargetCell / 6 + 1}");
            StoneUi.Body(well, prompt, 10, 82, iw, wellH - 92, 12, StoneUi.Muted);
        }

        string footer = _autoBattle
            ? (_autoRoundsLeft < 0 ? GameText.T("Auto-battle active (Esc to stop)") : GameText.F($"Auto-battle · {_autoRoundsLeft + (Playback ? 1 : 0)} left"))
            : GameText.T("Right-click portrait: Inventory");
        StoneUi.Body(panel, footer, 14, ph - 24, pw - 28, 18, 11,
            _autoBattle ? StoneUi.Amber : StoneUi.Muted, wrap: false, translate: false);
    }

    void DrawBattleSpells(Control stage, int stageW, int stageH, Combatant member)
    {
        var shade = new ColorRect { Color = new Color(0.02f, 0.024f, 0.02f, 0.68f), MouseFilter = MouseFilterEnum.Stop, ZIndex = 60 };
        stage.AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        int pw = Math.Min(640, stageW - 40);
        int ph = Math.Min(470, stageH - 36);
        int px = (stageW - pw) / 2, py = (stageH - ph) / 2;
        var panel = StoneUi.Panel(shade, px, py, pw, ph, inset: false, brass: true);

        StoneUi.Heading(panel, GameText.F($"{member.Name} · Spells"), 18, 14, pw - 200, 24, 14, StoneUi.Amber, translate: false);
        StoneUi.Body(panel, $"SP  {member.Sp} / {member.MaxSp}", pw - 176, 14, 158, 24, 13, StoneUi.Mana,
            wrap: false, translate: false, align: HorizontalAlignment.Right, valign: VerticalAlignment.Center);
        StoneUi.Rule(panel, 18, 44, pw - 36);

        var all = member.Spells;
        var magicSpells = new List<CombatSpell>();
        var itemSpells = new List<(CombatSpell Spell, ItemDefinition Item, InventorySlot Slot, CombatSpell BaseSpell)>();
        var consumables = new List<(CombatSpell Spell, ItemDefinition Item, InventorySlot Slot, CombatSpell BaseSpell)>();
        foreach (var sp in all)
        {
            if (sp.ItemSpell == 0) { magicSpells.Add(sp); continue; }
            if (member.CastingItemFor(sp.Id) is not {} info) { itemSpells.Add((sp, Items.Get(1), default, sp)); continue; }
            if (info.Item.Type == "Potion" || info.Item.DestroyedOnUse && info.Item.Stackable)
                consumables.Add((sp, info.Item, info.Slot, info.BaseSpell));
            else
                itemSpells.Add((sp, info.Item, info.Slot, info.BaseSpell));
        }

        int listW = pw - 36;
        int listH = ph - 114;
        var listWell = StoneUi.Well(panel, 18, 52, listW, listH);
        var scroll = Put(listWell, new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }, 8, 8, listW - 16, listH - 16);
        StoneUi.StyleScrollBar(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 3);
        scroll.AddChild(list);

        int rowW = listW - 30;
        void Section(string caption, Color tint)
        {
            var bar = new Control { CustomMinimumSize = new Vector2(rowW, 20), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            var lbl = new Label
            {
                Text = GameText.T(caption), Position = new Vector2(4, 1), Size = new Vector2(rowW - 8, 18),
                VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore
            };
            lbl.AddThemeFontSizeOverride("font_size", 12);
            lbl.AddThemeColorOverride("font_color", tint);
            bar.AddChild(lbl);
            list.AddChild(bar);
        }

        void AddRow(CombatSpell spell, string title, string? sub, string badge, Color accent, Color rowFill, Color badgeColor, Texture2D? icon, bool disabled)
        {
            var b = new Button
            {
                Name = "Spell" + spell.Id, Text = "", CustomMinimumSize = new Vector2(rowW, 28),
                SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = disabled ? CursorShape.Arrow : CursorShape.PointingHand, Disabled = disabled
            };
            b.AddThemeStyleboxOverride("normal", StoneUi.MakeBarStyle(rowFill, new Color(accent.R, accent.G, accent.B, 0.45f), false));
            b.AddThemeStyleboxOverride("hover", StoneUi.MakeBarStyle(new Color(rowFill.R + 0.10f, rowFill.G + 0.10f, rowFill.B + 0.08f), accent, false));
            b.AddThemeStyleboxOverride("pressed", StoneUi.MakeBarStyle(StoneUi.PressedBg, StoneUi.Amber, true));
            b.AddThemeStyleboxOverride("disabled", StoneUi.MakeBarStyle(StoneUi.DisabledBg, new Color("#3f4137"), false));
            b.AddThemeStyleboxOverride("focus", StoneUi.EmptyStyle);

            var stripe = new ColorRect
            {
                Color = disabled ? new Color("#4c4c44") : accent, Position = new Vector2(2, 2), Size = new Vector2(4, 24),
                MouseFilter = MouseFilterEnum.Ignore
            };
            b.AddChild(stripe);
            int textX = 12;
            if (icon != null)
            {
                var pic = new TextureRect
                {
                    Texture = icon, Position = new Vector2(10, 3), Size = new Vector2(22, 22),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    TextureFilter = TextureFilterEnum.Nearest, MouseFilter = MouseFilterEnum.Ignore
                };
                if (disabled) pic.Modulate = new Color(0.6f, 0.6f, 0.6f);
                b.AddChild(pic);
                textX = 38;
            }
            string display = string.IsNullOrEmpty(sub) ? title : $"{title}  —  {sub}";
            var nameLbl = new Label
            {
                Text = display, Position = new Vector2(textX, 1), Size = new Vector2(rowW - textX - 108, 26),
                VerticalAlignment = VerticalAlignment.Center, ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Ignore
            };
            nameLbl.AddThemeFontSizeOverride("font_size", 13);
            nameLbl.AddThemeColorOverride("font_color", disabled ? StoneUi.Muted : StoneUi.Ivory);
            b.AddChild(nameLbl);

            var costLbl = new Label
            {
                Text = badge, Position = new Vector2(rowW - 104, 1), Size = new Vector2(94, 26),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore
            };
            costLbl.AddThemeFontSizeOverride("font_size", 12);
            costLbl.AddThemeColorOverride("font_color", disabled ? StoneUi.Warn : badgeColor);
            b.AddChild(costLbl);

            b.Pressed += () =>
            {
                _spellList = false; _picking = CombatOrderKind.Cast; _spell = spell.Id;
                if (spell.Target == "BattleField") { ActiveBattle!.ClearOrder(member); _blinkSource = -1; }
                if (spell.Target == "None") Assign(CombatOrderKind.Cast, member.Cell);
                else DrawCombat();
            };
            list.AddChild(b);
        }

        if (magicSpells.Count > 0)
        {
            Section("Magic spells", new Color("#8fb4e8"));
            foreach (var spell in magicSpells)
                AddRow(spell, spell.Name, null, $"{spell.Cost} SP",
                    new Color("#5c85c6"), new Color("#262d36"), new Color("#a7c8f2"), null, spell.Cost > member.Sp);
        }
        if (itemSpells.Count > 0)
        {
            Section("Spell items", new Color("#e6bc68"));
            foreach (var (spell, item, slot, baseSpell) in itemSpells)
            {
                string? sub = string.Equals(item.Title, baseSpell.Name, StringComparison.OrdinalIgnoreCase) ? null : baseSpell.Name;
                string charges = slot.Charges == 255 ? "∞" : $"×{Math.Max(1, slot.Charges)}";
                AddRow(spell, item.Title, sub, charges,
                    new Color("#d49c42"), new Color("#332d21"), new Color("#f0cb7e"), InventorySurface.Icon(item.GraphicIndex), false);
            }
        }
        if (consumables.Count > 0)
        {
            Section("Potions & consumables", new Color("#7ec79b"));
            foreach (var (spell, item, slot, baseSpell) in consumables)
            {
                bool spPotion = item.SpellSchool == "Function" && item.SpellIndex is >= 5 and <= 9;
                string? sub = string.Equals(item.Title, baseSpell.Name, StringComparison.OrdinalIgnoreCase) ? null : baseSpell.Name;
                int count = item.Stackable ? Math.Max(1, slot.Amount) : Math.Max(1, slot.Charges);
                AddRow(spell, item.Title, sub, $"×{count}",
                    spPotion ? new Color("#4f97bd") : new Color("#56a87a"),
                    spPotion ? new Color("#212f36") : new Color("#213229"),
                    spPotion ? new Color("#91cfe8") : new Color("#95deb2"),
                    InventorySurface.Icon(item.GraphicIndex), false);
            }
        }

        StoneUi.BarButton(panel, "Back   Esc", pw - 170, ph - 52, 152, 36,
            () => { _spellList = false; _picking = null; DrawCombat(); }, tip: "Close (Esc)");
    }

    void SelectFighter(Combatant u)
    {
        if (!CanCommand || !u.Alive || u.Enemy) return;
        _fighter = u; _picking = null; _blinkSource = null; _spellList = false;
        _battleNote = "Choose an order or start the round.";
        DrawCombat();
    }

    void SelectCell(int cell)
    {
        if (!CanCommand || _fighter == null) return;
        var occupant = ActiveBattle!.At(cell);
        if (_blinkSource == -1)
        {
            if (occupant is not { Enemy: false }) return;
            if (!ActiveBattle.CanBlinkMember(cell)) { CancelBlink(GameText.F($"{occupant.Name} cannot blink.")); return; }
            _blinkSource = cell; DrawCombat(); return;
        }
        if (_blinkSource >= 0 && !ActiveBattle.CanOrder(_fighter, CombatOrderKind.Cast, cell, _spell, _blinkSource.Value)) return;
        if (_picking is {} kind) Assign(kind, cell);
        else if (occupant is { Enemy: false }) SelectFighter(occupant);
        else Assign(occupant == null ? CombatOrderKind.Move : CombatOrderKind.Attack, cell);
    }

    void SelectOrder(CombatOrderKind kind)
    {
        if (!CanCommand || _fighter == null) return;
        _spell = 0; _blinkSource = null;
        if (kind is CombatOrderKind.Parry or CombatOrderKind.Flee) { Assign(kind, -1); return; }
        _picking = kind; _spellList = kind == CombatOrderKind.Cast; DrawCombat();
    }

    void Assign(CombatOrderKind kind, int cell)
    {
        if (!CanCommand || _fighter == null) return;
        if (!ActiveBattle!.SetOrder(_fighter, kind, cell, _spell, _blinkSource ?? -1))
        {
            _battleNote = "That field is out of reach."; _picking = null; _spellList = false; DrawCombat(); return;
        }
        _picking = null; _blinkSource = null; _spellList = false;
        _battleNote = kind == CombatOrderKind.Attack ? "Attack repeats while the fighters hold position." : "Order set.";
        DrawCombat();
    }

    void ClearSelected()
    {
        if (!CanCommand || _fighter == null) return;
        if (CancelBlink()) return;
        ActiveBattle!.ClearOrder(_fighter); _picking = null; _spellList = false; _battleNote = "Order cleared."; DrawCombat();
    }

    void ExecuteCombatRound(CombatBattle battle)
    {
        _picking = null; _playingRound = battle.Round; _shownUnits.Clear(); _departed.Clear();
        foreach (var u in battle.Units)
        {
            _shownUnits.Add(u, (u.Cell, u.Hp));
            if (u.Fled) _departed.Add(u);
        }
        battle.Difficulty = CurrentDifficulty; battle.GodMode = BattleGodMode;
        battle.ResolveRound(); NextCombatBeat();
    }

    void OnCombatEnter()
    {
        if (ActiveBattle is not {} battle || _spellList || _blinkSource != null) return;
        if (_autoBattle && Playback)
        {
            // Pressing Enter/Space during Auto-Battle fast-forwards the current round smoothly.
            _beat = -1;
            _battleNote = battle.LastBeats.LastOrDefault()?.Text ?? "";
            FinishRoundTransition(battle);
            return;
        }
        if (Playback) { _beat = -1; _battleNote = battle.LastBeats.LastOrDefault()?.Text ?? ""; DrawCombat(); return; }
        if (battle.Outcome != CombatOutcome.Ongoing) { FinishCombat(); return; }
        ExecuteCombatRound(battle);
    }

    void FinishRoundTransition(CombatBattle battle)
    {
        if (battle.Outcome != CombatOutcome.Ongoing)
        {
            StopAutoBattle();
            DrawCombat();
            return;
        }
        if (_autoBattle)
        {
            if (_autoRoundsLeft < 0 || _autoRoundsLeft > 0)
            {
                DrawCombat();
                if (_overlay != null && GodotObject.IsInstanceValid(_overlay))
                {
                    var nextTimer = new Timer { WaitTime = 0.18, OneShot = true };
                    _overlay.AddChild(nextTimer);
                    nextTimer.Timeout += () =>
                    {
                        if (_autoBattle && Page == "combat" && ActiveBattle == battle && !Playback)
                            StartAutoBattleRound();
                    };
                    nextTimer.Start();
                }
                return;
            }
            StopAutoBattle();
            _battleNote = "Auto-battle finished.";
        }
        DrawCombat();
    }

    void NextCombatBeat()
    {
        if (ActiveBattle is not {} battle) return;
        _beat++;
        if (_beat >= battle.LastBeats.Count)
        {
            _beat = -1;
            _battleNote = battle.LastBeats.LastOrDefault()?.Text ?? "";
            FinishRoundTransition(battle);
            return;
        }
        var beat = battle.LastBeats[_beat];
        _impactDamage = beat.Target is {} target ? Math.Max(0, _shownUnits[target].Hp - beat.TargetHp) : 0;
        if (beat.Actor is {} a)
        {
            _shownUnits[a] = (beat.ActorCell, _shownUnits[a].Hp);
            if (beat.Kind == CombatOrderKind.Flee) _departed.Add(a);
        }
        if (beat.Target is {} t) _shownUnits[t] = (beat.TargetCell, beat.TargetHp);
        DrawCombat();
    }

    internal bool CombatKey(Key key)
    {
        if (Page != "combat" || ActiveBattle == null) return false;
        switch (key)
        {
            case Key.Space or Key.Enter or Key.KpEnter: OnCombatEnter(); return true;
            case Key.A: SelectOrder(CombatOrderKind.Attack); return true;
            case Key.M: SelectOrder(CombatOrderKind.Move); return true;
            case Key.P: SelectOrder(CombatOrderKind.Parry); return true;
            case Key.F: SelectOrder(CombatOrderKind.Flee); return true;
            case Key.S: SelectOrder(CombatOrderKind.Cast); return true;
            case Key.Backspace: ClearSelected(); return true;
            case Key.Tab when CanCommand:
                var party = ActiveBattle.Units.Where(u => !u.Enemy && u.Alive).ToList();
                if (party.Count > 0) SelectFighter(party[(party.IndexOf(_fighter!) + 1) % party.Count]);
                return true;
            default: return false;
        }
    }

    bool CancelBlink(string message = "Blink cancelled.")
    {
        if (Page != "combat" || _blinkSource == null) return false;
        _blinkSource = null; _picking = null; _spellList = false; _battleNote = message; DrawCombat();
        return true;
    }

    internal bool HandleCombatEscape()
    {
        if (Page != "combat" || ActiveBattle == null) return false;
        if (_autoBattle)
        {
            StopAutoBattle();
            _battleNote = "Auto-battle stopped.";
            DrawCombat();
            return true;
        }
        if (_spellList)
        {
            _spellList = false; _picking = null; DrawCombat();
            return true;
        }
        if (_blinkSource != null) return CancelBlink();
        if (_picking != null)
        {
            _picking = null; _battleNote = "Choose orders, then press OK."; DrawCombat();
            return true;
        }
        return false;
    }
}
