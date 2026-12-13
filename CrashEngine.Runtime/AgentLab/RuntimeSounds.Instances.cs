using System.Numerics;
using CrashEngine.Runtime.Audio;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-12-11
public sealed partial class RuntimeSounds
{
    public const int NoInstanceSound = 0xFF;
    public const int StatePlaying = 1, StateWaiting = 2, StateDone = 3;
    public const int InstanceSoundsRoom = 0x80;

    // Amedo 2026-12-11
    public sealed class InstanceSound
    {
        public Func<SoundPlace?>? Instance_00; // 2026-12-11
        public Func<bool>? Alive_00;
        public int Voice_04 = -1;
        public PS2AnySound? Sound_08;
        public float Volume_0C, Pitch_10;
        public uint Bits_14;
        public int Frames_18;
        public SoundVoice VoiceState; // 2026-12-11
        public ushort Id;
        public string Who = "";

        public bool Repeats => (Bits_14 & 1) != 0;
        public int Group => (int)((Bits_14 >> 1) & 7);
        public int VoiceKind => (int)((Bits_14 >> 4) & 0x1F);
        public int State => (int)((Bits_14 >> 9) & 7);
        public bool NotPlaced => (Bits_14 & 0x1000) != 0;
        public void SetState(int state) => Bits_14 = (Bits_14 & 0xFFFFF1FFu) | ((uint)(state & 7) << 9);
    }

    public SoundPool<InstanceSound> InstanceSounds_3B1780 { get; } = new(InstanceSoundsRoom);

    // Amedo 2026-12-11
    private bool VoicePlaying(int voice) => 0 <= voice && Mixer.Playing(voice);

    // Amedo 2026-12-11
    private void SetVoiceVolume_1E5D60(int voice) => Mixer.SetVolume(voice, 0, 0);

    // Amedo 2026-12-11
    private void MuteVoice_1E5C08(int voice) => Mixer.Stop(voice);

    // Amedo 2026-12-11
    private bool UpdateVoiceAt_1E5B08(InstanceSound item, in Vector3 heard) // 2026-12-11
    {
        if (item.Sound_08 is not { } s) return false;
        if (UpdateVoiceAt_1E5B08(ref item.VoiceState, BasePitchOf(s), heard, OutputMode_309AC8) == 0) return false; // 2026-12-11
        Mixer.Set(item.Voice_04, HardwarePitch_1E5D08(item.VoiceState.Pitch_18), item.VoiceState.Left_10, item.VoiceState.Right_14);
        return true;
    }

    // Amedo 2026-12-11
    private int PlaySoundAtPosition_1DEC38(InstanceSound item, SoundPlace place, string kind) =>
        PlaySoundAtPosition_1DEC38(item.Sound_08!, item.Id, item.Group, place, item.VoiceKind, item.Volume_0C, item.Pitch_10, ref item.VoiceState, item.Who, kind,
            SoundMixer.UseInstanceSound, repeat: true, log: false);

    // Amedo 2026-12-11
    private void SetBits(InstanceSound item, bool repeats, int group, int voiceKind, bool notPlaced)
    {
        uint b = item.Bits_14;
        b = (b & ~1u) | (repeats ? 1u : 0u);
        b = (b & ~(7u << 1)) | ((uint)(group & 7) << 1);
        b = (b & ~(0x1Fu << 4)) | ((uint)(voiceKind & 0x1F) << 4);
        b = (b & ~0x1000u) | (notPlaced ? 0x1000u : 0u);
        item.Bits_14 = b;
    }

    // Amedo 2026-12-11
    public int PlayInstanceSoundAt_1DE708(float volume, float pitch, ushort id, int group, Func<SoundPlace?> instance, int voiceKind, int last, string who) // 2026-12-11
    {
        if (Sound(id) is not { } s)
        {
            Miss(id, who);
            return NoInstanceSound;
        }
        var pool = InstanceSounds_3B1780;
        if (pool.Capacity_00 - pool.Used_04 <= 0 && last != -1) return NoInstanceSound;
        var probe = new InstanceSound { Sound_08 = s, Id = id, Volume_0C = volume, Pitch_10 = pitch, Who = who };
        SetBits(probe, false, group, voiceKind, false);
        int number = instance() is { } at ? PlaySoundAtPosition_1DEC38(probe, at, "tracked ") : -1; // 2026-12-11
        if (!(number != -1 || last == 0) || pool.Capacity_00 - pool.Used_04 <= 0) return NoInstanceSound;
        int index = pool.Allocate_1E8468();
        var item = pool.Items_0C[(short)index];
        if (number == -1)
        {
            item.Voice_04 = -1;
            item.SetState(StateWaiting);
            Log?.Invoke($"[sound {Clock?.Invoke() ?? 0:0.00}s] instance sound {index} 0x{id:X} by {who}: waiting (inaudible)");
        }
        else
        {
            item.SetState(StatePlaying);
            item.Voice_04 = number;
            item.VoiceState = probe.VoiceState; // 2026-12-11
            item.Frames_18 = 0;
        }
        SetBits(item, last == 0, group, voiceKind, false);
        item.Instance_00 = instance;
        item.Alive_00 = null;
        item.Sound_08 = s;
        item.Id = id;
        item.Who = who;
        item.Volume_0C = volume;
        item.Pitch_10 = pitch;
        return index & 0xFF;
    }

