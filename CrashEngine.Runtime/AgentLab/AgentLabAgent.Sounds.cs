using System.Numerics;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-28
public sealed partial class AgentLabAgent
{
    private float RandomSpread(float range) => World.Rng.GetRandFloat__18C130(range); // Amedo

    // Amedo 2026-09-30
    private Func<bool>? _soundAlive;
    private Func<RuntimeSounds.SoundPlace?>? _soundPosition; // 2026-12-11
    internal bool Released { get; set; }
    private Func<bool> SoundAlive => _soundAlive ??= () => !Destroyed && !Released && Entity.Active;
    private Func<RuntimeSounds.SoundPlace?> SoundPosition => _soundPosition ??= () => SoundAlive() ? SoundPlaceAt(GamePosition) : null; // 2026-12-11
    internal RuntimeSounds.SoundPlace SoundPlaceAt(Vector3 local) => new(ChunkA0, new Vector4(local, 1f)); // Amedo 2026-12-11

    private int RandomIndex(int n) => World.Rng.GetRandom_18C018(n); // Amedo

    private void BeginMusic(IReadOnlyList<uint> a)
    {
        if (World.Music is not { } music) return;
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        int id = (short)RootController().ValueOf(Arg(0)); // 2026-12-14
        uint flags = Arg(1);
        float volume = BitConverter.UInt32BitsToSingle(Arg(2)), time = BitConverter.UInt32BitsToSingle(Arg(3));
        int channel = (int)((flags >> 12) & 7);
        if ((flags & 0x7000) == 0) volume = RuntimeMusic.ChannelZeroVolume(id);
        if (channel == 3)
        {
            music.AddEmitter_1DDB10(() => Destroyed || Released, () => SoundPlaceAt(GamePosition), id, volume, volume, BitConverter.UInt32BitsToSingle(Arg(4)), (flags & 0x8000) != 0, Entity.Name); // Amedo
            return;
        }
        if (channel > 3) return;
        music.Begin(channel, id, volume, volume, time, Entity.Name, loop: (flags & 0x8000) != 0); // Amedo 2026-09-28
    }

    private void EndContextMusic(IReadOnlyList<uint> a) =>
        World.Music?.End_1E5290(1, BitConverter.UInt32BitsToSingle(a.Count > 0 ? a[0] : 0u)); // 2026-12-11

    // Amedo 2026-09-29
    private void EndMusic_224A10(IReadOnlyList<uint> a) =>
        World.Music?.End_1E5290((int)((a.Count > 1 ? a[1] : 0u) & 7), BitConverter.UInt32BitsToSingle(a.Count > 0 ? a[0] : 0u)); // 2026-12-11

    internal void PlaySoundSlot(ushort slot)
    {
        if (World.Sounds is not { } sounds) return;
        ushort id = SoundForSlot(slot);
        if (id == 0xFFFF) return;
        sounds.PlayAt(id, SoundPlaceAt(GamePosition), -1f, -1f, $"{Entity.Name} slot {slot} (0x21E310)", SoundAlive); // Amedo 2026-12-11
    }

    internal ushort SoundForSlot(ushort slot)
    {
        if (slot == 0xFFFF) return 0xFFFF; // Amedo
        var slots = RootController().GameObject?.SoundSlots; // Amedo 2026-10-05
        ushort id = slots is not null && slot < slots.Count ? slots[slot] : (ushort)0xFFFF;
        if (id == 0xFFFF && SoundProxy_23CC18() is { } proxy && slot < proxy.SoundSlots.Count) id = proxy.SoundSlots[slot]; // Amedo
        if (id == 0xFFFF) return 0xFFFF;
        return (ushort)(id & 0x7FFF);
    }

    // Amedo 2026-09-28
    private void DoSound(IReadOnlyList<uint> a)
    {
        var here = SyncedPlacePosition(); // 2026-12-18
        DoSoundPlay(a);
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        if ((Arg(0) & 0x40000) != 0) ShakeCamera(Arg(12), Arg(13), Arg(11), Arg(14), RootPoint(here)); // 2026-12-18
    }

    // Amedo 2026-09-28
    private void ShakeCamera(uint axesXZ, uint axisY, uint strength, uint falloff, Vector3 source)
    {
        float xz = BitConverter.UInt32BitsToSingle(axesXZ), y = BitConverter.UInt32BitsToSingle(axisY);
        float f = BitConverter.UInt32BitsToSingle(falloff);
        if (0.01f < xz || 0.01f < y) World.CameraImpulseAxes?.Invoke(xz, y, xz, f, source);
        else World.CameraImpulse?.Invoke(BitConverter.UInt32BitsToSingle(strength), f, source);
    }

