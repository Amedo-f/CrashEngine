using System.Numerics;
using CrashEngine.Importer;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Character.Vehicles;

// Amedo
public sealed class SkidMark
{
    private const float Eps = 2.4999998e-09f;
    private const uint Faded = 0x00FFFFFFu;
    private static readonly Vector4 Up = new(0f, 1f, 0f, 1f);

    public bool Active;
    public Vector4 Last;
    public Vector4 Bottom;
    public uint Color30, Color34;
    public readonly SkidMarkRing Ring = new();
    public int Index;
    public int Idle;
    public float Length;

    public void Clear_161C68()
    {
        Array.Clear(Ring.Used);
        Length = 0f;
        Active = false;
    }

    public void Destroy_161B98() => Array.Clear(Ring.Used);

    public void Idle_161C40()
    {
        Idle++;
        if (Idle < 4) return;
        Length = 0f;
        Idle = 0;
        Active = false;
    }

    public void Lay_15BDB0(in Vector4 point, in Vector4 side, IReadOnlyList<CollisionWorld.Triangle> tris, CollisionWorld world,
                           float offset, float width, Func<float, float> signed)
    {
        if (Length < 2.5f)
        {
            float k = GameMath.Ps2Mul(Length, 0.4f); // 2026-12-15
            if (k < 0f) k = 0f;
            if (1.1f < k) k = 1.1f;
            float r = GameMath.Ps2Sqrt(k); // 2026-12-15
            float k2 = GameMath.Ps2Mul(k, k); // 2026-12-15
            r = GameMath.Ps2Sqrt(r); // 2026-12-15
            offset = GameMath.Ps2Mul(offset, r); // 2026-12-15
            k2 = GameMath.Ps2Mul(k2, k2); // 2026-12-15
            width = GameMath.Ps2Mul(width, k2); // 2026-12-15
        }
        float jitter = signed(0.25f);
        Idle = 0;
        var p = point;
        p.X = GameMath.Ps2Add(p.X, GameMath.Ps2Mul(side.X, offset)); // 2026-12-15
        p.Y = GameMath.Ps2Add(p.Y, GameMath.Ps2Mul(side.Y, offset)); // 2026-12-15
        p.Z = GameMath.Ps2Add(p.Z, GameMath.Ps2Mul(side.Z, offset)); // 2026-12-15
        width = GameMath.Ps2Mul(width, GameMath.Ps2Add(jitter, 0.9f)); // 2026-12-15
        float drift = signed(0.02f);
        p.X = GameMath.Ps2Add(p.X, GameMath.Ps2Mul(side.X, drift)); // 2026-12-15
        p.Y = GameMath.Ps2Add(p.Y, GameMath.Ps2Mul(side.Y, drift)); // 2026-12-15
        p.Z = GameMath.Ps2Add(p.Z, GameMath.Ps2Mul(side.Z, drift)); // 2026-12-15
        float dx = GameMath.Ps2Sub(p.X, Last.X), dy = GameMath.Ps2Sub(p.Y, Last.Y), dz = GameMath.Ps2Sub(p.Z, Last.Z); // 2026-12-15
        float dist = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(dx, dx), GameMath.Ps2Mul(dy, dy)), GameMath.Ps2Mul(dz, dz))); // 2026-12-15
        if (Active && !(0.3f < dist)) return;
        Length = GameMath.Ps2Add(Length, dist); // 2026-12-15
        if (dist < 1.5f)
            for (int i = 0; i < tris.Count; i++)
            {
                var tri = tris[i];
                if (((world.SurfaceAt(tri.Surface).Mask >> 11) & 1) == 0) continue;
                if (!Clip_15C660(tri, Last, p, out var q0, out var q1)) continue;
                var d0 = Drop_15C5E0(q0, tri);
                var d1 = Drop_15C5E0(q1, tri);
                if (GameMath.Ps2Add(q0.Y, 0.5f) < d0.Y) continue; // 2026-12-15
                Segment(d0, d1, side, width);
            }
        Active = true;
        Last = p;
        Bottom = p;
        Bottom.Y = GameMath.Ps2Sub(Bottom.Y, width); // 2026-12-15
    }

    private void Segment(in Vector4 d0, in Vector4 d1, in Vector4 side, float width)
    {
        var s = new Vector3(GameMath.Ps2Mul(side.X, width), GameMath.Ps2Mul(side.Y, width), GameMath.Ps2Mul(side.Z, width)); // 2026-12-15
        var a = new Vector3(GameMath.Ps2Add(d0.X, 0f), GameMath.Ps2Add(d0.Y, 0f), GameMath.Ps2Add(d0.Z, 0f)); // 2026-12-15
        var b = new Vector3(GameMath.Ps2Add(d1.X, 0f), GameMath.Ps2Add(d1.Y, 0f), GameMath.Ps2Add(d1.Z, 0f)); // 2026-12-15
        var c = new Vector3(GameMath.Ps2Sub(GameMath.Ps2Add(d0.X, 0f), s.X), GameMath.Ps2Sub(GameMath.Ps2Add(d0.Y, -width), s.Y), GameMath.Ps2Sub(GameMath.Ps2Add(d0.Z, 0f), s.Z)); // 2026-12-15
        var d = new Vector3(GameMath.Ps2Sub(GameMath.Ps2Add(d1.X, 0f), s.X), GameMath.Ps2Sub(GameMath.Ps2Add(d1.Y, -width), s.Y), GameMath.Ps2Sub(GameMath.Ps2Add(d1.Z, 0f), s.Z)); // 2026-12-15
        var n = HullQueries.PlaneFrom3_18D0A0(a, c, d);
        var light = new Vector4(1.2f, 0.8f, 0.5f, 1f);
        float inv = GameMath.InvLength_11C030(Eps, light);
        light = new Vector4(GameMath.Ps2Mul(light.X, inv), GameMath.Ps2Mul(light.Y, inv), GameMath.Ps2Mul(light.Z, inv), 1f); // 2026-12-15
        if (n.Y < 0f) n = new Vector4(-n.X, -n.Y, -n.Z, n.W);
        int v = GameMath.Trunc(GameMath.Ps2Sub(GameMath.Ps2Mul(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(n.X, light.X), GameMath.Ps2Mul(n.Y, light.Y)), GameMath.Ps2Mul(n.Z, light.Z)), 48f), 24f)); // 2026-12-15
        uint color = ((uint)(v < 0 ? -v : v) << 24) + Faded;
        Ring.Quads[Index] = new SkidQuad
        {
            A = a, B = b, C = c, D = d,
            ColorA = Color30, ColorB = color, ColorC = Color34, ColorD = Faded,
            Add = 0 < v,
        };
        Color34 = Faded;
        Color30 = color;
        Ring.Used[Index] = true;
        Index++;
        if (Index == SkidMarkRing.Count) Index = 0;
    }

    private static bool Clip_15C660(in CollisionWorld.Triangle tri, Vector4 last, Vector4 p, out Vector4 q0, out Vector4 q1)
    {
        q0 = last;
        q1 = p;
        Span<Vector4> planes = stackalloc Vector4[3];
        for (int i = 0; i < 3; i++)
            if (!GameMath.PlaneThroughEdge_186050(out planes[i], new Vector4(tri.Vertex((i + 1) % 3), 1f), new Vector4(tri.Vertex(i), 1f), Up)) return false; // 2026-12-15
        for (int k = 0; k < 3; k++)
        {
            var pl = planes[k];
            var n = new Vector3(pl.X, pl.Y, pl.Z); // 2026-12-14
            float d0 = GameMath.Ps2Add(GameMath.Ps2Dot(n, new Vector3(q0.X, q0.Y, q0.Z)), pl.W); // 2026-12-14
            float d1 = GameMath.Ps2Add(GameMath.Ps2Dot(n, new Vector3(q1.X, q1.Y, q1.Z)), pl.W); // 2026-12-14
            if (d0 < 0.001f && d1 < 0.001f) continue;
            if (-0.001f < d0 && -0.001f <= d1) return false;
            var e = new Vector3(GameMath.Ps2Sub(p.X, last.X), GameMath.Ps2Sub(p.Y, last.Y), GameMath.Ps2Sub(p.Z, last.Z)); // 2026-12-14
            float lp = GameMath.Ps2Dot(new Vector3(last.X, last.Y, last.Z), n); // 2026-12-14
            float ep = GameMath.Ps2Dot(e, n); // 2026-12-14
            float t = GameMath.Ps2Div(-GameMath.Ps2Add(pl.W, lp), ep); // 2026-12-14
            float u = GameMath.Ps2Sub(1f, t); // 2026-12-14
            var x = new Vector4(GameMath.Ps2Add(GameMath.Ps2Mul(last.X, u), GameMath.Ps2Mul(p.X, t)), // 2026-12-14
                                GameMath.Ps2Add(GameMath.Ps2Mul(last.Y, u), GameMath.Ps2Mul(p.Y, t)),
                                GameMath.Ps2Add(GameMath.Ps2Mul(last.Z, u), GameMath.Ps2Mul(p.Z, t)), 1f);
            if (0f <= d0) q0 = x;
            else q1 = x;
        }
        return true;
    }

    private static Vector4 Drop_15C5E0(Vector4 q, in CollisionWorld.Triangle tri)
    {
        var pl = HullQueries.PlaneFrom3_18D0A0(tri.A, tri.B, tri.C);
        return new Vector4(q.X, GameMath.Ps2Div(-GameMath.Ps2Add(GameMath.Ps2Add(pl.W, GameMath.Ps2Mul(pl.X, q.X)), GameMath.Ps2Mul(pl.Z, q.Z)), pl.Y), q.Z, 1f); // 2026-12-14
    }
}
