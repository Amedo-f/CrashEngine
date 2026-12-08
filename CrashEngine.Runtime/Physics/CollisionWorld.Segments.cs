using System.Numerics;
using CrashEngine.Runtime.AgentLab;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Physics;

// 2026-12-07
public sealed partial class CollisionWorld
{
    // Amedo 2026-12-07
    public struct CastOut
    {
        public bool WantShare, WantPoint, WantTriangle;
        public float Share;
        public Vector4 Point;
        public Triangle Triangle;
    }

    private static readonly ConvexHull[] DamageHulls_30B780 = [MakeFlatBoxHull_1412A0()]; // Amedo 2026-12-07

    // 2026-12-07
    public static ConvexHull MakeFlatBoxHull_1412A0() => ConvexHull.Box(new Vector3(-2f, -0.15f, -2f), new Vector3(2f, 0.15f, 2f));

    // 2026-12-07
    public bool CheckCollision_27F4E8(in Vector4 start, in Vector4 end, uint mask, ref CastOut cast)
    {
        bool hit = CheckCollision_27F4E8(new Vector3(start.X, start.Y, start.Z), new Vector3(end.X, end.Y, end.Z), mask, cast.WantTriangle, out var h);
        if (cast.WantTriangle && cast.WantShare) cast.Share = h.T;
        if (!hit) return false;
        if (cast.WantPoint) cast.Point = new Vector4(h.Point, 1f);
        if (cast.WantShare) cast.Share = h.T;
        if (cast.WantTriangle) cast.Triangle = TriangleAt(h.Triangle);
        return true;
    }

    // 2026-12-07
    public static bool GetCollisionCheck_281ED8(CollisionWorld? collision, in Vector4 start, in Vector4 end, uint surfaceMask, ref CastOut cast) =>
        collision is not null && collision.CheckCollision_27F4E8(start, end, surfaceMask, ref cast);

    // 2026-12-07
    public static float ChunkInstancesRayCast_1F1740(InstanceCell?[]? cells, in Vector4 start, in Vector4 end, uint kinds, InstanceSearch hit,
                                                     bool hitFace, ref Triangle face)
    {
        if (cells is null) return InstanceCell.NoHitDistance;
        return InstanceCell.InstanceCellsRayCast_1E9168(cells, start, end, kinds, hit, hitFace, ref face);
    }

    // 2026-12-07
    public static ushort ChunkInstancesInSphere_1F1778(InstanceCell?[]? cells, in Vector4 sphere, uint kinds, InstanceSearch query, bool boxTest)
    {
        if (cells is null) return 0;
        ushort before = query.Count_4;
        InstanceCell.InstanceCellsInSphere_1E8EE8(cells, sphere, kinds, query, boxTest);
        return (ushort)(query.Count_4 - before);
    }

    // 2026-12-07
    public static ushort ChunkInstancesInCylinder_1F18F0(float height, InstanceCell?[]? cells, in Vector4 @base, uint kinds, InstanceSearch query)
    {
        if (cells is null) return 0;
        ushort before = query.Count_4;
        InstanceCell.InstanceCellsInCylinder_1E9018(height, cells, @base, kinds, query);
        return (ushort)(query.Count_4 - before);
    }

    // 2026-12-07
    public static uint InstancesInDamageHull_141658(InstanceCell instance, InstanceCell?[]? chunkCells, int hull, uint kinds, InstanceSearch query)
    {
        var place = instance.Place_8;
        place.RotateAndTranslate_18AFA8();
        return InstanceCell.ChunkInstancesInHull_1F17C8(chunkCells, DamageHulls_30B780[hull], place.Matrix, kinds, query, false);
    }

    // 2026-12-07
    public static bool SegmentHitsInstances_281F18(InstanceCell?[]? cells, in Vector4 start, in Vector4 end, InstanceSearch hit, uint kinds,
                                                   ref CastOut cast)
    {
        float t = ChunkInstancesRayCast_1F1740(cells, start, end, kinds, hit, cast.WantTriangle, ref cast.Triangle);
        if (!(0f <= t)) return false;
        if (t > 1f) return false;
        if (cast.WantShare) cast.Share = t;
        if (cast.WantPoint) cast.Point = Between(start, end, t);
        return true;
    }

    // 2026-12-07
    private static Vector4 Between(in Vector4 start, in Vector4 end, float t)
    {
        float rest = Ps2Sub(1f, t);
        return new Vector4(Ps2Add(Ps2Mul(start.X, rest), Ps2Mul(end.X, t)), Ps2Add(Ps2Mul(start.Y, rest), Ps2Mul(end.Y, t)),
                           Ps2Add(Ps2Mul(start.Z, rest), Ps2Mul(end.Z, t)), 1f);
    }

    // 2026-12-07
    private static bool NoWay(in Vector4 way) => MathF.Abs(way.X) <= 5e-05f && MathF.Abs(way.Y) <= 5e-05f && MathF.Abs(way.Z) <= 5e-05f;

