using System.Numerics;

namespace CrashEngine.Core;

// 2026-12-10
public struct TrackReader
{
    public ushort Statics_0, Unused_2;
    public short[] Values;
    public int StaticValues_4, Current_8, Next_C;
}

// 2026-12-10
public struct JointTrackSettings
{
    public ushort Flags_0, Statics_2, StaticIndex_4, FrameIndex_6;
}

// 2026-12-10
public sealed class AnimationDataInformation
{
    public uint Layout_0;
    public ushort Frames_4, Unused_6;
    public short[] Disk_8 = [];
    public JointTrackSettings[] DiskSettings = [];

    public uint Joints => Layout_0 & 0x7F;
    public uint StaticValues => (Layout_0 >> 11) & 0x7FF;
    public uint FrameValues => (Layout_0 >> 22) & 0x3FF;
}

// 2026-12-10
public sealed class AnimationData
{
    public AnimationDataInformation? Information_0;
    public JointTrackSettings[] Settings_4 = [];
    public int Statics_8, Current_C, Next_10;

    public short[] Values => Information_0!.Disk_8;
}

// 2026-12-10
public sealed class AnimationStatus
{
    public uint Bits_0;
    public AnimationData? Main_4, BlendShapes_8;
    public float Start_C;
    public int Began_10, Length_14, Time_18;
    public float FrameShare_1C;
    public int BlendStart_20, BlendTime_24;
    public float Weight_28;
    public AnimationStatus? Next_2C;

    public bool Loops => (Bits_0 & 4) != 0;
    public bool Reversed => (Bits_0 & 8) != 0;
    public uint FrameCount => (Bits_0 >> 5) & 0xFFFF;
}

// 2026-12-10
public static class AnimationTrackReader
{
    private static readonly float SecondsPerClockUnit = AnimationPlayback.SecondsPerClockUnit; // 2026-12-15

    // 2026-12-10
    public static bool FramesOf_293498(AnimationStatus status, bool main, ref uint frame, ref uint next)
    {
        var data = main ? status.Main_4 : status.BlendShapes_8;
        if (data is null) return false;
        float through = GameMath.Ps2Div(GameMath.Ps2Mul(GameMath.CvtSW(status.Time_18), SecondsPerClockUnit),
                                        GameMath.Ps2Mul(GameMath.CvtSW(status.Length_14), SecondsPerClockUnit));
        uint frames = status.FrameCount;
        uint last = frames - 1;
        float position = status.Loops ? GameMath.Ps2Mul(GameMath.CvtSW((int)frames), through) : GameMath.Ps2Mul(GameMath.CvtSW((int)last), through);
        frame = (uint)GameMath.Trunc(position);
        status.FrameShare_1C = GameMath.Ps2Sub(position, GameMath.CvtSW((int)frame));
        if (frame == last) next = status.Loops ? 0u : frame;
        else next = frame + 1;
        if (status.Reversed)
        {
            uint reversed = last - next;
            status.FrameShare_1C = GameMath.Ps2Sub(1f, status.FrameShare_1C);
            next = last - frame;
            frame = reversed;
        }
        return true;
    }

    // 2026-12-10
    public static void SetAnimationData_293498(AnimationStatus status, bool main)
    {
        uint frame = 0, next = 0;
        if (!FramesOf_293498(status, main, ref frame, ref next)) return;
        if (status.Main_4 is { } m) FindFrames(m, frame, next);
        if (status.BlendShapes_8 is { } b) FindFrames(b, frame, next);
    }

    // 2026-12-10
    public static void FindFrames(AnimationData data, uint frame, uint next)
    {
        var information = data.Information_0!;
        data.Settings_4 = information.DiskSettings;
        data.Statics_8 = 0;
        data.Current_C = (int)(information.StaticValues + frame * information.FrameValues);
        data.Next_10 = (int)(information.StaticValues + next * information.FrameValues);
    }

    private static readonly float TrackUnit = BitConverter.UInt32BitsToSingle(0x39800000);
    private static readonly float AngleToRadians = BitConverter.UInt32BitsToSingle(0x38C90FDB);
    private const int TrackTurnShift = 4, HalfTurnAngle = 0x8000, FullTurnAngle = 0x10000;

