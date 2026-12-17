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
                expected=NativeSave.InitialCheckpoint();
                expected=expected with {Inventory=expected.Inventory! with {Gold=41}};
                NativeSaveSlots.Export(expected,PortableSaves.Folder);
                await Press("TitleOptions");
                await Press("TitleBack");
                await Capture("title-continue-"+language);
                await Press("TitleContinue");
            }
            else
            {
                expected=NativeSave.InitialCheckpoint();
                await Press("TitleNewQuest");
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

            // Verify returning from Escape menu -> Main menu -> TitleMenu -> starting a fresh journey cleanly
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
            await Frames(4);
            Check(host.GetNodeOrNull("Expedition")!=null && !host.GetChildren().OfType<TitleMenu>().Any(),
                "Starting a new journey after returning to the main menu works cleanly.");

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