    public const ushort KidHerdSound = 0x1BF; // Amedo 2026-12-11

    // Amedo 2026-12-11
    public int PlayInstanceSoundById_1E54D8(float volume, float pitch, ushort id, int group, Func<SoundPlace?> instance, int voiceKind, int last, string who) => // 2026-12-11
        PlayInstanceSoundAt_1DE708(volume, pitch, id, group, instance, voiceKind, id != KidHerdSound ? last : -1, who);

    // Amedo 2026-12-11
    public int PlayUnplacedSoundById_1E56E8(float volume, float pitch, ushort id, int group, Func<bool> instance, int voiceKind, string who) =>
        PlayInstanceSound_1DE9E8(volume, pitch, id, group, instance, voiceKind, who);

    // Amedo 2026-12-11
    public int PlayInstanceSound_1DE9E8(float volume, float pitch, ushort id, int group, Func<bool> instance, int voiceKind, string who)
    {
        if (Sound(id) is not { } s)
        {
            Miss(id, who);
            return NoInstanceSound;
        }
        var pool = InstanceSounds_3B1780;
        if (pool.Capacity_00 - pool.Used_04 <= 0) return NoInstanceSound;
        PlaySoundOnVoice_1DF2A8(volume, pitch, BasePitchOf(s), out int v, out int p); // 2026-12-11
        int voice = Begin(s, id, p, v, v, "2D tracked", who, category: group, key: voiceKind, use: SoundMixer.UseInstanceSound, signed15: true); // 2026-12-11
        if (voice < 0) return NoInstanceSound;
        if (pool.Capacity_00 - pool.Used_04 <= 0) return NoInstanceSound;
        int index = pool.Allocate_1E8468();
        var item = pool.Items_0C[(short)index];
        item.Voice_04 = voice;
        item.SetState(StatePlaying);
        SetBits(item, true, group, voiceKind, true);
        item.Instance_00 = null;
        item.Alive_00 = instance;
        item.Sound_08 = s;
        item.Id = id;
        item.Who = who;
        item.Volume_0C = volume;
        item.Pitch_10 = pitch;
        item.VoiceState = new SoundVoice { Volume_08 = volume, PitchScale_04 = pitch }; // 2026-12-11
        item.Frames_18 = 0;
        return index & 0xFF;
    }

    // Amedo 2026-12-11
    public void StopInstanceSound_1E50C8(int index)
    {
        var pool = InstanceSounds_3B1780;
        if ((uint)index >= (uint)pool.Capacity_00 || pool.Links_08[index] != SoundPool<InstanceSound>.SlotUsed) return;
        var item = pool.Items_0C[index];
        if (item.State == StatePlaying && VoicePlaying(item.Voice_04)) SetVoiceVolume_1E5D60(item.Voice_04);
        item.SetState(StateDone);
    }

    // Amedo 2026-12-11
    public void SetInstanceSoundVolume_1E5168(float volume, int index)
    {
        var pool = InstanceSounds_3B1780;
        if ((uint)index >= (uint)pool.Capacity_00 || pool.Links_08[index] != SoundPool<InstanceSound>.SlotUsed) return;
        var item = pool.Items_0C[index];
        item.Volume_0C = volume;
        if (item.State == StatePlaying) item.VoiceState.Volume_08 = volume; // 2026-12-11
    }

