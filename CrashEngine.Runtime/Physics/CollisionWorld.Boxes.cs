using System.Numerics;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Physics;

// 2026-12-07
public sealed partial class CollisionWorld
{
    private const int MaxLeaves = 256;

    [ThreadStatic] private static List<int>? _leaves;

    public int BoxQuery(Vector3 min, Vector3 max, uint mask, List<int> result, int limit = 0x400)
    {
        result.Clear();
        if (_nodes.Length == 0) return 0;
        var leaves = _leaves ??= new List<int>(16);
        leaves.Clear();
        CollectLeaves(0, min, max, leaves);
        foreach (int g in leaves)
        {
            if (g < 0 || g >= _groups.Length) continue;
            var (size, offset) = _groups[g];
            for (int j = 0; j < size; j++)
            {
                int ti = offset + j;
                if (ti < 0 || ti >= _tris.Length) continue;
                var t = _tris[ti];
                if ((SurfaceMask(t.Surface) & mask) == 0) continue;
                Vector3 v1 = _verts[t.A], v2 = _verts[t.B], v3 = _verts[t.C]; // 2026-12-07
                TriangleBounds_201400(out var tmin, out var tmax, v1, v2, v3); // 2026-12-14
                if (!Overlap(tmin, tmax, min, max)) continue; // 2026-12-07
                if (!TriangleTouchesBox_2805C8(ti, v1, v2, v3, min, max)) continue; // 2026-12-07
                result.Add(ti);
                if (result.Count == limit) return result.Count;
            }
        }
        return result.Count;
    }

    private void CollectLeaves(int index, Vector3 min, Vector3 max, List<int> leaves)
    {
        var node = _nodes[index];
        if (node.First < 0)
        {
            if (leaves.Count < MaxLeaves) leaves.Add(~node.First);
            return;
        }
        if (Overlap(min, max, _nodes[node.First].Min, _nodes[node.First].Max)) CollectLeaves(node.First, min, max, leaves);
        if (Overlap(min, max, _nodes[node.Second].Min, _nodes[node.Second].Max)) CollectLeaves(node.Second, min, max, leaves);
    }

    // 2026-12-07
    private bool TriangleTouchesBox_2805C8(int index, in Vector3 v1, in Vector3 v2, in Vector3 v3, in Vector3 min, in Vector3 max)
    {
        var plane = CachedPlane(index, v1, v2, v3);
        if (!PlaneCrossesBox_1F8808(min, max, plane)) return false;
        var normal = new Vector3(plane.X, plane.Y, plane.Z);
        return !OutsideEdge(v1, v2, v3, normal, min, max) && !OutsideEdge(v2, v3, v1, normal, min, max) && !OutsideEdge(v3, v1, v2, normal, min, max);
    }

    // 2026-12-07
    private static bool OutsideEdge(in Vector3 first, in Vector3 second, in Vector3 third, in Vector3 normal, in Vector3 min, in Vector3 max)
    {
        if (!HullQueries.PlaneFrom3_18D0A0(first, second, Ps2Add(first, normal), out var edge)) return false;
        if (0f < PlaneAt(edge, third)) edge = new Vector4(-edge.X, -edge.Y, -edge.Z, -edge.W);
        return BoxInFrontOfPlane_1F88D0(min, max, edge);
    }

    // 2026-12-07
    private static bool PlaneCrossesBox_1F8808(in Vector3 min, in Vector3 max, in Vector4 plane)
    {
        int above = 0, below = 0;
        for (int corner = 0; corner < 8; corner++)
        {
            if (0f < PlaneAtCorner(min, max, plane, corner)) above++;
            else below++;
            if (above != 0 && below != 0) return true;
        }
        return false;
    }

    // 2026-12-07
    private static bool BoxInFrontOfPlane_1F88D0(in Vector3 min, in Vector3 max, in Vector4 plane)
    {
        for (int corner = 0; corner < 8; corner++)
            if (PlaneAtCorner(min, max, plane, corner) < 0f) return false;
        return true;
    }

    // 2026-12-07
    private static float PlaneAtCorner(in Vector3 min, in Vector3 max, in Vector4 plane, int corner) =>
        PlaneAt(plane, new Vector3((corner & 1) != 0 ? min.X : max.X, (corner & 2) != 0 ? min.Y : max.Y, (corner & 4) != 0 ? min.Z : max.Z));

    // 2026-12-07
    private static float PlaneAt(in Vector4 plane, in Vector3 p) =>
        Ps2Add(Ps2Add(Ps2Add(Ps2Mul(plane.X, p.X), Ps2Mul(plane.Y, p.Y)), Ps2Mul(plane.Z, p.Z)), plane.W);

    // 2026-12-07
    public static void GrowBox_1FF8F8(float margin, ref Vector3 min, ref Vector3 max)
    {
        var reach = new Vector3(margin);
        min = Ps2Sub(min, reach);
        max = Ps2Add(max, reach);
    }

    // 2026-12-08
    public static void GrowBoxByVector_1FF820(in Vector3 vector, ref Vector3 min, ref Vector3 max)
    {
        float margin = MathF.Abs(vector.X);
        float y = MathF.Abs(vector.Y);
        if (margin < y) margin = y;
        float z = MathF.Abs(vector.Z);
        if (margin < z) margin = z;
        GrowBox_1FF8F8(margin, ref min, ref max);
    }

