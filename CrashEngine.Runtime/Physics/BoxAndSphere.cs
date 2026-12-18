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

    // 2026-12-14
    public static int VolumeHoldsCell_1F9EB0(AgentLab.SceneryTree.Node cell, in MinMaxBox box)
    {
        if (box.Max.X < cell.Min.X || cell.Max.X < box.Min.X || box.Max.Y < cell.Min.Y || cell.Max.Y < box.Min.Y ||
            box.Max.Z < cell.Min.Z || cell.Max.Z < box.Min.Z) return Volume.Apart;
        if (cell.Min.X < box.Min.X && cell.Min.Y < box.Min.Y && cell.Min.Z < box.Min.Z &&
            box.Max.X < cell.Max.X && box.Max.Y < cell.Max.Y && box.Max.Z < cell.Max.Z) return Volume.Inside;
        return Volume.Partly;
    }

    // 2026-12-14
    public static void Bounds_1FED30(in BoxAndSphere box, out Vector4 low, out Vector4 high)
    {
        low = box.Min;
        high = box.Max;
        
    }

    // 2026-12-14
    public static int TestPoint_1F6470(in BoxAndSphere box, in Vector4 point)
    {
        for (int axis = 0; axis < 3; axis++)
        {
            if (box.Max[axis] < point[axis]) return Volume.Apart;
            if (point[axis] < box.Min[axis]) return Volume.Apart;
        }
        float x = Ps2Sub(point.X, box.Centre.X), y = Ps2Sub(point.Y, box.Centre.Y), z = Ps2Sub(point.Z, box.Centre.Z);
        if (-box.Half.X < x && -box.Half.Y < y && -box.Half.Z < z && x < box.Half.X && y < box.Half.Y && z < box.Half.Z)
            return Volume.Inside;
        return Volume.Partly;
    }

    // 2026-12-14
    public static int TestSphere_1FEAF8(in BoxAndSphere box, float radius, in Vector4 centre) =>
        TestSphereInBox_1FED48(radius, in centre, in box.Min, in box.Max);

    // 2026-12-14
    public static int TestSphereInBox_1FED48(float radius, in Vector4 centre, in Vector4 low, in Vector4 high)
    {
        float radiusSquared = Ps2Mul(radius, radius);
        float outside = 0f;
        for (int axis = 0; axis < 3; axis++)
        {
            float value = centre[axis];
            if (value < low[axis])
            {
                float delta = Ps2Sub(value, low[axis]);
                outside = Ps2Add(outside, Ps2Mul(delta, delta));
            }
            else if (high[axis] < value)
            {
                float delta = Ps2Sub(value, high[axis]);
                outside = Ps2Add(outside, Ps2Mul(delta, delta));
            }
        }
        if (0f < outside) return radiusSquared < outside ? Volume.Apart : Volume.Partly;
        return radiusSquared < FaceDistanceSquared_1F6C48(in centre, in low, in high) ? Volume.Inside : Volume.Partly;
    }

    // 2026-12-14
    public static float FaceDistanceSquared_1F6C48(in Vector4 point, in Vector4 low, in Vector4 high)
    {
        float outside = 0f, nearest = 1e30f;
        for (int axis = 0; axis < 3; axis++)
        {
            float value = point[axis];
            float below = Ps2Sub(value, low[axis]), above = Ps2Sub(value, high[axis]);
            float squared = Ps2Min(Ps2Mul(above, above), Ps2Mul(below, below));
            if (value < low[axis] || high[axis] < value)
            {
                nearest = 0f;
                outside = Ps2Add(outside, squared);
            }
            else nearest = Ps2Min(squared, nearest);
        }
        return Ps2Add(nearest, outside);
    }

    // 2026-12-14
    static int Outcode(in Vector4 low, in Vector4 high, in Vector4 point)
    {
        int code = 0;
        for (int bit = 0; bit < 6; bit++)
        {
            int axis = bit >> 1;
            if ((bit & 1) != 0 ? point[axis] < low[axis] : high[axis] < point[axis]) code |= 1 << bit;
        }
        return code;
    }

    // 2026-12-14
    public static int SegmentInBox_1F6968(in Vector4 low, in Vector4 high, in Vector4 start, in Vector4 end)
    {
        int startCode = Outcode(in low, in high, in start), endCode = Outcode(in low, in high, in end);
        if ((startCode | endCode) == 0) return Volume.Inside;
        if ((startCode & endCode) != 0) return Volume.Apart;
        int result = Volume.Apart;
        if ((startCode & 0x3) != 0)
        {
            result = Volume.Partly;
            float plane = (startCode & 0x1) != 0 ? high.X : low.X;
            float share = Ps2Div(Ps2Sub(plane, start.X), Ps2Sub(end.X, start.X));
            float first = Ps2Add(start.Y, Ps2Mul(share, Ps2Sub(end.Y, start.Y)));
            float second = Ps2Add(start.Z, Ps2Mul(share, Ps2Sub(end.Z, start.Z)));
            if (low.Y <= first && first <= high.Y && low.Z <= second && second <= high.Z) return Volume.Partly;
        }
        if ((startCode & 0xC) != 0)
        {
            result = Volume.Partly;
            float plane = (startCode & 0x4) != 0 ? high.Y : low.Y;
            float share = Ps2Div(Ps2Sub(plane, start.Y), Ps2Sub(end.Y, start.Y));
            float first = Ps2Add(start.X, Ps2Mul(share, Ps2Sub(end.X, start.X)));
            float second = Ps2Add(start.Z, Ps2Mul(share, Ps2Sub(end.Z, start.Z)));
            if (low.X <= first && first <= high.X && low.Z <= second && second <= high.Z) return Volume.Partly;
        }
        if ((startCode & 0x30) != 0)
        {
            result = Volume.Partly;
            float plane = (startCode & 0x10) != 0 ? high.Z : low.Z;
            float share = Ps2Div(Ps2Sub(plane, start.Z), Ps2Sub(end.Z, start.Z));
            float first = Ps2Add(start.X, Ps2Mul(share, Ps2Sub(end.X, start.X)));
            float second = Ps2Add(start.Y, Ps2Mul(share, Ps2Sub(end.Y, start.Y)));
            if (low.X <= first && first <= high.X && low.Y <= second && second <= high.Y) return Volume.Partly;
        }
        return result;
    }

    // 2026-12-14
    public static int SegmentCrossingBox_1FEF08() => 0;

    // 2026-12-14
    public static int SegmentFirstInsideBox_1FEF10() => 0;

    // 2026-12-14
    public static int TestBox_1F6830(in BoxAndSphere box, in BoxAndSphere other)
    {
        if (other.Max.X < box.Min.X || box.Max.X < other.Min.X || other.Max.Y < box.Min.Y || box.Max.Y < other.Min.Y ||
            other.Max.Z < box.Min.Z || box.Max.Z < other.Min.Z) return Volume.Apart;
        if (box.Min.X < other.Min.X && box.Min.Y < other.Min.Y && box.Min.Z < other.Min.Z &&
            other.Max.X < box.Max.X && other.Max.Y < box.Max.Y && other.Max.Z < box.Max.Z) return Volume.Inside;
        return Volume.Partly;
    }

    // 2026-12-14
    public static int TestSphereVolume_1FEE40(in BoxAndSphere box, SphereVolume other)
    {
        Vector4 centre = other.Centre;
        return TestSphere_1FEAF8(in box, other.Centre.W, in centre);
    }

    // 2026-12-14
    public static int TestCapsule_1F6748(in BoxAndSphere box, CapsuleVolume other)
    {
        float squared = SegmentBoxDistanceSquared_1FEF40(in box, in other.Start, in other.End, out _, out _);
        if (0f < squared) return other.RadiusSquared < squared ? Volume.Apart : Volume.Partly;
        float radius = other.Radius;
        if (TestSphere_1FEAF8(in box, radius, in other.Start) != Volume.Inside) return Volume.Partly;
        return TestSphere_1FEAF8(in box, radius, in other.End) == Volume.Inside ? Volume.Inside : Volume.Partly;
    }

    // 2026-12-14
    public static int TestVolume_1F6610(in BoxAndSphere box, Volume other)
    {
        ref Vector4 sphere = ref other.Sphere;
        float x = Ps2Sub(box.Centre.X, sphere.X), y = Ps2Sub(box.Centre.Y, sphere.Y), z = Ps2Sub(box.Centre.Z, sphere.Z);
        float reach = Ps2Add(box.Centre.W, sphere.W);
        if (!(Ps2Add(Ps2Add(Ps2Mul(x, x), Ps2Mul(y, y)), Ps2Mul(z, z)) <= Ps2Mul(reach, reach))) return Volume.Apart;
        switch (other.Type())
        {
            case 0x1600:
            case Volume.BoxType:
            case 0x1605:
            case 0x160A:
                return TestBox_1F6830(in box, in ((BoxVolume)other).Box);
            case Volume.SphereType:
                return TestSphereVolume_1FEE40(in box, (SphereVolume)other);
            case Volume.CapsuleType:
                return TestCapsule_1F6748(in box, (CapsuleVolume)other);
            case Volume.BySphereType:
                return TestSphere_1FEAF8(in box, other.Sphere.W, in other.Sphere);
            default:
                return Volume.Untested;
        }
    }

    // 2026-12-14
    public static int TransformInto_1FF210(in BoxAndSphere box, in Matrix4x4 matrix, Volume other)
    {
        if (other.Type() == Volume.BySphereType)
        {
            TransformIntoBySphere_1FF2F0();
            return 1;
        }
        if (other.Type() != Volume.BoxType) return 0;
        ref BoxAndSphere moved = ref ((BoxVolume)other).Box;
        moved.Min = AddMatrixPosition_18BFB0(in matrix, in box.Min);
        moved.Max = AddMatrixPosition_18BFB0(in matrix, in box.Max);
        moved.Half = box.Half;
        moved.Centre = AddMatrixPosition_18BFB0(in matrix, in box.Centre);
        moved.Centre.W = box.Centre.W;
        return 1;
    }

    // 2026-12-14
    public static void TransformIntoBySphere_1FF2F0() { }

    // 2026-12-14
    public static float SegmentBoxDistanceSquared_1FEF40(in BoxAndSphere box, in Vector4 start, in Vector4 end, out float share, out Vector4 nearest)
    {
        float x = -box.Centre.X, y = -box.Centre.Y, z = -box.Centre.Z;
        Vector4 localStart = start, localEnd = end;
        localStart.X = Ps2Add(localStart.X, x);
        localStart.Y = Ps2Add(localStart.Y, y);
        localEnd.X = Ps2Add(localEnd.X, x);
        localStart.Z = Ps2Add(localStart.Z, z);
        localEnd.Y = Ps2Add(localEnd.Y, y);
        localEnd.Z = Ps2Add(localEnd.Z, z);
        return LocalSegmentBoxDistanceSquared_1FF000(in box, in localStart, in localEnd, out share, out nearest);
    }

    // 2026-12-14
    public static float LocalSegmentBoxDistanceSquared_1FF000(in BoxAndSphere box, in Vector4 start, in Vector4 end, out float share, out Vector4 nearest)
    {
        float squared = LineBoxDistanceSquared_1F6D80(in box, in start, in end, out float along, out Vector4 point);
        if (0f <= along)
        {
            if (along <= 1f)
            {
                share = along;
                nearest = point;
                return squared;
            }
            squared = PointBoxDistanceSquared_1FF0D8(in box, in end, out nearest);
            share = 1f;
            return squared;
        }
        squared = PointBoxDistanceSquared_1FF0D8(in box, in start, out nearest);
        share = 0f;
        return squared;
    }

    // 2026-12-14
    static void ClampToExtent(in Vector4 extents, int axis, ref Vector4 point, ref float squared)
    {
        float extent = extents[axis], value = point[axis];
        if (value < -extent)
        {
            float delta = Ps2Add(value, extent);
            squared = Ps2Add(squared, Ps2Mul(delta, delta));
            point[axis] = -extents[axis];
        }
        else if (extent < value)
        {
            float delta = Ps2Sub(value, extent);
            squared = Ps2Add(squared, Ps2Mul(delta, delta));
            point[axis] = extents[axis];
        }
    }

    // 2026-12-14
    public static float PointBoxDistanceSquared_1FF0D8(in BoxAndSphere box, in Vector4 point, out Vector4 nearest)
    {
        nearest = point;
        float squared = 0f;
        for (int axis = 0; axis < 3; axis++) ClampToExtent(in box.Half, axis, ref nearest, ref squared);
        return squared;
    }

    // 2026-12-14
    public static float LineBoxDistanceSquared_1F6D80(in BoxAndSphere box, in Vector4 start, in Vector4 end, out float share, out Vector4 nearest)
    {
        Vector4 direction = end;
        direction.X = Ps2Sub(direction.X, start.X);
        direction.Y = Ps2Sub(direction.Y, start.Y);
        direction.Z = Ps2Sub(direction.Z, start.Z);
        Vector4 point = start;
        int reflected = 0;
        for (int axis = 0; axis < 3; axis++)
        {
            if (direction[axis] < 0f)
            {
                point[axis] = -point[axis];
                direction[axis] = -direction[axis];
                reflected |= 1 << axis;
            }
        }
        float squared = 0f;
        if (0f < direction.X)
        {
            if (0f < direction.Y)
            {
                if (0f < direction.Z) LineBoxNoZeros_1F7608(in box, ref point, in direction, out share, ref squared);
                else LineBoxOneZero_1F7738(in box, 0, 1, 2, ref point, in direction, out share, ref squared);
            }
            else if (0f < direction.Z) LineBoxOneZero_1F7738(in box, 0, 2, 1, ref point, in direction, out share, ref squared);
            else LineBoxTwoZeros_1F7970(in box, 0, 1, 2, ref point, in direction, out share, ref squared);
        }
        else if (0f < direction.Y)
        {
            if (0f < direction.Z) LineBoxOneZero_1F7738(in box, 1, 2, 0, ref point, in direction, out share, ref squared);
            else LineBoxTwoZeros_1F7970(in box, 1, 0, 2, ref point, in direction, out share, ref squared);
        }
        else if (0f < direction.Z) LineBoxTwoZeros_1F7970(in box, 2, 0, 1, ref point, in direction, out share, ref squared);
        else
        {
            LineBoxThreeZeros_1F7AB8(in box, ref point, ref squared);
            share = 0f;
        }
        for (int axis = 0; axis < 3; axis++)
            if ((reflected & (1 << axis)) != 0) point[axis] = -point[axis];
        nearest = point;
        return squared;
    }

    // 2026-12-14
    public static void LineThroughBoxFace_1F6FE8(in BoxAndSphere box, int i0, int i1, int i2, ref Vector4 point, in Vector4 direction,
                                                 in Vector4 lessExtents, out float share, ref float squared)
    {
        ref readonly Vector4 extents = ref box.Half;
        float d0 = direction[i0], d1 = direction[i1], d2 = direction[i2];
        float pme0 = lessExtents[i0];
        float ppe1 = Ps2Add(point[i1], extents[i1]);
        float ppe2 = Ps2Add(point[i2], extents[i2]);
        float lengthSquared, along, edge, offset, delta, parameter;
        bool onI1;
        if (Ps2Mul(d1, pme0) <= Ps2Mul(d0, ppe1))
        {
            if (Ps2Mul(d2, pme0) <= Ps2Mul(d0, ppe2))
            {
                point[i0] = extents[i0];
                float inverse = Ps2Div(1f, d0);
                point[i1] = Ps2Sub(point[i1], Ps2Mul(Ps2Mul(d1, pme0), inverse));
                point[i2] = Ps2Sub(point[i2], Ps2Mul(Ps2Mul(d2, pme0), inverse));
                share = Ps2Mul(-pme0, inverse);
                return;
            }
            lengthSquared = Ps2Add(Ps2Mul(d0, d0), Ps2Mul(d2, d2));
            along = Ps2Sub(Ps2Mul(lengthSquared, ppe1), Ps2Mul(d1, Ps2Add(Ps2Mul(d0, pme0), Ps2Mul(d2, ppe2))));
            onI1 = true;
        }
        else if (Ps2Mul(d2, pme0) <= Ps2Mul(d0, ppe2))
        {
            lengthSquared = Ps2Add(Ps2Mul(d0, d0), Ps2Mul(d1, d1));
            along = Ps2Sub(Ps2Mul(lengthSquared, ppe2), Ps2Mul(d2, Ps2Add(Ps2Mul(d0, pme0), Ps2Mul(d1, ppe1))));
            onI1 = false;
        }
        else
        {
            lengthSquared = Ps2Add(Ps2Mul(d0, d0), Ps2Mul(d2, d2));
            along = Ps2Sub(Ps2Mul(lengthSquared, ppe1), Ps2Mul(d1, Ps2Add(Ps2Mul(d0, pme0), Ps2Mul(d2, ppe2))));
            onI1 = true;
            if (!(0f <= along))
            {
                lengthSquared = Ps2Add(Ps2Mul(d0, d0), Ps2Mul(d1, d1));
                along = Ps2Sub(Ps2Mul(lengthSquared, ppe2), Ps2Mul(d2, Ps2Add(Ps2Mul(d0, pme0), Ps2Mul(d1, ppe1))));
                onI1 = false;
                if (!(0f <= along))
                {
                    lengthSquared = Ps2Add(lengthSquared, Ps2Mul(d2, d2));
                    delta = Ps2Add(Ps2Add(Ps2Mul(d0, pme0), Ps2Mul(d1, ppe1)), Ps2Mul(d2, ppe2));
                    parameter = Ps2Div(-delta, lengthSquared);
                    squared = Ps2Add(squared, Ps2Add(Ps2Add(Ps2Add(Ps2Mul(pme0, pme0), Ps2Mul(ppe1, ppe1)), Ps2Mul(ppe2, ppe2)), Ps2Mul(delta, parameter)));
                    share = parameter;
                    point[i0] = extents[i0];
                    point[i1] = -extents[i1];
                    point[i2] = -extents[i2];
                    return;
                }
            }
        }
        if (onI1)
        {
            if (along <= Ps2Mul(Ps2Add(lengthSquared, lengthSquared), extents[i1]))
            {
                edge = Ps2Div(along, lengthSquared);
                lengthSquared = Ps2Add(lengthSquared, Ps2Mul(d1, d1));
                offset = Ps2Sub(ppe1, edge);
                delta = Ps2Add(Ps2Add(Ps2Mul(d0, pme0), Ps2Mul(d1, offset)), Ps2Mul(d2, ppe2));
                parameter = Ps2Div(-delta, lengthSquared);
                squared = Ps2Add(squared, Ps2Add(Ps2Add(Ps2Add(Ps2Mul(pme0, pme0), Ps2Mul(offset, offset)), Ps2Mul(ppe2, ppe2)), Ps2Mul(delta, parameter)));
                share = parameter;
                point[i0] = extents[i0];
                point[i1] = Ps2Sub(edge, extents[i1]);
                point[i2] = -extents[i2];
                return;
            }
            float pme1 = lessExtents[i1];
            lengthSquared = Ps2Add(lengthSquared, Ps2Mul(d1, d1));
            delta = Ps2Add(Ps2Add(Ps2Mul(d0, pme0), Ps2Mul(d1, pme1)), Ps2Mul(d2, ppe2));
            parameter = Ps2Div(-delta, lengthSquared);
            squared = Ps2Add(squared, Ps2Add(Ps2Add(Ps2Add(Ps2Mul(pme0, pme0), Ps2Mul(pme1, pme1)), Ps2Mul(ppe2, ppe2)), Ps2Mul(delta, parameter)));
            share = parameter;
            point[i0] = extents[i0];
            point[i1] = extents[i1];
            point[i2] = -extents[i2];
            return;
        }
        if (along <= Ps2Mul(Ps2Add(lengthSquared, lengthSquared), extents[i2]))
        {
            edge = Ps2Div(along, lengthSquared);
            lengthSquared = Ps2Add(lengthSquared, Ps2Mul(d2, d2));
            offset = Ps2Sub(ppe2, edge);
            delta = Ps2Add(Ps2Add(Ps2Mul(d0, pme0), Ps2Mul(d1, ppe1)), Ps2Mul(d2, offset));
            parameter = Ps2Div(-delta, lengthSquared);
            squared = Ps2Add(squared, Ps2Add(Ps2Add(Ps2Add(Ps2Mul(pme0, pme0), Ps2Mul(ppe1, ppe1)), Ps2Mul(offset, offset)), Ps2Mul(delta, parameter)));
            share = parameter;
            point[i0] = extents[i0];
            point[i1] = -extents[i1];
            point[i2] = Ps2Sub(edge, extents[i2]);
            return;
        }
        float pme2 = lessExtents[i2];
        lengthSquared = Ps2Add(lengthSquared, Ps2Mul(d2, d2));
        delta = Ps2Add(Ps2Add(Ps2Mul(d0, pme0), Ps2Mul(d1, ppe1)), Ps2Mul(d2, pme2));
        parameter = Ps2Div(-delta, lengthSquared);
        squared = Ps2Add(squared, Ps2Add(Ps2Add(Ps2Add(Ps2Mul(pme0, pme0), Ps2Mul(ppe1, ppe1)), Ps2Mul(pme2, pme2)), Ps2Mul(delta, parameter)));
        share = parameter;
        point[i0] = extents[i0];
        point[i1] = -extents[i1];
        point[i2] = extents[i2];
    }

    // 2026-12-14
    public static void LineBoxNoZeros_1F7608(in BoxAndSphere box, ref Vector4 point, in Vector4 direction, out float share, ref float squared)
    {
        Vector4 lessExtents = point;
        lessExtents.X = Ps2Sub(lessExtents.X, box.Half.X);
        lessExtents.Y = Ps2Sub(lessExtents.Y, box.Half.Y);
        lessExtents.Z = Ps2Sub(lessExtents.Z, box.Half.Z);
        if (Ps2Mul(direction.X, lessExtents.Y) <= Ps2Mul(direction.Y, lessExtents.X))
        {
            if (Ps2Mul(direction.X, lessExtents.Z) <= Ps2Mul(direction.Z, lessExtents.X))
                LineThroughBoxFace_1F6FE8(in box, 0, 1, 2, ref point, in direction, in lessExtents, out share, ref squared);
            else
                LineThroughBoxFace_1F6FE8(in box, 2, 0, 1, ref point, in direction, in lessExtents, out share, ref squared);
        }
        else if (Ps2Mul(direction.Y, lessExtents.Z) <= Ps2Mul(direction.Z, lessExtents.Y))
            LineThroughBoxFace_1F6FE8(in box, 1, 2, 0, ref point, in direction, in lessExtents, out share, ref squared);
        else
            LineThroughBoxFace_1F6FE8(in box, 2, 0, 1, ref point, in direction, in lessExtents, out share, ref squared);
    }

    // 2026-12-14
    public static void LineBoxOneZero_1F7738(in BoxAndSphere box, int i0, int i1, int i2, ref Vector4 point, in Vector4 direction,
                                             out float share, ref float squared)
    {
        ref readonly Vector4 extents = ref box.Half;
        float d0 = direction[i0], d1 = direction[i1];
        float pme0 = Ps2Sub(point[i0], extents[i0]);
        float pme1 = Ps2Sub(point[i1], extents[i1]);
        float across0 = Ps2Mul(d1, pme0), across1 = Ps2Mul(d0, pme1);
        if (across1 <= across0)
        {
            point[i0] = extents[i0];
            float ppe1 = Ps2Add(point[i1], extents[i1]);
            float past = Ps2Sub(across0, Ps2Mul(d0, ppe1));
            if (0f <= past)
            {
                float inverse = Ps2Div(1f, Ps2Add(Ps2Mul(d0, d0), Ps2Mul(d1, d1)));
                squared = Ps2Add(squared, Ps2Mul(Ps2Mul(past, past), inverse));
                point[i1] = -extents[i1];
                share = Ps2Mul(-Ps2Add(Ps2Mul(d0, pme0), Ps2Mul(d1, ppe1)), inverse);
            }
            else
            {
                float inverse = Ps2Div(1f, d0);
                point[i1] = Ps2Sub(point[i1], Ps2Mul(across0, inverse));
                share = Ps2Mul(-pme0, inverse);
            }
        }
        else
        {
            point[i1] = extents[i1];
            float ppe0 = Ps2Add(point[i0], extents[i0]);
            float past = Ps2Sub(across1, Ps2Mul(d1, ppe0));
            if (0f <= past)
            {
                float inverse = Ps2Div(1f, Ps2Add(Ps2Mul(d0, d0), Ps2Mul(d1, d1)));
                squared = Ps2Add(squared, Ps2Mul(Ps2Mul(past, past), inverse));
                point[i0] = -extents[i0];
                share = Ps2Mul(-Ps2Add(Ps2Mul(d0, ppe0), Ps2Mul(d1, pme1)), inverse);
            }
            else
            {
                float inverse = Ps2Div(1f, d1);
                point[i0] = Ps2Sub(point[i0], Ps2Mul(across1, inverse));
                share = Ps2Mul(-pme1, inverse);
            }
        }
        ClampToExtent(in extents, i2, ref point, ref squared);
    }

    // 2026-12-14
    public static void LineBoxTwoZeros_1F7970(in BoxAndSphere box, int i0, int i1, int i2, ref Vector4 point, in Vector4 direction,
                                              out float share, ref float squared)
    {
        share = Ps2Div(Ps2Sub(box.Half[i0], point[i0]), direction[i0]);
        point[i0] = box.Half[i0];
        ClampToExtent(in box.Half, i1, ref point, ref squared);
        float value = point[i2];
        if (value < -box.Half[i2])
        {
            float delta = Ps2Add(value, box.Half[i2]);
            squared = Ps2Add(squared, Ps2Mul(delta, delta));
            point[i1] = -box.Half[i2];
        }
        else if (box.Half[i2] < value)
        {
            float delta = Ps2Sub(value, box.Half[i2]);
            squared = Ps2Add(squared, Ps2Mul(delta, delta));
            point[i2] = box.Half[i2];
        }
    }

    // 2026-12-14
    public static void LineBoxThreeZeros_1F7AB8(in BoxAndSphere box, ref Vector4 point, ref float squared)
    {
        for (int axis = 0; axis < 3; axis++) ClampToExtent(in box.Half, axis, ref point, ref squared);
    }
}
