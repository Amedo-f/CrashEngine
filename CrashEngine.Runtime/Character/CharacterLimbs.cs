using System.Numerics;
using System.Runtime.CompilerServices;
using CrashEngine.Importer;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;
using PS2AnyOGI = Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyOGI;

namespace CrashEngine.Runtime.Character;

// Amedo 2026-09-27
public sealed class CharacterLimbs
{
    public readonly record struct Part(int Exit, Vector3 Offset, float Strength);

    public static readonly Part[] Crash =
    [
        new(7, new Vector3(0f, 0f, 0.2f), 1f),
        new(6, new Vector3(0f, 0f, 0.2f), 1f),
        new(0, Vector3.Zero, 4f),
        new(1, new Vector3(0f, 0f, 0.13f), 1.6f),
        new(4, Vector3.Zero, 3f),
        new(3, Vector3.Zero, 3f),
    ];

    // Amedo
    public static readonly Part[] Cortex =
    [
        new(4, Vector3.Zero, 4f),
        new(3, Vector3.Zero, 4f),
        new(1, Vector3.Zero, 4f),
    ];

    // Amedo
    public static readonly Part[] Kind3 =
    [
        new(4, Vector3.Zero, 0.7f),
        new(3, Vector3.Zero, 0.7f),
        new(2, Vector3.Zero, 1f),
        new(1, new Vector3(0f, 0.35f, 0f), 1f),
    ];

    // Amedo
    public static readonly Part[] Mecha =
    [
        new(7, new Vector3(0f, 0f, 3f), 2f),
        new(6, new Vector3(0f, 0f, -3f), 2f),
        new(13, Vector3.Zero, 2f),
        new(14, new Vector3(0f, 0f, -2f), 4f),
        new(16, new Vector3(0f, 0f, -2f), 4f),
        new(9, new Vector3(0f, -1f, 3.2f), 4f),
        new(10, new Vector3(0f, -1f, 3.2f), 4f),
    ];

    // Amedo
    public static Part[]? ForKind_13C758(int kind) => kind switch
    {
        0 => Crash,
        1 => Cortex,
        2 or 4 => [],
        3 => Kind3,
        5 => Mecha,
        _ => null,
    };

    private static readonly ConditionalWeakTable<PS2AnyOGI, Dictionary<int, Matrix4x4>> BindCache = new();

    public Part[] Parts { get; set; } = Crash;
    public AnimatedObject? Anim { get; set; }
    public Vector3 Accumulated;
    public Vector3 Smoothed;
    public Vector3[] LastPosition { get; private set; } = new Vector3[Crash.Length];
    public Vector3[] LastPush { get; private set; } = new Vector3[Crash.Length];

    // Amedo
    private static bool LimbCast(TriangleCache cache, Vector3 from, Vector3 to, out Vector3 hit, out Vector3 normal)
    {
        normal = default;
        if (!CollisionWorld.TriangleListRayCast_2928E8(cache, from, to, out _, out hit, out var tri)) return false;
        var plane = CollisionWorld.TriangleNormal_13E588(tri); // 2026-12-07
        normal = new Vector3(plane.X, plane.Y, plane.Z); // 2026-12-07
        return true;
    }

