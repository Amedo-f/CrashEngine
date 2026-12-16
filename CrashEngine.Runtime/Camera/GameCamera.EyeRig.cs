using System.Numerics;
using CrashEngine.Core;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Camera;

// Amedo 2026-09-28
public sealed partial class GameCamera
{
    private static int Wrap(int a) => GameMath.Wrap16(a);

    public void EyeUpdate_2737F0(uint y, uint time, uint x)
    {
        if (M.B(y + 0x3CC) != 0) { M.Copy16(y + 0x3E0, y + 0x20); return; }
        M.F(y + 0x388, Ps2Mul(CvtSW(M.I(time + 8)), M.F(SecondsPerTick))); // 2026-12-16
        if ((M.Q(y + 0x40) & 0x5000) != 0)
        {
            var tgt0 = M.U(y + 0x50) == 0 ? new Vector4(0f, 0f, 0f, 1f) : M.V(M.U(y + 0x50) + 0x20);
            EyeFinish_2714A8(y, tgt0, default, false);
            EyeIdle_2769F8(y);
            M.Copy16(y + 0x3E0, y + 0x20);
            return;
        }
        EyeTargetOffset_274F58(y);
        uint dist = y + 0x144;
        M.U(y + 0x54, (M.U(y + 0x54) & 0xFFFFFFEF) | 8);
        M.U(y + 0xA4, (M.U(y + 0xA4) & 0xFFFFFFEF) | 8);
        M.U(y + 0xF4, (M.U(y + 0xF4) & 0xFFFFFFEF) | 8);
        M.U(y + 0x50, x);
        M.B(y + 0x1D4, 0);
        M.I(y + 0x6C, 0);
        M.I(y + 0xBC, 0);
        M.I(y + 0x10C, 0);
        M.F(y + 0x15C, 0f);
        M.U(dist, (M.U(dist) & 0xFFFFFFEF) | 8);
        if ((M.Q(y + 0x48) & 0xC0) == 0xC0) M.Q(y + 0x48, M.Q(y + 0x48) & ~0x40UL);
        ulong f48 = M.Q(y + 0x48);
        if ((f48 & 0x201) != 0 && (f48 & 2) == 0)
        {
            M.U(y + 0x1C0, M.U(time + 4));
            M.Copy16(y + 0x1B0, y + 0x20);
            M.Q(y + 0x48, (f48 & ~0x400UL) | 2);
        }
        var target = M.U(y + 0x50) == 0 ? new Vector4(0f, 0f, 0f, 1f) : M.V(M.U(y + 0x50) + 0x20);
        ulong f40 = M.Q(y + 0x40);
        var adjusted = new Vector4(0f, 0f, 0f, 1f);
        bool blocked = false;
        if ((f40 & 0x2000000000UL) != 0)
        {
            var above = M.V(M.U(y + 0x50) + 0x40);
            above.Y = Ps2Add(above.Y, 1f); // 2026-12-16
            if (Obstructed_276780(y, M.V(y + 0x20), above) && Obstruction_2760B8(y, M.V(y + 0x20), M.V(M.U(y + 0x50) + 0x20), out adjusted, true))
            {
                blocked = true;
                EyeClearBlock_27BF60(y);
                M.B(y + 0x30, 0);
                M.Q(y + 0x48, (M.Q(y + 0x48) & ~0x80UL) | 0x40);
            }
        }
        var eye = new Vector4(0f, 0f, 0f, 1f);
        if ((M.Q(y + 0x40) & 0x400000000000UL) == 0 || (f40 & 0x800000000080UL) == 0 || (M.Q(y + 0x48) & 0x40) != 0)
        {
            EyeChannels_2727B8(y, time);
        }
        else
        {
            uint avoid = EyeAvoid_2723F0(y, target, out int nudgePitch, out int nudgeYaw, out float nudgeDist);
            if (avoid != 0)
            {
                float dt = Ps2Mul(CvtSW(M.I(time + 8)), M.F(SecondsPerTick)); // 2026-12-16
                ChannelManual_270818(dt, y + 0x54, nudgePitch, true);
                ChannelManual_270818(dt, y + 0xF4, nudgeYaw, false);
                if ((M.U(dist) & 8) != 0)
                {
                    M.F(y + 0x15C, Ps2Mul(nudgeDist, dt)); // 2026-12-16
                    bool alt = (M.U(dist) & 0x80) != 0;
                    ClampFloat(dist, M.F(y + (alt ? 0x180u : 0x178u)), M.F(y + (alt ? 0x184u : 0x17Cu)));
                    M.U(dist, M.U(dist) | 0x10);
                }
            }
            M.U(y + 0x54, (M.U(y + 0x54) & 0xFFFFFFF7) | ((avoid & 3) == 0 ? 8u : 0u));
            M.U(y + 0xF4, (M.U(y + 0xF4) & 0xFFFFFFF7) | ((avoid & 0xC) == 0 ? 8u : 0u));
            M.U(dist, (M.U(dist) & 0xFFFFFFF7) | ((avoid & 0x70) == 0 ? 8u : 0u));
            if (EyeChannels_2727B8(y, time))
            {
                EyeAvoidApply_272540(y, time, target);
                eye = EyeFromAngles_2712D0(y, target, 0, false); // 2026-12-16
                bool a = CollideObjects_275728(y, eye, M.V(y + 0x20), out var pushed);
                bool b = CollideScenery_275B00(y, pushed, target, out var pushed2);
                blocked = blocked || a || b;
                adjusted = pushed2;
                EyeBlockTimer_27BE70(y, adjusted, target, time); // 2026-12-16
            }
        }
        FinishChannel(y + 0x54, y + 0x74, y + 0x5C, time);
        M.I(y + 0x58, 0);
        if ((M.U(y + 0xA4) & 0x10) == 0 && M.I(y + 0xC4) != 0) M.I(y + 0xAC, 0);
        else { M.U(y + 0xC4, M.U(time + 4)); M.I(y + 0xAC, 0); }
        M.I(y + 0xA8, 0);
        FinishChannel(y + 0xF4, y + 0x114, y + 0xFC, time);
        M.I(y + 0xF8, 0);
        FinishChannel(dist, y + 0x164, y + 0x148, time);
        M.I(y + 0x14C, 0);
        if (!blocked)
        {
            eye = EyeFromAngles_2712D0(y, target, 0, true); // 2026-12-16
            EyeFinish_2714A8(y, target, eye, false);
        }
        else
        {
            uint xs = M.U(y + 0x50);
            var v = new Vector4(Ps2Sub(M.F(xs + 0x20), adjusted.X), Ps2Sub(M.F(xs + 0x24), adjusted.Y), Ps2Sub(M.F(xs + 0x28), adjusted.Z), 1f); // 2026-12-16
            int yaw = GameMath.Yaw_18C830(v);
            var flat = GameMath.Rotate3_18E4B8(GameMath.RotY_18BBC0(-yaw), v);
            int pitch = Wrap(GameMath.Pitch_18C898(flat));
            yaw = Wrap(yaw);
            M.I(y + 0x68, pitch);
            M.I(y + 0x108, yaw);
            M.I(y + 0x6C, GameMath.FromValue_11BFA0(0f, 0));
            M.I(y + 0x10C, GameMath.FromValue_11BFA0(0f, 0));
            M.F(y + 0x15C, 0f);
            EyeFinish_2714A8(y, target, adjusted, true);
        }
        M.Q(y + 0x48, M.Q(y + 0x48) | 0x80);
        M.U(y + 4, M.U(y + 0xB8));
        M.Q(y + 0x40, M.Q(y + 0x40) & ~0x8000UL);
        EyeIdle_2769F8(y);
        M.Copy16(y + 0x3E0, y + 0x20);
    }

