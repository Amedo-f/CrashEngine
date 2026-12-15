using System.Numerics;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Physics;

// 2026-12-07
public sealed partial class CollisionWorld
{
    private const float SideTolerance = 0.0001f;
    private const float EdgeMargin = 0.1f;

    private Vector4[]? _planes, _edges; // Amedo 2026-12-07
    private byte[]? _known; // Amedo 2026-12-07

    // 2026-12-07
    public bool CheckCollision_27F4E8(Vector3 start, Vector3 end, uint mask, bool wantTriangle, out Hit hit)
    {
        hit = new Hit { T = Far, Triangle = -1, Surface = -1 };
        if (_nodes.Length == 0) return false;
        if (wantTriangle)
        {
            float distance = Far;
            var position = Vector3.Zero;
            int triangle = -1;
            CheckCollisionRayCast_27F300(0, start, end, mask, ref distance, ref position, ref triangle);
            hit = new Hit { Point = position, T = distance, Triangle = triangle, Surface = triangle >= 0 ? _tris[triangle].Surface : -1 };
            return distance < Far;
        }
        var nearest = new Vector4(0f, 0f, 0f, Far);
        CheckCollisionRayCastFast_27F728(0, start, end, mask, ref nearest);
        if (!(nearest.W < Far)) return false;
        hit = new Hit { Point = new Vector3(nearest.X, nearest.Y, nearest.Z), T = nearest.W, Triangle = -1, Surface = -1 };
        return true;
    }

    // 2026-12-07
    private void CheckCollisionRayCast_27F300(int node, in Vector3 start, in Vector3 end, uint mask, ref float distance, ref Vector3 position,
                                              ref int triangle)
    {
        var n = _nodes[node];
        if (n.First >= 0)
        {
            if (CheckRayIsInsideVolume_1F9480(_nodes[n.First].Min, _nodes[n.First].Max, start, end))
                CheckCollisionRayCast_27F300(n.First, start, end, mask, ref distance, ref position, ref triangle);
            if (CheckRayIsInsideVolume_1F9480(_nodes[n.Second].Min, _nodes[n.Second].Max, start, end))
                CheckCollisionRayCast_27F300(n.Second, start, end, mask, ref distance, ref position, ref triangle);
            return;
        }
        var (count, first) = _groups[~n.First];
        for (int index = 0; index < count; index++)
        {
            var t = _tris[first + index];
            if ((SurfaceMask(t.Surface) & mask) == 0) continue;
            float at = CheckTriangleIntersection_2803D0(_verts[t.A], _verts[t.B], _verts[t.C], start, end, out var point);
            if (!(at < Far) || !(at < distance)) continue;
            distance = at;
            position = point;
            triangle = first + index;
        }
    }

    // 2026-12-07
    private void CheckCollisionRayCastFast_27F728(int node, in Vector3 start, in Vector3 end, uint mask, ref Vector4 nearest)
    {
        var n = _nodes[node];
        if (n.First >= 0)
        {
            if (RayCrossesBox_1F9058(_nodes[n.First].Min, _nodes[n.First].Max, start, end))
                CheckCollisionRayCastFast_27F728(n.First, start, end, mask, ref nearest);
            if (RayCrossesBox_1F9058(_nodes[n.Second].Min, _nodes[n.Second].Max, start, end))
                CheckCollisionRayCastFast_27F728(n.Second, start, end, mask, ref nearest);
            return;
        }
        var (count, first) = _groups[~n.First];
        for (int index = count - 1; index >= 0; index--)
        {
            var t = _tris[first + index];
            if ((SurfaceMask(t.Surface) & mask) == 0) continue;
            RayTriangle_AB8(first + index, _verts[t.A], _verts[t.B], _verts[t.C], start, end, ref nearest);
        }
    }

    // 2026-12-07
    internal static bool InsideBox(in Vector3 min, in Vector3 max, in Vector3 p) => // 2026-12-14
        !(p.X < min.X || p.Y < min.Y || p.Z < min.Z) && !(max.X < p.X || max.Y < p.Y || max.Z < p.Z);

    // 2026-12-07
    private static bool RayMissesBox(in Vector3 min, in Vector3 max, in Vector3 start, in Vector3 end)
    {
        for (int axis = 0; axis < 3; axis++)
            if (start[axis] < min[axis] && end[axis] < min[axis]) return true;
        for (int axis = 0; axis < 3; axis++)
            if (max[axis] < start[axis] && max[axis] < end[axis]) return true;
        return false;
    }

