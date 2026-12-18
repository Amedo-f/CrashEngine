using System.Numerics;
using CrashEngine.Importer;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Character;

// Amedo 2026-10-05
public sealed partial class CharacterController
{
    private const float ArmEps = 2.4999998e-09f;

    public Func<object?>? Held_11C; // 2026-12-17
    public Action<object>? HeldMoved_11C; // 2026-12-17

    internal bool ArmBone_14C7D8(int reactId, ref Matrix4x4 m)
    {
        if (Link is not { } link) return false;
        var lead = link.Leader_15FE50(); // 2026-12-14
        bool leader = link.Follower_15FE98() is not null;
        int upper = leader ? 0x11 : 0xD, fore = upper + 1, hand = upper + 2;
        bool back = reactId is >= 2 and <= 4;
        if (!back && reactId != upper && reactId != fore && reactId != hand) return false;
        float time;
        if (leader) time = link.Time1A4;
        else if (lead?.Link is { } far) time = far.Time1A4; // 2026-12-14
        else return false;
        bool logic = AnimatedObject.InLogicCompose;
        bool phase2 = link.Phase == 2;
        int hold = link.Hold;
        Matrix4x4 c;
        if (back)
        {
            if (hold != 2) return false;
            var rot = m;
            rot.M41 = rot.M42 = rot.M43 = 0f;
            rot.M44 = 1f;
            float angle = GameMath.Ps2Mul(BackTwist_15FCC0(link), GameMath.Ps2Mul(link.Scale40, 0.25f)); // 2026-12-14
            c = GameMath.Mul_18E5A0(GameMath.RotY_18BBC0(GameMath.FromValue_11BFA0(angle, 0)), rot); // 2026-12-14
            c.M41 = m.M41;
            c.M42 = m.M42;
            c.M43 = m.M43;
            c.M44 = m.M44;
        }
        else if (reactId == upper)
        {
            if (phase2) return false;
            var p = m.Translation;
            if (logic)
            {
                link.Point60 = p;
                if (link.Point50.X == 1e10f) link.Point50 = p;
                if (hold == 0) link.Hold = 1;
                link.ShownValid = true;
                link.ShownHold = hold;
                link.ShownVec20 = link.Vec20;
                link.ShownVec30 = link.Vec30;
                link.ShownF0 = link.VecF0;
                link.ShownF100 = link.Vec100;
                link.ShownPoint50 = link.Point50;
            }
            else if (!link.ShownValid) return false;
            else hold = link.ShownHold;
            if (hold != 2) return false;
            var p50 = logic ? link.Point50 : link.ShownPoint50;
            c = KindAim_14C7D8(logic ? link.Vec20 : link.ShownVec20); // 2026-12-14
            var p70 = GameMath.Ps2Sub(p, p50); // 2026-12-14
            if (logic) link.Vec70 = p70;
            link.ShownVec70 = p70;
            c.Translation = GameMath.Ps2Add(p50, p70); // 2026-12-14
        }
        else if (reactId == fore)
        {
            if (phase2) return false;
            if (!logic)
            {
                if (!link.ShownValid) return false;
                hold = link.ShownHold;
            }
            if (hold != 2) return false;
            c = KindAim_14C7D8(logic ? link.Vec30 : link.ShownVec30); // 2026-12-14
            c.Translation = GameMath.Ps2Add(logic ? link.VecF0 : link.ShownF0, logic ? link.Vec70 : link.ShownVec70); // 2026-12-14
        }
        else
        {
            if (!logic)
            {
                if (phase2 || !link.ShownValid || link.ShownHold != 2) return false;
                c = KindAim_14C7D8(link.ShownVec30); // 2026-12-14
                c.Translation = GameMath.Ps2Add(GameMath.Ps2Add(link.ShownF0, HandReach(link.ShownF0, link.ShownF100, leader)), link.ShownVec70); // 2026-12-14
            }
            else
            {
                var reach = HandReach(link.VecF0, link.Vec100, leader); // 2026-12-14
                c = m;
                if (hold == 2)
                {
                    var aim = KindAim_14C7D8(link.Vec30); // 2026-12-14
                    aim.Translation = GameMath.Ps2Add(GameMath.Ps2Add(link.VecF0, reach), link.Vec70); // 2026-12-14
                    var grip = InstanceInt_2619D8?.Invoke(0) == 0 ? new Vector4(0.2f, 0.11f, -0.05f, 1f) : new Vector4(-0.1f, -0.05f, -0.05f, 1f); // 2026-12-14
                    if (!phase2) c = aim;
                    var held = GameMath.Transform_18E4F0(c, grip); // 2026-12-14
                    held = GameMath.Transform_18E4F0(PlaceMatrix(), held); // 2026-12-14
                    link.Vec80 = new Vector3(held.X, held.Y, held.Z); // 2026-12-14
                }
                if (leader)
                {
                    link.Point50 = link.Point60;
                    Setup_14D208(link);
                }
            }
        }
        if (hold != 2) return false;
        if (phase2 && !back && !(0.75f <= time)) return false;
        float blend = link.Blend214;
        Matrix4x4 r = c;
        if (blend < 1f)
        {
            r = m;
            r.M11 = Blend(m.M11, c.M11, blend); r.M12 = Blend(m.M12, c.M12, blend); r.M13 = Blend(m.M13, c.M13, blend); // 2026-12-14
            r.M21 = Blend(m.M21, c.M21, blend); r.M22 = Blend(m.M22, c.M22, blend); r.M23 = Blend(m.M23, c.M23, blend); // 2026-12-14
            r.M31 = Blend(m.M31, c.M31, blend); r.M32 = Blend(m.M32, c.M32, blend); r.M33 = Blend(m.M33, c.M33, blend); // 2026-12-14
            r.M41 = Blend(m.M41, c.M41, blend); r.M42 = Blend(m.M42, c.M42, blend); r.M43 = Blend(m.M43, c.M43, blend); // 2026-12-14
        }
        r.M14 = r.M24 = r.M34 = 0f;
        r.M44 = 1f;
        m = r;
        return true;
    }