    private void FinishChannel(uint c, uint stamp, uint input, uint time)
    {
        if ((M.U(c) & 0x10) == 0)
        {
            if (M.I(stamp) == 0) M.U(stamp, M.U(time + 4));
            M.I(input, 0);
        }
        else
        {
            M.U(stamp, M.U(time + 4));
            M.I(input, 0);
        }
    }

    public Vector4 EyeFromAngles_2712D0(uint y, Vector4 target, uint output, bool commit) // 2026-12-16
    {
        int fov = M.I(y + 0xB8), dfov = M.I(y + 0xBC);
        int yawSum = M.I(y + 0x108) + M.I(y + 0x10C);
        if ((M.Q(y + 0x40) & 0x200000) != 0) yawSum += M.I(y + 0x3D0);
        int pitch = Wrap(M.I(y + 0x68) + M.I(y + 0x6C));
        int yaw = Wrap(yawSum);
        float dist = Ps2Add(M.F(y + 0x158), Ps2Add(M.F(y + 0x15C), M.F(y + 0x3B8))); // 2026-12-16
        var m = GameMath.RotXYZ_183220(pitch, yaw, GameMath.FromValue_11BFA0(0f, 0));
        m.M41 = target.X; m.M42 = target.Y; m.M43 = target.Z; m.M44 = target.W;
        var eye = GameMath.Transform_18E4F0(m, new Vector4(0f, 0f, -dist, 1f));
        if (output != 0) M.V(output, eye); // 2026-12-16
        if ((M.Q(y + 0x40) & 0x2000) != 0)
        {
            eye.Y = M.F(y + 0x24); // 2026-12-16
            if (output != 0) M.F(output + 4, eye.Y); // 2026-12-16
        }
        if (commit)
        {
            M.I(y + 0x68, pitch);
            M.I(y + 0xB8, Wrap(fov + dfov));
            M.I(y + 0x108, yaw);
            M.F(y + 0x158, Ps2Sub(dist, M.F(y + 0x3B8))); // 2026-12-16
        }
        return eye;
    }

