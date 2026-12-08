using System.Numerics;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Physics;

// 2026-12-07
public struct BoxAndSphere
{
    public Vector4 Centre;
    public Vector4 Min;
    public Vector4 Max;
    public Vector4 Half;

    // 2026-12-07
    public static void SetBoundingVolume_1F6348(ref BoxAndSphere volume, in Vector4 min, in Vector4 max)
    {
        volume.Min = min;
        volume.Max = max;
        volume.Half = volume.Max;
        volume.Half.X = Ps2Add(volume.Half.X, volume.Min.X);
        volume.Half.Y = Ps2Add(volume.Half.Y, volume.Min.Y);
        volume.Half.Z = Ps2Add(volume.Half.Z, volume.Min.Z);
        volume.Half.X = Ps2Mul(volume.Half.X, 0.5f);
        volume.Half.Y = Ps2Mul(volume.Half.Y, 0.5f);
        volume.Half.Z = Ps2Mul(volume.Half.Z, 0.5f);
        volume.Centre.X = volume.Half.X;
        volume.Centre.Y = volume.Half.Y;
        volume.Centre.Z = volume.Half.Z;
        volume.Half.X = Ps2Sub(volume.Half.X, volume.Min.X);
        volume.Half.Y = Ps2Sub(volume.Half.Y, volume.Min.Y);
        volume.Half.Z = Ps2Sub(volume.Half.Z, volume.Min.Z);
        volume.Centre.W = Ps2Sqrt(Ps2Add(Ps2Add(Ps2Mul(volume.Half.X, volume.Half.X), Ps2Mul(volume.Half.Y, volume.Half.Y)),
                                         Ps2Mul(volume.Half.Z, volume.Half.Z)));
    }

    // 2026-12-07
    public static bool VolumeTouchesBox_1F6CC8(in BoxAndSphere volume, in MinMaxBox box)
    {
        if (box.Max.X < volume.Min.X || volume.Max.X < box.Min.X) return false;
        if (box.Max.Y < volume.Min.Y || volume.Max.Y < box.Min.Y) return false;
        if (box.Max.Z < volume.Min.Z || volume.Max.Z < box.Min.Z) return false;
        return true;
    }
}
