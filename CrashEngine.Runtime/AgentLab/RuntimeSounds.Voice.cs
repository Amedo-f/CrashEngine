using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-12-11
public sealed partial class RuntimeSounds
{
    public const float LoudestLevel = 1.5f, VoiceVolumeScale = 16383f, PitchScale_309AD4 = 1f; // Amedo 2026-12-11

    // Amedo 2026-12-11
    public struct SoundVoice
    {
        public float PitchScale_04, Volume_08;
        public int Left_10, Right_14, Pitch_18;
        public float LastAngle_1C;
    }

    // Amedo 2026-12-11
    public static int VoiceVolume_1E5D60(float level)
    {
        int v = GameMath.Trunc(GameMath.Ps2Mul(level, VoiceVolumeScale));
        return -1 < v ? v : v + 0x7FFF;
    }

    // Amedo 2026-12-11
    public static int HardwarePitch_1E5D08(int pitch) => GameMath.Trunc(GameMath.Ps2Mul(PitchScale_309AD4, GameMath.CvtSW(pitch)));

    // Amedo 2026-12-11
    private static int ScaledPitch(int basePitch, float pitchScale) =>
        0f < pitchScale ? GameMath.Trunc(GameMath.Ps2Mul(GameMath.CvtSW(basePitch), pitchScale)) : basePitch;

    // Amedo 2026-12-11
    public static int UpdateVoiceAt_1E5B08(ref SoundVoice voice, int basePitch, in Vector3 position, int stereo)
    {
        float level = 1f;
        float volume = voice.Volume_08;
        if (LoudestLevel < volume) level = LoudestLevel;
        else if (0f < volume) level = volume;
        int pitch = ScaledPitch(basePitch, voice.PitchScale_04);
        var heard = new HeardSound();
        int audible = SoundAtPlace_1E0290(level, DefaultRange, voice.LastAngle_1C, pitch, position, stereo, ref heard);
        if (audible != 0) voice.LastAngle_1C = heard.Angle_10;
        if ((audible & 0xFF) == 0) return 0;
        voice.Pitch_18 = GameMath.Trunc(heard.Pitch_08);
        voice.Right_14 = VoiceVolume_1E5D60(heard.Right_04);
        voice.Left_10 = VoiceVolume_1E5D60(heard.Left_00);
        return 1;
    }

    // Amedo 2026-12-11
    public static int PlaySoundAt_1DF430(float volume, float pitchScale, ref SoundVoice voice, int basePitch, in Vector3 position, int stereo)
    {
        voice.PitchScale_04 = pitchScale;
        voice.Volume_08 = volume;
        voice.LastAngle_1C = 0f;
        float level = 1f;
        if (LoudestLevel < volume) level = LoudestLevel;
        else if (voice.LastAngle_1C < volume) level = volume;
        int pitch = ScaledPitch(basePitch, voice.PitchScale_04);
        var heard = new HeardSound();
        int audible = SoundAtPlace_1E0290(level, DefaultRange, voice.LastAngle_1C, pitch, position, stereo, ref heard);
        if (audible != 0) voice.LastAngle_1C = heard.Angle_10;
        if ((audible & 0xFF) == 0) return -1;
        voice.Pitch_18 = GameMath.Trunc(heard.Pitch_08);
        int left = GameMath.Trunc(GameMath.Ps2Mul(heard.Left_00, VoiceVolumeScale));
        int right = GameMath.Trunc(GameMath.Ps2Mul(heard.Right_04, VoiceVolumeScale));
        voice.Left_10 = left < 0 ? left + 0x7FFF : left;
        voice.Right_14 = right < 0 ? right + 0x7FFF : right;
        return 1;
    }
}
