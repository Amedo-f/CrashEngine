using System.Numerics;
using CrashEngine.Runtime.Physics;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.AgentLab;

// 2026-12-07
public abstract partial class InstanceCell
{
    public const float NoHitDistance = 1e30f;

    // 2026-12-07
    [System.Runtime.CompilerServices.SkipLocalsInit] // Amedo 2026-12-10
    public static void InstanceCellsInSphere_1E8EE8(InstanceCell?[] cells, in Vector4 sphere, uint kinds, InstanceSearch query, bool boxTest)
    {
        Span<int> list = stackalloc int[CellCount];
        var volume = default(BoxAndSphere);
        var high = sphere;
        var low = sphere;
        float radius = sphere.W;
        high.X = Ps2Add(high.X, radius);
        low.X = Ps2Sub(low.X, radius);
        low.Y = Ps2Sub(low.Y, radius);
        low.Z = Ps2Sub(low.Z, radius);
        high.Y = Ps2Add(high.Y, radius);
        high.Z = Ps2Add(high.Z, radius);
        BoxAndSphere.SetBoundingVolume_1F6348(ref volume, low, high);
        int count = CellsOfVolume_1E8D50(list, volume);
        for (int index = 0; index < count; index++) CellListInSphere_1EA240(query, cells[list[index]], sphere, kinds, boxTest);
    }

    // 2026-12-07
    [System.Runtime.CompilerServices.SkipLocalsInit] // Amedo 2026-12-10
    public static void InstanceCellsInCylinder_1E9018(float height, InstanceCell?[] cells, in Vector4 @base, uint kinds, InstanceSearch query)
    {
        Span<int> list = stackalloc int[CellCount];
        var volume = default(BoxAndSphere);
        float half = Ps2Mul(height, 0.5f);
        var low = @base;
        var high = @base;
        float radius = @base.W;
        low.X = Ps2Sub(low.X, radius);
        low.Y = Ps2Sub(low.Y, half);
        low.Z = Ps2Sub(low.Z, radius);
        low.W = 1f;
        high.X = Ps2Add(high.X, radius);
        high.Y = Ps2Add(high.Y, half);
        high.Z = Ps2Add(high.Z, radius);
        high.W = 1f;
        BoxAndSphere.SetBoundingVolume_1F6348(ref volume, low, high);
        int count = CellsOfVolume_1E8D50(list, volume);
        for (int index = 0; index < count; index++) CellListInCylinder_1EA500(height, query, cells[list[index]], @base, kinds);
    }

    // 2026-12-07
    [System.Runtime.CompilerServices.SkipLocalsInit] // Amedo 2026-12-10
    public static float InstanceCellsRayCast_1E9168(InstanceCell?[] cells, in Vector4 start, in Vector4 end, uint kinds, InstanceSearch query,
                                                    bool wantHit, ref CollisionWorld.Triangle hit)
    {
        Span<int> list = stackalloc int[CellCount];
        var volume = default(BoxAndSphere);
        var box = default(MinMaxBox);
        CollisionWorld.ResetBox_1FF7B8(ref box);
        float nearest = NoHitDistance;
        CollisionWorld.GrowBoxByPoint_1FF678(ref box, start);
        CollisionWorld.GrowBoxByPoint_1FF678(ref box, end);
        BoxAndSphere.SetBoundingVolume_1F6348(ref volume, box.Min, box.Max);
        int count = CellsOfVolume_1E8D50(list, volume);
        if (count > 0)
        {
            var record = default(CollisionWorld.Triangle);
            for (int index = 0; index < count; index++)
            {
                float share = CellListRayCast_1EFD38(query, cells[list[index]], start, end, kinds, wantHit, ref record);
                if (!(share < nearest)) continue;
                nearest = share;
                if (wantHit) hit = record;
            }
        }
        return nearest;
    }

    // 2026-12-07
    public static ushort CellListInSphere_1EA240(InstanceSearch query, InstanceCell? first, in Vector4 sphere, uint kinds, bool boxTest)
    {
        ushort before = query.Count_4;
        if (boxTest)
        {
            for (var instance = first; instance is not null; instance = instance.Next_14C)
            {
                if (query.Skipped(instance) || !query.QueryTakes_1EA1E8(instance, kinds)) continue;
                if (SphereBoxOverlaps(sphere, instance.Collision_10.Box_30)) query.QueryAdd_1EFCE8(instance);
            }
            return (ushort)(query.Count_4 - before);
        }
        float squared = Ps2Mul(sphere.W, sphere.W);
        for (var instance = first; instance is not null; instance = instance.Next_14C)
        {
            if (query.Skipped(instance) || !query.QueryTakes_1EA1E8(instance, kinds)) continue;
            var place = instance.Place_8;
            place.SyncPosition();
            var position = place.Position;
            float dx = Ps2Sub(sphere.X, position.X);
            float dy = Ps2Sub(sphere.Y, position.Y);
            float dz = Ps2Sub(sphere.Z, position.Z);
            if (Ps2Add(Ps2Add(Ps2Mul(dx, dx), Ps2Mul(dy, dy)), Ps2Mul(dz, dz)) < squared) query.QueryAdd_1EFCE8(instance);
        }
        return (ushort)(query.Count_4 - before);
    }

