using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static RouteCheck;

internal sealed partial class TitleCheck(CampaignHost host,Control picker) : Node
{
    T Find<T>(string name) where T:Node => host.FindChild(name,true,false) as T ??
        throw new InvalidOperationException("Missing title control "+name);

    async Task Frames(int count=3)
    {
        while (count-->0) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
    }

    async Task Capture(string name)
    {
        if (DisplayServer.GetName()=="headless") return;
        string output=OS.GetCmdlineUserArgs().Single(x=>x.StartsWith("--out=",StringComparison.Ordinal))[6..];
        Directory.CreateDirectory(output);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        using var image=GetViewport().GetTexture().GetImage();
        Check(image.SavePng(Path.Combine(output,name+".png"))==Error.Ok,"Captured "+name);
    }

    async Task Press(string name)
    {
        Find<Button>(name).EmitSignal(BaseButton.SignalName.Pressed);
        await Frames();
    }

    public override async void _Ready()
    {
        try
        {
            await Frames();
            var args=OS.GetCmdlineUserArgs();
            bool german=args.Contains("--pick-language=de");
            string language=german?"de":"en";
            string? fixture=args.FirstOrDefault(x=>x.StartsWith("--native-slot=",StringComparison.Ordinal))?[14..];
            Check(picker.IsVisibleInTree() && host.FindChild("TitleMenu",true,false)==null &&
                host.GetNodeOrNull("Expedition")==null,"Only the language picker appears first.");
            await Press(german ? "Deutsch" : "English");
            var title=Find<TitleMenu>("TitleMenu");
            var map=Find<TextureRect>("LyramionPanorama");
            Check(GameText.German==german && CampaignEdition.Advanced && host.GetNodeOrNull("Expedition")==null &&
                map.Texture.GetSize()==new Vector2(320,200) && map.TextureFilter==CanvasItem.TextureFilterEnum.Nearest,
                "The title opens in the chosen language over the original pixel panorama.");
            Check(Find<Button>("TitleNewQuest").Text==(german?"NEUE REISE BEGINNEN":"START NEW QUEST") &&
                host.FindChild("TitleContinue",true,false)==null && !Directory.Exists(PortableSaves.Folder),
                "A fresh profile offers a new quest and never creates a save.");
            KeyState(Key.Down,true);
            await Frames(1);
            KeyState(Key.Down,false);
            Check(Find<Button>("TitleLoad").HasFocus(),"The arrow keys move the title selection.");
            Find<Button>("TitleNewQuest").GrabFocus();
            var titleHome=Find<Control>("TitleHome");
            var repoLink=Find<Button>("TitleGithubLink");
            Check(titleHome.FindChildren("*","Panel",true,false).Count==0 &&
                repoLink.IsVisibleInTree() && repoLink.Text==TitleMenu.ProjectRepoLabel &&
                repoLink.MouseDefaultCursorShape==Control.CursorShape.PointingHand,
                "The title menu floats boxlessly over Lyramion with the bottom-right GitHub link.");
            var audio=Find<ExpeditionAudio>("TitleAudio");
            var music=audio.GetChildren().OfType<AudioStreamPlayer>().Single(p=>p.Playing);
            Check(audio.Song==35 && Mathf.IsEqualApprox(music.VolumeDb,-12) &&
                music.Stream is AudioStreamOggVorbis{Loop:true},"The original loop plays at the reduced title gain.");
            await Capture("title-"+language);

            await Press("TitleOptions");
            await Press("3DresolutionNext");
            var oldView=ExplorerPreferences.ForSession().View;
            bool wider=oldView.FovSteps<2;
            await Press(wider ? "FieldofviewNext" : "FieldofviewPrevious");
            await Press("ControlsSettings");
            for (int i=0;i<((int)PitchLimit.Fixed-(int)oldView.Pitch+3)%3;i++) await Press("VerticallookrangeNext");
            await Press("SoundSettings");
            Find<HSlider>("MasterSlider").Value=.84;
            Find<HSlider>("MusicSlider").Value=.35;
            await Frames();
            var prefs=ExplorerPreferences.ForSession();
            Check(prefs.View==new FirstPersonView(PitchLimit.Fixed,oldView.FovSteps+(wider ? 1 : -1)),
                "Both first-person settings persist when changed from the title.");
            int bus=AudioServer.GetBusIndex(ExpeditionAudio.MusicBus);
            Check(Mathf.IsEqualApprox(prefs.Master,.84f) && Mathf.IsEqualApprox(prefs.Music,.35f) &&
                Mathf.IsEqualApprox(AudioServer.GetBusVolumeDb(bus),Mathf.LinearToDb(.35f)) && music.Playing,
                "Title settings save and preview the shared audio levels while the theme plays.");
            await Capture("title-audio-"+language);
            await Press("GameplaySettings");
            Check(ExplorerPreferences.ForSession().AutosaveMinutes==10,"Gameplay Autosave defaults to 10 min.");
            await Press("AutosaveNext");
            Check(ExplorerPreferences.ForSession().AutosaveMinutes==20,"Gameplay Autosave persists when cycled to 20 min.");
            await Capture("title-gameplay-"+language);
            await Press("AutosavePrevious");
            Check(ExplorerPreferences.ForSession().AutosaveMinutes==10,"Gameplay Autosave returns cleanly to 10 min.");
            await Press("TitleBack");

            var introButton=Find<Button>("TitleIntro");
            Check(introButton.Text==(german?"INTRO ANSEHEN":"VIEW INTRO"),"View Intro is localized.");
            await Press("TitleIntro");
            var intro=Find<VideoStreamPlayer>("OriginalIntro");
            Check(intro.IsPlaying() && intro.Stream.ResourcePath.EndsWith($"/intro-{language}.ogv",StringComparison.Ordinal) &&
                intro.Bus==ExpeditionAudio.MusicBus && Mathf.IsEqualApprox(intro.VolumeDb,-12) &&
                !audio.GetChildren().OfType<AudioStreamPlayer>().Any(p=>p.Playing),
                "The localized intro plays on the music bus at the reduced gain, with the menu theme stopped.");
            double cue=DisplayServer.GetName()=="headless" ? .2 : 3.2;
            ulong deadline=Time.GetTicksMsec()+8000;
            while (intro.StreamPosition<cue && Time.GetTicksMsec()<deadline) await Frames(1);
            Check(intro.StreamPosition>=cue,"The intro stream advances.");
            await Capture("intro-"+language);
            KeyState(Key.Escape,true);
            await Frames(1);
            KeyState(Key.Escape,false);
            await Frames();
            Check(GameText.German==german && host.FindChild("TitleHome",true,false)!=null &&
                host.FindChild("OriginalIntro",true,false)==null && audio.Song==35 &&
                audio.GetChildren().OfType<AudioStreamPlayer>().Count(p=>p.Playing)==1,
                "Escape returns to the same localized title and restarts the menu theme.");
            await Press("TitleIntro");
            var replay=Find<VideoStreamPlayer>("OriginalIntro");
            Check(replay.IsPlaying() && replay.StreamPosition<.3,"Reopening the intro starts it from the beginning.");
            replay.EmitSignal(VideoStreamPlayer.SignalName.Finished);
            await Frames();
            Check(host.FindChild("OriginalIntro",true,false)==null && audio.Song==35,
                "The playback-finished signal also returns to the menu.");

            // Verify Dusk Stone Character Creation flow (EN & DE) before launching the campaign
            await Press("TitleNewQuest");
            Check(host.FindChild("TitleCharacterPage",true,false)!=null && host.GetNodeOrNull("Expedition")==null,
                "Start new quest opens the Character Creation page.");
            var charName=Find<LineEdit>("CharacterName");
            var preview=Find<TextureRect>("CharacterPortraitPreview");
            var countLbl=Find<Label>("CharacterPortraitCount");
            Check(charName.Text==HeroCreation.DefaultHeroName &&
                preview.GetMeta("portrait_index").AsInt32()==HeroCreation.DefaultPortraitForGender("Male") &&
                countLbl.Text.Contains("1 / 9",StringComparison.Ordinal),
                "Character Creation defaults to Thalion, Male, portrait 2 (1 / 9).");
            for (int i=0;i<HeroCreation.MalePortraits.Length;i++)
            {
                var thumb=Find<Button>("CharacterPortrait"+i);
                Check(thumb.Visible && thumb.GetMeta("portrait_index").AsInt32()==HeroCreation.MalePortraits[i],
                    $"Male portrait thumbnail {i} matches catalog.");
            }
            charName.GrabFocus();
            await Frames(2);
            KeyState(Key.Escape,true);
            await Frames(1);
            KeyState(Key.Escape,false);
            await Frames();
            Check(host.FindChild("TitleHome",true,false)!=null && host.FindChild("TitleCharacterPage",true,false)==null,
                "Escape returns cleanly to TitleHome even while CharacterName has focus.");

            await Press("TitleNewQuest");
            await Capture("character-male-"+language);
            await Press("CharacterNextPortrait");
            preview=Find<TextureRect>("CharacterPortraitPreview");
            countLbl=Find<Label>("CharacterPortraitCount");
            Check(preview.GetMeta("portrait_index").AsInt32()==HeroCreation.MalePortraits[1] &&
                countLbl.Text.Contains("2 / 9",StringComparison.Ordinal),
                "Next portrait button advances to the second Male portrait.");
            KeyState(Key.Right,true);
            await Frames(1);
            KeyState(Key.Right,false);
            await Frames();
            Check(preview.GetMeta("portrait_index").AsInt32()==HeroCreation.MalePortraits[2],
                "Right arrow cycles portraits when CharacterName is not focused.");
            await Press("CharacterPrevPortrait");
            Check(preview.GetMeta("portrait_index").AsInt32()==HeroCreation.MalePortraits[1],
                "Previous portrait button steps backward cleanly.");

            await Press("CharacterFemale");
            Check(preview.GetMeta("portrait_index").AsInt32()==HeroCreation.DefaultPortraitForGender("Female"),
                "Switching to Female selects the default Female portrait (31).");
            for (int i=0;i<HeroCreation.FemalePortraits.Length;i++)
            {
                var thumb=Find<Button>("CharacterPortrait"+i);
                Check(thumb.Visible && thumb.GetMeta("portrait_index").AsInt32()==HeroCreation.FemalePortraits[i],
                    $"Female portrait thumbnail {i} matches catalog.");
            }
            await Press("CharacterPortrait1");
            Check(preview.GetMeta("portrait_index").AsInt32()==38 &&
                countLbl.Text.Contains("2 / 9",StringComparison.Ordinal),
                "Clicking a thumbnail selects Female portrait 38 directly.");
            await Capture("character-female-"+language);
            await Press("CharacterMale");
            Check(preview.GetMeta("portrait_index").AsInt32()==HeroCreation.MalePortraits[1],
                "Switching back to Male restores the last selected Male portrait.");
            await Press("CharacterFemale");
            Check(preview.GetMeta("portrait_index").AsInt32()==38,
                "Switching back to Female restores the last selected Female portrait.");

            charName=Find<LineEdit>("CharacterName");
            var errLbl=Find<Label>("CharacterNameError");
            charName.Text="   ";
            await Press("CharacterConfirm");
            Check(host.FindChild("TitleCharacterPage",true,false)!=null && host.GetNodeOrNull("Expedition")==null &&
                errLbl.Text==GameText.T("Enter a hero name."),
                "Empty hero name shows an inline error and blocks starting the journey.");
            charName.Text="Bad~Name";
            await Press("CharacterConfirm");
            Check(host.FindChild("TitleCharacterPage",true,false)!=null && host.GetNodeOrNull("Expedition")==null &&
                errLbl.Text==GameText.T("Use letters, numbers, or standard punctuation."),
                "Disallowed characters show an inline error and block starting the journey.");
            await Press("CharacterBack");
            Check(host.FindChild("TitleHome",true,false)!=null && host.FindChild("TitleCharacterPage",true,false)==null,
                "Back button returns cleanly to TitleHome.");

            Checkpoint expected;
            if (fixture!=null)
            {
                expected=PortableSaves.Read(fixture);
                await Press("TitleLoad");
                var entry=Find<LineEdit>("ExchangeFolder");
                entry.Text=fixture;
                entry.EmitSignal(LineEdit.SignalName.TextSubmitted,fixture);
                Check(!Find<Button>("ImportSlot").Disabled,"The title load browser recognizes the reference save.");
                await Press("ImportSlot");
            }
            else if (german)
            {
                var manual=NativeSave.InitialCheckpoint();
                manual=manual with {Inventory=manual.Inventory! with {Gold=25}};
                NativeSaveSlots.Export(manual,PortableSaves.Folder);
                var quick=NativeSave.InitialCheckpoint();
                quick=quick with {Inventory=quick.Inventory! with {Gold=33}};
                NativeSaveSlots.SaveQuick(quick,PortableSaves.Folder);
                expected=NativeSave.InitialCheckpoint();
                expected=expected with {Inventory=expected.Inventory! with {Gold=41}};
                NativeSaveSlots.SaveAuto(expected,PortableSaves.Folder);
                await Press("TitleLoad");
                var titleSlots=Find<ItemList>("ExchangeSlots");
                Check(titleSlots.ItemCount==3 &&
                    !titleSlots.GetItemText(0).Contains("29",StringComparison.Ordinal) &&
                    !titleSlots.GetItemText(1).Contains("30",StringComparison.Ordinal) &&
                    titleSlots.GetItemText(2).Contains("01",StringComparison.Ordinal),
                    "Title Load pins localized Quicksave and Autosave above manual Slot 01.");
                await Capture("title-load-"+language);
                KeyState(Key.Escape,true); await Frames(1); KeyState(Key.Escape,false); await Frames();
                await Capture("title-continue-"+language);
                await Press("TitleContinue");
            }
            else
            {
                expected=NativeSave.InitialCheckpoint();
                await Press("TitleNewQuest");
                await Press("CharacterConfirm");
            }
            var game=Find<Expedition>("Expedition");
            var cellar=game.GetChildren().OfType<SubViewport>().First(view=>!view.Disable3D);
            Check((!GodotObject.IsInstanceValid(title) || !title.IsInsideTree()) &&
                !host.GetChildren().OfType<TitleMenu>().Any() &&
                game.MapId==expected.Map && game.Journal.Party.Members.SequenceEqual(expected.Party!) &&
                game.Journal.Inventory.Purse(1).Gold==expected.Inventory!.Gold,
                "The action enters the expected journey and removes the title audio and controls.");
            Check(Mathf.IsEqualApprox(cellar.Scaling3DScale,ExplorerPreferences.Scales[prefs.Scale]) &&
                Mathf.IsEqualApprox(AudioServer.GetBusVolumeDb(bus),Mathf.LinearToDb(.35f)),
                "The game inherits the 3D and music settings from the title.");
            game.Cellar.Look(0,.8f);
            Check(game.Cellar.Pitch==0,"The new journey starts with the title menu's fixed look setting.");

            // Verify returning from Escape menu -> Main menu -> TitleMenu -> creating a custom Female hero cleanly
            game.OpenExplorationMenu();
            await Frames();
            await Press("MenuMainMenu");
            await Press("ConfirmMainMenu");
            await Frames(4);
            var returnedTitle=Find<TitleMenu>("TitleMenu");
            Check(host.GetNodeOrNull("Expedition")==null && host.FindChild("TitleHome",true,false)!=null &&
                returnedTitle.FindChild("TitleAudio",true,false) is ExpeditionAudio backAudio && backAudio.Song==35,
                "Returning to the main menu from Escape cleanly disposes the expedition and restores the title screen and music.");
            await Press("TitleNewQuest");
            await Press("CharacterFemale");
            await Press("CharacterPortrait1");
            string customName=german ? "Kära" : "Lyra";
            Find<LineEdit>("CharacterName").Text=customName;
            await Press("CharacterConfirm");
            await Frames(4);
            var customGame=Find<Expedition>("Expedition");
            var customHero=customGame.Journal.Party.Describe(1);
            Check(!host.GetChildren().OfType<TitleMenu>().Any() &&
                customHero.Name==customName && customHero.Gender=="Female" && customHero.PortraitIndex==38,
                "Starting a new journey applies the chosen custom hero Name, Female gender, and portrait 38.");
            Check(customGame.FindChild("PartyPortrait1",true,false) is Button railPortrait && railPortrait.IsVisibleInTree() &&
                customGame.Journal.MemberPortrait(1,true).EndsWith("portrait_038.png",StringComparison.Ordinal),
                "Party rail renders the chosen custom hero portrait.");
            customGame.OpenMemberSheet(1);
            await Frames();
            var sheetLabels=customGame.FindChildren("*","Label",true,false).OfType<Label>()
                .Where(l=>l.IsVisibleInTree()).Select(l=>l.Text).ToArray();
            Check(sheetLabels.Any(t=>t.Contains(customName,StringComparison.Ordinal)) &&
                sheetLabels.Any(t=>t.Contains(GameText.T("Female"),StringComparison.Ordinal)),
                "Character sheet displays the custom hero name and localized gender.");
            await Capture("character-sheet-"+language);

            string roundtripDir=Path.Combine(Path.GetTempPath(),"ambermoon-title-hero-"+Guid.NewGuid().ToString("N"));
            try
            {
                NativeSave.Export(Checkpoint.Capture(customGame),roundtripDir);
                var reloaded=NativeSave.Import(roundtripDir);
                Check(reloaded.HeroAppearance==new HeroAppearance(customName,"Female",38),
                    "Custom hero appearance round-trips cleanly through native save/load.");
            }
            finally
            {
                if (Directory.Exists(roundtripDir)) Directory.Delete(roundtripDir,true);
            }

            customGame.ShowGameOver("Your party has fallen in battle.");
            await Frames(3);
            Check(customGame.Page=="game-over" && customGame.Sound.Song==Expedition.GameOverSong &&
                Find<Label>("GameOverHeading").Text==(german ? "IHR SEID GESTORBEN" : "YOU HAVE DIED"),
                "Game Over renders in the active language with song 32.");
            await Capture("game-over-"+language);
            await Press("GameOverMainMenu");
            await Frames(4);
            var afterDeathTitle=Find<TitleMenu>("TitleMenu");
            Check(host.GetNodeOrNull("Expedition")==null && host.FindChild("TitleHome",true,false)!=null &&
                afterDeathTitle.FindChild("TitleAudio",true,false) is ExpeditionAudio titleAudio && titleAudio.Song==35,
                "Main menu from Game Over cleanly returns to the title screen and restores title music.");

            GD.Print("PASS title");
            GetTree().Quit();
        }
        catch (Exception e)
        {
            GD.PushError("FAIL title "+e);
            GetTree().Quit(1);
        }
    }
}
