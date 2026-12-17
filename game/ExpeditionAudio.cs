using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

internal partial class ExpeditionAudio : Node
{
    internal const string MusicBus = "Music", StepsBus = "Footsteps", EffectsBus = "Effects";
    private Dictionary<int,string> _titles = null!;
    private readonly AudioStreamPlayer[] _music = new AudioStreamPlayer[2];
    private AudioStreamPlayer _steps = null!, _effects = null!;
    private readonly Dictionary<string, AudioStreamWav> _foley = new();
    private int _slot, _map, _step;
    private float _fade = 1, _stride;
    private string _ground = "stone", _page = "";
    private bool _flying, _airborne;
    private Vector2 _previous;
    internal int Song { get; private set; }
    internal string Title => _titles.GetValueOrDefault(Song) ?? "";
    internal int StepsPlayed { get; private set; }
    internal float MusicTrimDb { get; init; }

    public override void _Ready()
    {
        _titles = JsonSerializer.Deserialize<Dictionary<int,string>>(FileAccess.GetFileAsString("res://audio/catalog.json"))!;
        _music[0] = Player(MusicBus, 1);
        _music[1] = Player(MusicBus, 1);
        _steps = Player(StepsBus, 3);
        _effects = Player(EffectsBus, 4);
        foreach (var cue in new[] {"stone", "wood", "earth", "sand", "page", "coin", "equip"})
            _foley[cue] = Foley(cue);
    }

    private AudioStreamPlayer Player(string bus, int voices)
    {
        if (AudioServer.GetBusIndex(bus) < 0)
        {
            int idx = AudioServer.BusCount;
            AudioServer.AddBus();
            AudioServer.SetBusName(idx, bus);
            AudioServer.SetBusSend(idx, "Master");
        }
        var player = new AudioStreamPlayer { Bus = bus, MaxPolyphony = voices };
        AddChild(player);
        return player;
    }

    internal void ResetMapMusic() => _map = -1;

    internal void Update(int map, Vector2 feet, string page, bool flying)
    {
        if (map != _map || flying != _flying)
        {
            _map = map;
            _flying = flying;
            _stride = 0;
            _previous = feet;
            if (WorldAtlas.Find(map) is { } place)
            {
                _ground = place.Surface ? (place.World == "Morag" ? "sand" : "earth") :
                    !place.Is3D && place.Environment == "Indoor" ? "wood" : "stone";
                _airborne = place.Surface && flying;
                int cue = _airborne ? 25 : place.Surface ? 14 : place.Song;
                // Zero and 255 retain the previous song in interiors with no cue.
                PlaySong(cue is > 0 and < 255 ? cue : Song is 0 or Expedition.GameOverSong ? 14 : Song);
            }
        }
        if (_page != page) PlayEffect("page");
        _page = page;
        var travel = _previous.DistanceTo(feet);
        _previous = feet;
        if (travel > 1 || page.Length != 0 || _airborne) { _stride = 0; return; }
        // Measure accepted travel in tiles so pushing into a wall stays silent.
        _stride += travel;
        if (_stride < .9f) return;
        _stride %= .9f;
        StepSound();
    }

    internal void StepSound()
    {
        StepsPlayed++;
        _steps.Stream = _foley[_ground];
        _steps.PitchScale = (++_step % 4) switch { 0 => .96f, 1 => 1.05f, 2 => .99f, _ => 1.02f };
        _steps.Play();
    }

    internal void PlayEffect(string key)
    {
        _effects.Stream = _foley[key];
        _effects.Play();
    }

    internal void PlaySong(int id)
    {
        if (id == Song || !_titles.ContainsKey(id)) return;
        var stream = GD.Load<AudioStreamOggVorbis>($"res://audio/song_{id:000}.ogg");
        if (stream == null) return;
        stream.Loop = true;
        _slot = 1 - _slot;
        var incoming = _music[_slot];
        var outgoing = _music[1 - _slot];
        _fade = outgoing.Playing ? 0 : 1;
        incoming.Stream = stream;
        incoming.VolumeDb = MusicTrimDb + (_fade == 1 ? 0 : -60);
        incoming.Play();
        Song = id;
    }

    internal void StopMusic()
    {
        foreach (var player in _music)
        {
            player.Stop();
            player.Stream=null;
        }
        Song=0;
        _fade=1;
    }

    public override void _Process(double delta)
    {
        if (_fade >= 1) return;
        _fade = Math.Min(1, _fade + (float)delta / .45f);
        _music[_slot].VolumeDb = MusicTrimDb + Mathf.LinearToDb(Math.Max(.001f, _fade));
        _music[1 - _slot].VolumeDb = MusicTrimDb + Mathf.LinearToDb(Math.Max(.001f, 1 - _fade));
        if (_fade == 1)
        {
            _music[1 - _slot].Stop();
            _music[1 - _slot].Stream = null;
        }
    }

    // Short, dry heel strikes and interface sounds leave room for the original mono score.
    private static AudioStreamWav Foley(string cue)
    {
        const int rate = 22050;
        int samples = rate * (cue == "coin" ? 280 : 180) / 1000;
        var pcm = new byte[samples * 2];
        var random = new Random(1986);
        float filtered = 0;
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / rate;
            float noise = (float)(random.NextDouble() * 2 - 1);
            filtered += .20f * (noise - filtered);
            float Tone(float hz) => MathF.Sin(Mathf.Tau * hz * t);
            float Decay(float speed) => MathF.Exp(-speed * t);
            float sample = cue switch {
                "wood" => (.20f*Tone(102)+.09f*Tone(196)+.07f*noise)*Decay(42),
                "earth" => (.17f*Tone(71)+.16f*filtered)*Decay(30),
                "sand" => .21f*filtered*Decay(23),
                "page" => .15f*(noise-filtered)*MathF.Sin(Mathf.Pi*i/samples)*Decay(9),
                "coin" => (.09f*Tone(1947)+.07f*Tone(2536)+.06f*Tone(3102))*Decay(21),
                "equip" => (.13f*filtered+.08f*Tone(235))*Decay(33),
                _ => (.18f*Tone(92)+.14f*(noise-filtered))*Decay(53),
            };
            sample *= Math.Min(1, i / 55f) * Math.Min(1, (samples-1-i)/70f);
            short value = (short)(sample*32767);
            pcm[2*i] = (byte)value;
            pcm[2*i+1] = (byte)(value >> 8);
        }
        return new AudioStreamWav { MixRate = rate, Format = AudioStreamWav.FormatEnum.Format16Bits, Data = pcm };
    }
}
