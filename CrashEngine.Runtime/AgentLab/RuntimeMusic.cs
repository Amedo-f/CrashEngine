using System.Numerics;
using CrashEngine.Core;
using CrashEngine.Runtime.Audio;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-28
public sealed class RuntimeMusic
{
    public const int Free = 1, Prepare = 2, Ready = 3, FadeIn = 4, Playing = 5, FadeOut = 6, Silent = 7, Release = 8;

    private static readonly float FadeEpsilon_1E0840 = BitConverter.Int32BitsToSingle(0x3727C5AC); // 2026-12-11
    private static readonly float VolumeUnit_1E0D28 = BitConverter.Int32BitsToSingle(0x467FFC00); // 2026-12-11

    private sealed class Player
    {
        public int State = Free;
        public bool Stereo_01, AutoStart_200, StopAfterFade_400, Loop_800; // 2026-12-11
        public int Category_40; // 2026-12-11
        public int Group => (int)(SoundGroups.GroupOf_1E5DF0(Category_40) >> 16); // 2026-12-11
        public float Time_04, TargetL_08, TargetR_0C, StartL_10, StartR_14, CurL_18, CurR_1C; // 2026-12-11
        public int Id_20 = -1; // 2026-12-11
        public int Left = -1, Right = -1;
        public (byte[] Left, byte[]? Right)? Data; // Amedo 2026-12-11
        public int Pitch, Rate; // Amedo 2026-12-11
        public string Who = ""; // Amedo 2026-12-11
    }

    // Amedo 2026-12-11
    public readonly record struct MusicRequest(uint Word_00, float Volume_04, float Volume2_08, float Time_0C)
    {
        public int Id => (ushort)Word_00;
        public static uint Word(int id, int category, bool autoStart, bool loop) =>
            (ushort)id | (uint)(category & 7) << 16 | (autoStart ? 0x80000u : 0u) | (loop ? 0x100000u : 0u);
    }

    private readonly SoundMixer _mixer;
    private readonly MusicBank? _music;
    private readonly MusicBank? _speech;
    private readonly Player[] _players = [new(), new(), new()];
    private readonly Player?[] _slot_00 = new Player?[4]; // 2026-12-11
    private readonly Player?[] _alt_10 = new Player?[4]; // 2026-12-11
    private readonly bool[] _pendingFlag_30A910 = new bool[4]; // 2026-12-11
    private readonly MusicRequest[] _pending_3D6B50 = new MusicRequest[4]; // 2026-12-11
    private readonly string[] _pendingWho = ["", "", "", ""]; // Amedo 2026-12-11

    public Action<string>? Log { get; set; }
    public Action<string, int, string>? Unimplemented { get; set; }
    public Func<double>? Clock { get; set; }
    public bool Available => _music is not null;
    public RuntimeSounds? Listener { get; set; } // Amedo

    // Amedo
    public const int EmitterCount = 32;

    private sealed class Emitter
    {
        public Func<bool> Gone = () => true;
        public Func<RuntimeSounds.SoundPlace> Place = () => default; // 2026-12-11
        public uint Bits_04; // 2026-12-11
        public Player? Player_08; // 2026-12-11
        public float Distance_0C, Radius_10, Volume_14, Angle_18; // 2026-12-11
        public string Who = "";

        public int Id => (ushort)Bits_04; // 2026-12-11
        public bool Playing => (Bits_04 & PlayingBit) != 0; // 2026-12-11
        public bool Loop => (Bits_04 & LoopBit) != 0; // 2026-12-11
        public bool Stereo => (Bits_04 & StereoBit) != 0; // 2026-12-11
    }

    private const uint PlayingBit = 0x10000, LoopBit = 0x20000, StereoBit = 0x40000; // Amedo 2026-12-11
    private const float EmitterHeard = 0.001f; // Amedo 2026-12-11