    // Amedo 2026-12-11
    public void SetInstanceSoundPitch_1E51C0(float pitch, int index)
    {
        var pool = InstanceSounds_3B1780;
        if ((uint)index >= (uint)pool.Capacity_00 || pool.Links_08[index] != SoundPool<InstanceSound>.SlotUsed) return;
        var item = pool.Items_0C[index];
        item.Pitch_10 = pitch;
        if (item.State == StatePlaying) item.VoiceState.PitchScale_04 = pitch; // 2026-12-11
    }

    // Amedo 2026-12-11
    public void ClearInstanceSounds_1E84E0() => InstanceSounds_3B1780.Clear_1E84E0();

    // Amedo 2026-12-11
    private void UpdateInstanceSounds_1DCFA0()
    {
        var pool = InstanceSounds_3B1780;
        if (pool.Used_04 <= 0) return;
        bool listener = HasListener; // 2026-12-11
        var view = listener ? ListenerView() : Matrix4x4.Identity; // 2026-12-11
        if (ViewOwnerChunk_309840?.Invoke() is not { } home) return; // 2026-12-11
        int frame = Frame; // 2026-12-11
        var it = new SoundPool<InstanceSound>.Iterator();
        pool.First_1E4FB0(ref it);
        while (!pool.Done_1E85A8(it))
        {
            var item = pool.Current_1E5028(it);
            int voice = item.Voice_04;
            if (!listener || item.Sound_08 is null)
            {
                if (voice != -1) SetVoiceVolume_1E5D60(voice);
                item.SetState(StateDone);
            }
            if (item.NotPlaced)
            {
                if (!VoicePlaying(voice))
                {
                    item.Voice_04 = -1;
                    item.SetState(StateDone);
                }
                else
                {
                    item.Frames_18++;
                    if (!(item.Alive_00?.Invoke() ?? false))
                    {
                        SetVoiceVolume_1E5D60(voice);
                        item.SetState(StateDone);
                    }
                }
            }
            else
            {
                switch (item.State)
                {
                    case StatePlaying:
                        if (!VoicePlaying(voice))
                        {
                            item.SetState(item.Repeats ? StateWaiting : StateDone);
                            item.Voice_04 = -1;
                            break;
                        }
                        item.Frames_18++;
                        if (item.Instance_00?.Invoke() is not { } at)
                        {
                            if (item.Repeats)
                            {
                                SetVoiceVolume_1E5D60(voice);
                                item.SetState(StateDone);
                            }
                        }
                        else if (!ChunkToListener_1DCEB0(at.Chunk_A0, frame, home, view, out var toView)) // 2026-12-11
                        {
                            SetVoiceVolume_1E5D60(voice);
                            item.SetState(StateDone);
                        }
                        else if (!UpdateVoiceAt_1E5B08(item, Heard(toView, at.Position))) // 2026-12-11
                        {
                            if (!item.Repeats)
                            {
                                SetVoiceVolume_1E5D60(voice);
                                item.SetState(StateDone);
                            }
                            else
                            {
                                item.SetState(StateWaiting);
                                SetVoiceVolume_1E5D60(voice);
                                Log?.Invoke($"[sound {Clock?.Invoke() ?? 0:0.00}s] instance sound {it.Index_04} 0x{item.Id:X} by {item.Who}: waiting (inaudible)");
                            }
                        }
                        break;
                    case StateWaiting:
                        {
                            if (!item.Repeats)
                            {
                                item.SetState(StateDone);
                                break;
                            }
                            if (item.Voice_04 != -1)
                            {
                                item.Frames_18++;
                                if (item.Frames_18 == 0) break;
                                MuteVoice_1E5C08(item.Voice_04);
                                item.Voice_04 = -1;
                            }
                            if (item.Instance_00?.Invoke() is not { } place)
                            {
                                item.SetState(StateDone);
                                break;
                            }
                            int number = PlaySoundAtPosition_1DEC38(item, place, "tracked restart "); // 2026-12-11
                            if (number != -1)
                            {
                                item.Voice_04 = number;
                                item.SetState(StatePlaying);
                                item.Frames_18 = 0;
                            }
                            break;
                        }
                    case StateDone:
                        item.Frames_18++;
                        break;
                }
            }
            if (item.State == StateDone)
            {
                int itemVoice = item.Voice_04;
                if (itemVoice == -1 || item.Frames_18 != 0)
                {
                    if (itemVoice != -1 && VoicePlaying(itemVoice)) MuteVoice_1E5C08(itemVoice);
                    pool.Free_1E8328(it.Index_04);
                    it.Position_06--;
                    pool.Next_1E5048(ref it);
                    continue;
                }
            }
            pool.Next_1E5048(ref it);
        }
    }
}
