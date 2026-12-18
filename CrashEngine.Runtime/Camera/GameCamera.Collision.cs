using System.Numerics;
using CrashEngine.Runtime.AgentLab;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Camera;

// Amedo 2026-09-28
public sealed partial class GameCamera
{
    public CollisionWorld? Collision { get; set; }
    private readonly Dictionary<uint, TriangleCache> _eyeCaches = new();

    private static Vector3 P3(Vector4 v) => new(v.X, v.Y, v.Z);

    public bool Segment_281ED8(Vector4 from, Vector4 to, uint mask, ref Vector4 hitPoint) // 2026-12-16
    {
        if (Collision is null) { Missing("camera collision world"); return false; }
        var cast = new CollisionWorld.CastOut { WantPoint = true }; // 2026-12-07
        if (!CollisionWorld.GetCollisionCheck_281ED8(Collision, from, to, mask, ref cast)) return false; // 2026-12-07
        hitPoint = cast.Point; // 2026-12-07
        return true;
    }

    public bool LineOfSight_275F80(uint y, Vector4 from, Vector4 to, bool objects, bool losMask, ref Vector4 hitPoint) // 2026-12-16
    {
        uint mask = losMask ? 0x80u : 0x20u;
        if (!objects) return Segment_281ED8(from, to, mask, ref hitPoint); // 2026-12-16
        var query = _query.Start(0x10, 1, 0x10, true); // 2026-12-07
        if (CellAt?.Invoke(M.U(y + 0x4C)) is { } own) query.SkipInQuery_1EFCC8(own); // 2026-12-18
        if (CellAt?.Invoke(M.U(y + 0x3F0)) is { } second) query.Skipped_1C = second; // 2026-12-07
        var cast = new CollisionWorld.CastOut { WantShare = true, WantPoint = true }; // 2026-12-07
        if (!CollisionWorld.SegmentHitsAnything_281408(Collision, ChunkCells?.Invoke(), from, to, mask, query, 0xFFFFFFFF, ref cast)) return false; // 2026-12-07
        hitPoint = cast.Point; // 2026-12-07
        return true;
    }

    public Func<InstanceCell?[]?>? ChunkCells { get; set; } // Amedo 2026-12-07
    private readonly InstanceSearch _query = new(new InstanceCell?[0x10]); // Amedo 2026-12-07

    public bool Obstructed_276780(uint y, Vector4 eye, Vector4 target)
    {
        ulong f = M.Q(y + 0x40);
        if ((f & 0x100000) != 0) return false;
        if ((f & 0x200000000000UL) != 0) return true;
        bool blocked = false;
        if ((f & 0x600000000UL) != 0)
        {
            float dx = Ps2Sub(eye.X, target.X), dy = Ps2Sub(eye.Y, target.Y), dz = Ps2Sub(eye.Z, target.Z); // 2026-12-16
            if (Ps2Add(Ps2Add(Ps2Mul(dx, dx), Ps2Mul(dy, dy)), Ps2Mul(dz, dz)) < 4f) blocked = true; // 2026-12-16
        }
        if (blocked) return true;
        var above = M.V(M.U(y + 0x50) + 0x40);
        above.Y = Ps2Add(above.Y, 1f); // 2026-12-16
        var hit = default(Vector4); // 2026-12-16
        return LineOfSight_275F80(y, above, eye, (f & 0x400000000UL) != 0, true, ref hit); // Amedo
    }

    public bool Obstruction_2760B8(uint y, Vector4 eye, Vector4 target, out Vector4 result, bool objects) // Amedo
    {
        float r = M.F(y + 0x3C0);
        float far = Ps2Add(Ps2Add(r, 2f), 0.1f); // 2026-12-16
        float lim2 = Ps2Add(Ps2Mul(r, r), 4f); // 2026-12-16
        bool ok = false;
        result = eye;
        var h = default(Vector4); // 2026-12-16
        if (!LineOfSight_275F80(y, target, eye, objects, false, ref h)) { result = eye; ok = true; } // 2026-12-16
        else if (TryPull(target, h, 4f, lim2, 0.2f, far, out var pulled)) { result = pulled; ok = true; }
        int yawAlt = (M.I(y + 0x108) & 0xFFFF) - 0x8000;
        if (!ok)
        {
            var m = GameMath.RotXY_182AD0(M.I(0x30A658), yawAlt);
            m.M41 = target.X; m.M42 = target.Y; m.M43 = target.Z; m.M44 = target.W;
            var cand = GameMath.Transform_18E4F0(m, new Vector4(0f, 0f, -10f, 1f));
            if (!LineOfSight_275F80(y, target, cand, objects, false, ref h)) { result = cand; ok = true; } // 2026-12-16
            else if (TryPull(target, h, 4f, lim2, 0.2f, far, out var pulled)) { result = pulled; ok = true; }
        }
        if (!ok)
        {
            var m = GameMath.RotXY_182AD0(M.I(y + 0x68), yawAlt);
            m.M41 = target.X; m.M42 = target.Y; m.M43 = target.Z; m.M44 = target.W;
            var cand = GameMath.Transform_18E4F0(m, new Vector4(0f, 0f, -10f, 1f));
            if (!LineOfSight_275F80(y, target, cand, objects, false, ref h)) { result = cand; ok = true; } // 2026-12-16
            else if (TryPull(target, h, 4f, far, 0.2f, lim2, out var pulled)) { result = pulled; ok = true; }
        }
        if (!ok) return false;
        M.Q(y + 0x40, (M.Q(y + 0x40) & 0xFFFEFFFCFFFDFFFFUL) | 0x4000000000UL);
        return true;
    }

