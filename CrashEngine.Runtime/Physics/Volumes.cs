using System.Numerics;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Physics;

// 2026-12-14
public sealed class VolumeContact
{
    public Vector4 Normal;
    public uint Kind;
}

// 2026-12-14
public abstract class Volume
{
    public const int Apart = 0, Inside = 1, Partly = 2, Untested = -1;
    public const uint BoxType = 0x1601, SphereType = 0x1604, CapsuleType = 0x1606, BySphereType = 0x1608;

    public abstract ref Vector4 Sphere { get; }

    public virtual Volume? Clone() => Clone_1FEA88();
    public virtual void Bounds(out Vector4 min, out Vector4 max) => Bounds_200A28(out min, out max);
    public virtual int TestPoint(in Vector4 point) => throw new NotImplementedException();
    public virtual int TestSphere(float radius, in Vector4 centre) => throw new NotImplementedException();
    public virtual int TestSegment(in Vector4 start, in Vector4 end, int mode) => throw new NotImplementedException();
    public virtual int SegmentCrossing(in Vector4 start, in Vector4 end, int mode, ref float share) => throw new NotImplementedException();
    public virtual int SegmentFirstInside(in Vector4 start, in Vector4 end, int mode, ref float share) => throw new NotImplementedException();
    public virtual int None9() => throw new NotImplementedException();
    public virtual int TestVolume(Volume other) => throw new NotImplementedException();
    public virtual Volume? TransformedCopy(in Matrix4x4 matrix) => throw new NotImplementedException();
    public virtual int TransformInto(in Matrix4x4 matrix, Volume other) => throw new NotImplementedException();
    public virtual int Contact(Volume other, VolumeContact contact) => throw new NotImplementedException();
    public virtual uint Type() => throw new NotImplementedException();
    public virtual void None16() => None16_1FEAA0();

    // 2026-12-14
    public static Volume? Clone_1FEA88() => null;

    // 2026-12-14
    public void Bounds_200A28(out Vector4 min, out Vector4 max)
    {
        ref Vector4 sphere = ref Sphere;
        min = new Vector4(Ps2Sub(sphere.X, sphere.W), Ps2Sub(sphere.Y, sphere.W), Ps2Sub(sphere.Z, sphere.W), 1f);
        max = new Vector4(Ps2Add(sphere.X, sphere.W), Ps2Add(sphere.Y, sphere.W), Ps2Add(sphere.Z, sphere.W), 1f);
    }

    // 2026-12-14
    public static void None16_1FEAA0() { }
}

// 2026-12-14
public class BoxVolume : Volume
{
    public BoxAndSphere Box;

    public override ref Vector4 Sphere => ref Box.Centre;

    public override Volume? Clone() => Clone_1FEB68();
    public override void Bounds(out Vector4 min, out Vector4 max) => BoxAndSphere.Bounds_1FED30(in Box, out min, out max);
    public override int TestPoint(in Vector4 point) => BoxAndSphere.TestPoint_1F6470(in Box, in point);
    public override int TestSphere(float radius, in Vector4 centre) => BoxAndSphere.TestSphere_1FEAF8(in Box, radius, in centre);
    public override int TestSegment(in Vector4 start, in Vector4 end, int mode) => BoxAndSphere.SegmentInBox_1F6968(in Box.Min, in Box.Max, in start, in end);
    public override int SegmentCrossing(in Vector4 start, in Vector4 end, int mode, ref float share) => BoxAndSphere.SegmentCrossingBox_1FEF08();
    public override int SegmentFirstInside(in Vector4 start, in Vector4 end, int mode, ref float share) => BoxAndSphere.SegmentFirstInsideBox_1FEF10();
    public override int None9() => None9_1FEE28();
    public override int TestVolume(Volume other) => BoxAndSphere.TestVolume_1F6610(in Box, other);
    public override Volume? TransformedCopy(in Matrix4x4 matrix) => TransformedCopy_1FF208();
    public override int TransformInto(in Matrix4x4 matrix, Volume other) => BoxAndSphere.TransformInto_1FF210(in Box, in matrix, other);
    public override int Contact(Volume other, VolumeContact contact) => Contact_1FEB50();
    public override uint Type() => Type_1FEB58();

    // 2026-12-14
    public BoxVolume Clone_1FEB68()
    {
        var copy = new BoxVolume();
        copy.Box.Centre = Box.Centre;
        copy.Box.Min = Box.Min;
        copy.Box.Max = Box.Max;
        copy.Box.Half = Box.Half;
        return copy;
    }

    // 2026-12-14
    public static int None9_1FEE28() => 0;

    // 2026-12-14
    public static Volume? TransformedCopy_1FF208() => null;

    // 2026-12-14
    public static int Contact_1FEB50() => 0;

    // 2026-12-14
    public static uint Type_1FEB58() => BoxType;

    // 2026-12-14
    public static int None18_1FEF18() => 0;

    // 2026-12-14
    public static int None19_1FEF20() => 0;
}

// 2026-12-14
public sealed class SphereVolume : Volume
{
    public Vector4 Centre;
    public float RadiusSquared;

    public override ref Vector4 Sphere => ref Centre;

    public override int None9() => None9_1FFB28();
    public override uint Type() => Type_1FEBC8();

    // 2026-12-14
    public static int None9_1FFB28() => 0;

    // 2026-12-14
    public static uint Type_1FEBC8() => SphereType;
}

// 2026-12-14
public sealed class CapsuleVolume : Volume
{
    public Vector4 Centre;
    public float Radius;
    public float RadiusSquared;
    public float HalfLength;
    public Vector4 Start;
    public Vector4 End;

    public override ref Vector4 Sphere => ref Centre;

    public override int TestSegment(in Vector4 start, in Vector4 end, int mode) => TestSegment_1FF528();
    public override int SegmentCrossing(in Vector4 start, in Vector4 end, int mode, ref float share) => SegmentCrossing_1FF530();
    public override int SegmentFirstInside(in Vector4 start, in Vector4 end, int mode, ref float share) => SegmentFirstInside_1FF538();
    public override int None9() => None9_1FF540();
    public override uint Type() => Type_1FEC30();

    // 2026-12-14
    public static int TestSegment_1FF528() => 0;

    // 2026-12-14
    public static int SegmentCrossing_1FF530() => 0;

    // 2026-12-14
    public static int SegmentFirstInside_1FF538() => 0;

    // 2026-12-14
    public static int None9_1FF540() => 0;

    // 2026-12-14
    public static uint Type_1FEC30() => CapsuleType;

    // 2026-12-14
    public static int TestBox_1FF670() => Partly;
}