    private readonly Emitter?[] _emitters = new Emitter?[EmitterCount];
    private readonly bool[] _emitterUsed = new bool[EmitterCount]; // Amedo 2026-12-11
    private readonly Stack<int> _freeEmitters = new(Enumerable.Range(0, EmitterCount).Reverse());
    public int EmitterUsed => EmitterCount - _freeEmitters.Count;

    public string DescribeEmitters() => EmitterUsed == 0 ? "emitters: -" : "emitters: " + string.Join(", ",
        _emitters.Select((e, i) => (e, i)).Where(x => x.e is not null && _emitterUsed[x.i]).Select(x => x.e!.Playing && x.e.Player_08 is { } p
            ? $"{x.i}: track {x.e.Id} at {x.e.Distance_0C:0.0}u {_mixer.Describe(p.Left)}{(p.Stereo_01 ? " / " + _mixer.Describe(p.Right) : "")}"
            : $"{x.i}: track {x.e.Id} at {x.e.Distance_0C:0.0}u silent")); // 2026-12-11

    public RuntimeMusic(SoundMixer mixer, string? crash6Directory, string discLanguage = PlaySettings.AmericanLanguage) // Amedo
    {
        _mixer = mixer;
        if (crash6Directory is null) return;
        _music = MusicBank.Open(crash6Directory, "MUSIC");
        _speech = MusicBank.Open(crash6Directory, discLanguage.ToUpperInvariant()); // Amedo
    }

    public static float ChannelZeroVolume(int id) => id switch
    {
        0x1D or 0x1E or 0x23 or 0x36 or 0x37 or 0x3D => 1f,
        0x3B => 0.8f,
        _ => 0.75f,
    };

    private Player? SlotPlayer(int channel) => _slot_00[channel] ?? _alt_10[channel]; // 2026-12-11

    public string Describe(int channel) =>
        SlotPlayer(channel) is { } p
            ? $"ch{channel}: track {p.Id_20} state {p.State} vol {p.CurL_18:0.00}/{p.CurR_1C:0.00}{(_slot_00[channel] is null ? "" : " (held)")}{(_pendingFlag_30A910[channel] ? $" next {_pending_3D6B50[channel].Id}" : "")}" // Amedo 2026-12-11
            : $"ch{channel}: -";

    // Amedo 2026-10-04
    public int GoldenTrack { get; set; } = -1;
    public float GoldenVolume { get; set; } = 0.75f;
    public Func<bool>? GoldenInvincible { get; set; }
    private (int Id, float Volume, float Volume2, float Time, string Who, bool AutoStart, bool Loop) _goldenSave = (0, 0.75f, 0.75f, 0.2f, "golden save", true, true); // Amedo 2026-12-11
    private bool _goldenBypass;

    private bool GoldenPlaying => GoldenTrack >= 0 && SlotPlayer(0) is { } c && c.Id_20 == GoldenTrack; // Amedo 2026-12-11

    // Amedo 2026-10-04
    public void GoldenStart_269818()
    {
        if (GoldenTrack < 0 || _music is null || GoldenPlaying) return;
        if (SlotPlayer(0) is { } cur) // Amedo 2026-12-11
        {
            _goldenSave = (cur.Id_20, cur.TargetL_08, cur.TargetR_0C, 0.2f, "golden save", true, true); // Amedo 2026-12-11
            StopMusic_1E68D0(cur); // Amedo 2026-12-11
            _slot_00[0] = _alt_10[0] = null; // Amedo 2026-12-11
        }
        _goldenBypass = true;
        Begin(0, GoldenTrack, GoldenVolume, GoldenVolume, 0.2f, "golden Aku Aku");
        _goldenBypass = false;
    }

    // Amedo 2026-10-04
    public void GoldenEnd_269890()
    {
        if (!GoldenPlaying) return;
        var s = _goldenSave;
        _goldenBypass = true;
        Begin(0, s.Id, s.Volume, s.Volume2, s.Time, "after golden Aku Aku", s.AutoStart, s.Loop); // Amedo 2026-12-11
        _goldenBypass = false;
    }

