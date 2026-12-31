using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    void CombatClick(string nodeName)
    {
        var b=_game.FindChildren(nodeName,"Button",true,false).OfType<Button>().SingleOrDefault(x=>x.IsVisibleInTree() && !x.Disabled);
        if (b==null) throw new InvalidOperationException($"Combat control {nodeName} is unavailable on {_game.Page}");
        b.EmitSignal(BaseButton.SignalName.Pressed);
    }

    async Task CheckCombatScreen()
    {
        var g=_game;
        g.Journal.Party.Join(8); g.Journal.Party.Join(10);
        var b=new CombatBattle(g.Journal,30,g.CurrentDifficulty,19);
        g.OpenCombat(b,_=>{});
        await Frames(3);
        await Capture("reg-redrawn");
        await Tap(Key.B); await Capture("reg-original");
        await Tap(Key.B);
        var egil=b.Units.Single(u=>!u.Enemy && u.Id==8);
        CombatClick("Fighter8"); CombatClick("OrderAttack"); CombatClick("Tile14");
        var order=egil.Order;
        Check(order?.Kind==CombatOrderKind.Attack && egil.OrderedTarget==b.At(14),"Egil’s sword targets the adjacent orc through the original 6×5 grid");
        await Capture("egil-sword-order");
        await Tap(Key.Escape);
        Check(g.Page=="options","Settings opens with an active target");
        while (g.CurrentDifficulty!=CombatDifficulty.Story) CombatClick("CombatdifficultyPrevious");
        await Tap(Key.Escape);
        Check(g.Page=="combat" && egil.Order==order,"Closing settings retains the chosen attack");
        CombatClick("Round"); await Frames(2);
        GD.Print("  "+string.Join(" ",b.LastBeats.Select(e=>e.Text)));
        Check(b.LastBeats.Any(e=>e.Actor==egil && e.Kind==CombatOrderKind.Attack),"The OK command executes Egil’s order");
        await Capture("reg-round");
        await Tap(Key.Enter);
        Check(egil.Alive && egil.Order==order && b.Outcome==CombatOutcome.Ongoing,"Both fighters hold position with the standing attack");
        CombatClick("Round");
        Check(b.LastBeats.Any(e=>e.Actor==egil && e.Kind==CombatOrderKind.Attack),"The next OK executes the standing attack without another target click");
        await Tap(Key.Enter);
        await Frames(2);

        // Item #15: Verify rolling combat log accumulates beats & round headers across rounds and remains visible during planning.
        Check(g.CombatLogLines.Count>=4 &&
            g.CombatLogLines.Any(l=>l.Contains(GameText.F($"Round {1}"),StringComparison.Ordinal)) &&
            g.CombatLogLines.Any(l=>l.Contains(GameText.F($"Round {2}"),StringComparison.Ordinal)) &&
            g.FindChildren("CombatLogScroll","",true,false).OfType<ScrollContainer>().Any(c=>c.IsVisibleInTree()) &&
            g.FindChildren("CombatLogLatest","",true,false).OfType<Control>().Any(c=>c.IsVisibleInTree()),
            "Rolling combat log accumulates round headers and action beats across rounds and stays scrollable during planning");
        await Capture("combat-rolling-log");

        // Item #5: Verify original 2D combat sprite archive (fx.bin), multi-target spell aiming highlights,
        // authentic 2D spell overlay animation on panorama, and 14-frame 2D monster death flame animation.
        var deathSheet=CombatViewArt.Fx("DeathAnimation");
        var iceSheet=CombatViewArt.Fx("IceBlock");
        var windSheet=CombatViewArt.Fx("Whirlwind");
        var stoneSheet=CombatViewArt.Fx("LargeStone");
        Check(deathSheet is {Frames:14,Width:48,Height:59} && iceSheet is {Frames:2,Width:16,Height:32} &&
              windSheet is {Frames:4,Width:32,Height:64} && stoneSheet is {Frames:1,Width:32,Height:16} &&
              CombatViewArt.Fx("FireBall") is {Frames:8} && CombatViewArt.Fx("BigFlame") is {Frames:8} &&
              CombatViewArt.Fx("Lightning") is {Frames:1} && CombatViewArt.Fx("SpellBlock") is {Frames:4} &&
              CombatViewArt.Fx("HealingStar") is {Frames:3},
            "Original 2D combat spell and death flame sprite sheets load cleanly from fx.bin");
        Check(Expedition.ResolveSpellSpriteKey(119,false)=="IceBlock" &&
              Expedition.ResolveSpellSpriteKey(110,false)=="Whirlwind" &&
              Expedition.ResolveSpellSpriteKey(106,false)=="LargeStone" &&
              Expedition.ResolveSpellSpriteKey(114,false)=="FireBall" &&
              Expedition.ResolveSpellSpriteKey(114,true)=="SpellBlock" &&
              Expedition.ResolveSpellSpriteKey(94,false)=="IconPoison" &&
              Expedition.ResolveSpellSpriteKey(8,false)=="HealingStar",
            "Battle spells map faithfully to their original 2D combat graphics");

        // Teach Nelvin Icestorm (119, EnemyRow) and Earthquake (108, AllEnemies) with maxed UseMagic & SP on a fresh Reg encounter.
        g.Journal.Vitals.Reward(10,"Spells","Add",29,1,false);
        g.Journal.Vitals.Reward(10,"Spells","Add",18,1,false);
        g.Journal.Vitals.Reward(10,"Skill","Fill",9,0,false);
        g.Journal.Vitals.Reward(10,"MaxSpellPoints","Increase",0,200,false);
        g.Journal.Vitals.Rest(10,100);
        g.AbandonCombat();
        var fxBattle=new CombatBattle(g.Journal,30,CombatDifficulty.Story,19);
        g.OpenCombat(fxBattle,_=>{});
        await Frames(3);
        var nelvin=fxBattle.Units.Single(u=>!u.Enemy && u.Id==10);
        Check(nelvin.Spells.Any(s=>s.Id==119) && nelvin.Spells.Any(s=>s.Id==108),
            "Nelvin has Icestorm (EnemyRow) and Earthquake (AllEnemies) ready for multi-target aiming and 2D FX checks");

        // Aim Earthquake (AllEnemies): hovering ANY cell on the entire 6x5 grid (even empty cell Tile29) highlights ALL living enemies,
        // and clicking Tile29 immediately confirms the AllEnemies order without requiring clicking a specific monster.
        CombatClick("Fighter10"); CombatClick("OrderCast"); CombatClick("Spell108");
        await Frames(1);
        var liveEnemies=fxBattle.Units.Where(u=>u.Enemy && u.Alive).ToArray();
        var emptyCornerTile=g.FindChildren("Tile29","Button",true,false).OfType<Button>().Single();
        emptyCornerTile.EmitSignal(Control.SignalName.MouseEntered);
        await Frames(1);
        var allHighlighted=Enumerable.Range(0,30)
            .Where(c=>g.FindChildren("Tile"+c,"Button",true,false).OfType<Button>().Single().GetMeta("aim_highlighted").AsBool())
            .ToHashSet();
        Check(liveEnemies.Length==4 && allHighlighted.SetEquals(liveEnemies.Select(u=>u.Cell)),
            "All-enemies spell aiming highlights every living enemy cell simultaneously even when hovering an empty corner cell");
        await Capture("combat-aim-all");
        CombatClick("Tile29");
        Check(nelvin.Order is {Kind:CombatOrderKind.Cast,SpellId:108} && nelvin.OrderedTarget==null,
            "Clicking anywhere on the 6x5 grid (empty Tile29) immediately confirms an AllEnemies spell");

        // Aim Icestorm (EnemyRow): hovering ANY cell in a target row highlights all 6 cells of that row;
        // clicking an empty row stays in aim mode, and clicking an empty cell in Row 2 immediately queues the row spell.
        var rowTarget=liveEnemies.Last();
        int targetRow=rowTarget.Cell/6;
        int hoverCell=Enumerable.Range(targetRow*6,6).FirstOrDefault(c=>fxBattle.At(c)==null,rowTarget.Cell);
        CombatClick("Fighter10"); CombatClick("OrderCast"); CombatClick("Spell119");
        await Frames(1);
        CombatClick("Tile24"); // Empty party row has no enemies — must stay in aim mode without error!
        Check(nelvin.Order is {Kind:CombatOrderKind.Cast,SpellId:108},
            "Clicking a row with no enemies while aiming EnemyRow stays cleanly in aim mode");
        var rowTile=g.FindChildren("Tile"+hoverCell,"Button",true,false).OfType<Button>().Single();
        rowTile.EmitSignal(Control.SignalName.MouseEntered);
        await Frames(1);
        var rowHighlighted=Enumerable.Range(0,30)
            .Where(c=>g.FindChildren("Tile"+c,"Button",true,false).OfType<Button>().Single().GetMeta("aim_highlighted").AsBool())
            .ToHashSet();
        var expectedRow=Enumerable.Range(targetRow*6,6).ToHashSet();
        Check(rowHighlighted.SetEquals(expectedRow),
            "Row spell aiming highlights the entire 6-cell target row on hover");
        await Capture("combat-aim-row");

        // Clicking even an empty cell in the highlighted row queues the row spell cleanly without pinning a single monster.
        CombatClick("Tile"+hoverCell);
        Check(nelvin.Order is {Kind:CombatOrderKind.Cast,SpellId:119} && nelvin.Order.TargetCell/6==targetRow && nelvin.OrderedTarget==null,
            "Clicking an empty cell in a highlighted row queues the row spell on that entire row");

        // Prepare deterministic double kill on Row 2 (2 front-row Orcs) to verify BOTH targets are hit AND both trigger 2D FX / death flame!
        var rowEnemies=fxBattle.Units.Where(u=>u.Enemy && u.Alive && u.Cell/6==targetRow).ToArray();
        Check(rowEnemies.Length==2,"Row 2 contains two living Orcs for multi-target Icestorm verification");
        foreach (var enemyInRow in rowEnemies) enemyInRow.Hp=1;
        CombatClick("Round");
        int fxWait=0;
        while (g.Page=="combat" && g.LastBeatSpellSpriteKey!="IceBlock" && fxWait++<360) await Frames(1);
        var spellFxNode=g.FindChildren("CombatPanoramaSpellFx","",true,false).OfType<Control>().FirstOrDefault(c=>c.IsVisibleInTree());
        Check(g.LastBeatPlayedSpellFx && g.LastBeatSpellSpriteKey=="IceBlock" &&
            g.FindChildren("CombatGridSpellFx","",true,false).OfType<Control>().Any(c=>c.IsVisibleInTree()) &&
            spellFxNode!=null,
            "Manual combat magic plays authentic 2D Icestorm (IceBlock) overlay on panorama and grid");
        await Frames(8);
        await Capture("combat-spell-2d");

        int deathWait=0;
        while (g.Page=="combat" && !g.LastBeatPlayedDeathFx && deathWait++<360) await Frames(1);
        var deathFxNode=g.FindChildren("CombatPanoramaDeathFx","",true,false).OfType<Control>().FirstOrDefault(c=>c.IsVisibleInTree());
        Check(g.LastBeatPlayedDeathFx && deathFxNode!=null,
            "Slaying a monster in manual combat plays the 14-frame 2D death flame animation on the panorama");
        await Frames(8);
        await Capture("combat-death-flame");
        await Tap(Key.Enter);
        await Frames(2);
        Check(rowEnemies.All(e=>!e.Alive) &&
            fxBattle.LastBeats.Count(bt=>bt.Actor==nelvin && bt.SpellId==119 && bt.Hit)==2 &&
            fxBattle.LastBeats.Count(bt=>bt.IsDeath && bt.Actor is {Enemy:true})==2,
            "Icestorm aimed at empty row cell damaged and slew ALL enemies in Row 2 (not just one)");

        // Execute Earthquake (AllEnemies) by clicking empty cell Tile29 and verify it hits ALL remaining enemies across multiple rows!
        var remainingBefore=fxBattle.Units.Where(u=>u.Enemy && u.Alive).ToArray();
        if (fxBattle.Outcome==CombatOutcome.Ongoing && nelvin.Alive && remainingBefore.Length>=2)
        {
            var hpBefore=remainingBefore.ToDictionary(u=>u,u=>u.Hp);
            CombatClick("Fighter10"); CombatClick("OrderCast"); CombatClick("Spell108"); CombatClick("Tile29");
            Check(nelvin.Order is {Kind:CombatOrderKind.Cast,SpellId:108},"Nelvin queues Earthquake by clicking empty Tile29");
            CombatClick("Round");
            int qWait=0;
            while (g.Page=="combat" && g.LastBeatSpellSpriteKey!="Landslide" && qWait++<360) await Frames(1);
            await Frames(5);
            await Tap(Key.Enter);
            await Frames(2);
            Check(remainingBefore.All(e=>e.Hp<hpBefore[e]) &&
                fxBattle.LastBeats.Count(bt=>bt.Actor==nelvin && bt.SpellId==108 && bt.Hit)==remainingBefore.Length,
                "Earthquake clicked on empty grid cell hits ALL remaining living enemies across multiple rows");
        }

        // Also keep Rockfall single-target check + combat-magic-fx capture.
        if (fxBattle.Outcome==CombatOutcome.Ongoing && nelvin.Alive && fxBattle.Units.Any(u=>u.Enemy && u.Alive))
        {
            var spellTarget=fxBattle.Units.First(u=>u.Enemy && u.Alive);
            CombatClick("Fighter10"); CombatClick("OrderCast"); CombatClick("Spell106"); CombatClick("Tile"+spellTarget.Cell);
            Check(nelvin.Order is {Kind:CombatOrderKind.Cast,SpellId:106},"Nelvin queues Rockfall for manual combat magic animation check");
            CombatClick("Round");
            int castWait=0;
            while (g.Page=="combat" && !g.LastBeatPlayedSpellFx && castWait++<180) await Frames(1);
            Check(g.LastBeatPlayedSpellFx &&
                g.FindChildren("CombatGridSpellFx","",true,false).OfType<Control>().Any(c=>c.IsVisibleInTree()) &&
                g.FindChildren("CombatPanoramaSpellFx","",true,false).OfType<Control>().Any(c=>c.IsVisibleInTree()),
                "Manual Rockfall plays 2D falling-stone spell animation overlays on panorama and grid");
            await Frames(5);
            await Capture("combat-magic-fx");
            await Tap(Key.Enter);
            await Frames(2);
        }

        // Verify Auto-Battle skips BOTH spell animations AND monster death flame animations.
        if (fxBattle.Outcome==CombatOutcome.Ongoing && nelvin.Alive && fxBattle.Units.Any(u=>u.Enemy && u.Alive))
        {
            var autoTarget=fxBattle.Units.First(u=>u.Enemy && u.Alive);
            autoTarget.Hp=1;
            fxBattle.SetOrder(nelvin,CombatOrderKind.Cast,autoTarget.Cell,106);
            g.ToggleAutoBattle();
            bool sawAutoSpellBeat=false, sawFxDuringAuto=false;
            for (int f=0;f<45 && g.AutoBattleActive;f++)
            {
                if (g.LastBeatPlayedSpellFx || g.LastBeatPlayedDeathFx ||
                    g.FindChildren("CombatGridSpellFx","",true,false).OfType<Control>().Any() ||
                    g.FindChildren("CombatPanoramaDeathFx","",true,false).OfType<Control>().Any())
                    sawFxDuringAuto=true;
                if (fxBattle.LastBeats.Any(beat=>beat.Kind==CombatOrderKind.Cast)) sawAutoSpellBeat=true;
                await Frames(1);
            }
            g.StopAutoBattle();
            await Tap(Key.Enter);
            Check(!sawFxDuringAuto && sawAutoSpellBeat,"Auto-Battle executed the queued cast and kill without playing spell or death flame FX");
        }

        async Task Compare(int mapId,int group,int slot,Vector2I cell,int hour,string name)
        {
            g.AbandonCombat();
            var actor=WorldAtlas.Map(mapId).Characters.FirstOrDefault(c=>c.Slot==slot && c.Type=="Monster");
            if (slot>0) Check(actor?.ActorId==group,$"{name} uses the authored monster group");
            var scene=BattleScenery.For(mapId,cell,hour*12,actor);
            var fight=new CombatBattle(g.Journal,group,g.CurrentDifficulty,19);
            g.OpenCombat(fight,_=>{},scene);
            Check(g.CombatLogLines.Count==0,"Starting a new battle resets the rolling combat log cleanly");
            if (!g.RestoredArtwork) await Tap(Key.B);
            await Frames(3); await Capture(name+"-redrawn");
            await Tap(Key.B); await Capture(name+"-original");
            Check(g.ActiveBattle==fight && fight.Round==1,$"{name} renders in both modes with graphic {scene.Graphic}, palette {scene.Palette}");
        }
        await Compare(275,13,1,new(1,1),12,"nagier-house");
        await Compare(346,111,1,new(1,1),8,"dorina-cave");
        await Compare(444,68,1,new(1,1),8,"sriel-palace");
        await Compare(300,104,0,new(4,2),12,"forest-moon-day");
        await Compare(300,104,0,new(4,2),19,"forest-moon-twilight");
        await Compare(300,104,0,new(4,2),22,"forest-moon-night");

        // Verify Auto-Battle executes already-given manual Round-1 orders without Advance() wiping them,
        // fills unassigned companions, and transitions smoothly into normal Auto-Battle from Round 2 onward.
        g.AbandonCombat();
        var savedAbVitals = g.Journal.Vitals.Capture();
        g.Journal.Vitals.Reward(10, "MaxAttribute", "Increase", 3, 200, false);
        g.Journal.Vitals.Reward(10, "Attribute", "Increase", 3, 200, false); // High Speed so Nelvin casts before lizard walks
        var manualAutoBattle = new CombatBattle(g.Journal, 1, CombatDifficulty.Story, 19);
        foreach (var e in manualAutoBattle.Units.Where(u => u.Enemy)) e.Hp = 5000;
        g.OpenCombat(manualAutoBattle, _ => {});
        await Frames(2);
        var abNelvin = manualAutoBattle.Units.Single(u => !u.Enemy && u.Id == 10);
        var abLizard = manualAutoBattle.At(8)!;
        Check(manualAutoBattle.CanAdvance && abLizard.Enemy,
            "Group 1 starts out of melee range (CanAdvance=true) before manual+Auto-Battle check");
        CombatClick("Fighter10"); CombatClick("OrderCast"); CombatClick("Spell106"); CombatClick("Tile8");
        Check(abNelvin.Order is { Kind: CombatOrderKind.Cast, SpellId: 106, TargetCell: 8 },
            "Nelvin queues manual Rockfall on the distant lizard before activating Auto-Battle");
        CombatClick("AutoBattle");
        Check(g.AutoBattleActive && manualAutoBattle.Round == 2 &&
            manualAutoBattle.LastBeats.Any(bt => bt.Actor == abNelvin && bt.Kind == CombatOrderKind.Cast && bt.SpellId == 106),
            "Activating Auto-Battle executes Nelvin's manual Round-1 Rockfall instead of Advance() wiping it");
        // Fast-forward Round 1 playback and allow Round 2 to run under normal Auto-Battle.
        await Tap(Key.Enter);
        int autoRoundWait = 0;
        while (g.AutoBattleActive && manualAutoBattle.Round < 3 && autoRoundWait++ < 180)
            await Frames(1);
        Check(manualAutoBattle.Round >= 3 && !manualAutoBattle.CanAdvance &&
            !manualAutoBattle.LastBeats.Any(bt => bt.Actor == abNelvin && bt.Kind == CombatOrderKind.Cast && bt.SpellId == 106),
            "Round 2 of Auto-Battle advances the formation and stops repeating Round-1 manual spells");
        g.StopAutoBattle();
        await Tap(Key.Enter);
        await Frames(2);
        g.Journal.Vitals.Restore(savedAbVitals);
        g.Journal.Vitals.ClearPendingLevelUps();

        // Verify Combat Victory golden Level-Up banner + automatic post-combat Dusk Stone Level-Up dialog!
        // Covers BOTH no-loot victories AND real Battle Spoils (battle-loot) -> Close Spoils -> Level-Up flow,
        // plus respecting the Gameplay Level-up popup setting (On vs Off).
        g.AbandonCombat();
        var savedVitalsLvl = g.Journal.Vitals.Capture();
        bool savedSuppressLvl = g.SuppressAutoLevelUpPopup;
        bool savedLevelUpPopupPref = g.LevelUpPopupEnabled;
        EncounterLootSave? testSpoilsPile = null;
        void PrepHeroOneXpBelowLevel()
        {
            g.Journal.Vitals.Restore(savedVitalsLvl);
            var hd = g.Journal.Vitals.Development(1);
            var hg = CombatBattle.Profiles[1].Growth!;
            int nxt = hg.Factor * (hd.Level + 1) * (hd.Level + 2) / 2;
            int gap = Math.Max(0, nxt - hd.Experience - 1);
            if (gap > 0) g.Journal.Vitals.Reward(1, "Experience", "Increase", 0, gap, false);
            g.Journal.Vitals.ClearPendingLevelUps();
        }
        try
        {
            PrepHeroOneXpBelowLevel();
            g.LevelUpPopupEnabled = true;

            var lvlBattle = new CombatBattle(g.Journal, 30, CombatDifficulty.Story, 19);
            g.OpenCombat(lvlBattle, _ => {});
            await Frames(2);
            g.WinCombat();
            await Frames(2);
            var lvlBanner = g.FindChildren("CombatVictoryLevelUpBanner", "", true, false).OfType<Control>().FirstOrDefault(c => c.IsVisibleInTree());
            Check(lvlBattle.Outcome == CombatOutcome.Victory && lvlBattle.Experience > 0 && lvlBanner != null
                && g.CombatLogLines.Any(l => l.Contains("★", StringComparison.Ordinal)),
                $"Combat Victory renders golden Level-Up banner and log notice when combat XP crosses a level threshold (tip='{lvlBanner?.TooltipText}').");
            await Capture("combat-victory-levelup");

            g.SuppressAutoLevelUpPopup = false;
            CombatClick("CombatContinue");
            await Frames(3);
            Check(g.Page == "level-up"
                && g.FindChildren("LevelUpPanel", "", true, false).OfType<Control>().Any(c => c.IsVisibleInTree())
                && g.FindChildren("LevelUpCard1", "", true, false).OfType<Control>().Any(c => c.IsVisibleInTree()),
                "Closing Combat Victory (no loot) automatically opens the prominent Dusk Stone Level-Up dialog.");
            await Tap(Key.Enter);
            await Frames(2);
            Check(g.Page == "" && !g.Journal.Vitals.HasPendingLevelUps,
                "Pressing Enter dismisses the post-combat Level-Up dialog cleanly.");

            // Real encounter flow: Victory -> Battle Spoils (battle-loot) -> Close Spoils -> Dusk Stone Level-Up dialog.
            PrepHeroOneXpBelowLevel();
            g.LevelUpPopupEnabled = true;
            var lootLvlBattle = new CombatBattle(g.Journal, 30, CombatDifficulty.Story, 19);
            g.OpenCombat(lootLvlBattle, outcome =>
            {
                if (outcome != CombatOutcome.Victory) return;
                testSpoilsPile = g.Journal.Spoils.Drop(g.MapId, 0, new Vector2I(4, 4),
                    lootLvlBattle.Loot, lootLvlBattle.Gold, lootLvlBattle.Food, g.Journal.Party.Elapsed);
                g.ShowLoot(0, true, testSpoilsPile.Stock, stock => g.Journal.Spoils.Update(testSpoilsPile, stock, g.Journal.Party.Elapsed));
            });
            await Frames(2);
            g.WinCombat();
            await Frames(2);
            CombatClick("CombatContinue");
            await Frames(3);
            Check(g.Page == "battle-loot" && g.Journal.Vitals.HasPendingLevelUps,
                "Opening Battle Spoils after Combat Victory keeps pending Level-Up notices queued instead of overwriting the modal.");
            await Tap(Key.Escape);
            await Frames(3);
            Check(g.Page == "level-up" && !g.Journal.Vitals.HasPendingLevelUps
                && g.FindChildren("LevelUpPanel", "", true, false).OfType<Control>().Any(c => c.IsVisibleInTree())
                && g.FindChildren("LevelUpCard1", "", true, false).OfType<Control>().Any(c => c.IsVisibleInTree()),
                "Closing Battle Spoils immediately pops the Dusk Stone Level-Up dialog for leveled companions.");
            await Tap(Key.Enter);
            await Frames(2);
            Check(g.Page == "", "Pressing Enter dismisses the post-spoils Level-Up dialog cleanly.");

            // When Level-up popup preference is Off, closing Battle Spoils skips the modal and clears pending notices.
            PrepHeroOneXpBelowLevel();
            g.LevelUpPopupEnabled = false;
            var mutedLvlBattle = new CombatBattle(g.Journal, 30, CombatDifficulty.Story, 19);
            g.OpenCombat(mutedLvlBattle, outcome =>
            {
                if (outcome != CombatOutcome.Victory) return;
                if (testSpoilsPile != null)
                    g.Journal.Spoils.Update(testSpoilsPile, new InventoryChestStock(new InventorySlot[24], 0, 0), g.Journal.Party.Elapsed);
                testSpoilsPile = g.Journal.Spoils.Drop(g.MapId, 0, new Vector2I(4, 4),
                    mutedLvlBattle.Loot, mutedLvlBattle.Gold, mutedLvlBattle.Food, g.Journal.Party.Elapsed);
                g.ShowLoot(0, true, testSpoilsPile.Stock, stock => g.Journal.Spoils.Update(testSpoilsPile, stock, g.Journal.Party.Elapsed));
            });
            await Frames(2);
            g.WinCombat();
            await Frames(2);
            CombatClick("CombatContinue");
            await Frames(3);
            Check(g.Page == "battle-loot", "Battle Spoils still opens normally when Level-up popup setting is Off.");
            await Tap(Key.Escape);
            await Frames(3);
            Check(g.Page == "" && !g.Journal.Vitals.HasPendingLevelUps,
                "With Level-up popup Off, closing Battle Spoils suppresses the modal and clears pending notices.");
            g.LevelUpPopupEnabled = true;
            await Frames(3);
            Check(g.Page == "", "Re-enabling Level-up popup later does not replay suppressed earlier level-ups.");
        }
        finally
        {
            if (testSpoilsPile != null)
                g.Journal.Spoils.Update(testSpoilsPile, new InventoryChestStock(new InventorySlot[24], 0, 0), g.Journal.Party.Elapsed);
            g.LevelUpPopupEnabled = savedLevelUpPopupPref;
            g.SuppressAutoLevelUpPopup = savedSuppressLvl;
            g.Journal.Vitals.Restore(savedVitalsLvl);
            g.Journal.Vitals.ClearPendingLevelUps();
            g.RefreshParty();
        }
    }

    // Click through an actual fight in the rescue fixture. Retain valid orders
    // and close the result like a player. Only the animation may be fast-forwarded.
    async Task WinRegThroughOrders()
    {
        var g=_game;
        var b=g.ActiveBattle??throw new InvalidOperationException("The patrol did not enter battle");
        Check(!g.BattleGodMode,"The fight starts with godmode off");
        int Distance(int a,int c)=>Math.Max(Math.Abs(a%6-c%6),Math.Abs(a/6-c/6));
        for(int turns=0;b.Outcome==CombatOutcome.Ongoing && turns<160;turns++)
        {
            while (b.CanAdvance) CombatClick("Advance");
            var enemies=b.Units.Where(u=>u.Enemy && u.Alive).OrderBy(u=>u.Hp).ToArray();
            foreach(var hero in b.Units.Where(u=>!u.Enemy && u.Alive))
            {
                if (hero.Order?.Kind is CombatOrderKind.Attack or CombatOrderKind.Cast) continue;
                CombatClick("Fighter"+hero.Id);
                var spell=hero.Spells.OrderByDescending(s=>s.Id==106).ThenByDescending(s=>s.Id==109)
                    .FirstOrDefault(s=>s.Id!=100 && enemies.Any(e=>b.CanOrder(hero,CombatOrderKind.Cast,e.Cell,s.Id)));
                if (spell!=null)
                {
                    var target=enemies.Where(e=>b.CanOrder(hero,CombatOrderKind.Cast,e.Cell,spell.Id))
                        .OrderByDescending(e=>e.Id==18).ThenBy(e=>e.Hp).First();
                    CombatClick("OrderCast"); CombatClick("Spell"+spell.Id); CombatClick("Tile"+target.Cell); continue;
                }
                var opponent=enemies.FirstOrDefault(e=>b.CanOrder(hero,CombatOrderKind.Attack,e.Cell));
                if (opponent!=null)
                {
                    CombatClick("OrderAttack"); CombatClick("Tile"+opponent.Cell); continue;
                }
                var next=Enumerable.Range(18,12).Where(c=>b.CanOrder(hero,CombatOrderKind.Move,c) &&
                        !b.Units.Any(u=>u!=hero && u.Order?.Kind==CombatOrderKind.Move && u.Order.TargetCell==c))
                    .OrderBy(c=>enemies.Min(e=>Distance(c,e.Cell))).ThenBy(c=>c/6).FirstOrDefault(-1);
                if (next>=0 && enemies.Min(e=>Distance(next,e.Cell))<enemies.Min(e=>Distance(hero.Cell,e.Cell)))
                { CombatClick("OrderMove"); CombatClick("Tile"+next); }
                else if (b.CanOrder(hero,CombatOrderKind.Parry)) CombatClick("OrderParry");
            }
            CombatClick("Round");
            await Frames(1);
            await Tap(Key.Enter);
            if (turns%12==0) GD.Print($"  Combat group {b.GroupId}, round {turns+1}, party HP {string.Join("/",b.Units.Where(u=>!u.Enemy).Select(u=>u.Hp))}");
        }
        Check(b.Outcome==CombatOutcome.Victory && !g.BattleGodMode,$"The party defeated group {b.GroupId} with normal orders");
        await Capture("won-group-"+b.GroupId);
        CombatClick("CombatContinue"); await Frames(2);
    }
}