    // 2026-12-08
    public static bool BoxContainsRegion_1FF950(in Vector3 boxMin, in Vector3 boxMax, in Vector3 min, in Vector3 max)
    {
        for (int axis = 0; axis < 3; axis++)
            if (min[axis] <= boxMin[axis] || boxMax[axis] <= max[axis]) return false;
        return true;
    }

    // 2026-12-07
    public static void ResetBox_1FF7B8(ref MinMaxBox box)
    {
        box.Min.Z = Far;
        box.Max.X = -Far;
        box.Min.X = Far;
        box.Min.Y = Far;
        box.Min.W = 1f;
        box.Max.W = 1f;
        box.Max.Z = -Far;
        box.Max.Y = -Far;
    }

    // 2026-12-07
    public static void MergeBox_1FF718(ref MinMaxBox into, in MinMaxBox box)
    {
        if (box.Min.X < into.Min.X) into.Min.X = box.Min.X;
        if (box.Min.Y < into.Min.Y) into.Min.Y = box.Min.Y;
        if (box.Min.Z < into.Min.Z) into.Min.Z = box.Min.Z;
        if (into.Max.X < box.Max.X) into.Max.X = box.Max.X;
        if (into.Max.Y < box.Max.Y) into.Max.Y = box.Max.Y;
        if (into.Max.Z < box.Max.Z) into.Max.Z = box.Max.Z;
    }

    // 2026-12-07
    public static void GrowBoxByPoint_1FF678(ref MinMaxBox box, in Vector4 point)
    {
        if (point.X < box.Min.X) box.Min.X = point.X;
        if (point.Y < box.Min.Y) box.Min.Y = point.Y;
        if (point.Z < box.Min.Z) box.Min.Z = point.Z;
        if (box.Max.X < point.X) box.Max.X = point.X;
        if (box.Max.Y < point.Y) box.Max.Y = point.Y;
        if (box.Max.Z < point.Z) box.Max.Z = point.Z;
    }

    // 2026-12-07
    public static void TransformBox_1F99E0(ref MinMaxBox box, in Matrix4x4 matrix)
    {
        var old = box;
        ResetBox_1FF7B8(ref box);
        for (int corner = 0; corner < 8; corner++)
        {
            var point = new Vector4((corner & 1) != 0 ? old.Min.X : old.Max.X, (corner & 2) != 0 ? old.Min.Y : old.Max.Y,
                                    (corner & 4) != 0 ? old.Min.Z : old.Max.Z, 1f);
            point = Transform_18E4F0(matrix, point);
            GrowBoxByPoint_1FF678(ref box, point); // Amedo 2026-12-07
        }
    }

    // 2026-12-14
    public static void TriangleBounds_201400(out Vector3 min, out Vector3 max, in Vector3 first, in Vector3 second, in Vector3 third)
    {
        min = new Vector3(Ps2Min(first.X, second.X), Ps2Min(first.Y, second.Y), Ps2Min(first.Z, second.Z));
        max = new Vector3(Ps2Max(first.X, second.X), Ps2Max(first.Y, second.Y), Ps2Max(first.Z, second.Z));
        min = new Vector3(Ps2Min(min.X, third.X), Ps2Min(min.Y, third.Y), Ps2Min(min.Z, third.Z));
        max = new Vector3(Ps2Max(max.X, third.X), Ps2Max(max.Y, third.Y), Ps2Max(max.Z, third.Z));
    }

    // 2026-12-14
    public static void BoxCorners_1F9B78(in MinMaxBox box, Span<Vector4> corners, in Matrix4x4 matrix)
    {
        for (int corner = 0; corner < 8; corner++)
        {
            int around = corner & 3;
            var point = new Vector4(around == 1 || around == 2 ? box.Max.X : box.Min.X, corner >= 4 ? box.Max.Y : box.Min.Y,
                                    around >= 2 ? box.Max.Z : box.Min.Z, 1f);
            corners[corner] = Transform_18E4F0(matrix, point);
        }
    }

    // 2026-12-07
    public static bool BoxesOverlap_1F8620(in MinMaxBox box, in MinMaxBox other) =>
        !(other.Max.X < box.Min.X || other.Max.Y < box.Min.Y || other.Max.Z < box.Min.Z || box.Max.X < other.Min.X ||
          box.Max.Y < other.Min.Y || box.Max.Z < other.Min.Z);

    // 2026-12-07
    public static float GetBoxReach_1FF878(in Vector3 min, in Vector3 max)
    {
        float x = Ps2Sub(max.X, min.X), y = Ps2Sub(max.Y, min.Y), z = Ps2Sub(max.Z, min.Z);
        float reach = x;
        if (x < y) reach = y;
        if (reach < z) reach = z;
        return reach;
    }

    // 2026-12-07
    public static Vector4 TriangleNormal_13E588(in Triangle hit) => HullQueries.PlaneFrom3_18D0A0(hit.A, hit.B, hit.C);
}
