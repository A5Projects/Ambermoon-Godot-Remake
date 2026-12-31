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
    internal double CurrentCombatBeatSeconds => _preferences.CombatBeatSeconds(_autoBattle);
    internal bool LastBeatPlayedSpellFx { get; private set; }
    internal string LastBeatSpellSpriteKey { get; private set; } = "";
    internal bool LastBeatPlayedDeathFx { get; private set; }
    Action<CombatOutcome>? _combatFinished;
    Combatant? _fighter;
    CombatOrderKind? _picking;
    int? _blinkSource;
    int _spell, _beat = -1, _playingRound, _returnSong, _impactDamage;
    bool _spellList, _introduceMonsters, _autoBattle, _autoPreserveManualOnce;
    int _autoRoundsLeft;
    string _battleNote = "";
    BattleScenery _battleScenery = new(5, 20);
    readonly Dictionary<Combatant, (int Cell, int Hp)> _shownUnits = new();
    readonly HashSet<Combatant> _departed = new();
    const int MaxCombatLogEntries = 60;
    sealed record CombatLogEntry(string Text, bool IsHeader = false, bool IsWarning = false);
    readonly List<CombatLogEntry> _combatLog = new();
    bool _outcomeLogged;
    internal IReadOnlyList<string> CombatLogLines => _combatLog.Select(e => e.Text).ToArray();

    void AppendCombatLog(string text, bool isHeader = false, bool isWarning = false)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        _combatLog.Add(new(text, isHeader, isWarning));
        while (_combatLog.Count > MaxCombatLogEntries)
            _combatLog.RemoveAt(0);
    }

    void AppendBeatLog(CombatBeat beat)
    {
        bool warn = beat.Target is { Enemy: false } && (beat.Hit || beat.TargetHp == 0);
        AppendCombatLog(beat.Text, isHeader: false, isWarning: warn);
    }

    (int Id, string Name, int OldLevel, int NewLevel)[] PreviewVictoryLevelUps(CombatBattle battle)
    {
        if (battle.Outcome != CombatOutcome.Victory || battle.Experience <= 0) return [];
        int survivors = battle.Units.Count(u => !u.Enemy && u.Alive && u.Source.Growth!.Race <= 8);
        if (survivors <= 0) return [];
        int share = battle.Experience / survivors;
        if (share <= 0) return [];
        var list = new List<(int, string, int, int)>();
        foreach (var member in battle.Units.Where(u => !u.Enemy && u.Alive && u.Source.Growth!.Race <= 8))
        {
            var d = Journal.Vitals.Development(member.Id);
            var g = CombatBattle.Profiles[member.Id].Growth!;
            int newXp = (int)Math.Clamp((long)d.Experience + share, 0, int.MaxValue);
            int nextLvl = d.Level;
            while (nextLvl < 50 && newXp >= g.Factor * (nextLvl + 1) * (nextLvl + 2) / 2)
                nextLvl++;
            if (nextLvl > d.Level)
                list.Add((member.Id, member.Name, d.Level, nextLvl));
        }
        return [.. list];
    }

    void LogCombatOutcomeIfEnded(CombatBattle battle)
    {
        if (_outcomeLogged || battle.Outcome == CombatOutcome.Ongoing) return;
        _outcomeLogged = true;
        switch (battle.Outcome)
        {
            case CombatOutcome.Victory:
                AppendCombatLog(GameText.F($"{battle.Experience} experience. Press OK to search the fallen."), isHeader: true);
                var lvlUps = PreviewVictoryLevelUps(battle);
                if (lvlUps.Length > 0)
                {
                    string summary = string.Join(", ", lvlUps.Select(u => $"{u.Name} ({u.OldLevel} → {u.NewLevel})"));
                    AppendCombatLog(GameText.F($"★ Level up: {summary}!"), isHeader: true);
                }
                break;
            case CombatOutcome.Defeat:
                AppendCombatLog(GameText.T("Your party fell. Press OK to continue or open Settings to load."), isWarning: true);
                break;
            default:
                AppendCombatLog(GameText.T("Your party escaped. Press OK to return."), isHeader: true);
                break;
        }
    }

    internal void OpenCombat(CombatBattle battle, Action<CombatOutcome> finished, BattleScenery? scenery = null)
    {
        ActiveBattle = battle;
        _inPartyMenu = false;
        _introduceMonsters = true;
        _autoBattle = false;
        _autoRoundsLeft = 0;
        _combatLog.Clear();
        _outcomeLogged = false;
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
        _shownUnits.Clear(); _departed.Clear(); _combatLog.Clear(); _outcomeLogged = false;
        _beat = -1; _spellList = false; LastBeatPlayedSpellFx = false; LastBeatSpellSpriteKey = ""; LastBeatPlayedDeathFx = false;
    }

    internal void StopAutoBattle()
    {
        _autoBattle = false;
        _autoPreserveManualOnce = false;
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
        _picking = null;
        _autoBattle = true;
        _autoPreserveManualOnce = true;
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
        bool preserveManual = _autoPreserveManualOnce;
        _autoPreserveManualOnce = false;
        battle.PlanAutoOrders(preserveManualOrders: preserveManual);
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
        var finish = _combatFinished;
        AbandonCombat();
        bool prevDefer = _deferLevelUpPopup;
        _deferLevelUpPopup = true;
        try
        {
            if (outcome != CombatOutcome.Defeat) Journal.Vitals.Record(battle);
            ClosePage();
            finish?.Invoke(outcome);
        }
        finally
        {
            _deferLevelUpPopup = prevDefer;
        }
        TryShowPendingLevelUps();
    }

    internal void WinCombat()
    {
        if (ActiveBattle is not {} battle || battle.Outcome != CombatOutcome.Ongoing) return;
        StopAutoBattle();
        battle.Win();
        _beat = -1; _battleNote = ""; _picking = null; _spellList = false;
        LogCombatOutcomeIfEnded(battle);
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
        var castSpell = _picking == CombatOrderKind.Cast && _fighter != null && !_spellList
            ? _fighter.Spells.FirstOrDefault(s => s.Id == _spell) : null;
        if (castSpell is { Target: "SingleFriend" or "AllFriends" } &&
            battle.CanOrder(_fighter!, CombatOrderKind.Cast, u.Cell, _spell))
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
        bool playSpellFx = Playback && !_autoBattle && activeBeat?.Kind == CombatOrderKind.Cast && activeBeat.SpellId > 0;
        bool playDeathFx = Playback && !_autoBattle && activeBeat is { IsDeath: true, Actor: { Enemy: true } } && activeBeat.ActorCell >= 0;
        LastBeatPlayedSpellFx = playSpellFx;
        LastBeatSpellSpriteKey = playSpellFx && activeBeat != null
            ? ResolveSpellSpriteKey(activeBeat.SpellId, activeBeat.SpellFailed, activeBeat.Actor is { Enemy: true })
            : "";
        LastBeatPlayedDeathFx = playDeathFx;
        double beatSeconds = _preferences.CombatBeatSeconds(_autoBattle);
        if (playSpellFx && !activeBeat!.SpellFailed)
            beatSeconds = Math.Max(beatSeconds, _preferences.CombatBeatSeconds(false) * 1.25);
        if (playDeathFx)
            beatSeconds = Math.Max(beatSeconds, _preferences.CombatBeatSeconds(false) * 1.35);

        var hurtEnemy = _impactDamage > 0 ? activeBeat?.Target : null;
        var dyingEnemy = playDeathFx ? activeBeat?.Actor : null;
        foreach (var u in battle.Units.Where(u => u.Enemy && (VisibleUnit(u) || hurtEnemy == u || dyingEnemy == u))
            .OrderBy(u => DisplayUnit(u).Cell))
        {
            int animation = (hurtEnemy == u || dyingEnemy == u) ? ((activeBeat!.TargetHp == 0 || dyingEnemy == u) && Art.HasAnimation(u, 5) ? 5 : 4) :
                activeBeat?.Actor == u ? activeBeat.Kind switch { CombatOrderKind.Attack => u.Ranged ? 2 : 1, CombatOrderKind.Cast => 3, _ => 0 } : 0;
            if (_introduceMonsters && Art.HasAnimation(u, 6)) animation = 6;
            var sprite = Art.Monster(view, u, DisplayUnit(u).Cell, RestoredArtwork, _battleScenery.Palette, animation);
            if (dyingEnemy == u && sprite != null)
            {
                float fadeSec = (float)Math.Max(0.10, beatSeconds * 0.36);
                var tw = sprite.CreateTween();
                if (u.Dissolved)
                    tw.TweenProperty(sprite, "scale", Vector2.Zero, fadeSec);
                else
                    tw.TweenProperty(sprite, "modulate:a", 0f, fadeSec);
            }
        }
        float animScale = _preferences.CombatAnimSpeedScale;
        if (!Mathf.IsEqualApprox(animScale, 1f))
            foreach (var sprite in view.GetChildren().OfType<AnimatedSprite2D>())
                if (sprite.Animation != "0") sprite.SpeedScale = animScale;
        _introduceMonsters = false;

        if (playSpellFx && activeBeat != null)
            AddPanoramaSpellFx(view, activeBeat, (float)Math.Max(0.16, beatSeconds * 0.90));
        if (playDeathFx && activeBeat != null)
            AddPanoramaDeathFx(view, activeBeat, (float)Math.Max(0.20, beatSeconds * 0.92));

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
        DrawBattleGrid(gridPanel, gridW, botH, battle, playSpellFx ? activeBeat : null, (float)Math.Max(0.14, beatSeconds * 0.86));
        DrawCombatCommands(cmdPanel, cmdW, botH, battle, hover);

        if (_spellList && _fighter != null) DrawBattleSpells(stage, w, h, _fighter);
        _primary = OnCombatEnter;

        if (Playback)
        {
            var timer = new Timer { WaitTime = beatSeconds, OneShot = true };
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
            () => { if (battle.Advance()) { _picking = null; _blinkSource = null; _battleNote = "The party advances."; AppendCombatLog(GameText.T("The party advances.")); DrawCombat(); } },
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

    static bool IsAimCellValid(CombatBattle battle, Combatant fighter, CombatSpell spell, int cell)
    {
        if (cell < 0 || cell >= 30) return false;
        return spell.Target switch
        {
            "EnemyRow" => battle.Units.Any(u => u.Alive && u.Enemy && u.Cell / 6 == cell / 6),
            "AllEnemies" => battle.Units.Any(u => u.Alive && u.Enemy),
            "AllFriends" => battle.Units.Any(u => u.Alive && !u.Enemy),
            _ => battle.CanOrder(fighter, CombatOrderKind.Cast, cell, spell.Id, -1)
        };
    }

    internal static HashSet<int> AimHighlightCells(CombatBattle battle, Combatant? fighter, CombatSpell? spell, int hoveredCell)
    {
        var cells = new HashSet<int>();
        if (fighter == null || spell == null || hoveredCell < 0 || hoveredCell >= 30) return cells;
        if (!IsAimCellValid(battle, fighter, spell, hoveredCell)) return cells;
        switch (spell.Target)
        {
            case "EnemyRow":
            {
                int row = hoveredCell / 6;
                for (int col = 0; col < 6; col++) cells.Add(row * 6 + col);
                break;
            }
            case "AllEnemies":
                foreach (var u in battle.Units)
                    if (u.Alive && u.Enemy) cells.Add(u.Cell);
                break;
            case "AllFriends":
                foreach (var u in battle.Units)
                    if (u.Alive && !u.Enemy) cells.Add(u.Cell);
                break;
            default:
                cells.Add(hoveredCell);
                break;
        }
        return cells;
    }

    void DrawBattleGrid(Control panel, int pw, int ph, CombatBattle battle, CombatBeat? spellBeat = null, float spellDuration = 0.52f)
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

        var aimSpell = CanCommand && _picking == CombatOrderKind.Cast && _fighter != null && !_spellList && _blinkSource == null
            ? _fighter.Spells.FirstOrDefault(s => s.Id == _spell)
            : null;
        var orderedCastSpell = !Playback && _fighter?.Order is { Kind: CombatOrderKind.Cast, TargetCell: >= 0 } ordCast
            ? _fighter.Spells.FirstOrDefault(s => s.Id == ordCast.SpellId)
            : null;

        var gridTiles = new Button[30];
        var baseNormStyles = new StyleBoxFlat[30];
        var baseHoverStyles = new StyleBoxFlat[30];
        var cellOccupied = new bool[30];
        var aimStyleEmpty = StoneUi.MakeBarStyle(new Color("#4c5c2d"), new Color("#c8f06e"), sunken: false, rightMargin: 2);
        var aimStyleTarget = StoneUi.MakeBarStyle(new Color("#7b6220"), new Color("#ffef85"), sunken: false, rightMargin: 2);
        int hoveredCell = -1;

        void ApplyAimHover(int hover)
        {
            hoveredCell = hover;
            if (aimSpell == null) return;
            var highlighted = AimHighlightCells(battle, _fighter, aimSpell, hover);
            for (int c = 0; c < 30; c++)
            {
                bool hi = highlighted.Contains(c);
                gridTiles[c].SetMeta("aim_highlighted", hi);
                if (hi)
                {
                    var st = cellOccupied[c] ? aimStyleTarget : aimStyleEmpty;
                    gridTiles[c].AddThemeStyleboxOverride("normal", st);
                    gridTiles[c].AddThemeStyleboxOverride("hover", st);
                }
                else
                {
                    gridTiles[c].AddThemeStyleboxOverride("normal", baseNormStyles[c]);
                    gridTiles[c].AddThemeStyleboxOverride("hover", baseHoverStyles[c]);
                }
            }
        }

        for (int cell = 0; cell < 30; cell++)
        {
            int key = cell;
            int col = cell % 6, row = cell / 6;
            int x = startX + col * (cellW + gap);
            int y = startY + row * (cellH + gap) + (row >= 3 ? 8 : 0);

            var u = battle.Units.FirstOrDefault(unit => VisibleUnit(unit) && DisplayUnit(unit).Cell == key);
            cellOccupied[cell] = u != null;
            bool valid = _picking is {} kind && CanCommand && _fighter != null && !_spellList &&
                (_blinkSource == -1
                    ? battle.CanBlinkMember(cell)
                    : aimSpell != null
                        ? IsAimCellValid(battle, _fighter, aimSpell, cell)
                        : battle.CanOrder(_fighter, kind, cell, _spell, _blinkSource ?? -1));
            bool multiAim = aimSpell != null && aimSpell.Target is "EnemyRow" or "AllEnemies" or "AllFriends";
            bool showBaseValid = valid && (!multiAim || aimSpell!.Target switch
            {
                "AllEnemies" => u is { Enemy: true },
                "AllFriends" => u is { Enemy: false },
                _ => false
            });
            bool showRowValid = valid && aimSpell?.Target == "EnemyRow";
            bool blockedReserve = !valid && _blinkSource >= 0 && cell >= 18 && u == null && battle.ReservedByAlly(_fighter!, cell);
            bool orderedMark = !Playback && (_blinkSource == cell || _fighter?.Order is { TargetCell: >= 0 } order &&
                (orderedCastSpell?.Target switch
                {
                    "EnemyRow" => cell / 6 == order.TargetCell / 6,
                    "AllEnemies" => u is { Enemy: true },
                    "AllFriends" => u is { Enemy: false },
                    _ => order.TargetCell == cell && u != _fighter || order.BlinkSourceCell == cell
                }));
            bool blinkPlay = Playback && battle.LastBeats[_beat] is { BlinkFrom: >= 0 } blink &&
                (cell == blink.BlinkFrom || cell == blink.TargetCell);
            bool impactHit = Playback && _impactDamage > 0 && battle.LastBeats[_beat].TargetCell == cell;
            bool deathHit = Playback && battle.LastBeats[_beat] is { IsDeath: true, Actor: { Enemy: true } } dBeat && dBeat.ActorCell == cell;
            bool isActiveFighter = u != null && u == _fighter && !Playback;

            var bg = (impactHit || deathHit) ? new Color("#552620")
                : showBaseValid ? new Color("#4d4a2e")
                : showRowValid ? new Color("#363a2c")
                : row < 3 ? new Color("#2c302b") : new Color("#33372c");
            var border = (impactHit || deathHit) ? new Color("#e75d3e")
                : isActiveFighter ? StoneUi.Amber
                : orderedMark ? new Color("#e08a4c")
                : blinkPlay ? new Color("#b0bcf2")
                : blockedReserve ? new Color("#b6564b")
                : showBaseValid ? new Color("#d4bc6c")
                : showRowValid ? new Color("#747656")
                : new Color("#515446");

            var tile = Put(panel, new Button
            {
                Name = "Tile" + cell,
                Text = "",
                FocusMode = FocusModeEnum.None,
                Disabled = !CanCommand,
                MouseDefaultCursorShape = CanCommand ? CursorShape.PointingHand : CursorShape.Arrow
            }, x, y, cellW, cellH);
            tile.SetMeta("aim_highlighted", false);

            string tip = u == null
                ? GameText.F($"Field {col + 1},{row + 1}")
                : u.Name + "   " + GameText.F($"HP {DisplayUnit(u).Hp}/{u.MaxHp}");
            if (u != null && u.Conditions != CombatCondition.None) tip += "\n" + GameText.Conditions(u.Conditions);
            tile.TooltipText = tip;

            var normStyle = StoneUi.MakeBarStyle(bg, border, sunken: false, rightMargin: 2);
            var hovStyle = StoneUi.MakeBarStyle(new Color(bg.R + 0.10f, bg.G + 0.10f, bg.B + 0.07f), StoneUi.Amber, sunken: false, rightMargin: 2);
            gridTiles[cell] = tile;
            baseNormStyles[cell] = normStyle;
            baseHoverStyles[cell] = hovStyle;
            tile.AddThemeStyleboxOverride("normal", normStyle);
            tile.AddThemeStyleboxOverride("hover", hovStyle);
            tile.AddThemeStyleboxOverride("pressed", StoneUi.MakeBarStyle(StoneUi.PressedBg, StoneUi.Amber, sunken: true, rightMargin: 2));
            tile.AddThemeStyleboxOverride("disabled", normStyle);
            tile.AddThemeStyleboxOverride("focus", StoneUi.EmptyStyle);
            tile.Pressed += () => SelectCell(key);
            tile.MouseEntered += () => ApplyAimHover(key);
            tile.MouseExited += () => { if (hoveredCell == key) ApplyAimHover(-1); };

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

        if (spellBeat != null)
        {
            Vector2 CellCenter(int c)
            {
                int cc = Math.Clamp(c, 0, 29);
                int col = cc % 6, row = cc / 6;
                float cx = startX + col * (cellW + gap) + cellW * 0.5f;
                float cy = startY + row * (cellH + gap) + (row >= 3 ? 8 : 0) + cellH * 0.5f;
                return new Vector2(cx, cy);
            }
            var theme = ClassifySpellFx(spellBeat.SpellId, spellBeat.SpellFailed);
            int fromCell = spellBeat.BlinkFrom >= 0 ? spellBeat.BlinkFrom : spellBeat.ActorCell;
            int toCell = spellBeat.TargetCell >= 0 ? spellBeat.TargetCell : fromCell;
            if (fromCell >= 0)
            {
                var fromPos = CellCenter(fromCell);
                var toPos = CellCenter(toCell >= 0 ? toCell : fromCell);
                var partyRect = new Rect2(startX, startY + 3 * (cellH + gap) + 8, gridTotalW, 2 * cellH + gap);
                var fx = new CombatGridSpellFx(fromPos, toPos, theme, spellDuration, Math.Min(cellW, cellH), partyRect)
                {
                    Name = "CombatGridSpellFx",
                    Size = new Vector2(pw, ph),
                    MouseFilter = MouseFilterEnum.Ignore,
                    ZIndex = 45
                };
                panel.AddChild(fx);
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
        StoneUi.Heading(panel, heading, 14, 10, pw - 28, 22, 14,
            battle.Outcome == CombatOutcome.Defeat ? StoneUi.Warn : StoneUi.Amber, translate: beat == null && battle.Outcome != CombatOutcome.Ongoing);
        StoneUi.Rule(panel, 14, 34, pw - 28);

        int areaY = 40;
        int areaH = ph - areaY - 26;
        int areaW = pw - 28;
        bool planning = beat == null && battle.Outcome == CombatOutcome.Ongoing && _fighter != null;

        void DrawRollingLog(int ly, int lh)
        {
            var logWell = StoneUi.Well(panel, 14, ly, areaW, lh);
            var scroll = Put(logWell, new ScrollContainer
            {
                Name = "CombatLogScroll",
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
                MouseFilter = MouseFilterEnum.Pass
            }, 6, 5, areaW - 12, lh - 10);
            StoneUi.StyleScrollBar(scroll);

            var list = new VBoxContainer
            {
                Name = "CombatLogList",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore
            };
            list.AddThemeConstantOverride("separation", 3);
            scroll.AddChild(list);

            int latestIdx = -1;
            for (int i = _combatLog.Count - 1; i >= 0; i--)
                if (!_combatLog[i].IsHeader) { latestIdx = i; break; }
            if (latestIdx < 0) latestIdx = _combatLog.Count - 1;

            for (int i = 0; i < _combatLog.Count; i++)
            {
                var entry = _combatLog[i];
                bool isLatest = i == latestIdx;
                if (entry.IsHeader)
                {
                    var hdr = new Label
                    {
                        Text = entry.Text,
                        AutowrapMode = TextServer.AutowrapMode.WordSmart,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        SizeFlagsHorizontal = SizeFlags.ExpandFill,
                        MouseFilter = MouseFilterEnum.Ignore
                    };
                    hdr.AddThemeFontSizeOverride("font_size", 11);
                    hdr.AddThemeColorOverride("font_color", new Color(StoneUi.Amber.R, StoneUi.Amber.G, StoneUi.Amber.B, 0.88f));
                    list.AddChild(hdr);
                    continue;
                }

                var lbl = new Label
                {
                    Text = entry.Text,
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    MouseFilter = MouseFilterEnum.Ignore
                };
                lbl.AddThemeFontSizeOverride("font_size", isLatest ? 12 : 11);
                lbl.AddThemeConstantOverride("line_spacing", 1);
                lbl.AddThemeColorOverride("font_color", isLatest
                    ? (entry.IsWarning ? StoneUi.Warn : StoneUi.Ivory)
                    : (entry.IsWarning ? new Color("#c27b70") : new Color("#aba796")));

                if (isLatest)
                {
                    var box = new PanelContainer
                    {
                        Name = "CombatLogLatest",
                        SizeFlagsHorizontal = SizeFlags.ExpandFill,
                        MouseFilter = MouseFilterEnum.Ignore
                    };
                    var st = new StyleBoxFlat
                    {
                        BgColor = entry.IsWarning
                            ? new Color(0.62f, 0.22f, 0.18f, 0.16f)
                            : new Color(0.95f, 0.84f, 0.56f, 0.10f),
                        BorderColor = entry.IsWarning ? StoneUi.Warn : StoneUi.Amber,
                        BorderWidthLeft = 2,
                        ContentMarginLeft = 6,
                        ContentMarginRight = 4,
                        ContentMarginTop = 2,
                        ContentMarginBottom = 2
                    };
                    box.AddThemeStyleboxOverride("panel", st);
                    box.AddChild(lbl);
                    list.AddChild(box);
                }
                else
                {
                    var padBox = new MarginContainer
                    {
                        SizeFlagsHorizontal = SizeFlags.ExpandFill,
                        MouseFilter = MouseFilterEnum.Ignore
                    };
                    padBox.AddThemeConstantOverride("margin_left", 6);
                    padBox.AddThemeConstantOverride("margin_right", 4);
                    padBox.AddChild(lbl);
                    list.AddChild(padBox);
                }
            }

            var scrollRef = scroll;
            Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(scrollRef))
                    scrollRef.ScrollVertical = (int)scrollRef.GetVScrollBar().MaxValue;
            }).CallDeferred();
        }

        if (!planning)
        {
            if (_combatLog.Count == 0 && battle.Outcome != CombatOutcome.Ongoing)
                LogCombatOutcomeIfEnded(battle);
            int logTop = areaY;
            int logHeight = areaH;
            if (beat == null && battle.Outcome == CombatOutcome.Victory)
            {
                var lvlUps = PreviewVictoryLevelUps(battle);
                if (lvlUps.Length > 0)
                {
                    const int bannerH = 42;
                    var banner = new Panel { Name = "CombatVictoryLevelUpBanner", MouseFilter = MouseFilterEnum.Stop };
                    var bst = new StyleBoxFlat
                    {
                        BgColor = new Color(0.24f, 0.19f, 0.07f, 0.96f),
                        BorderColor = StoneUi.Amber,
                        CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4, CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4
                    };
                    bst.SetBorderWidthAll(1);
                    banner.AddThemeStyleboxOverride("panel", bst);
                    string names = string.Join(", ", lvlUps.Select(u => $"{u.Name} ({u.OldLevel} → {u.NewLevel})"));
                    banner.TooltipText = $"{GameText.T("Level up!")} {names}";
                    Put(panel, banner, 14, areaY, areaW, bannerH);
                    StoneUi.Body(banner, GameText.T("★ LEVEL UP!"), 8, 2, areaW - 16, 17, 12, StoneUi.Amber, wrap: false, translate: false);
                    var subLbl = StoneUi.Body(banner, names, 8, 20, areaW - 16, 18, 11, StoneUi.Ivory, wrap: false, translate: false);
                    subLbl.ClipText = true;
                    subLbl.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                    logTop = areaY + bannerH + 6;
                    logHeight = Math.Max(60, areaH - bannerH - 6);
                }
            }
            DrawRollingLog(logTop, logHeight);
        }
        else
        {
            var fighter = _fighter!;
            var aimPromptSpell = _picking == CombatOrderKind.Cast && _blinkSource == null
                ? fighter.Spells.FirstOrDefault(s => s.Id == _spell) : null;
            string current = aimPromptSpell?.Name ?? fighter.Order?.Kind switch
            {
                CombatOrderKind.Attack => GameText.F($"Attack {fighter.OrderedTarget?.Name}"),
                CombatOrderKind.Cast => fighter.Spells.FirstOrDefault(s => s.Id == fighter.Order.SpellId)?.Name,
                CombatOrderKind.Move => "Move to selected field",
                CombatOrderKind.Parry => "Parry",
                CombatOrderKind.Flee => "Flee",
                _ => "Awaiting orders"
            } ?? "Awaiting orders";

            string prompt = _picking switch
            {
                CombatOrderKind.Attack => "Choose an enemy on the grid.",
                CombatOrderKind.Move => "Choose a highlighted field.",
                CombatOrderKind.Cast when _blinkSource == -1 => "Who will blink? Choose a portrait or a party field.",
                CombatOrderKind.Cast when _blinkSource >= 0 => GameText.F($"Where should {battle.At(_blinkSource.Value)?.Name} blink? Choose a free party field."),
                CombatOrderKind.Cast when aimPromptSpell?.Target == "EnemyRow" => "Choose any field in the target row.",
                CombatOrderKind.Cast when aimPromptSpell?.Target == "AllEnemies" => "Click anywhere on the grid to target all enemies.",
                CombatOrderKind.Cast when aimPromptSpell?.Target == "AllFriends" => "Click anywhere on the grid to target the whole party.",
                CombatOrderKind.Cast => "Choose a target on the grid or a portrait on the left.",
                _ => _battleNote
            };
            if (_picking == null && fighter.Order is { BlinkSourceCell: >= 0 } blink)
                prompt = GameText.F($"{fighter.OrderedTarget?.Name} → field {blink.TargetCell % 6 + 1}, {blink.TargetCell / 6 + 1}");

            if (_combatLog.Count == 0)
            {
                var well = StoneUi.Well(panel, 14, areaY, areaW, areaH);
                int iw = areaW - 20;
                StoneUi.Body(well, fighter.Name, 10, 8, iw, 20, 13, StoneUi.Amber, wrap: false, translate: false);
                StoneUi.Body(well, GameText.T(current), 10, 28, iw, 40, 13, StoneUi.Ivory, translate: false);
                StoneUi.Rule(well, 10, 72, iw, new Color(StoneUi.Brass.R, StoneUi.Brass.G, StoneUi.Brass.B, 0.25f));
                StoneUi.Body(well, prompt, 10, 80, iw, areaH - 88, 12, StoneUi.Muted);
            }
            else
            {
                const int planH = 66;
                var planWell = StoneUi.Well(panel, 14, areaY, areaW, planH);
                int iw = areaW - 16;
                StoneUi.Body(planWell, fighter.Name, 8, 4, iw, 16, 12, StoneUi.Amber, wrap: false, translate: false);
                var ordLbl = StoneUi.Body(planWell, GameText.T(current), 8, 20, iw, 16, 12, StoneUi.Ivory, wrap: false, translate: false);
                ordLbl.ClipText = true;
                ordLbl.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                string shownPrompt = _picking == null && _combatLog.Count > 0 && prompt == _combatLog[^1].Text
                    ? "Choose orders, then press OK." : prompt;
                StoneUi.Body(planWell, shownPrompt, 8, 37, iw, 26, 11, StoneUi.Muted);

                int logY = areaY + planH + 6;
                int logH = Math.Max(60, areaH - planH - 6);
                DrawRollingLog(logY, logH);
            }
        }

        string footer = _autoBattle
            ? (_autoRoundsLeft < 0 ? GameText.T("Auto-battle active (Esc to stop)") : GameText.F($"Auto-battle · {_autoRoundsLeft + (Playback ? 1 : 0)} left"))
            : GameText.T("Right-click portrait: Inventory");
        StoneUi.Body(panel, footer, 14, ph - 22, pw - 28, 18, 11,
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
        if (_picking is {} kind)
        {
            if (kind == CombatOrderKind.Cast && _blinkSource == null &&
                _fighter.Spells.FirstOrDefault(s => s.Id == _spell) is {} aimSpell &&
                !IsAimCellValid(ActiveBattle, _fighter, aimSpell, cell))
                return;
            Assign(kind, cell);
        }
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
        AppendCombatLog($"— {GameText.F($"Round {_playingRound}")} —", isHeader: true);
        battle.Difficulty = CurrentDifficulty; battle.GodMode = BattleGodMode;
        battle.ResolveRound(); NextCombatBeat();
    }

    void FlushRemainingBeatLogs(CombatBattle battle)
    {
        for (int i = Math.Max(0, _beat + 1); i < battle.LastBeats.Count; i++)
            AppendBeatLog(battle.LastBeats[i]);
    }

    void OnCombatEnter()
    {
        if (ActiveBattle is not {} battle || _spellList || _blinkSource != null) return;
        if (_autoBattle && Playback)
        {
            // Pressing Enter/Space during Auto-Battle fast-forwards the current round smoothly.
            FlushRemainingBeatLogs(battle);
            _beat = -1;
            _battleNote = battle.LastBeats.LastOrDefault()?.Text ?? "";
            FinishRoundTransition(battle);
            return;
        }
        if (Playback)
        {
            FlushRemainingBeatLogs(battle);
            _beat = -1;
            _battleNote = battle.LastBeats.LastOrDefault()?.Text ?? "";
            LogCombatOutcomeIfEnded(battle);
            DrawCombat();
            return;
        }
        if (battle.Outcome != CombatOutcome.Ongoing) { FinishCombat(); return; }
        ExecuteCombatRound(battle);
    }

    void FinishRoundTransition(CombatBattle battle)
    {
        if (battle.Outcome != CombatOutcome.Ongoing)
        {
            StopAutoBattle();
            LogCombatOutcomeIfEnded(battle);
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
                    var nextTimer = new Timer { WaitTime = _preferences.AutoRoundGapSeconds, OneShot = true };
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
        AppendBeatLog(beat);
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

    internal enum SpellFxKind { Bolt, Lightning, Falling, Cloud, Heal, Buff, Blink, Drain, Fizzle }
    internal readonly record struct SpellFxTheme(SpellFxKind Kind, Color Core, Color Mid, Color Outer, bool PartyWide = false, bool PillarUp = false);

    internal static SpellFxTheme ClassifySpellFx(int spellId, bool failed)
    {
        if (failed)
            return new(SpellFxKind.Fizzle, new("#ecead8"), new("#9e9d8e"), new("#5c5c52"));
        return spellId switch
        {
            39 => new(SpellFxKind.Blink, new("#ffffff"), new("#98dcff"), new("#b88eff")),
            116 => new(SpellFxKind.Falling, new("#fff8cc"), new("#ff8c24"), new("#d92b14"), PillarUp: true),
            >= 113 and <= 115 => new(SpellFxKind.Bolt, new("#fff6c4"), new("#ff8a24"), new("#d92b14")),
            119 or 120 => new(SpellFxKind.Falling, new("#ffffff"), new("#86e5ff"), new("#257ad9")),
            117 or 118 => new(SpellFxKind.Bolt, new("#ffffff"), new("#86e5ff"), new("#257ad9")),
            111 => new(SpellFxKind.Lightning, new("#ffffff"), new("#ffeb75"), new("#6b90ff")),
            109 or 110 or 112 => new(SpellFxKind.Lightning, new("#ffffff"), new("#b0e2ff"), new("#5d84e8")),
            105 => new(SpellFxKind.Bolt, new("#f0d7a8"), new("#a8733c"), new("#5e3c1f")),
            >= 106 and <= 108 => new(SpellFxKind.Falling, new("#f0d7a8"), new("#a8733c"), new("#5e3c1f")),
            12 or 13 or 14 => new(SpellFxKind.Lightning, new("#ffffff"), new("#ffe680"), new("#d9961e")),
            >= 185 and <= 189 => new(SpellFxKind.Heal, new("#f0fbff"), new("#68c4ff"), new("#3070d4")),
            1 or 2 or 3 or 4 or 5 or 6 or 7 or 8 or 9 or 10 or 11 or 18 or 19 or 21 or 22 or 26 or 27 or 30 or 190 =>
                new(SpellFxKind.Heal, new("#f4fff2"), new("#7cf2a6"), new("#ffd966")),
            >= 192 and <= 199 => new(SpellFxKind.Buff, new("#fff7d6"), new("#f0c659"), new("#b57c24")),
            94 or 96 or 103 or 201 => new(SpellFxKind.Cloud, new("#d6ff9e"), new("#6ae046"), new("#28781e")),
            93 or 95 or >= 97 and <= 102 => new(SpellFxKind.Cloud, new("#f0d4ff"), new("#b86ef5"), new("#58258f")),
            58 or 59 or 104 => new(SpellFxKind.Drain, new("#ffd4e2"), new("#ff4a7e"), new("#7a143e")),
            41 or >= 44 and <= 55 or 61 or 77 => new(SpellFxKind.Buff, new("#f2f7ff"), new("#8ec6ff"), new("#f2cd6b"),
                PartyWide: spellId is 41 or >= 44 and <= 52 or 55 or 77),
            _ => new(SpellFxKind.Bolt, new("#fff5d1"), new("#b598ff"), new("#6342c7"))
        };
    }

    internal static string ResolveSpellSpriteKey(int spellId, bool failed, bool fromEnemy = false)
    {
        if (failed) return "SpellBlock";
        return spellId switch
        {
            12 or 13 or 14 => "HolyBeam",
            36 or 60 => "BigFlameGhost",
            39 => "SpellBlock",
            58 => "BlueBeam",
            59 or 84 => "GreenBeam",
            91 or 92 => fromEnemy ? "MagicProjectileMonster" : "MagicProjectileHuman",
            93 => "IconParalyze",
            94 => "IconPoison",
            95 => "IconPetrify",
            96 => "IconDisease",
            97 => "IconAging",
            98 => "IconIrritation",
            99 => "IconMadness",
            100 => "IconSleep",
            101 => "IconPanic",
            102 => "IconBlind",
            103 => "IconDrugs",
            105 or 106 => "LargeStone",
            107 or 108 => "Landslide",
            109 or 110 or 112 => "Whirlwind",
            111 => "Lightning",
            113 or 114 => "FireBall",
            115 or 116 => "BigFlame",
            117 => "Waterdrop",
            118 or 120 => "IceBall",
            119 => "IceBlock",
            1 or 2 or 3 or 4 or 5 or 6 or 7 or 8 or 9 or 10 or 11 or 18 or 19 or 21 or 22 or 26 or 27 or 30 or 54 or 55 or (>= 185 and <= 190) => "HealingStar",
            _ => "GreenStar"
        };
    }

    static Vector2 ForegroundSlotPoint(int cell, float y = 248f)
    {
        int col = Math.Clamp(cell >= 0 ? cell % 6 : 2, 0, 5);
        return new Vector2(120f + col * 144f, y);
    }

    void AddPanoramaSpellFx(Control view, CombatBeat beat, float duration)
    {
        bool targetIsEnemy = beat.Target is { Enemy: true } && beat.TargetCell >= 0;
        bool actorIsEnemy = beat.Actor is { Enemy: true } && beat.ActorCell >= 0;
        bool fromEnemy = actorIsEnemy && !targetIsEnemy;

        Vector2 ground, center, top, origin;
        float rowScale;
        if (targetIsEnemy)
        {
            (ground, center, top, rowScale) = Art.MonsterPanoramaAnchor(beat.TargetCell, beat.Target!.Id);
            origin = actorIsEnemy
                ? Art.MonsterPanoramaAnchor(beat.ActorCell, beat.Actor!.Id).Center
                : new Vector2(beat.ActorCell >= 0 && beat.ActorCell % 6 < 3 ? 96f : 864f, 236f);
        }
        else if (fromEnemy)
        {
            var src = Art.MonsterPanoramaAnchor(beat.ActorCell, beat.Actor!.Id);
            origin = src.Center;
            int slotCell = beat.TargetCell >= 0 ? beat.TargetCell : 20;
            ground = ForegroundSlotPoint(slotCell, 282f);
            center = ForegroundSlotPoint(slotCell, 168f);
            top = ForegroundSlotPoint(slotCell, 36f);
            rowScale = 1.65f;
        }
        else
        {
            int slotCell = beat.TargetCell >= 0 ? beat.TargetCell : (beat.ActorCell >= 0 ? beat.ActorCell : 20);
            origin = ForegroundSlotPoint(beat.ActorCell >= 0 ? beat.ActorCell : slotCell, 240f);
            ground = ForegroundSlotPoint(slotCell, 276f);
            center = ForegroundSlotPoint(slotCell, 150f);
            top = ForegroundSlotPoint(slotCell, 26f);
            rowScale = 1.25f;
        }

        int targetRow = targetIsEnemy ? Math.Clamp(beat.TargetCell / 6, 0, 3) : 2;
        var fx = new CombatPanoramaSpellFx(
            beat.SpellId, beat.SpellFailed, fromEnemy, targetIsEnemy, targetRow,
            origin, ground, center, top, rowScale, duration)
        {
            Name = "CombatPanoramaSpellFx",
            Size = new Vector2(960, 285),
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Nearest,
            ZIndex = 40
        };
        view.AddChild(fx);
    }

    void AddPanoramaDeathFx(Control view, CombatBeat beat, float duration)
    {
        if (beat.Actor is not { Enemy: true } dead || beat.ActorCell < 0) return;
        var (ground, center, _, rowScale) = Art.MonsterPanoramaAnchor(beat.ActorCell, dead.Id);
        var fx = new CombatPanoramaDeathFx(ground, center, rowScale, duration, dead.Dissolved)
        {
            Name = "CombatPanoramaDeathFx",
            Size = new Vector2(960, 285),
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Nearest,
            ZIndex = 42
        };
        view.AddChild(fx);
    }

    sealed partial class CombatGridSpellFx : Control
    {
        readonly Vector2 _from, _to;
        readonly SpellFxTheme _theme;
        readonly float _duration, _cellSize;
        readonly Rect2 _partyRect;
        float _elapsed;

        public CombatGridSpellFx() { _theme = new(SpellFxKind.Bolt, Colors.White, Colors.Gold, Colors.Orange); _duration = 0.5f; _cellSize = 40f; }

        internal CombatGridSpellFx(Vector2 from, Vector2 to, SpellFxTheme theme, float duration, float cellSize, Rect2 partyRect)
        {
            _from = from;
            _to = to;
            _theme = theme;
            _duration = Math.Max(0.12f, duration);
            _cellSize = Math.Max(24f, cellSize);
            _partyRect = partyRect;
            _elapsed = _duration * 0.08f; // Visible immediately on first rendered frame.
        }

        public override void _Process(double delta)
        {
            _elapsed += (float)delta;
            QueueRedraw();
            if (_elapsed >= _duration) SetProcess(false);
        }

        static Color Alpha(Color c, float a) => new(c.R, c.G, c.B, Math.Clamp(a, 0f, 1f));

        public override void _Draw()
        {
            float t = Math.Clamp(_elapsed / _duration, 0f, 1f);
            bool hasTravel = _from.DistanceSquaredTo(_to) > 4f && !_theme.PartyWide;
            float rBase = _cellSize * 0.42f;

            if (_theme.Kind == SpellFxKind.Fizzle)
            {
                Vector2 at = hasTravel ? _to : _from;
                float fade = 1f - t;
                DrawArc(at, rBase * (0.35f + t * 0.65f), 0f, Mathf.Tau, 24, Alpha(_theme.Mid, fade * 0.7f), 2f, true);
                for (int i = 0; i < 6; i++)
                {
                    float ang = i * Mathf.Tau / 6f + t * 1.4f;
                    var p = at + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (rBase * (0.25f + t * 0.65f));
                    DrawCircle(p, 2.5f * fade + 0.5f, Alpha(_theme.Core, fade * 0.65f));
                }
                return;
            }

            // Party-wide buff aura shimmer across the party rows.
            if (_theme.PartyWide)
            {
                float wave = Mathf.Sin(t * Mathf.Pi);
                DrawRect(_partyRect, Alpha(_theme.Mid, wave * 0.16f), true);
                DrawRect(_partyRect, Alpha(_theme.Outer, wave * 0.78f), false, 2.5f);
                for (int i = 0; i < 12; i++)
                {
                    float frac = (i + 0.5f) / 12f;
                    float sx = _partyRect.Position.X + frac * _partyRect.Size.X;
                    float sy = _partyRect.End.Y - ((t * 1.2f + (i % 3) * 0.25f) % 1f) * _partyRect.Size.Y;
                    DrawCircle(new Vector2(sx, sy), 2.8f, Alpha(_theme.Core, wave * 0.85f));
                }
                DrawArc(_from, rBase * (0.4f + t * 0.7f), 0f, Mathf.Tau, 28, Alpha(_theme.Core, (1f - t) * 0.8f), 2.2f, true);
                return;
            }

            // Cast origin glow ring (first 40% of beat).
            if (t < 0.45f)
            {
                float ct = t / 0.45f;
                float cf = 1f - ct;
                DrawArc(_from, rBase * (0.35f + ct * 0.55f), 0f, Mathf.Tau, 24, Alpha(_theme.Mid, cf * 0.8f), 2.2f, true);
                DrawCircle(_from, rBase * 0.28f * cf, Alpha(_theme.Core, cf * 0.45f));
            }

            // Travel phase (0..0.54) when caster != target.
            if (hasTravel && t < 0.58f)
            {
                float pt = Math.Clamp(t / 0.52f, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - pt, 2f);
                var delta = _to - _from;
                var perp = new Vector2(-delta.Y, delta.X).Normalized();

                if (_theme.Kind == SpellFxKind.Lightning)
                {
                    var pts = new Vector2[7];
                    for (int i = 0; i < pts.Length; i++)
                    {
                        float f = (float)i / (pts.Length - 1) * ease;
                        float zig = (i == 0 || i == pts.Length - 1) ? 0f : ((i % 2 == 0 ? 1f : -1f) * (7f + MathF.Sin(t * 28f + i * 2.1f) * 3f));
                        pts[i] = _from.Lerp(_to, f) + perp * zig;
                    }
                    float lf = 1f - Math.Max(0f, (t - 0.35f) / 0.23f);
                    DrawPolyline(pts, Alpha(_theme.Outer, lf * 0.65f), 6.0f, true);
                    DrawPolyline(pts, Alpha(_theme.Mid, lf * 0.9f), 3.0f, true);
                    DrawPolyline(pts, Alpha(_theme.Core, lf), 1.4f, true);
                }
                else if (_theme.Kind == SpellFxKind.Blink)
                {
                    var ctrl = (_from + _to) * 0.5f + perp * Math.Min(28f, delta.Length() * 0.25f);
                    var head = Quadratic(_from, ctrl, _to, ease);
                    for (int i = 0; i < 6; i++)
                    {
                        float bt = Math.Max(0f, ease - i * 0.08f);
                        var p = Quadratic(_from, ctrl, _to, bt);
                        DrawCircle(p, (5.5f - i * 0.7f), Alpha(i == 0 ? _theme.Core : _theme.Mid, 0.85f - i * 0.12f));
                    }
                    DrawArc(_from, rBase * (0.65f - pt * 0.3f), t * 6f, t * 6f + Mathf.Pi * 1.4f, 20, Alpha(_theme.Outer, 0.9f), 2.5f, true);
                    DrawArc(head, 8f, 0f, Mathf.Tau, 18, Alpha(_theme.Core, 0.75f), 1.8f, true);
                }
                else if (_theme.Kind == SpellFxKind.Cloud)
                {
                    for (int i = 0; i < 5; i++)
                    {
                        float f = Math.Clamp(ease - i * 0.08f, 0f, 1f);
                        float sway = MathF.Sin(i * 1.9f + t * 9f) * 6f;
                        var p = _from.Lerp(_to, f) + perp * sway;
                        DrawCircle(p, 7.5f + (4 - i) * 1.4f, Alpha(_theme.Outer, 0.32f));
                        DrawCircle(p, 4.5f + (4 - i) * 0.9f, Alpha(_theme.Mid, 0.55f));
                    }
                }
                else if (_theme.Kind == SpellFxKind.Drain)
                {
                    // Siphon pulses from target back to caster.
                    for (int i = 0; i < 5; i++)
                    {
                        float f = Math.Clamp(1f - ease + i * 0.07f, 0f, 1f);
                        var p = _from.Lerp(_to, f);
                        DrawCircle(p, 5.5f - i * 0.6f, Alpha(i == 0 ? _theme.Core : _theme.Mid, 0.85f - i * 0.12f));
                    }
                    DrawLine(_from, _to, Alpha(_theme.Outer, 0.45f), 2.5f, true);
                }
                else
                {
                    // Bolt / Falling / Heal / Buff projectile with glowing trail.
                    var ctrl = (_from + _to) * 0.5f + new Vector2(0f, -Math.Min(18f, delta.Length() * 0.12f));
                    for (int i = 5; i >= 0; i--)
                    {
                        float bt = Math.Max(0f, ease - i * 0.065f);
                        var p = Quadratic(_from, ctrl, _to, bt);
                        float sz = (6.8f - i * 0.85f);
                        DrawCircle(p, sz + 2.5f, Alpha(_theme.Outer, (0.42f - i * 0.06f)));
                        DrawCircle(p, sz, Alpha(i == 0 ? _theme.Core : _theme.Mid, (0.95f - i * 0.13f)));
                    }
                }
            }

            // Impact / Aura burst at destination (0.40..1.00 when traveling, or 0.00..1.00 for self/in-place casts).
            float impactStart = hasTravel ? 0.40f : 0.0f;
            if (t >= impactStart)
            {
                float it = Math.Clamp((t - impactStart) / (1f - impactStart), 0f, 1f);
                float fade = 1f - it;
                if (_theme.Kind is SpellFxKind.Heal or SpellFxKind.Buff)
                {
                    DrawCircle(_to, rBase * (0.45f + it * 0.45f), Alpha(_theme.Mid, fade * 0.28f));
                    DrawArc(_to, rBase * (0.4f + it * 0.72f), 0f, Mathf.Tau, 28, Alpha(_theme.Outer, fade * 0.9f), 2.4f, true);
                    for (int i = 0; i < 8; i++)
                    {
                        float ang = i * Mathf.Tau / 8f + it * 1.6f;
                        var p = _to + new Vector2(Mathf.Cos(ang) * rBase * 0.55f, Mathf.Sin(ang) * rBase * 0.35f - it * 14f);
                        DrawCircle(p, 2.8f * fade + 0.8f, Alpha(_theme.Core, fade * 0.95f));
                    }
                }
                else
                {
                    DrawCircle(_to, rBase * (0.38f + it * 0.62f), Alpha(_theme.Outer, fade * 0.36f));
                    DrawCircle(_to, rBase * (0.24f + it * 0.30f), Alpha(_theme.Core, fade * 0.65f));
                    DrawArc(_to, rBase * (0.35f + it * 0.85f), 0f, Mathf.Tau, 28, Alpha(_theme.Mid, fade * 0.95f), 2.8f, true);
                    DrawArc(_to, rBase * (0.20f + it * 0.55f), 0f, Mathf.Tau, 24, Alpha(_theme.Core, fade * 0.85f), 1.6f, true);
                    int rays = _theme.Kind == SpellFxKind.Cloud ? 7 : 10;
                    for (int i = 0; i < rays; i++)
                    {
                        float ang = i * Mathf.Tau / rays + (i % 2) * 0.22f;
                        var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                        if (_theme.Kind == SpellFxKind.Cloud)
                        {
                            var p = _to + dir * (rBase * (0.25f + it * 0.65f));
                            DrawCircle(p, 5.5f * fade + 2f, Alpha(_theme.Mid, fade * 0.55f));
                        }
                        else
                        {
                            var p1 = _to + dir * (rBase * (0.20f + it * 0.35f));
                            var p2 = _to + dir * (rBase * (0.45f + it * 0.82f));
                            DrawLine(p1, p2, Alpha(_theme.Core, fade * 0.92f), 2.0f, true);
                        }
                    }
                }
            }
        }

        static Vector2 Quadratic(Vector2 a, Vector2 b, Vector2 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }
    }

    sealed partial class CombatPanoramaSpellFx : Control
    {
        static readonly Color FireOverlay = new(0xbb / 255f, 0x22 / 255f, 0x00 / 255f, 0.34f);
        static readonly Color IceOverlay = new(0x00 / 255f, 0x11 / 255f, 0x99 / 255f, 0.34f);
        static readonly Color EarthOverlay = new(0x88 / 255f, 0x66 / 255f, 0x11 / 255f, 0.28f);
        static readonly Color WindOverlay = new(0xbb / 255f, 0xbb / 255f, 0xcc / 255f, 0.18f);

        readonly int _spellId, _targetRow;
        readonly bool _failed, _fromEnemy, _targetIsEnemy;
        readonly Vector2 _origin, _ground, _center, _top;
        readonly float _rowScale, _duration;
        float _elapsed;

        internal string PrimarySpriteKey { get; }

        public CombatPanoramaSpellFx()
        {
            _duration = 0.5f; _rowScale = 1f; PrimarySpriteKey = "GreenStar";
        }

        internal CombatPanoramaSpellFx(int spellId, bool failed, bool fromEnemy, bool targetIsEnemy, int targetRow,
            Vector2 origin, Vector2 ground, Vector2 center, Vector2 top, float rowScale, float duration)
        {
            _spellId = spellId;
            _failed = failed;
            _fromEnemy = fromEnemy;
            _targetIsEnemy = targetIsEnemy;
            _targetRow = targetRow;
            _origin = origin;
            _ground = ground;
            _center = center;
            _top = top;
            _rowScale = rowScale;
            _duration = Math.Max(0.16f, duration);
            _elapsed = _duration * 0.14f;
            PrimarySpriteKey = ResolveSpellSpriteKey(spellId, failed, fromEnemy);
        }

        public override void _Process(double delta)
        {
            _elapsed += (float)delta;
            QueueRedraw();
            if (_elapsed >= _duration) SetProcess(false);
        }

        static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Math.Clamp(a, 0f, 1f));

        void DrawFrame(Art.FxSheet? sheet, int frame, Vector2 pos, float sx, float sy,
            float anchorX = 0.5f, float anchorY = 0.5f, bool flipX = false, bool flipY = false, Color? mod = null)
        {
            if (sheet == null) return;
            int f = ((frame % sheet.Frames) + sheet.Frames) % sheet.Frames;
            var src = new Rect2(f * sheet.Width, 0, sheet.Width, sheet.Height);
            float w = sheet.Width * MathF.Abs(sx);
            float h = sheet.Height * MathF.Abs(sy);
            if (w < 1f || h < 1f) return;
            DrawSetTransform(pos, 0f, new Vector2(flipX ? -1f : 1f, flipY ? -1f : 1f));
            DrawTextureRectRegion(sheet.Texture, new Rect2(-w * anchorX, -h * anchorY, w, h), src, mod ?? Colors.White);
            DrawSetTransform(Vector2.Zero);
        }

        void DrawParticles(string key, Vector2 anchor, float t, float startAt, float scale)
        {
            if (t < startAt) return;
            var sheet = Art.Fx(key);
            if (sheet == null) return;
            float lt = Math.Clamp((t - startAt) / Math.Max(0.05f, 1f - startAt), 0f, 1f);
            Vector2[] offsets = [new(-10f, 0f), new(18f, 14f), new(-16f, -8f)];
            for (int i = 0; i < offsets.Length; i++)
            {
                float pt = Math.Clamp(lt * 1.45f - i * 0.22f, 0f, 1f);
                if (pt <= 0f || pt >= 1f) continue;
                int f = Math.Clamp((int)(pt * sheet.Frames), 0, sheet.Frames - 1);
                var p = anchor + offsets[i] * _rowScale + new Vector2(0f, -22f * pt * _rowScale);
                DrawFrame(sheet, f, p, scale, scale);
            }
        }

        public override void _Draw()
        {
            float t = Math.Clamp(_elapsed / _duration, 0f, 1f);
            float wave = MathF.Sin(t * MathF.PI);
            float px = 3f;

            // 1. Spell block / fizzle / resist -> original 4-frame blue SpellBlock ring
            if (_failed)
            {
                var block = Art.Fx("SpellBlock");
                int f = Math.Clamp((int)(t * 4f), 0, 3);
                float s = px * _rowScale * 1.15f;
                DrawFrame(block, f, _center, s, s);
                return;
            }

            // 2. Blink -> SpellBlock + GreenStar shimmer
            if (_spellId == 39)
            {
                var block = Art.Fx("SpellBlock");
                var star = Art.Fx("GreenStar");
                int bf = Math.Clamp((int)(t * 4f), 0, 3);
                DrawFrame(block, bf, _center, px * 1.25f, px * 1.25f);
                for (int i = 0; i < 6; i++)
                {
                    float ang = i * Mathf.Tau / 6f + t * 2.5f;
                    var p = _center + new Vector2(MathF.Cos(ang) * 52f * t, MathF.Sin(ang) * 28f * t);
                    DrawFrame(star, (i + (int)(t * 10f)) % 5, p, px * 0.9f, px * 0.9f);
                }
                return;
            }

            // 3. Firestorm (115) & Icestorm (119): 4 staggered BigFlame / IceBlock pillars sweeping across the row
            if (_spellId is 115 or 119)
            {
                bool ice = _spellId == 119;
                DrawRect(new Rect2(0, 0, 960, 285), WithAlpha(ice ? IceOverlay : FireOverlay, (ice ? IceOverlay.A : FireOverlay.A) * wave), true);
                var sheet = Art.Fx(ice ? "IceBlock" : "BigFlame");
                float groundY = Math.Min(284f, _ground.Y);
                float leadStart = Math.Min(920f, _ground.X + 270f);
                float leadEnd = Math.Max(40f, _ground.X - 210f);
                float leadX = Mathf.Lerp(leadStart, leadEnd, t);
                float baseScale = px * _rowScale * (ice ? 2.05f : 2.15f);
                for (int i = 3; i >= 0; i--)
                {
                    float s = baseScale * (1f - i * 0.16f);
                    float tailFade = t > 0.72f ? Mathf.Lerp(1f, 0.55f, (t - 0.72f) / 0.28f) : 1f;
                    float x = leadX + i * (16f * s * 0.62f);
                    int f = ice ? (((int)(t * 8f) + i) % 2) : (((int)(t * 14f) + i * 2) % 8);
                    DrawFrame(sheet, f, new Vector2(x, groundY), s * 0.78f, s * tailFade, 0.5f, 1f);
                }
                DrawParticles(ice ? "SnowFlake" : "SmallFlame", _center, t, 0.32f, px * _rowScale * 1.1f);
                return;
            }

            // 4. Firepillar (116): towering BigFlame erupting from center floor
            if (_spellId == 116)
            {
                DrawRect(new Rect2(0, 0, 960, 285), WithAlpha(FireOverlay, FireOverlay.A * wave), true);
                var flame = Art.Fx("BigFlame");
                float s = px * Mathf.Lerp(1.1f, 3.4f, MathF.Sin(t * MathF.PI * 0.72f));
                int f = (int)(t * 16f) % 8;
                DrawFrame(flame, f, new Vector2(480f, 284f), s * 1.35f, s, 0.5f, 1f);
                DrawParticles("SmallFlame", _center, t, 0.28f, px * _rowScale * 1.15f);
                return;
            }

            // 5. Firebeam (113), Fireball (114), Ghost weapon (36), Ghost inferno (60)
            if (_spellId is 113 or 114 or 36 or 60)
            {
                bool ghost = _spellId is 36 or 60;
                bool multi = _spellId is 113 or 36 or 60;
                if (!ghost)
                    DrawRect(new Rect2(0, 0, 960, 285), WithAlpha(FireOverlay, FireOverlay.A * 0.85f * wave), true);
                var sheet = Art.Fx(ghost ? "BigFlameGhost" : "FireBall");
                if (t < 0.68f)
                {
                    float pt = Math.Clamp(t / 0.62f, 0f, 1f);
                    float sStart = _fromEnemy ? px * _rowScale * 1.1f : px * (ghost ? 2.4f : 2.1f);
                    float sEnd = _fromEnemy ? px * 2.2f : px * _rowScale * (ghost ? 1.45f : 1.25f);
                    int count = multi ? 4 : 1;
                    for (int i = count - 1; i >= 0; i--)
                    {
                        float lt = Math.Clamp(pt - i * 0.08f, 0f, 1f);
                        var p = _origin.Lerp(_center, lt) + new Vector2(0f, i * 6f);
                        float s = Mathf.Lerp(sStart, sEnd, lt) * (1f - i * 0.12f);
                        DrawFrame(sheet, ((int)(t * 16f) + i * 2) % 8, p, s, s);
                    }
                }
                DrawParticles("SmallFlame", _center, t, 0.42f, px * _rowScale * 1.15f);
                return;
            }

            // 6. Whirlwind spells: Winddevil (109), Windhowler (110), Whirlwind (112)
            if (_spellId is 109 or 110 or 112)
            {
                DrawRect(new Rect2(0, 0, 960, 285), WithAlpha(WindOverlay, WindOverlay.A * wave), true);
                var wind = Art.Fx("Whirlwind");
                float baseScale = px * _rowScale * (_spellId == 109 ? 1.18f : 1.48f);
                if (_fromEnemy) baseScale = px * 1.45f;
                float env = t < 0.12f ? Mathf.Lerp(0.45f, 1f, t / 0.12f)
                    : t > 0.84f ? Mathf.Lerp(1f, 0.15f, (t - 0.84f) / 0.16f) : 1f;
                float groundY = Math.Min(284f, _ground.Y + 4f);
                float x = _spellId == 112
                    ? Mathf.Lerp(Math.Min(860f, _ground.X + 200f), Math.Max(100f, _ground.X - 200f), t)
                    : _ground.X + MathF.Sin(t * 14f) * 16f * _rowScale;
                int f = (int)(t * 14f) % 4;
                DrawFrame(wind, f, new Vector2(x, groundY), baseScale * env, baseScale * env, 0.5f, 1f);
                return;
            }

            // 7. Thunderbolt (111): white sky flash + crackling 2D Lightning bolts across target row
            if (_spellId == 111)
            {
                var bolt = Art.Fx("Lightning");
                int strike = (int)(t * 6f);
                float sub = (t * 6f) - strike;
                if (sub < 0.25f)
                    DrawRect(new Rect2(0, 0, 960, 285), new Color(1f, 1f, 1f, 0.26f * (1f - sub * 4f)), true);
                float groundY = Math.Min(284f, _ground.Y);
                float s = px * _rowScale * 1.55f;
                float[] xs = [_ground.X - 135f * _rowScale, _ground.X, _ground.X + 135f * _rowScale];
                for (int i = 0; i < xs.Length; i++)
                {
                    if ((strike + i) % 2 == 0)
                        DrawFrame(bolt, 0, new Vector2(Math.Clamp(xs[i], 48f, 912f), groundY), s, s, 0.5f, 1f, flipX: (strike + i) % 3 == 0);
                }
                return;
            }

            // 8. Mudsling (105) & Rockfall (106): LargeStone plunging onto target's head + bounce
            if (_spellId is 105 or 106)
            {
                var stone = Art.Fx("LargeStone");
                float s = px * _rowScale * (_spellId == 105 ? 1.2f : 1.65f);
                float startY = Math.Max(18f, _top.Y - 68f * _rowScale);
                float hitY = Math.Clamp(_top.Y + 18f * _rowScale, 42f, 240f);
                float y;
                float alpha = 1f;
                if (t < 0.50f)
                {
                    float pt = t / 0.50f;
                    y = Mathf.Lerp(startY, hitY, pt * pt);
                }
                else if (t < 0.74f)
                {
                    float bt = (t - 0.50f) / 0.24f;
                    y = hitY - MathF.Sin(bt * MathF.PI) * 26f * _rowScale;
                }
                else
                {
                    float ft = (t - 0.74f) / 0.26f;
                    y = hitY + ft * 10f;
                    alpha = 1f - ft;
                }
                DrawFrame(stone, 0, new Vector2(_ground.X, y), s, s, 0.5f, 0.5f, mod: new Color(1f, 1f, 1f, alpha));
                return;
            }

            // 9. Earthslide (107) & Earthquake (108): crashing Landslide rock wall
            if (_spellId is 107 or 108)
            {
                bool quake = _spellId == 108;
                DrawRect(new Rect2(0, 0, 960, 285), WithAlpha(EarthOverlay, EarthOverlay.A * wave), true);
                var rock = Art.Fx("Landslide");
                float groundY = Math.Min(284f, quake ? 276f : _ground.Y);
                float sx = quake ? px * Mathf.Lerp(2.1f, 4.4f, t) : px * _rowScale * 2.8f;
                float sy = quake ? px * Mathf.Lerp(1.6f, 2.7f, t) : px * _rowScale * 1.65f;
                float y = quake
                    ? Mathf.Lerp(160f, 284f, t)
                    : (t < 0.65f ? Mathf.Lerp(56f, groundY, t / 0.65f) : groundY);
                float shakeX = quake ? MathF.Sin(t * 72f) * 8f : 0f;
                float collapse = !quake && t > 0.70f ? Mathf.Lerp(1f, 0.12f, (t - 0.70f) / 0.30f) : 1f;
                DrawFrame(rock, 0, new Vector2((quake ? 480f : _ground.X) + shakeX, y), sx, sy * collapse, 0.5f, 1f);
                return;
            }

            // 10. Waterfall (117): plunging Waterdrop splashing wide
            if (_spellId == 117)
            {
                DrawRect(new Rect2(0, 0, 960, 285), WithAlpha(IceOverlay, IceOverlay.A * 0.55f * wave), true);
                var drop = Art.Fx("Waterdrop");
                float groundY = Math.Min(284f, _ground.Y);
                if (t < 0.48f)
                {
                    float pt = t / 0.48f;
                    float y = Mathf.Lerp(24f, groundY, pt * pt);
                    DrawFrame(drop, 0, new Vector2(_ground.X, y), px * _rowScale * 0.65f, px * _rowScale * 1.35f, 0.5f, 1f);
                }
                else
                {
                    float st = (t - 0.48f) / 0.52f;
                    float sx = px * _rowScale * Mathf.Lerp(0.75f, 2.35f, st);
                    float sy = px * _rowScale * Mathf.Lerp(1.1f, 0.30f, st);
                    DrawFrame(drop, 0, new Vector2(_ground.X, groundY), sx, sy, 0.5f, 1f, mod: new Color(1f, 1f, 1f, 1f - st * 0.65f));
                }
                return;
            }

            // 11. Iceball (118) & Iceshower (120)
            if (_spellId is 118 or 120)
            {
                DrawRect(new Rect2(0, 0, 960, 285), WithAlpha(IceOverlay, IceOverlay.A * 0.85f * wave), true);
                var ball = Art.Fx("IceBall");
                if (_spellId == 118)
                {
                    if (t < 0.65f)
                    {
                        float pt = Math.Clamp(t / 0.60f, 0f, 1f);
                        var p = _origin.Lerp(_center, pt);
                        float s = Mathf.Lerp(_fromEnemy ? px * _rowScale : px * 2.1f, _fromEnemy ? px * 2.1f : px * _rowScale * 1.25f, pt);
                        DrawFrame(ball, 0, p, s, s);
                    }
                    DrawParticles("SnowFlake", _center, t, 0.42f, px * _rowScale * 1.15f);
                }
                else
                {
                    for (int i = 0; i < 8; i++)
                    {
                        float lt = Math.Clamp(t * 1.35f - i * 0.06f, 0f, 1f);
                        if (lt <= 0f || lt >= 1f) continue;
                        float sx = 110f + i * 105f;
                        float ex = 260f + i * 62f;
                        var a = _fromEnemy ? new Vector2(ex, 84f + (i % 3) * 28f) : new Vector2(sx, 240f - (i % 3) * 32f);
                        var b = _fromEnemy ? new Vector2(sx, 246f) : new Vector2(ex, 118f + (i % 3) * 26f);
                        float s = px * Mathf.Lerp(_fromEnemy ? 0.5f : 1.7f, _fromEnemy ? 1.8f : 0.65f, lt);
                        DrawFrame(ball, 0, a.Lerp(b, lt), s, s);
                    }
                    DrawParticles("SnowFlake", _center, t, 0.30f, px * _rowScale * 1.15f);
                }
                return;
            }

            // 12. Holy / Anti-undead (12, 13, 14): descending HolyBeam column
            if (_spellId is 12 or 13 or 14)
            {
                var beam = Art.Fx("HolyBeam");
                float groundY = Math.Min(284f, _ground.Y + 4f);
                float h = t < 0.52f ? Mathf.Lerp(28f, groundY, t / 0.52f) : groundY;
                float wScale = px * _rowScale * (t < 0.55f ? 3.2f : Mathf.Lerp(3.2f, 0.25f, (t - 0.55f) / 0.45f));
                DrawFrame(beam, 0, new Vector2(_ground.X, 0f), wScale, h, 0.5f, 0f);
                return;
            }

            // 13. Magical projectile (91) & Magical arrows (92)
            if (_spellId is 91 or 92)
            {
                var proj = Art.Fx(_fromEnemy ? "MagicProjectileMonster" : "MagicProjectileHuman");
                bool flip = _center.X < _origin.X;
                int bolts = _spellId == 92 ? 3 : 1;
                for (int i = 0; i < bolts; i++)
                {
                    float lt = Math.Clamp(t * 1.25f - i * 0.12f, 0f, 1f);
                    if (lt <= 0f) continue;
                    var offset = new Vector2((i - (bolts - 1) * 0.5f) * 26f, (i % 2) * -12f);
                    if (!_fromEnemy && lt < 0.32f)
                    {
                        int f = Math.Clamp((int)(lt / 0.32f * 16f), 0, 15);
                        DrawFrame(proj, f, _origin + offset, px * 1.1f, px * 1.1f, flipX: flip);
                    }
                    else
                    {
                        float flyT = _fromEnemy ? lt : (lt - 0.32f) / 0.68f;
                        var p = (_origin + offset).Lerp(_center + offset * 0.35f, flyT);
                        int f = _fromEnemy ? ((int)(flyT * 12f) % 12) : (16 + ((int)(flyT * 8f) % 8));
                        float s = px * Mathf.Lerp(_fromEnemy ? _rowScale : 1.15f, _fromEnemy ? 1.35f : _rowScale * 1.05f, flyT);
                        DrawFrame(proj, f, p, s, s, flipX: flip);
                    }
                }
                return;
            }

            // 14. All 11 Curses (93..103): RedRing + exact original 16x16 ailment icon
            if (_spellId is >= 93 and <= 103)
            {
                var ring = Art.Fx("RedRing");
                var icon = Art.Fx(PrimarySpriteKey);
                float pulse = t < 0.55f ? Mathf.Lerp(0.25f, 1.35f, t / 0.55f) : Mathf.Lerp(1.35f, 0.72f, (t - 0.55f) / 0.45f);
                float s = px * _rowScale * pulse;
                DrawFrame(ring, 0, _center, s, s);
                DrawFrame(icon, 0, _center, s, s);
                return;
            }

            // 15. LP-stealer (58), SP-stealer (59), Mystic decay (84): BlueBeam / GreenBeam siphoning back to caster
            if (_spellId is 58 or 59 or 84)
            {
                var beam = Art.Fx(_spellId == 58 ? "BlueBeam" : "GreenBeam");
                for (int i = 0; i < 4; i++)
                {
                    float lt = Math.Clamp(t * 1.35f - i * 0.11f, 0f, 1f);
                    if (lt <= 0f || lt >= 1f) continue;
                    var p = _center.Lerp(_origin, lt);
                    float s = px * Mathf.Lerp(_rowScale * 1.1f, 1.9f, lt) * (1f - i * 0.1f);
                    DrawFrame(beam, 0, p, s, s);
                }
                return;
            }

            // 16. Healing / Cure / Restoration / Hurry: falling shimmering HealingStar particles
            if (PrimarySpriteKey == "HealingStar")
            {
                var star = Art.Fx("HealingStar");
                bool wide = _spellId is 3 or 5 or 7 or 10 or 19 or 22 or 55;
                int count = wide ? 18 : 10;
                for (int i = 0; i < count; i++)
                {
                    float frac = (i + 0.5f) / count;
                    float x = wide ? 64f + frac * 832f : _center.X + (frac - 0.5f) * 140f;
                    float phase = (t * 1.35f + (i % 4) * 0.18f) % 1f;
                    float y = 26f + phase * 224f;
                    int f = ((int)(t * 12f) + i) % 3;
                    DrawFrame(star, f, new Vector2(x, y), px * 1.15f, px * 1.15f);
                }
                return;
            }

            // 17. Knowledge, Detect, Buffs, Dissolve, Elemental shifts -> GreenStar swarm (+ elemental tint for 86..89)
            if (_spellId is >= 86 and <= 89)
            {
                var ov = _spellId switch { 86 => EarthOverlay, 87 => WindOverlay, 88 => FireOverlay, _ => IceOverlay };
                DrawRect(new Rect2(0, 0, 960, 285), WithAlpha(ov, ov.A * wave), true);
            }
            var gstar = Art.Fx("GreenStar");
            bool fullSweep = !_targetIsEnemy && !_fromEnemy;
            int stars = fullSweep ? 14 : 8;
            for (int i = 0; i < stars; i++)
            {
                float lt = Math.Clamp(t * 1.3f - (i % 5) * 0.08f, 0f, 1f);
                float x = fullSweep
                    ? Mathf.Lerp(80f + (i / (float)stars) * 800f, 290f + (i / (float)stars) * 380f, lt)
                    : _center.X + MathF.Sin(i * 1.7f) * 56f * _rowScale;
                float y = fullSweep
                    ? Mathf.Lerp(220f - (i % 3) * 44f, 84f + (i % 3) * 26f, lt)
                    : _center.Y + 46f * _rowScale - lt * 108f * _rowScale;
                float s = px * (fullSweep ? Mathf.Lerp(1.3f, 0.35f, lt) : _rowScale * 1.1f);
                DrawFrame(gstar, ((int)(t * 12f) + i) % 5, new Vector2(x, y), s, s);
            }
        }
    }

    sealed partial class CombatPanoramaDeathFx : Control
    {
        readonly Vector2 _ground, _center;
        readonly float _rowScale, _duration;
        readonly bool _dissolved;
        float _elapsed;

        internal string SpriteKey => _dissolved ? "GreenStar" : "DeathAnimation";

        public CombatPanoramaDeathFx() { _rowScale = 1f; _duration = 0.65f; }

        internal CombatPanoramaDeathFx(Vector2 ground, Vector2 center, float rowScale, float duration, bool dissolved)
        {
            _ground = ground;
            _center = center;
            _rowScale = rowScale;
            _duration = Math.Max(0.20f, duration);
            _dissolved = dissolved;
            _elapsed = _duration * 0.14f;
        }

        public override void _Process(double delta)
        {
            _elapsed += (float)delta;
            QueueRedraw();
            if (_elapsed >= _duration) SetProcess(false);
        }

        public override void _Draw()
        {
            float t = Math.Clamp(_elapsed / _duration, 0f, 1f);
            var sheet = Art.Fx(SpriteKey);
            if (sheet == null) return;
            int f = Math.Clamp((int)(t * sheet.Frames), 0, sheet.Frames - 1);
            var src = new Rect2(f * sheet.Width, 0, sheet.Width, sheet.Height);
            if (_dissolved)
            {
                float s = 3f * _rowScale * 1.4f;
                float w = sheet.Width * s, h = sheet.Height * s;
                var pos = _center - new Vector2(0f, 18f * t);
                DrawTextureRectRegion(sheet.Texture, new Rect2(pos.X - w * 0.5f, pos.Y - h * 0.5f, w, h), src, Colors.White);
                return;
            }
            // Authentic 14-frame Amiga DeathAnimation (48x59) rising from the slain monster's feet.
            float scale = 3f * _rowScale * 1.18f;
            float dw = sheet.Width * scale;
            float dh = sheet.Height * scale;
            float gx = _ground.X;
            float gy = Math.Min(284f, _ground.Y + 4f);
            DrawTextureRectRegion(sheet.Texture, new Rect2(gx - dw * 0.5f, gy - dh, dw, dh), src, Colors.White);
        }
    }
}