    public bool Begin(int channel, int id, float volume, float volume2, float time, string who = "", bool autoStart = true, bool loop = true, int? category = null) // Amedo 2026-10-06
    {
        if (_music is null || channel is < 0 or > 3) return false;
        if (channel == 0 && !_goldenBypass && GoldenPlaying && id != GoldenTrack && GoldenInvincible?.Invoke() == true) // Amedo 2026-10-04
        {
            _goldenSave = (id, volume, volume2, time, $"{who} (after golden)", autoStart, loop); // Amedo 2026-12-11
            Log?.Invoke($"[music {Clock?.Invoke() ?? 0:0.00}s] track {id} by {who} saved for after the golden Aku Aku");
            return true;
        }
        uint word = MusicRequest.Word(id, category ?? (channel is 2 or 3 ? 0 : 2), autoStart, loop); // Amedo 2026-12-11
        return PlayMusicRequest_1DD860(channel, new MusicRequest(word, volume, volume2, time), who); // Amedo 2026-12-11
    }

    // 2026-12-11
    public bool PlayMusicRequest_1DD860(int channel, in MusicRequest request, string who = "")
    {
        if (_music is null || channel is < 0 or > 3) return false; // Amedo 2026-12-11
        var cur = SlotPlayer(channel);
        Player? free = null;
        foreach (var p in _players)
            if (p.State == Free) { free = p; break; }
        var req = request;
        if (channel == 0)
        {
            int id = req.Id;
            if (id is 7 or 0x1E) req = req with { Time_0C = 0f };
            else req = req with { Time_0C = (ushort)(id - 0x3D) < 2 ? 1f : 3f };
        }
        Player? target;
        if (cur is null)
        {
            target = free ?? TakeMusicPlayer_1DE430(0f);
            if (channel == 0) req = req with { Time_0C = req.Id == 0x1B ? 1f : 0f };
            if (target is null) return false;
        }
        else if (cur.Id_20 == req.Id)
        {
            FadeMusicTo_1E66A0(cur, req.Volume_04, req.Volume2_08, req.Time_0C);
            return true;
        }
        else if (channel == 1)
        {
            StopMusic_1E68D0(cur);
            target = cur;
        }
        else if (channel is 0 or 2)
        {
            FadeMusicOut_1E6490(cur, true, req.Time_0C);
            if (free is null)
            {
                _pendingFlag_30A910[channel] = true;
                _pending_3D6B50[channel] = request;
                _pendingWho[channel] = $"{who} ch{channel}"; // Amedo 2026-12-11
                Log?.Invoke($"[music {Clock?.Invoke() ?? 0:0.00}s] track {request.Id} by {who} waits for channel {channel}"); // Amedo 2026-12-11
                return false;
            }
            target = free;
        }
        else
        {
            if (free is null) return false;
            target = free;
        }
        if ((req.Word_00 & 0x80000) != 0)
        {
            _slot_00[channel] = null;
            _alt_10[channel] = target;
        }
        else
        {
            _slot_00[channel] = target;
            _alt_10[channel] = null;
        }
        StartMusic_1E0968(target, req, $"{who} ch{channel}");
        return true;
    }

    // 2026-12-11
    public bool End_1E5290(int channel, float time)
    {
        if (channel is < 0 or > 3 || SlotPlayer(channel) is not { } p) return false; // Amedo 2026-12-11
        FadeMusicOut_1E6490(p, true, time);
        return true;
    }

    // 2026-12-11
    public bool IsReady_1E52D8(int channel) => channel is >= 0 and <= 3 && _slot_00[channel] is { State: Ready };

    // 2026-12-11
    public bool IsPlaying_1E5310(int channel) => channel is >= 0 and <= 3 && _alt_10[channel] is { State: >= Ready and <= Silent };