    public void EyeFinish_2714A8(uint y, Vector4 target, Vector4 goal, bool keepGoal)
    {
        ulong f40 = M.Q(y + 0x40);
        float t = Ps2Mul((f40 & 0x20000) == 0 ? M.F(y + 0x390) : M.F(y + 0x38C), M.F(y + 0x388)); // 2026-12-16
        if (1f < t || (M.Q(y + 0x48) & 0x40) != 0) t = 1f;
        f40 = M.Q(y + 0x40);
        if ((f40 & 0x4000) != 0)
        {
            M.V(y + 0x10, ToV(GameMath.MatrixToQuat_186900(GameMath.LookAt_185668(M.V(y + 0x20), target, new Vector4(0f, 1f, 0f, 1f)))));
            return;
        }
        if ((f40 & 0x2000) != 0)
        {
            M.V(y + 0x10, ToV(GameMath.MatrixToQuat_186900(GameMath.LookAt_185668(M.V(y + 0x20), target, new Vector4(0f, 1f, 0f, 1f)))));
            LerpEye(y, goal, t);
            return;
        }
        int fovPrev = M.I(y + 0xE8), yawPrev = M.I(y + 0x138), pitchPrev = M.I(y + 0x98);
        int dPitch = Trunc(Ps2Mul(Wrap(M.I(y + 0x68) - pitchPrev), t)); // 2026-12-16
        int dYaw = Trunc(Ps2Mul(Wrap(M.I(y + 0x108) - yawPrev), t)); // 2026-12-16
        int dFov = Trunc(Ps2Mul(Wrap(M.I(y + 0xB8) - fovPrev), t)); // 2026-12-16
        int pitchNew = Wrap(pitchPrev + dPitch);
        int fovNew = Wrap(fovPrev + dFov);
        int yawNew = Wrap(yawPrev + dYaw);
        float dist = Ps2Add(M.F(y + 0x188), Ps2Mul(Ps2Sub(M.F(y + 0x158), M.F(y + 0x188)), t)); // 2026-12-16
        int pitchOut, yawOut;
        if (M.B(y + 0x31) == 0 || keepGoal)
        {
            LerpEye(y, goal, t);
            var e2 = M.V(y + 0x20); // 2026-12-16
            var v = new Vector4(Ps2Sub(target.X, e2.X), Ps2Sub(target.Y, e2.Y), Ps2Sub(target.Z, e2.Z), target.W); // 2026-12-16
            dist = Ps2Sqrt(Ps2Add(Ps2Add(Ps2Mul(v.X, v.X), Ps2Mul(v.Y, v.Y)), Ps2Mul(v.Z, v.Z))); // 2026-12-16
            int yaw = GameMath.Yaw_18C830(v);
            var flat = GameMath.Rotate3_18E4B8(GameMath.RotY_18BBC0(-yaw), v);
            pitchOut = GameMath.Pitch_18C898(flat);
            yawOut = yaw;
        }
        else
        {
            float keepY = M.F(y + 0x24);
            var m = GameMath.RotXYZ_183220(pitchNew, yawNew, GameMath.FromValue_11BFA0(0f, 0));
            m.M41 = target.X; m.M42 = target.Y; m.M43 = target.Z; m.M44 = target.W;
            var eye = GameMath.Transform_18E4F0(m, new Vector4(0f, 0f, -dist, 1f));
            M.V(y + 0x20, eye);
            if ((M.Q(y + 0x40) & 0x2000) != 0) M.F(y + 0x24, keepY);
            pitchOut = pitchNew;
            yawOut = yawNew;
        }
        ShakeUpdate_26FB40(0x3BD7B0);
        var shake = M.V(0x3BD7B0);
        var from = new Vector4(0f, 0f, dist, 1f);
        var to = new Vector4(Ps2Add(shake.X, 0f), Ps2Add(shake.Y, 0f), Ps2Add(shake.Z, dist), shake.W); // 2026-12-16
        var qShake = Quaternion.Identity;
        if (!GameMath.Parallel_18DE78(0.001f, to, from, out _))
            qShake = GameMath.Arc_1875E8(from, to);
        var q = GameMath.Mul_18D558(GameMath.Euler_186780(pitchOut, yawOut, M.I(y + 0x3C8)), qShake);
        var rot = GameMath.Slerp_187100(M.F(y + 0x394), ToQ(M.V(y + 0x10)), q);
        M.V(y + 0x10, ToV(rot));
        EyeLookLag_275120(y, y + 0x10);
        M.I(y + 0x138, yawOut);
        M.I(y + 0xE8, fovNew);
        M.I(y + 0x98, pitchOut);
        M.F(y + 0x188, dist);
    }

