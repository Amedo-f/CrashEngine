using System.Numerics;
using CrashEngine.Core;
using TwinBoundingBoxBuilder = Twinsanity.TwinsanityInterchange.Common.TwinBoundingBoxBuilder;

namespace CrashEngine.Runtime.Physics;

// Amedo 2026-09-27
public sealed class ConvexHull
{
    private const float Far = 1e30f;

    public Vector3[] Points = [];
    public Vector4[] Faces = [];
    public Vector3[] EdgeDirs = [];
    public Vector3[] Normals = [];
    public (byte A, byte B)[] Edges = [];
    public byte[] FaceStart = [];
    public byte[] FaceVerts = [];
    public short Surface; // 2026-12-07

    public static ConvexHull From(TwinBoundingBoxBuilder b) => new()
    {
        Points    = b.BoundingBoxPoints.Select(v => new Vector3(v.X, v.Y, v.Z)).ToArray(),
        Faces     = b.UnkVectors1.Select(v => new Vector4(v.X, v.Y, v.Z, v.W)).ToArray(),
        EdgeDirs  = b.UnkVectors2.Select(v => new Vector3(v.X, v.Y, v.Z)).ToArray(),
        Normals   = b.UnkVectors3.Select(v => new Vector3(v.X, v.Y, v.Z)).ToArray(),
        Edges     = b.UnkShorts.Select(s => ((byte)(s & 0xFF), (byte)(s >> 8))).ToArray(),
        FaceStart = b.UnkBytes1.ToArray(),
        FaceVerts = b.UnkBytes2.ToArray(),
    };

    private const float OnHullPlane = 5e-05f;
    private const float LengthEpsilon = 2.4999998e-09f;

    // 2026-12-07
    public bool IsPointInsideHull_2004F0(in Vector4 point)
    {
        foreach (var plane in Faces)
            if (GameMath.PlaneSide_18D240(OnHullPlane, plane, point) == 1) return false;
        return true;
    }

    // 2026-12-07
    public bool IsPointInsideHullAt_200598(in Vector4 point, in Matrix4x4 matrix)
    {
        var moved = GameMath.Transform_18E4F0(matrix, point);
        foreach (var plane in Faces)
            if (GameMath.PlaneSide_18D240(OnHullPlane, plane, moved) == 1) return false;
        return true;
    }