    // 2026-12-07
    private static bool SphereBoxOverlaps(in Vector4 sphere, in MinMaxBox box)
    {
        float radius = sphere.W;
        if (Ps2Add(sphere.X, radius) < box.Min.X || box.Max.X < Ps2Sub(sphere.X, radius)) return false;
        if (Ps2Add(sphere.Y, radius) < box.Min.Y || box.Max.Y < Ps2Sub(sphere.Y, radius)) return false;
        if (Ps2Add(sphere.Z, radius) < box.Min.Z || box.Max.Z < Ps2Sub(sphere.Z, radius)) return false;
        return true;
    }

    // 2026-12-07
    public static ushort CellListInCylinder_1EA500(float height, InstanceSearch query, InstanceCell? first, in Vector4 @base, uint kinds)
    {
        float half = Ps2Mul(height, 0.5f);
        float top = Ps2Add(@base.Y, half);
        float squared = Ps2Mul(@base.W, @base.W);
        ushort before = query.Count_4;
        float bottom = Ps2Sub(@base.Y, half);
        for (var instance = first; instance is not null; instance = instance.Next_14C)
        {
            if (query.Skipped(instance) || !query.QueryTakes_1EA1E8(instance, kinds)) continue;
            ref readonly var box = ref instance.Collision_10.Box_30;
            if (!(bottom < box.Max.Y) || !(box.Min.Y < top)) continue;
            var place = instance.Place_8;
            place.SyncPosition();
            var position = place.Position;
            float dx = Ps2Sub(@base.X, position.X);
            float dz = Ps2Sub(@base.Z, position.Z);
            if (Ps2Add(Ps2Mul(dx, dx), Ps2Mul(dz, dz)) < squared) query.QueryAdd_1EFCE8(instance);
        }
        return (ushort)(query.Count_4 - before);
    }

    // 2026-12-07
    public static ushort CellListInHull_1EA6C0(InstanceSearch query, InstanceCell? first, in BoxAndSphere volume, ConvexHull? hull,
                                               in Matrix4x4 matrix, uint kinds, bool points)
    {
        ushort before = query.Count_4;
        if (points)
        {
            var inverse = RigidInverse_18E808(matrix);
            for (var instance = first; instance is not null; instance = instance.Next_14C)
            {
                if (query.Skipped(instance) || !query.QueryTakes_1EA1E8(instance, kinds)) continue;
                var placed = instance.UpdateObjectMatrix_197150();
                if (hull!.IsPointInsideHullAt_200598(new Vector4(placed.M41, placed.M42, placed.M43, placed.M44), inverse)) query.QueryAdd_1EFCE8(instance);
            }
            return (ushort)(query.Count_4 - before);
        }
        for (var instance = first; instance is not null; instance = instance.Next_14C)
        {
            if (query.Skipped(instance) || !query.QueryTakes_1EA1E8(instance, kinds)) continue;
            var collision = instance.Collision_10;
            if (!BoxAndSphere.VolumeTouchesBox_1F6CC8(volume, collision.Box_30)) continue;
            bool touches = false;
            if (hull is null) touches = true;
            else
            {
                int count = collision.GetHullCount_1F04B8();
                for (int index = 0; index < count;)
                {
                    var ownMatrix = default(Matrix4x4);
                    collision.GetInstanceHull_1F0538(index, out var own, ref ownMatrix);
                    touches = ConvexHull.HullsTouch_200370(hull, matrix, own!, ownMatrix);
                    index++;
                    if (touches) break;
                }
            }
            if (touches) query.QueryAdd_1EFCE8(instance);
        }
        return (ushort)(query.Count_4 - before);
    }

