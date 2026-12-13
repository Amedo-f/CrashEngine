using System.Numerics;
using CrashEngine.Runtime.Audio;
using Twinsanity.TwinsanityInterchange.Enumerations;
using Twinsanity.TwinsanityInterchange.Implementations.Base;
using Twinsanity.TwinsanityInterchange.Implementations.PS2;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-28
public sealed partial class RuntimeSounds : Screen.Oleg.IMenuSoundPlayer
{
    public const float DefaultRange = 60f;
    private const float Diagonal = 0.70710677f;

    private sealed class Tracked
    {
        public int Handle;
        public Func<bool> Alive = () => false; // Amedo 2026-12-11
    }

    private readonly Dictionary<PS2AnySound, bool> _loops = new(ReferenceEqualityComparer.Instance); // Amedo 2026-09-30

    private readonly Dictionary<uint, (PS2AnySound Sound, int Refs)> _level = new(); // Amedo 2026-09-29
    private readonly Dictionary<uint, PS2AnySound> _default = new();
    private const int Languages = Constants.CODE_LANG_JPN_SECTION - Constants.CODE_LANG_ENG_SECTION + 1; // Amedo
    private readonly Dictionary<uint, (PS2AnySound Sound, int Refs)>[] _speech = Enumerable.Range(0, Languages).Select(_ => new Dictionary<uint, (PS2AnySound, int)>()).ToArray(); // Amedo
    private readonly Dictionary<uint, PS2AnySound>[] _speechDefault = Enumerable.Range(0, Languages).Select(_ => new Dictionary<uint, PS2AnySound>()).ToArray();

    // Amedo
    public Func<int>? Language { get; set; }
    public Func<ushort, int, PS2AnySound?>? Held { get; set; }
    private readonly List<Tracked> _tracked = new();

    public SoundMixer Mixer { get; }
    public Audio.SoundGroups Groups { get; } // Amedo 2026-10-06
    public Action<string>? Log { get; set; }
    public Func<double>? Clock { get; set; }
    public Func<int>? ReverbKey_22EA78 { get; set; } // Amedo 2026-11-11
    public int Started { get; private set; }
    public int Rejected { get; private set; }

    public RuntimeSounds(PS2AnyTwinsanityRM2? global, PS2AnyTwinsanityRM2 level, SoundMixer mixer)
    {
        Mixer = mixer;
        Groups = new Audio.SoundGroups(mixer); // Amedo 2026-10-06
        foreach (var s in SoundsOf(global)) _default[s.GetID()] = s; // Amedo 2026-09-29
        for (int l = 0; l < Languages; l++)
            foreach (var s in SoundsOf(global, Constants.CODE_LANG_ENG_SECTION + l)) _speechDefault[l][s.GetID()] = s; // Amedo
        AddLevel(level);
    }

    public int LevelCount => _level.Count;
    public int DefaultCount => _default.Count;

    // Amedo 2026-09-29
    private static IEnumerable<PS2AnySound> SoundsOf(PS2AnyTwinsanityRM2? rm, int section = Constants.CODE_SOUND_EFFECTS_SECTION) // Amedo
    {
        var sec = rm?.GetItem<BaseTwinSection>((uint)Constants.LEVEL_CODE_SECTION)
                    ?.GetItem<BaseTwinSection>((uint)section);
        for (int i = 0; sec is not null && i < sec.GetItemsAmount(); i++)
            if (sec.GetItem(i) is PS2AnySound s) yield return s;
    }

    // Amedo 2026-09-29
    public void AddLevel(PS2AnyTwinsanityRM2? rm)
    {
        foreach (var s in SoundsOf(rm))
        {
            uint id = s.GetID();
            if (_default.ContainsKey(id)) continue;
            _level[id] = _level.TryGetValue(id, out var e) ? (e.Sound, e.Refs + 1) : (s, 1);
        }
        for (int l = 0; l < Languages; l++) // Amedo
            foreach (var s in SoundsOf(rm, Constants.CODE_LANG_ENG_SECTION + l))
            {
                uint id = s.GetID();
                var table = _speech[l];
                table[id] = table.TryGetValue(id, out var e) ? (e.Sound, e.Refs + 1) : (s, 1);
            }
    }