    private void DoSoundPlay(IReadOnlyList<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        uint flags = Arg(0);
        float variable = -1f;
        if ((flags & 0x20000) != 0) variable = MathF.Min(RootController().FloatValueOf(Arg(5)), 5f); // 2026-12-14
        ushort id, slot = 0xFFFF;
        if ((flags & 0x780000) != 0x780000 && TakesPackets) // 2026-12-18
        {
            // Amedo 2026-09-30
            if (!EffectSurface(out var surface, out _)) return;
            int index = (int)((flags >> 19) & 0xF);
            id = surface.GetSurfaceSound_2819C8((uint)index, ref variable); // 2026-12-08
            if ((flags & 0x780000) == 0x180000 && OwnCharacter is not null && surface.Id == 10) DoubleFootprint_137988(); // Amedo 2026-09-30
        }
        else
        {
            int idx = RandomIndex((int)(flags & 0xF));
            uint word = Arg(1 + idx / 2);
            slot = (ushort)((idx & 1) == 0 ? word & 0xFFFF : word >> 16);
            id = SoundForSlot(slot);
        }
        if (id == 0xFFFF) return;
        if (!(Metric < SoundSeenLimit || (flags & 0x801000) != 0)) return; // 2026-12-11
        float level = 1f; // 2026-12-11
        bool hasLevel = false;
        if (0f < variable)
        {
            level = variable;
            hasLevel = true;
        }
        if ((flags & 0x8000) != 0)
        {
            hasLevel = true;
            level += RandomSpread(F(9));
        }
        float scale = 1f;
        bool hasScale = false;
        if ((flags & 0x10000) != 0)
        {
            scale = F(7);
            hasScale = true;
        }
        if ((flags & 0x4000) != 0)
        {
            hasScale = true;
            scale += RandomSpread(F(8));
        }
        if (World.Sounds is not { } sounds) return; // Amedo 2026-09-30
        int voiceKind = sounds.ReverbKey_22EA78?.Invoke() ?? 0;
        int kept = -1;
        if ((flags & 0x800000) != 0 && _storedSound160 == RuntimeSounds.NoInstanceSound) kept = 0;
        float volume = hasLevel ? level : -1f, pitch = hasScale ? scale : -1f;
        string who = $"{Entity.Name} slot {slot} flags 0x{flags:X8} vol {volume:0.###} pitch {pitch:0.###}";
        int group = (int)((flags >> 8) & 7); // Amedo 2026-10-06
        int channel = RuntimeSounds.NoInstanceSound;
        if ((flags & 0x800) != 0) // Amedo 2026-12-03
        {
            if (kept == 0) channel = sounds.PlayUnplacedSoundById_1E56E8(volume, pitch, id, group, SoundAlive, voiceKind, who);
            else sounds.PlaySoundById_1E5580(id, volume, pitch, who, SoundAlive, group);
        }
        else if ((flags & 0x801000) != 0) channel = sounds.PlayInstanceSoundById_1E54D8(volume, pitch, id, group, SoundPosition, voiceKind, kept, who); // 2026-12-11
        else sounds.PlayAt(id, SoundPlaceAt(GamePosition), volume, pitch, who, SoundAlive, group); // Amedo 2026-12-11
        if (channel != RuntimeSounds.NoInstanceSound && (flags & 0x800000) != 0 && kept == 0) _storedSound160 = (byte)channel; // 2026-12-11
    }

    private const uint SoundSeenLimit = 0x1FA4; // Amedo 2026-12-11

    // Amedo 2026-12-11
    private byte _storedSound160 = RuntimeSounds.NoInstanceSound;

    // Amedo 2026-12-11
    private void StopStoredSound_23DB30()
    {
        if (_storedSound160 == RuntimeSounds.NoInstanceSound) return;
        World.Sounds?.StopInstanceSound_1E50C8(_storedSound160);
        _storedSound160 = RuntimeSounds.NoInstanceSound;
    }

    // Amedo 2026-12-11
    private void ModifyStoredSound_224CE8(uint arg0, float pitch, float volume)
    {
        if (World.Sounds is not { } sounds) return;
        if ((arg0 & 1) != 0) sounds.SetInstanceSoundPitch_1E51C0(pitch, _storedSound160);
        if ((arg0 & 2) != 0) sounds.SetInstanceSoundVolume_1E5168(volume, _storedSound160);
    }

    // Amedo 2026-09-30
    private ushort TrailSlotSound(ulong flags, IReadOnlyList<uint> w)
    {
        uint W(int i) => i < w.Count ? w[i] : 0u;
        int idx = RandomIndex((int)((flags >> 46) & 0xF));
        int half = 7 + idx;
        ushort slot = (ushort)((half & 1) == 0 ? W(half / 2) & 0xFFFF : W(half / 2) >> 16);
        return slot == 0xFFFF ? (ushort)0xFFFF : SoundForSlot(slot);
    }

    private void TrailSound(ushort id, float volume, ulong flags, IReadOnlyList<uint> w, Vector3 position) // Amedo 2026-09-30
    {
        uint W(int i) => i < w.Count ? w[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(W(i));
        if (0f < F(22)) // Amedo
        {
            float k = (_trailLevel64 - F(22)) * 0.1f;
            volume = 0f < volume ? volume * k : k;
            if (3f < volume) volume = 3f;
        }
        float pitch = (flags & (1ul << 35)) != 0 ? F(20) : 1f;
        if ((flags & (1ul << 36)) != 0) pitch += RandomSpread(F(19));
        if ((flags & 0x8000000) != 0) pitch *= F(9); // Amedo 2026-09-30
        if (World.Sounds is not { } sounds) return; // Amedo 2026-09-30
        sounds.PlayAt(id, SoundPlaceAt(position), volume, pitch, $"{Entity.Name} trail", SoundAlive, ((flags >> 23) & 7) == 1 ? 1 : 0); // Amedo 2026-12-11
    }
}