    public Vector3 Push(ConvexHull stand, Matrix4x4 game, Vector3 center, Vector3 disp, float dt, CharacterController? owner = null) // Amedo 2026-12-08
    {
        if (LastPosition.Length != Parts.Length)
        {
            LastPosition = new Vector3[Parts.Length];
            LastPush = new Vector3[Parts.Length];
        }
        if (owner is not null) owner.LimbTouched = null; // Amedo 2026-09-30
        for (int k = 0; k < Parts.Length && owner?.Controlled_13FD18() != true; k++) // Amedo
        {
            var part = Parts[k];
            var pos = PartPosition(part, game) ?? center;
            var d = GameMath.Ps2Sub(pos, center); // 2026-12-16
            var push = Vector3.Zero;
            if (0f < d.Y && !stand.IsPointInsideHull_2004F0(new Vector4(d, 1f))) // 2026-12-07
            {
                var from = new Vector3(center.X, pos.Y, center.Z);
                if (owner?.Triangles2B0 is { } cache && LimbCast(cache, from, pos, out var hit, out var n)) // Amedo
                {
                    if (GameMath.Ps2Dot(GameMath.Ps2Sub(pos, from), n) < 0f) n = -n; // 2026-12-16
                    if (-0.707f < n.Y && n.Y < 0.707f) // Amedo 2026-09-27
                    {
                        var gap = GameMath.Ps2Sub(hit, pos); // 2026-12-16
                        push = GameMath.Ps2Mul(n, -GameMath.Ps2Sqrt(GameMath.Ps2Dot(gap, gap))); // 2026-12-16
                    }
                }
                if (owner is not null && DynamicCast(owner, from, pos, out var body, out var bodyHit, out var bn)) // 2026-12-07
                {
                    if (-0.707f < bn.Y && bn.Y < 0.707f)
                    {
                        var gap = GameMath.Ps2Sub(bodyHit, pos); // 2026-12-16
                        push = GameMath.Ps2Add(push, GameMath.Ps2Mul(bn, GameMath.Ps2Sqrt(GameMath.Ps2Dot(gap, gap)))); // 2026-12-16
                        owner.TouchSide_13FDE0(body); // 2026-12-10
                        owner.LimbTouched = body; // Amedo 2026-09-30
                        owner.LimbTouchPush = Smooth_13CA60();
                    }
                }
            }
            LastPosition[k] = pos;
            LastPush[k] = push;
            Accumulated = GameMath.Ps2Add(Accumulated, GameMath.Ps2Mul(push, part.Strength)); // 2026-12-16
            if (k == 3 && owner is { Bones.Kind: not 4 } nose)
            {
                float length = GameMath.Ps2Sqrt(GameMath.Ps2Dot(push, push)); // 2026-12-16
                if (0.01f < length) nose.Bones.Squash_15F350(GameMath.Ps2Sub(1f, GameMath.Ps2Mul(length, 5f))); // 2026-12-16
            }
        }
        Smooth_13CA60(); // Amedo 2026-09-30
        var v = new Vector3(Smoothed.X, 0f, Smoothed.Z);
        if (!(5e-5f < GameMath.Ps2Add(GameMath.Ps2Mul(v.X, v.X), GameMath.Ps2Mul(v.Z, v.Z)))) return disp; // 2026-12-16
        float k5 = GameMath.Ps2Mul(dt, 5f); // 2026-12-16
        var step = new Vector3(GameMath.Ps2Mul(v.X, k5), 0f, GameMath.Ps2Mul(v.Z, k5)); // 2026-12-16
        var mv = disp;
        var dir = GameMath.Ps2Mul(step, GameMath.InverseLength(step)); // 2026-12-16
        float into = GameMath.Ps2Dot(dir, mv); // 2026-12-16
        if (into < 0f) mv = GameMath.Ps2Sub(mv, GameMath.Ps2Mul(dir, into)); // 2026-12-16
        return GameMath.Ps2Add(mv, step); // 2026-12-16
    }