    // Amedo 2026-09-29
    public void RemoveLevel(PS2AnyTwinsanityRM2? rm)
    {
        foreach (var s in SoundsOf(rm))
        {
            uint id = s.GetID();
            if (_default.ContainsKey(id) || !_level.TryGetValue(id, out var e)) continue;
            if (e.Refs > 1) _level[id] = (e.Sound, e.Refs - 1);
            else _level.Remove(id);
        }
        for (int l = 0; l < Languages; l++) // Amedo
            foreach (var s in SoundsOf(rm, Constants.CODE_LANG_ENG_SECTION + l))
            {
                uint id = s.GetID();
                var table = _speech[l];
                if (!table.TryGetValue(id, out var e)) continue;
                if (e.Refs > 1) table[id] = (e.Sound, e.Refs - 1);
                else table.Remove(id);
            }
    }

    public PS2AnySound? Sound(ushort id) =>
        _default.TryGetValue(id, out var d) ? d : _level.TryGetValue(id, out var s) ? s.Sound : Speech(id) ?? Held?.Invoke(id, Constants.CODE_SOUND_EFFECTS_SECTION); // Amedo 2026-09-29

    // Amedo
    private PS2AnySound? Speech(ushort id)
    {
        int l = Math.Clamp(Language?.Invoke() ?? 0, 0, Languages - 1);
        return _speechDefault[l].TryGetValue(id, out var d) ? d : _speech[l].TryGetValue(id, out var s) ? s.Sound : Held?.Invoke(id, Constants.CODE_LANG_ENG_SECTION + l);
    }

    public static int BasePitchOf(PS2AnySound s) => (s.FreqFac << 8) | s.UnkFlag;

    public int PlayAt(ushort id, SoundPlace place, float volume, float pitch, string who, Func<bool>? alive = null, int category = 0) // Amedo 2026-12-11
    {
        if (Sound(id) is not { } s) return Miss(id, who);
        int key = ReverbKey_22EA78?.Invoke() ?? 0; // 2026-12-11
        var voice = new SoundVoice(); // 2026-12-11
        bool loops = Loops(s); // Amedo 2026-09-30
        int h = PlaySoundAtPosition_1DEC38(s, id, category, place, key, volume, pitch, ref voice, who, loops ? "looped sample played once, " : "", Audio.SoundMixer.UseNone, repeat: false, log: true); // 2026-12-11
        if (h >= 0 && loops && alive is not null) _tracked.Add(new Tracked { Handle = h, Alive = alive });
        return h;
    }

    // Amedo 2026-09-30
    public bool Loops(PS2AnySound s)
    {
        if (_loops.TryGetValue(s, out bool known)) return known;
        var data = s.Sound;
        int loopStart = 0;
        bool loops = false;
        for (int b = 0; b * 16 + 1 < data.Length; b++)
        {
            int flags = data[b * 16 + 1];
            if ((flags & 4) != 0) loopStart = b;
            if ((flags & 1) == 0) continue;
            loops = (flags & 2) != 0 && loopStart != b;
            break;
        }
        _loops[s] = loops;
        return loops;
    }

    public int Play2D(ushort id, float volume, float pitch, string who, int category = 0) // Amedo 2026-10-06
    {
        if (Sound(id) is not { } s) return Miss(id, who);
        PlaySoundOnVoice_1DF2A8(volume, pitch, BasePitchOf(s), out int v, out int p); // 2026-12-11
        return Begin(s, id, p, v, v, "2D", who, category: category, signed15: true); // Amedo 2026-12-11
    }

    // Amedo 2026-12-03
    public int PlaySoundById_1E5580(ushort id, float volume, float pitch, string who, Func<bool>? alive = null, int category = 0)
    {
        if (Sound(id) is not { } s) return Miss(id, who);
        PlaySoundOnVoice_1DF2A8(volume, pitch, BasePitchOf(s), out int v, out int p); // 2026-12-11
        bool loops = Loops(s);
        int h = Begin(s, id, p, v, v, $"2D{(loops ? ", looped sample played once" : "")}", who, repeat: false, category: category, key: ReverbKey_22EA78?.Invoke() ?? 0, signed15: true); // 2026-12-11
        if (h >= 0 && loops && alive is not null) _tracked.Add(new Tracked { Handle = h, Alive = alive });
        return h;
    }

