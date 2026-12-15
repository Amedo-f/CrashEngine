using System.Numerics;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Physics;

// 2026-12-07
public sealed partial class CollisionWorld
{
    private const float WithinEdge = 0.001f;

    // 2026-12-07
    public static bool SphereTouchesTriangle_27F980(float radius, in Triangle triangle, in Vector3 centre, out Vector3 result)
    {
        result = centre;
        Vector3 a = triangle.A, b = triangle.B, c = triangle.C;
        var sphereMin = new Vector3(Ps2Sub(centre.X, radius), Ps2Sub(centre.Y, radius), Ps2Sub(centre.Z, radius));
        var sphereMax = new Vector3(Ps2Add(centre.X, radius), Ps2Add(centre.Y, radius), Ps2Add(centre.Z, radius));
        TriangleBounds_201400(out var tmin, out var tmax, a, b, c); // 2026-12-14
        if (!Overlap(tmin, tmax, sphereMin, sphereMax)) return false;
        var plane = HullQueries.PlaneFrom3_18D0A0(a, b, c);
        float distance = PlaneAt(plane, centre);
        if (radius < distance) return false;
        float negative = -radius;
        if (distance < negative) return false;

        var normal = new Vector4(plane.X, plane.Y, plane.Z, 1f);
        var va = new Vector4(a, triangle.WA);
        var vb = new Vector4(b, triangle.WB);
        var vc = new Vector4(c, triangle.WC);
        PlaneThroughEdge_186050(out var edgePlane, va, vb, normal);
        float outside0 = PlaneAt(edgePlane, centre);
        PlaneThroughEdge_186050(out edgePlane, vb, vc, normal);
        float outside1 = PlaneAt(edgePlane, centre);
        PlaneThroughEdge_186050(out edgePlane, vc, va, normal);
        float outside2 = PlaneAt(edgePlane, centre);
        if (outside0 < WithinEdge && outside1 < WithinEdge && outside2 < WithinEdge)
        {
            float depth = Ps2Add(PlaneAt(plane, centre), radius);
            result = new Vector3(Ps2Sub(centre.X, Ps2Mul(normal.X, depth)), Ps2Sub(centre.Y, Ps2Mul(normal.Y, depth)), Ps2Sub(centre.Z, Ps2Mul(normal.Z, depth)));
            return true;
        }

        if (radius < outside0 || radius < outside1 || radius < outside2) return false;

        float squaredRadius = Ps2Mul(radius, radius);
        var edge0 = Unit(Ps2Sub(b, a));
        var edge1 = Unit(Ps2Sub(c, b));
        var edge2 = Unit(Ps2Sub(a, c));
        int nearest = 0;
        for (; nearest < 3; nearest++)
        {
            float outside = nearest == 0 ? outside0 : nearest == 1 ? outside1 : outside2;
            if (!(0f < outside)) continue;
            var along = nearest == 0 ? edge0 : nearest == 1 ? edge1 : edge2;
            var start = PlaneFromNormal_18D178(along, nearest == 0 ? va : nearest == 1 ? vb : vc);
            var finish = PlaneFromNormal_18D178(along, nearest == 0 ? vb : nearest == 1 ? vc : va);
            if (0f < PlaneAt(start, centre) && PlaneAt(finish, centre) < 0f) break;
        }

        if (nearest != 3)
        {
            var vertex = nearest == 0 ? a : nearest == 1 ? b : c;
            var along = nearest == 0 ? edge0 : nearest == 1 ? edge1 : edge2;
            var toVertex = Ps2Sub(vertex, centre);
            float share = Ps2Add(Ps2Add(Ps2Mul(toVertex.X, along.X), Ps2Mul(toVertex.Y, along.Y)), Ps2Mul(toVertex.Z, along.Z));
            var toEdge = new Vector3(Ps2Sub(toVertex.X, Ps2Mul(along.X, share)), Ps2Sub(toVertex.Y, Ps2Mul(along.Y, share)), Ps2Sub(toVertex.Z, Ps2Mul(along.Z, share)));
            float squared = LengthSquared_18AE00(toEdge);
            if (!(squared < squaredRadius)) return false;
            float inverse = InvLength_11C030(LengthEpsilon, toEdge.X, toEdge.Y, toEdge.Z);
            float gap = Ps2Sub(Ps2Sqrt(squared), radius);
            result = new Vector3(Ps2Add(centre.X, Ps2Mul(Ps2Mul(toEdge.X, inverse), gap)), Ps2Add(centre.Y, Ps2Mul(Ps2Mul(toEdge.Y, inverse), gap)),
                                 Ps2Add(centre.Z, Ps2Mul(Ps2Mul(toEdge.Z, inverse), gap)));
            return true;
        }

        int vertexIndex = -1;
        float best = Far;
        for (int index = 0; index < 3; index++)
        {
            float squared = LengthSquared_18AE00(Ps2Sub(index == 0 ? a : index == 1 ? b : c, centre));
            if (squared < best)
            {
                best = squared;
                vertexIndex = index;
            }
        }
        if (vertexIndex == -1) return false;

        var at = vertexIndex == 0 ? a : vertexIndex == 1 ? b : c;
        var toAt = Ps2Sub(at, centre);
        if (!(LengthSquared_18AE00(toAt) < squaredRadius)) return false;
        float scale = InvLength_11C030(LengthEpsilon, toAt.X, toAt.Y, toAt.Z);
        result = new Vector3(Ps2Add(at.X, Ps2Mul(Ps2Mul(toAt.X, scale), negative)), Ps2Add(at.Y, Ps2Mul(Ps2Mul(toAt.Y, scale), negative)),
                             Ps2Add(at.Z, Ps2Mul(Ps2Mul(toAt.Z, scale), negative)));
        return true;
    }