    private void LerpEye(uint y, Vector4 goal, float t)
    {
        var e = M.V(y + 0x20);
        M.F(y + 0x20, Ps2Add(e.X, Ps2Mul(Ps2Sub(goal.X, e.X), t))); // 2026-12-16
        M.F(y + 0x24, Ps2Add(e.Y, Ps2Mul(Ps2Sub(goal.Y, e.Y), t))); // 2026-12-16
        M.F(y + 0x28, Ps2Add(e.Z, Ps2Mul(Ps2Sub(goal.Z, e.Z), t))); // 2026-12-16
    }

    public static Vector4 ToV(Quaternion q) => new(q.X, q.Y, q.Z, q.W);
    public static Quaternion ToQ(Vector4 v) => new(v.X, v.Y, v.Z, v.W);

    public void EyeTargetOffset_274F58(uint y)
    {
        float cos = 0f, sin = 0f;
        if ((M.Q(y + 0x40) & 0x98000) == 0)
        {
            uint x = M.U(y + 0x50);
            var mTarget = GameMath.QuatToMatrix_18E620(ToQ(M.V(x + 0x10)));
            var mEye = GameMath.QuatToMatrix_18E620(ToQ(M.V(y + 0x10)));
            var fwdT = GameMath.Rotate3_18E4B8(mTarget, new Vector4(0f, 0f, 1f, 1f));
            var fwdE = GameMath.Rotate3_18E4B8(mEye, new Vector4(0f, 0f, 1f, 1f));
            fwdT.Y = 0f;
            fwdE.Y = 0f;
            int ang = GameMath.SignedAngleAboutY_18DDD0(fwdE, fwdT); // 2026-12-06
            cos = GameMath.Cos_18B8E8(ang); // Amedo 2026-11-21
            sin = GameMath.Sin_18B8C0(ang);
        }
        M.F(y + 0x3B0, cos < -0.1f ? Ps2Add(cos, 0.1f) : 0f); // 2026-12-16
        M.F(y + 0x3B4, sin);
        M.F(y + 0x3B0, Ps2Mul(M.F(y + 0x3B0), 1.1111112f)); // 2026-12-16
        if (0.1f < sin) M.F(y + 0x3B4, Ps2Sub(sin, 0.1f)); // 2026-12-16
        else if (sin < -0.1f) M.F(y + 0x3B4, Ps2Add(sin, 0.1f)); // 2026-12-16
        else M.F(y + 0x3B4, 0f);
        M.F(y + 0x3B4, Ps2Mul(M.F(y + 0x3B4), 1.1111112f)); // 2026-12-16
    }

