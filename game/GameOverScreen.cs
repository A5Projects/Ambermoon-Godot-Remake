using System;
using System.Linq;
using Godot;
using static Interface;

public partial class Expedition
{
    internal const int GameOverSong = 32;
    private string _gameOverCause = "";

    internal bool IsPartyAlive()
    {
        const CombatCondition fatal = CombatCondition.Petrified | CombatCondition.DeadCorpse |
            CombatCondition.DeadAshes | CombatCondition.DeadDust;
        return Journal.Party.Members.Any(id =>
            Journal.Vitals.Current(id) is { Hp: > 0 } member && (member.Conditions & fatal) == 0);
    }

    internal void ShowGameOver(string? cause = null)
    {
        StopAutoBattle();
        if (CombatActive) AbandonCombat();
        CancelStorySequence();
        _inPartyMenu = false;
        _returnToDefeat = false;
        _returnToGameOver = false;
        _gameOverCause = cause ?? "";

        _sound.PlaySong(GameOverSong);
        BeginOverlay("game-over");
        if (_veil is ColorRect veil) veil.Color = new Color(0.024f, 0.016f, 0.016f, 0.86f);

        var quickTarget = QuickOrAutoLoadSlot();
        _primary = quickTarget != null ? GameOverQuickLoad : OpenGameOverLoadBrowser;

        const int pw = 600, ph = 448;
        int px = (960 - pw) / 2;
        int py = (600 - ph) / 2;
        var panel = StoneUi.Panel(_overlay!, px, py, pw, ph, inset: false, brass: true);
        panel.Name = "GameOverPanel";

        // Framed Dusk Stone skull medallion
        const int crestW = 126, crestH = 134;
        var crest = StoneUi.Well(panel, (pw - crestW) / 2, 24, crestW, crestH);
        crest.Name = "GameOverCrest";
        string skullPath = Companion.DeadPortraitPath(PortraitsRedrawn);
        var skull = Picture(crest, skullPath, 6, 6, crestW - 12, crestH - 12);
        skull.Name = "GameOverSkull";
        skull.SetMeta("portrait_path", skullPath);

        // Iconic uppercase heading ("YOU HAVE DIED" / DE "IHR SEID GESTORBEN")
        var headingFont = new SystemFont { FontNames = new[] { "Georgia", "DejaVu Serif", "serif" } };
        var heading = Put(panel, new Label
        {
            Name = "GameOverHeading",
            Text = GameText.T("YOU HAVE DIED"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        }, 28, 168, pw - 56, 38);
        heading.AddThemeFontOverride("font", headingFont);
        heading.AddThemeFontSizeOverride("font_size", 28);
        heading.AddThemeColorOverride("font_color", new Color("#d96656"));
        heading.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.85f));
        heading.AddThemeConstantOverride("shadow_offset_x", 0);
        heading.AddThemeConstantOverride("shadow_offset_y", 2);

        StoneUi.Rule(panel, 42, 212, pw - 84, new Color(0.76f, 0.34f, 0.28f, 0.52f));

        // Flavor / cause memorial well
        var well = StoneUi.Well(panel, 32, 224, pw - 64, 78);
        string resolvedCause = _gameOverCause.Length > 0 ? GameText.T(_gameOverCause) : "";
        string genericFallen = GameText.T("Your party has fallen.");
        string battleFallen = GameText.T("Your party has fallen in battle.");
        if (resolvedCause.Length == 0 || resolvedCause == genericFallen || resolvedCause == battleFallen)
        {
            StoneUi.Body(well, resolvedCause.Length > 0 ? resolvedCause : genericFallen,
                16, 10, pw - 96, 58, 15, StoneUi.Ivory,
                align: HorizontalAlignment.Center, valign: VerticalAlignment.Center, translate: false);
        }
        else
        {
            StoneUi.Body(well, genericFallen, 16, 10, pw - 96, 26, 15, StoneUi.Ivory,
                align: HorizontalAlignment.Center, valign: VerticalAlignment.Center, translate: false);
            StoneUi.Body(well, resolvedCause, 16, 38, pw - 96, 30, 13, StoneUi.Muted,
                align: HorizontalAlignment.Center, valign: VerticalAlignment.Center, translate: false);
        }

        // Quick Load preview line (shows Quicksave / Autosave + timestamp, or clean unavailable message)
        string targetLine;
        Color targetColor;
        if (quickTarget != null)
        {
            string detail = quickTarget.Name.Length > 0 ? quickTarget.Name : GameText.T("Ambermoon journey");
            targetLine = NativeSaveSlots.IsQuicksave(quickTarget.Number)
                ? GameText.F($"Quicksave · {detail}")
                : GameText.F($"Autosave · {detail}");
            targetColor = StoneUi.Amber;
        }
        else
        {
            targetLine = GameText.T("No quicksave or autosave available.");
            targetColor = StoneUi.Muted;
        }
        var targetLabel = StoneUi.Body(panel, targetLine, 32, 312, pw - 64, 24, 13, targetColor,
            wrap: false, align: HorizontalAlignment.Center, valign: VerticalAlignment.Center, translate: false);
        targetLabel.Name = "GameOverQuickTarget";

        var status = StoneUi.Body(panel, "", 32, 340, pw - 64, 22, 12, StoneUi.Warn,
            wrap: false, align: HorizontalAlignment.Center, valign: VerticalAlignment.Center, translate: false);
        status.Name = "LoadStatus";

        // Action bar: Quick Load (F9) | Load Game | Main Menu
        int btnY = 374;
        string quickText = $"{GameText.T("Quick load")}   {_preferences.Bindings.PrimaryLabel(BindAction.QuickLoad)}";
        StoneUi.BarButton(panel, quickText, 32, btnY, 196, 44, GameOverQuickLoad,
            name: "GameOverQuickLoad", accent: quickTarget != null, disabled: quickTarget == null,
            fontSize: 13, translate: false);
        StoneUi.BarButton(panel, "Load game", 240, btnY, 164, 44, OpenGameOverLoadBrowser,
            name: "GameOverLoad", accent: quickTarget == null, fontSize: 13);
        StoneUi.BarButton(panel, "Main menu", 416, btnY, 152, 44, ReturnToMainMenu,
            name: "GameOverMainMenu", fontSize: 13);
    }

    internal void OpenGameOverLoadBrowser() =>
        OpenSaveExchange(fromOptions: false, local: true, loadOnly: true, fromGameOver: true);

    internal void GameOverQuickLoad()
    {
        var slot = QuickOrAutoLoadSlot();
        if (slot == null)
        {
            if (_overlay?.FindChild("LoadStatus", true, false) is Label label)
                label.Text = GameText.T("No quicksave or autosave available.");
            return;
        }
        try
        {
            if (!LoadNativeJourney(slot.Directory))
            {
                if (_overlay?.FindChild("LoadStatus", true, false) is Label label)
                    label.Text = GameText.T("This journey could not be loaded");
                return;
            }
            RememberLocalSlot(slot);
            Notify(NativeSaveSlots.LoadedToast(slot, Journal.Goal));
        }
        catch (Exception e)
        {
            if (_overlay?.FindChild("LoadStatus", true, false) is Label label)
                label.Text = GameText.T("Could not load this journey");
            GD.PushWarning(e.Message);
        }
    }
}
