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

    // Amedo 2026-12-20
    public TwinBoundingBoxBuilder ToBuilder()
    {
        static Twinsanity.TwinsanityInterchange.Common.Vector4 V(float x, float y, float z, float w) => new(x, y, z, w);
        var b = new TwinBoundingBoxBuilder();
        b.BoundingBoxPoints.AddRange(Points.Select(p => V(p.X, p.Y, p.Z, 1f)));
        b.UnkVectors1.AddRange(Faces.Select(f => V(f.X, f.Y, f.Z, f.W)));
        b.UnkVectors2.AddRange(EdgeDirs.Select(d => V(d.X, d.Y, d.Z, 1f)));
        b.UnkVectors3.AddRange(Normals.Select(n => V(n.X, n.Y, n.Z, 1f)));
        b.UnkShorts.AddRange(Edges.Select(e => (ushort)(e.A | e.B << 8)));
        b.UnkBytes1.AddRange(FaceStart);
        b.UnkBytes2.AddRange(FaceVerts);
        return b;
    }

    // 2026-12-24
    public ConvexHull HullCopy_1FFE50() => new()
    {
        Points    = (Vector3[])Points.Clone(),
        Faces     = (Vector4[])Faces.Clone(),
        EdgeDirs  = (Vector3[])EdgeDirs.Clone(),
        Normals   = (Vector3[])Normals.Clone(),
        Edges     = ((byte A, byte B)[])Edges.Clone(),
        FaceStart = (byte[])FaceStart.Clone(),
        FaceVerts = (byte[])FaceVerts.Clone(),
        Surface   = Surface,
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
            float nearer = GameMath.Ps2Min(GameMath.Ps2Dot(new Vector3(b.X, b.Y, b.Z), along), GameMath.Ps2Dot(new Vector3(a.X, a.Y, a.Z), along)); // 2026-12-14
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

    // 2026-12-07
    public (Vector3 Min, Vector3 Max) Bounds(in Matrix4x4 m)
    {
        GetHullBoundingBox_2001C0(m, out var min, out var max);
        return (GameMath.Xyz(min), GameMath.Xyz(max));
    }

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

    // 2026-12-13
    public bool HullTriangleContact_282C18(in CollisionWorld.Triangle tri, in Matrix4x4 m, ref Vector3 push, ref Vector3 contact)
    {
        if (HullSideOfPlane_2003E0(m, HullQueries.PlaneFrom3_18D0A0(tri.A, tri.B, tri.C)) != 0) return false;
        contact = new Vector3(-Far);
        var scratch = (_pairScratch ??= new Vector4[PairMoved + PairDifferences + PairAxes + 4]).AsSpan();
        ReadOnlySpan<Vector3> corners = [tri.A, tri.B, tri.C];
        Character.CharacterCollision.MakeVertexDifferences_292C04(Matrix4x4.Identity, corners, m, Points, scratch, PairMoved);
        var differences = scratch.Slice(PairMoved, PairDifferences);
        var axes = scratch[(PairMoved + PairDifferences)..];
        int count = Character.CharacterCollision.TriangleHullAxes_2823D8(tri, this, m, axes);
        int groups = 3 * Points.Length / 4;
        Character.CharacterCollision.GroupPoints_292CE8(differences, groups);
        if ((count & 3) != 0)
            for (int at = count, left = 4 - (count & 3); left > 0; left--, at++) axes[at] = axes[count - 1];
        float best = -Far;
        int chosen = -1;
        var dir = Vector3.Zero;
        for (int k = 0; k < count; k++)
        {
            var axis = axes[k];
            Character.CharacterCollision.GroupsRange_292D44(differences, groups, axis, out float low, out float high);
            if (0f < low) return false;
            if (high < 0f) return false;
            KeepDeepest(axis, low, high, k, ref best, ref chosen, ref dir, ref push);
        }
        if (chosen < 0) return true; // Amedo 2026-12-13
        var moved = m;
        moved.M41 = GameMath.Ps2Add(m.M41, push.X);
        moved.M42 = GameMath.Ps2Add(m.M42, push.Y);
        moved.M43 = GameMath.Ps2Add(m.M43, push.Z);
        var back = new Vector4(-dir.X, -dir.Y, -dir.Z, 1f);
        uint type = BitConverter.SingleToUInt32Bits(axes[chosen].W);
        if (type == 0) contact = GameMath.Xyz(HullSupportPoint_200648(moved, back));
        if (type == 1)
        {
            float least = Far;
            foreach (var face in Faces)
            {
                var turned = GameMath.Rotate3_18E4B8(moved, face);
                float facing = GameMath.Ps2Dot(dir, new Vector3(turned.X, turned.Y, turned.Z));
                if (!(facing < least)) continue;
                least = facing;
                contact = tri.A;
                float along = GameMath.Ps2Dot(tri.A, dir), second = GameMath.Ps2Dot(tri.B, dir);
                if (along < second)
                {
                    along = second;
                    contact = tri.B;
                }
                if (along < GameMath.Ps2Dot(tri.C, dir)) contact = tri.C;
            }
        }
        else if (type == 2)
        {
            float d0 = GameMath.Ps2Dot(tri.A, dir), d1 = GameMath.Ps2Dot(tri.B, dir), d2 = GameMath.Ps2Dot(tri.C, dir);
            Vector3 from, to;
            if (d0 < d1 && d0 < d2) { from = tri.B; to = tri.C; }
            else if (d1 < d0 && d1 < d2) { from = tri.A; to = tri.C; }
            else { from = tri.A; to = tri.B; }
            Vector4 p = default, q = default;
            HullSupportEdge_200730(moved, back, ref p, ref q);
            contact = NearestPointOfSegment_283640(from, to, GameMath.Xyz(p), GameMath.Xyz(q));
        }
        return true;
    }

    // 2026-12-13
    private static void KeepDeepest(in Vector4 axis, float low, float high, int index, ref float best, ref int chosen, ref Vector3 dir, ref Vector3 push)
    {
        if (best < low)
        {
            chosen = index;
            best = low;
            dir = new Vector3(-axis.X, -axis.Y, -axis.Z);
            push = new Vector3(GameMath.Ps2Mul(axis.X, low), GameMath.Ps2Mul(axis.Y, low), GameMath.Ps2Mul(axis.Z, low));
        }
        float under = -high;
        if (best < under)
        {
            chosen = index;
            best = under;
            dir = new Vector3(axis.X, axis.Y, axis.Z);
            push = new Vector3(GameMath.Ps2Mul(axis.X, high), GameMath.Ps2Mul(axis.Y, high), GameMath.Ps2Mul(axis.Z, high));
        }
    }

    private const int PairMoved = 32, PairDifferences = 256, PairAxes = 256; // 2026-12-13
    [ThreadStatic] private static Vector4[]? _pairScratch; // 2026-12-13

    // 2026-12-13
    public static bool HullsContact_282778(ConvexHull a, in Matrix4x4 ma, ConvexHull b, in Matrix4x4 mb, out Vector3 push, out Vector3 contact)
    {
        push = default;
        contact = default;
        var scratch = (_pairScratch ??= new Vector4[PairMoved + PairDifferences + PairAxes + 4]).AsSpan();
        int pairs = a.Points.Length * b.Points.Length;
        Character.CharacterCollision.MakeVertexDifferences_292C04(ma, a.Points, mb, b.Points, scratch, PairMoved);
        var differences = scratch.Slice(PairMoved, PairDifferences);
        var axes = scratch[(PairMoved + PairDifferences)..];
        int count = Character.CharacterCollision.HullHullAxes_282148(a, ma, b, mb, axes);
        if ((count & 3) != 0)
            for (int at = count, left = 4 - (count & 3); left > 0; left--, at++) axes[at] = axes[count - 1];
        int groups = pairs >> 2;
        Character.CharacterCollision.GroupPoints_292CE8(differences, groups);
        float best = -Far;
        int chosen = -1;
        var dir = Vector3.Zero;
        for (int k = 0; k < count; k++)
        {
            var axis = axes[k];
            float low, high;
            if (pairs == 0x40) Character.CharacterCollision.SixteenGroupsRange_292DCC(differences, axis, out low, out high);
            else Character.CharacterCollision.GroupsRange_292D44(differences, groups, axis, out low, out high);
            if (0f < low) return false;
            if (high < 0f) return false;
            KeepDeepest(axis, low, high, k, ref best, ref chosen, ref dir, ref push);
        }
        if (chosen < 0) return true; // Amedo 2026-12-13
        var moved = mb;
        moved.M41 = GameMath.Ps2Add(mb.M41, push.X);
        moved.M42 = GameMath.Ps2Add(mb.M42, push.Y);
        moved.M43 = GameMath.Ps2Add(mb.M43, push.Z);
        uint type = BitConverter.SingleToUInt32Bits(axes[chosen].W);
        if (type == 0) contact = GameMath.Xyz(b.HullSupportPoint_200648(moved, new Vector4(-dir.X, -dir.Y, -dir.Z, 1f)));
        else if (type == 1) contact = GameMath.Xyz(a.HullSupportPoint_200648(ma, new Vector4(dir, 1f)));
        else if (type == 2)
        {
            Vector4 a0 = default, a1 = default, b0 = default, b1 = default;
            a.HullSupportEdge_200730(ma, new Vector4(dir, 1f), ref a0, ref a1);
            b.HullSupportEdge_200730(moved, new Vector4(-dir.X, -dir.Y, -dir.Z, 1f), ref b0, ref b1);
            contact = NearestPointOfSegment_283640(GameMath.Xyz(a0), GameMath.Xyz(a1), GameMath.Xyz(b0), GameMath.Xyz(b1));
        }
        return true;
    }

    // 2026-12-13
    private static Vector3 NearestPointOfSegment_283640(in Vector3 lineStart, in Vector3 lineEnd, in Vector3 start, in Vector3 end)
    {
        var line = GameMath.Ps2Sub(lineEnd, lineStart);
        var segment = GameMath.Ps2Sub(end, start);
        var apart = GameMath.Ps2Sub(lineStart, start);
        float lineSquared = GameMath.Ps2Dot(line, line);
        float both = GameMath.Ps2Dot(line, segment);
        float determinant = GameMath.Ps2Sub(GameMath.Ps2Mul(lineSquared, GameMath.Ps2Dot(segment, segment)), GameMath.Ps2Mul(both, both));
        float apartSegment = GameMath.Ps2Dot(apart, segment);
        float apartLine = GameMath.Ps2Dot(apart, line);
        float share = 0.5f;
        if (!(MathF.Abs(determinant) < 0.0001f))
            share = GameMath.Ps2Div(GameMath.Ps2Sub(GameMath.Ps2Mul(apartSegment, lineSquared), GameMath.Ps2Mul(apartLine, both)), determinant);
        if (share < 0f) share = 0f;
        if (1f < share) share = 1f;
        return GameMath.Ps2Add(start, GameMath.Ps2Mul(segment, share));
    }
}