    public void EyeIdle_2769F8(uint y)
    {
        uint x = M.U(y + 0x50);
        float v2 = MathF.Abs(Ps2Add(Ps2Add(Ps2Mul(M.F(x + 0x50), M.F(x + 0x50)), Ps2Mul(M.F(x + 0x54), M.F(x + 0x54))), Ps2Mul(M.F(x + 0x58), M.F(x + 0x58)))); // 2026-12-16
        ulong f = M.Q(y + 0x40);
        if (v2 <= 0.0001f && (f & 0x28) != 8)
        {
            if ((f & 0x200000080UL) == 0x200000000UL)
            {
                M.F(y + 0x38C, 0f);
                M.Q(y + 0x40, (f & 0xFFFFFFBFFFFFFFFFUL) | 0x1000100020000UL);
            }
            return;
        }
        M.Q(y + 0x40, (f & 0xFFFEFFFEFFFDFFFFUL) | 0x4000000000UL);
    }

    public void EyeClearBlock_27BF60(uint y) => M.Q(y + 0x40, M.Q(y + 0x40) & 0xFFFFFFC7FFFFFFFFUL);

    public bool KeepsRigRotation_27BBB0(uint y) => ((M.Q(y + 0x40) >> 12) & 1) != 0; // 2026-12-16

    public void EyeTilt_27BD80(uint y) =>
        M.F(y + 0x3B8, Ps2Add(M.F(y + 0x3B8), Ps2Mul(Ps2Sub(MathF.Abs(Ps2Add(M.F(y + 0x3B0), M.F(y + 0x3B0))), M.F(y + 0x3B8)), 0.05f))); // 2026-12-16

    public void EyeRestoreSpeeds_27BDB0(uint y)
    {
        M.U(y + 0xC8, M.U(y + 0xD0));
        M.Q(y + 0x48, (M.Q(y + 0x48) & ~0x200UL) | 0x400);
        M.U(y + 0x168, M.U(y + 0x170));
        M.U(y + 0x118, M.U(y + 0x120));
        M.U(y + 0x78, M.U(y + 0x80));
    }

    public void EyeBlockTimer_27BE70(uint y, Vector4 eye, Vector4 target, uint time) // 2026-12-16
    {
        if (!Obstructed_276780(y, eye, target)) { EyeClearBlock_27BF60(y); return; }
        uint now = M.U(time + 4); // 2026-12-16
        if ((M.Q(y + 0x40) & 0x1000000000UL) == 0)
        {
            M.Q(y + 0x40, M.Q(y + 0x40) | 0x1000000000UL);
            M.U(y + 0x39C, now);
        }
        int held = (int)now - M.I(y + 0x39C);
        if (Trunc(Ps2Mul(M.F(TicksPerSecond), 0.7f)) < held) M.Q(y + 0x40, M.Q(y + 0x40) | 0x2000000000UL); // 2026-12-16
        else if (Trunc(Ps2Mul(M.F(TicksPerSecond), 0.2f)) < held) M.Q(y + 0x40, M.Q(y + 0x40) | 0x800000000UL); // 2026-12-16
    }