    private static Vector4 Unit(in Vector3 v)
    {
        float inverse = InvLength_11C030(LengthEpsilon, v.X, v.Y, v.Z);
        return new Vector4(Ps2Mul(v.X, inverse), Ps2Mul(v.Y, inverse), Ps2Mul(v.Z, inverse), 1f);
    }

    // 2026-12-07
    public static bool EllipsoidTouchesTriangle_280258(float radiusX, float radiusY, float radiusZ, in Triangle triangle, in Matrix4x4 matrix, out Vector3 result)
    {
        var inverse = RigidInverse_18E808(matrix);
        var scale = Matrix4x4.Identity;
        scale.M11 = Ps2Div(1f, radiusX);
        scale.M22 = Ps2Div(1f, radiusY);
        scale.M33 = Ps2Div(1f, radiusZ);
        var local = TransformCollisionHit_281E50(TransformCollisionHit_281E50(triangle, inverse), scale); // 2026-12-08
        if (!SphereTouchesTriangle_27F980(1f, local, Vector3.Zero, out var touched))
        {
            result = default;
            return false;
        }
        var world = Transform_18E4F0(matrix, new Vector4(Ps2Mul(touched.X, radiusX), Ps2Mul(touched.Y, radiusY), Ps2Mul(touched.Z, radiusZ), 1f));
        result = new Vector3(world.X, world.Y, world.Z);
        return true;
    }

    // 2026-12-07
    public static void AccelerateOnSurface_27E2E8(in Surface surface, float seconds, ref Vector3 velocity, in Vector3 wanted, in Vector3 normal)
    {
        float pullX = 0f, pullZ = 0f;
        if (0f < surface.Slide && normal.Y < surface.SlideLimit)
        {
            float inverse = InvLength_11C030(LengthEpsilon, normal.X, 0f, normal.Z);
            float across = Ps2Sqrt(Ps2Add(Ps2Mul(normal.X, normal.X), Ps2Mul(normal.Z, normal.Z)));
            float share = Ps2Add(across, across);
            if (1f < share) share = 1f;
            pullX = Ps2Mul(Ps2Mul(Ps2Mul(normal.X, inverse), surface.Slide), share);
            pullZ = Ps2Mul(Ps2Mul(Ps2Mul(normal.Z, inverse), surface.Slide), share);
        }

        velocity.X = Ps2Add(velocity.X, Ps2Mul(pullX, seconds));
        velocity.Z = Ps2Add(velocity.Z, Ps2Mul(pullZ, seconds));
        float wayX = Ps2Add(Ps2Sub(wanted.X, velocity.X), surface.Conveyor.X);
        float wayZ = Ps2Add(Ps2Sub(wanted.Z, velocity.Z), surface.Conveyor.Z);
        float most = Ps2Mul(surface.Accel, seconds);
        float length = Ps2Sqrt(Ps2Add(Ps2Mul(wayX, wayX), Ps2Mul(wayZ, wayZ)));
        if (length != 0f)
        {
            float inverse = InvLength_11C030(LengthEpsilon, wayX, 0f, wayZ);
            float step = most < length ? most : length;
            velocity.X = Ps2Add(velocity.X, Ps2Mul(Ps2Mul(wayX, inverse), step));
            velocity.Z = Ps2Add(velocity.Z, Ps2Mul(Ps2Mul(wayZ, inverse), step));
        }

        velocity.Y = wanted.Y;
    }
}
