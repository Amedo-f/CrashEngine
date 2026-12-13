using System.Numerics;
using CrashEngine.Core;
using CrashEngine.Runtime.AgentLab;
using CrashEngine.Runtime.Physics;

namespace CrashEngine.Runtime.Character;

public sealed partial class CharacterCollision
{
    private const int MostMoved = 32, MostDifferences = 256, MostAxes = 256;
    private const int MostInstances = 0x40;
    private const uint InstanceAsleep = 0x1, InstanceWanted = 0x18, InstanceCollisionActive = 0x10;

    private readonly InstanceSearch _instances = new(new InstanceCell?[MostInstances]); // Amedo 2026-12-08

    private readonly Vector4[] _hullScratch = new Vector4[MostMoved + MostDifferences + MostAxes + 1]; // Amedo 2026-12-08

    // 2026-12-08
    public static int HullHullAxes_282148(ConvexHull hull, in Matrix4x4 matrix, ConvexHull other, in Matrix4x4 otherMatrix, Span<Vector4> axes)
    {
        int count = 0;
        foreach (var normal in hull.Normals) axes[count++] = TagAxis(GameMath.Rotate3_18E4B8(matrix, new Vector4(normal, 0f)), FirstNormal);
        foreach (var normal in other.Normals) axes[count++] = TagAxis(GameMath.Rotate3_18E4B8(otherMatrix, new Vector4(normal, 0f)), SecondNormal);
        foreach (var direction in hull.EdgeDirs)
        {
            var turned = GameMath.Rotate3_18E4B8(matrix, new Vector4(direction, 0f));
            foreach (var otherDirection in other.EdgeDirs)
                AddCrossAxis(Cross(turned, GameMath.Rotate3_18E4B8(otherMatrix, new Vector4(otherDirection, 0f))), axes, ref count);
        }
        return count;
    }

    // 2026-12-08
    public static void MakeVertexDifferences_292C04(in Matrix4x4 matrix, ReadOnlySpan<Vector3> vertices, in Matrix4x4 otherMatrix, ReadOnlySpan<Vector3> otherVertices,
                                                   Span<Vector4> scratch, int differencesAt)
    {
        int moved = 0;
        foreach (var vertex in vertices) scratch[moved++] = GameMath.TransformByRows_18E530(matrix, new Vector4(vertex, 1f));
        foreach (var vertex in otherVertices) scratch[moved++] = GameMath.TransformByRows_18E530(otherMatrix, new Vector4(vertex, 1f));
        int at = differencesAt;
        for (int index = 0; index < vertices.Length; index++)
            for (int otherIndex = 0; otherIndex < otherVertices.Length; otherIndex++)
            {
                var a = scratch[index];
                var b = scratch[vertices.Length + otherIndex];
                scratch[at] = new Vector4(GameMath.Ps2Sub(a.X, b.X), GameMath.Ps2Sub(a.Y, b.Y), GameMath.Ps2Sub(a.Z, b.Z), scratch[at].W);
                at++;
            }
    }

    // 2026-12-08
    public static void GroupPoints_292CE8(Span<Vector4> points, int groups)
    {
        for (int group = 0; group < groups; group++)
        {
            var p0 = points[4 * group];
            var p1 = points[4 * group + 1];
            var p2 = points[4 * group + 2];
            var p3 = points[4 * group + 3];
            points[3 * group] = new Vector4(p0.X, p1.X, p2.X, p3.X);
            points[3 * group + 1] = new Vector4(p0.Y, p1.Y, p2.Y, p3.Y);
            points[3 * group + 2] = new Vector4(p0.Z, p1.Z, p2.Z, p3.Z);
        }
    }

    // 2026-12-08
    public static void GroupsRange_292D44(ReadOnlySpan<Vector4> groups, int count, in Vector4 axis, out float low, out float high)
    {
        const float Far = 3.68934881e19f;
        var least = new Vector4(Far);
        var most = new Vector4(GameMath.Ps2Sub(0f, Far));
        for (int group = 0; group < count; group++)
        {
            var dots = GroupDot(groups, group, axis);
            least = VuMini(least, dots);
            most = VuMax(most, dots);
        }
        low = VuMini(VuMini(least.X, least.Y), VuMini(least.Z, least.W));
        high = VuMax(VuMax(most.X, most.Y), VuMax(most.Z, most.W));
    }

    // 2026-12-13
    public static void SixteenGroupsRange_292DCC(ReadOnlySpan<Vector4> groups, in Vector4 axis, out float low, out float high) =>
        GroupsRange_292D44(groups, 16, axis, out low, out high);

