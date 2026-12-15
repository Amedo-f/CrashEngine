using System.Numerics;
using CrashEngine.Core;
using Twinsanity.TwinsanityInterchange.Common.DynamicScenery;
using static Twinsanity.TwinsanityInterchange.Common.Animation.Enums;

namespace CrashEngine.Importer;

// Amedo 2026-09-26
public static class DynamicScenerySampler
{
    public const float Fps = 25f;
    private static readonly float RadToAngle = BitConverter.Int32BitsToSingle(0x4622F983);
    private static readonly float AngleToRad = BitConverter.Int32BitsToSingle(0x38C90FDB);

    public static (Vector3 Position, Quaternion Rotation) Sample(TwinDynamicSceneryAnimation anim, int frameCount, float framePos)
    {
        var (p, q, _) = SampleWithW(anim, frameCount, framePos); // Amedo
        return (p, q);
    }

    // 2026-12-13
    public static bool ReadFrame_1FDEB0(TwinDynamicSceneryAnimation anim, int frameCount, float framePos, out Vector3 position, out Quaternion rotation, out float w)
    {
        position = default;
        rotation = Quaternion.Identity;
        w = 1f;
        if (anim.ModelSettings.Count == 0 || anim.AnimatedTransformations.Count < frameCount) return false; // Amedo
        var m = anim.ModelSettings[0];
        int cur = GameMath.Trunc(framePos) & 0xFFFF;
        float frac = GameMath.Ps2Sub(framePos, GameMath.CvtSW(cur));
        int next = (cur + 1) & 0xFFFF;
        if (GameMath.CvtSW(frameCount) <= GameMath.CvtSW(next)) next = (next - frameCount) & 0xFFFF;
        int si = m.StaticTransformationIndex, ai = m.AnimationTransformationIndex;
        var curVals = anim.AnimatedTransformations[cur].TransformationValues;
        var nextVals = anim.AnimatedTransformations[next].TransformationValues;

        float Value(TransformType t)
        {
            if (t == TransformType.Static) return anim.StaticTransformations[si++].Value;
            int k = ai++;
            return GameMath.Ps2Add(GameMath.Ps2Mul(nextVals[k], frac), GameMath.Ps2Mul(curVals[k], GameMath.Ps2Sub(1f, frac)));
        }

        int Angle(TransformType t)
        {
            if (t == TransformType.Static) return ReadTrackAngle_201098(true, anim.StaticTransformations[si++].Value, 0f, 0f);
            int k = ai++;
            return ReadTrackAngle_201098(false, curVals[k], nextVals[k], frac);
        }

        float x = Value(m.TranslateX), y = Value(m.TranslateY), z = Value(m.TranslateZ);
        int ax = Angle(m.RotateX), ay = Angle(m.RotateY), az = Angle(m.RotateZ);
        w = Value(m.RotateW);
        position = new Vector3(x, y, z);
        rotation = GameMath.Euler_186780(ax, ay, az);
        return true;
    }

    // Amedo
    public static (Vector3 Position, Quaternion Rotation, float W) SampleWithW(TwinDynamicSceneryAnimation anim, int frameCount, float framePos)
    {
        if (anim.ModelSettings.Count == 0) return (Vector3.Zero, Quaternion.Identity, 1f);
        var m = anim.ModelSettings[0];

        int cur = 0, next = 0;
        float frac = 0f;
        if (frameCount > 0 && anim.AnimatedTransformations.Count >= frameCount)
        {
            framePos %= frameCount;
            if (framePos < 0f) framePos += frameCount;
            if (framePos >= frameCount) framePos = 0f;
            cur  = (int)framePos & 0xFFFF;
            next = (cur + 1) & 0xFFFF;
            frac = framePos - cur;
            if (frameCount <= next) next = (next - frameCount) & 0xFFFF;
        }

        int si = m.StaticTransformationIndex, ai = m.AnimationTransformationIndex;
        var curVals  = anim.AnimatedTransformations.Count > 0 ? anim.AnimatedTransformations[cur].TransformationValues  : null;
        var nextVals = anim.AnimatedTransformations.Count > 0 ? anim.AnimatedTransformations[next].TransformationValues : null;

        float Value(TransformType t)
        {
            if (t == TransformType.Static) return anim.StaticTransformations[si++].Value;
            int k = ai++;
            if (curVals is null || nextVals is null) return 0f;
            return nextVals[k] * frac + curVals[k] * (1f - frac);
        }

        int Angle(TransformType t)
        {
            if (t == TransformType.Static) return ReadTrackAngle_201098(true, anim.StaticTransformations[si++].Value, 0f, 0f); // 2026-12-10
            int k = ai++;
            if (curVals is null || nextVals is null) return 0;
            return ReadTrackAngle_201098(false, curVals[k], nextVals[k], frac); // 2026-12-10
        }

        var pos = new Vector3(Value(m.TranslateX), Value(m.TranslateY), Value(m.TranslateZ));
        int ax = Angle(m.RotateX), ay = Angle(m.RotateY), az = Angle(m.RotateZ);
        float w = Value(m.RotateW); // Amedo
        return (pos, AnglesToQuaternion(ax, ay, az), w);
    }

    // 2026-12-10
    public static int ReadTrackAngle_201098(bool isStatic, float current, float next, float blend)
    {
        if (isStatic) return GameMath.FromValue_11BFA0(current, 0);
        int from = GameMath.FromValue_11BFA0(current, 0);
        int to = GameMath.FromValue_11BFA0(next, 0);
        int difference = from - to;
        if (0x8000 < difference) from += -0x10000;
        else if (difference < -0x8000) from += 0x10000;
        float toPart = GameMath.Ps2Mul(GameMath.Ps2Mul(GameMath.CvtSW(to), AngleToRad), blend);
        float fromPart = GameMath.Ps2Mul(GameMath.Ps2Mul(GameMath.CvtSW(from), AngleToRad), GameMath.Ps2Sub(1f, blend));
        return GameMath.Trunc(GameMath.Ps2Mul(GameMath.Ps2Add(toPart, fromPart), RadToAngle));
    }

    public static Quaternion AnglesToQuaternion(int ax, int ay, int az)
    {
        float hx = ax * AngleToRad * 0.5f, hy = ay * AngleToRad * 0.5f, hz = az * AngleToRad * 0.5f;
        float sx = MathF.Sin(hx), cx = MathF.Cos(hx);
        float sy = MathF.Sin(hy), cy = MathF.Cos(hy);
        float sz = MathF.Sin(hz), cz = MathF.Cos(hz);
        return new Quaternion(
            sx * cy * cz - cx * sy * sz,
            cx * sy * cz + sx * cy * sz,
            cx * cy * sz - sx * sy * cz,
            cx * cy * cz + sx * sy * sz);
    }
}
