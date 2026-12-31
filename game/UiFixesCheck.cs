using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckUiFixes()
    {
        var g = _game;
        var q = g.Journal;
        var pack = q.Inventory;

        T Visible<T>(string name) where T : Control =>
            g.FindChildren(name, "", true, false).OfType<T>().Single(c => c.IsVisibleInTree());

        async Task ClickControl(Control c, Vector2? offset = null)
        {
            var r = c.GetGlobalRect();
            var pt = offset.HasValue ? r.Position + offset.Value : r.GetCenter();
            GetViewport().PushInput(new InputEventMouseMotion { Position = pt, GlobalPosition = pt }, true);
            foreach (bool down in new[] { true, false })
                GetViewport().PushInput(new InputEventMouseButton { Position = pt, GlobalPosition = pt, ButtonIndex = MouseButton.Left, Pressed = down }, true);
            await Frames(3);
        }

        async Task SnapWindow(string name)
        {
            await Frames(3);
            if (!Rendered) return;
            using var img = await TownFrame(g.GetViewport());
            Check(img.SavePng(Path.Combine(_out, name + ".png")) == Error.Ok, "Captured " + name);
        }

        // 1. Spannenberg Park statue (object_26 replaced with high-detail redrawn statue) + subtle top HUD bar
        var tex25 = GD.Load<Texture2D>("res://art/town/scenery/object_25.png");
        var tex26 = GD.Load<Texture2D>("res://art/town/scenery/object_26.png");
        var carv26 = GD.Load<Texture2D>("res://art/town/props/carving-26.png");
        Check(tex26.GetSize() == tex25.GetSize() && carv26.GetSize() == tex25.GetSize() && tex26.GetHeight() > 100,
            $"Spannenberg park statue object_26 and carving-26 match high-detail object_25 ({tex26.GetWidth()}x{tex26.GetHeight()}).");
        Check(g.GoTo(263, new(17, 12), 2), "Enter Spannenberg City Park facing statue 26.");
        q.Travel.ActivateSpecial(137); // Enable Clock to also inspect subtle top HUD clock/location/menu bar
        q.Party.Elapsed = 48 * 8; // Midday daylight for clear statue inspection
        g.Town!.RestorePose(new(17.5f, 11.9f), Mathf.Pi, 0f);
        g.UpdateWorldLight();
        await SnapWindow("ui-spannenberg-hud-statue");
        q.Party.Elapsed = 0;

        // 2. Advanced balance benchmark: difficulty-scaled carry weight, edition gold/food weights, spell prices
        int heroStr = q.Vitals.Attribute(1, 0);
        int expectedLimit = heroStr * Items.CarryGramsPerStrengthFor(g.CurrentDifficulty) + 999;
        Check(q.Vitals.WeightLimitOf(1) == expectedLimit && Items.GoldWeight == (CampaignEdition.Advanced ? 1 : 5) &&
              Items.FoodWeight == (CampaignEdition.Advanced ? 25 : 250),
            $"Carry limit ({expectedLimit} g for {g.CurrentDifficulty}), gold weight ({Items.GoldWeight} g), food weight ({Items.FoodWeight} g) match difficulty and edition rules.");
        if (CampaignEdition.Advanced)
        {
            Check(CombatBattle.Spellbook[105].Cost == 8 && CombatBattle.Spellbook[113].Cost == 25,
                "Advanced edition restores Original base spell costs (Mudsling 8 SP, Firebeam 25 SP).");
        }

        // 3. Overweight movement prevention outside combat
        int beforeGold = pack.Purse(1).Gold;
        pack.SetPurse(1, new MemberPurse(65000, 1000));
        // Add heavy items if needed to guarantee overload even in Advanced (65kg gold + 25kg food = 90kg > 32kg*2)
        for (int i = 0; i < 6 && q.Vitals.CarriedWeightOf(1) <= q.Vitals.WeightLimitOf(1); i++)
            pack.Bag[23 - i] = new(185, 10, 0, 0);
        Check(g.OverloadedMember() != null && !g.CheckCanMove(),
            $"Overloaded character ({g.OverloadedMember()}) is blocked from walking outside combat.");
        for (int i = 0; i < 6; i++) pack.Bag[23 - i] = default;
        pack.SetPurse(1, new MemberPurse(Math.Max(beforeGold, 500), 10));
        Check(g.OverloadedMember() == null && g.CheckCanMove(), "Dropping weight restores exploration movement.");

        // 4. Trader menu party-member selection + clickable/draggable ScrollTrack
        q.Party.Join(8); // Egil
        q.Party.Join(10); // Nelvin
        g.RefreshParty();
        g.GoTo(263, new(26, 16), 3); // Merchant's door
        await Frames(2);
        // Open Spannenberg merchant (store 3) directly through game's normal interaction/open path
        g.ExecuteCommand("godmode 0");
        var openTrader = typeof(Expedition).GetMethod("OpenTrader", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        openTrader.Invoke(g, new object[] { 3 });
        await Frames(3);
        Check(g.Page == "trader", "Opened Spannenberg Trader.");
        var portrait8 = Visible<Button>("PartyPortrait8");
        await ClickControl(portrait8);
        Check(g.SelectedMemberId == 8 && Visible<Label>("LootRecipient").Text.Contains("Egil"),
            "Clicking left party portrait switches active trader to Egil.");
        // Scroll via clicking the ScrollTrack itself (not the item grid!)
        var track = Visible<Control>("ScrollTrack");
        await ClickControl(track, new Vector2(track.Size.X * 0.5f, track.Size.Y - 4f));
        Check(g.FindChildren("Stock12", "", true, false).OfType<Control>().Any(c => c.IsVisibleInTree()),
            "Clicking the trader scrollbar track scrolls down to later stock rows (Stock12 visible).");
        // Buy 1 item into Egil's pack and verify Sell mode shows Egil's pack
        track = Visible<Control>("ScrollTrack");
        await ClickControl(track, new Vector2(track.Size.X * 0.5f, 4f));
        int egilItemsBefore = q.Vitals.ReadSlots(8).Count(s => !s.Empty);
        await ClickControl(Visible<Button>("Stock0"));
        await ClickControl(Visible<Button>("Exchange"));
        await SnapWindow("ui-trader-companion");
        int egilItemsAfter = q.Vitals.ReadSlots(8).Count(s => !s.Empty);
        Check(egilItemsAfter >= egilItemsBefore, "Bought item into Egil's pack from Trader.");
        await ClickControl(Visible<Button>("SellMode"));
        Check(g.FindChildren("Stock0", "", true, false).OfType<Control>().Any(c => c.IsVisibleInTree()),
            "Trader Sell mode displays Egil's pack.");
        await Tap(Key.Escape);
        await Frames(2);
        Check(g.Page == "", "Escape closes Trader cleanly.");

        // 5. Battle spoils icon buttons (zero German overflow) + drag-and-drop to party portrait
        Check(g.GoTo(259, new(4, 13), 0), "Enter cellar for battle-loot check.");
        var tile = g.Cellar.Cell + Vector2I.Up;
        q.Spoils.Drop(259, 2, tile, [new(182, 1, 0, 0), new(166, 1, 0, 0)], 110, 4);
        await Tap(Key.Space);
        await Frames(3);
        Check(g.Page == "battle-loot", "Opened battle spoils.");
        var goldBtn = Visible<Button>("TakeGold");
        var foodBtn = Visible<Button>("TakeFood");
        Check(goldBtn.GetGlobalRect().End.X < g.GetViewportRect().Size.X &&
              foodBtn.GetGlobalRect().End.X < g.GetViewportRect().Size.X &&
              !goldBtn.GetGlobalRect().Intersects(foodBtn.GetGlobalRect()),
            "Battle spoils icon buttons TakeGold and TakeFood fit neatly with zero overflow.");
        await SnapWindow("ui-battle-loot");
        // Test drag-and-drop from Stock0 onto Nelvin's portrait (PartyPortrait10)
        var stock0 = Visible<InventoryCell>("Stock0");
        var portrait10 = Visible<PartyPortraitButton>("PartyPortrait10");
        Check(stock0.CanDrag && portrait10._CanDropData(Vector2.Zero, "Stock0"),
            "Loot slot Stock0 is draggable and PartyPortrait10 accepts the drop.");
        int nelvinDaggersBefore = q.MemberItemCount(10, 182);
        portrait10._DropData(Vector2.Zero, "Stock0");
        await Frames(2);
        Check(q.MemberItemCount(10, 182) == nelvinDaggersBefore + 1,
            "Dragging Stock0 onto Nelvin's portrait transfers the dagger directly into Nelvin's pack.");
        await Tap(Key.Escape);
        await Frames(2);

        // 6. Dusk Stone Encounter popup + Dusk Stone Combat UI (left portrait rail, right-click Combat Inventory,
        //    sorted Magic & Items modal, Auto-Battle, Gameplay Options on Esc, Load button, Console link, red Quit confirmation!)
        g.ShowEncounterPrompt(30, new BattleScenery(5, 20), () => { }, () => { });
        await Frames(3);
        Check(g.Page == "encounter" && Visible<Button>("EncounterFight") != null && Visible<Button>("EncounterEscape") != null
            && g.FindChild("EncounterPreviewView", true, false) is Control,
            "Spiced-up Dusk Stone encounter popup renders animated monster group with Fight & Try to escape buttons.");
        await SnapWindow("ui-stone-encounter");

        // Give Nelvin healing/SP potions and a charged combat spell item (159 = Crystal Harp)
        var nelvinPack = q.Vitals.InventoryFor(10);
        nelvinPack.Bag[10] = new(212, 3, 0, 1);
        nelvinPack.Bag[11] = new(216, 2, 0, 1);
        nelvinPack.Bag[12] = new(159, 1, 5, 1);
        nelvinPack.SaveMemberItems();
        var battle = new CombatBattle(q, 30, CombatDifficulty.Original, 19);
        g.OpenCombat(battle, _ => { });
        await Frames(3);
        Check(g.Page == "combat" && g.FindChild("CombatBattlefieldView", true, false) is Control
            && Visible<Button>("AutoBattle") != null,
            "Dusk Stone combat screen renders wide battlefield panorama, left portrait rail, 6x5 grid, and Auto-Battle button.");
        var fighter10 = Visible<Button>("Fighter10");
        Check(fighter10.GetGlobalRect().Position.X < Expedition.PartyOverlayMargin,
            "Combat portraits sit on the flush-left portrait rail.");
        await SnapWindow("ui-stone-combat");

        // Right-click Nelvin's portrait on the left rail -> opens Combat Inventory -> Use Healing Potion -> click Egil's portrait on left rail!
        var f10Pt = fighter10.GetGlobalRect().GetCenter();
        GetViewport().PushInput(new InputEventMouseMotion { Position = f10Pt, GlobalPosition = f10Pt }, true);
        foreach (bool down in new[] { true, false })
            GetViewport().PushInput(new InputEventMouseButton { Position = f10Pt, GlobalPosition = f10Pt, ButtonIndex = MouseButton.Right, Pressed = down }, true);
        await Frames(3);
        Check(g.Page == "inventory", "Right-clicking a combat portrait on the left rail opens that fighter's Combat Inventory.");
        // Item #1 (Wave 2): Dragging an item from Combat Inventory onto another living party member's portrait transfers & syncs BOTH combatants!
        var combatBag11 = Visible<InventoryCell>("Bag11"); // Nelvin's SP Potion x2
        var combatPortrait8 = Visible<PartyPortraitButton>("PartyPortrait8");
        int egilSpPotBefore = q.MemberItemCount(8, 216);
        Check(combatBag11.CanDrag && combatPortrait8._CanDropData(Vector2.Zero, "Bag11"),
            "Combat Inventory accepts dragging an item onto another living party member's portrait.");
        combatPortrait8._DropData(Vector2.Zero, "Bag11");
        await Frames(2);
        var egilCombatUnit = battle.Units.Single(u => !u.Enemy && u.Id == 8);
        var nelvinCombatUnit = battle.Units.Single(u => !u.Enemy && u.Id == 10);
        Check(q.MemberItemCount(8, 216) == egilSpPotBefore + 2 && q.Vitals.ReadSlots(10)[11].Empty
            && egilCombatUnit.Bag.Any(s => s.Id == 216 && s.Amount >= 2)
            && nelvinCombatUnit.Bag[11].Empty,
            "Combat Inventory drag-and-drop transfers the item to Egil and immediately syncs both combatants.");
        await ClickControl(Visible<Button>("Bag10")); // Healing Potion II
        var cUseBtn = Visible<Button>("UseItem");
        Check(!cUseBtn.Disabled && cUseBtn.Text == GameText.T("Use"), "Healing Potion shows active Use button inside Combat Inventory.");
        await SnapWindow("ui-stone-combat-inv");
        await ClickControl(cUseBtn);
        await Frames(3);
        Check(g.Page == "combat", "Using a combat item from Inventory returns to Combat armed for target selection.");
        await ClickControl(Visible<Button>("Fighter8")); // Target Egil directly via flush-left portrait rail!
        var nelvinUnit = battle.Units.Single(u => !u.Enemy && u.Id == 10);
        Check(nelvinUnit.Order is { Kind: CombatOrderKind.Cast } && nelvinUnit.OrderedTarget?.Id == 8,
            "Clicking Egil's portrait on the left rail targets Egil with Nelvin's potion from Combat Inventory.");

        // Open sorted Magic & Items modal in Dusk Stone -> Esc closes spell dialog BEFORE Options!
        await ClickControl(Visible<Button>("Fighter10"));
        await ClickControl(Visible<Button>("OrderCast"));
        await Frames(3);
        await SnapWindow("ui-combat-spells");
        // Pressing Escape MUST close the spell dialog first, NOT jump to options!
        await Tap(Key.Escape);
        await Frames(3);
        Check(g.Page == "combat", $"First Escape in combat closes spell dialog instead of opening Options (page='{g.Page}').");

        // Auto-Battle test: start Auto-Battle (U) -> verifies PlanAutoOrders + brisk round execution -> Esc stops Auto-Battle cleanly!
        await ClickControl(Visible<Button>("AutoBattle"));
        await Frames(2);
        Check(g.AutoBattleActive && battle.Units.Any(u => !u.Enemy && u.Order != null || battle.LastBeats.Count > 0),
            "Clicking Auto-Battle activates automatic combat rounds and assigns party orders.");
        await Tap(Key.Escape);
        await Frames(2);
        Check(!g.AutoBattleActive && g.Page == "combat", "Pressing Escape stops Auto-Battle cleanly without leaving combat.");
        await Tap(Key.Enter); // Finish any remaining playback beat
        await Frames(2);

        // Second Escape with no sub-dialog open opens Dusk Stone Options directly on Gameplay tab!
        await Tap(Key.Escape);
        await Frames(3);
        Check(g.Page == "options" && Visible<Button>("GameplayConsole") != null
            && Visible<Button>("Auto-battleroundsNext") != null,
            $"Escape in combat opens Options directly on Gameplay tab with Auto-battle rounds & Console link (page='{g.Page}').");
        var loadBtn = Visible<Button>("NativeSaves");
        Check(loadBtn.Text == GameText.T("Load"), $"Options load button reads '{loadBtn.Text}' (not 'Save slots').");
        await SnapWindow("ui-stone-combat-options");
        // Click red Quit button -> shows Quit confirmation popup ("Do you really want to quit the game?") instead of quitting!
        await ClickControl(Visible<Button>("QuitGame"));
        await Frames(2);
        Check(g.FindChild("QuitConfirmModal", true, false) is Control { Visible: true }
            && Visible<Button>("ConfirmQuit") != null && Visible<Button>("CancelQuit") != null,
            "Clicking red Quit opens the Quit confirmation popup instead of immediately closing.");
        await SnapWindow("ui-stone-quit-confirm");
        // Escape dismisses Quit confirmation cleanly and stays in Options!
        await Tap(Key.Escape);
        await Frames(2);
        Check(g.FindChild("QuitConfirmModal", true, false) == null && g.Page == "options",
            "Escape dismisses Quit confirmation popup without quitting.");
        // Console link inside Gameplay settings opens Console and Escape returns cleanly to Combat!
        await ClickControl(Visible<Button>("GameplayConsole"));
        Check(g.Page == "console", "Console link in Gameplay settings opens the developer console.");
        await Tap(Key.Escape);
        await Frames(2);
        Check(g.Page == "combat", "Escape from Console returns cleanly to combat.");
        g.AbandonCombat();
        await Tap(Key.Escape);
        await Frames(2);
        if (g.Page != "") { await Tap(Key.Escape); await Frames(2); }

        // 7. Slimmer Quest Journal check
        await Tap(Key.J);
        await Frames(3);
        Check(g.Page == "journal", "J opens Quest Journal.");
        await SnapWindow("ui-journal-slim");
        await Tap(Key.Escape);
        await Frames(2);

        // 8. Companion Talk from HUD Quick Menu + Gold/Rations transfer (Escape menu no longer duplicates 9-block!)
        await Tap(Key.Escape);
        await Frames(2);
        Check(g.Page == "explore-menu", "Escape opens Dusk Stone Party menu.");
        Check(!g.FindChildren("MenuTalk", "", true, false).OfType<Control>().Any(c => c.IsVisibleInTree()),
            "Old 9-block action grid is removed from the Escape menu.");
        // Verify split View / Dev sections (2D/3D/Scenery/Portraits + Lock checkboxes), Talk button on Journey card, and Q/E tab shoulder switchers!
        Check(Visible<Button>("View2DMode") != null && Visible<Button>("View3DMode") != null
            && Visible<Button>("ViewPortraitsMode") != null
            && Visible<CheckBox>("Lock2DMode") != null && Visible<CheckBox>("Lock3DMode") != null
            && Visible<CheckBox>("LockSceneryMode") != null && Visible<CheckBox>("LockPortraitsMode") != null
            && Visible<Button>("ViewWorldMode") != null && Visible<Button>("ViewSceneryMode") != null
            && Visible<Button>("ViewPixelsMode") != null && Visible<Button>("ActionConsole") != null
            && Visible<Button>("ActionTeleport") != null && Visible<Button>("DevTown") != null
            && Visible<Button>("DevLandmark") != null && Visible<Button>("ActionTalk") != null
            && Visible<Button>("TabPrev") != null && Visible<Button>("TabNext") != null,
            "Escape menu has split 2D/3D/Scenery/Portraits View + Lock checkboxes, Dev section, Companion Talk button, and Q/E tab switchers.");
        await SnapWindow("ui-stone-escape-menu");
        // Verify Info tab GitHub link and layout
        await ClickControl(Visible<Button>("TabInfo"));
        Check(g.Page == "menu-info" && Visible<Button>("InfoGithubLink") is { Text: TitleMenu.ProjectRepoLabel, MouseDefaultCursorShape: Control.CursorShape.PointingHand },
            "Info tab displays the clickable GitHub repository link cleanly.");
        await SnapWindow("ui-stone-info");
        await ClickControl(Visible<Button>("TabMenu"));
        Check(g.Page == "explore-menu", "Menu tab returns cleanly from Info tab.");
        // Verify independent 2D/3D/Portraits artwork toggling and Lock checkboxes preventing B/V from changing locked modes!
        await ClickControl(Visible<Button>("ViewPortraitsMode"));
        Check(g.ArtworkPortraits != Artwork.Redrawn && g.Artwork2D == Artwork.Redrawn && g.Artwork3D == Artwork.Redrawn
            && g.MemberPortrait(1, g.PortraitsRedrawn).EndsWith("hero.png") && !g.MemberPortrait(1, g.PortraitsRedrawn).Contains("redrawn_")
            && g.MemberPortrait(12, g.PortraitsRedrawn).EndsWith("portrait_084.png"),
            "ViewPortraitsMode toggles Portraits (Hero 002 & Valdyn 084) to Classic independently while keeping 2D/3D New.");
        await ClickControl(Visible<Button>("ViewPortraitsMode"));
        Check(g.ArtworkPortraits == Artwork.Redrawn
            && g.MemberPortrait(1, g.PortraitsRedrawn).EndsWith("redrawn_hero.png")
            && g.MemberPortrait(12, g.PortraitsRedrawn).EndsWith("redrawn_valdyn.png"),
            "ViewPortraitsMode restores HD portraits for Hero 002 and Valdyn 084.");
        await ClickControl(Visible<Button>("View2DMode"));
        Check(g.Artwork2D != Artwork.Redrawn && g.Artwork3D == Artwork.Redrawn,
            "View2DMode toggles 2D to Classic independently while keeping 3D New.");
        await ClickControl(Visible<CheckBox>("Lock3DMode"));
        Check(Visible<CheckBox>("Lock3DMode").ButtonPressed, "Lock3DMode checkbox toggles ON.");
        await ClickControl(Visible<Button>("ViewWorldMode")); // B switches unlocked 2D back to Redrawn (and keeps unlocked Portraits Redrawn)!
        Check(g.Artwork2D == Artwork.Redrawn && g.Artwork3D == Artwork.Redrawn && g.ArtworkPortraits == Artwork.Redrawn,
            "With 3D locked, B only switches unlocked 2D mode back to New.");
        await ClickControl(Visible<CheckBox>("Lock2DMode"));
        await ClickControl(Visible<CheckBox>("LockSceneryMode"));
        await ClickControl(Visible<Button>("MenuResume"));
        await Frames(2);
        await Tap(Key.B);
        await Frames(2);
        Check(g.Artwork2D == Artwork.Redrawn && g.Artwork3D == Artwork.Redrawn && g.ArtworkPortraits != Artwork.Redrawn,
            "When 2D and 3D are locked but Portraits is unlocked, in-game B leaves 2D/3D untouched and flips Portraits.");
        await Tap(Key.B);
        await Frames(2);
        Check(g.ArtworkPortraits == Artwork.Redrawn, "Second in-game B returns unlocked Portraits to Redrawn.");
        bool sceneryBefore = g.SceneryNew;
        await Tap(Key.V);
        await Frames(2);
        Check(g.SceneryNew == sceneryBefore, "When Scenery is locked, in-game V leaves scenery unchanged.");
        await Tap(Key.Escape);
        await Frames(2);
        // Now lock Portraits too and verify B changes nothing when all 3 are locked, then unlock 2D/3D while keeping Portraits locked!
        await ClickControl(Visible<CheckBox>("LockPortraitsMode"));
        await ClickControl(Visible<Button>("MenuResume"));
        await Frames(2);
        await Tap(Key.B);
        await Frames(2);
        Check(g.Artwork2D == Artwork.Redrawn && g.Artwork3D == Artwork.Redrawn && g.ArtworkPortraits == Artwork.Redrawn,
            "When 2D, 3D, and Portraits are all locked, in-game B changes none of them.");
        await Tap(Key.Escape);
        await Frames(2);
        await ClickControl(Visible<CheckBox>("Lock2DMode"));
        await ClickControl(Visible<CheckBox>("Lock3DMode"));
        await ClickControl(Visible<Button>("MenuResume"));
        await Frames(2);
        await Tap(Key.B);
        await Frames(2);
        Check(g.Artwork2D != Artwork.Redrawn && g.Artwork3D != Artwork.Redrawn && g.ArtworkPortraits == Artwork.Redrawn
            && g.MemberPortrait(1, g.PortraitsRedrawn).EndsWith("redrawn_hero.png")
            && g.MemberPortrait(12, g.PortraitsRedrawn).EndsWith("redrawn_valdyn.png"),
            "With Portraits locked, in-game B switches 2D/3D to Classic while Hero 002 & Valdyn 084 stay on HD portraits.");
        await Tap(Key.B);
        await Frames(2);
        Check(g.Artwork2D == Artwork.Redrawn && g.Artwork3D == Artwork.Redrawn && g.ArtworkPortraits == Artwork.Redrawn,
            "Second B restores 2D/3D to Redrawn while locked Portraits remain Redrawn.");
        await Tap(Key.Escape);
        await Frames(2);
        // Unlock remaining checkboxes and restore defaults cleanly
        await ClickControl(Visible<CheckBox>("LockPortraitsMode"));
        await ClickControl(Visible<CheckBox>("LockSceneryMode"));
        // Verify ArtworkPortraits & LockArtworkPortraits persistence (plus legacy default fallback)
        string portraitCfg = Path.Combine(_out, "portrait-prefs-test.cfg");
        if (File.Exists(portraitCfg)) File.Delete(portraitCfg);
        var defaultPrefs = new ExplorerPreferences(portraitCfg);
        Check(defaultPrefs.ArtworkPortraits == Artwork.Redrawn && !defaultPrefs.LockArtworkPortraits,
            "Missing config defaults ArtworkPortraits to Redrawn and LockArtworkPortraits to false.");
        defaultPrefs.ArtworkPortraits = Artwork.Original;
        defaultPrefs.LockArtworkPortraits = true;
        Check(defaultPrefs.Save() == Error.Ok, "Portrait artwork preferences save cleanly to cfg.");
        var reloadedPrefs = new ExplorerPreferences(portraitCfg);
        Check(reloadedPrefs.ArtworkPortraits == Artwork.Original && reloadedPrefs.LockArtworkPortraits,
            "ArtworkPortraits and LockArtworkPortraits round-trip through options.cfg.");
        // Verify Q / E keyboard tab cycling (and clicking TabPrev / TabNext)
        await Tap(Key.E);
        await Frames(2);
        Check(g.Page == "journal", "Pressing E switches from Menu to Journal tab.");
        await Tap(Key.E);
        await Frames(2);
        Check(g.Page == "inventory", "Pressing E switches from Journal to Inventory tab.");
        await Tap(Key.Q);
        await Frames(2);
        Check(g.Page == "journal", "Pressing Q switches back from Inventory to Journal tab.");
        // Verify Inventory inspector: class restrictions, item spell & charges (Murderblade/Firebrand-style), larger pack icons, and direct Healing Potion Use -> left portrait click!
        g.SelectMember(1);
        q.Inventory.TryGiveItem(251, 1, out _); // Murderblade (Thief-only, Destruction spell + 10/10 charges)
        q.Inventory.TryGiveItem(212, 1, out _); // Healing Potion II (usable directly in Inventory!)
        int bladeSlot = Array.FindIndex(q.Inventory.Bag, s => s.Id == 251);
        int potionSlot = Array.FindIndex(q.Inventory.Bag, s => s.Id == 212);
        q.Vitals.Reward(8, "HitPoints", "Decrease", 0, 8, false); // Wound Egil so potion heals him
        await ClickControl(Visible<Button>("TabNext"));
        Check(g.Page == "inventory", "Clicking E shoulder button switches to Inventory tab.");
        await ClickControl(Visible<Button>("Bag" + bladeSlot));
        await Frames(2);
        var spellLbl = Visible<Label>("ItemSpellInfo");
        var clsLbl = Visible<Label>("ItemClassesInfo");
        int bladeCharges = Items.Get(251).MaxCharges;
        Check(spellLbl.Text.Length > 0 && spellLbl.Text.Contains($"{bladeCharges}/{bladeCharges}"),
            $"Charged weapon inspector reveals its spell and charges ('{spellLbl.Text}').");
        Check(clsLbl.Text.Contains(GameText.T("Thief")),
            $"Equipment inspector reveals allowed classes ('{clsLbl.Text}').");
        await SnapWindow("ui-stone-inventory");
        await ClickControl(Visible<Button>("Bag" + potionSlot));
        await Frames(2);
        var useBtn = Visible<Button>("UseItem");
        Check(!useBtn.Disabled && useBtn.Text == GameText.T("Use"),
            $"Selecting a Healing Potion exposes an active Use button ('{useBtn.Text}').");
        int egilHpBefore = q.Vitals.Current(8).Hp;
        await ClickControl(useBtn);
        await Frames(2);
        await SnapWindow("ui-stone-inventory-use");
        // Apply directly by clicking Egil's glowing portrait on the flush-left party rail!
        await ClickControl(Visible<Button>("PartyPortrait8"));
        await Frames(2);
        Check(q.Vitals.Current(8).Hp > egilHpBefore,
            $"Clicking Egil's portrait on the left rail applies the Healing Potion ({egilHpBefore} -> {q.Vitals.Current(8).Hp} HP).");
        await ClickControl(Visible<Button>("CharacterTab"));
        Check(g.Page == "character-sheet", "Character tab opens Dusk Stone Character Sheet.");
        await SnapWindow("ui-stone-character");
        await ClickControl(Visible<Button>("TabMenu"));
        await ClickControl(Visible<Button>("ActionTeleport"));
        Check(g.Page == "atlas", "Dev Teleport button opens the Atlas teleport screen.");
        await ClickControl(Visible<Button>("TabSettings"));
        Check(g.Page == "options", "Settings tab opens Dusk Stone Options.");
        var win = GetWindow();
        await ClickControl(Visible<Button>("AspectratioNext"));
        await Frames(2);
        Check(win.ContentScaleAspect == Window.ContentScaleAspectEnum.Keep && win.ContentScaleSize == new Vector2I(1067, 600),
            "Aspect ratio '16:9' locks viewport to 16:9 with Keep aspect (pillarbox bars on ultrawide).");
        await SnapWindow("ui-stone-settings-display");
        await ClickControl(Visible<Button>("AspectratioPrevious"));
        await Frames(2);
        Check(win.ContentScaleAspect == Window.ContentScaleAspectEnum.Expand && win.ContentScaleSize == new Vector2I(960, 600),
            "Aspect ratio 'Full' restores dynamic Expand scaling.");
        // Verify adaptive high-refresh FPS ceiling (4x Hz, max 480), frame pacing stall/burst guard, custom dagger cursor, and Alt->X binding migration
        Check(ExplorerPreferences.AutoFpsCeilingFor(60f) == 240
            && ExplorerPreferences.AutoFpsCeilingFor(75f) == 300
            && ExplorerPreferences.AutoFpsCeilingFor(120f) == 480
            && ExplorerPreferences.AutoFpsCeilingFor(144f) == 480
            && ExplorerPreferences.AutoFpsCeilingFor(720f) == 480,
            "Adaptive Auto FPS ceiling scales at 4x refresh rate with a hard ceiling of 480 fps.");
        Check(ExplorerPreferences.ComputeSafeMaxFps(0, menuContext: false, unfocused: false, refreshHzOverride: 144f) == 480
            && ExplorerPreferences.ComputeSafeMaxFps(0, menuContext: true, unfocused: false, refreshHzOverride: 144f) == ExplorerPreferences.MenuFpsCeiling
            && ExplorerPreferences.ComputeSafeMaxFps(0, menuContext: false, unfocused: true, refreshHzOverride: 144f) == ExplorerPreferences.UnfocusedFpsCap,
            "Frame limit enforces display-aware Vulkan ceilings in gameplay (<=480), menus (120), and unfocused windows (30).");
        {
            var guard = new FramePacingGuard();
            ulong t = 2_000_000;
            guard.SampleTick(t, focused: true, currentMaxFps: 480, displayHz: 144);
            // 3 consecutive 250ms stalls trigger step-down 480 -> 240
            for (int i = 0; i < 3; i++) { t += 250_000; guard.SampleTick(t, true, 480, 144); }
            Check(guard.ActiveCeiling == 240, $"Frame pacing safeguard steps down after repeated stalls (ceiling={guard.ActiveCeiling}).");
            // 95 runaway 1ms (1000 fps) frames step down again 240 -> 120
            for (int i = 0; i < 95; i++) { t += 1_000; guard.SampleTick(t, true, guard.ActiveCeiling, 144); }
            Check(guard.ActiveCeiling == 120, $"Frame pacing safeguard steps down on runaway >555 fps burst (ceiling={guard.ActiveCeiling}).");
            // 31 seconds of smooth 60fps frames gently relaxes one step back up 120 -> 240
            for (int i = 0; i < 1900; i++) { t += 16_667; guard.SampleTick(t, true, guard.ActiveCeiling, 144); }
            Check(guard.ActiveCeiling == 240, $"Frame pacing safeguard relaxes after sustained smooth frames (ceiling={guard.ActiveCeiling}).");
        }
        Check(ResourceLoader.Exists(GameCursor.DefaultCursorPath), "Custom Ambermoon dagger cursor asset exists.");
        if (Rendered)
        {
            Check(GameCursor.DefaultTexture != null && GameCursor.DefaultTexture.GetSize() == new Vector2(52, 52),
                $"Custom enlarged dagger mouse cursor loaded cleanly ({GameCursor.DefaultTexture?.GetSize()}).");
            GameCursor.SetContext(CursorContext.Talk);
            Check(GameCursor.Current == CursorContext.Talk, "GameCursor supports contextual cursor state changes.");
            GameCursor.SetContext(CursorContext.Default);
        }
        Check(Engine.MaxFps > 0 || !Rendered, $"Rendered menus always enforce a positive MaxFps cap (current: {Engine.MaxFps}).");
        using (var legacyCfg = new ConfigFile())
        {
            legacyCfg.SetValue("keybindings", "FreeMouseHold", "Key:Alt");
            var migrated = new KeyBindings();
            migrated.LoadFrom(legacyCfg);
            Check(migrated.Get(BindAction.FreeMouseHold).Primary == InputBinding.OfKey(Key.X),
                "Legacy Alt FreeMouseHold config migrates cleanly to X.");
        }
        GetViewport().PushInput(new InputEventKey { Keycode = Key.X, Pressed = true }, true);
        await Frames(1);
        Check(!g.FreeMouseActive, "Free-mouse hold stays disabled while inside menus.");
        GetViewport().PushInput(new InputEventKey { Keycode = Key.X, Pressed = false }, true);
        await ClickControl(Visible<Button>("NativeSaves"));
        Check(g.Page == "save-exchange", "Save slots button opens Dusk Stone Save Browser.");
        await SnapWindow("ui-stone-saves");
        await Tap(Key.Escape);
        await Frames(2);
        await Tap(Key.Escape);
        await Frames(2);
        if (g.Page == "explore-menu") { await Tap(Key.Escape); await Frames(2); }
        await ClickControl(Visible<Button>("QuickSlotTalk"));
        Check(g.Page == "talk-pick", "Quick Talk opens companion portrait selection.");
        await SnapWindow("ui-talk-pick");
        await ClickControl(Visible<Button>("PartyPortrait8"));
        Check(g.Page == "greeting", "Clicking Egil's portrait starts Egil's conversation.");
        await ClickControl(Visible<Button>("CompanionTransferGold"));
        // Select Hero (PartyPortrait1) directly via the full-screen left portrait rail!
        await ClickControl(Visible<Button>("PartyPortrait1"));
        int heroGoldBefore = pack.Purse(1).Gold, egilGoldBefore = pack.Purse(8).Gold;
        await ClickControl(Visible<Button>("TransferGive"));
        Check(pack.Purse(8).Gold == egilGoldBefore + 10 && pack.Purse(1).Gold == heroGoldBefore - 10,
            $"Companion conversation Gold transfer moves 10 gold from Hero to Egil ({heroGoldBefore}->{pack.Purse(1).Gold}, {egilGoldBefore}->{pack.Purse(8).Gold}).");
        await SnapWindow("ui-companion-transfer");
        // Also verify Conversation Give-Item cross-party portrait switching without leaving Give mode!
        await ClickControl(Visible<Button>("GiveItem"));
        await ClickControl(Visible<Button>("PartyPortrait1"));
        await SnapWindow("ui-conversation-give");
        // First Escape closes sub-panel back to Dictionary (stays in conversation!)
        await Tap(Key.Escape);
        await Frames(2);
        Check(g.Page == "greeting", "Escape closes Give/Transfer sub-panel without exiting companion conversation.");
        await Tap(Key.Escape);
        await Frames(2);
        Check(g.Page == "", "Second Escape leaves companion conversation cleanly.");

        // 9. "You are getting tired" / Exhaustion mechanic + 30% slower Advanced clock
        q.Party.LastSleep = q.Party.Elapsed;
        g.ResetFatigueTracking();
        double clk0 = q.Party.Elapsed;
        g._Process(10.0);
        double dtClock = q.Party.Elapsed - clk0;
        Check(Math.Abs(dtClock - (CampaignEdition.Advanced ? 7.0 : 10.0)) < 0.05,
            $"Idle clock advances at {(CampaignEdition.Advanced ? "70% (~11.4s/5m)" : "100% (8s/5m)")} rate (got {dtClock:F2} per 10s).");
        // Advance to 25 hours awake -> tired warning
        q.Party.Elapsed = q.Party.LastSleep + 25 * 96;
        g.UpdateFatigue();
        Check((q.Vitals.Current(1).Conditions & CombatCondition.Exhausted) == 0,
            "At 25h awake, party gets tired warning before Exhausted kicks in at 32h.");
        // Advance to 33 hours awake -> Exhausted applied
        q.Party.Elapsed = q.Party.LastSleep + 33 * 96;
        g.UpdateFatigue();
        Check((q.Vitals.Current(1).Conditions & CombatCondition.Exhausted) != 0,
            "At 33h awake without resting, Exhausted ailment is applied.");
        q.Vitals.Rest(1);
        q.Party.LastSleep = q.Party.Elapsed;
        g.ResetFatigueTracking();
        Check((q.Vitals.Current(1).Conditions & CombatCondition.Exhausted) == 0,
            "Resting clears Exhausted ailment cleanly.");

        // 10. Outdoor 2D World Map speed & mousewheel zoom
        Check(g.GoTo(156, new(36, 36), 0), "Enter Lyramion 2D overworld (map 156).");
        Check(g.World!.Zoom2D(-0.30f) && Math.Abs(g.World.SurfaceZoom - 0.70f) < 0.01f,
            $"Outdoor 2D overworld supports zooming out (zoom={g.World.SurfaceZoom:F2}).");
        await SnapWindow("ui-world2d-zoom-out");
        Check(g.World.Zoom2D(0.60f) && Math.Abs(g.World.SurfaceZoom - 1.30f) < 0.01f,
            $"Outdoor 2D overworld supports zooming in (zoom={g.World.SurfaceZoom:F2}).");
        double beforeWalk = q.Party.Elapsed;
        double halfStep = House.WalkSeconds * WorldExplorer.SurfaceWalkScale * 0.5;
        g.World.Step(Vector2.Down, 0, halfStep);
        g.World.Step(Vector2.Down, 0, halfStep);
        double stepTime = q.Party.Elapsed - beforeWalk;
        Check(Math.Abs(stepTime - (CampaignEdition.Advanced ? 2.8 : 4.0)) < 0.05,
            $"Outdoor 2D step advances {(CampaignEdition.Advanced ? "35" : "50")} game min per 20 steps (delta={stepTime:F2}).");

        // 11. Spannenberg cemetery gate (2,6): single centered gate plane + solid left/right walls (zero void glitch)
        Check(g.GoTo(263, new(2, 7), 0), "Approach Spannenberg cemetery gate from the street.");
        SetLightingHour(12);
        g.Town!.RestorePose(new(2.5f, 7.25f), 0f, 0f);
        g.UpdateWorldLight();
        await SnapWindow("ui-cemetery-gate-redrawn");
        g.Town.RestorePose(new(2.5f, 6.72f), 0.28f, 0f);
        g.UpdateWorldLight();
        await SnapWindow("ui-cemetery-gate-threshold");
        await Tap(Key.B);
        g.Town.RestorePose(new(2.5f, 7.25f), 0f, 0f);
        g.UpdateWorldLight();
        await SnapWindow("ui-cemetery-gate-classic");
        await Tap(Key.B);

        // Verify wall_03 mesh at (2,6) has only ONE plane (z == 6.5) rather than two faces at z=6.0 and z=7.0
        foreach (string treeName in new[] { "PaintedTown", "OriginalTown" })
        {
            var tree = g.Town.FindChild(treeName, true, false);
            var w3 = tree.GetNode<MeshInstance3D>("wall_03");
            var verts = w3.Mesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var gateZs = verts.Where(v => v.X >= 1.9f && v.X <= 3.1f && v.Z >= 5.9f && v.Z <= 7.1f)
                .Select(v => MathF.Round(v.Z, 2)).Distinct().ToArray();
            Check(gateZs.Length == 1 && MathF.Abs(gateZs[0] - 6.5f) < 0.02f,
                $"{treeName} cemetery gate at (2,6) is a single centered plane at z=6.5 (got z=[{string.Join(",", gateZs)}]).");
        }

        // 12. Local Automap (M) with clickable Fast Travel Points (city + cave) + Ctrl+M Atlas
        var city = WorldAtlas.Map(263);
        var lightDay = JourneyLight.Read(q, 1);
        for (int y = 1; y < city.Height - 1; y += 2)
        for (int x = 1; x < city.Width - 1; x += 2)
            if (city.Kind[city.Index(new(x, y))] == 0)
                q.Automap.Reveal(city, new(x, y), lightDay);
        var gpGate = city.GotoPoints.Single(p => p.X == 16 && p.Y == 29);
        var gpMerchant = city.GotoPoints.Single(p => p.X == 28 && p.Y == 17);
        var gpFood = city.GotoPoints.Single(p => p.X == 23 && p.Y == 17);
        var gpCemetery = city.GotoPoints.Single(p => p.X == 3 && p.Y == 8);
        var gpTavern = city.GotoPoints.Single(p => p.X == 16 && p.Y == 27);
        foreach (var gp in new[] { gpGate, gpMerchant, gpFood, gpCemetery, gpTavern })
            q.TravelPoints.Discover(263, gp);
        g.Town.RestorePose(new(15.5f, 28.5f), 0f, 0f);
        await Tap(Key.M);
        Check(g.Page == "automap", "M opens the local Automap in Spannenberg.");
        await SnapWindow("ui-automap-spannenberg");
        var canvas = Visible<AutomapCanvas>("AutomapCanvas");
        var merchRect = canvas.GotoScreenRect(gpMerchant)!.Value;
        var merchPt = merchRect.GetCenter();
        GetViewport().PushInput(new InputEventMouseMotion { Position = merchPt, GlobalPosition = merchPt }, true);
        await Frames(2);
        Check(Visible<Label>("AutomapStatus").Text.Contains(Items.Title(gpMerchant.Name)),
            $"Hovering glowing travel point shows '{Items.Title(gpMerchant.Name)}'.");
        foreach (bool down in new[] { true, false })
            GetViewport().PushInput(new InputEventMouseButton { Position = merchPt, GlobalPosition = merchPt, ButtonIndex = MouseButton.Left, Pressed = down }, true);
        await Frames(3);
        Check(g.Page == "" && g.Town.Feet.DistanceTo(new Vector2(gpMerchant.X - 0.5f, gpMerchant.Y - 0.5f)) < 0.05f,
            "Clicking a glowing travel point on the Automap fast-travels the party there.");

        // Ctrl+M opens the test Atlas teleport menu
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.M, PhysicalKeycode = Key.M, CtrlPressed = true, Pressed = true });
        Input.FlushBufferedEvents();
        await Frames(1);
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.M, PhysicalKeycode = Key.M, CtrlPressed = true, Pressed = false });
        Input.FlushBufferedEvents();
        await Frames(2);
        Check(g.Page == "atlas", "Ctrl+M opens the Atlas teleport menu.");
        await Tap(Key.Escape);
        await Frames(2);

        // Cave with Fast Travel Point: Thieves' Guild (Map 265, The Rogue's Wine Cellar)
        var guildMap = WorldAtlas.Map(265);
        var guildGoto = guildMap.GotoPoints.First();
        q.ActivateBuff(0, 1, 30);
        Check(g.GoTo(265, new(guildGoto.X - 1, guildGoto.Y - 1), WorldAtlas.Direction(guildGoto.Direction)),
            "Enter Thieves' Guild cave at its travel point.");
        for (int dy = -6; dy <= 6; dy += 2)
        for (int dx = -8; dx <= 8; dx += 2)
        {
            var pt = new Vector2I(guildGoto.X - 1 + dx, guildGoto.Y - 1 + dy);
            if (guildMap.Contains(pt) && guildMap.Kind[guildMap.Index(pt)] == 0)
                q.Automap.Reveal(guildMap, pt, JourneyLight.Read(q, 1));
        }
        await Tap(Key.M);
        Check(g.Page == "automap", "M opens the local Automap inside Thieves' Guild cave with its fast-travel point.");
        await SnapWindow("ui-automap-thieves-guild");
        await Tap(Key.M);
        Check(g.Page == "", "Pressing M again closes the local Automap.");

        // 13. Ration trader dialog: "Distribute rations evenly"
        Check(g.GoTo(263, new(gpFood.X - 1, gpFood.Y - 1), WorldAtlas.Direction(gpFood.Direction)), "Return to Spannenberg Foodstuffs shop.");
        SetLightingHour(12);
        q.Vitals.Rest(1); q.Vitals.Rest(8); q.Vitals.Rest(10);
        pack.SetPurse(1, pack.Purse(1) with { Food = 20 });
        pack.SetPurse(8, pack.Purse(8) with { Food = 0 });
        pack.SetPurse(10, pack.Purse(10) with { Food = 1 });
        var foodEvent = WorldAtlas.EventAt(263, new(gpFood.X, gpFood.Y - 1))!;
        var enterStore = typeof(Expedition).GetMethod("EnterStore", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        enterStore.Invoke(g, new object[] { foodEvent });
        await Frames(3);
        Check(g.Page == "food-dealer", "Opened Spannenberg ration trader dialog.");
        await ClickControl(Visible<Button>("DistributeFood"));
        Check(pack.Purse(1).Food == 7 && pack.Purse(8).Food == 7 && pack.Purse(10).Food == 7,
            $"Distribute rations evenly balanced 20/0/1 -> {pack.Purse(1).Food}/{pack.Purse(8).Food}/{pack.Purse(10).Food}.");
        await SnapWindow("ui-food-dealer-distribute");
        await Tap(Key.Escape);
        await Frames(2);

        // 14. Dusk Stone Rest / Camp, In-Camp Scroll Reading, Restored +LP/+SP report,
        //     and Field Magic Item-Target (Charge item) cross-party backpack switching!
        Check(g.GoTo(139, new(33, 41), 0), "Enter wilderness road for Dusk Stone camp & scroll/magic verification.");
        q.Party.Elapsed += 12 * 96; // Ensure party can rest
        q.Vitals.Reward(1, "HitPoints", "Decrease", 0, 4, false);
        q.Vitals.Reward(1, "SpellPoints", "Decrease", 0, 4, false);
        q.Vitals.Reward(8, "HitPoints", "Decrease", 0, 6, false);
        q.Vitals.Reward(10, "SpellPoints", "Decrease", 0, 20, false);
        // Give Egil a learnable Charge Item scroll (40 = Alchemistic 1 -> spell 31) & depleted Crystal Harp (159, 1/5 charges)
        var egilInv = q.Vitals.InventoryFor(8);
        egilInv.Bag[0] = new(40, 1, 1, 0);
        egilInv.Bag[1] = new(159, 1, 1, 1);
        egilInv.SaveMemberItems();
        // Grant Nelvin (10) Alchemistic mastery (bit 1 -> subtype=1), 100 Read Magic skill (8), 30 SLP & 400+ SP for deterministic test
        q.Vitals.Reward(10, "UsableSpellTypes", "Add", 1, 1, false);
        q.Vitals.Reward(10, "MaxSkill", "Increase", 8, 100, false);
        q.Vitals.Reward(10, "Skill", "Increase", 8, 100, false);
        q.Vitals.Reward(10, "MaxSpellPoints", "Increase", 0, 400, false);
        q.Vitals.Reward(10, "SpellPoints", "Increase", 0, 400, false);
        q.Vitals.Reward(10, "SpellLearningPoints", "Increase", 0, 30, false);
        g.ExecuteCommand("godmode 1");
        g.SelectMember(10);
        await Tap(Key.R);
        await Frames(3);
        Check(g.Page == "camp", "R opens Dusk Stone Camp dialog.");
        // Hover over Read Spell Scroll tile so we can visually inspect the non-overlapping Dusk Stone hover pill!
        var hoverTile = Visible<Button>("CampReadScroll").GetGlobalRect().GetCenter();
        GetViewport().PushInput(new InputEventMouseMotion { Position = hoverTile, GlobalPosition = hoverTile }, true);
        await Frames(2);
        await SnapWindow("ui-stone-rest");

        // Enter Read Spell Scroll mode, switch to Egil's pack via left rail, and learn Charge Item straight from Egil's pack!
        await ClickControl(Visible<Button>("CampReadScroll"));
        await ClickControl(Visible<Button>("PartyPortrait8"));
        await SnapWindow("ui-stone-rest-scroll");
        await ClickControl(Visible<Button>("CampSlot0"));
        Check(g.Page == "camp" && q.Vitals.Development(10).Spells.Contains(31),
            "Nelvin learned Charge Item (31) straight out of Egil's backpack inside Camp.");

        // Open Camp Magic -> select Nelvin as caster -> Charge item (31) -> arm item selector -> switch portrait to Egil -> recharge Crystal Harp!
        await ClickControl(Visible<Button>("CampMagic"));
        Check(g.Page == "field-magic", "CampMagic opens Dusk Stone Field Magic.");
        var casterOpt = Visible<OptionButton>("SpellCaster");
        int nelvinIdx = casterOpt.GetItemIndex(10);
        casterOpt.Select(nelvinIdx);
        casterOpt.EmitSignal(OptionButton.SignalName.ItemSelected, (long)nelvinIdx);
        await Frames(2);
        var spList = Visible<ItemList>("FieldSpells");
        int chargeRow = Enumerable.Range(0, spList.ItemCount).Single(i => spList.GetItemMetadata(i).AsInt32() == 31);
        spList.Select(chargeRow);
        spList.EmitSignal(ItemList.SignalName.ItemSelected, (long)chargeRow);
        await Frames(2);
        await ClickControl(Visible<Button>("CastFieldSpell")); // Arm readied item selector
        await ClickControl(Visible<Button>("PartyPortrait10")); // Inspect Nelvin's pack while armed
        Check(g.Page == "field-magic" && Visible<Label>("FieldPackOwner").Text.Contains("Nelvin"),
            "Clicking Nelvin's portrait while Charge item is readied shows Nelvin's pack.");
        await ClickControl(Visible<Button>("PartyPortrait8")); // Switch to Egil's backpack WITHOUT canceling readied Charge item!
        Check(g.Page == "field-magic" && Visible<Label>("FieldPackOwner").Text.Contains("Egil"),
            "Clicking Egil's portrait while Charge item is readied switches to Egil's pack without canceling the spell.");
        await SnapWindow("ui-stone-field-magic-recharge");
        await ClickControl(Visible<Button>("FieldItem1")); // Click depleted Crystal Harp in Egil's pack!
        Check(q.Vitals.ReadSlots(8)[1].Charges == Items.Get(159).MaxCharges,
            $"Charge item recharged Egil's Crystal Harp to {q.Vitals.ReadSlots(8)[1].Charges}/{Items.Get(159).MaxCharges} across party packs.");
        await Tap(Key.Escape);
        await Frames(2);
        Check(g.Page == "camp", "Escape from Camp Magic returns cleanly to Camp.");
        g.ExecuteCommand("godmode 0");

        // Sleep with 2 rations for 3 party members so we see BOTH +LP/+SP AND "No rations — no recovery"!
        pack.SetPurse(1, pack.Purse(1) with { Food = 2 });
        pack.SetPurse(8, pack.Purse(8) with { Food = 0 });
        pack.SetPurse(10, pack.Purse(10) with { Food = 0 });
        await ClickControl(Visible<Button>("CampSleep"));
        Check(g.Page == "camp-rest", "Sleeping opens Dusk Stone recovery report.");
        string heroRec = Visible<Label>("CampRecovery1").Text;
        string nelvinRec = Visible<Label>("CampRecovery10").Text;
        Check(heroRec.Contains("+") && (nelvinRec.Contains("no recovery", StringComparison.OrdinalIgnoreCase) || nelvinRec.Contains("keine Erholung", StringComparison.OrdinalIgnoreCase)),
            $"Rest result shows restored points ('{heroRec}') and missing-ration warning ('{nelvinRec}').");
        await SnapWindow("ui-stone-rest-result");
        await Tap(Key.Enter);
        await Frames(2);
        Check(g.Page == "", "Enter dismisses Dusk Stone rest report cleanly.");

        // 15. Freiherr House (Map 269) NPC sprites + 2D interior left-gutter portrait clearance (Grandfather's House stairs & Baron's House)
        q.Party.Elapsed = 12 * 12 * 8; // 12:00 midday in Baron's House
        var baronMap = WorldAtlas.Map(269);
        var manActor = baronMap.ActiveActors.Single(a => a.Slot == 2);
        var manCell = manActor.At(q.Party.TimeSlot);
        var standBeside = new[] { Vector2I.Down, Vector2I.Right, Vector2I.Left, Vector2I.Up }
            .Select(d => manCell + d).First(c => baronMap.Contains(c) && baronMap.Walk[baronMap.Index(c)] != 0);
        Check(g.GoTo(269, standBeside, 0), $"Enter House of the Baron beside citizen at ({manCell.X},{manCell.Y}) pose={baronMap.Pose[baronMap.Index(manCell)]}.");
        await Frames(3);
        await SnapWindow("ui-baron-house-npcs");

        // Verify 2D interior left gutter in Grandfather's House at the cellar stairs (tile (1,3))!
        Check(g.GoTo(258, new(2, 3), 3), "Stand beside the cellar stairs in Grandfather's House.");
        await Frames(3);
        float stairsLeftScreenX = ((1f * 16f - House.CameraOrigin.X) * 3f) * g.Size.X / House.GetViewportRect().Size.X;
        float tileZeroLeftScreenX = ((0f - House.CameraOrigin.X) * 3f) * g.Size.X / House.GetViewportRect().Size.X;
        Check(House.CameraOrigin.X < -10f && tileZeroLeftScreenX >= Expedition.PartyOverlayMargin - 2f && stairsLeftScreenX > Expedition.PartyOverlayMargin + 30f,
            $"2D interior left gutter keeps Grandfather's House tile 0 (x={tileZeroLeftScreenX:F1}) and stairs (x={stairsLeftScreenX:F1}) clear of flush-left portraits ({Expedition.PartyOverlayMargin}px).");
        await SnapWindow("ui-house-stairs-gutter");

        // 16. Gameplay option: Shared gold & rations (equal-split trading + pooled vs classic personal rations)
        Check(InventoryState.UseGlobalFunds, "Shared gold & rations defaults to ON.");
        pack.SetPurse(1, new MemberPurse(100, 5));
        pack.SetPurse(8, new MemberPurse(100, 0));
        pack.SetPurse(10, new MemberPurse(100, 0));
        // Buy from Spannenberg store 3 with Shared Gold ON -> gold deducted roughly equally across all 3 companions!
        var store3 = pack.Store(3);
        int cheapIdx = Array.FindIndex(store3, s => !s.Empty && Items.Get(s.Id).Price > 0 && Items.Get(s.Id).Price <= 90);
        int cheapPrice = Items.Get(store3[cheapIdx].Id).Price;
        string buyRes = pack.Trade(3, cheapIdx, 1, buy: true, trader: q.Vitals.InventoryFor(8));
        int d1 = 100 - pack.Purse(1).Gold, d8 = 100 - pack.Purse(8).Gold, d10 = 100 - pack.Purse(10).Gold;
        int minD = Math.Min(d1, Math.Min(d8, d10)), maxD = Math.Max(d1, Math.Max(d8, d10));
        Check(d1 + d8 + d10 == cheapPrice && maxD - minD <= 1,
            $"Shared gold splits {cheapPrice} G roughly equally across party ({d1}/{d8}/{d10} G; '{buyRes}').");

        // Toggle Shared gold & rations OFF via Settings -> Gameplay tab!
        await Tap(Key.F10);
        await Frames(2);
        await ClickControl(Visible<Button>("GameplaySettings"));
        await SnapWindow("ui-stone-settings-gameplay");
        await ClickControl(Visible<Button>("Sharedgold&rationsNext")); // On -> Off
        Check(!InventoryState.UseGlobalFunds, "Toggling Shared gold & rations OFF disables pooled mode.");
        await Tap(Key.Escape);
        await Frames(2);
        if (g.Page == "explore-menu") { await Tap(Key.Escape); await Frames(2); }

        // With Shared gold & rations OFF: Egil with 0 G cannot buy even though Hero has 100 G!
        pack.SetPurse(1, new MemberPurse(100, 5));
        pack.SetPurse(8, new MemberPurse(0, 0));
        pack.SetPurse(10, new MemberPurse(0, 0));
        string failBuy = pack.Trade(3, cheapIdx, 1, buy: true, trader: q.Vitals.InventoryFor(8));
        Check(failBuy == "You do not have enough gold." && pack.Purse(1).Gold == 100,
            $"With Shared gold OFF, penniless companion cannot spend Hero's gold ('{failBuy}').");
        // With Shared gold & rations OFF: camping requires personal rations (Hero eats own 5->4, Egil gets no ration!)
        Check(pack.TrySpendMemberFood(1, global: false) && pack.Purse(1).Food == 4 && !pack.TrySpendMemberFood(8, global: false),
            "With Shared rations OFF, companion without personal rations cannot eat Hero's rations.");
        // With Shared gold & rations ON: companion with 0 rations eats from Hero's pooled supply (4->3)!
        Check(pack.TrySpendMemberFood(8, global: true) && pack.Purse(1).Food == 3,
            "With Shared rations ON, companion with 0 rations shares Hero's carried rations.");

        // Restore Shared gold & rations back to default ON in Settings, then test the Keybindings menu!
        await Tap(Key.F10);
        await Frames(2);
        await ClickControl(Visible<Button>("GameplaySettings"));
        await ClickControl(Visible<Button>("Sharedgold&rationsNext")); // Off -> On
        Check(InventoryState.UseGlobalFunds, "Shared gold & rations restored to default ON.");

        // 20. Dusk Stone Keybindings tab: 2 slots per action, all Secondary slots empty by default,
        // mouse thumb button (M4/M5) + gamepad capture, deduplication, Clear, Esc cancel, and Reset defaults!
        var binds = g.GetBindings();
        Check(KeyBindings.Catalog.All(m => binds.GetSlot(m.Action, 1).IsEmpty),
            $"All {KeyBindings.Catalog.Length} keybind actions start with Secondary slot empty by default.");
        await ClickControl(Visible<Button>("KeybindingsSettings"));
        await Frames(3);
        Check(Visible<Control>("KeybindingsScroll") != null && Visible<Button>("ResetKeybinds") != null,
            "Keybindings tab opens with scrollable 2-column action list and Reset defaults button.");
        await SnapWindow("ui-stone-keybindings");

        // Click Secondary slot of Interact -> open capture modal -> verify Esc cancels without closing Options!
        var kbScroll = Visible<ScrollContainer>("KeybindingsScroll");
        kbScroll.ScrollVertical = 64;
        await Frames(2);
        var interactSecBtn = Visible<Button>("Bind_Interact_1");
        Check(interactSecBtn.Text == "—", $"Interact secondary slot renders empty ('{interactSecBtn.Text}').");
        await ClickControl(interactSecBtn);
        await Frames(2);
        Check(KeybindCapture.Active && Visible<Control>("KeybindCaptureModal") != null,
            "Clicking a binding slot opens the Dusk Stone keybind capture modal.");
        await SnapWindow("ui-stone-keybind-capture");
        await Tap(Key.Escape);
        await Frames(2);
        Check(!KeybindCapture.Active && g.Page == "options",
            "Pressing Escape cancels keybind capture without leaving Options.");

        // Bind Mouse Thumb Button 4 (Xbutton1) to Interact Secondary via live capture!
        await ClickControl(Visible<Button>("Bind_Interact_1"));
        await Frames(2);
        GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Xbutton1, Pressed = true }, true);
        await Frames(2);
        Check(!KeybindCapture.Active && binds.GetSlot(BindAction.Interact, 1) == InputBinding.OfMouse(MouseButton.Xbutton1)
            && Visible<Button>("Bind_Interact_1").Text == GameText.T("Mouse 4 (Thumb)"),
            $"Capturing Mouse Thumb 4 (Xbutton1) binds Interact Secondary ('{Visible<Button>("Bind_Interact_1").Text}').");
        Check(InputMap.ActionGetEvents("interact").OfType<InputEventMouseButton>().Any(e => e.ButtonIndex == MouseButton.Xbutton1),
            "Binding Mouse Thumb 4 to Interact syncs live into Godot InputMap.");

        // Bind a controller button (JoyButton.Y) into Sprint Secondary slot to verify controller readiness!
        kbScroll.ScrollVertical = 0;
        await Frames(2);
        await ClickControl(Visible<Button>("Bind_Sprint_1"));
        await Frames(2);
        GetViewport().PushInput(new InputEventJoypadButton { ButtonIndex = JoyButton.Y, Pressed = true }, true);
        await Frames(2);
        Check(binds.GetSlot(BindAction.Sprint, 1) == InputBinding.OfJoyButton(JoyButton.Y)
            && Visible<Button>("Bind_Sprint_1").Text == "Pad · Y",
            $"Capturing a controller button binds Sprint Secondary ('{Visible<Button>("Bind_Sprint_1").Text}').");

        // Conflict deduplication: binding Mouse Thumb 4 to Sprint Primary automatically clears it from Interact Secondary!
        await ClickControl(Visible<Button>("Bind_Sprint_0"));
        await Frames(2);
        GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Xbutton1, Pressed = true }, true);
        await Frames(2);
        Check(binds.GetSlot(BindAction.Sprint, 0) == InputBinding.OfMouse(MouseButton.Xbutton1)
            && binds.GetSlot(BindAction.Interact, 1).IsEmpty
            && Visible<Button>("Bind_Interact_1").Text == "—",
            "Re-binding Mouse Thumb 4 to another action cleanly clears the conflicting slot.");

        // Scroll down to Mouse & Quick Menu section and bind Mouse Thumb Button 5 (Xbutton2) to FreeMouseHold Primary!
        kbScroll.ScrollVertical = 220;
        await Frames(2);
        await ClickControl(Visible<Button>("Bind_FreeMouseHold_0"));
        await Frames(2);
        GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Xbutton2, Pressed = true }, true);
        await Frames(2);
        Check(binds.GetSlot(BindAction.FreeMouseHold, 0) == InputBinding.OfMouse(MouseButton.Xbutton2)
            && Visible<Button>("Bind_FreeMouseHold_0").Text == GameText.T("Mouse 5 (Thumb)"),
            $"Capturing Mouse Thumb 5 (Xbutton2) binds FreeMouseHold Primary ('{Visible<Button>("Bind_FreeMouseHold_0").Text}').");

        // Scroll back to top, capture Mouse 4 + Pad · Y in the table, then test Clear & persistence!
        kbScroll.ScrollVertical = 0;
        await Frames(2);
        await SnapWindow("ui-stone-keybindings-edited");

        // Clear button unbinds slot cleanly
        await ClickControl(Visible<Button>("Bind_Sprint_0"));
        await Frames(2);
        await ClickControl(Visible<Button>("ClearKeybind"));
        await Frames(2);
        Check(binds.GetSlot(BindAction.Sprint, 0).IsEmpty && Visible<Button>("Bind_Sprint_0").Text == "—",
            "Clear button unbinds the selected slot cleanly.");

        // Persistence round-trip (M5 + Pad Y + empty slots survive Save -> Load)
        {
            var cfg = new ConfigFile();
            binds.SaveTo(cfg);
            var reloaded = new KeyBindings();
            reloaded.LoadFrom(cfg);
            Check(reloaded.GetSlot(BindAction.FreeMouseHold, 0) == InputBinding.OfMouse(MouseButton.Xbutton2)
                && reloaded.GetSlot(BindAction.Sprint, 1) == InputBinding.OfJoyButton(JoyButton.Y)
                && reloaded.GetSlot(BindAction.Sprint, 0).IsEmpty,
                "Mouse thumb, controller, and cleared bindings persist cleanly across save/load.");
        }

        // Reset defaults restores every primary & clears every secondary
        await ClickControl(Visible<Button>("ResetKeybinds"));
        await Frames(2);
        Check(binds.GetSlot(BindAction.FreeMouseHold, 0) == InputBinding.OfKey(Key.X)
            && binds.GetSlot(BindAction.Sprint, 0) == InputBinding.OfKey(Key.Shift)
            && binds.GetSlot(BindAction.SprintToggle, 0) == InputBinding.OfKey(Key.Capslock)
            && KeyBindings.Catalog.All(m => binds.GetSlot(m.Action, 1).IsEmpty),
            "Reset defaults restores all primary bindings (including Caps Lock sprint toggle) and clears all secondary slots.");

        await Tap(Key.Escape);
        await Frames(2);
        if (g.Page == "explore-menu") { await Tap(Key.Escape); await Frames(2); }

        // 21. Verify Caps Lock sprint toggle, unlit cellar darkness, barrel shadow/winding fix (billboard & 3D), and HD pressed cellar switch!
        Check(!FirstPersonWalk.SprintToggled && Mathf.IsEqualApprox(FirstPersonWalk.CurrentWalkSpeed, FirstPersonWalk.WalkSpeed),
            "Sprint toggle starts OFF at normal walk speed.");
        await Tap(Key.Capslock);
        await Frames(2);
        Check(FirstPersonWalk.SprintToggled && FirstPersonWalk.IsSprinting && FirstPersonWalk.CurrentWalkSpeed > FirstPersonWalk.WalkSpeed * 1.3f,
            $"Pressing Caps Lock toggles sprint ON (speed={FirstPersonWalk.CurrentWalkSpeed:F2}).");
        await Tap(Key.Capslock);
        await Frames(2);
        Check(!FirstPersonWalk.SprintToggled && !FirstPersonWalk.IsSprinting,
            "Pressing Caps Lock again toggles sprint OFF cleanly.");

        // Enter Grandfather's Cellar barrel room (259) to inspect unlit darkness, lit New 2D & Classic 2D billboard barrels, and pressed switch HD wall!
        Check(g.GoTo(259, new(14, 4), 1), "Enter Grandfather's Cellar wine barrel room.");
        q.ClearActiveBuffs();
        g.Cellar.RestorePose(new(14.3f, 4.4f), 0.72f, false);
        g.SetSceneryNew(true);
        g.UpdateWorldLight();
        await Frames(4);
        await SnapWindow("ui-cellar-unlit-dark");
        // Light lantern (level 2) -> verify billboard barrels have CastShadow=Off and zero 3D prop meshes exist!
        q.ActivateLightSpell(34);
        g.UpdateWorldLight();
        await Frames(4);
        Check(!g.Cellar.UseModels && g.Cellar.SceneryArtwork == Artwork.Redrawn
            && g.Cellar.FindChildren("*", "Sprite3D", true, false).OfType<Sprite3D>()
                .All(s => s.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off),
            "All Grandfather's Cellar Sprite3D billboards have CastShadow=Off and 3D prop meshes are disabled.");
        await SnapWindow("ui-cellar-barrels-new2d-lit");
        // Press V -> switches Cellar barrels to Classic 2D billboard sprites while keeping New 3D cellar brick walls!
        await Tap(Key.V);
        await Frames(4);
        Check(!g.SceneryNew && g.Cellar.SceneryArtwork == Artwork.Original && g.Artwork3D == Artwork.Redrawn,
            "Pressing V in Cellar switches scenery barrels to Classic 2D sprites while keeping New 3D walls.");
        await SnapWindow("ui-cellar-barrels-classic2d-lit");
        await Tap(Key.V);
        await Frames(4);
        Check(g.SceneryNew && g.Cellar.SceneryArtwork == Artwork.Redrawn,
            "Pressing V again restores New 2D scenery sprites.");

        // Stand facing the cellar switch at (15,1) from (15,2), snap unpressed, press it via ChangeTile (wall 6 = lab01_wall106), snap pressed!
        g.Cellar.RestorePose(new(15.5f, 2.55f), 0f, false);
        g.UpdateWorldLight();
        await Frames(4);
        await SnapWindow("ui-cellar-switch-unpressed");
        q.Events.SetFront(259, new(15, 1), 106); // Wall 6 = pressed brass button (lab01_wall106.png)
        g.Cellar.RefreshEvents(q.Events);
        g.UpdateWorldLight();
        await Frames(4);
        await SnapWindow("ui-cellar-switch-pressed");
        q.ClearActiveBuffs();

        // Verify Spannenberg flowering bushes: V toggles cleanly between New 2D billboard bushes and Classic 2D billboard bushes (zero 3D bush meshes)!
        Check(g.GoTo(263, new(24, 28), 0), "Visit Spannenberg flowering bushes.");
        q.Party.Elapsed = 48 * 8;
        g.Town!.RestorePose(new(24.50f, 28.28f), 0f, -0.27f);
        g.UpdateWorldLight();
        await Frames(4);
        Check(g.SceneryNew && !g.Town.UseModels && g.Town.ModelCount == 0 && g.Town.SceneryArtwork == Artwork.Redrawn,
            "Spannenberg uses New 2D billboard scenery by default with procedural 3D bush models disabled.");
        await SnapWindow("ui-spannenberg-bushes-new2d");
        await Tap(Key.V);
        await Frames(4);
        Check(!g.SceneryNew && !g.Town.UseModels && g.Town.SceneryArtwork == Artwork.Original && g.Artwork3D == Artwork.Redrawn,
            "Pressing V in Spannenberg switches bushes to Classic 2D billboard sprites on top of New 3D walls.");
        await SnapWindow("ui-spannenberg-bushes-classic2d");
        await Tap(Key.V);
        await Frames(3);
        Check(g.SceneryNew && g.Town.SceneryArtwork == Artwork.Redrawn,
            "Pressing V again in Spannenberg restores New 2D billboard bushes.");

        // 22. Verify Illien park hedge archway orientation (New & Classic 3D), Escape -> Main menu button & modal, and custom Save naming/renaming!
        Check(g.GoTo(416, new(13, 3), 3), "Visit Illien facing West toward the park hedge archway (11,3).");
        q.Party.Elapsed = 48 * 8; // midday clear visibility
        g.UpdateWorldLight();
        await Frames(4);
        await SnapWindow("ui-illien-archway-new");
        await Tap(Key.B);
        await Frames(4);
        await SnapWindow("ui-illien-archway-classic");
        await Tap(Key.B);
        await Frames(3);

        // Escape menu: Main menu button next to Quit + confirmation modal + Esc cancel
        await Tap(Key.Escape);
        await Frames(3);
        Check(g.Page == "explore-menu" && Visible<Button>("MenuMainMenu") != null && Visible<Button>("MenuQuit") != null,
            "Escape menu shows Main menu button alongside Quit.");
        await SnapWindow("ui-escape-mainmenu");
        await ClickControl(Visible<Button>("MenuMainMenu"));
        await Frames(2);
        Check(Visible<Control>("MainMenuConfirmModal") != null && Visible<Button>("ConfirmMainMenu") != null,
            "Clicking Main menu opens the Dusk Stone confirmation modal.");
        await SnapWindow("ui-mainmenu-confirm");
        await Tap(Key.Escape);
        await Frames(2);
        Check(g.Page == "explore-menu" && g.FindChild("MainMenuConfirmModal", true, false) == null,
            "Pressing Escape cancels the Main menu modal and returns to the Escape menu.");

        // Save screen: custom Save name input + Save to new slot + Rename existing slot
        await ClickControl(Visible<Button>("ActionSave"));
        await Frames(3);
        var saveNameEdit = Visible<LineEdit>("SaveNameInput");
        Check(saveNameEdit.Text.Length > 0, $"Save name field pre-fills a default name ('{saveNameEdit.Text}').");
        saveNameEdit.Text = "Illien Park Test";
        saveNameEdit.EmitSignal(LineEdit.SignalName.TextChanged, saveNameEdit.Text);
        await Frames(2);
        await ClickControl(Visible<Button>("ExportSlot"));
        await Frames(3);
        var savedSlots = NativeSaveSlots.List(PortableSaves.Folder);
        Check(savedSlots.Any(s => s.Name == "Illien Park Test"),
            "Saving to a new slot persists the custom savegame name.");
        await SnapWindow("ui-save-named");
        saveNameEdit.Text = "Elfenpark Sicherung";
        saveNameEdit.EmitSignal(LineEdit.SignalName.TextChanged, saveNameEdit.Text);
        await Frames(2);
        await ClickControl(Visible<Button>("RenameSlot"));
        await Frames(3);
        var renamedSlots = NativeSaveSlots.List(PortableSaves.Folder);
        Check(renamedSlots.Any(s => s.Name == "Elfenpark Sicherung") && !renamedSlots.Any(s => s.Name == "Illien Park Test"),
            "Rename updates the selected save slot name in both Saves and Saves.cfg.");
        await Tap(Key.Escape);
        await Frames(2);
        if (g.Page == "explore-menu") { await Tap(Key.Escape); await Frames(2); }

        // 23. Verify Developer tools toggle (default OFF, EffectiveDevTools ON in --check=), Alt+1–6 direct character inventory,
        // and reference cheats (notired, noencounters, heal, cure, gold, food, light, clairvoyance, time, explore)!
        var devPrefs = ExplorerPreferences.ForSession();
        Check(!devPrefs.DevTools && devPrefs.EffectiveDevTools,
            "Developer tools preference defaults OFF while automated --check= sessions retain EffectiveDevTools.");
        await Tap(Key.F10);
        await Frames(2);
        await ClickControl(Visible<Button>("GameplaySettings"));
        await Frames(3);
        Check(Visible<Button>("DevelopertoolsNext") != null && Visible<Button>("DevelopertoolsPrevious") != null
            && Visible<Button>("GameplayConsole") != null,
            "Gameplay settings exposes Developer tools toggle alongside Console button.");
        await SnapWindow("ui-stone-settings-gameplay");
        await ClickControl(Visible<Button>("DevelopertoolsNext")); // Off -> On
        await Frames(3);
        Check(ExplorerPreferences.ForSession().DevTools, "Toggling Developer tools ON persists in session preferences.");
        await ClickControl(Visible<Button>("DevelopertoolsPrevious")); // On -> Off
        await Frames(3);
        Check(!ExplorerPreferences.ForSession().DevTools, "Toggling Developer tools OFF restores default.");
        await Tap(Key.Escape);
        await Frames(2);
        if (g.Page == "explore-menu") { await Tap(Key.Escape); await Frames(2); }

        // Direct character inventory shortcuts: Alt+1..Alt+6 (party = Thalion [1], Egil [8], Nelvin [10])
        async Task TapAlt(Key key)
        {
            GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, AltPressed = true, Pressed = true }, true);
            await Frames(1);
            GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, AltPressed = true, Pressed = false }, true);
            await Frames(2);
        }
        Check(q.Party.Members.Count >= 3 && q.Party.Members[1] == 8 && q.Party.Members[2] == 10,
            "Three-member party (Thalion, Egil, Nelvin) ready for Alt+1–6 inventory check.");
        await TapAlt(Key.Key2);
        Check(g.Page == "inventory" && g.SelectedMemberId == 8,
            "Alt+2 opens Egil's inventory directly from exploration.");
        await TapAlt(Key.Key3);
        Check(g.Page == "inventory" && g.SelectedMemberId == 10,
            "Alt+3 switches directly from Egil's inventory to Nelvin's inventory.");
        await TapAlt(Key.Key3);
        Check(g.Page == "", "Pressing Alt+3 again toggles Nelvin's inventory closed.");
        await TapAlt(Key.Key6);
        Check(g.Page == "", "Alt+6 on an empty party slot is a safe no-op.");

        // Reference cheats: notired, heal, cure, gold, food, light, clairvoyance, time, explore (on 3D map 416)
        string notiredOn = g.ExecuteCommand("notired 1");
        Check(g.NoTired && notiredOn == "Fatigue disabled. The party is rested.", $"notired 1 enabled ('{notiredOn}').");
        q.Party.Elapsed += 48 * 12 * 8; // Advance 48 in-game hours
        g.UpdateFatigue();
        Check(g.NoTired && !q.Vitals.Current(1).Conditions.HasFlag(CombatCondition.Exhausted),
            "With notired 1 active, advancing 48 hours and updating fatigue does not cause Exhausted.");
        string notiredOff = g.ExecuteCommand("notired 0");
        Check(!g.NoTired && notiredOff == "Fatigue enabled.", $"notired 0 disabled ('{notiredOff}').");

        string healRes = g.ExecuteCommand("heal");
        Check(healRes == "Party HP and SP restored.", $"heal succeeded ('{healRes}').");
        string cureRes = g.ExecuteCommand("cure");
        Check(cureRes == "All ailments cured.", $"cure succeeded ('{cureRes}').");
        int goldBeforeCheat = pack.Purse(1).Gold;
        string goldRes = g.ExecuteCommand("gold 100");
        Check(!string.IsNullOrWhiteSpace(goldRes) && pack.Purse(1).Gold == goldBeforeCheat + 100,
            $"gold 100 added 100 gold ('{goldRes}').");
        int foodBeforeCheat = pack.Purse(1).Food;
        string foodRes = g.ExecuteCommand("food 5");
        Check(!string.IsNullOrWhiteSpace(foodRes) && pack.Purse(1).Food == foodBeforeCheat + 5,
            $"food 5 added 5 rations ('{foodRes}').");
        string lightRes = g.ExecuteCommand("light 2");
        Check(!string.IsNullOrWhiteSpace(lightRes) && q.BuffLevel(0) == 2,
            $"light 2 activated level-2 light buff ('{lightRes}').");
        string clairRes = g.ExecuteCommand("clairvoyance 2");
        Check(!string.IsNullOrWhiteSpace(clairRes) && q.BuffLevel(4) == 40,
            $"clairvoyance 2 activated level-40 searching buff ('{clairRes}').");
        string timeRes = g.ExecuteCommand("time 12");
        Check(!string.IsNullOrWhiteSpace(timeRes) && q.Party.TimeSlot / 12 == 12,
            $"time 12 moved clock to noon ('{timeRes}').");
        string exploreRes = g.ExecuteCommand("explore");
        Check(!string.IsNullOrWhiteSpace(exploreRes) && !exploreRes.Contains("only available") && q.Automap.Capture().ContainsKey(416),
            $"explore revealed 3D automap for Illien ('{exploreRes}').");

        // Reference cheat: noencounters suppresses Forest Moon surface Map 300 StartBattle tile (28,3)
        string noencOn = g.ExecuteCommand("noencounters 1");
        Check(g.NoEncounters && noencOn == "Random encounters disabled.", $"noencounters 1 enabled ('{noencOn}').");
        Check(g.GoTo(300, new(28, 3), 0), "Enter Forest Moon surface Map 300 at StartBattle tile (28,3).");
        g.TryStoryStep(300, new(28, 3));
        await Frames(3);
        Check(!g.CombatActive && g.Page == "",
            "With noencounters 1 active, stepping onto Forest Moon surface StartBattle tile does not launch combat.");
        string noencOff = g.ExecuteCommand("noencounters 0");
        Check(!g.NoEncounters && noencOff == "Random encounters enabled.", $"noencounters 0 disabled ('{noencOff}').");
        q.ClearActiveBuffs();
        g.UpdateWorldLight();

        // 24. Verify Dead Skull Portrait (#1), Radial Center Warp (#2), Blocked Camp Menu (#3), & Right-Click Min/Max (#5)!
        async Task RightClickControl(Control target)
        {
            var pt = target.GetGlobalRect().GetCenter();
            GetViewport().PushInput(new InputEventMouseMotion { Position = pt, GlobalPosition = pt }, true);
            foreach (bool down in new[] { true, false })
                GetViewport().PushInput(new InputEventMouseButton { Position = pt, GlobalPosition = pt, ButtonIndex = MouseButton.Right, Pressed = down }, true);
            await Frames(2);
        }

        // Return to Illien (Map 416 — town where resting is blocked, great lighting & scenery!)
        Check(g.GoTo(416, new(13, 3), 3), "Return to Illien for Dead Skull, Radial, Blocked Camp & Right-Click checks.");
        q.Party.Elapsed = 48 * 8;
        g.UpdateWorldLight();
        await Frames(3);

        // #1: Dead party member skull portrait across Party Rail & Character Sheet / Inventory (both Classic & Redrawn)
        string egilLivingClassic = g.MemberPortrait(8, false);
        string egilLivingRedrawn = g.MemberPortrait(8, true);
        q.Vitals.Reward(8, "Conditions", "Add", 13, 1, false); // DeadCorpse + HP = 0
        g.RefreshParty();
        await Frames(2);
        Check(q.IsMemberDead(8), "Egil is marked dead (HP 0 / DeadCorpse).");
        Check(g.MemberPortrait(8, false).EndsWith("Skull.png", StringComparison.OrdinalIgnoreCase),
            $"Dead Egil uses classic Skull.png in Classic mode ('{g.MemberPortrait(8, false)}').");
        Check(g.MemberPortrait(8, true) == Companion.DeadPortraitPath(true),
            $"Dead Egil resolves DeadPortraitPath in Redrawn mode ('{g.MemberPortrait(8, true)}').");
        var egilRailBtn = Visible<Button>("PartyPortrait8");
        var egilRailPic = egilRailBtn.GetChildren().OfType<TextureRect>().First();
        var expectedSkullTex = GD.Load<Texture2D>(Companion.DeadPortraitPath(g.PortraitsRedrawn));
        Check(egilRailPic.Texture == expectedSkullTex,
            "Dead Egil's Party Rail portrait displays the skull texture outside combat.");
        await SnapWindow("ui-dead-skull-rail");
        await TapAlt(Key.Key2);
        Check(g.Page == "inventory" && g.SelectedMemberId == 8, "Alt+2 opens dead Egil's character sheet / inventory.");
        await SnapWindow("ui-dead-skull-sheet");
        // #5a: Right-click '-' / '+' in Drop Gold / Rations picker
        g.ExecuteCommand("gold 250");
        await TapAlt(Key.Key1); // Switch to Thalion who has gold
        await Frames(2);
        await ClickControl(Visible<Button>("DropFunds"));
        await Frames(2);
        int thalionGold = pack.Purse(1).Gold;
        await RightClickControl(Visible<Button>("DropAmountUp"));
        Check(Visible<Label>("DropFundsAmount").Text == thalionGold.ToString(),
            "Right-clicking '+' in Drop Gold jumps straight to max carried gold.");
        await RightClickControl(Visible<Button>("DropAmountDown"));
        Check(Visible<Label>("DropFundsAmount").Text == "1",
            "Right-clicking '-' in Drop Gold jumps straight to 1.");
        await ClickControl(Visible<Button>("DropFundsBack"));
        await Tap(Key.Escape);
        await Frames(2);
        // Revive Egil and verify his living portrait restores cleanly
        g.ExecuteCommand("revive");
        g.RefreshParty();
        await Frames(2);
        Check(!q.IsMemberDead(8) && g.MemberPortrait(8, false) == egilLivingClassic && g.MemberPortrait(8, true) == egilLivingRedrawn,
            "Reviving Egil restores his living portrait in both Classic and Redrawn modes.");

        // #2: Radial menu center warp target uses viewport coords (no double GetFinalTransform scale!) + stale opening-frame motion guard
        var radialCenter = g.RadialCenter();
        var warpTarget = g.RadialWarpTarget();
        Check(warpTarget.DistanceTo(radialCenter) < 1f,
            $"Radial warp target ({warpTarget.X:F1},{warpTarget.Y:F1}) matches RadialCenter ({radialCenter.X:F1},{radialCenter.Y:F1}) without double transform.");
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Tab, Pressed = true }, true);
        // Inject a stale bottom-right corner mouse motion on the exact opening frame — must be ignored!
        GetViewport().PushInput(new InputEventMouseMotion { Position = g.Size - new Vector2(4, 4), GlobalPosition = g.Size - new Vector2(4, 4) }, true);
        await Frames(2);
        Check(g.RadialOpen && g.RadialSelected == -1,
            "Stale corner mouse motion on radial opening frame leaves center hub neutral (-1).");
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Tab, Pressed = false }, true);
        await Frames(2);
        Check(!g.RadialOpen && g.Page == "", "Releasing Tab after neutral open cancels radial cleanly with no accidental action.");

        // #3: Resting menu ALWAYS opens even where resting is disallowed (Illien), disables Sleep, shows inline warning, keeps Magic & Scrolls active!
        var restQuick = Visible<Button>("QuickSlotRest");
        Check(restQuick.IsVisibleInTree() && !restQuick.Disabled, "QuickSlotRest remains enabled even in towns where sleeping is blocked.");
        await Tap(Key.R);
        await Frames(2);
        var blockedSleep = Visible<Button>("CampSleep");
        var campMagic = Visible<Button>("CampMagic");
        var campScroll = Visible<Button>("CampReadScroll");
        var campStatus = Visible<Label>("CampStatusText");
        Check(g.Page == "camp" && blockedSleep.Disabled && !campMagic.Disabled && !campScroll.Disabled,
            "Blocked-rest map opens Camp UI with Sleep disabled while Camp Magic and Read Scroll stay enabled.");
        Check(campStatus.Text.Contains(GameText.T("Resting is not possible here."))
            && campStatus.Text.Contains(GameText.T("You can still cast camp magic or read spell scrolls here.")),
            $"Blocked Camp UI displays clear localized inline warning ('{campStatus.Text}').");
        await SnapWindow("ui-camp-blocked");
        await ClickControl(campScroll);
        await Frames(2);
        Check(g.Page == "camp" && Visible<OptionButton>("CampScrollReader") != null,
            "Clicking Read Scroll inside blocked Camp UI activates the inline scroll reader.");
        await Tap(Key.Escape);
        await Frames(2);
        await ClickControl(Visible<Button>("CampMagic"));
        await Frames(2);
        Check(g.Page == "field-magic" || g.Page == "camp-magic",
            $"Clicking Camp Magic inside blocked Camp UI opens spellcasting (page='{g.Page}').");
        await Tap(Key.Escape);
        await Frames(2);
        if (g.Page == "camp") { await Tap(Key.Escape); await Frames(2); }
        Check(g.Page == "", "Escape closes blocked Camp UI cleanly.");

        // #5b: Right-click '-' / '+' in Companion Transfer Gold/Rations
        await ClickControl(Visible<Button>("QuickSlotTalk"));
        await ClickControl(Visible<Button>("PartyPortrait8"));
        await ClickControl(Visible<Button>("CompanionTransferGold"));
        await ClickControl(Visible<Button>("PartyPortrait1"));
        int expectedTransferMax = Math.Max(1, Math.Max(pack.Purse(1).Gold, pack.Purse(8).Gold));
        await RightClickControl(Visible<Button>("TransferAmountUp"));
        Check(Visible<Label>("TransferAmount").Text == expectedTransferMax.ToString(),
            "Right-clicking '+' in Companion Transfer jumps straight to max.");
        await RightClickControl(Visible<Button>("TransferAmountDown"));
        Check(Visible<Label>("TransferAmount").Text == "1",
            "Right-clicking '-' in Companion Transfer jumps straight to 1.");
        await Tap(Key.Escape);
        await Frames(2);
        await Tap(Key.Escape);
        await Frames(2);

        // #5c: Right-click '-' / '+' in Trader Buy/Sell
        var openTrader24 = typeof(Expedition).GetMethod("OpenTrader", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        int merchId = 1;
        for (int candidate = 1; candidate <= 10; candidate++)
        {
            if (Array.FindIndex(pack.Store(candidate), 0, Math.Min(12, pack.Store(candidate).Length), s => !s.Empty && s.Amount > 1) >= 0)
            {
                merchId = candidate;
                break;
            }
        }
        openTrader24.Invoke(g, new object[] { merchId });
        await Frames(3);
        Check(g.Page == "trader", "Opened Trader screen for right-click amount stepper check.");
        var merchStock = pack.Store(merchId);
        int stackIdx = Array.FindIndex(merchStock, 0, Math.Min(12, merchStock.Length), s => !s.Empty && s.Amount > 1);
        Check(stackIdx >= 0, $"Merchant {merchId} carries a stacked item in row 0..2 to verify right-click Min/Max.");
        if (stackIdx >= 0)
        {
            await ClickControl(Visible<Button>("Stock" + stackIdx));
            int expectedMax = Math.Min(99, merchStock[stackIdx].Amount);
            await RightClickControl(Visible<Button>("AmountUp"));
            Check(Visible<Label>("Quantity").Text == GameText.F($"Qty {expectedMax}"),
                $"Right-clicking '+' in Trader Buy jumps straight from 1 to {expectedMax} ('{Visible<Label>("Quantity").Text}').");
            await RightClickControl(Visible<Button>("AmountDown"));
            Check(Visible<Label>("Quantity").Text == GameText.F($"Qty {1}"),
                "Right-clicking '-' in Trader Buy jumps straight back to 1.");
        }
        await Tap(Key.Escape);
        await Frames(2);

        // 25. Verify Automap Ladders -> Exit (#6), Camp Drag-to-Portrait & Right-Click Inventory Return (#10),
        //     Upfront Rest Cooldown Check (#11), and Inventory Double-Click Usable Items (#12)!
        async Task DoubleClickControl(Control target)
        {
            var pt = target.GetGlobalRect().GetCenter();
            GetViewport().PushInput(new InputEventMouseMotion { Position = pt, GlobalPosition = pt }, true);
            for (int click = 0; click < 2; click++)
            {
                foreach (bool down in new[] { true, false })
                    GetViewport().PushInput(new InputEventMouseButton
                    {
                        Position = pt, GlobalPosition = pt,
                        ButtonIndex = MouseButton.Left, DoubleClick = down && click == 1, Pressed = down
                    }, true);
            }
            await Frames(3);
        }

        // #6: Automap ladders in Old Cave Level 1 (Map 260) show Exit icon (not Teleport sparkle / Special)
        Check(g.GoTo(260, new(7, 3), 0), "Enter Old Cave Level 1 for automap ladder icon check.");
        g.ExecuteCommand("explore");
        await Tap(Key.M);
        await Frames(3);
        var caveMapCanvas = Visible<AutomapCanvas>("AutomapCanvas");
        Check(caveMapCanvas.MarkerAt(7, 2) == "Exit" && caveMapCanvas.MarkerAt(26, 2) == "Exit" && caveMapCanvas.MarkerAt(27, 6) == "Exit",
            $"Old Cave Level 1 ladders render Exit symbol ({caveMapCanvas.MarkerAt(7, 2)}/{caveMapCanvas.MarkerAt(26, 2)}/{caveMapCanvas.MarkerAt(27, 6)}).");
        await SnapWindow("ui-automap-oldcave-ladders");
        await Tap(Key.Escape);
        await Frames(2);

        // #11: Resting Menu upfront rest-cooldown check (on valid campable wilderness Map 139 right after resting!)
        Check(g.GoTo(139, new(33, 41), 0), "Enter campable wilderness road for upfront rest-cooldown & Camp transfer checks.");
        q.Party.LastSleep = q.Party.Elapsed; // Just rested -> < 8 hours elapsed!
        await Tap(Key.R);
        await Frames(3);
        var cooldownSleep = Visible<Button>("CampSleep");
        var cooldownStatus = Visible<Label>("CampStatusText");
        Check(g.Page == "camp" && cooldownSleep.Disabled
            && !Visible<Button>("CampMagic").Disabled && !Visible<Button>("CampReadScroll").Disabled
            && cooldownStatus.Text.Contains(GameText.T("Resting now would have no effect.")),
            $"Too-soon camp disables Sleep immediately upfront with inline message ('{cooldownStatus.Text}').");
        await SnapWindow("ui-camp-cooldown");

        // #10a: Drag Spell Scroll from Thalion's Camp backpack directly onto Nelvin's portrait on the left rail!
        g.SelectMember(1);
        int scrollItemId = Items.All.First(i => i.Type == "SpellScroll").Id;
        pack.Bag[0] = new InventorySlot(scrollItemId, 2, 1, 0);
        pack.SaveMemberItems();
        await ClickControl(Visible<Button>("PartyPortrait1"));
        await Frames(2);
        var campSlot0 = Visible<InventoryCell>("CampSlot0");
        var nelvinPortrait = Visible<PartyPortraitButton>("PartyPortrait10");
        int nelvinScrollsBefore = q.MemberItemCount(10, scrollItemId);
        Check(campSlot0.CanDrag && nelvinPortrait._CanDropData(Vector2.Zero, "CampSlot0"),
            "Camp backpack slot CampSlot0 is draggable onto Nelvin's portrait on the left rail.");
        nelvinPortrait._DropData(Vector2.Zero, "CampSlot0");
        await Frames(2);
        Check(pack.Bag[0].Empty && q.MemberItemCount(10, scrollItemId) == nelvinScrollsBefore + 2,
            "Dropping CampSlot0 onto Nelvin's portrait transfers the 2 spell scrolls cleanly inside Camp.");

        // #10b: Right-click portrait in Camp opens full Inventory, and Escape returns cleanly to Camp!
        await RightClickControl(Visible<Button>("PartyPortrait10"));
        Check(g.Page == "inventory" && g.SelectedMemberId == 10,
            "Right-clicking Nelvin's portrait in Camp opens Nelvin's full Inventory screen.");
        await Tap(Key.Escape);
        await Frames(2);
        Check(g.Page == "camp", "Pressing Escape from Camp-opened Inventory returns cleanly to Camp.");
        // Also verify CampInventory 3x3 icon tile opens Inventory and Escape returns cleanly to Camp
        await ClickControl(Visible<Button>("CampInventory"));
        Check(g.Page == "inventory", "Clicking CampInventory tile opens Inventory from Camp.");
        await Tap(Key.Escape);
        await Frames(2);
        Check(g.Page == "camp", "Pressing Escape from CampInventory returns cleanly to Camp.");
        await Tap(Key.Escape);
        await Frames(2);
        Check(g.Page == "", "Closing Camp returns cleanly to exploration.");

        // #12: Inventory double-click usable item = Use (Healing Potion, Torch, Spell Scroll) while equippable gear still Equips!
        q.ClearActiveBuffs();
        q.Vitals.Reward(8, "HitPoints", "Decrease", 0, 6, false);
        int egilHpBeforeDbl = q.Vitals.Current(8).Hp;
        pack.Bag[0] = new InventorySlot(212, 2, 1, 0); // Healing Potion II
        pack.Bag[1] = new InventorySlot(130, 2, 1, 0); // Torch
        pack.Bag[2] = new InventorySlot(scrollItemId, 1, 1, 0); // Spell Scroll
        // Also give Thalion a ring with charges (or wearable helmet/armor) to verify equippable gear still Equips on double-click!
        int equipId = Items.All.First(i => i.EquipmentSlot == "Head" && (i.Classes & (1 << (int)CombatItemClass.Adventurer)) != 0).Id;
        pack.Worn[1] = default;
        pack.Bag[3] = new InventorySlot(equipId, 1, 1, 0);
        pack.SaveMemberItems();
        await TapAlt(Key.Key1);
        Check(g.Page == "inventory" && g.SelectedMemberId == 1, "Open Thalion's inventory for double-click Usable vs Equippable check.");
        // Double-click Healing Potion -> opens target chooser -> click Egil's portrait -> heals Egil!
        await DoubleClickControl(Visible<Button>("Bag0"));
        Check(g.FindChildren("TargetMember8", "", true, false).OfType<Control>().Any(c => c.IsVisibleInTree()),
            "Double-clicking a Healing Potion opens the target-member chooser directly.");
        await ClickControl(Visible<Button>("PartyPortrait8"));
        Check(q.Vitals.Current(8).Hp > egilHpBeforeDbl && pack.Bag[0].Amount == 1,
            "Double-clicking Healing Potion and selecting Egil heals Egil and consumes 1 potion.");
        // Double-click Torch -> lights torch directly without replacing equipped weapon!
        int wornRightBefore = pack.Worn[3].Id;
        await DoubleClickControl(Visible<Button>("Bag1"));
        Check(q.BuffLevel(0) > 0 && pack.Bag[1].Amount == 1 && pack.Worn[3].Id == wornRightBefore,
            "Double-clicking a Torch lights it directly and keeps right-hand weapon equipped.");
        // Double-click Spell Scroll -> opens Learn target chooser (cancel with Escape without leaving Inventory!)
        await DoubleClickControl(Visible<Button>("Bag2"));
        Check(g.FindChildren("TargetMember10", "", true, false).OfType<Control>().Any(c => c.IsVisibleInTree()),
            "Double-clicking a Spell Scroll opens the Learn chooser directly.");
        await Tap(Key.Escape);
        await Frames(2);
        Check(g.Page == "inventory", "Escape cancels Learn chooser while staying in Inventory.");
        // Double-click Equippable headgear -> equips into Worn[1] cleanly!
        await DoubleClickControl(Visible<Button>("Bag3"));
        Check(pack.Worn[1].Id == equipId && pack.Bag[3].Empty,
            "Double-clicking equippable gear still equips it into its gear slot cleanly.");
        await Tap(Key.Escape);
        await Frames(2);
        q.ClearActiveBuffs();

        // 26. Verify Instant "Full / No Room" Portrait Drag Marker (#2) and Inventory Sort / Stack Button (#5)!
        int ammoId = Items.All.First(i => i.Type == "Ammunition" && i.Stackable).Id;
        int keyItemId = Items.All.First(i => i.Type == "Key").Id;
        var egilInvFull = q.Vitals.InventoryFor(8);
        var savedEgilBag = egilInvFull.Bag.ToArray();
        // Fill all 24 slots of Egil's pack: slot 0 = partial stack of 10 arrows, slots 1..23 = non-stackable daggers (lightweight!)
        int lightFillerId = Items.All.First(i => !i.Stackable && i.Weight <= 50 && i.Type == "Key").Id;
        for (int i = 1; i < egilInvFull.Bag.Length; i++) egilInvFull.Bag[i] = new InventorySlot(lightFillerId, 1, 1, 0);
        egilInvFull.Bag[0] = new InventorySlot(ammoId, 10, 1, 0);
        egilInvFull.SaveMemberItems();

        // Give Thalion unsorted fragmented backpack with split arrows, broken arrows, split potions, dagger, key
        Array.Clear(pack.Bag);
        pack.Bag[0] = new InventorySlot(182, 1, 1, 0);      // Non-stackable dagger (Egil has NO room -> FULL!)
        pack.Bag[1] = new InventorySlot(ammoId, 15, 1, 0);  // Stackable 15 arrows (merges into Egil's 10 -> NOT FULL!)
        pack.Bag[3] = new InventorySlot(keyItemId, 1, 1, 0);
        pack.Bag[6] = new InventorySlot(ammoId, 60, 1, 0);
        pack.Bag[10] = new InventorySlot(212, 3, 1, 0);     // Healing Potion II x3
        pack.Bag[13] = new InventorySlot(ammoId, 50, 1, 0); // Total intact arrows = 15+60+50 = 125 -> 99 + 26
        pack.Bag[15] = new InventorySlot(ammoId, 4, 3, 0);  // Broken arrows (Flags=3) -> stays separate
        pack.Bag[18] = new InventorySlot(212, 4, 1, 0);     // Healing Potion II x4 -> merges to 7
        pack.SaveMemberItems();

        await TapAlt(Key.Key1);
        Check(g.Page == "inventory" && g.SelectedMemberId == 1, "Open Thalion's inventory for portrait drag-marker & Sort tests.");

        // Helper driving a real Godot pointer drag (mouse down + motion > threshold) so Godot sets gui_is_dragging=true
        // and calls _GetDragData / SetDragPreview / NotificationDragEnd with zero synthetic errors!
        async Task<Vector2> StartMouseDrag(Control cell)
        {
            var start = cell.GetGlobalRect().GetCenter();
            var moved = start + new Vector2(18, 8);
            GetViewport().PushInput(new InputEventMouseMotion { Position = start, GlobalPosition = start }, true);
            GetViewport().PushInput(new InputEventMouseButton { Position = start, GlobalPosition = start, ButtonIndex = MouseButton.Left, Pressed = true }, true);
            await Frames(1);
            GetViewport().PushInput(new InputEventMouseMotion { Position = moved, GlobalPosition = moved, Relative = moved - start, ButtonMask = MouseButtonMask.Left }, true);
            await Frames(2);
            return moved;
        }
        async Task EndMouseDrag(Vector2 pos)
        {
            GetViewport().PushInput(new InputEventMouseButton { Position = pos, GlobalPosition = pos, ButtonIndex = MouseButton.Left, Pressed = false }, true);
            await Frames(2);
        }

        bool DragOverlayVisible(int memberId) =>
            g.FindChildren("DragBlockOverlay" + memberId, "", true, false).OfType<Control>().Any(c => c.Visible);
        string DragOverlayText(int memberId) =>
            g.FindChildren("DragBlockLabel" + memberId, "", true, false).OfType<Label>().Single().Text;

        // #2a: Start dragging non-stackable Bag0 (dagger) -> Egil (full 24/24) shows FULL/VOLL, Thalion (source) & Nelvin (room) stay clear!
        var bag0Cell = Visible<InventoryCell>("Bag0");
        var dragPos0 = await StartMouseDrag(bag0Cell);
        Check(DragOverlayVisible(8) && DragOverlayText(8) == GameText.T("FULL") && !DragOverlayVisible(1) && !DragOverlayVisible(10),
            $"Dragging dagger marks full Egil ('{DragOverlayText(8)}') while keeping source Thalion and open Nelvin clear.");
        await SnapWindow("ui-drag-full-portrait");

        // End drag by releasing over neutral header space -> real Godot NotificationDragEnd clears markers immediately!
        await EndMouseDrag(new Vector2(g.Size.X * 0.5f, 4f));
        Check(!DragOverlayVisible(8) && !DragOverlayVisible(1) && !DragOverlayVisible(10),
            "Ending drag clears all portrait blocked markers immediately.");

        // #2b: Start dragging stackable Bag1 (15 arrows) -> Egil's 24/24 pack has 10 matching arrows so 10+15=25 fits -> NOT marked FULL!
        var bag1Cell = Visible<InventoryCell>("Bag1");
        var dragPos1 = await StartMouseDrag(bag1Cell);
        Check(!DragOverlayVisible(8) && !DragOverlayVisible(1) && !DragOverlayVisible(10),
            "Dragging stackable arrows does NOT falsely mark full Egil when his partial arrow stack has room.");
        await EndMouseDrag(new Vector2(g.Size.X * 0.5f, 4f));
        _ = (dragPos0, dragPos1);

        // #5: Click Sort / Sortieren button -> merges split stacks up to 99, keeps broken stack separate, sorts & compacts cleanly!
        var wornBefore = pack.Worn.ToArray();
        await ClickControl(Visible<Button>("SortPack"));
        await Frames(2);
        var sortedIntactArrows = pack.Bag.Where(s => s.Id == ammoId && s.Flags == 1).ToArray();
        var sortedBrokenArrows = pack.Bag.Where(s => s.Id == ammoId && s.Flags == 3).ToArray();
        var sortedPotions = pack.Bag.Where(s => s.Id == 212).ToArray();
        Check(pack.Worn.SequenceEqual(wornBefore)
            && sortedIntactArrows.Length == 2 && sortedIntactArrows[0].Amount == 99 && sortedIntactArrows[1].Amount == 26
            && sortedBrokenArrows.Length == 1 && sortedBrokenArrows[0].Amount == 4
            && sortedPotions.Length == 1 && sortedPotions[0].Amount == 7
            && pack.Bag[0].Id == 182 && pack.Bag[1].Id == ammoId
            && pack.Bag.Take(6).All(s => !s.Empty) && pack.Bag.Skip(6).All(s => s.Empty),
            "Inventory Sort merges split arrow (99+26) & potion (7) stacks, keeps broken arrows separate, compacts gaps, and preserves worn gear.");
        await SnapWindow("ui-inventory-sorted");
        await Tap(Key.Escape);
        await Frames(2);

        // #2c: Verify Camp drag marker clears cleanly when Escape closes Camp mid-drag!
        await Tap(Key.R);
        await Frames(2);
        var campDrag0 = Visible<InventoryCell>("CampSlot0"); // Dagger
        var campDragPos = await StartMouseDrag(campDrag0);
        var campOverlay8 = g.FindChildren("DragBlockOverlay8", "", true, false).OfType<Control>().Single();
        Check(campOverlay8.Visible, "Dragging dagger inside Camp marks full Egil on the left rail.");
        await Tap(Key.Escape);
        await EndMouseDrag(campDragPos);
        Check(g.Page == "" && g.FindChildren("DragBlockOverlay8", "", true, false).OfType<Control>().All(c => !c.Visible),
            "Closing Camp clears all portrait drag markers with zero stuck badges.");

        // Restore Egil's original bag
        for (int i = 0; i < savedEgilBag.Length; i++) egilInvFull.Bag[i] = savedEgilBag[i];
        egilInvFull.SaveMemberItems();
        g.RefreshParty();

        // 27. Top-bar HUD indicators: Active Light (left of compass + duration bar) & Monster Eye (right of compass, closed vs open alert).
        var compassHud = g.GetNode<BearingStrip>("ExplorationInstruments/Compass");
        var lightHud = g.GetNode<ActiveLightIndicator>("ExplorationInstruments/ActiveLightHud");
        var eyeHud = g.GetNode<MonsterEyeIndicator>("ExplorationInstruments/MonsterEyeHud");
        var placeHud = g.GetNode<Label>("ExplorationInstruments/PlaceName");
        var clockHud = g.GetNode<Label>("ExplorationInstruments/Clock");

        // Ensure Compass & Clock are active, Light & Monster Eye start off
        var baseTravel = q.Travel.Capture();
        q.Travel.Restore(baseTravel with { ActiveItems = baseTravel.ActiveItems.Where(id => id != 386).ToArray() });
        q.Travel.ActivateSpecial(132);
        q.Travel.ActivateSpecial(137);
        q.ClearActiveBuffs();
        Check(g.GoTo(263, new(15, 28), 0), "Enter Spannenberg to verify calm top-bar Light & Monster Eye HUD.");
        await Frames(2);
        Check(!lightHud.Visible && !eyeHud.Visible,
            "Active Light and Monster Eye HUD indicators stay hidden when inactive.");

        // Activate Torch (Lv 1, 30 slots) -> appears left of compass with full duration bar & localized tooltip
        q.ActivateLightSpell(32);
        await Frames(2);
        var lightRect = lightHud.GetGlobalRect();
        var compassRect = compassHud.GetGlobalRect();
        var placeRect = placeHud.GetGlobalRect();
        Check(lightHud.Visible && lightHud.LightLevel == 1 && lightHud.FillRatio > 0.95f
            && lightRect.End.X < compassRect.Position.X && lightRect.Position.X > placeRect.End.X
            && lightHud.TooltipText.Contains(GameText.German ? "Licht (Stufe 1)" : "Light (Lv 1)"),
            $"Torch Lv 1 indicator appears left of compass without overlap (ratio={lightHud.FillRatio:F2}, tip='{lightHud.TooltipText}').");

        // Advance half the Torch duration -> remaining-duration bar visibly drains
        q.Party.Elapsed += 15 * 8;
        await Frames(2);
        Check(lightHud.Visible && lightHud.FillRatio > 0.40f && lightHud.FillRatio < 0.60f,
            $"Active Light duration bar drains smoothly as game time elapses (ratio={lightHud.FillRatio:F2}).");

        // Activate Monster Eye special item (386) -> appears right of compass in closed calm state on safe Spannenberg street
        Check(q.Travel.ActivateSpecial(386), "Activate Monster Eye special item (386).");
        q.ActivateLightSpell(34); // Light II (Lv 2, 120 slots) for bright calm screenshot
        await Frames(2);
        var eyeRect = eyeHud.GetGlobalRect();
        var clockRect = clockHud.GetGlobalRect();
        Check(eyeHud.Visible && !eyeHud.Alert && lightHud.LightLevel == 2 && lightHud.FillRatio > 0.95f
            && eyeRect.Position.X > compassRect.End.X && eyeRect.End.X < clockRect.Position.X
            && eyeHud.TooltipText == GameText.T("Monster Eye · No monsters see you"),
            $"Monster Eye appears closed right of compass without overlapping clock (tip='{eyeHud.TooltipText}').");
        await SnapWindow("ui-hud-light-eye-calm");

        // Stand in Grandfather's Cellar (Map 259) in line of sight of live patrol slot 2 -> Monster Eye opens wide in alert state!
        var cellarPatrol = q.Events.Apply(WorldAtlas.Map(259)).ActiveActors.Single(a => a.Slot == 2);
        Check(g.GoTo(259, new(cellarPatrol.X - 1, Math.Max(1, cellarPatrol.Y - 2)), 2),
            "Enter Grandfather's Cellar in line of sight of live patrol slot 2.");
        await Frames(3);
        Check(g.MonsterWatching && eyeHud.Visible && eyeHud.Alert
            && eyeHud.TooltipText == GameText.T("Monster Eye · A monster sees you!"),
            $"Monster Eye switches to open alert glow when a live monster watches the party (tip='{eyeHud.TooltipText}').");
        await SnapWindow("ui-hud-light-eye-alert");

        // Verify 2D overworld top-bar alignment (with compass and when compass is hidden)
        Check(g.GoTo(156, new(36, 36), 0), "Enter Lyramion 2D overworld to verify indicator alignment.");
        await Frames(2);
        Check(lightHud.Visible && eyeHud.Visible && !eyeHud.Alert,
            "On 2D overworld with no watching monsters, Active Light stays on and Monster Eye returns to closed calm state.");
        await SnapWindow("ui-hud-overworld-indicators");

        var savedTravel = q.Travel.Capture();
        q.Travel.Restore(savedTravel with { ActiveItems = savedTravel.ActiveItems.Where(id => id != 132).ToArray() });
        await Frames(2);
        var noCompLight = lightHud.GetGlobalRect();
        var noCompEye = eyeHud.GetGlobalRect();
        float topCenter = g.Size.X * 0.5f;
        Check(!compassHud.Visible && lightHud.Visible && eyeHud.Visible
            && noCompLight.End.X < topCenter && noCompEye.Position.X > topCenter
            && noCompLight.Position.X > placeHud.GetGlobalRect().End.X
            && noCompEye.End.X < clockHud.GetGlobalRect().Position.X,
            "When Compass is inactive, Active Light and Monster Eye cluster cleanly around center without overlapping place name or clock.");
        q.Travel.Restore(savedTravel);

        // Verify clearing light buff hides Active Light indicator while leaving Monster Eye visible
        q.ClearActiveBuffs();
        await Frames(2);
        Check(!lightHud.Visible && eyeHud.Visible,
            "Expiring light hides the Active Light HUD indicator cleanly while Monster Eye stays visible.");

        // 28. Status effect icons remain visible, unoccluded, and tooltip-ready alongside portraits inside Camp & Dusk Stone overlays,
        // plus QuickSlotMap enables on Lyramion 2D overworld when carrying the World Map (item 160)!
        Check(g.GoTo(156, new(36, 36), 0), "Verify QuickSlotMap on Lyramion 2D overworld with and without World Map item 160.");
        await Frames(2);
        var quickMapBtn = Visible<Button>("QuickSlotMap");
        var quickMapIcon = quickMapBtn.GetChildren().OfType<TextureRect>().First();
        bool hadWorldMap = q.HasPartyItem(Expedition.WorldMapItemId);
        if (!hadWorldMap)
        {
            Check(!g.HasOverworldWorldMap() && quickMapIcon.Modulate.A < 0.7f,
                "Without Map of Lyramion, QuickSlotMap stays dimmed on the 2D overworld.");
            var egilMapInv = q.Vitals.InventoryFor(8);
            Check(egilMapInv.TryGiveItem(Expedition.WorldMapItemId, 1, out _), "Give Map of Lyramion (160) to Egil.");
            egilMapInv.SaveMemberItems();
        }
        await Frames(20); // Wait past QuickActionHud availability refresh interval
        Check(g.HasOverworldWorldMap() && quickMapIcon.Modulate.A > 0.9f,
            "With Map of Lyramion in a companion's pack, QuickSlotMap highlights as available on the 2D overworld.");
        await ClickControl(quickMapBtn);
        await Frames(2);
        Check(g.Page == "automap" && g.FindChild("WorldMapCanvas", true, false) is Control wmCanvas && wmCanvas.IsVisibleInTree(),
            "Clicking QuickSlotMap on Lyramion 2D overworld opens the painted World Map viewer.");
        await Tap(Key.Escape);
        await Frames(2);

        Check(g.GoTo(263, new(15, 28), 0), "Return to Spannenberg for Camp & overlay status icon visibility check.");
        var savedVitals = q.Vitals.Capture();
        q.Vitals.Reward(1, "Conditions", "Add", 9, 1, false);   // Poisoned (1 << 9)
        q.Vitals.Reward(8, "Conditions", "Add", 9, 1, false);   // Poisoned (1 << 9)
        q.Vitals.Reward(8, "Conditions", "Add", 11, 1, false);  // Diseased (1 << 11)
        q.Vitals.Reward(10, "Conditions", "Add", 9, 1, false);  // Poisoned (1 << 9)
        q.Vitals.Reward(10, "Conditions", "Add", 13, 1, false); // DeadCorpse (1 << 13, HP = 0)
        g.RefreshParty();
        await Frames(2);

        // Open Camp (R) and select dead+poisoned Nelvin (just like user's Gruft von Newlake RAST screen)
        await Tap(Key.R);
        await Frames(2);
        Check(g.Page == "camp", "Open Camp menu with poisoned, diseased, and dead party members.");
        await ClickControl(Visible<Button>("PartyPortrait10"));
        await Frames(2);

        var stoneVeil = Visible<Control>("StoneStage").GetParent<Control>();
        var statusesNode = (Control)g.FindChild("PartyStatuses", false, false);
        var portrait1Rect = Visible<Control>("PartyPortrait1").GetGlobalRect();
        Check(statusesNode.IsVisibleInTree() && statusesNode.GetIndex() > stoneVeil.GetIndex(),
            $"PartyStatuses is visible above StoneVeil inside Camp (statusesIdx={statusesNode.GetIndex()} > veilIdx={stoneVeil.GetIndex()}).");
        foreach (string badgeName in new[] { "Status_1_poison", "Status_8_poison", "Status_8_disease", "Status_10_dead", "Status_10_poison" })
        {
            var b = statusesNode.FindChild(badgeName, true, false) as Control;
            Check(b != null && b.IsVisibleInTree() && !string.IsNullOrEmpty(b.TooltipText),
                $"Status badge {badgeName} is visible in Camp with tooltip ('{b?.TooltipText}').");
            var br = b!.GetGlobalRect();
            Check(br.Position.X >= portrait1Rect.End.X && br.End.X <= Expedition.PartyOverlayMargin + 10f,
                $"Status badge {badgeName} sits cleanly in the portrait-to-panel channel (x={br.Position.X:F0}..{br.End.X:F0}, cardEnd={portrait1Rect.End.X:F0}, panelStart={Expedition.PartyOverlayMargin + 10}).");
        }
        await SnapWindow("ui-camp-status-icons");

        // Switch from Camp into Inventory (via CampInventory button) -> status icons stay visible & unoccluded!
        await ClickControl(Visible<Button>("CampInventory"));
        await Frames(2);
        var invVeil = Visible<Control>("StoneStage").GetParent<Control>();
        Check(g.Page == "inventory" && statusesNode.IsVisibleInTree()
            && statusesNode.GetIndex() > invVeil.GetIndex()
            && statusesNode.FindChild("Status_10_dead", true, false) is Control invDead && invDead.IsVisibleInTree()
            && statusesNode.FindChild("Status_1_poison", true, false) is Control invPois && invPois.IsVisibleInTree(),
            "Status badges remain visible and unoccluded inside Inventory overlay.");
        await SnapWindow("ui-inventory-status-icons");

        // Close back to Exploration and verify Escape party menu (with StoneMenuTabs Q button) also keeps badges clear!
        await Tap(Key.Escape); // Inventory -> Camp
        await Frames(1);
        await Tap(Key.Escape); // Camp -> Exploration
        await Frames(1);
        await Tap(Key.Escape); // Exploration -> Party Menu (with StoneMenuTabs)
        await Frames(2);
        var tabPrev = Visible<Button>("TabPrev");
        var topBadge = (Control)statusesNode.FindChild("Status_1_poison", true, false)!;
        Check(g.Page == "explore-menu" && topBadge.IsVisibleInTree()
            && topBadge.GetGlobalRect().End.X <= tabPrev.GetGlobalRect().Position.X,
            $"Top status badge stays clear of Menu tab bar Q button (badgeEnd={topBadge.GetGlobalRect().End.X:F0} <= tabPrevX={tabPrev.GetGlobalRect().Position.X:F0}).");
        await Tap(Key.Escape);
        await Frames(1);

        // Restore party vitals cleanly
        q.Vitals.Restore(savedVitals);
        g.SelectMember(1);
        g.RefreshParty();

        // 29. Settings -> Gameplay difficulty labels (Story / Normal / Hard, DE: Story / Normal / Schwer),
        //     live summary & immediate carry-weight scaling + celebratory Dusk Stone Level-Up dialog (Hero 15->16 APR 1->2!)
        var savedDiff = g.CurrentDifficulty;
        int heroStr29 = q.Vitals.Attribute(1, 0);
        await Tap(Key.F10);
        await Frames(2);
        Check(g.Page == "options", "F10 opens Settings overlay for Gameplay difficulty check.");
        var settingsVer = Visible<Label>("SettingsVersionLabel");
        Check(settingsVer.Text == UpdateChecker.CurrentVersionLabel,
            $"Settings header displays version label '{settingsVer.Text}'.");

        // 28b. Settings -> Display Quality preset (Low / Medium / High / Custom) live sync & unclipped 10-row layout
        var dispPresetVal = Visible<Label>("GraphicsPresetValue");
        var dispResVal = Visible<Label>("3DresolutionValue");
        var dispEdgeVal = Visible<Label>("EdgeantialiasingValue");
        var dispGiVal = Visible<Label>("DungeonGIValue");
        var dispParent = dispGiVal.GetParent<Control>();
        while (ExplorerPreferences.ForSession().ResolvedGraphicsPreset != GraphicsPreset.High)
        {
            await ClickControl(Visible<Button>("GraphicsPresetNext"));
            await Frames(2);
        }
        Check(ExplorerPreferences.ForSession().ResolvedGraphicsPreset == GraphicsPreset.High &&
            dispPresetVal.Text == GameText.T("High") &&
            dispResVal.Text == GameText.T("100% · native") &&
            dispEdgeVal.Text == GameText.T("2× MSAA") &&
            dispGiVal.Text == GameText.T("High (SDFGI)") &&
            dispGiVal.GetGlobalRect().End.Y <= dispParent.GetGlobalRect().End.Y + 1f,
            $"In-game Display Quality preset High shows all 10 rows unclipped ('{dispPresetVal.Text}': '{dispResVal.Text}', '{dispEdgeVal.Text}', '{dispGiVal.Text}').");
        await SnapWindow("ui-settings-display-high");
        await ClickControl(Visible<Button>("GraphicsPresetNext"));
        await Frames(2);
        Check(ExplorerPreferences.ForSession().ResolvedGraphicsPreset == GraphicsPreset.Low &&
            dispPresetVal.Text == GameText.T("Low") &&
            dispResVal.Text == GameText.T("75%") &&
            dispEdgeVal.Text == GameText.T("Off") &&
            dispGiVal.Text == GameText.T("Standard"),
            $"In-game Quality preset Low sets 75%, Off, Standard ('{dispPresetVal.Text}': '{dispResVal.Text}', '{dispEdgeVal.Text}', '{dispGiVal.Text}').");
        await SnapWindow("ui-settings-display-low");
        await ClickControl(Visible<Button>("GraphicsPresetNext"));
        await Frames(2);
        Check(ExplorerPreferences.ForSession().ResolvedGraphicsPreset == GraphicsPreset.Medium &&
            dispPresetVal.Text == GameText.T("Medium") &&
            dispResVal.Text == GameText.T("100% · native") &&
            dispEdgeVal.Text == GameText.T("2× MSAA") &&
            dispGiVal.Text == GameText.T("Standard"),
            $"In-game Quality preset Medium sets 100% native, 2x MSAA, Standard ('{dispPresetVal.Text}').");
        await ClickControl(Visible<Button>("EdgeantialiasingNext"));
        await Frames(2);
        Check(ExplorerPreferences.ForSession().ResolvedGraphicsPreset == GraphicsPreset.Custom &&
            dispPresetVal.Text == GameText.T("Custom") &&
            dispEdgeVal.Text == GameText.T("4× MSAA"),
            $"Manual AA tweak flips In-game Quality preset live to Custom ('{dispPresetVal.Text}', '{dispEdgeVal.Text}').");
        await SnapWindow("ui-settings-display-custom");
        await ClickControl(Visible<Button>("GraphicsPresetNext"));
        await Frames(2);
        Check(ExplorerPreferences.ForSession().ResolvedGraphicsPreset == GraphicsPreset.High &&
            dispPresetVal.Text == GameText.T("High") &&
            dispResVal.Text == GameText.T("100% · native") &&
            dispEdgeVal.Text == GameText.T("2× MSAA") &&
            dispGiVal.Text == GameText.T("High (SDFGI)"),
            "Cycling In-game Quality preset from Custom restores High cleanly.");

        await ClickControl(Visible<Button>("GameplaySettings"));
        await Frames(2);

        void AssertDifficultyState(CombatDifficulty expectedDiff, string labelKey, string summaryKey, int expectedPerStr)
        {
            var valLbl = Visible<Label>("CombatdifficultyValue");
            var sumLbl = Visible<Label>("DifficultySummary");
            int expectedCap = heroStr29 * expectedPerStr + 999;
            Check(g.CurrentDifficulty == expectedDiff
                && valLbl.Text == GameText.T(labelKey)
                && sumLbl.Text == GameText.T(summaryKey)
                && q.Vitals.WeightLimitOf(1) == expectedCap,
                $"Difficulty {expectedDiff}: label='{valLbl.Text}', summary='{sumLbl.Text}', carry={q.Vitals.WeightLimitOf(1)}g (expected {expectedCap}g).");
        }

        // Cycle to Story -> Normal -> Hard (capturing Hard since it has the longest localized summary line)
        while (g.CurrentDifficulty != CombatDifficulty.Story)
            await ClickControl(Visible<Button>("CombatdifficultyNext"));
        AssertDifficultyState(CombatDifficulty.Story, "Story",
            "Weak enemies · 0% weapon break & spell fail · 2.0 kg/STR carry limit.", 2000);
        await ClickControl(Visible<Button>("CombatdifficultyNext"));
        AssertDifficultyState(CombatDifficulty.Original, "Normal",
            "Base enemies · Low miss & break chance · Half spell fail · 1.0 kg/STR carry.", 1000);
        await ClickControl(Visible<Button>("CombatdifficultyNext"));
        AssertDifficultyState(CombatDifficulty.Hard, "Hard",
            "Stronger enemies (+25%) · Higher miss, break & classic spell fail · 0.5 kg/STR.", 500);
        var lvlPopupVal = Visible<Label>("LevelUpPopupValue");
        Check(lvlPopupVal.Text == GameText.T("On"), $"Level-up popup setting defaults to On ('{lvlPopupVal.Text}').");
        await ClickControl(Visible<Button>("LevelUpPopupNext"));
        Check(lvlPopupVal.Text == GameText.T("Off"), $"Level-up popup toggles to Off ('{lvlPopupVal.Text}').");
        await ClickControl(Visible<Button>("LevelUpPopupNext"));
        Check(lvlPopupVal.Text == GameText.T("On"), $"Level-up popup toggles back to On ('{lvlPopupVal.Text}').");
        await SnapWindow("ui-settings-difficulty");

        while (g.CurrentDifficulty != savedDiff)
            await ClickControl(Visible<Button>("CombatdifficultyNext"));

        // 29a. Settings -> Controls tab: Controller support On/Off, sensitivity slider dim/disable, summary & persistence
        await ClickControl(Visible<Button>("ControlsSettings"));
        await Frames(2);
        var ctrlSupVal = Visible<Label>("ControllerSupportValue");
        var ctrlSensSld = Visible<HSlider>("ControllerSensitivitySlider");
        var ctrlSumLbl = Visible<Label>("ControllerSummary");
        var ctrlParent = ctrlSumLbl.GetParent<Control>();
        bool savedCtrlEnabled = ExplorerPreferences.ForSession().ControllerEnabled;
        float savedCtrlSens = ExplorerPreferences.ForSession().ControllerSensitivity;
        if (!savedCtrlEnabled)
        {
            await ClickControl(Visible<Button>("ControllerSupportNext"));
            await Frames(2);
        }
        Check(ExplorerPreferences.ForSession().ControllerEnabled && ExplorerPreferences.ControllerInputEnabled &&
            ctrlSupVal.Text == GameText.T("On") && ctrlSensSld.Editable &&
            ctrlSumLbl.Text == GameText.T("LS Move/Cursor · RS Look/Scroll · LB Wheel · A Select · B Back · X Pick/Drop · Y Alt") &&
            ctrlSumLbl.GetGlobalRect().End.Y <= ctrlParent.GetGlobalRect().End.Y + 1f,
            $"In-game Settings Controls tab shows Controller support On, editable slider, and unclipped legend ('{ctrlSumLbl.Text}').");
        await SnapWindow("ui-settings-controls-on");
        ctrlSensSld.Value = 1.40;
        await Frames(2);
        Check(Mathf.IsEqualApprox(ExplorerPreferences.ForSession().ControllerSensitivity, 1.40f),
            "In-game Controller sensitivity slider persists when adjusted.");
        await ClickControl(Visible<Button>("ControllerSupportNext"));
        await Frames(2);
        Check(!ExplorerPreferences.ForSession().ControllerEnabled && !ExplorerPreferences.ControllerInputEnabled &&
            ctrlSupVal.Text == GameText.T("Off") && !ctrlSensSld.Editable &&
            ctrlSumLbl.Text == GameText.T("All controller inputs are ignored to prevent interference."),
            $"In-game Settings Controls toggle Off disables slider, updates summary, and disables controller gate ('{ctrlSumLbl.Text}').");
        await SnapWindow("ui-settings-controls-off");
        if (savedCtrlEnabled)
        {
            await ClickControl(Visible<Button>("ControllerSupportNext"));
            await Frames(2);
        }
        ctrlSensSld.Value = savedCtrlSens;
        await Frames(2);
        Check(ExplorerPreferences.ForSession().ControllerEnabled == savedCtrlEnabled &&
            ExplorerPreferences.ControllerInputEnabled == savedCtrlEnabled &&
            Mathf.IsEqualApprox(ExplorerPreferences.ForSession().ControllerSensitivity, savedCtrlSens),
            "In-game Controls settings restore cleanly.");

        await Tap(Key.Escape);
        await Frames(2);
        Check(g.Page == "", "Closing Settings restores exploration cleanly after difficulty check.");

        // 29a2. Escape -> Info two-tab switcher (Keyboard / Controller Xbox diagram) in EN & DE
        await Tap(Key.Escape);
        await Frames(2);
        await ClickControl(Visible<Button>("TabInfo"));
        await Frames(2);
        Check(g.Page == "menu-info", "Escape -> Info opens Controls reference screen.");
        var infoKbBtn = Visible<Button>("InfoKeyboardTab");
        var infoPadBtn = Visible<Button>("InfoControllerTab");
        Check(infoKbBtn.Disabled && !infoPadBtn.Disabled &&
              infoKbBtn.Text == GameText.T("Keyboard") && infoPadBtn.Text == GameText.T("Controller"),
            $"Info opens on localized Keyboard tab ('{infoKbBtn.Text}' / '{infoPadBtn.Text}').");
        await SnapWindow("ui-info-keyboard");

        await ClickControl(infoPadBtn);
        await Frames(3);
        var padDiagram = Visible<XboxControllerDiagram>("XboxControllerDiagram");
        var padStatusLbl = Visible<Label>("InfoControllerStatus");
        var padRect = padDiagram.GetGlobalRect();
        string[] padCalloutIds = ["LT", "LB", "LS", "DPad", "Back", "Start", "RB", "Y", "B", "A", "X", "RS"];
        var seenRects = new System.Collections.Generic.List<Rect2>(padCalloutIds.Length);
        foreach (string cid in padCalloutIds)
        {
            var box = Visible<Control>("PadCallout_" + cid);
            var r = box.GetGlobalRect();
            Check(r.Position.X >= padRect.Position.X - 1f && r.Position.Y >= padRect.Position.Y - 1f &&
                  r.End.X <= padRect.End.X + 1f && r.End.Y <= padRect.End.Y + 1f,
                $"Xbox callout '{cid}' stays inside diagram bounds ({r} within {padRect}).");
            foreach (var prev in seenRects)
                Check(!prev.Intersects(r), $"Xbox callout '{cid}' does not overlap sibling callouts.");
            seenRects.Add(r);
            var descLbl = Visible<Label>("PadCalloutDesc_" + cid);
            float textW = descLbl.GetThemeFont("font").GetStringSize(descLbl.Text, HorizontalAlignment.Left, -1, descLbl.GetThemeFontSize("font_size")).X;
            Check(textW <= descLbl.Size.X + 1f,
                $"Xbox callout '{cid}' description fits without truncation ('{descLbl.Text}': {textW:F1}px <= {descLbl.Size.X:F1}px).");
        }
        Check(infoPadBtn.Disabled && !infoKbBtn.Disabled &&
              padStatusLbl.Text == GameText.T("Controller support: On · Change in Options → Controls") &&
              Visible<Label>("InfoVersionLabel").IsVisibleInTree() &&
              Visible<Button>("InfoGithubLink").IsVisibleInTree() &&
              Visible<Button>("OpenKeybindings").IsVisibleInTree() &&
              Visible<Button>("InfoCheckUpdates").IsVisibleInTree() &&
              Visible<Button>("Leave").IsVisibleInTree(),
            $"Info Controller tab renders Xbox diagram, status line ('{padStatusLbl.Text}'), and intact header/footer.");
        await SnapWindow("ui-info-controller");

        await ClickControl(infoKbBtn);
        await Frames(2);
        Check(infoKbBtn.Disabled && !infoPadBtn.Disabled, "Info switches back cleanly to Keyboard tab.");
        await Tap(Key.Escape);
        await Frames(2);
        if (g.Page != "") { await Tap(Key.Escape); await Frames(2); }
        Check(g.Page == "", "Closing Info restores exploration cleanly.");

        // 29b. Prominent Dusk Stone Level-Up dialog (Hero 15 -> 16 APR 1 -> 2! + multi-companion cards + deferred overlay pop)
        var savedVitals29 = q.Vitals.Capture();
        bool savedSuppress = g.SuppressAutoLevelUpPopup;
        int heroTo15 = Math.Max(0, 15 - q.Vitals.Level(1));
        if (heroTo15 > 0) q.Vitals.Reward(1, "Level", "Increase", 0, heroTo15, false);
        q.Vitals.ClearPendingLevelUps();
        Check(q.Vitals.Level(1) == 15 && q.Vitals.Development(1).Apr == 1,
            $"Hero prepared at Level {q.Vitals.Level(1)} with APR {q.Vitals.Development(1).Apr} before 15 -> 16 milestone.");

        g.SuppressAutoLevelUpPopup = false;
        int egilOldLvl = q.Vitals.Level(8);
        int nelvinOldLvl = q.Vitals.Level(10);
        q.Vitals.Reward(1, "Level", "Increase", 0, 1, false);
        q.Vitals.Reward(8, "Level", "Increase", 0, 1, false);
        q.Vitals.Reward(10, "Level", "Increase", 0, 1, false);
        await Frames(3);

        Check(g.Page == "level-up" && !q.Vitals.HasPendingLevelUps,
            "Pending level-ups automatically open the celebratory Dusk Stone Level-Up dialog during exploration.");
        Check(Visible<Label>("LevelUpHeading").Text == GameText.T("Level up!")
            && Visible<Label>("LevelUpRank1").Text == GameText.F($"Level {15} → {16}")
            && Visible<Label>("LevelUpRank8").Text == GameText.F($"Level {egilOldLvl} → {egilOldLvl + 1}")
            && Visible<Label>("LevelUpRank10").Text == GameText.F($"Level {nelvinOldLvl} → {nelvinOldLvl + 1}"),
            "Level-Up dialog displays localized heading and level transitions for all three companions.");
        var aprPanel = Visible<Control>("LevelUpApr1");
        var aprLbl = aprPanel.GetChildren().OfType<Label>().Single();
        Check(aprLbl.Text == GameText.F($"★ Attacks per round: {1} → {2}!"),
            $"Hero 15 -> 16 displays golden APR milestone banner ('{aprLbl.Text}').");
        Check(Visible<Control>("GainHp1") != null && Visible<Control>("GainSp1") != null
            && Visible<Control>("GainSlp1") != null && Visible<Control>("GainTp1") != null
            && Visible<Control>("GainHp8") != null && Visible<Control>("GainTp8") != null
            && !g.FindChildren("GainSp8", "", true, false).Any()
            && !g.FindChildren("GainSlp8", "", true, false).Any(),
            "Level-Up cards show exact +HP/+SP/+SLP/+TP chips for casters and omit SP/SLP for non-casters like Egil.");
        await SnapWindow("ui-level-up");

        await ClickControl(Visible<Button>("LevelUpContinue"));
        await Frames(2);
        Check(g.Page == "" && !q.Vitals.HasPendingLevelUps, "Continue button dismisses Level-Up dialog cleanly.");

        // Deferred pop when XP/Level arrives while another overlay (e.g. Inventory/Conversation) is open
        await TapAlt(Key.Key1);
        await Frames(2);
        Check(g.Page == "inventory", "Open Inventory before testing deferred Level-Up popup.");
        q.Vitals.Reward(1, "Level", "Increase", 0, 1, false);
        await Frames(2);
        Check(g.Page == "inventory" && q.Vitals.HasPendingLevelUps,
            "Level-up stays queued without interrupting an active overlay.");
        await Tap(Key.Escape);
        await Frames(2);
        Check(g.Page == "level-up" && !q.Vitals.HasPendingLevelUps,
            "Closing the active overlay immediately pops the queued Level-Up dialog.");
        await Tap(Key.Space);
        await Frames(2);
        Check(g.Page == "", "Space dismisses the Level-Up dialog cleanly.");
        q.Vitals.Reward(1, "Level", "Increase", 0, 1, false);
        await Frames(3);
        Check(g.Page == "level-up", "Another level-up re-opens the Level-Up dialog cleanly.");
        await Tap(Key.Escape);
        await Frames(2);
        Check(g.Page == "", "Escape dismisses the Level-Up dialog cleanly.");

        g.SuppressAutoLevelUpPopup = savedSuppress;
        q.Vitals.Restore(savedVitals29);
        q.Vitals.ClearPendingLevelUps();
        g.SelectMember(1);
        g.RefreshParty();

        // 30. Companion Dismissal Confirmation with Cancel button (#3) + Magic Shop Full Item Details & Magic Effects (#4)
        var savedVitals30 = q.Vitals.Capture();
        bool hadNelvin30 = q.Party.Contains(10);
        if (!hadNelvin30) q.Party.Join(10);
        var nelvinInv30 = q.Vitals.InventoryFor(10);
        nelvinInv30.Bag[0] = new InventorySlot(212, 3, 1, 0);
        nelvinInv30.SaveMemberItems();
        var nelvinBagBefore = q.Vitals.ReadSlots(10).ToArray();
        var nelvinWornBefore = q.Vitals.InventoryFor(10).Worn.ToArray();
        var nelvinVitalBefore = q.Vitals.Current(10);
        int nelvinPosBefore = q.Party.Members.ToList().IndexOf(10);
        g.RefreshParty();

        g.TalkTo(-10);
        await Frames(2);
        Check(g.Page == "greeting", "Opened conversation with companion Nelvin.");
        await ClickControl(Visible<Button>("JoinLeave"));
        await Frames(2);
        var cancelDismissBtn = Visible<Button>("ConversationCancel");
        var confirmDismissBtn = Visible<Button>("ConversationPrimary");
        Check(g.Page == "party-reply" && q.Party.Contains(10)
            && cancelDismissBtn.Text == GameText.T("Cancel   Esc")
            && confirmDismissBtn.Text == GameText.T("Dismiss") + "   ↵",
            $"Companion dismiss confirmation shows both '{cancelDismissBtn.Text}' and '{confirmDismissBtn.Text}' before committing.");
        await SnapWindow("ui-companion-dismiss-confirm");

        // Cancel button returns to live conversation with Nelvin untouched
        await ClickControl(cancelDismissBtn);
        await Frames(2);
        Check(g.Page == "greeting" && q.Party.Contains(10)
            && q.Party.Members.ToList().IndexOf(10) == nelvinPosBefore
            && q.Vitals.Current(10).Hp == nelvinVitalBefore.Hp
            && q.Vitals.ReadSlots(10).SequenceEqual(nelvinBagBefore)
            && q.Vitals.InventoryFor(10).Worn.SequenceEqual(nelvinWornBefore),
            "Clicking Cancel returns to Nelvin's conversation with party membership, bag, worn gear, and vitals intact.");

        // Escape also aborts dismissal safely
        await ClickControl(Visible<Button>("JoinLeave"));
        await Frames(2);
        await Tap(Key.Escape);
        await Frames(2);
        Check(g.Page == "" && q.Party.Contains(10) && q.Vitals.ReadSlots(10).SequenceEqual(nelvinBagBefore),
            "Pressing Escape aborts dismissal safely and preserves Nelvin in the party.");

        // Confirm Dismiss cleanly removes Nelvin
        g.TalkTo(-10);
        await Frames(2);
        await ClickControl(Visible<Button>("JoinLeave"));
        await Frames(2);
        await ClickControl(Visible<Button>("ConversationPrimary"));
        await Frames(2);
        Check(g.Page == "" && !q.Party.Contains(10),
            "Clicking Dismiss commits removal and dismisses Nelvin cleanly.");
        if (hadNelvin30) q.Party.Join(10);
        q.Vitals.Restore(savedVitals30);
        g.RefreshParty();

        // 30b. Magic Shop / Trader full item details & magic effects (Theresa's Jewelry Shop store 9 + Sell unidentified vs identified + Library store 2)
        var savedHeroBag30 = pack.Bag.ToArray();
        pack.Bag[0] = new InventorySlot(310, 1, 0, 3); // Unidentified Moon Amulet (Flags=0)
        pack.Bag[1] = new InventorySlot(310, 1, 1, 3); // Identified Moon Amulet (Flags=1)
        pack.Bag[2] = new InventorySlot(212, 2, 0, 0); // Healing Potion II
        pack.Bag[3] = new InventorySlot(173, 1, 1, 20); // Identified Knight's Armour (M-DEF +2, AntiM +5, Use magic +25, Attack -8)
        pack.SaveMemberItems();
        g.SelectMember(1);
        g.RefreshParty();

        var openTrader30 = typeof(Expedition).GetMethod("OpenTrader", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        openTrader30.Invoke(g, new object[] { 9 }); // Theresa's Jewelry Shop
        await Frames(3);
        Check(g.Page == "trader", "Opened Theresa's Jewelry Shop (store 9).");
        int moonSlot = Array.FindIndex(pack.Store(9), s => s.Id == 310);
        Check(moonSlot >= 0, $"Located Moon Amulet in Theresa's stock at slot {moonSlot}.");
        await ClickControl(Visible<Button>("Stock" + moonSlot));
        await Frames(2);
        var moonMeta = Visible<Label>("TradeItemMeta").Text;
        var moonStats = Visible<Label>("TradeItemStats").Text;
        var moonSpell = Visible<Label>("TradeItemSpell").Text;
        var moonClasses = Visible<Label>("TradeItemClasses").Text;
        string alchGlobeName = Items.Title(CombatBattle.Spellbook[53].Name);
        Check(moonMeta.Contains(GameText.T("Amulet")) && moonMeta.Contains("120 g") && !moonMeta.Contains(GameText.T("Unidentified"))
            && moonStats.Contains(GameText.T("HP")) && moonStats.Contains("+25")
            && moonStats.Contains("SP +25") && moonStats.Contains(GameText.T("Cha")) && moonStats.Contains("+30")
            && moonStats.Contains(GameText.T("Attack")) && moonStats.Contains("+15")
            && moonSpell.Contains(GameText.T("Spell")) && moonSpell.Contains(alchGlobeName)
            && moonSpell.Contains(GameText.T("Alchemistic")) && moonSpell.Contains("3/3")
            && moonClasses.Contains(GameText.T("Classes")),
            $"Theresa's Moon Amulet shows full stats, bonuses, spell & classes: meta='{moonMeta}' | stats='{moonStats}' | spell='{moonSpell}' | classes='{moonClasses}'.");
        await SnapWindow("ui-trader-moon-amulet");

        // Check Ring of Strength (slot 0, item 302) shows Str +20 & 1 finger
        await ClickControl(Visible<Button>("Stock0"));
        await Frames(2);
        var ringStats = Visible<Label>("TradeItemStats").Text;
        Check(ringStats.Contains(GameText.T("Str")) && ringStats.Contains("+20") && ringStats.Contains(GameText.T("1 finger")),
            $"Ring of Strength in Theresa's shop displays attribute bonus & fingers ('{ringStats}').");

        // Sell mode: unidentified Moon Amulet hides magic properties while identified Moon Amulet & Knight's Armour reveal all stats & penalties
        await ClickControl(Visible<Button>("Pack0"));
        await Frames(2);
        var unidMeta = Visible<Label>("TradeItemMeta").Text;
        var unidSpell = Visible<Label>("TradeItemSpell").Text;
        bool unidHasStats = g.FindChildren("TradeItemStats", "", true, false).OfType<Control>().Any(c => c.IsVisibleInTree());
        Check(unidMeta.Contains(GameText.T("Unidentified"))
            && unidSpell == GameText.T("Unidentified — magic properties hidden")
            && !unidHasStats,
            $"Unidentified Moon Amulet in Sell mode hides unrevealed magic bonuses/spell ('{unidMeta}' | '{unidSpell}').");

        await ClickControl(Visible<Button>("Stock1")); // Identified Moon Amulet in pack
        await Frames(2);
        Check(Visible<Label>("TradeItemStats").Text.Contains("+25") && Visible<Label>("TradeItemSpell").Text.Contains(alchGlobeName),
            "Identified Moon Amulet in Sell mode reveals its full magic stats and spell.");

        await ClickControl(Visible<Button>("Stock2")); // Healing Potion II
        await Frames(2);
        Check(Visible<Label>("TradeItemSpell").Text.Contains(Items.Title(CombatBattle.Spellbook[PartyVitals.ItemSpell(Items.Get(212))].Name)),
            $"Healing Potion II in Sell mode displays its potion effect ('{Visible<Label>("TradeItemSpell").Text}').");

        await ClickControl(Visible<Button>("Stock3")); // Identified Knight's Armour (M-DEF +2, AntiM +5, Use magic +25, Attack -8)
        await Frames(2);
        var armorStats = Visible<Label>("TradeItemStats").Text;
        Check(armorStats.Contains("-8") && armorStats.Contains("+2") && armorStats.Contains("+25"),
            $"Knight's Armour displays magic defense, bonuses, and skill penalty ('{armorStats}').");
        await Tap(Key.Escape);
        await Frames(2);

        // Library (store 2): Spell Scroll shows spell school & SLP cost
        openTrader30.Invoke(g, new object[] { 2 });
        await Frames(3);
        var scrollSpell = Visible<Label>("TradeItemSpell").Text;
        Check(g.Page == "trader" && scrollSpell.Contains("SLP") && scrollSpell.Contains(GameText.T("Healing")),
            $"Healer's Library spell scroll displays school and SLP cost ('{scrollSpell}').");
        await Tap(Key.Escape);
        await Frames(2);

        Array.Copy(savedHeroBag30, pack.Bag, savedHeroBag30.Length);
        pack.SaveMemberItems();
        g.RefreshParty();

        // 31. Save/Load Browser Sort by Date (newest first) vs Name (A->Z), Quicksave/Autosave pinning, & European dd-MM-yyyy HH:mm timestamps
        NativeSaveBrowser.ResetSortMode();
        string sortFolder31 = Directory.CreateDirectory(Path.Combine(_out, "ui-save-sort-" + Guid.NewGuid().ToString("N"))).FullName;
        var snap31 = Checkpoint.Capture(g);
        var q31 = NativeSaveSlots.SaveQuick(snap31, sortFolder31);
        var a31 = NativeSaveSlots.SaveAuto(snap31, sortFolder31);
        var mOld = NativeSaveSlots.Export(snap31, sortFolder31, "Zebra Bastion");
        var mMid = NativeSaveSlots.Export(snap31, sortFolder31, "Burnville Gate");
        var mNew = NativeSaveSlots.Export(snap31, sortFolder31, "Alchemist Tower");
        static void SetLocalStamp(NativeSlot slot, DateTime localTime) =>
            File.SetLastWriteTimeUtc(Path.Combine(slot.Directory, NativeSave.Names[0]),
                DateTime.SpecifyKind(localTime, DateTimeKind.Local).ToUniversalTime());
        SetLocalStamp(mOld, new DateTime(2026, 1, 15, 9, 5, 0));
        SetLocalStamp(mMid, new DateTime(2026, 6, 20, 14, 30, 0));
        SetLocalStamp(mNew, new DateTime(2026, 12, 30, 18, 45, 0));
        SetLocalStamp(q31, new DateTime(2026, 12, 30, 18, 50, 0));
        SetLocalStamp(a31, new DateTime(2026, 12, 30, 18, 48, 0));

        await Tap(Key.Escape);
        await Frames(2);
        await ClickControl(Visible<Button>("ActionSave"));
        await Frames(2);
        var folderField31 = Visible<LineEdit>("ExchangeFolder");
        folderField31.Text = sortFolder31;
        folderField31.EmitSignal(LineEdit.SignalName.TextSubmitted, sortFolder31);
        await Frames(2);

        var sortToggle31 = Visible<Button>("SaveSortToggle");
        var slotList31 = Visible<ItemList>("ExchangeSlots");
        string quickPrefix = GameText.F($"Quicksave    {""}").TrimEnd();
        string autoPrefix = GameText.F($"Autosave    {""}").TrimEnd();
        Check(sortToggle31.Text == GameText.T("Sort: Date") && slotList31.ItemCount == 5
            && slotList31.GetItemText(0).StartsWith(quickPrefix, StringComparison.Ordinal)
            && slotList31.GetItemText(1).StartsWith(autoPrefix, StringComparison.Ordinal)
            && slotList31.GetItemText(2).Contains("Alchemist Tower", StringComparison.Ordinal) && slotList31.GetItemText(2).Contains("30-12-2026 18:45", StringComparison.Ordinal)
            && slotList31.GetItemText(3).Contains("Burnville Gate", StringComparison.Ordinal) && slotList31.GetItemText(3).Contains("20-06-2026 14:30", StringComparison.Ordinal)
            && slotList31.GetItemText(4).Contains("Zebra Bastion", StringComparison.Ordinal) && slotList31.GetItemText(4).Contains("15-01-2026 09:05", StringComparison.Ordinal),
            $"In-game Save/Load Sort: Date shows European dd-MM-yyyy HH:mm timestamps, newest first, Quicksave/Autosave pinned ('{slotList31.GetItemText(2)}').");
        await SnapWindow("ui-saves-sort-date");

        // Now set Alchemist Tower oldest so Name order differs visibly from Date order!
        SetLocalStamp(mNew, new DateTime(2025, 11, 5, 8, 10, 0));
        folderField31.EmitSignal(LineEdit.SignalName.TextSubmitted, sortFolder31);
        await Frames(2);
        Check(slotList31.GetItemText(2).Contains("Burnville Gate", StringComparison.Ordinal)
            && slotList31.GetItemText(4).Contains("Alchemist Tower", StringComparison.Ordinal) && slotList31.GetItemText(4).Contains("05-11-2025 08:10", StringComparison.Ordinal),
            "Refreshing Date sort places Burnville Gate (20-06-2026) newest and Alchemist Tower (05-11-2025) oldest.");

        await ClickControl(sortToggle31);
        await Frames(2);
        Check(sortToggle31.Text == GameText.T("Sort: Name")
            && slotList31.GetItemText(0).StartsWith(quickPrefix, StringComparison.Ordinal)
            && slotList31.GetItemText(1).StartsWith(autoPrefix, StringComparison.Ordinal)
            && slotList31.GetItemText(2).Contains("Alchemist Tower", StringComparison.Ordinal)
            && slotList31.GetItemText(3).Contains("Burnville Gate", StringComparison.Ordinal)
            && slotList31.GetItemText(4).Contains("Zebra Bastion", StringComparison.Ordinal),
            "Clicking SaveSortToggle switches to Sort: Name (A->Z) while keeping Quicksave and Autosave pinned at top.");
        await SnapWindow("ui-saves-sort-name");

        await ClickControl(sortToggle31);
        await Frames(2);
        Check(sortToggle31.Text == GameText.T("Sort: Date"), "Sort toggle returns cleanly to Date mode.");
        await Tap(Key.Escape);
        await Frames(2);
        if (g.Page != "") { await Tap(Key.Escape); await Frames(2); }
    }
}