    // 2026-12-08
    public static void AddAxisPlanes_283880(PlaneSet space, Vector4[] planes, Span<Vector4> differences, int count, ReadOnlySpan<Vector4> axes, int axisCount)
    {
        int groups = (count >= 0 ? count : count + 3) >> 2;
        GroupPoints_292CE8(differences, groups);
        for (int index = 0; index < axisCount; index++)
        {
            var axis = axes[index];
            float squared = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(axis.X, axis.X), GameMath.Ps2Mul(axis.Y, axis.Y)), GameMath.Ps2Mul(axis.Z, axis.Z));
            if (!(ShortAxis < squared)) continue;
            float inverse = GameMath.InvLength_11C030(LengthEpsilon, axis);
            axis = new Vector4(GameMath.Ps2Mul(axis.X, inverse), GameMath.Ps2Mul(axis.Y, inverse), GameMath.Ps2Mul(axis.Z, inverse), axis.W);
            GroupsRange_292D44(differences, groups, axis, out float low, out float high);
            planes[space.Count_0++] = new Vector4(-axis.X, -axis.Y, -axis.Z, low);
            planes[space.Count_0++] = new Vector4(axis.X, axis.Y, axis.Z, -high);
        }
    }

    // 2026-12-08
    public void MakeHullHullSpace_283B50(PlaneSet space, ConvexHull hull, in Matrix4x4 matrix, ConvexHull other, in Matrix4x4 otherMatrix)
    {
        var scratch = _hullScratch.AsSpan();
        int pairs = hull.Points.Length * other.Points.Length;
        MakeVertexDifferences_292C04(matrix, hull.Points, otherMatrix, other.Points, scratch, MostMoved);
        space.Count_0 = 0;
        var axes = scratch[(MostMoved + MostDifferences)..];
        int axisCount = HullHullAxes_282148(hull, matrix, other, otherMatrix, axes);
        int extra = ((pairs + 3) & ~3) - pairs;
        if (extra > 0) scratch[MostMoved + pairs + extra] = scratch[MostMoved + pairs - 1];
        pairs += extra;
        var planes = space.Reserve(axisCount * 2);
        space.Count_0 = 0;
        AddAxisPlanes_283880(space, planes, scratch[MostMoved..], pairs, axes, axisCount);
    }

    // 2026-12-08
    public static MinMaxBox GatherInstanceBox_2846E8(in Vector3 position, in Vector3 motion, ConvexHull hull)
    {
        hull.HullBox_200208(out var low, out var high);
        var min = new Vector3(low.X, low.Y, low.Z);
        var max = new Vector3(high.X, high.Y, high.Z);
        CollisionWorld.GrowBoxByVector_1FF820(motion, ref min, ref max);
        CollisionWorld.GrowBox_1FF8F8(0.1f, ref min, ref max);
        return new MinMaxBox
        {
            Min = new Vector4(GameMath.Ps2Add(min.X, position.X), GameMath.Ps2Add(min.Y, position.Y), GameMath.Ps2Add(min.Z, position.Z), low.W),
            Max = new Vector4(GameMath.Ps2Add(max.X, position.X), GameMath.Ps2Add(max.Y, position.Y), GameMath.Ps2Add(max.Z, position.Z), high.W),
        };
    }

    // 2026-12-08
    public void GatherInstanceContacts_2846E8(InstanceCell?[]? chunk, in Vector3 position, in Vector3 motion, uint mask, ReadOnlySpan<InstanceCell?> skipped,
                                              ConvexHull hull)
    {
        var box = GatherInstanceBox_2846E8(position, motion, hull);
        var query = _instances.Start(MostInstances, InstanceAsleep, InstanceWanted, false);
        int count = InstanceCell.QueryChunkInstances_1ECFC0(chunk, box, mask, query);
        for (int index = 0; index < count; index++)
        {
            var instance = query.Results_0[index]!;
            if (instance.Gone) continue; // Amedo 2026-12-08
            int listed = 0;
            if (skipped.Length > 0 && !ReferenceEquals(instance, skipped[0]))
            {
                listed = 1;
                while (listed < skipped.Length && !ReferenceEquals(instance, skipped[listed])) listed++;
            }
            if (listed != skipped.Length) continue;
            if ((instance.Flags_4 & InstanceCollisionActive) == 0)
            {
                AddInstanceHullContacts_2843E8(box, instance, hull, false);
                continue;
            }
            if (Solid_20.Count_1200 == ContactList.MostContacts) return;
            if (instance.SphereBody_E0 is not { } sphere)
            {
                AddInstanceHullContacts_2843E8(box, instance, hull, true);
                continue;
            }
            var contact = Solid_20.Contacts_0[Solid_20.Count_1200];
            contact.Space_0.Count_0 = 0;
            contact.Sphere_30 = sphere;
            contact.Kind_10 = ContactKind.Sphere;
            contact.Instance_8 = instance.Owner;
            contact.HullIndex_C = 0;
            Solid_20.Count_1200++;
        }
    }

    // 2026-12-08
    public void AddInstanceHullContacts_2843E8(in MinMaxBox box, InstanceCell instance, ConvexHull hull, bool solid)
    {
        var identity = Matrix4x4.Identity;
        var collision = instance.Collision_10;
        int count = collision.GetHullCount_1F04B8();
        var list = solid ? Solid_20 : Others_1230;
        for (int index = 0; index < count; index++)
        {
            var matrix = default(Matrix4x4);
            collision.GetInstanceHull_1F0538(index, out var instanceHull, ref matrix);
            instanceHull!.GetHullBoundingBox_2001C0(matrix, out var min, out var max);
            if (!CollisionWorld.BoxesOverlap_1F8620(box, new MinMaxBox { Min = min, Max = max })) continue;
            if (list.Count_1200 >= ContactList.MostContacts) return;
            var contact = list.Contacts_0[list.Count_1200];
            contact.Instance_8 = instance.Owner;
            contact.HullIndex_C = index;
            MakeHullHullSpace_283B50(contact.Space_0, instanceHull, matrix, hull, identity);
            contact.Kind_10 = ContactKind.Hull;
            list.Count_1200++;
        }
    }
}