    // Amedo 2026-09-30
    private Vector3 Smooth_13CA60()
    {
        Smoothed = GameMath.Ps2Add(GameMath.Ps2Mul(Smoothed, 0.5f), GameMath.Ps2Mul(Accumulated, 0.5f)); // 2026-12-14
        float length = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(Smoothed.X, Smoothed.X), GameMath.Ps2Mul(Smoothed.Y, Smoothed.Y)), GameMath.Ps2Mul(Smoothed.Z, Smoothed.Z))); // 2026-12-14
        if (length < 0.1f) Smoothed = Vector3.Zero; // 2026-12-14
        return Smoothed;
    }

    public Vector3? ExitPosition(int exit, float forward, Matrix4x4 game) => // Amedo 2026-09-27
        PartPosition(new Part(exit, new Vector3(0f, 0f, forward), 1f), game);

    // Amedo 2026-12-07
    private static bool DynamicCast(CharacterController owner, Vector3 from, Vector3 to, out object hitOwner, out Vector3 hit, out Vector3 normal)
    {
        hitOwner = null!;
        hit = default;
        normal = default;
        if (owner.StartQuery?.Invoke(0x14, 1, 0x10, false) is not { } query) return false;
        var cast = new CollisionWorld.CastOut { WantPoint = true, WantTriangle = true };
        if (!CollisionWorld.SegmentHitsInstances_281F18(owner.ChunkCells?.Invoke(), new Vector4(from, 1f), new Vector4(to, 1f), query, 0x5A010, ref cast)) return false;
        if (query.Instance_20 is not { } cell || cell.Owner is not { } found) return false;
        if (ReferenceEquals(found, owner.Pushed) || owner.Self is { } self && owner.LinkedTo?.Invoke(found, self) == true) return false;
        if (!owner.SolidForClass(found)) return false;
        hitOwner = found;
        hit = new Vector3(cast.Point.X, cast.Point.Y, cast.Point.Z);
        var plane = CollisionWorld.TriangleNormal_13E588(cast.Triangle);
        normal = new Vector3(plane.X, plane.Y, plane.Z);
        return true;
    }

    private Vector3? PartPosition(Part part, Matrix4x4 game)
    {
        if (ExitWorld(part.Exit, game) is not { } w) return null; // Amedo 2026-09-28
        var turned = GameMath.Rotate3_18E4B8(w, new Vector4(part.Offset, 1f)); // 2026-12-16
        return GameMath.Ps2Add(w.Translation, new Vector3(turned.X, turned.Y, turned.Z)); // 2026-12-16
    }

    // Amedo
    public Func<int, Matrix4x4?>? ExitPoint_293B70 { get; set; }

    // Amedo 2026-09-28
    private Matrix4x4? ExitWorld(int index, Matrix4x4 game)
    {
        if (ExitPoint_293B70 is { } kept) return kept(index); // Amedo
        if (Anim is not { } anim || (anim.ModelGroup ?? anim.CurrentGroup ?? anim.DefaultGroup) is not { Ogi: { } ogi }) return null; // Amedo 2026-11-28
        if (index < 0 || ogi.ExitPoints.Count <= index) return null;
        var exit = ogi.ExitPoints[index];
        var joints = anim.JointWorlds ?? BindCache.GetValue(ogi, MeshDecoder.ComputeJointWorlds);
        if (!joints.TryGetValue((int)exit.ParentJointIndex, out var joint)) return null;
        var m = exit.Matrix;
        var local = new Matrix4x4(m.Column1.X, m.Column1.Y, m.Column1.Z, m.Column1.W,
                                  m.Column2.X, m.Column2.Y, m.Column2.Z, m.Column2.W,
                                  m.Column3.X, m.Column3.Y, m.Column3.Z, m.Column3.W,
                                  m.Column4.X, m.Column4.Y, m.Column4.Z, m.Column4.W);
        return local * joint * game;
    }

    // Amedo 2026-09-28
    public Matrix4x4? ExitMatrix(int index, Matrix4x4 game)
    {
        if (ExitPoint_293B70 is { } kept) return kept(index); // Amedo
        if (ExitWorld(index, game) is not { } w) return null;
        var x = new Vector3(w.M11, w.M12, w.M13);
        var y = new Vector3(w.M21, w.M22, w.M23);
        var z = new Vector3(w.M31, w.M32, w.M33);
        x *= GameMath.InverseLength(x);
        y *= GameMath.InverseLength(y);
        z *= GameMath.InverseLength(z);
        return new Matrix4x4(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, w.M41, w.M42, w.M43, 1f);
    }
}
