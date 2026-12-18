using System.Numerics;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.AgentLab;

// 2026-12-17
public sealed class ChunkCulling
{
    public readonly Vector4[] ViewPlanes_3B4580 = new Vector4[6];
    public readonly Vector4[] FarViewPlanes_3B45E0 = new Vector4[6];
    public readonly Vector4[] Planes_80 = new Vector4[21];
    public uint Outside_Vi1, Clipped_Vi2;
    private readonly Vector4[] _planes = new Vector4[6];

    // 2026-12-17
    public void SetViewFrustum_1EEC80(int fov, float near, float far, float aspect)
    {
        ViewFrustumPlanes_200BD8(ViewPlanes_3B4580, fov, near, far, aspect, 1f);
        ViewFrustumPlanes_200BD8(FarViewPlanes_3B45E0, fov, near, far, aspect, 5f);
    }

    // 2026-12-17
    public static void ViewFrustumPlanes_200BD8(Span<Vector4> planes, int fov, float near, float far, float aspect, float scale)
    {
        float tan = Tan_18B968(Trunc(Ps2Mul(CvtSW(fov), 0.5f)));
        float along = Ps2Mul(near, tan);
        float width = Ps2Mul(along, aspect);
        float height = Ps2Mul(along, scale);
        float depth = Ps2Sub(far, near);
        width = Ps2Mul(width, scale);
        var topRight = new Vector4(width, height, near, 1f);
        var topLeft = new Vector4(-width, height, near, 1f);
        var bottomRight = new Vector4(width, -height, near, 1f);
        var bottomLeft = new Vector4(-width, -height, near, 1f);
        var eye = new Vector4(0f, 0f, 0f, 1f);
        FrustumPlanes_200CF0(planes, eye, topRight, bottomRight, bottomLeft, topLeft, depth);
    }

    // 2026-12-17
    public static void FrustumPlanes_200CF0(Span<Vector4> planes, in Vector4 eye, in Vector4 topRight, in Vector4 bottomRight,
        in Vector4 bottomLeft, in Vector4 topLeft, float depth)
    {
        planes[0] = PlaneFromTriangle_185DC0(topRight, bottomLeft, bottomRight);
        var far = PlaneAlongNormal_18D2C0(planes[0], new Vector4(0f, 0f, depth, 1f));
        planes[5] = new Vector4(-far.X, -far.Y, -far.Z, -far.W);
        planes[1] = PlaneFromTriangle_185DC0(eye, bottomRight, topRight);
        planes[2] = PlaneFromTriangle_185DC0(eye, topLeft, bottomLeft);
        planes[3] = PlaneFromTriangle_185DC0(eye, topRight, topLeft);
        planes[4] = PlaneFromTriangle_185DC0(eye, bottomLeft, bottomRight);
    }

    // 2026-12-17
    public static void SetPlaneColumn_1FD760(Span<Vector4> columns, in Vector4 plane, int column)
    {
        columns[0] = WithLane(columns[0], column, MathF.Abs(plane.X));
        columns[1] = WithLane(columns[1], column, MathF.Abs(plane.Y));
        columns[2] = WithLane(columns[2], column, MathF.Abs(plane.Z));
        columns[3] = WithLane(columns[3], column, plane.X);
        columns[4] = WithLane(columns[4], column, plane.Y);
        columns[5] = WithLane(columns[5], column, plane.Z);
        columns[6] = WithLane(columns[6], column, plane.W);
    }

    // 2026-12-17
    public static void SetSidePlaneColumns_200B08(Span<Vector4> columns, ReadOnlySpan<Vector4> planes)
    {
        for (int column = 0; column < 4; column++) SetPlaneColumn_1FD760(columns, planes[column + 1], column);
    }

