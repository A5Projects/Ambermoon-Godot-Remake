using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckExplorationMenu()
    {
        var g=_game;
        var q=g.Journal;
        T Visible<T>(string name) where T:Control =>
            g.FindChildren(name,"",true,false).OfType<T>().Single(c=>c.IsVisibleInTree());
        async Task Click(string name)
        {
            var button=Visible<Button>(name);
            Check(!button.Disabled,name+" is available");
            var p=button.GetGlobalRect().GetCenter();
            foreach(bool down in new[]{true,false})
                GetViewport().PushInput(new InputEventMouseButton{Position=p,GlobalPosition=p,ButtonIndex=MouseButton.Left,Pressed=down},true);
            await Frames(2);
        }
        await Click("ExplorationMenuButton");
        Check(g.Page=="explore-menu","Clicking the world menu opens the Dusk Stone party menu");
        await Capture("party-menu");
        await Tap(Key.Tab);
        Check(GetViewport().GuiGetFocusOwner() is BaseButton active && !active.Disabled && active.IsVisibleInTree(),
            "Tab focuses an available party-menu command.");
        if(Rendered)
        {
            var window=GetWindow();
            var before=window.Size;
            foreach(var size in new[]{new Vector2I(768,540),new Vector2I(1440,650)})
            {
                window.Size=size; await Frames(3);
                var screen=g.GetViewportRect();
                Check(new[]{"TabMenu","TabInfo","ActionSave","ActionLoad","MenuQuit","MenuResume"}
                    .All(name=>screen.Encloses(Visible<Button>(name).GetGlobalRect())),
                    $"Commands, tabs and Resume fit a {size.X}×{size.Y} window");
            }
            window.Size=before; await Frames(3);
        }
        await Click("MenuResume");
        Check(g.Page=="","Resume closes the party menu back to exploration");
        await Click("QuickSlotInspect");
        Check(g.Page=="map-text","Quick Inspect examines Grandfather from his bedside");
        await Tap(Key.Escape);
        await Click("QuickSlotTalk");
        Check(g.Page=="greeting","Quick Talk opens Grandfather’s conversation");
        await Tap(Key.Escape);
        await Tap(Key.Escape);
        await Click("TabJournal");
        Check(g.Page=="journal","The Journal tab opens the campaign objectives");
        await Capture("compact-journal");
        await Tap(Key.Escape);
        await Click("TabInventory"); Check(g.Page=="inventory","Inventory is accessible from the menu");
        await Click("TabCharacter"); Check(g.Page=="character-sheet","Character sheet opens from inventory navigation");
        int infoFetches=0;
        string? infoOpenedUrl=null;
        string infoPayload="";
        bool infoFail=false;
        UpdateChecker.TestFetchOverride=_=>
        {
            infoFetches++;
            if (infoFail) throw new InvalidOperationException("offline");
            return Task.FromResult(infoPayload);
        };
        UpdateChecker.TestOpenUrlOverride=u=>infoOpenedUrl=u;
        try
        {
            await Click("TabInfo"); Check(g.Page=="menu-info","The help tab lists controls");
            await Frames(3);
            var infoVer=Visible<Label>("InfoVersionLabel");
            var infoRepo=Visible<Button>("InfoGithubLink");
            var infoCheck=Visible<Button>("InfoCheckUpdates");
            var infoStatus=g.FindChildren("InfoUpdateStatus","",true,false).OfType<Button>().Single();
            var infoLeave=Visible<Button>("Leave");
            Check(infoFetches==0 && infoVer.Text==UpdateChecker.CurrentVersionLabel &&
                  infoRepo.IsVisibleInTree() && !infoCheck.Disabled && !infoStatus.Visible,
                "Opening Info screen shows version label and Check for updates button with zero automatic network calls");

            async Task WaitInfoUpdate()
            {
                ulong stop=Time.GetTicksMsec()+4000;
                while ((UpdateChecker.IsChecking || !infoStatus.Visible) && Time.GetTicksMsec()<stop)
                    await Frames(1);
                await Frames(2);
            }

            infoPayload="""[{"tag_name":"v0.5.0","draft":false,"prerelease":true,"html_url":"https://github.com/A5Projects/Ambermoon-Godot-Remake/releases/tag/v0.5.0"}]""";
            await Click("InfoCheckUpdates");
            await WaitInfoUpdate();
            Check(infoFetches==1 && !infoCheck.Disabled && infoStatus.Visible && infoStatus.Disabled &&
                  infoStatus.Text==GameText.F($"Up to date (v{UpdateChecker.CurrentVersion})"),
                $"Info manual update check shows UpToDate status ('{infoStatus.Text}')");

            string sampleTag="v0.5.1";
            infoPayload="""[{"tag_name":"v0.5.1","draft":false,"prerelease":true,"html_url":"https://github.com/A5Projects/Ambermoon-Godot-Remake/releases/tag/v0.5.1"}]""";
            await Click("InfoCheckUpdates");
            await WaitInfoUpdate();
            Check(infoFetches==2 && !infoCheck.Disabled && infoStatus.Visible && !infoStatus.Disabled &&
                  infoStatus.Text==GameText.F($"Update available: {sampleTag} — Open") &&
                  !infoCheck.GetGlobalRect().Intersects(infoStatus.GetGlobalRect()) &&
                  !infoStatus.GetGlobalRect().Intersects(infoLeave.GetGlobalRect()) &&
                  !infoVer.GetGlobalRect().Intersects(infoRepo.GetGlobalRect()),
                $"Info manual update check shows clickable UpdateAvailable link without overlapping footer/header controls ('{infoStatus.Text}')");
            await Capture("info-update-available");
            await Click("InfoUpdateStatus");
            Check(infoOpenedUrl=="https://github.com/A5Projects/Ambermoon-Godot-Remake/releases/tag/v0.5.1",
                "Clicking InfoUpdateStatus opens the exact GitHub release URL");

            infoFail=true;
            await Click("InfoCheckUpdates");
            await WaitInfoUpdate();
            Check(infoFetches==3 && !infoCheck.Disabled && infoStatus.Visible && infoStatus.Disabled &&
                  infoStatus.Text==GameText.T("Could not check for updates"),
                $"Info manual update check reports Failed cleanly and allows retry ('{infoStatus.Text}')");

            var infoKbTab = Visible<Button>("InfoKeyboardTab");
            var infoPadTab = Visible<Button>("InfoControllerTab");
            Check(infoKbTab.Disabled && !infoPadTab.Disabled &&
                  infoKbTab.Text == GameText.T("Keyboard") && infoPadTab.Text == GameText.T("Controller"),
                "Info opens on Keyboard tab with localized Keyboard / Controller switcher.");
            await Capture("info-keyboard");

            await Click("InfoControllerTab");
            await Frames(3);
            var diagram = Visible<XboxControllerDiagram>("XboxControllerDiagram");
            var padStatus = Visible<Label>("InfoControllerStatus");
            var diagramRect = diagram.GetGlobalRect();
            string[] calloutIds = ["LT", "LB", "LS", "DPad", "Back", "Start", "RB", "Y", "B", "A", "X", "RS"];
            var calloutRects = new System.Collections.Generic.List<Rect2>(calloutIds.Length);
            bool allInside = true, noOverlap = true, noTrunc = true;
            foreach (string cid in calloutIds)
            {
                var box = Visible<Control>("PadCallout_" + cid);
                var rect = box.GetGlobalRect();
                if (rect.Position.X < diagramRect.Position.X - 1f || rect.Position.Y < diagramRect.Position.Y - 1f ||
                    rect.End.X > diagramRect.End.X + 1f || rect.End.Y > diagramRect.End.Y + 1f)
                    allInside = false;
                foreach (var prev in calloutRects)
                    if (prev.Intersects(rect)) noOverlap = false;
                calloutRects.Add(rect);
                var descLbl = Visible<Label>("PadCalloutDesc_" + cid);
                float txtW = descLbl.GetThemeFont("font").GetStringSize(descLbl.Text, HorizontalAlignment.Left, -1, descLbl.GetThemeFontSize("font_size")).X;
                if (txtW > descLbl.Size.X + 1f) noTrunc = false;
            }
            Check(infoPadTab.Disabled && !infoKbTab.Disabled && allInside && noOverlap && noTrunc &&
                  padStatus.Text == GameText.T("Controller support: On · Change in Options → Controls") &&
                  infoVer.IsVisibleInTree() && infoRepo.IsVisibleInTree() &&
                  Visible<Button>("OpenKeybindings").IsVisibleInTree() && infoCheck.IsVisibleInTree() && infoLeave.IsVisibleInTree(),
                $"Info Controller tab renders Xbox diagram with all 12 unclipped/non-overlapping callouts and intact header/footer ('{padStatus.Text}').");
            await Capture("info-controller");

            await Click("InfoKeyboardTab");
            await Frames(2);
            Check(infoKbTab.Disabled && !infoPadTab.Disabled, "Info Keyboard tab switches back cleanly from Controller diagram.");
        }
        finally
        {
            UpdateChecker.TestFetchOverride=null;
            UpdateChecker.TestOpenUrlOverride=null;
        }
        await Click("TabSettings"); Check(g.Page=="options","Settings opens from help");
        await Click("ControlsSettings");
        var hadHints=ExplorerPreferences.ForSession().InteractionHints;
        await Click("InteractionhintsNext");
        Check(ExplorerPreferences.ForSession().InteractionHints!=hadHints,"The interaction hint preference persists");
        await Tap(Key.Escape); await Click("MenuResume");
        var hint=(Control)g.FindChild("InteractionHint",false,false)!;
        await Frames(8);
        Check(hint.Visible!=hadHints,"The hint follows the Controls setting even beside an interactable character");
        await Tap(Key.Escape); await Click("TabSettings"); await Click("ControlsSettings"); await Click("InteractionhintsNext");
        await Tap(Key.Escape);
        await Click("MenuResume");
        await Tap(Key.R);
        Check(g.Page=="camp" || g.Page=="","Rest opens camp or notifies when prohibited");
        if(g.Page=="camp") await Tap(Key.Escape);
        await Tap(Key.Escape);
        q.Party.Join(8); q.Party.Join(11); g.RefreshParty();
        await Click("TabFormation");
        await Click("FormationMember8");
        await Click("FormationCell10");
        Check(q.Party.BattlePositions()[8]==10,"Egil takes the chosen rear square");
        await Click("FormationMember1");
        await Click("FormationCell10");
        var positions=q.Party.BattlePositions();
        Check(positions[1]==10 && positions[8]==1 && positions.Values.Distinct().Count()==3,"Moving Thalion onto Egil exchanges their positions");
        await Capture("party-formation");
        await Click("TabMenu"); await Click("ActionSave");
        await Click("ExportSlot");
        Check(Visible<Label>("ExchangeStatus").Text.Contains("saved"),"Saving confirms the native slot inside the menu");
        await Tap(Key.Escape);
        q.Party.PositionMember(1,11);
        await Click("ActionLoad"); await Click("ImportSlot");
        Check(g.Page=="" && q.Party.BattlePositions()[1]==10,"Loading from the menu restores the saved formation");
        var battle=new CombatBattle(q,30,CombatDifficulty.Original,19);
        Check(battle.At(28)?.Id==1 && battle.At(19)?.Id==8,"The next real Reg formation uses the chosen starting squares");
        var legacy=Checkpoint.Read()! with {Formation=null};
        Check(legacy.Apply(g) && q.Party.BattlePositions()[1]==CombatBattle.Data.Positions[0],"A checkpoint without formation uses the original slots");
        q.Vitals.Reward(1,"HitPoints","Decrease",0,5,false); g.SelectMember(11);
        g.ExecuteCommand("godmode 1");
        await Tap(Key.Escape); await Click("TabMagic");
        var target=Visible<OptionButton>("SpellTarget");
        var index=target.GetItemIndex(1); target.Select(index); target.EmitSignal(OptionButton.SignalName.ItemSelected,(long)index);
        await Frames(2);
        int hp=q.Vitals.Current(1).Hp, sp=q.Vitals.Current(11).Sp;
        await Click("CastFieldSpell");
        Check(q.Vitals.Current(1).Hp==hp+1 && q.Vitals.Current(11).Sp==sp-3,"Sabine casts Healing Hand on Thalion and pays 3 SP");
        await Capture("field-magic");
        g.ExecuteCommand("godmode 0");
        await Tap(Key.Escape); await Click("MenuResume");
        g.ToggleTown(); await Frames(2); await Tap(Key.Escape);
        Check(g.Page=="explore-menu" && g.InTown,"Escape opens the same menu in first person");
        await Click("TabJournal"); await Tap(Key.Escape); await Click("MenuResume");
        Check(g.Page=="" && g.InTown,"Closing the menu returns to the same street");
        await CheckFieldSpellbook();
    }
}