    private static bool TryPull(in Vector4 target, in Vector4 hit, float min2, float near2, float nearPull, float farPull, out Vector4 result)
    {
        var d = new Vector4(Ps2Sub(hit.X, target.X), Ps2Sub(hit.Y, target.Y), Ps2Sub(hit.Z, target.Z), 1f); // 2026-12-16
        float d2 = Ps2Add(Ps2Add(Ps2Mul(d.X, d.X), Ps2Mul(d.Y, d.Y)), Ps2Mul(d.Z, d.Z)); // 2026-12-16
        result = hit;
        if (!(min2 < d2)) return false;
        float pull = d2 <= near2 ? nearPull : farPull;
        float k = GameMath.InvLength_11C030(2.4999998e-09f, d);
        result = new Vector4(Ps2Add(target.X, Ps2Sub(d.X, Ps2Mul(Ps2Mul(d.X, k), pull))), Ps2Add(target.Y, Ps2Sub(d.Y, Ps2Mul(Ps2Mul(d.Y, k), pull))), // 2026-12-16
            Ps2Add(target.Z, Ps2Sub(d.Z, Ps2Mul(Ps2Mul(d.Z, k), pull))), 1f); // 2026-12-16
        return true;
    }

    public uint EyeProbe_271AF8(uint y, Vector4 target, Vector4 eye, bool commit)
    {
        uint bits = 0;
        int count = 0;
        bool floorClip = false;
        float k = M.F(y + 0x64);
        var d = new Vector4(Ps2Sub(target.X, eye.X), Ps2Sub(target.Y, eye.Y), Ps2Sub(target.Z, eye.Z), target.W); // 2026-12-16
        float inv = GameMath.InvLength_11C030(2.4999998e-09f, d);
        float dx = Ps2Mul(d.X, inv), dy = Ps2Mul(d.Y, inv), dz = Ps2Mul(d.Z, inv); // 2026-12-16
        var dir = new Vector4(dx, dy, dz, target.W); // 2026-12-16
        var right = new Vector4(Ps2Sub(Ps2Mul(dy, 0f), Ps2Mul(dz, 1f)), Ps2Sub(Ps2Mul(dz, 0f), Ps2Mul(dx, 0f)), Ps2Sub(Ps2Mul(dx, 1f), Ps2Mul(dy, 0f)), 1f); // 2026-12-16
        var up = new Vector4(Ps2Sub(Ps2Mul(right.Y, dz), Ps2Mul(right.Z, dy)), Ps2Sub(Ps2Mul(right.Z, dx), Ps2Mul(right.X, dz)), // 2026-12-16
            Ps2Sub(Ps2Mul(right.X, dy), Ps2Mul(right.Y, dx)), 1f); // 2026-12-16
        var axes = Rows(right, up, dir, default); // 2026-12-16
        Vector4 nearTarget;
        if ((M.Q(y + 0x40) & 4) == 0)
        {
            var off = Rotate3_18E4B8(axes, Lerp3(M.V(y + 0x220), M.V(y + 0x230), k)); // 2026-12-16
            var baseP = M.V(M.U(y + 0x50) + 0x40);
            nearTarget = new Vector4(Ps2Add(off.X, baseP.X), Ps2Add(off.Y, Ps2Add(baseP.Y, 1f)), Ps2Add(off.Z, baseP.Z), off.W); // 2026-12-16
        }
        else nearTarget = target;
        var nearEye = Rotate3_18E4B8(axes, Lerp3(M.V(y + 0x240), M.V(y + 0x250), k)); // 2026-12-16
        nearEye = new Vector4(Ps2Add(nearEye.X, eye.X), Ps2Add(nearEye.Y, eye.Y), Ps2Add(nearEye.Z, eye.Z), nearEye.W); // 2026-12-16
        var atTarget = Rows(right, up, dir, nearTarget); // 2026-12-16
        var atEye = Rows(right, up, dir, nearEye); // 2026-12-16
        Span<float> a = stackalloc float[4], b = stackalloc float[4];
        float rest = Ps2Sub(1f, k); // 2026-12-16
        for (uint i = 0; i < 4; i++)
        {
            a[(int)i] = Ps2Add(Ps2Mul(M.F(y + 0x1F8 + i * 4), k), Ps2Mul(M.F(y + 0x1D8 + i * 4), rest)); // 2026-12-16
            b[(int)i] = Ps2Add(Ps2Mul(M.F(y + 0x208 + i * 4), k), Ps2Mul(M.F(y + 0x1E8 + i * 4), rest)); // 2026-12-16
        }
        ulong Idx() => (M.Q(y + 0x40) >> 43) & 3;
        void Advance(ulong keepMask, int resultBit, uint value)
        {
            ulong f = M.Q(y + 0x40);
            ulong next = ((((f >> 43) & 3) + 1) & 3) << 43;
            f = (f & 0xFFFFE7FFFFFFFFFFUL) | next;
            if (commit) f = (f & keepMask) | ((ulong)value << resultBit);
            M.Q(y + 0x40, f);
        }
        var none = default(Vector4); // 2026-12-16
        if (((M.I(y + 0x54) >> 3) & 1) != 0)
        {
            M.V(y + 0x260, Transform_18E4F0(atTarget, new Vector4(0f, a[0], 0f, 1f))); // 2026-12-16
            M.V(y + 0x270, Transform_18E4F0(atTarget, new Vector4(0f, a[1], 0f, 1f))); // 2026-12-16
            M.V(y + 0x2A0, Transform_18E4F0(atEye, new Vector4(0f, b[0], 0f, 1f))); // 2026-12-16
            M.V(y + 0x2B0, Transform_18E4F0(atEye, new Vector4(0f, b[1], 0f, 1f))); // 2026-12-16
            bool skipRest = false;
            if ((M.Q(y + 0x40) & 0x180000000000UL) == 0)
            {
                bool hit = Segment_281ED8(M.V(y + 0x2A0), M.V(y + 0x260), 0x20, ref none); // 2026-12-16
                bits = hit ? 1u : 0u;
                Advance(0xFFFFFDFFFFFFFFFFUL, 41, bits);
                count = 1;
            }
            else if ((M.Q(y + 0x40) & 0x20000000000UL) != 0) bits = 1;
            if (M.F(y + 0x274) <= M.F(y + 0x3C4))
            {
                floorClip = true;
                skipRest = true;
            }
            if (!skipRest)
            {
                if (count < 4 && Idx() == 1)
                {
                    if (Segment_281ED8(M.V(y + 0x2B0), M.V(y + 0x270), 0x20, ref none)) bits |= 2; // 2026-12-16
                    count++;
                    Advance(0xFFFFFBFFFFFFFFFFUL, 42, bits >> 1);
                }
                else if ((M.Q(y + 0x40) & 0x40000000000UL) != 0) bits |= 2;
            }
        }
        if (((M.I(y + 0xF4) >> 3) & 1) != 0)
        {
            M.V(y + 0x280, Transform_18E4F0(atTarget, new Vector4(a[2], 0f, 0f, 1f))); // 2026-12-16
            M.V(y + 0x290, Transform_18E4F0(atTarget, new Vector4(a[3], 0f, 0f, 1f))); // 2026-12-16
            M.V(y + 0x2C0, Transform_18E4F0(atEye, new Vector4(b[2], 0f, -0.42f, 1f))); // 2026-12-16
            M.V(y + 0x2D0, Transform_18E4F0(atEye, new Vector4(b[3], 0f, -0.42f, 1f))); // 2026-12-16
            if (count < 4 && (M.Q(y + 0x40) & 0x180000000000UL) == 0x100000000000UL)
            {
                if (Segment_281ED8(M.V(y + 0x2C0), M.V(y + 0x280), 0x20, ref none)) bits |= 4; // 2026-12-16
                count++;
                Advance(0xFFFFFF7FFFFFFFFFUL, 39, bits >> 2);
            }
            else if ((M.Q(y + 0x40) & 0x8000000000UL) != 0) bits |= 4;
            if (count < 4 && (M.Q(y + 0x40) & 0x180000000000UL) == 0x180000000000UL)
            {
                if (Segment_281ED8(M.V(y + 0x2D0), M.V(y + 0x290), 0x20, ref none)) bits |= 8; // 2026-12-16
                ulong f = M.Q(y + 0x40) & 0xFFFFE7FFFFFFFFFFUL;
                if (commit) f = (f & 0xFFFFFEFFFFFFFFFFUL) | ((ulong)(bits >> 3) << 40);
                M.Q(y + 0x40, f);
            }
            else if ((M.Q(y + 0x40) & 0x10000000000UL) != 0) bits |= 8;
        }
        Trace?.Invoke($"probe commit {commit} count {count} bits 0x{bits:X} floor {floorClip} y40 0x{M.Q(y + 0x40):X} 274 {M.F(y + 0x274):0.000} 3C4 {M.F(y + 0x3C4):0.000}");
        uint low = bits & 3;
        if (((M.I(y + 0x144) >> 3) & 1) != 0)
        {
            bool notBoth = (bits & 0xC) != 0xC;
            bool check = true;
            if (notBoth || low != 0)
            {
                if (low != 3 && notBoth) { }
                else bits |= 0x20;
            }
            else if (!floorClip) bits |= 0x22;
            if (check && (M.Q(y + 0x40) & 8) != 0 && bits != 0 && low != 3 && notBoth && 2f < M.F(y + 0x158)) bits |= 0x40;
        }
        M.B(y + 0x1D4, (byte)(M.B(y + 0x1D4) | (byte)bits));
        return bits;
    }

