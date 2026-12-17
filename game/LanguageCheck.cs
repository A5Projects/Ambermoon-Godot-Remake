using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    internal static async Task TestLanguagePicker(CampaignHost host,Control picker)
    {
        try
        {
            var tree=host.GetTree();
            await host.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            await host.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            var english=picker.FindChild("English",true,false) as Button;
            var german=picker.FindChild("Deutsch",true,false) as Button;
            bool chooseGerman=OS.GetCmdlineUserArgs().Contains("--pick-language=de");
            string language=chooseGerman ? "de" : "en";
            Check(english is {Text:"English"} && german is {Text:"Deutsch"} && host.GetNodeOrNull("Expedition")==null,
                "The real startup screen offers exactly English and Deutsch before starting the game.");
            var focused=GameText.Preferred()==GameLanguage.German ? german : english;
            Check(focused!.HasFocus(),"The player's previous language is focused at startup.");
            if (DisplayServer.GetName()!="headless")
            {
                string output=OS.GetCmdlineUserArgs().Single(x=>x.StartsWith("--out="))[6..];
                Directory.CreateDirectory(output);
                await host.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var screenshot=host.GetViewport().GetTexture().GetImage();
                Check(screenshot.SavePng(Path.Combine(output,$"startup-{language}.png"))==Error.Ok,"Captured the startup picker.");
            }
            (chooseGerman ? german : english)!.EmitSignal(BaseButton.SignalName.Pressed);
        }
        catch (Exception e)
        {
            GD.PushError("FAIL advanced-language "+e);
            host.GetTree().Quit(1);
        }
    }

    async Task CheckLanguageJourney()
    {
        var g=_game;
        bool german=OS.GetCmdlineUserArgs().Contains("--pick-language=de");
        string code=german ? "de" : "en";
        string title=german ? "Großvaters Haus" : "Grandfather’s House";
        string wine=german ? "Wein" : "Wine";
        var dialogue=new Dialogue(g.Journal);
        Check(GameText.German==german && GameText.Preferred()==GameText.Language && CampaignEdition.Advanced &&
            WorldAtlas.Maps.Count==479 && g.LocationName==title && dialogue.Word(1)==wine,
            "The startup choice persists and loads the matching Advanced map and dictionary.");
        await Tap(Key.Escape);
        Check(QuestText(german ? "Gruppenmenü" : "Party menu") &&
            QuestButton(b=>b.Name=="TabSettings").Text==(german ? "Einstellungen" : "Settings"),
            "The menu tabs match the selected language.");
        await Capture("menu-"+code);
        await QuestControl("TabSettings");
        Check(g.Page=="options" && QuestText(german ? "Kantenglättung" : "Edge antialiasing") &&
            QuestText(german ? "Sichtfeld" : "Field of view"),"The display settings follow the language.");
        await QuestControl("ControlsSettings");
        Check(QuestText(german ? "Vertikaler Blickbereich" : "Vertical look range"),"The pitch setting follows the language.");
        await Tap(Key.Escape);
        await Tap(Key.Escape);
        await Tap(Key.I);
        Check(g.Page=="inventory" && QuestText(german ? "Ausrüstung und Gepäck" : "Equipment and pack") &&
            Items.Get(130).Title==(german ? "Fackel" : "Torch"),"Inventory controls and actual item names are localized.");
        await Tap(Key.Escape);
        await WalkTo(new(1,13));
        await Tap(Key.D);
        var hint=(Control)g.FindChild("InteractionHint",false,false)!;
        await Until(()=>hint.Visible,"The interaction keycap appears at Grandfather's bedside");
        Check(hint.GetChild<Label>(0).Text==(german ? "Leertaste" : "Space"),"The interaction keycap reads Space in the selected language.");
        await Tap(Key.Space);
        Check(g.Page=="greeting" && !g.Journal.KnowsWine && QuestText(german ? "GROSSVATER" : "Grandfather"),
            "The conversation opens at Grandfather's bedside.");
        var greeting=QuestButton(b=>b.Name=="ConversationPrimary" && b.Text==(german ? "\"Hallo\" sagen   ↵" : "Say \"Hello\"   ↵"));
        greeting.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(2);
        Check(g.Page=="story" && QuestText(wine) &&
            QuestButton(b=>b.Text==wine).IsVisibleInTree(),"Grandfather's story and the highlighted wine keyword use the selected language.");
        await Capture("grandfather-"+code);
        await Tap(Key.Enter);
        await Tap(Key.Enter);
        Check(g.Journal.KnowsWine && g.Journal.Introduced,"Acknowledging the original dialogue records the same quest IDs.");
        await Tap(Key.F7);
        Check(g.Page=="journal" && QuestText(german?"Großvaters Queste":"Grandfather"),
            "The authored journal tracks the same quest in the selected language.");
        await Capture("journal-"+code);
        await Tap(Key.F7);
        await WalkTo(new(1,3));
        Check(g.Below && QuestText(german ? "KELLERTREPPE" : "cellar steps"),"The first descent immediately presents the right cellar introduction.");
        await AcknowledgeCellarArrival();
        await RiddleCheck.Run(g,this);
        Check(g.MapId==258 && g.Journal.StoneOpened && g.Journal.KnowsWine,"The puzzle and return upstairs retain quest progress.");

        Check(Path.GetFileName(PortableSaves.Folder)==(german ? "advanced_german" : "advanced_english"),
            "The ordinary save path follows the selected language.");
        var save=PortableSaves.Latest()!;
        Check(NativeSave.IsAdvancedSlot(save.Directory) && NativeSave.Import(save.Directory) is {Map:259,StoneOpened:true,Wine:true},
            "The native slot retains the solved cellar state and learned keyword.");
        File.WriteAllText(Path.Combine(_out,"reference-"+code+".txt"),save.Directory);

        QuestHour(12);
        await FaceQuestTile(263,At(27,17));
        await Tap(Key.Space);
        Check(g.Page=="trader" && QuestText(german ? "Warenhändler von Spannenberg" : "Merchant Of Spannenberg"),
            "The original merchant doorway opens the localized shop.");
        await Capture("trader-"+code);
        await Tap(Key.Escape);
        g.OpenNativeLoadBrowser();
        Check(QuestButton(b=>b.Name=="ImportSlot").Text==(german ? "Auswahl laden" : "Load selected"),"The load browser is localized.");
        await Capture("saves-"+code);
        string? fixture=OS.GetCmdlineUserArgs().FirstOrDefault(arg=>arg.StartsWith("--native-slot="))?[14..];
        if (fixture!=null)
        {
            var expected=NativeSave.IsAdvancedSlot(fixture) ? NativeSave.Import(fixture) :
                NativeSave.UpgradeClassic(CampaignEdition.ReadOriginal(()=>NativeSave.Import(fixture)));
            var folder=(LineEdit)g.FindChild("ExchangeFolder",true,false)!;
            folder.Text=fixture;
            folder.EmitSignal(LineEdit.SignalName.TextSubmitted,fixture);
            await QuestControl("ImportSlot");
            var failure=g.FindChild("ExchangeStatus",true,false) as Label;
            var pack=expected.Inventory!;
            bool purses=expected.Party!.All(id=>g.Journal.Inventory.Purse(id)==
                (id==1 ? new MemberPurse(pack.Gold,pack.Food) : pack.Purses![id]));
            Check(g.Page=="" && g.MapId==expected.Map && g.Journal.Party.Members.SequenceEqual(expected.Party!) &&
                purses && GameText.German==german,
                $"The reference-made save opens in the selected language at map {expected.Map} with its party and individual purses. {failure?.Text}");
        }
    }
}