    // 2026-12-14
    private static float Blend(float from, float to, float t) => GameMath.Ps2Add(from, GameMath.Ps2Mul(GameMath.Ps2Sub(to, from), t));

    // 2026-12-14
    private static Vector3 HandReach(Vector3 f0, Vector3 f100, bool leader)
    {
        var d = GameMath.Ps2Sub(f100, f0);
        d = GameMath.Ps2Mul(d, GameMath.InverseLength(d));
        return GameMath.Ps2Mul(d, leader ? 0.3f : 0.256f);
    }

    // 2026-12-14
    private static float BackTwist_15FCC0(CharacterLink link)
    {
        var second = link.Follower_15FE98();
        var lead = link.Leader_15FE50();
        float time = second is not null ? link.Time1A4 : lead?.Link?.Time1A4 ?? 0f;
        if (link.Phase != 2) return 1f;
        if (time < 0.25f) return GameMath.Ps2Sub(1f, GameMath.Ps2Mul(time, 4f));
        if (time < 0.75f) return 0f;
        return GameMath.Ps2Sub(GameMath.Ps2Mul(time, 4f), 3f);
    }

    // 2026-12-14
    private Matrix4x4 KindAim_14C7D8(Vector3 dir)
    {
        bool first = InstanceInt_2619D8?.Invoke(0) == 0;
        var m = Aim_14C5C8(dir);
        if (first)
        {
            m.M21 = -m.M21; m.M22 = -m.M22; m.M23 = -m.M23;
        }
        else
        {
            m.M11 = -m.M11; m.M12 = -m.M12; m.M13 = -m.M13;
        }
        m.M31 = -m.M31; m.M32 = -m.M32; m.M33 = -m.M33;
        return m;
    }

    // 2026-12-14
    private static Matrix4x4 Aim_14C5C8(Vector3 dir)
    {
        var a = GameMath.Ps2Mul(dir, GameMath.InverseLength(dir));
        var c = GameMath.Ps2Cross(a, Vector3.UnitX);
        c = GameMath.Ps2Mul(c, GameMath.InverseLength(c));
        var b = GameMath.Ps2Cross(c, a);
        b = GameMath.Ps2Mul(b, GameMath.InverseLength(b));
        return new Matrix4x4(a.X, a.Y, a.Z, 0f, b.X, b.Y, b.Z, 0f, c.X, c.Y, c.Z, 0f, 0f, 0f, 0f, 1f);
    }

    private void Setup_14D208(CharacterLink link)
    {
        if (link.Follower_15FE98() is not { } follower || follower.Link is not { } far) return;
        if (link.Hold == 0 || far.Hold == 0) return;
        var wl = PlaceMatrix(); // 2026-12-16
        var wf = follower.PlaceMatrix(); // 2026-12-16
        var il = GameMath.RigidInverse_18E808(wl); // 2026-12-16
        var iff = GameMath.RigidInverse_18E808(wf); // 2026-12-16
        var pl = GameMath.Transform_18E4F0(wl, new Vector4(link.Point50, 1f)); // 2026-12-16
        var pf = GameMath.Transform_18E4F0(wf, new Vector4(far.Point50, 1f)); // 2026-12-16
        var d = GameMath.Rotate3_18E4B8(il, new Vector4(GameMath.Ps2Sub(GameMath.Xyz(pf), GameMath.Xyz(pl)), 1f)); // 2026-12-16
        var t = GameMath.Xyz(d); // 2026-12-16
        link.Ik110 ??= LinkIk.Create_14D680();
        var pts = link.Points90;
        link.Ik110.Solve(Vector3.Zero, t, pts);
        link.Length0E0 = GameMath.Ps2Sqrt(GameMath.Ps2Dot(t, t)); // 2026-12-16
        link.Hold = 2;
        far.Hold = 2;
        var err = GameMath.Ps2Sub(t, pts[4]); // 2026-12-16
        link.Vec20 = pts[0];
        link.Vec30 = GameMath.Ps2Sub(pts[1], pts[0]); // 2026-12-16
        pts[2] = GameMath.Ps2Add(pts[2], err); // 2026-12-16
        pts[3] = GameMath.Ps2Add(pts[3], err); // 2026-12-16
        far.Vec20 = GameMath.Ps2Sub(pts[3], t); // 2026-12-16
        far.Vec30 = GameMath.Ps2Sub(pts[2], pts[3]); // 2026-12-16
        for (int i = 0; i < pts.Length; i++) pts[i] = GameMath.Ps2Add(pts[i], link.Point50); // 2026-12-16
        link.VecF0 = pts[0];
        link.Vec100 = pts[1];
        far.VecF0 = GameMath.Xyz(GameMath.Transform_18E4F0(iff, GameMath.Transform_18E4F0(wl, new Vector4(pts[3], 1f)))); // 2026-12-16
        far.Vec100 = GameMath.Xyz(GameMath.Transform_18E4F0(iff, GameMath.Transform_18E4F0(wl, new Vector4(pts[2], 1f)))); // 2026-12-16
        link.Partner1B0 = wf;
    }