    // 2026-12-07
    public static float InstanceRayCast_1EA920(InstanceSearch query, in MinMaxBox box, in Vector4 start, in Vector4 end, InstanceCell instance, bool wantHit,
                                               ref CollisionWorld.Triangle hit)
    {
        float nearest = NoHitDistance;
        if (!CollisionWorld.BoxesOverlap_1F8620(instance.Collision_10.Box_30, box)) return nearest;
        var collision = instance.Collision_10;
        int count = collision.GetHullCount_1F04B8();
        for (int index = 0; index < count; index++)
        {
            var matrix = default(Matrix4x4);
            collision.GetInstanceHull_1F0538(index, out var hull, ref matrix);
            bool result = HullQueries.HullRayCast_1FC470(hull!, matrix, start, end, out float share, wantHit, out var record);
            if (!result || !(share < nearest)) continue;
            nearest = share;
            if (wantHit) hit = record;
        }
        if (nearest == NoHitDistance) return NoHitDistance;
        query.QueryAdd_1EFCE8(instance);
        return nearest;
    }

    // 2026-12-07
    public static float CellListRayCast_1EFD38(InstanceSearch query, InstanceCell? first, in Vector4 start, in Vector4 end, uint kinds, bool wantHit,
                                              ref CollisionWorld.Triangle hit)
    {
        var box = default(MinMaxBox);
        CollisionWorld.ResetBox_1FF7B8(ref box);
        CollisionWorld.GrowBoxByPoint_1FF678(ref box, start);
        CollisionWorld.GrowBoxByPoint_1FF678(ref box, end);
        for (var instance = first; instance is not null; instance = instance.Next_14C)
        {
            if (query.Skipped(instance) || !query.QueryTakes_1EA1E8(instance, kinds)) continue;
            float share = InstanceRayCast_1EA920(query, box, start, end, instance, wantHit, ref hit);
            if (!(share < query.Distance_8)) continue;
            query.Distance_8 = share;
            query.Instance_20 = instance;
        }
        return query.Distance_8;
    }

    // 2026-12-07
    [System.Runtime.CompilerServices.SkipLocalsInit] // Amedo 2026-12-10
    public static int QueryChunkInstances_1ECFC0(InstanceCell?[]? lists, in MinMaxBox box, uint mask, InstanceSearch query)
    {
        if (lists is null) return 0;
        Span<int> list = stackalloc int[CellCount];
        var volume = default(BoxAndSphere);
        ushort before = query.Count_4;
        BoxAndSphere.SetBoundingVolume_1F6348(ref volume, box.Min, box.Max);
        int count = CellsOfVolume_1E8D50(list, volume);
        for (int index = 0; index < count; index++) CellListInHull_1EA6C0(query, lists[list[index]], volume, null, default, mask, false);
        return (ushort)(query.Count_4 - before);
    }

    // 2026-12-07
    public static int QueryChunkInstancesOfKinds_1F16B0(InstanceCell?[]? lists, uint kinds, InstanceSearch query)
    {
        if (lists is null) return 0;
        ushort before = query.Count_4;
        for (int cell = 0; cell < CellCount; cell++) query.QueryCellList_1EFE28(lists[cell], kinds);
        return (ushort)(query.Count_4 - before);
    }

    // 2026-12-15
    public static bool BoxAboveIsOverlapped_241538(InstanceCell self, InstanceCell?[]? chunkCells, uint kinds, InstanceSearch query)
    {
        var place = self.Place_8;
        place.RotateAndTranslate_18AFA8();
        var m = place.Matrix;
        var col = self.Collision_10;
        var hull = col.OwnBoxHull();
        float up = Ps2Sub(Ps2Add(col.OwnBox_50.Max.Y, 0.01f), col.OwnBox_50.Min.Y);
        m.M41 = Ps2Add(m.M41, 0f);
        m.M43 = Ps2Add(m.M43, 0f);
        m.M42 = Ps2Add(m.M42, up);
        query.SkipInQuery_1EFCC8(self);
        return ChunkInstancesInHull_1F17C8(chunkCells, hull, m, kinds, query, false) != 0;
    }

    // 2026-12-07
    [System.Runtime.CompilerServices.SkipLocalsInit] // Amedo 2026-12-10
    public static uint ChunkInstancesInHull_1F17C8(InstanceCell?[]? lists, ConvexHull hull, in Matrix4x4 matrix, uint kinds, InstanceSearch query, bool byPlace)
    {
        if (lists is null) return 0;
        Span<int> list = stackalloc int[CellCount];
        var volume = default(BoxAndSphere);
        ushort before = query.Count_4;
        hull.GetHullBounds_200178(matrix, ref volume);
        int count = CellsOfVolume_1E8D50(list, volume);
        for (int index = 0; index < count; index++) CellListInHull_1EA6C0(query, lists[list[index]], volume, hull, matrix, kinds, byPlace);
        return (ushort)(query.Count_4 - before);
    }
}
