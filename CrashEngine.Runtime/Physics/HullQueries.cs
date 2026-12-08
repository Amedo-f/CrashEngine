using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Physics;

// Amedo 2026-09-28
public static class HullQueries
{
    // 2026-12-07
    public static bool SphereInPlanes_1FC818(float radius, ConvexHull hull, in Vector4 centre, ReadOnlySpan<Vector4> planes, ReadOnlySpan<Vector3> vertices,
                                            out Vector4 push)
    {
        push = default;
        int count = hull.Faces.Length;
        Span<float> distances = stackalloc float[64];
        for (int index = 0; index < count; index++)
        {
            float distance = Side(planes[index], centre);
            distances[index] = distance;
            if (radius < distance) return false;
        }

        int scanned = 0, deepest = -1;
        float most = -1e30f;
        if (count != 0 && 0f >= distances[0])
        {
            while (true)
            {
                float distance = distances[scanned];
                if (most < distance)
                {
                    deepest = scanned;
                    most = distance;
                }
                scanned++;
                if (scanned >= count || !(0f >= distances[scanned])) break;
            }
        }
        if (scanned == count && deepest >= 0)
        {
            var plane = planes[deepest];
            float depth = GameMath.Ps2Sub(radius, most);
            push = new Vector4(GameMath.Ps2Mul(plane.X, depth), GameMath.Ps2Mul(plane.Y, depth), GameMath.Ps2Mul(plane.Z, depth), 1f);
            return true;
        }

        for (int index = 0; index < count; index++)
        {
            if (!(0f < distances[index])) continue;
            int start = hull.FaceStart[index];
            int corners = hull.FaceVerts[start];
            var normal = planes[index];
            int corner = 0;
            for (; corner < corners; corner++)
            {
                var first = vertices[hull.FaceVerts[start + 1 + corner]];
                var second = vertices[hull.FaceVerts[corner != corners - 1 ? start + 2 + corner : start + 1]];
                var raised = new Vector4(GameMath.Ps2Add(first.X, normal.X), GameMath.Ps2Add(first.Y, normal.Y), GameMath.Ps2Add(first.Z, normal.Z), 1f);
                var edgePlane = GameMath.PlaneFromTriangle_185DC0(new Vector4(first, 1f), new Vector4(second, 1f), raised);
                if (0f < Side(edgePlane, centre)) break;
            }
            if (corner == corners)
            {
                float depth = GameMath.Ps2Sub(radius, distances[index]);
                push = new Vector4(GameMath.Ps2Mul(normal.X, depth), GameMath.Ps2Mul(normal.Y, depth), GameMath.Ps2Mul(normal.Z, depth), 1f);
                return true;
            }
        }

        var at = new Vector3(centre.X, centre.Y, centre.Z);
        float best = GameMath.Ps2Mul(radius, radius);
        int nearest = -1;
        for (int edge = 0; edge < hull.Edges.Length; edge++)
        {
            var a = vertices[hull.Edges[edge].A];
            var b = vertices[hull.Edges[edge].B];
            var along = EdgeUnit(a, b);
            float centreAlong = GameMath.Ps2Dot(at, along);
            float fromA = GameMath.Ps2Sub(centreAlong, GameMath.Ps2Dot(a, along));
            if (!(GameMath.Ps2Mul(fromA, GameMath.Ps2Sub(centreAlong, GameMath.Ps2Dot(b, along))) < 0f)) continue;
            var across = Across(a, at, along);
            float squared = GameMath.LengthSquared_18AE00(across);
            if (squared >= best) continue;
            nearest = edge;
            best = squared;
        }
        if (nearest != -1)
        {
            var a = vertices[hull.Edges[nearest].A];
            var along = EdgeUnit(a, vertices[hull.Edges[nearest].B]);
            var across = Across(a, at, along);
            float inverse = GameMath.InvLength_11C030(LengthEpsilon, across.X, across.Y, across.Z);
            float gap = GameMath.Ps2Sub(GameMath.Ps2Sqrt(best), radius);
            push = new Vector4(GameMath.Ps2Mul(GameMath.Ps2Mul(across.X, inverse), gap), GameMath.Ps2Mul(GameMath.Ps2Mul(across.Y, inverse), gap),
                               GameMath.Ps2Mul(GameMath.Ps2Mul(across.Z, inverse), gap), 1f);
            return true;
        }

        best = GameMath.Ps2Mul(radius, radius);
        for (int vertex = 0; vertex < hull.Points.Length; vertex++)
        {
            var v = vertices[vertex];
            float x = GameMath.Ps2Sub(v.X, at.X), y = GameMath.Ps2Sub(v.Y, at.Y), z = GameMath.Ps2Sub(v.Z, at.Z);
            float squared = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(x, x), GameMath.Ps2Mul(y, y)), GameMath.Ps2Mul(z, z));
            if (squared < best)
            {
                nearest = vertex;
                best = squared;
            }
        }
        if (nearest == -1) return false;
        var corner3 = vertices[nearest];
        var away = new Vector3(GameMath.Ps2Sub(at.X, corner3.X), GameMath.Ps2Sub(at.Y, corner3.Y), GameMath.Ps2Sub(at.Z, corner3.Z));
        float scale = GameMath.InvLength_11C030(LengthEpsilon, away.X, away.Y, away.Z);
        float reach = GameMath.Ps2Sub(radius, GameMath.Ps2Sqrt(best));
        push = new Vector4(GameMath.Ps2Mul(GameMath.Ps2Mul(away.X, scale), reach), GameMath.Ps2Mul(GameMath.Ps2Mul(away.Y, scale), reach),
                           GameMath.Ps2Mul(GameMath.Ps2Mul(away.Z, scale), reach), 1f);
        return true;
    }

    private static Vector3 EdgeUnit(in Vector3 a, in Vector3 b)
    {
        var d = new Vector3(GameMath.Ps2Sub(b.X, a.X), GameMath.Ps2Sub(b.Y, a.Y), GameMath.Ps2Sub(b.Z, a.Z));
        float inverse = GameMath.InvLength_11C030(LengthEpsilon, d.X, d.Y, d.Z);
        return new Vector3(GameMath.Ps2Mul(d.X, inverse), GameMath.Ps2Mul(d.Y, inverse), GameMath.Ps2Mul(d.Z, inverse));
    }

    private static Vector3 Across(in Vector3 a, in Vector3 centre, in Vector3 along)
    {
        var toA = new Vector3(GameMath.Ps2Sub(a.X, centre.X), GameMath.Ps2Sub(a.Y, centre.Y), GameMath.Ps2Sub(a.Z, centre.Z));
        float share = GameMath.Ps2Dot(toA, along);
        return new Vector3(GameMath.Ps2Sub(toA.X, GameMath.Ps2Mul(along.X, share)), GameMath.Ps2Sub(toA.Y, GameMath.Ps2Mul(along.Y, share)),
                           GameMath.Ps2Sub(toA.Z, GameMath.Ps2Mul(along.Z, share)));
    }

    [ThreadStatic] private static Vector3[]? _unitVertices;
    [ThreadStatic] private static Vector4[]? _unitPlanes;

    // 2026-12-07
    public static bool EllipsoidTouchesHull_1FD178(ConvexHull hull, in Matrix4x4 matrix, in Vector4 radii, in Matrix4x4 hullMatrix, out Vector4 push,
                                                  out Vector4 normal)
    {
        normal = default;
        var local = GameMath.Mul_18E5A0(hullMatrix, GameMath.RigidInverse_18E808(matrix));
        var unscale = Matrix4x4.Identity;
        unscale.M11 = GameMath.Ps2Div(1f, radii.X);
        unscale.M22 = GameMath.Ps2Div(1f, radii.Y);
        unscale.M33 = GameMath.Ps2Div(1f, radii.Z);
        var unit = GameMath.Mul_18E5A0(local, unscale);
        var vertices = _unitVertices ??= new Vector3[64];
        var planes = _unitPlanes ??= new Vector4[64];
        for (int index = 0; index < hull.Points.Length; index++)
        {
            var moved = GameMath.Transform_18E4F0(unit, new Vector4(hull.Points[index], 1f));
            vertices[index] = new Vector3(moved.X, moved.Y, moved.Z);
        }
        for (int index = 0; index < hull.Faces.Length; index++)
        {
            int face = hull.FaceStart[index];
            planes[index] = PlaneFrom3_18D0A0(vertices[hull.FaceVerts[face + 1]], vertices[hull.FaceVerts[face + 2]], vertices[hull.FaceVerts[face + 3]]);
        }
        if (!SphereInPlanes_1FC818(1f, hull, new Vector4(0f, 0f, 0f, 1f), planes.AsSpan(0, hull.Faces.Length), vertices.AsSpan(0, hull.Points.Length), out push))
            return false;

        normal = push;
        push = new Vector4(GameMath.Ps2Mul(push.X, radii.X), GameMath.Ps2Mul(push.Y, radii.Y), GameMath.Ps2Mul(push.Z, radii.Z), push.W);
        normal = new Vector4(GameMath.Ps2Div(normal.X, radii.X), GameMath.Ps2Div(normal.Y, radii.Y), GameMath.Ps2Div(normal.Z, radii.Z), normal.W);
        push = GameMath.Rotate3_18E4B8(matrix, push);
        normal = GameMath.Rotate3_18E4B8(matrix, normal);
        float inverse = GameMath.InvLength_11C030(LengthEpsilon, normal.X, normal.Y, normal.Z);
        normal = new Vector4(GameMath.Ps2Mul(normal.X, inverse), GameMath.Ps2Mul(normal.Y, inverse), GameMath.Ps2Mul(normal.Z, inverse), normal.W);
        return true;
    }

    // 2026-12-07
    public static bool SphereInHull_200890(float radius, ConvexHull hull, in Vector4 centre, out Vector4 push) =>
        SphereInPlanes_1FC818(radius, hull, centre, hull.Faces, hull.Points, out push);

    // Amedo 2026-09-30
    public static bool SphereBox_1F8988(float r, in Vector3 min, in Vector3 max, in Vector3 c, out Vector3 push)
    {
        push = Vector3.Zero;
        if (c.X < GameMath.Ps2Sub(min.X, r) || GameMath.Ps2Add(max.X, r) < c.X || c.Y < GameMath.Ps2Sub(min.Y, r) || GameMath.Ps2Add(max.Y, r) < c.Y // 2026-12-07
            || c.Z < GameMath.Ps2Sub(min.Z, r) || GameMath.Ps2Add(max.Z, r) < c.Z) return false;
        bool o0 = false, o1 = false, o2 = false, o3 = false, o4 = false, o5 = false;
        int count = 0, face = -1;
        float best = -1e30f;
        for (int i = 0; i < 6; i++)
        {
            float d = i switch // 2026-12-07
            {
                0 => GameMath.Ps2Sub(min.X, c.X),
                1 => GameMath.Ps2Sub(c.X, max.X),
                2 => GameMath.Ps2Sub(min.Y, c.Y),
                3 => GameMath.Ps2Sub(c.Y, max.Y),
                4 => GameMath.Ps2Sub(min.Z, c.Z),
                _ => GameMath.Ps2Sub(c.Z, max.Z),
            };
            bool outside = 0f < d;
            switch (i)
            {
                case 0: o0 = outside; break;
                case 1: o1 = outside; break;
                case 2: o2 = outside; break;
                case 3: o3 = outside; break;
                case 4: o4 = outside; break;
                default: o5 = outside; break;
            }
            if (outside) count++;
            else if (best < d)
            {
                best = d;
                face = i;
            }
        }
        if (count == 0)
        {
            float down = GameMath.Ps2Sub(best, r), up = GameMath.Ps2Sub(r, best); // 2026-12-07
            switch (face)
            {
                case 0: push = new Vector3(down, 0f, 0f); break;
                case 1: push = new Vector3(up, 0f, 0f); break;
                case 2: push = new Vector3(0f, down, 0f); break;
                case 3: push = new Vector3(0f, up, 0f); break;
                case 4: push = new Vector3(0f, 0f, down); break;
                case 5: push = new Vector3(0f, 0f, up); break;
            }
            return true;
        }
        if (count == 1)
        {
            // 2026-12-07
            if (o0) push = new Vector3(GameMath.Ps2Sub(GameMath.Ps2Sub(min.X, r), c.X), 0f, 0f);
            else if (o1) push = new Vector3(GameMath.Ps2Sub(GameMath.Ps2Add(max.X, r), c.X), 0f, 0f);
            else if (o2) push = new Vector3(0f, GameMath.Ps2Sub(GameMath.Ps2Sub(min.Y, r), c.Y), 0f);
            else if (o3) push = new Vector3(0f, GameMath.Ps2Sub(GameMath.Ps2Add(max.Y, r), c.Y), 0f);
            else if (o4) push = new Vector3(0f, 0f, GameMath.Ps2Sub(GameMath.Ps2Sub(min.Z, r), c.Z));
            else if (o5) push = new Vector3(0f, 0f, GameMath.Ps2Sub(GameMath.Ps2Add(max.Z, r), c.Z));
            return true;
        }
        float rr = GameMath.Ps2Mul(r, r); // 2026-12-07
        var q = new Vector3(o0 ? min.X : max.X, o2 ? min.Y : max.Y, o4 ? min.Z : max.Z);
        if (count != 2)
        {
            // 2026-12-07
            var v = GameMath.Ps2Sub(c, q);
            float d2 = GameMath.LengthSquared_18AE00(v);
            if (!(d2 < rr)) return false;
            float depth = GameMath.Ps2Sub(r, GameMath.Ps2Sqrt(d2));
            push = GameMath.Ps2Mul(GameMath.Ps2Mul(v, GameMath.InverseLength(v)), depth);
            return true;
        }
        Vector3 axis;
        if (!o0 && !o1)
        {
            q.X = min.X;
            axis = Vector3.UnitX;
        }
        else if (!o2 && !o3)
        {
            q.Y = min.Y;
            axis = Vector3.UnitY;
        }
        else
        {
            q.Z = min.Z;
            axis = Vector3.UnitZ;
        }
        // 2026-12-07
        var e = GameMath.Ps2Sub(q, c);
        float share = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(e.X, axis.X), GameMath.Ps2Mul(e.Y, axis.Y)), GameMath.Ps2Mul(e.Z, axis.Z));
        var w = GameMath.Ps2Sub(e, GameMath.Ps2Mul(axis, share));
        float w2 = GameMath.LengthSquared_18AE00(w);
        if (!(w2 < rr)) return false;
        float gap = GameMath.Ps2Sub(GameMath.Ps2Sqrt(w2), r);
        push = GameMath.Ps2Mul(GameMath.Ps2Mul(w, GameMath.InverseLength(w)), gap);
        return true;
    }

    // Amedo 2026-10-05
    public static Vector4 PlaneFrom3_18D0A0(in Vector3 a, in Vector3 b, in Vector3 c)
    {
        PlaneFrom3_18D0A0(a, b, c, out var plane); // 2026-12-07
        return plane;
    }

    // 2026-12-07
    public static bool PlaneFrom3_18D0A0(in Vector3 a, in Vector3 b, in Vector3 c, out Vector4 plane)
    {
        // Amedo 2026-11-21
        var e1 = new Vector3(GameMath.Ps2Sub(b.X, a.X), GameMath.Ps2Sub(b.Y, a.Y), GameMath.Ps2Sub(b.Z, a.Z));
        var e2 = new Vector3(GameMath.Ps2Sub(c.X, a.X), GameMath.Ps2Sub(c.Y, a.Y), GameMath.Ps2Sub(c.Z, a.Z));
        var n = new Vector3(GameMath.Ps2Sub(GameMath.Ps2Mul(e1.Y, e2.Z), GameMath.Ps2Mul(e2.Y, e1.Z)), GameMath.Ps2Sub(GameMath.Ps2Mul(e1.Z, e2.X), GameMath.Ps2Mul(e2.Z, e1.X)), GameMath.Ps2Sub(GameMath.Ps2Mul(e1.X, e2.Y), GameMath.Ps2Mul(e2.X, e1.Y)));
        float len = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(n.X, n.X), GameMath.Ps2Mul(n.Y, n.Y)), GameMath.Ps2Mul(n.Z, n.Z)));
        float q = GameMath.Ps2Div(1f, len);
        n = new Vector3(GameMath.Ps2Mul(n.X, q), GameMath.Ps2Mul(n.Y, q), GameMath.Ps2Mul(n.Z, q));
        float dot = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(n.X, a.X), GameMath.Ps2Mul(n.Y, a.Y)), GameMath.Ps2Mul(n.Z, a.Z));
        plane = new Vector4(n, GameMath.Ps2Sub(0f, dot)); // 2026-12-07
        return 5e-5f < len; // 2026-12-07
    }

    private const float PlaneTolerance = 5e-05f;
    private const float LengthEpsilon = 2.4999998e-09f;

    // 2026-12-07
    public static bool HullRayCast_1FC470(ConvexHull hull, in Matrix4x4 matrix, in Vector4 start, in Vector4 end, out float share, bool wantHit,
                                         out CollisionWorld.Triangle hit)
    {
        share = 0f;
        hit = default;
        var inverse = GameMath.RigidInverse_18E808(matrix);
        var from = GameMath.Transform_18E4F0(inverse, start);
        var to = GameMath.Transform_18E4F0(inverse, end);
        bool inside = true;
        foreach (var plane in hull.Faces)
        {
            float fromSide = Side(plane, from), toSide = Side(plane, to);
            if (PlaneTolerance < fromSide && PlaneTolerance < toSide) return false;
            if (-PlaneTolerance < fromSide) inside = false;
        }
        if (inside) return false;

        int entryFace = -1;
        float enter = 0f, leave = 1f;
        var from3 = new Vector3(from.X, from.Y, from.Z);
        var to3 = new Vector3(to.X, to.Y, to.Z);
        for (int index = 0; index < hull.Faces.Length; index++)
        {
            var plane = hull.Faces[index];
            bool fromOutside = PlaneTolerance < Side(plane, from3), toOutside = PlaneTolerance < Side(plane, to3);
            if (fromOutside)
            {
                if (toOutside) return false;
                float along = Clip_1FC378(plane, from3, to3, out var crossing);
                enter = GameMath.Ps2Add(enter, GameMath.Ps2Mul(GameMath.Ps2Sub(leave, enter), along));
                entryFace = index;
                from3 = crossing;
            }
            else if (toOutside)
            {
                float along = Clip_1FC378(plane, from3, to3, out var crossing);
                leave = GameMath.Ps2Add(enter, GameMath.Ps2Mul(GameMath.Ps2Sub(leave, enter), along));
                to3 = crossing;
            }
        }
        if (entryFace == -1) return false;

        share = enter;
        if (wantHit)
        {
            int face = hull.FaceStart[entryFace];
            var first = GameMath.Transform_18E4F0(matrix, new Vector4(hull.Points[hull.FaceVerts[face + 1]], 1f));
            var second = GameMath.Transform_18E4F0(matrix, new Vector4(hull.Points[hull.FaceVerts[face + 2]], 1f));
            var third = GameMath.Transform_18E4F0(matrix, new Vector4(hull.Points[hull.FaceVerts[face + 3]], 1f));
            hit = CollisionWorld.MakeCollisionHit_281EB0(first, second, third) with { Surface = hull.Surface }; // 2026-12-08
        }
        return true;
    }

    private static float Side(in Vector4 plane, in Vector4 point) =>
        GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(plane.X, point.X), GameMath.Ps2Mul(plane.Y, point.Y)), GameMath.Ps2Mul(plane.Z, point.Z)), plane.W);

    private static float Side(in Vector4 plane, in Vector3 point) =>
        GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(plane.X, point.X), GameMath.Ps2Mul(plane.Y, point.Y)), GameMath.Ps2Mul(plane.Z, point.Z)), plane.W);

    public static float Clip_1FC378(in Vector4 pl, in Vector3 a, in Vector3 b, out Vector3 q)
    {
        // Amedo 2026-11-21
        float dx = GameMath.Ps2Sub(b.X, a.X), dy = GameMath.Ps2Sub(b.Y, a.Y), dz = GameMath.Ps2Sub(b.Z, a.Z);
        float side = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(pl.X, a.X), GameMath.Ps2Mul(pl.Y, a.Y)), GameMath.Ps2Mul(pl.Z, a.Z)), pl.W);
        float f = GameMath.Ps2Div(-side, GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(pl.X, dx), GameMath.Ps2Mul(pl.Y, dy)), GameMath.Ps2Mul(pl.Z, dz)));
        q = new Vector3(GameMath.Ps2Add(a.X, GameMath.Ps2Mul(dx, f)), GameMath.Ps2Add(a.Y, GameMath.Ps2Mul(dy, f)), GameMath.Ps2Add(a.Z, GameMath.Ps2Mul(dz, f)));
        return f;
    }
}