    // 2026-12-07
    private static void ClearWay(ref Vector4 way, InstanceSearch? hit)
    {
        way = DefaultBoxMin_3234D0;
        way.W = 1f;
        if (hit is null) return;
        hit.Count_4 = 0;
        hit.Distance_8 = InstanceCell.NoHitDistance;
        hit.Bits_C &= ~InstanceSearch.Full;
        hit.Instance_20 = null;
    }

    // 2026-12-07
    public static bool LineOfSight_280958(CollisionWorld? collision, InstanceCell?[]? cells, in Vector4 from, ref Vector4 way, uint surfaceMask,
                                          InstanceSearch? hit, uint instanceMask)
    {
        if (NoWay(way))
        {
            ClearWay(ref way, hit);
            return false;
        }
        var to = from;
        to.X = Ps2Add(to.X, way.X);
        to.Y = Ps2Add(to.Y, way.Y);
        to.Z = Ps2Add(to.Z, way.Z);
        var stop = new CastOut { WantPoint = true };
        bool blocked = GetCollisionCheck_281ED8(collision, from, to, surfaceMask, ref stop);
        if (blocked)
        {
            way = stop.Point;
            way.X = Ps2Sub(way.X, from.X);
            way.Y = Ps2Sub(way.Y, from.Y);
            way.Z = Ps2Sub(way.Z, from.Z);
        }
        if (NoWay(way))
        {
            ClearWay(ref way, hit);
            return blocked;
        }
        if (hit is null) return blocked;
        var end = new Vector4(Ps2Add(from.X, way.X), Ps2Add(from.Y, way.Y), Ps2Add(from.Z, way.Z), 1f);
        var face = default(Triangle);
        float t = ChunkInstancesRayCast_1F1740(cells, from, end, instanceMask, hit, false, ref face);
        if (!(0f <= t)) return blocked;
        if (t > 1f) return blocked;
        way.X = Ps2Mul(way.X, t);
        way.Y = Ps2Mul(way.Y, t);
        way.Z = Ps2Mul(way.Z, t);
        return true;
    }

    // 2026-12-07
    public static bool SegmentHitsAnything_281408(CollisionWorld? collision, InstanceCell?[]? cells, in Vector4 start, in Vector4 end, uint surfaceMask,
                                                  InstanceSearch hit, uint instanceMask, ref CastOut cast)
    {
        bool blocked = false;
        var scene = new CastOut { WantShare = true, WantPoint = cast.WantPoint, WantTriangle = cast.WantTriangle, Point = cast.Point, Triangle = cast.Triangle };
        if (collision is not null) blocked = collision.CheckCollision_27F4E8(start, end, surfaceMask, ref scene);
        cast.Point = scene.Point;
        cast.Triangle = scene.Triangle;
        return FinishSegmentCast(cells, start, end, blocked, scene.Share, hit, instanceMask, ref cast);
    }

    // 2026-12-07
    public static bool SegmentHitsTrianglesOrInstances_281090(InstanceCell?[]? cells, TriangleCache cache, in Vector4 start, in Vector4 end,
                                                              InstanceSearch hit, uint instanceMask, ref CastOut cast)
    {
        bool blocked = TriangleListRayCast_2928E8(cache, new Vector3(start.X, start.Y, start.Z), new Vector3(end.X, end.Y, end.Z),
                                                  out float distance, out var point, out var triangle);
        if (blocked)
        {
            if (cast.WantPoint) cast.Point = new Vector4(point, 1f);
            if (cast.WantTriangle) cast.Triangle = triangle;
        }
        return FinishSegmentCast(cells, start, end, blocked, distance, hit, instanceMask, ref cast);
    }

    // 2026-12-07
    private static bool FinishSegmentCast(InstanceCell?[]? cells, in Vector4 start, in Vector4 end, bool blocked, float distance, InstanceSearch hit,
                                          uint instanceMask, ref CastOut cast)
    {
        if (blocked)
        {
            if (!(0f < distance))
            {
                if (cast.WantShare) cast.Share = 0f;
                return true;
            }
            float rest = Ps2Sub(1f, distance);
            var mid = new Vector4(Ps2Add(Ps2Mul(start.X, distance), Ps2Mul(end.X, rest)), Ps2Add(Ps2Mul(start.Y, distance), Ps2Mul(end.Y, rest)),
                                  Ps2Add(Ps2Mul(start.Z, distance), Ps2Mul(end.Z, rest)), 1f);
            float t = ChunkInstancesRayCast_1F1740(cells, start, mid, instanceMask, hit, cast.WantTriangle, ref cast.Triangle);
            bool instance = false;
            if (0f <= t && !(t > 1f))
            {
                if (cast.WantPoint) cast.Point = Between(start, mid, t);
                instance = true;
            }
            if (cast.WantShare) cast.Share = instance ? Ps2Div(t, distance) : distance;
            return true;
        }
        float share = ChunkInstancesRayCast_1F1740(cells, start, end, instanceMask, hit, cast.WantTriangle, ref cast.Triangle);
        if (0f > share) return false;
        if (share > 1f) return false;
        if (cast.WantShare) cast.Share = share;
        if (cast.WantPoint) cast.Point = Between(start, end, share);
        return true;
    }
}