    // 2026-12-11
    public bool Play_1E5220(int channel, float volume, float volume2, float time)
    {
        if (channel is < 0 or > 3 || SlotPlayer(channel) is not { } p) return false; // Amedo 2026-12-11
        if (_slot_00[channel] is null) return true;
        if (p.State != Ready) return false;
        _alt_10[channel] = p;
        _slot_00[channel] = null;
        PlayMusic_1E6830(p, volume, volume2, time);
        return true;
    }

    public void Update(float dt, bool paused = false)
    {
        if (!paused) UpdateEmitters_1DDCF8(); // Amedo
        UpdatePlayingSounds_1DD640(paused, dt); // Amedo 2026-12-11
    }

    // 2026-12-11
    private void UpdatePlayingSounds_1DD640(bool paused, float dt)
    {
        foreach (var p in _players)
            if (p.State != Free) UpdateMusic_1E0FA0(p, paused, dt);
        for (int ch = 0; ch < 4; ch++)
        {
            if (SlotPlayer(ch) is { State: Free })
            {
                _slot_00[ch] = null;
                _alt_10[ch] = null;
            }
            if (!_pendingFlag_30A910[ch] || SlotPlayer(ch) is not null) continue;
            Player? target = null;
            foreach (var p in _players)
                if (p.State == Free) { target = p; break; }
            target ??= TakeMusicPlayer_1DE430(0f);
            _slot_00[ch] = null;
            _alt_10[ch] = target;
            if (target is not null) StartMusic_1E0968(target, _pending_3D6B50[ch], _pendingWho[ch]); // Amedo 2026-12-11
            else Unimplemented?.Invoke("music", 0x1DE430, $"no stream player for track {_pending_3D6B50[ch].Id}, dropped"); // Amedo 2026-12-11
            _pendingFlag_30A910[ch] = false;
        }
    }

    // 2026-12-11
    public void ReleaseChannels_1DFDD0()
    {
        for (int ch = 0; ch < 4; ch++)
        {
            if (SlotPlayer(ch) is not { } p) continue;
            p.State = Release;
            while (UpdateMusic_1E0FA0(p, false, 0f)) { }
            _slot_00[ch] = null;
            _alt_10[ch] = null;
        }
    }

    public void StopAll()
    {
        StopEmitters_1DE280(); // Amedo
        foreach (var p in _players) StopMusic_1E68D0(p); // Amedo 2026-12-11
        Array.Clear(_slot_00); // Amedo 2026-12-11
        Array.Clear(_alt_10); // Amedo 2026-12-11
        Array.Clear(_pendingFlag_30A910); // Amedo 2026-12-11
    }

    // Amedo
    private MusicBank BankFor(int id) => _music!.Get(id) is { Type: 2 } && _speech is not null ? _speech : _music!; // Amedo 2026-12-11

    // Amedo
    private int TrackType(int id)
    {
        if (_music is null) return -1;
        return BankFor(id).Get(id)?.Type ?? -1; // Amedo 2026-12-11
    }

    // Amedo
    public bool AddEmitter_1DDB10(Func<bool> gone, Func<RuntimeSounds.SoundPlace> place, int id, float volume, float volume2, float radius, bool loop, string who) // 2026-12-11
    {
        if (_music is null) return false;
        if (_freeEmitters.Count == 0)
        {
            Log?.Invoke($"[music {Clock?.Invoke() ?? 0:0.00}s] emitter pool full, track {id} by {who} dropped (0x1DDB10)");
            return false;
        }
        int slot = _freeEmitters.Pop();
        var e = _emitters[slot] ??= new Emitter(); // 2026-12-11
        e.Gone = gone;
        e.Place = place;
        e.Who = who;
        e.Player_08 = null; // 2026-12-11
        e.Distance_0C = 0f;
        e.Bits_04 = (e.Bits_04 & 0xFFFF0000u & ~PlayingBit & ~LoopBit) | (ushort)id | (loop ? LoopBit : 0u);
        e.Radius_10 = radius;
        e.Volume_14 = GameMath.Ps2Mul(GameMath.Ps2Add(volume, volume2), 0.5f);
        e.Angle_18 = 0f;
        e.Bits_04 = (e.Bits_04 & ~StereoBit) | (TrackType(id) == 1 ? StereoBit : 0u);
        _emitterUsed[slot] = true; // 2026-12-11
        Log?.Invoke($"[music {Clock?.Invoke() ?? 0:0.00}s] emitter {slot} track {id} by {who}: vol {e.Volume_14:0.###} radius {radius:0.##}{(e.Stereo ? " (stereo, no pan)" : "")}{(loop ? " loop" : "")} (0x1DDB10)");
        return true;
    }