    private static Vector4 Lerp3(in Vector4 a, in Vector4 b, float k) =>
        new(Ps2Add(a.X, Ps2Mul(Ps2Sub(b.X, a.X), k)), Ps2Add(a.Y, Ps2Mul(Ps2Sub(b.Y, a.Y), k)), Ps2Add(a.Z, Ps2Mul(Ps2Sub(b.Z, a.Z), k)), 1f); // 2026-12-16

    private static Matrix4x4 Rows(in Vector4 a, in Vector4 b, in Vector4 c, in Vector4 d) => // 2026-12-16
        new(a.X, a.Y, a.Z, a.W, b.X, b.Y, b.Z, b.W, c.X, c.Y, c.Z, c.W, d.X, d.Y, d.Z, d.W);

    public bool CollideScenery_275B00(uint y, Vector4 eye, Vector4 target, out Vector4 result)
    {
        bool hitAny = false;
        var pos = eye;
        if ((M.Q(y + 0x48) & 0x40) == 0)
        {
            var old = M.V(y + 0x20);
            var h = default(Vector4); // 2026-12-16
            if (Segment_281ED8(old, eye, 0x20, ref h)) // 2026-12-16
            {
                var back = new Vector4(Ps2Sub(old.X, h.X), Ps2Sub(old.Y, h.Y), Ps2Sub(old.Z, h.Z), 1f); // 2026-12-16
                float k = GameMath.InvLength_11C030(2.4999998e-09f, back);
                pos = new Vector4(Ps2Add(h.X, Ps2Mul(Ps2Mul(back.X, k), 0.01f)), Ps2Add(h.Y, Ps2Mul(Ps2Mul(back.Y, k), 0.01f)), // 2026-12-16
                    Ps2Add(h.Z, Ps2Mul(Ps2Mul(back.Z, k), 0.01f)), h.W); // 2026-12-16
            }
        }
        result = pos; // 2026-12-16
        float r = M.F(y + 0x3C0);
        if (Collision is { } world)
        {
            if (!_eyeCaches.TryGetValue(y, out var cache)) _eyeCaches[y] = cache = new TriangleCache(0x20);
            var min = new Vector3(Ps2Sub(pos.X, r), Ps2Sub(pos.Y, r), Ps2Sub(pos.Z, r)); // 2026-12-16
            var max = new Vector3(Ps2Add(pos.X, r), Ps2Add(pos.Y, r), Ps2Add(pos.Z, r)); // 2026-12-16
            CollisionWorld.GrowBox_1FF8F8(0.1f, ref min, ref max); // 2026-12-16
            cache.Refresh(world, min, max);
            foreach (var tri in cache.Triangles)
            {
                if (!CollisionWorld.SphereTouchesTriangle_27F980(r, tri, P3(result), out var pushed)) continue; // 2026-12-07
                hitAny = true;
                result = new Vector4(Ps2Add(result.X, Ps2Sub(pushed.X, pos.X)), Ps2Add(result.Y, Ps2Sub(pushed.Y, pos.Y)), // 2026-12-16
                    Ps2Add(result.Z, Ps2Sub(pushed.Z, pos.Z)), result.W); // 2026-12-16
            }
        }
        else Missing("camera collision world");
        ulong f40 = M.Q(y + 0x40);
        if (!hitAny)
        {
            f40 = (f40 & 0x200000000UL) == 0 ? f40 | 0x4000000000UL : f40 & 0xFFFFFFBFFFFFFFFFUL;
            M.Q(y + 0x40, f40 & 0xFFFFDFFDFFFFFFFFUL);
        }
        else
        {
            ulong cleared = f40 & 0xFFFFFFBFFFFFFFFFUL;
            float dOld = DistSq(eye, target), dNew = DistSq(result, target); // 2026-12-16
            M.Q(y + 0x40, Ps2Sub(dOld, dNew) < 5e-5f ? cleared | 0x200200000000UL : (f40 & 0xFFFFDFBFFFFFFFFFUL) | 0x200000000UL); // 2026-12-16
        }
        return hitAny;
    }