    private bool HandPoints_13FC50(out Vector3 h1, out Vector3 h2)
    {
        h1 = h2 = default;
        if ((MotionFlagsHigh & LeaderBit) != 0)
        {
            if (Link is not { Hold: 2 } link || link.Follower_15FE98()?.Link is not { } far) return false;
            h1 = link.Vec80;
            h2 = far.Vec80;
            return true;
        }
        return (MotionFlagsHigh & FollowerBit) != 0 && Link?.Leader_15FE50() is { } lead && lead.HandPoints_13FC50(out h1, out h2);
    }

    private void PlaceHeld_12EA78(CharacterLink link)
    {
        if (Held_11C?.Invoke() is not { } held || PlaceOfOwner?.Invoke(held) is not { } place) return; // 2026-12-17
        if (!HandPoints_13FC50(out var h1, out var h2)) return;
        // Amedo 2026-11-21
        static float L2(Vector3 v) => GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(v.X, v.X), GameMath.Ps2Mul(v.Y, v.Y)), GameMath.Ps2Mul(v.Z, v.Z));
        static Vector3 Scale(Vector3 v, float k) => new(GameMath.Ps2Mul(v.X, k), GameMath.Ps2Mul(v.Y, k), GameMath.Ps2Mul(v.Z, k));
        if (!(GameMath.Ps2Sqrt(L2(h1)) < 1000f) || !(GameMath.Ps2Sqrt(L2(h2)) < 1000f)) return;
        if (link.Leader_15FE50() is not { } lead || lead.MotionState is 6 or 10) return;
        place.RotateAndTranslate_18AFA8(); // 2026-12-17
        var m = place.Matrix;
        var d = new Vector3(GameMath.Ps2Sub(h2.X, h1.X), GameMath.Ps2Sub(h2.Y, h1.Y), GameMath.Ps2Sub(h2.Z, h1.Z));
        d = Scale(d, GameMath.InvLength_11C030(ArmEps, new Vector4(d, 0f)));
        var up = new Vector3(m.M21, m.M22, m.M23);
        var axis = GameMath.Ps2Cross(up, d);
        up = Scale(up, GameMath.InvLength_11C030(ArmEps, new Vector4(up, 0f)));
        if (5e-5f < L2(axis))
        {
            axis = Scale(axis, GameMath.InvLength_11C030(ArmEps, new Vector4(axis, 0f)));
            int angle = GameMath.Acos_18B738(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(up.X, d.X), GameMath.Ps2Mul(up.Y, d.Y)), GameMath.Ps2Mul(up.Z, d.Z)));
            m = GameMath.Mul_18E5A0(m, GameMath.AxisAngle_18CEA8(axis, angle, false));
        }
        var r0 = new Vector3(m.M11, m.M12, m.M13);
        r0 = Scale(r0, GameMath.InvLength_11C030(ArmEps, new Vector4(r0, 0f)));
        var r1 = new Vector3(m.M21, m.M22, m.M23);
        r1 = Scale(r1, GameMath.InvLength_11C030(ArmEps, new Vector4(r1, 0f)));
        var r2 = GameMath.Ps2Cross(r0, r1);
        r0 = GameMath.Ps2Cross(r1, r2);
        var mid = new Vector3(GameMath.Ps2Mul(GameMath.Ps2Add(h1.X, h2.X), 0.5f), GameMath.Ps2Mul(GameMath.Ps2Add(h1.Y, h2.Y), 0.5f), GameMath.Ps2Mul(GameMath.Ps2Add(h1.Z, h2.Z), 0.5f));
        if (place.MoveTo(new Vector4(mid, 1f))) HeldMoved_11C?.Invoke(held); // 2026-12-17
        if (place.SetPlaceMatrix_18AF40(new Matrix4x4(r0.X, r0.Y, r0.Z, 0f, r1.X, r1.Y, r1.Z, 0f, r2.X, r2.Y, r2.Z, 0f, mid.X, mid.Y, mid.Z, 1f)) != 0) HeldMoved_11C?.Invoke(held); // 2026-12-17
        ClearInstanceFlags?.Invoke(held, 0x10); // 2026-12-17
    }
}