    // 2026-12-11
    private void UpdateEmitters_1DDCF8()
    {
        if (EmitterUsed == 0 || Listener is not { } listener) return;
        var view = listener.ListenerViewOrIdentity();
        var home = listener.HomeChunk;
        int frame = listener.FrameNow;
        var heard = new RuntimeSounds.HeardSound(); // Amedo 2026-12-11
        uint request = 0; // Amedo 2026-12-11
        for (int i = 0; i < EmitterCount; i++)
        {
            if (!_emitterUsed[i] || _emitters[i] is not { } e) continue; // 2026-12-11
            if (e.Gone())
            {
                _emitterUsed[i] = false; // 2026-12-11
                _freeEmitters.Push(i);
                continue;
            }
            int audible = HearEmitter_1DDCF8(e.Place(), e.Stereo, e.Volume_14, e.Radius_10, ref e.Distance_0C, ref e.Angle_18, view, home, frame,
                listener.OutputMode_309AC8, ref heard, ref request);
            if (e.Playing)
            {
                if (audible == 0)
                {
                    if (e.Player_08 is { } p) p.State = Release;
                    e.Player_08 = null;
                    e.Bits_04 &= ~PlayingBit;
                    Log?.Invoke($"[music {Clock?.Invoke() ?? 0:0.00}s] emitter {i} track {e.Id} out of range at {e.Distance_0C:0.0}u");
                }
                else if (e.Player_08 is { } p)
                {
                    SetMusicVolume_1E0D28(p, heard.Left_00, heard.Right_04);
                    SetPitch_1E66E8(p, heard.Pitch_08);
                }
                continue;
            }
            if (audible == 0) continue;
            Player? player = null;
            foreach (var p in _players)
                if (p.State == Free) { player = p; break; }
            player ??= TakeMusicPlayer_1DE430(heard.Distance_0C);
            if (player is null) continue;
            StartMusic_1E0968(player, new MusicRequest(EmitterRequest_1DDCF8(request, e.Bits_04), heard.Left_00, heard.Right_04, 0f), $"{e.Who} emitter {i} at {e.Distance_0C:0.0}u");
            e.Player_08 = player;
            e.Bits_04 |= PlayingBit;
            SetPitch_1E66E8(player, heard.Pitch_08);
        }
    }

    // 2026-12-11
    public static uint EmitterRequest_1DDCF8(uint request, uint bits) =>
        (request & 0xFFE00000u) | (ushort)bits | 0x80000u | ((bits & LoopBit) != 0 ? 0x100000u : 0u);