    // 2026-12-17
    public void LoadChunkPlanes_1E8778(in Matrix4x4 place)
    {
        ViewPlanes_3B4580.CopyTo(_planes, 0);
        TransformPlanes_200E18(_planes, place);
        SetSidePlaneColumns_200B08(Planes_80.AsSpan(0, 7), _planes);
        var near = _planes[0];
        var far = _planes[5];
        FarViewPlanesIn_1EEDC0(place);
        Planes_80.AsSpan(14, 7).Clear();
        SetPlaneColumn_1FD760(Planes_80.AsSpan(14, 7), near, 0);
        SetPlaneColumn_1FD760(Planes_80.AsSpan(14, 7), far, 1);
    }

    // 2026-12-17
    public void LoadPortalPlanes_1E8910(in Matrix4x4 place, ReadOnlySpan<Vector4> portal)
    {
        SetSidePlaneColumns_200B08(Planes_80.AsSpan(0, 7), portal);
        FarViewPlanesIn_1EEDC0(place);
        Planes_80.AsSpan(14, 7).Clear();
        SetPlaneColumn_1FD760(Planes_80.AsSpan(14, 7), TransformPlaneInPlace_18D388(ViewPlanes_3B4580[0], place), 0);
    }

    // 2026-12-17
    private void FarViewPlanesIn_1EEDC0(in Matrix4x4 place)
    {
        FarViewPlanes_3B45E0.CopyTo(_planes, 0);
        TransformPlanes_200E18(_planes, place);
        SetSidePlaneColumns_200B08(Planes_80.AsSpan(7, 7), _planes);
    }

    // 2026-12-17
    public void TestBox_1C0(in Vector4 min, in Vector4 max)
    {
        var p = Planes_80;
        var half = Ps2Mul(Ps2Sub(max, min), 0.5f);
        var center = Ps2Madd(Ps2Mul(min, 0.5f), max, 0.5f);
        var r3 = Ps2Madd(Ps2Madd(Ps2Mul(p[14], half.X), p[15], half.Y), p[16], half.Z);
        var d3 = Ps2Madd(Ps2Madd(Ps2Madd(Ps2Mul(p[17], center.X), p[18], center.Y), p[19], center.Z), p[20], 1f);
        uint out3 = Signs(Ps2Madd(d3, r3, 1f)), part3 = Signs(Ps2Sub(d3, Ps2Mul(r3, 1f)));
        var r1 = Ps2Madd(Ps2Madd(Ps2Mul(p[0], half.X), p[1], half.Y), p[2], half.Z);
        var d1 = Ps2Madd(Ps2Madd(Ps2Madd(Ps2Mul(p[3], center.X), p[4], center.Y), p[5], center.Z), p[6], 1f);
        uint out1 = Signs(Ps2Madd(d1, r1, 1f)), part1 = Signs(Ps2Sub(d1, Ps2Mul(r1, 1f)));
        Outside_Vi1 = (out1 & part1) | (out3 & part3);
        Clipped_Vi2 = out1 | part1 | out3 | part3;
    }