    // 2026-12-10
    public static void ReadChannels(ref TrackReader reader, ref Vector4 now, ref Vector4 next)
    {
        for (int channel = 0; channel < 3; channel++)
        {
            float a, b;
            if ((reader.Statics_0 & 1) == 0)
            {
                a = GameMath.Ps2Mul(GameMath.CvtSW(reader.Values[reader.Current_8]), TrackUnit);
                b = GameMath.Ps2Mul(GameMath.CvtSW(reader.Values[reader.Next_C]), TrackUnit);
                reader.Current_8++;
                reader.Next_C++;
            }
            else
            {
                a = GameMath.Ps2Mul(GameMath.CvtSW(reader.Values[reader.StaticValues_4]), TrackUnit);
                b = a;
                reader.StaticValues_4++;
            }
            if (channel == 0) { now.X = a; next.X = b; }
            else if (channel == 1) { now.Y = a; next.Y = b; }
            else { now.Z = a; next.Z = b; }
            reader.Statics_0 >>= 1;
            reader.Unused_2 >>= 1;
        }
    }

    // 2026-12-10
    public static void ReadJointAngle_297BA8(ref TrackReader reader, ref float now, ref float next)
    {
        if ((reader.Statics_0 & 1) == 0)
        {
            int current = reader.Values[reader.Current_8] << TrackTurnShift;
            int coming = reader.Values[reader.Next_C] << TrackTurnShift;
            int difference = current - coming;
            if (HalfTurnAngle < difference) current += -FullTurnAngle;
            else if (difference < -HalfTurnAngle) current += FullTurnAngle;
            now = GameMath.Ps2Mul(GameMath.CvtSW(current), AngleToRadians);
            next = GameMath.Ps2Mul(GameMath.CvtSW(coming), AngleToRadians);
            reader.Current_8++;
            reader.Next_C++;
        }
        else
        {
            float value = GameMath.Ps2Mul(GameMath.CvtSW(reader.Values[reader.StaticValues_4] << TrackTurnShift), AngleToRadians);
            now = value;
            next = value;
            reader.StaticValues_4++;
        }
        reader.Statics_0 >>= 1;
        reader.Unused_2 >>= 1;
    }

    // 2026-12-14
    public static void BlendShapesFrame_293958(BlendShapeWeights weights, AnimationData data, float weight, float frameShare)
    {
        var settings = data.Settings_4[0];
        var values = data.Values;
        uint statics = settings.Statics_2;
        int count = (settings.Flags_0 >> 8) & 0xF;
        int staticValues = data.Statics_8 + settings.StaticIndex_4;
        int current = data.Current_C + settings.FrameIndex_6;
        weights.Current_8 = weights.Next_C;
        int next = data.Next_10 + settings.FrameIndex_6;
        if (weights.Count_0 < count)
        {
            weights.Count_0 = (byte)count;
            weights.Room_4 = weights.TakeRoom(count);
        }

        weights.Index_1 = 0;
        weights.Next_C = weights.Room_4;
        float rest = GameMath.Ps2Sub(1f, frameShare);
        for (int shape = 0; shape < count; shape++)
        {
            float value;
            if ((statics & 1) == 0)
            {
                float now = GameMath.Ps2Mul(GameMath.Ps2Mul(GameMath.CvtSW(values[current]), TrackUnit), rest);
                float coming = GameMath.Ps2Mul(GameMath.Ps2Mul(GameMath.CvtSW(values[next]), TrackUnit), frameShare);
                current++;
                next++;
                value = GameMath.Ps2Add(coming, now);
            }
            else
            {
                value = GameMath.Ps2Mul(GameMath.CvtSW(values[staticValues]), TrackUnit);
                staticValues++;
            }

            statics >>= 1;
            value = weights.Current_8 is { } had
                ? GameMath.Ps2Add(GameMath.Ps2Mul(value, weight), GameMath.Ps2Mul(had[weights.Index_1], GameMath.Ps2Sub(1f, weight)))
                : GameMath.Ps2Mul(value, weight);
            weights.Next_C![weights.Index_1++] = value;
        }
    }
}