    // 2026-12-07
    public int HullSideOfPlane_2003E0(in Matrix4x4 matrix, in Vector4 plane)
    {
        bool front = false, behind = false;
        foreach (var vertex in Points)
        {
            var moved = GameMath.Transform_18E4F0(matrix, new Vector4(vertex, 1f));
            float distance = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(plane.X, moved.X), GameMath.Ps2Mul(plane.Y, moved.Y)),
                                                             GameMath.Ps2Mul(plane.Z, moved.Z)), plane.W);
            if (distance < 0f) behind = true;
            else front = true;
            if (behind && front) return 0;
        }
        return front ? 1 : -1;
    }

    // 2026-12-07
    public bool HullsSeparatedAlongAxis_1FBF18(in Vector4 axis, ReadOnlySpan<Vector4> points, bool wantDepth, out float depth)
    {
        depth = 0f;
        var along = new Vector3(axis.X, axis.Y, axis.Z);
        float hullMin = Far, hullMax = -Far, pointsMin = Far, pointsMax = -Far;
        foreach (var vertex in Points)
        {
            float at = GameMath.Ps2Dot(along, vertex);
            if (at < hullMin) hullMin = at;
            if (hullMax < at) hullMax = at;
        }
        foreach (var point in points)
        {
            float at = GameMath.Ps2Dot(along, new Vector3(point.X, point.Y, point.Z));
            if (at < pointsMin) pointsMin = at;
            if (pointsMax < at) pointsMax = at;
        }
        if (hullMin < pointsMin)
        {
            if (hullMax < pointsMin) return true;
            if (wantDepth)
            {
                if (pointsMax < hullMax)
                {
                    float forward = GameMath.Ps2Sub(hullMax, pointsMin), back = GameMath.Ps2Sub(pointsMax, hullMin);
                    depth = back > forward ? forward : -back;
                }
                else depth = GameMath.Ps2Sub(pointsMin, hullMax);
            }
            return false;
        }
        if (pointsMax < hullMin) return true;
        if (wantDepth)
        {
            if (pointsMax < hullMax) depth = GameMath.Ps2Sub(pointsMax, hullMin);
            else
            {
                float forward = GameMath.Ps2Sub(hullMax, pointsMin), back = GameMath.Ps2Sub(pointsMax, hullMin);
                depth = forward <= back ? -forward : back;
            }
        }
        return false;
    }

    [ThreadStatic] private static Vector4[]? _intersectPoints;

    // 2026-12-07
    public bool HullsIntersect_1FC0B0(ConvexHull other, in Matrix4x4 matrix)
    {
        var points = _intersectPoints ??= new Vector4[64];
        int count = other.Points.Length;
        for (int index = 0; index < count; index++) points[index] = GameMath.Transform_18E4F0(matrix, new Vector4(other.Points[index], 1f));
        var moved = points.AsSpan(0, count);
        foreach (var normal in Normals)
            if (HullsSeparatedAlongAxis_1FBF18(new Vector4(normal, 1f), moved, false, out _)) return false;
        foreach (var normal in other.Normals)
            if (HullsSeparatedAlongAxis_1FBF18(GameMath.Rotate3_18E4B8(matrix, new Vector4(normal, 1f)), moved, false, out _)) return false;
        foreach (var direction in EdgeDirs)
            foreach (var otherDirection in other.EdgeDirs)
            {
                var axis = GameMath.Rotate3_18E4B8(matrix, new Vector4(otherDirection, 1f));
                var cross = GameMath.Ps2Cross(direction, new Vector3(axis.X, axis.Y, axis.Z));
                if (LengthEpsilon < GameMath.LengthSquared_18AE00(cross)
                    && HullsSeparatedAlongAxis_1FBF18(new Vector4(cross, 1f), moved, false, out _)) return false;
            }
        return true;
    }

    // 2026-12-07
    public static bool HullsTouch_200370(ConvexHull hull, in Matrix4x4 matrix, ConvexHull other, in Matrix4x4 otherMatrix) =>
        hull.HullsIntersect_1FC0B0(other, GameMath.Mul_18E5A0(otherMatrix, GameMath.RigidInverse_18E808(matrix)));

    // 2026-12-07
    public Vector4 HullSupportPoint_200648(in Matrix4x4 matrix, in Vector4 direction)
    {
        float best = -Far;
        var at = Vector4.Zero;
        var along = new Vector3(direction.X, direction.Y, direction.Z);
        foreach (var vertex in Points)
        {
            var moved = GameMath.Transform_18E4F0(matrix, new Vector4(vertex, 1f));
            float distance = GameMath.Ps2Dot(new Vector3(moved.X, moved.Y, moved.Z), along);
            if (!(best < distance)) continue;
            at = moved;
            best = distance;
        }
        return at;
    }

    // 2026-12-07
    public void HullSupportEdge_200730(in Matrix4x4 matrix, in Vector4 direction, ref Vector4 start, ref Vector4 end)
    {
        float best = -Far;
        var along = new Vector3(direction.X, direction.Y, direction.Z);
        foreach (var (first, second) in Edges)
        {
            var a = GameMath.Transform_18E4F0(matrix, new Vector4(Points[first], 1f));
            var b = GameMath.Transform_18E4F0(matrix, new Vector4(Points[second], 1f));
            float nearer = MathF.Min(GameMath.Ps2Dot(new Vector3(b.X, b.Y, b.Z), along), GameMath.Ps2Dot(new Vector3(a.X, a.Y, a.Z), along));
            if (!(best < nearer)) continue;
            start = a;
            end = b;
            best = nearer;
        }
    }

    // 2026-12-07
    public void GetHullBoundingBox_2001C0(in Matrix4x4 matrix, out Vector4 min, out Vector4 max) => GameMath.GetBbox_201460(Points, matrix, out min, out max);

    // 2026-12-07
    public void GetHullBounds_200178(in Matrix4x4 matrix, ref BoxAndSphere volume)
    {
        GameMath.GetBbox_201460(Points, matrix, out var min, out var max);
        BoxAndSphere.SetBoundingVolume_1F6348(ref volume, min, max);
    }

    // 2026-12-07
    public void HullBox_200208(out Vector4 min, out Vector4 max) => GameMath.PointsBox_201428(Points, out min, out max);

    // 2026-12-07
    public void TransformHull_200248(in Matrix4x4 matrix)
    {
        for (int index = 0; index < Points.Length; index++)
        {
            var moved = GameMath.Transform_18E4F0(matrix, new Vector4(Points[index], 1f));
            Points[index] = new Vector3(moved.X, moved.Y, moved.Z);
        }
        for (int face = 0; face < Faces.Length; face++)
        {
            int at = FaceStart[face];
            Faces[face] = HullQueries.PlaneFrom3_18D0A0(Points[FaceVerts[at + 1]], Points[FaceVerts[at + 2]], Points[FaceVerts[at + 3]]);
        }
    }

    // Amedo 2026-09-28
    public static ConvexHull Box(Vector3 min, Vector3 max) => new()
    {
        Points =
        [
            new(min.X, min.Y, min.Z), new(max.X, min.Y, min.Z), new(max.X, min.Y, max.Z), new(min.X, min.Y, max.Z),
            new(min.X, max.Y, min.Z), new(max.X, max.Y, min.Z), new(max.X, max.Y, max.Z), new(min.X, max.Y, max.Z),
        ],
        Faces =
        [
            new(0f, -1f, 0f, min.Y), new(0f, 0f, -1f, min.Z), new(1f, 0f, 0f, -max.X),
            new(0f, 0f, 1f, -max.Z), new(-1f, 0f, 0f, min.X), new(0f, 1f, 0f, -max.Y),
        ],
        EdgeDirs = [new(-1f, 0f, 0f), new(0f, 0f, -1f), new(0f, -1f, 0f)],
        Normals  = [new(0f, -1f, 0f), new(0f, 0f, -1f), new(1f, 0f, 0f)],
        // 2026-12-07
        FaceStart = [0, 5, 10, 15, 20, 25],
        FaceVerts = [4, 0, 1, 2, 3, 4, 0, 4, 5, 1, 4, 1, 5, 6, 2, 4, 3, 2, 6, 7, 4, 3, 7, 4, 0, 4, 5, 4, 7, 6],
        Edges     = [(0, 1), (1, 2), (2, 3), (3, 0), (0, 4), (4, 5), (5, 1), (5, 6), (6, 2), (6, 7), (7, 3), (7, 4)],
    };

    public void SetBox(Vector3 min, Vector3 max)
    {
        Points[0] = new(min.X, min.Y, min.Z); Points[1] = new(max.X, min.Y, min.Z); Points[2] = new(max.X, min.Y, max.Z); Points[3] = new(min.X, min.Y, max.Z);
        Points[4] = new(min.X, max.Y, min.Z); Points[5] = new(max.X, max.Y, min.Z); Points[6] = new(max.X, max.Y, max.Z); Points[7] = new(min.X, max.Y, max.Z);
        Faces[0] = new(0f, -1f, 0f, min.Y); Faces[1] = new(0f, 0f, -1f, min.Z); Faces[2] = new(1f, 0f, 0f, -max.X);
        Faces[3] = new(0f, 0f, 1f, -max.Z); Faces[4] = new(-1f, 0f, 0f, min.X); Faces[5] = new(0f, 1f, 0f, -max.Y);
    }

    // 2026-12-07
    public (Vector3 Min, Vector3 Max) Bounds(in Matrix4x4 m)
    {
        GetHullBoundingBox_2001C0(m, out var min, out var max);
        return (Xyz(min), Xyz(max));
    }

    private static Vector3 Xyz(in Vector4 v) => new(v.X, v.Y, v.Z);

    internal readonly record struct Axis(Vector3 Dir, int Type);

    // Amedo 2026-09-27
    public static bool Overlaps(ConvexHull a, Matrix4x4 ma, ConvexHull b, Matrix4x4 mb)
    {
        var pa = new Vector3[a.Points.Length];
        for (int i = 0; i < pa.Length; i++) pa[i] = Vector3.Transform(a.Points[i], ma);
        var pb = new Vector3[b.Points.Length];
        for (int i = 0; i < pb.Length; i++) pb[i] = Vector3.Transform(b.Points[i], mb);
        foreach (var n in a.Normals)
            if (Separated(pa, pb, Vector3.TransformNormal(n, ma))) return false;
        foreach (var n in b.Normals)
            if (Separated(pa, pb, Vector3.TransformNormal(n, mb))) return false;
        foreach (var ea in a.EdgeDirs)
        {
            var da = Vector3.TransformNormal(ea, ma);
            foreach (var eb in b.EdgeDirs)
            {
                var db = Vector3.TransformNormal(eb, mb);
                var c = new Vector3(da.Y * db.Z - da.Z * db.Y, da.Z * db.X - da.X * db.Z, da.X * db.Y - da.Y * db.X);
                if (!(1e-8f < c.X * c.X + c.Y * c.Y + c.Z * c.Z)) continue;
                if (Separated(pa, pb, c * GameMath.InverseLength(c))) return false;
            }
        }
        return true;
    }

    private static bool Separated(Vector3[] pa, Vector3[] pb, Vector3 axis)
    {
        float aMin = float.MaxValue, aMax = float.MinValue, bMin = float.MaxValue, bMax = float.MinValue;
        foreach (var p in pa) { float v = GameMath.Dot(p, axis); if (v < aMin) aMin = v; if (aMax < v) aMax = v; }
        foreach (var p in pb) { float v = GameMath.Dot(p, axis); if (v < bMin) bMin = v; if (bMax < v) bMax = v; }
        return aMax < bMin || bMax < aMin;
    }

    [ThreadStatic] private static List<Axis>? _collideAxes;

    internal void Axes(in CollisionWorld.Triangle tri, Matrix4x4 m, List<Axis> axes)
    {
        axes.Clear();
        var e1 = tri.B - tri.A;
        var e2 = tri.C - tri.B;
        var e3 = tri.A - tri.C;
        var n = Vector3.Cross(e1, e2);
        axes.Add(new Axis(n * GameMath.InverseLength(n), 0));
        foreach (var normal in Normals) axes.Add(new Axis(Vector3.TransformNormal(normal, m), 1));
        Span<Vector3> edges = [e1, e2, e3];
        foreach (var dir in EdgeDirs)
        {
            var d = Vector3.TransformNormal(dir, m);
            foreach (var e in edges)
            {
                var c = Vector3.Cross(e, d);
                if (!(9.999999e-09f < c.X * c.X + c.Y * c.Y + c.Z * c.Z)) continue; // Amedo
                axes.Add(new Axis(c * GameMath.InverseLength(c), 2));
            }
        }
    }

    public bool Collide(in CollisionWorld.Triangle tri, Matrix4x4 m, out Vector3 push, out Vector3 contact)
    {
        push = default;
        contact = new Vector3(-Far);
        CollisionWorld.Plane(tri.A, tri.B, tri.C, out var plane, out float planeW);
        if (HullSideOfPlane_2003E0(m, new Vector4(plane, planeW)) != 0) return false; // 2026-12-07

        var world = new Vector3[Points.Length];
        for (int j = 0; j < Points.Length; j++) world[j] = Vector3.Transform(Points[j], m);
        int count = 3 * Points.Length / 4 * 4;
        var diffs = new Vector3[count];
        Span<Vector3> corners = [tri.A, tri.B, tri.C];
        for (int i = 0, k = 0; i < 3; i++)
            for (int j = 0; j < world.Length && k < count; j++, k++)
                diffs[k] = corners[i] - world[j];

        var axes = _collideAxes ??= new List<Axis>();
        Axes(tri, m, axes);
        float best = -Far;
        int bestIndex = -1;
        var bestDir = Vector3.Zero;
        for (int a = 0; a < axes.Count; a++)
        {
            var dir = axes[a].Dir;
            float lo = 3.689349e19f, hi = -3.689349e19f;
            foreach (var d in diffs)
            {
                float v = GameMath.Dot(d, dir);
                if (v < lo) lo = v;
                if (hi < v) hi = v;
            }
            if (0f < lo || hi < 0f) return false;
            if (best < lo) { best = lo; bestIndex = a; push = dir * lo; bestDir = -dir; }
            if (best < -hi) { best = -hi; bestIndex = a; push = dir * hi; bestDir = dir; }
        }
        if (bestIndex < 0) return true;

        var moved = m;
        moved.Translation += push;
        switch (axes[bestIndex].Type)
        {
            case 0:
                contact = Xyz(HullSupportPoint_200648(moved, new Vector4(-bestDir, 1f))); // 2026-12-07
                break;
            case 1:
                if (Faces.Length > 0)
                {
                    contact = tri.A;
                    float d = GameMath.Dot(tri.A, bestDir);
                    if (d < GameMath.Dot(tri.B, bestDir)) { contact = tri.B; d = GameMath.Dot(tri.B, bestDir); }
                    if (d < GameMath.Dot(tri.C, bestDir)) contact = tri.C;
                }
                break;
            case 2:
            {
                float d0 = GameMath.Dot(tri.A, bestDir), d1 = GameMath.Dot(tri.B, bestDir), d2 = GameMath.Dot(tri.C, bestDir);
                Vector3 a0, a1;
                if (d0 < d1 && d0 < d2) { a0 = tri.B; a1 = tri.C; }
                else if (d1 < d0 && d1 < d2) { a0 = tri.A; a1 = tri.C; }
                else { a0 = tri.A; a1 = tri.B; }
                Vector4 p = default, q = default; // 2026-12-07
                HullSupportEdge_200730(moved, new Vector4(-bestDir, 1f), ref p, ref q);
                contact = ClosestOnSecond(a0, a1, Xyz(p), Xyz(q));
                break;
            }
        }
        return true;
    }

    // Amedo
    internal static List<Axis> HullHullAxes_282148(ConvexHull a, Matrix4x4 ma, ConvexHull b, Matrix4x4 mb)
    {
        var axes = new List<Axis>();
        foreach (var n in a.Normals) axes.Add(new Axis(Vector3.TransformNormal(n, ma), 0));
        foreach (var n in b.Normals) axes.Add(new Axis(Vector3.TransformNormal(n, mb), 1));
        foreach (var ea in a.EdgeDirs)
        {
            var da = Vector3.TransformNormal(ea, ma);
            foreach (var eb in b.EdgeDirs)
            {
                var db = Vector3.TransformNormal(eb, mb);
                var c = new Vector3(da.Y * db.Z - da.Z * db.Y, da.Z * db.X - da.X * db.Z, da.X * db.Y - da.Y * db.X);
                if (!(9.999999e-09f < c.X * c.X + c.Y * c.Y + c.Z * c.Z)) continue;
                if (0x100 <= axes.Count) return axes;
                axes.Add(new Axis(c * GameMath.InverseLength(c), 2));
            }
        }
        return axes;
    }

    // Amedo
    public static bool HullsContact_282778(ConvexHull a, Matrix4x4 ma, ConvexHull b, Matrix4x4 mb, out Vector3 push, out Vector3 contact)
    {
        push = default;
        contact = default;
        var pa = new Vector3[a.Points.Length];
        for (int i = 0; i < pa.Length; i++) pa[i] = Vector3.Transform(a.Points[i], ma);
        var pb = new Vector3[b.Points.Length];
        for (int i = 0; i < pb.Length; i++) pb[i] = Vector3.Transform(b.Points[i], mb);
        var axes = HullHullAxes_282148(a, ma, b, mb);
        float best = -Far;
        int bestIndex = -1;
        var bestDir = Vector3.Zero;
        int usable = pa.Length * pb.Length >> 2 << 2; // Amedo
        for (int k = 0; k < axes.Count; k++)
        {
            var dir = axes[k].Dir;
            float lo = 3.689349e19f, hi = -3.689349e19f;
            for (int i = 0, n = 0; i < pa.Length && n < usable; i++) // Amedo
                for (int j = 0; j < pb.Length && n < usable; j++, n++)
                {
                    float v = GameMath.Dot(pa[i] - pb[j], dir);
                    if (v < lo) lo = v;
                    if (hi < v) hi = v;
                }
            if (0f < lo || hi < 0f) return false;
            if (best < lo) { best = lo; bestIndex = k; push = dir * lo; bestDir = -dir; }
            if (best < -hi) { best = -hi; bestIndex = k; push = dir * hi; bestDir = dir; }
        }
        if (bestIndex < 0) return true;
        var moved = mb;
        moved.Translation += push;
        switch (axes[bestIndex].Type)
        {
            case 0: contact = Xyz(b.HullSupportPoint_200648(moved, new Vector4(-bestDir, 1f))); break; // 2026-12-07
            case 1: contact = Xyz(a.HullSupportPoint_200648(ma, new Vector4(bestDir, 1f))); break;
            case 2:
                Vector4 a0 = default, a1 = default, b0 = default, b1 = default;
                a.HullSupportEdge_200730(ma, new Vector4(bestDir, 1f), ref a0, ref a1);
                b.HullSupportEdge_200730(moved, new Vector4(-bestDir, 1f), ref b0, ref b1);
                contact = ClosestOnSecond(Xyz(a0), Xyz(a1), Xyz(b0), Xyz(b1));
                break;
        }
        return true;
    }

    // Amedo
    private static Vector3 ClosestOnSecond(in Vector3 a0, in Vector3 a1, in Vector3 b0, in Vector3 b1)
    {
        var u = a1 - a0;
        var v = b1 - b0;
        var w = a0 - b0;
        float uu = GameMath.Dot(u, u), uv = GameMath.Dot(u, v), vv = GameMath.Dot(v, v);
        float det = uu * vv - uv * uv;
        float t = MathF.Abs(det) < 1e-4f ? 0.5f : (GameMath.Dot(w, v) * uu - GameMath.Dot(w, u) * uv) / det;
        if (t < 0f) t = 0f;
        if (1f < t) t = 1f;
        return b0 + v * t;
    }
}
