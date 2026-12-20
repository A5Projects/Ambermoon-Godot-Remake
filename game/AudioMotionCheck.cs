using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    private async Task CheckAudioMotion()
    {
        var sound = _game.Sound;
        Check(sound.Song == 31,"The house starts its recorded song 31");
        for (int id=1; id<=35; id++)
        {
            var song = GD.Load<AudioStreamOggVorbis>($"res://audio/song_{id:000}.ogg");
            Check(song != null && song.GetLength() > 1,$"Soundtrack {id} decodes");
        }
        _game.ToggleTown(); await Frames(2);
        Check(sound.Song == 5,"Spannenberg uses its recorded song 5");
        var town = _game.Town!;
        var start = new Vector2(9.32f,18.75f);
        Check(town.RestorePose(start,0,0),"Place the camera next to the stone facade on the west street");
        await Frames(5);
        await Tap(Key.F10);
        Check(_game.Page == "options","F10 opens the options page");
        ClickButton("Sound");
        var sliders = _game.FindChildren("*","HSlider",true,false).OfType<HSlider>().Where(s=>s.IsVisibleInTree()).ToArray();
        Check(sliders.Length == 4,"Master, music, effect and footstep levels");
        var volumes = sliders.Select(s=>s.Value).ToArray();
        await Capture("sound-options");
        try
        {
            sliders[1].Value = 0;
            sliders[2].Value = .35;
            sliders[3].Value = .8;
            var channels=new[]{ExpeditionAudio.MusicBus,ExpeditionAudio.EffectsBus,ExpeditionAudio.StepsBus}
                .Select(bus=>AudioServer.GetBusIndex(bus)).ToArray();
            var levels=channels.Select(bus=>AudioServer.GetBusVolumeDb(bus)).ToArray();
            int master=AudioServer.GetBusIndex("Master");
            sliders[0].Value = 0;
            Check(AudioServer.IsBusMute(master),"Master at zero silences the entire mix.");
            sliders[0].Value = .43;
            Check(!AudioServer.IsBusMute(master) && Math.Abs(Mathf.DbToLinear(AudioServer.GetBusVolumeDb(master))-.43f)<.001f &&
                channels.Select(bus=>AudioServer.GetBusVolumeDb(bus)).SequenceEqual(levels) &&
                channels.All(bus=>AudioServer.GetBusSend(bus)=="Master"),"Restoring master volume scales all three buses with their balance intact.");
            var again = new ExplorerPreferences("user://playtest-options.cfg");
            Check(Math.Abs(again.Master-.43f)<.001f && again.Music == 0 && Math.Abs(again.Effects-.35f)<.001f && Math.Abs(again.Steps-.8f)<.001f,
                "The whole mix survives a re-read from disk");
            Check(AudioServer.IsBusMute(AudioServer.GetBusIndex(ExpeditionAudio.MusicBus)) &&
                !AudioServer.IsBusMute(AudioServer.GetBusIndex(ExpeditionAudio.EffectsBus)),
                "Muting music leaves effects audible");
            sliders[1].Value = .65;
            foreach (var (bus, action) in new (string,Action)[] {
                (ExpeditionAudio.MusicBus,() => {}),
                (ExpeditionAudio.EffectsBus,() => ClickButton("Hear effect")),
                (ExpeditionAudio.StepsBus,() => ClickButton("Hear footstep")) })
            {
                int idx = AudioServer.GetBusIndex(bus);
                var capture = new AudioEffectCapture { BufferLength = .5f };
                int slot = AudioServer.GetBusEffectCount(idx);
                AudioServer.AddBusEffect(idx,capture);
                try
                {
                    await Frames(4);
                    capture.ClearBuffer();
                    action();
                    bool signal = false;
                    ulong end = Time.GetTicksMsec()+1800;
                    while (!signal && Time.GetTicksMsec()<end)
                    {
                        await Frames(1);
                        int count = capture.GetFramesAvailable();
                        if (count > 0) signal = capture.GetBuffer(count).Any(sample => sample.LengthSquared()>.000001f);
                    }
                    Check(signal,$"{bus} produces non-silent PCM through the game mixer");
                }
                finally { AudioServer.RemoveBusEffect(idx,slot); capture.Dispose(); }
            }
        }
        finally { for (int i=0;i<sliders.Length;i++) sliders[i].Value=volumes[i]; }
        await Tap(Key.Escape);
        Check(_game.Page == "","Escape returns to the street");
        for (int hz=0; hz<2; hz++)
        {
            int fps = hz == 0 ? 60 : 144;
            town.RestorePose(start,0,0);
            float previous = town.Feet.Y;
            for (int frame=0; frame<fps; frame++)
            {
                town.Step(Vector2.Down,0,1.0/fps);
                float step = previous-town.Feet.Y;
                if (Math.Abs(step - FirstPersonWalk.WalkSpeed/fps) > .00003f)
                    throw new InvalidOperationException($"Camera displacement {step} at {fps} fps, frame {frame}");
                previous = town.Feet.Y;
            }
            Check(Math.Abs(town.Feet.Y - (start.Y - FirstPersonWalk.WalkSpeed)) < .0003f,
                $"Every displayed pose advances at {fps} Hz and covers 2.4 tiles in a second");
        }
        town.RestorePose(start,0,0);
        await Frames(6);
        int stepCount = sound.StepsPlayed;
        var intervals = new List<double>();
        KeyState(Key.W,true);
        try
        {
            ulong last = Time.GetTicksUsec();
            Vector2 previous = town.Feet;
            float travel = 0;
            while (travel < 2.15f)
            {
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                ulong now = Time.GetTicksUsec();
                intervals.Add((now-last)/1000d);
                last = now;
                float d = previous.DistanceTo(town.Feet);
                if (d == 0 && intervals.Count > 1) throw new InvalidOperationException("Repeated walking camera pose on a presented frame");
                previous = town.Feet;
                travel += d;
            }
        }
        finally { KeyState(Key.W,false); }
        Check(sound.StepsPlayed > stepCount,"Accepted WASD movement sounds footsteps");
        var sorted = intervals.Skip(1).OrderBy(d=>d).ToArray();
        GD.Print($"West street presented {sorted.Length} moving frames; median {sorted[sorted.Length/2]:0.00} ms; p95 {sorted[(int)((sorted.Length-1)*.95)]:0.00} ms.");
        _game.ToggleTown(); await Frames(2);
        House.RestorePose(new(2,3),3);
        await Tap(Key.A);
        Check(_game.Below && sound.Song == 18,"Descending the stairs selects the cellar's song 18");
        await AcknowledgeCellarArrival();
        foreach (var (map,track) in new[]{ (264,9), (287,2), (156,14), (157,14), (258,31) })
        {
            Check(_game.GoTo(map),$"Enter map {map} through the normal transfer service");
            await Frames(3);
            Check(sound.Song == track,$"Map {map} selects original walking cue {track}");
            if (map == 156)
            {
                _game.ExecuteCommand("fly 1");
                await Frames(2);
                Check(sound.Song == 25,"Flight selects Chicken soup on the world surface");
                _game.ExecuteCommand("fly 0");
                await Frames(2);
                Check(sound.Song == 14,"Landing restores the world walking tune");
            }
        }

        void ClickButton(string name)
        {
            var button = _game.FindChildren("*","Button",true,false).OfType<Button>()
                .Single(c => c.Text == name && c.IsVisibleInTree());
            button.EmitSignal(BaseButton.SignalName.Pressed);
        }
    }
}