    // 2026-12-07
    private static bool FaceCrossing(in Vector3 min, in Vector3 max, in Vector3 start, in Vector3 end, in Vector3 delta, int axis, float face, out float share)
    {
        share = 0f;
        int other = axis == 0 ? 1 : axis == 1 ? 2 : 0, last = axis == 0 ? 2 : axis == 1 ? 0 : 1;
        float s = start[axis], e = end[axis];
        if (s == e) return false;
        if (!((s < face && face < e) || (e < face && face < s))) return false;
        float t = Ps2Div(Ps2Sub(face, s), Ps2Sub(e, s));
        if (!(0f <= t) || !(t < 1f)) return false;
        var point = Ps2Add(start, Ps2Mul(delta, t));
        share = t;
        return min[other] < point[other] && point[other] < max[other] && min[last] < point[last] && point[last] < max[last];
    }

    // 2026-12-07
    private static bool CheckRayIsInsideVolume_1F9480(in Vector3 min, in Vector3 max, in Vector3 start, in Vector3 end)
    {
        if (InsideBox(min, max, start)) return true;
        if (RayMissesBox(min, max, start, end)) return false;
        float share = Far;
        var delta = Ps2Sub(end, start);
        for (int axis = 0; axis < 3; axis++)
        {
            if (FaceCrossing(min, max, start, end, delta, axis, min[axis], out float t) && t < share) share = t;
            if (FaceCrossing(min, max, start, end, delta, axis, max[axis], out t) && t < share) share = t;
        }
        return share < Far;
    }

    // 2026-12-07
    private static bool RayCrossesBox_1F9058(in Vector3 min, in Vector3 max, in Vector3 start, in Vector3 end)
    {
        if (InsideBox(min, max, start) || InsideBox(min, max, end)) return true;
        if (RayMissesBox(min, max, start, end)) return false;
        var delta = Ps2Sub(end, start);
        for (int axis = 0; axis < 3; axis++)
        {
            if (FaceCrossing(min, max, start, end, delta, axis, min[axis], out _)) return true;
            if (FaceCrossing(min, max, start, end, delta, axis, max[axis], out _)) return true;
        }
        return false;
    }

    // 2026-12-07
    internal static float CheckTriangleIntersection_2803D0(in Vector3 v1, in Vector3 v2, in Vector3 v3, in Vector3 start, in Vector3 end, out Vector3 point)
    {
        point = Vector3.Zero;
        var dir = Ps2Sub(end, start);
        var normal = Ps2Cross(Ps2Sub(v2, v1), Ps2Sub(v3, v1));
        if (-SideTolerance < Ps2Mul(Ps2Dot(Ps2Sub(start, v1), normal), Ps2Dot(Ps2Sub(end, v1), normal))) return Far;
        var c16 = Ps2Cross(dir, Ps2Sub(v2, v1));
        var c21 = Ps2Cross(dir, Ps2Sub(v3, v2));
        var c26 = Ps2Cross(dir, Ps2Sub(v1, v3));
        Span<float> values = stackalloc float[6];
        values[0] = Ps2Dot(Ps2Sub(v1, start), c16);
        values[1] = Ps2Dot(Ps2Sub(v3, start), c16);
        values[2] = Ps2Dot(Ps2Sub(v2, start), c21);
        values[3] = Ps2Dot(Ps2Sub(v1, start), c21);
        values[4] = Ps2Dot(Ps2Sub(v3, start), c26);
        values[5] = Ps2Dot(Ps2Sub(v2, start), c26);
        for (int edge = 0; edge < 6; edge += 2)
            if ((SideTolerance < values[edge] && SideTolerance < values[edge + 1]) || (values[edge] < -SideTolerance && values[edge + 1] < -SideTolerance))
                return Far;
        var plane = HullQueries.PlaneFrom3_18D0A0(v1, v2, v3);
        return HullQueries.Clip_1FC378(plane, start, end, out point);
    }

    // Amedo
    public static bool TriangleListRayCast_2928E8(TriangleCache cache, Vector3 from, Vector3 to, out float t, out Vector3 point, out Triangle triangle)
    {
        float best = Far;
        point = default;
        triangle = default;
        foreach (var tri in cache.Triangles)
        {
            float at = CheckTriangleIntersection_2803D0(tri.A, tri.B, tri.C, from, to, out var hit); // 2026-12-07
            if (!(at < Far) || !(at < best)) continue;
            best = at;
            point = hit;
            triangle = tri;
        }
        t = best;
        return best < Far;
    }

    // 2026-12-07
    private static bool Negative(float value) => BitConverter.SingleToInt32Bits(value) < 0;

    // Amedo 2026-12-07
    private Vector4 CachedPlane(int index, in Vector3 p1, in Vector3 p2, in Vector3 p3)
    {
        var known = _known ??= new byte[_tris.Length];
        var planes = _planes ??= new Vector4[_tris.Length];
        if ((known[index] & 1) == 0) { planes[index] = HullQueries.PlaneFrom3_18D0A0(p1, p2, p3); known[index] |= 1; }
        return planes[index];
    }