    public int OutputMode_309AC8 { get; private set; } = 1; // Amedo

    // Amedo 2026-12-11
    public void SetOutputMode_1E6190(int mode) => OutputMode_309AC8 = mode;

    // Amedo
    public void PauseAll_1E5E50() => Mixer.HoldVoices();

    // Amedo
    public void ResumeAll_1E5E70() => Mixer.ReleaseVoices();

    // Amedo
    public void PlaySound_1E5608(object sound, int group)
    {
        if (sound is not PS2AnySound s) return;
        PlaySoundOnVoice_1DF2A8(-1f, -1f, BasePitchOf(s), out int v, out int p); // 2026-12-11
        Begin(s, (ushort)s.GetID(), p, v, v, "2D menu", "menu", category: group, signed15: true); // 2026-12-11
    }

    public void Update()
    {
        UpdateInstanceSounds_1DCFA0(); // 2026-12-11
        for (int i = _tracked.Count - 1; 0 <= i; i--)
        {
            var t = _tracked[i];
            if (!Mixer.Playing(t.Handle)) _tracked.RemoveAt(i); // 2026-12-11
            else if (!t.Alive()) Mixer.Stop(t.Handle);
        }
    }

    public void StopAll()
    {
        _tracked.Clear();
        Mixer.StopAll();
    }

    private int Begin(PS2AnySound s, ushort id, int pitch, int l, int r, string kind, string who, bool repeat = true, int category = 0, int key = 0, int use = Audio.SoundMixer.UseNone, bool signed15 = false) // Amedo 2026-12-11
    {
        int h = Mixer.Start(s.Sound, pitch, l, r, repeat, (int)(Audio.SoundGroups.GroupOf_1E5DF0(category) >> 16), key, (s.Param1 + 0x0D00) & 0xFFFF, use, signed15); // Amedo 2026-12-11
        if (h < 0)
        {
            Rejected++;
            Log?.Invoke($"[sound {Clock?.Invoke() ?? 0:0.00}s] no free voice for 0x{id:X} ({who})");
            return h;
        }
        Started++;
        Log?.Invoke($"[sound {Clock?.Invoke() ?? 0:0.00}s] {kind} 0x{id:X} by {who}: L 0x{l:X4} R 0x{r:X4} pitch 0x{pitch:X4}");
        return h;
    }

    private int Miss(ushort id, string who)
    {
        Rejected++;
        Log?.Invoke($"[sound {Clock?.Invoke() ?? 0:0.00}s] sound 0x{id:X} not in the level or Default ({who})");
        return -1;
    }

    // 2026-12-11
    public static void PlaySoundOnVoice_1DF2A8(float volume, float pitchScale, int basePitch, out int volumeWord, out int pitch)
    {
        float level = 1f;
        if (0f < volume) level = volume;
        volumeWord = GameMath.Trunc(GameMath.Ps2Mul(level, VoiceVolumeScale));
        pitch = ScaledPitch(basePitch, pitchScale);
    }

    // Amedo 2026-12-11
    public struct HeardSound
    {
        public float Left_00, Right_04, Pitch_08, Distance_0C, Angle_10;
    }

    private const float HeardLevel = 0.005f, BehindPitch = 0.01f, ShareOfFront = 0.75f, Behind = 0.25f; // Amedo 2026-12-11
    private const float Pi = 3.1415927f, HalfPi = 1.5707964f, TwoPi = 6.2831855f, ThreePi = 9.424778f, FourPi = 12.566371f; // Amedo 2026-12-11
    private const float AngleToRadians = 9.58738e-05f, QuarterPi = 0.7853982f; // Amedo 2026-12-11