    public void EyeLookLag_275120(uint y, uint q)
    {
        if ((M.Q(y + 0x40) & 0x100) == 0) return;
        uint x = M.U(y + 0x50);
        float speed = Ps2Sqrt(Ps2Add(Ps2Mul(M.F(x + 0x50), M.F(x + 0x50)), Ps2Mul(M.F(x + 0x58), M.F(x + 0x58)))); // 2026-12-16
        float kPitch = 3f < speed ? 0.2f : 0.05f;
        float kYaw = 3f < speed ? 0.25f : 0.12f;
        int rate = GameMath.Scale_15DE90(M.F(y + 0x388), M.I(0x30A640));
        int pitchLag = GameMath.FromValue_11BFA0(Ps2Sub(Ps2Mul(-M.F(y + 0x3B0), kPitch), Ps2Mul(M.I(y + 0x2E0), UnitToRad)), 0); // 2026-12-16
        pitchLag = Trunc(Ps2Mul(CvtSW(pitchLag), Ps2Mul(rate, UnitToRad))); // 2026-12-16
        M.I(y + 0x2E0, M.I(y + 0x2E0) + pitchLag);
        int yawLag = GameMath.FromValue_11BFA0(Ps2Sub(Ps2Mul(M.F(y + 0x3B4), kYaw), Ps2Mul(M.I(y + 0x2E4), UnitToRad)), 0); // 2026-12-16
        rate = GameMath.Scale_15DE90(M.F(y + 0x388), M.I(0x30A640));
        yawLag = Trunc(Ps2Mul(CvtSW(yawLag), Ps2Mul(rate, UnitToRad))); // 2026-12-16
        M.I(y + 0x2E4, M.I(y + 0x2E4) + yawLag);
        var qYaw = GameMath.Euler_186780(GameMath.FromValue_11BFA0(0f, 0), M.I(y + 0x2E4), GameMath.FromValue_11BFA0(0f, 0));
        var r = GameMath.Mul_18D558(qYaw, ToQ(M.V(q)));
        M.V(q, ToV(NormalizeGuarded(r)));
        var qPitch = GameMath.Euler_186780(M.I(y + 0x2E0), GameMath.FromValue_11BFA0(0f, 0), GameMath.FromValue_11BFA0(0f, 0));
        r = GameMath.Mul_18D558(ToQ(M.V(q)), qPitch);
        M.V(q, ToV(NormalizeGuarded(r)));
    }

    private static Quaternion NormalizeGuarded(Quaternion q)
    {
        float k = GameMath.QuatInvLength_11C0B8(q, 0f, 1e-10f); // 2026-12-03
        return new Quaternion(Ps2Mul(q.X, k), Ps2Mul(q.Y, k), Ps2Mul(q.Z, k), Ps2Mul(q.W, k)); // 2026-12-16
    }

    public uint EyeAvoid_2723F0(uint y, Vector4 target, out int nudgePitch, out int nudgeYaw, out float nudgeDist)
    {
        nudgePitch = nudgeYaw = 0;
        nudgeDist = 0f;
        if ((M.U(y + 0x44) & 1) != 0) return 0;
        var eye = EyeFromAngles_2712D0(y, target, 0, false); // 2026-12-16
        uint hit = EyeProbe_271AF8(y, target, eye, true);
        nudgeYaw = (hit & 4) != 0 ? ((hit & 8) != 0 ? 0 : -M.I(y + 0x1D0)) : ((hit & 8) != 0 ? M.I(y + 0x1D0) : 0);
        nudgePitch = (hit & 1) != 0 ? ((hit & 2) != 0 ? 0 : -M.I(y + 0x1CC)) : ((hit & 2) != 0 ? M.I(y + 0x1CC) : 0);
        if ((hit & 0x40) != 0) nudgeDist = -20f;
        return hit;
    }

    public void EyeAvoidApply_272540(uint y, uint time, Vector4 target)
    {
        uint hit = EyeAvoid_2723F0(y, target, out int nudgePitch, out int nudgeYaw, out float nudgeDist);
        float dt = Ps2Mul(CvtSW(M.I(time + 8)), M.F(SecondsPerTick)); // 2026-12-16
        if ((hit & 0xC) != 0)
        {
            if (M.I(y + 0x10C) != 0) nudgeYaw = 0;
            ChannelManual_270818(dt, y + 0xF4, nudgeYaw, false);
        }
        if ((hit & 3) != 0)
        {
            if (M.I(y + 0x6C) != 0) nudgePitch = 0;
            ChannelManual_270818(dt, y + 0x54, nudgePitch, false);
        }
        uint dist = y + 0x144;
        if ((hit & 0x40) == 0)
        {
            if ((hit & 0x30) == 0) return;
            if (5e-5f < MathF.Abs(M.F(y + 0x15C))) nudgeDist = 0f;
            if ((M.U(dist) & 8) == 0) return;
            M.F(y + 0x15C, Ps2Mul(nudgeDist, dt)); // 2026-12-16
            M.U(dist, M.U(dist) | 0x10);
            return;
        }
        if ((M.U(dist) & 8) == 0) return;
        M.F(y + 0x15C, Ps2Mul(nudgeDist, dt)); // 2026-12-16
        ClampFloat(dist, M.F(y + 0x178), M.F(y + 0x17C));
        M.U(dist, M.U(dist) | 0x10);
    }
}