    // 2026-12-07
    private static void Edges_AB8(in Vector3 p1, in Vector3 p2, in Vector3 p3, Span<Vector4> edges)
    {
        var normal = Ps2Cross(Ps2Sub(p2, p1), Ps2Sub(p3, p1));
        var c2 = Ps2Cross(normal, Ps2Sub(p3, p2));
        var c1 = Ps2Cross(normal, Ps2Sub(p2, p1));
        var c3 = Ps2Cross(normal, Ps2Sub(p1, p3));
        var u2 = Ps2Mul(c2, Ps2Rsqrt(1f, Ps2Add(Ps2Add(Ps2Mul(c2.X, c2.X), Ps2Mul(c2.Y, c2.Y)), Ps2Mul(c2.Z, c2.Z))));
        var u1 = Ps2Mul(c1, Ps2Rsqrt(1f, Ps2Add(Ps2Add(Ps2Mul(c1.X, c1.X), Ps2Mul(c1.Y, c1.Y)), Ps2Mul(c1.Z, c1.Z))));
        var u3 = Ps2Mul(c3, Ps2Rsqrt(1f, Ps2Add(Ps2Add(Ps2Mul(c3.X, c3.X), Ps2Mul(c3.Y, c3.Y)), Ps2Mul(c3.Z, c3.Z))));
        float d1 = Ps2Add(Ps2Add(Ps2Mul(u1.X, p1.X), Ps2Mul(u1.Y, p1.Y)), Ps2Mul(1f, Ps2Mul(u1.Z, p1.Z)));
        float d2 = Ps2Add(Ps2Add(Ps2Mul(u2.X, p3.X), Ps2Mul(u2.Y, p3.Y)), Ps2Mul(1f, Ps2Mul(u2.Z, p3.Z)));
        float d3 = Ps2Add(Ps2Add(Ps2Mul(u3.X, p1.X), Ps2Mul(u3.Y, p1.Y)), Ps2Mul(1f, Ps2Mul(u3.Z, p1.Z)));
        edges[0] = new Vector4(u1, Ps2Mul(Ps2Sub(0f, d1), 1f));
        edges[1] = new Vector4(u2, Ps2Mul(Ps2Sub(0f, d2), 1f));
        edges[2] = new Vector4(u3, Ps2Mul(Ps2Sub(0f, d3), 1f));
    }

    // 2026-12-07
    private void RayTriangle_AB8(int index, in Vector3 p1, in Vector3 p2, in Vector3 p3, in Vector3 start, in Vector3 end, ref Vector4 nearest)
    {
        var plane = CachedPlane(index, p1, p2, p3); // Amedo 2026-12-07
        var unit = new Vector3(plane.X, plane.Y, plane.Z);
        float ds = Ps2Add(Ps2Dot(start, unit), plane.W);
        float de = Ps2Add(Ps2Dot(end, unit), plane.W);
        if (Negative(ds) == Negative(de)) return;
        float share = Ps2Div(MathF.Abs(ds), Ps2Add(MathF.Abs(ds), MathF.Abs(de)));
        float w = Ps2Add(Ps2Sub(0f, Ps2Mul(0f, share)), Ps2Mul(1f, share));
        if (!Negative(Ps2Sub(w, nearest.W))) return;
        var hit = new Vector4(Ps2Add(Ps2Sub(Ps2Add(start.X, 0f), Ps2Mul(start.X, share)), Ps2Mul(end.X, share)),
                              Ps2Add(Ps2Sub(Ps2Add(start.Y, 0f), Ps2Mul(start.Y, share)), Ps2Mul(end.Y, share)),
                              Ps2Add(Ps2Sub(Ps2Add(start.Z, 0f), Ps2Mul(start.Z, share)), Ps2Mul(end.Z, share)), w);
        var edges = (_edges ??= new Vector4[_tris.Length * 3]).AsSpan(index * 3, 3); // Amedo 2026-12-07
        if ((_known![index] & 2) == 0) { Edges_AB8(p1, p2, p3, edges); _known[index] |= 2; } // Amedo 2026-12-07
        float margin = Ps2Mul(1f, EdgeMargin);
        foreach (var e in edges)
            if (Negative(Ps2Add(Ps2Add(Ps2Add(Ps2Add(e.W, Ps2Mul(e.X, hit.X)), Ps2Mul(e.Y, hit.Y)), Ps2Mul(e.Z, hit.Z)), margin))) return;
        nearest = hit;
    }
}