    // 2026-12-11
    public static int HearEmitter_1DDCF8(in RuntimeSounds.SoundPlace place, bool stereo, float volume, float radius, ref float distance, ref float angle,
        in Matrix4x4 view, WorldChunk? home, int frame, int outputMode, ref RuntimeSounds.HeardSound heard, ref uint request)
    {
        if (!RuntimeSounds.ChunkToListener_1DCEB0(place.Chunk_A0, frame, home, view, out var toView)) return 0;
        int audible = 0;
        var at = RuntimeSounds.Heard(toView, place.Position);
        request = BitConverter.SingleToUInt32Bits(place.Position.X);
        if (stereo)
        {
            float dist = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(at.X, at.X), GameMath.Ps2Mul(at.Y, at.Y)), GameMath.Ps2Mul(at.Z, at.Z)));
            heard.Distance_0C = dist;
            float level = GameMath.Ps2Sub(volume, GameMath.Ps2Div(dist, RuntimeSounds.DefaultRange));
            if (EmitterHeard < level)
            {
                heard.Right_04 = level;
                heard.Pitch_08 = 1f;
                if (1f < level) heard.Right_04 = 1f;
                heard.Left_00 = heard.Right_04;
                audible = 1;
            }
        }
        else audible = RuntimeSounds.SoundAtPlace_1E0290(volume, radius, angle, 1, at, outputMode, ref heard);
        distance = heard.Distance_0C;
        angle = heard.Angle_10;
        return audible;
    }

    // 2026-12-11
    public void StopEmitters_1DE280()
    {
        for (int i = 0; i < EmitterCount; i++)
        {
            if (!_emitterUsed[i] || _emitters[i] is not { } e) continue; // 2026-12-11
            if (e.Playing)
            {
                if (e.Player_08 is { } p) StopMusic_1E68D0(p);
                e.Player_08 = null;
                e.Bits_04 &= ~PlayingBit;
            }
            _emitterUsed[i] = false;
        }
        _freeEmitters.Clear();
        for (int i = EmitterCount - 1; 0 <= i; i--) _freeEmitters.Push(i);
    }

    // 2026-12-11
    public void ApplyOutputMode_1E6190()
    {
        foreach (var p in _players)
            if (p.State != Free) SetMusicVolume_1E0D28(p, p.CurL_18, p.CurR_1C);
    }

    // 2026-12-11
    private void SetMusicVolume_1E0D28(Player p, float l, float r)
    {
        int vl = VolumeWord_1E0D28(l), vr = VolumeWord_1E0D28(r);
        if (!p.Stereo_01) _mixer.SetVolume(p.Left, vl, vr);
        else if ((Listener?.OutputMode_309AC8 ?? 1) == 0)
        {
            _mixer.SetVolume(p.Left, vl, vr);
            _mixer.SetVolume(p.Right, vl, vr);
        }
        else
        {
            _mixer.SetVolume(p.Left, vl, 0);
            _mixer.SetVolume(p.Right, 0, vr);
        }
    }

    // 2026-12-11
    private static int VolumeWord_1E0D28(float x)
    {
        int v = GameMath.Trunc(GameMath.Ps2Mul(x, VolumeUnit_1E0D28));
        return (short)(-1 < v ? v : v + 0x7FFF);
    }

    // Amedo
    private void SetPitch_1E66E8(Player p, float pitch)
    {
        p.Rate = (int)(pitch * p.Pitch); // Amedo 2026-12-11
        if (p.Left < 0) return; // Amedo 2026-12-11
        _mixer.SetPitch(p.Left, p.Rate);
        if (p.Stereo_01) _mixer.SetPitch(p.Right, p.Rate);
    }

    // 2026-12-11
    private void StartMusic_1E0968(Player p, in MusicRequest req, string who)
    {
        var bank = BankFor(req.Id); // Amedo 2026-12-11
        p.Id_20 = req.Id;
        p.Who = who; // Amedo 2026-12-11
        if (bank.Get(req.Id) is not { } track || bank.Load(req.Id) is not { } data) // Amedo
        {
            Log?.Invoke($"[music {Clock?.Invoke() ?? 0:0.00}s] track {req.Id} empty in {bank.Name}");
            p.State = Free;
            return;
        }
        if (track.Type == 0) p.Stereo_01 = false;
        else if (track.Type == 1) p.Stereo_01 = true;
        int pitch = (track.SampleRate << 12) / 48000; // Amedo
        if (bank.HeaderRate(req.Id) is > 0 and var rate) pitch = (int)(((ulong)(uint)(rate << 12) * 0x057619F1UL) >> 42); // Amedo 2026-09-29
        if (p.Left >= 0) _mixer.Stop(p.Left); // Amedo 2026-12-11
        if (p.Right >= 0) _mixer.Stop(p.Right); // Amedo 2026-12-11
        p.Left = p.Right = -1; // Amedo 2026-12-11
        p.Data = data; // Amedo 2026-12-11
        p.Pitch = p.Rate = pitch; // Amedo 2026-12-11
        p.Category_40 = (int)((req.Word_00 >> 16) & 7);
        p.Loop_800 = (req.Word_00 & 0x100000) != 0;
        p.TargetL_08 = req.Volume_04;
        p.TargetR_0C = req.Volume2_08;
        p.Time_04 = req.Time_0C;
        p.AutoStart_200 = (req.Word_00 & 0x80000) != 0;
        p.State = Prepare;
        Log?.Invoke($"[music {Clock?.Invoke() ?? 0:0.00}s] start track {req.Id} ({bank.Name}, {(data.Right is null ? "mono" : "stereo")} {Hz(bank, req.Id, track)} Hz) " + // Amedo 2026-12-11
                    $"vol {req.Volume_04:0.###} fade {req.Time_0C:0.##}s by {who}, group {p.Group}{(p.AutoStart_200 ? "" : " (held)")}"); // Amedo 2026-12-11
    }

    // Amedo 2026-09-29
    private static int Hz(MusicBank bank, int id, MusicBank.Track track) => bank.HeaderRate(id) is > 0 and var rate ? rate : track.SampleRate;

    // 2026-12-11
    private bool UpdateMusic_1E0FA0(Player p, bool paused, float dt)
    {
        switch (p.State)
        {
            case Prepare:
                if (paused) break;
                if (p.AutoStart_200) PlayMusic_1E6830(p, p.TargetL_08, p.TargetR_0C, p.Time_04);
                else p.State = Ready;
                break;
            case FadeIn:
                p.State = FadeMusic_1E0840(p, dt) ? Playing : FadeIn;
                break;
            case Playing:
                if (!_mixer.Playing(p.Left)) // Amedo 2026-12-11
                {
                    p.State = Release;
                    break;
                }
                if (p.CurL_18 == p.TargetL_08 && p.CurR_1C == p.TargetR_0C) break;
                FadeMusic_1E0840(p, dt);
                break;
            case FadeOut:
                if (FadeMusic_1E0840(p, dt)) p.State = p.StopAfterFade_400 ? Release : Silent;
                else p.State = FadeOut;
                break;
            case Release:
                StopMusic_1E68D0(p);
                break;
        }
        return p.State != Free;
    }

    // 2026-12-11
    private bool FadeMusic_1E0840(Player p, float dt)
    {
        bool doneL = false, doneR = false;
        if (p.Time_04 < FadeEpsilon_1E0840)
        {
            doneL = doneR = true;
            p.CurL_18 = p.TargetL_08;
            p.CurR_1C = p.TargetR_0C;
        }
        else
        {
            float k = GameMath.Ps2Div(dt, p.Time_04);
            float stepL = GameMath.Ps2Mul(GameMath.Ps2Sub(p.TargetL_08, p.StartL_10), k);
            float stepR = GameMath.Ps2Mul(GameMath.Ps2Sub(p.TargetR_0C, p.StartR_14), k);
            p.CurL_18 = GameMath.Ps2Add(p.CurL_18, stepL);
            p.CurR_1C = GameMath.Ps2Add(p.CurR_1C, stepR);
            if (p.StartL_10 < p.TargetL_08 ? p.TargetL_08 <= p.CurL_18 : p.CurL_18 <= p.TargetL_08)
            {
                p.CurL_18 = p.TargetL_08;
                doneL = true;
            }
            if (p.StartR_14 < p.TargetR_0C ? p.TargetR_0C <= p.CurR_1C : p.CurR_1C <= p.TargetR_0C)
            {
                p.CurR_1C = p.TargetR_0C;
                doneR = true;
            }
        }
        SetMusicVolume_1E0D28(p, p.CurL_18, p.CurR_1C);
        return doneL && doneR;
    }

    // 2026-12-11
    private void PlayMusic_1E6830(Player p, float volume, float volume2, float time)
    {
        p.CurL_18 = 0f;
        p.Time_04 = time;
        p.CurR_1C = 0f;
        p.TargetL_08 = volume;
        p.TargetR_0C = volume2;
        p.StartL_10 = p.CurL_18;
        p.StartR_14 = p.CurL_18;
        if (p.Data is { } data) // Amedo 2026-12-11
        {
            (p.Left, p.Right) = _mixer.StartStream(data.Left, data.Right, p.Rate, 0, 0, p.Loop_800, p.Group);
            p.Data = null;
            if (p.Left < 0)
            {
                Log?.Invoke($"[music {Clock?.Invoke() ?? 0:0.00}s] no free voice for track {p.Id_20}");
                p.State = Free;
                return;
            }
            if (!p.AutoStart_200) Log?.Invoke($"[music {Clock?.Invoke() ?? 0:0.00}s] play ready track {p.Id_20} vol {volume:0.###}");
        }
        if (time <= p.CurL_18)
        {
            SetMusicVolume_1E0D28(p, volume, volume2);
            p.State = Playing;
        }
        else
        {
            SetMusicVolume_1E0D28(p, p.CurL_18, p.CurL_18);
            p.State = FadeIn;
        }
    }

    // 2026-12-11
    private static void FadeMusicTo_1E66A0(Player p, float volume, float volume2, float time)
    {
        if (p.State == FadeOut) p.State = Playing;
        p.Time_04 = time;
        p.StartR_14 = p.CurR_1C;
        p.TargetL_08 = volume;
        p.TargetR_0C = volume2;
        p.StartL_10 = p.CurL_18;
    }

    // 2026-12-11
    private static void FadeMusicOut_1E6490(Player p, bool stop, float time)
    {
        p.Time_04 = time < 0.3f ? 0.3f : time;
        p.State = FadeOut;
        p.StopAfterFade_400 = stop;
        p.StartL_10 = p.CurL_18;
        p.StartR_14 = p.CurR_1C;
        p.TargetL_08 = 0f;
        p.TargetR_0C = 0f;
    }

    // 2026-12-11
    private Player? TakeMusicPlayer_1DE430(float distance)
    {
        Player? victim = null;
        Emitter? far = null;
        float best = 0f;
        for (int i = 0; i < EmitterCount; i++) // 2026-12-11
            if (_emitterUsed[i] && _emitters[i] is { Playing: true } e && distance < e.Distance_0C && best < e.Distance_0C) { best = e.Distance_0C; far = e; }
        if (far is not null)
        {
            victim = far.Player_08;
            if (victim is not null) StopMusic_1E68D0(victim); // Amedo
            far.Player_08 = null; // 2026-12-11
            far.Bits_04 &= ~PlayingBit; // 2026-12-11
        }
        if (victim is null)
            foreach (var p in _players)
                if (p.State == Release || (p.State == FadeOut && p.StopAfterFade_400)) { StopMusic_1E68D0(p); victim = p; }
        if (victim is null && (_slot_00[2] ?? _alt_10[2]) is { } ambience) { victim = ambience; StopMusic_1E68D0(ambience); }
        for (int ch = 0; ch < 4; ch++)
            if (ReferenceEquals(SlotPlayer(ch), victim)) _slot_00[ch] = _alt_10[ch] = null;
        if (victim is not null) Log?.Invoke($"[music {Clock?.Invoke() ?? 0:0.00}s] stole stream player (track {victim.Id_20}) (0x1DE430)"); // Amedo
        return victim;
    }

    // 2026-12-11
    private void StopMusic_1E68D0(Player p)
    {
        if (p.Left >= 0) _mixer.Stop(p.Left); // Amedo
        if (p.Right >= 0) _mixer.Stop(p.Right); // Amedo
        p.Left = p.Right = -1; // Amedo
        p.Data = null; // Amedo 2026-12-11
        p.State = Free;
    }
}