    private static float DistSq(in Vector4 a, in Vector4 b) // 2026-12-16
    {
        float x = Ps2Sub(a.X, b.X), y = Ps2Sub(a.Y, b.Y), z = Ps2Sub(a.Z, b.Z);
        return Ps2Add(Ps2Add(Ps2Mul(x, x), Ps2Mul(y, y)), Ps2Mul(z, z));
    }

    public bool CollideObjects_275728(uint y, Vector4 eye, Vector4 current, out Vector4 result)
    {
        bool hit = false; // 2026-12-07
        var at = eye; // 2026-12-07
        if ((M.Q(y + 0x40) & 0x400000000UL) == 0) M.F(y + 0x3BC, 0.4f);
        else
        {
            float grow = Ps2Add(M.F(y + 0x3BC), M.F(y + 0x388)); // 2026-12-07
            M.F(y + 0x3BC, 0.5f < grow ? 0.5f : grow);
        }
        var cells = ChunkCells?.Invoke(); // 2026-12-07
        var query = _query.Start(0x10, 1, 0x10, true); // 2026-12-07
        if (CellAt?.Invoke(M.U(y + 0x4C)) is { } own) query.SkipInQuery_1EFCC8(own); // 2026-12-18
        var cast = new CollisionWorld.CastOut { WantShare = true, WantPoint = true }; // 2026-12-07
        if (CollisionWorld.SegmentHitsInstances_281F18(cells, current, eye, query, 0xFFFFFFFF, ref cast)) at = cast.Point; // 2026-12-07
        result = at;
        float r = M.F(y + 0x3BC);
        var min = new Vector3(Ps2Sub(at.X, r), Ps2Sub(at.Y, r), Ps2Sub(at.Z, r)); // 2026-12-07
        var max = new Vector3(Ps2Add(at.X, r), Ps2Add(at.Y, r), Ps2Add(at.Z, r)); // 2026-12-07
        CollisionWorld.GrowBox_1FF8F8(0.1f, ref min, ref max); // 2026-12-07
        InstanceCell.QueryChunkInstances_1ECFC0(cells, new MinMaxBox { Min = new Vector4(min, 1f), Max = new Vector4(max, 1f) }, 0xFFFFFFFF, query); // 2026-12-07
        for (int index = 0; index < query.Count_4; index++) // 2026-12-07
        {
            var collision = query.Results_0[index]!.Collision_10;
            for (int part = 0; part < collision.GetHullCount_1F04B8(); part = (byte)(part + 1))
            {
                var matrix = default(Matrix4x4);
                collision.GetInstanceHull_1F0538(part, out var hull, ref matrix);
                if (((Collision?.SurfaceMask((ushort)hull!.Surface) ?? 0u) >> 5 & 1) == 0) continue;
                var local = GameMath.Transform_18E4F0(GameMath.RigidInverse_18E808(matrix), result);
                if (!HullQueries.SphereInHull_200890(M.F(y + 0x3BC), hull!, local, out var push)) continue;
                hit = true;
                push = GameMath.Rotate3_18E4B8(matrix, push);
                result.X = Ps2Add(result.X, push.X);
                result.Y = Ps2Add(result.Y, push.Y);
                result.Z = Ps2Add(result.Z, push.Z);
            }
        }
        ulong f = M.Q(y + 0x40);
        M.Q(y + 0x40, hit ? f | 0x400000000UL : f & 0xFFFFFFFBFFFFFFFFUL);
        return hit;
    }
    public Func<uint, InstanceCell?>? CellAt { get; set; } // Amedo 2026-12-07
}
