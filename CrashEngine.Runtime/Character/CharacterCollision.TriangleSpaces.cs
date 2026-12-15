using System.Numerics;
using System.Runtime.Intrinsics; // Amedo 2026-12-14
using CrashEngine.Core;
using CrashEngine.Runtime.Physics;

namespace CrashEngine.Runtime.Character;

// 2026-12-08
public sealed class HullPlaneCacheEntry
{
    public readonly PlaneSet Space_0 = new();
    public readonly Vector4[] Triangle_10 = [GameMath.DefaultBoxMin_3234D0, GameMath.DefaultBoxMin_3234D0, GameMath.DefaultBoxMin_3234D0];
    public ConvexHull? Hull_40;
}

// 2026-12-08
public sealed class HullPlaneCache
{
    public const int Entries = 64;

    public readonly HullPlaneCacheEntry[] Entries_0 = NewEntries();
    public int Next_1400;

    // Amedo 2026-12-08
    private static HullPlaneCacheEntry[] NewEntries()
    {
        var entries = new HullPlaneCacheEntry[Entries];
        for (int index = 0; index < entries.Length; index++) entries[index] = new HullPlaneCacheEntry();
        return entries;
    }
}

public sealed partial class CharacterCollision
{
    private const float ShortAxis = 9.99999905e-09f;
    private const float LengthEpsilon = 2.4999998e-09f;
    private const uint FirstNormal = 0, SecondNormal = 1, EdgeCross = 2;

    public readonly HullPlaneCache HullPlaneCache_3C20A0 = new(); // Amedo 2026-12-08
    private readonly List<int> _query = new();
    private readonly CollisionWorld.Triangle[] _gathered = new CollisionWorld.Triangle[ContactList.MostContacts]; // Amedo 2026-12-08
    private readonly Vector4[] _triangleAxes = new Vector4[256]; // Amedo 2026-12-08
    private readonly Vector4[] _support = new Vector4[18]; // Amedo 2026-12-08

    // 2026-12-08
    private static Vector4 TagAxis(in Vector4 axis, uint tag) => axis.AsVector128().AsUInt32().WithElement(3, tag).AsSingle().AsVector4(); // Amedo 2026-12-14

    // 2026-12-08
    private static Vector4 Cross(in Vector4 a, in Vector4 b) =>
        new(GameMath.Ps2Cross(new Vector3(a.X, a.Y, a.Z), new Vector3(b.X, b.Y, b.Z)), 1f);