    // 2026-12-17
    public void TestBoxAt_500(in Vector4 min, in Vector4 max, in Matrix4x4 model)
    {
        var p = Planes_80;
        var r0 = Row(model, 0);
        var r1 = Row(model, 1);
        var r2 = Row(model, 2);
        var r3 = Row(model, 3);
        var center = Ps2Madd(Ps2Mul(min, 0.5f), max, 0.5f);
        var half = Ps2Mul(Ps2Sub(max, min), 0.5f);
        var nearX = Across(p[17], p[18], p[19], r0);
        var nearY = Across(p[17], p[18], p[19], r1);
        var nearZ = Across(p[17], p[18], p[19], r2);
        var sideX = Across(p[3], p[4], p[5], r0);
        var sideY = Across(p[3], p[4], p[5], r1);
        var sideZ = Across(p[3], p[4], p[5], r2);
        var nearOffset = Ps2Madd(Across(p[17], p[18], p[19], r3), p[20], 1f);
        var sideOffset = Ps2Madd(Across(p[3], p[4], p[5], r3), p[6], 1f);
        var nearRadius = Ps2Madd(Ps2Madd(Ps2Mul(Abs(nearX), half.X), Abs(nearY), half.Y), Abs(nearZ), half.Z);
        var nearDistance = Ps2Madd(Ps2Madd(Ps2Madd(Ps2Mul(nearX, center.X), nearY, center.Y), nearZ, center.Z), nearOffset, 1f);
        uint outNear = Signs(Ps2Madd(nearDistance, nearRadius, 1f)), partNear = Signs(Ps2Sub(nearDistance, Ps2Mul(nearRadius, 1f)));
        var sideRadius = Ps2Madd(Ps2Madd(Ps2Mul(Abs(sideX), half.X), Abs(sideY), half.Y), Abs(sideZ), half.Z);
        var sideDistance = Ps2Madd(Ps2Madd(Ps2Madd(Ps2Mul(sideX, center.X), sideY, center.Y), sideZ, center.Z), sideOffset, 1f);
        uint outSide = Signs(Ps2Madd(sideDistance, sideRadius, 1f)), partSide = Signs(Ps2Sub(sideDistance, Ps2Mul(sideRadius, 1f)));
        uint nearAny = outNear | partNear;
        Clipped_Vi2 = (outSide & partSide) | (nearAny & 0x40);
        Outside_Vi1 = Clipped_Vi2 | (outNear & partNear);
        if (Outside_Vi1 != 0) return;
        var farX = Across(p[10], p[11], p[12], r0);
        var farY = Across(p[10], p[11], p[12], r1);
        var farZ = Across(p[10], p[11], p[12], r2);
        var farOffset = Ps2Madd(Across(p[10], p[11], p[12], r3), p[13], 1f);
        var farRadius = Ps2Madd(Ps2Madd(Ps2Mul(Abs(farX), half.X), Abs(farY), half.Y), Abs(farZ), half.Z);
        var farDistance = Ps2Madd(Ps2Madd(Ps2Madd(Ps2Mul(farX, center.X), farY, center.Y), farZ, center.Z), farOffset, 1f);
        Clipped_Vi2 = Signs(Ps2Madd(farDistance, farRadius, 1f)) | Signs(Ps2Sub(farDistance, Ps2Mul(farRadius, 1f))) | nearAny;
    }

    // 2026-12-17
    public int Result_1F5FB0() => Outside_Vi1 != 0 ? ChunkView.OutOfView : Clipped_Vi2 != 0 ? ChunkView.PartlyInView : ChunkView.InView;

    private static Vector4 Across(in Vector4 x, in Vector4 y, in Vector4 z, in Vector4 row) => Ps2Madd(Ps2Madd(Ps2Mul(x, row.X), y, row.Y), z, row.Z); // Amedo

    private static Vector4 Row(in Matrix4x4 m, int i) => i switch // Amedo
    {
        0 => new(m.M11, m.M12, m.M13, m.M14),
        1 => new(m.M21, m.M22, m.M23, m.M24),
        2 => new(m.M31, m.M32, m.M33, m.M34),
        _ => new(m.M41, m.M42, m.M43, m.M44),
    };

    private static Vector4 Abs(in Vector4 v) => new(MathF.Abs(v.X), MathF.Abs(v.Y), MathF.Abs(v.Z), MathF.Abs(v.W)); // Amedo

    private static uint Signs(in Vector4 v) => // Amedo
        (BitConverter.SingleToUInt32Bits(v.X) >> 31 << 7) | (BitConverter.SingleToUInt32Bits(v.Y) >> 31 << 6)
        | (BitConverter.SingleToUInt32Bits(v.Z) >> 31 << 5) | (BitConverter.SingleToUInt32Bits(v.W) >> 31 << 4);

    private static Vector4 WithLane(Vector4 v, int lane, float value) // Amedo
    {
        v[lane] = value;
        return v;
    }
}