    // Amedo 2026-12-11
    public static int SoundAtPlace_1E0290(float volume, float range, float lastAngle, int pitch, in Vector3 position, int stereo, ref HeardSound heard)
    {
        if (range == 0f) range = DefaultRange;
        float length = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(position.X, position.X), GameMath.Ps2Mul(position.Y, position.Y)),
            GameMath.Ps2Mul(position.Z, position.Z)));
        float level = GameMath.Ps2Sub(volume, GameMath.Ps2Div(length, range));
        heard.Distance_0C = length;
        if (!(HeardLevel < level)) return 0;
        float scale = GameMath.CvtSW(pitch);
        heard.Pitch_08 = scale;
        switch (stereo)
        {
            case 0:
                heard.Right_04 = level;
                if (1f < level) heard.Right_04 = 1f;
                heard.Left_00 = heard.Right_04;
                return 1;
            case 1:
                {
                    float k = GameMath.InvLength_11C030(2.4999998e-09f, position.X, 0f, position.Z);
                    float wx = GameMath.Ps2Mul(position.X, k), wy = GameMath.Ps2Mul(0f, k), wz = GameMath.Ps2Mul(position.Z, k);
                    float alongRight = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(Diagonal, wx), GameMath.Ps2Mul(0f, wy)), GameMath.Ps2Mul(Diagonal, wz));
                    float alongLeft = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(-Diagonal, wx), GameMath.Ps2Mul(0f, wy)), GameMath.Ps2Mul(Diagonal, wz));
                    float right = GameMath.Ps2Mul(GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Add(GameMath.Ps2Mul(alongRight, 0.5f), 0.5f), ShareOfFront), Behind), level);
                    float left = GameMath.Ps2Mul(GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Add(GameMath.Ps2Mul(alongLeft, 0.5f), 0.5f), ShareOfFront), Behind), level);
                    heard.Right_04 = right;
                    heard.Left_00 = left;
                    if (1f < right)
                    {
                        heard.Right_04 = 1f;
                        float spill = GameMath.Ps2Add(left, GameMath.Ps2Sub(right, 1f));
                        heard.Left_00 = spill;
                        if (1f < spill) heard.Left_00 = 1f;
                    }
                    else if (1f < left)
                    {
                        heard.Left_00 = 1f;
                        float spill = GameMath.Ps2Add(right, GameMath.Ps2Sub(left, 1f));
                        heard.Right_04 = spill;
                        if (1f < spill) heard.Right_04 = 1f;
                    }
                    float ahead = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(0f, wx), GameMath.Ps2Mul(0f, wy)), GameMath.Ps2Mul(1f, wz));
                    heard.Pitch_08 = scale;
                    if (ahead < 0f) heard.Pitch_08 = GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Mul(ahead, BehindPitch), scale), scale);
                    return 1;
                }
            case 2:
                {
                    float k = GameMath.InvLength_11C030(2.4999998e-09f, position.X, 0f, position.Z);
                    float wx = GameMath.Ps2Mul(position.X, k), wy = GameMath.Ps2Mul(0f, k), wz = GameMath.Ps2Mul(position.Z, k);
                    float across = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(1f, wx), GameMath.Ps2Mul(0f, wy)), GameMath.Ps2Mul(0f, wz));
                    float ahead = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(0f, wx), GameMath.Ps2Mul(0f, wy)), GameMath.Ps2Mul(1f, wz));
                    int turn = GameMath.Atan2_182918(across, ahead);
                    float angle = GameMath.Ps2Mul(GameMath.CvtSW(turn), AngleToRadians);
                    float wind = 0f;
                    if (Pi <= lastAngle)
                    {
                        wind = TwoPi;
                        lastAngle = GameMath.Ps2Sub(lastAngle, wind);
                    }
                    if (HalfPi < lastAngle && angle < -HalfPi) wind = GameMath.Ps2Add(wind, TwoPi);
                    if (lastAngle < -HalfPi && HalfPi < angle) wind = GameMath.Ps2Sub(wind, TwoPi);
                    angle = GameMath.Ps2Add(angle, wind);
                    if (ThreePi < angle) angle = GameMath.Ps2Sub(angle, FourPi);
                    else if (angle <= -Pi) angle = GameMath.Ps2Add(angle, FourPi);
                    heard.Angle_10 = angle;
                    var (sin, cos) = GameMath.SinCosVu0_2E4C30(GameMath.Ps2Add(GameMath.Ps2Mul(angle, 0.5f), QuarterPi));
                    if (1f < level) level = 1f;
                    heard.Left_00 = GameMath.Ps2Mul(cos, level);
                    heard.Right_04 = GameMath.Ps2Mul(sin, level);
                    return 1;
                }
            default:
                return 1;
        }
    }
}