    // 2026-12-08
    private static bool AddCrossAxis(in Vector4 cross, Span<Vector4> axes, ref int count)
    {
        float squared = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(cross.X, cross.X), GameMath.Ps2Mul(cross.Y, cross.Y)), GameMath.Ps2Mul(cross.Z, cross.Z));
        if (!(ShortAxis < squared)) return false;
        float inverse = GameMath.InvLength_11C030(LengthEpsilon, cross);
        axes[count++] = TagAxis(new Vector4(GameMath.Ps2Mul(cross.X, inverse), GameMath.Ps2Mul(cross.Y, inverse), GameMath.Ps2Mul(cross.Z, inverse), cross.W), EdgeCross);
        return true;
    }

    // 2026-12-08
    public static int TriangleHullAxes_2823D8(in CollisionWorld.Triangle triangle, ConvexHull hull, Span<Vector4> axes) =>
        TriangleHullAxes_2823D8(triangle, hull, false, default, axes);

    // 2026-12-13
    public static int TriangleHullAxes_2823D8(in CollisionWorld.Triangle triangle, ConvexHull hull, in Matrix4x4 matrix, Span<Vector4> axes) =>
        TriangleHullAxes_2823D8(triangle, hull, true, matrix, axes);

    // 2026-12-13
    private static int TriangleHullAxes_2823D8(in CollisionWorld.Triangle triangle, ConvexHull hull, bool turned, in Matrix4x4 matrix, Span<Vector4> axes)
    {
        Span<Vector4> vertices = [new Vector4(triangle.A, 1f), new Vector4(triangle.B, 1f), new Vector4(triangle.C, 1f)];
        Span<Vector4> edges = stackalloc Vector4[3];
        for (int index = 0; index < 3; index++)
        {
            var from = vertices[index];
            var to = vertices[index == 2 ? 0 : index + 1];
            edges[index] = new Vector4(GameMath.Ps2Sub(to.X, from.X), GameMath.Ps2Sub(to.Y, from.Y), GameMath.Ps2Sub(to.Z, from.Z), to.W);
        }
        var normal = Cross(edges[0], edges[1]);
        float inverse = GameMath.InvLength_11C030(LengthEpsilon, normal);
        axes[0] = TagAxis(new Vector4(GameMath.Ps2Mul(normal.X, inverse), GameMath.Ps2Mul(normal.Y, inverse), GameMath.Ps2Mul(normal.Z, inverse), normal.W), FirstNormal);
        int count = 1;
        foreach (var faceNormal in hull.Normals)
        {
            var own = new Vector4(faceNormal, 0f);
            axes[count++] = TagAxis(turned ? GameMath.Rotate3_18E4B8(matrix, own) : own, SecondNormal);
        }
        foreach (var direction in hull.EdgeDirs)
        {
            var own = new Vector4(direction, 0f);
            if (turned) own = GameMath.Rotate3_18E4B8(matrix, own);
            foreach (var edge in edges)
                AddCrossAxis(Cross(edge, own), axes, ref count);
        }
        return count;
    }

    // 2026-12-08
    public static void LoadTriangleHullSupport_292E80(in CollisionWorld.Triangle triangle, ConvexHull hull, Span<Vector4> groups)
    {
        Span<Vector3> corners = [triangle.A, triangle.B, triangle.C];
        var vertices = hull.Points;
        Span<Vector3> differences = stackalloc Vector3[4];
        for (int group = 0; group < 6; group++)
        {
            var corner = corners[group / 2];
            int first = 4 * (group % 2);
            for (int lane = 0; lane < 4; lane++)
            {
                var vertex = vertices[first + lane];
                differences[lane] = new Vector3(GameMath.Ps2Sub(corner.X, vertex.X), GameMath.Ps2Sub(corner.Y, vertex.Y), GameMath.Ps2Sub(corner.Z, vertex.Z));
            }
            groups[3 * group] = new Vector4(differences[0].X, differences[1].X, differences[2].X, differences[3].X);
            groups[3 * group + 1] = new Vector4(differences[0].Y, differences[1].Y, differences[2].Y, differences[3].Y);
            groups[3 * group + 2] = new Vector4(differences[0].Z, differences[1].Z, differences[2].Z, differences[3].Z);
        }
    }

    // 2026-12-08
    private static float VuMini(float a, float b) => GameMath.Ps2Min(a, b); // 2026-12-13

    // 2026-12-08
    private static float VuMax(float a, float b) => GameMath.Ps2Max(a, b); // 2026-12-13

    // 2026-12-08
    private static Vector4 VuMini(in Vector4 a, in Vector4 b) => new(VuMini(a.X, b.X), VuMini(a.Y, b.Y), VuMini(a.Z, b.Z), VuMini(a.W, b.W));

    // 2026-12-08
    private static Vector4 VuMax(in Vector4 a, in Vector4 b) => new(VuMax(a.X, b.X), VuMax(a.Y, b.Y), VuMax(a.Z, b.Z), VuMax(a.W, b.W));

    // 2026-12-08
    private static float VuDot(float x, float y, float z, in Vector4 axis) =>
        GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(x, axis.X), GameMath.Ps2Mul(y, axis.Y)), GameMath.Ps2Mul(z, axis.Z));

    // 2026-12-08
    private static Vector4 GroupDot(ReadOnlySpan<Vector4> groups, int group, in Vector4 axis)
    {
        var xs = groups[3 * group];
        var ys = groups[3 * group + 1];
        var zs = groups[3 * group + 2];
        return new Vector4(VuDot(xs.X, ys.X, zs.X, axis), VuDot(xs.Y, ys.Y, zs.Y, axis), VuDot(xs.Z, ys.Z, zs.Z, axis), VuDot(xs.W, ys.W, zs.W, axis));
    }

    // 2026-12-08
    public static void TriangleHullSupportRange_293064(ReadOnlySpan<Vector4> groups, in Vector4 axis, out float low, out float high)
    {
        var vf31 = GroupDot(groups, 0, axis);
        var vf20 = GroupDot(groups, 1, axis);
        var vf30 = GroupDot(groups, 2, axis);
        var vf21 = VuMini(vf31, vf20);
        vf20 = VuMax(vf31, vf20);
        var vf22 = VuMini(vf21, vf30);
        vf31 = GroupDot(groups, 3, axis);
        vf21 = VuMax(vf20, vf30);
        vf20 = VuMini(vf22, vf31);
        vf30 = GroupDot(groups, 4, axis);
        vf21 = VuMax(vf21, vf31);
        vf31 = VuMini(vf20, vf30);
        var vf1 = GroupDot(groups, 5, axis);
        vf20 = VuMax(vf21, vf30);
        vf31 = VuMini(vf31, vf1);
        vf1 = VuMax(vf20, vf1);
        low = VuMini(VuMini(vf31.X, vf31.Y), VuMini(vf31.Z, vf31.W));
        high = VuMax(VuMax(vf1.X, vf1.Y), VuMax(vf1.Z, vf1.W));
    }

    // 2026-12-08
    public void MakeTriangleHullSpace_283A20(PlaneSet space, in CollisionWorld.Triangle triangle, ConvexHull hull)
    {
        var groups = _support.AsSpan();
        LoadTriangleHullSupport_292E80(triangle, hull, groups);
        var axes = _triangleAxes.AsSpan();
        int count = TriangleHullAxes_2823D8(triangle, hull, axes);
        var planes = space.Reserve(count * 2);
        space.Count_0 = 0;
        for (int index = 0; index < count; index++)
        {
            var axis = axes[index];
            TriangleHullSupportRange_293064(groups, axis, out float low, out float high);
            int at = space.Count_0;
            planes[at] = new Vector4(-axis.X, -axis.Y, -axis.Z, low);
            planes[at + 1] = new Vector4(axis.X, axis.Y, axis.Z, -high);
            space.Count_0 = at + 2;
        }
    }

    // 2026-12-08
    private static void CopySpace(PlaneSet to, PlaneSet from)
    {
        int count = from.Count_0;
        Array.Copy(from.Planes_4, to.Reserve(count), count);
        to.Count_0 = count;
    }

    // 2026-12-08
    public static bool HullPlaneCacheEntryMatches_287C90(HullPlaneCacheEntry entry, in CollisionWorld.Triangle triangle, ConvexHull hull)
    {
        Span<Vector3> corners = [triangle.A, triangle.B, triangle.C];
        for (int index = 0; index < 3; index++)
        {
            var a = corners[index];
            var b = entry.Triangle_10[index];
            if (!(a.X == b.X && a.Y == b.Y && a.Z == b.Z)) return false;
        }
        return ReferenceEquals(entry.Hull_40, hull);
    }

    // 2026-12-08
    public static void FillHullPlaneCacheEntry_287BD8(HullPlaneCacheEntry entry, in CollisionWorld.Triangle triangle, ConvexHull hull, PlaneSet space)
    {
        entry.Triangle_10[0] = new Vector4(triangle.A, triangle.WA);
        entry.Triangle_10[1] = new Vector4(triangle.B, triangle.WB);
        entry.Triangle_10[2] = new Vector4(triangle.C, triangle.WC);
        CopySpace(entry.Space_0, space);
        entry.Hull_40 = hull;
    }

    // 2026-12-08
    public void AddTriangleContact_284550(in CollisionWorld.Triangle triangle, ConvexHull hull, bool solid)
    {
        var list = solid ? Solid_20 : Others_1230;
        HullPlaneCacheEntry? found = null;
        foreach (var entry in HullPlaneCache_3C20A0.Entries_0)
        {
            if (!HullPlaneCacheEntryMatches_287C90(entry, triangle, hull)) continue;
            found = entry;
            break;
        }
        var contact = list.Contacts_0[list.Count_1200];
        if (found is not null) CopySpace(contact.Space_0, found.Space_0);
        else
        {
            MakeTriangleHullSpace_283A20(contact.Space_0, triangle, hull);
            var cache = HullPlaneCache_3C20A0;
            FillHullPlaneCacheEntry_287BD8(cache.Entries_0[cache.Next_1400], triangle, hull, contact.Space_0);
            cache.Next_1400++;
            if (cache.Next_1400 >= HullPlaneCache.Entries) cache.Next_1400 = 0;
        }
        contact.Kind_10 = ContactKind.Triangle;
        list.Count_1200++;
    }

    // 2026-12-08
    private void AddGatheredTriangles(CollisionWorld? world, int count, ConvexHull hull)
    {
        for (int index = 0; index < count; index++)
        {
            var triangle = _gathered[index];
            if (((world!.SurfaceMask(triangle.Surface) >> 20) & 1) != 0)
            {
                Solid_20.Triangles_A00[Solid_20.Count_1200] = triangle;
                AddTriangleContact_284550(triangle, hull, true);
            }
            else
            {
                Others_1230.Contacts_0[Others_1230.Count_1200].Instance_8 = null;
                Others_1230.Triangles_A00[Others_1230.Count_1200] = triangle;
                AddTriangleContact_284550(triangle, hull, false);
            }
        }
    }

    // Amedo 2026-12-08
    private int GatherTriangles(CollisionWorld? world, in Vector3 min, in Vector3 max)
    {
        if (world is null) return 0;
        int count = world.BoxQuery(min, max, 0x10, _query, ContactList.MostContacts);
        for (int index = 0; index < count; index++) _gathered[index] = world.TriangleAt(_query[index]);
        return count;
    }

    // 2026-12-08
    public bool GatherBoxTriangleContacts_283F98(CollisionWorld? world, in MinMaxBox box, ConvexHull hull)
    {
        int count = GatherTriangles(world, new Vector3(box.Min.X, box.Min.Y, box.Min.Z), new Vector3(box.Max.X, box.Max.Y, box.Max.Z));
        Box_0 = box;
        bool full = false;
        if (count >= ContactList.MostContacts)
        {
            full = true;
            count = ContactList.MostContacts;
        }
        AddGatheredTriangles(world, count, hull);
        return full;
    }

    // 2026-12-08
    public void GatherTriangleContacts_284120(CollisionWorld? world, in Vector3 position, ref Vector3 motion, ConvexHull hull)
    {
        const float Fifth = 0.2f;
        const float Margin = 0.3f;
        var step = new Vector3(GameMath.Ps2Mul(motion.X, Fifth), GameMath.Ps2Mul(motion.Y, Fifth), GameMath.Ps2Mul(motion.Z, Fifth));
        int count = 0;
        for (int tries = 0; tries < 5; tries++)
        {
            hull.HullBox_200208(out var low, out var high);
            var max = new Vector3(GameMath.Ps2Add(high.X, position.X), GameMath.Ps2Add(high.Y, position.Y), GameMath.Ps2Add(high.Z, position.Z));
            float share = GameMath.Ps2Sub(5f, tries);
            var min = new Vector3(GameMath.Ps2Add(low.X, position.X), GameMath.Ps2Add(low.Y, position.Y), GameMath.Ps2Add(low.Z, position.Z));
            motion = new Vector3(GameMath.Ps2Mul(step.X, share), GameMath.Ps2Mul(step.Y, share), GameMath.Ps2Mul(step.Z, share));
            CollisionWorld.GrowBoxByVector_1FF820(motion, ref min, ref max);
            CollisionWorld.GrowBox_1FF8F8(Margin, ref min, ref max);
            count = GatherTriangles(world, min, max);
            Box_0 = new MinMaxBox { Min = new Vector4(min, low.W), Max = new Vector4(max, high.W) };
            if (count < ContactList.MostContacts) break;
        }
        AddGatheredTriangles(world, count, hull);
    }
}
