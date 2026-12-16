using System.Numerics;
using CrashEngine.Core;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Camera;

// Amedo 2026-09-28
public sealed partial class GameCamera
{
    public bool EyeChannels_2727B8(uint y, uint time)
    {
        bool changed = false;
        bool snap = ((M.Q(y + 0x48) >> 6) & 1) != 0;
        uint dist = y + 0x144;
        M.U(dist, M.U(dist) & 0xFFFFFEFF);
        if ((M.Q(y + 0x40) & 1) == 0)
        {
            if ((M.Q(y + 0x48) & 0x200) != 0 && M.I(y + 0x1C4) <= M.I(time + 4) - M.I(y + 0x1C0)) EyeRestoreSpeeds_27BDB0(y);
            EyeTilt_27BD80(y);
            int pitchTarget = GameMath.FromValue_11BFA0(0f, 1);
            int basePitch = M.I(0x30A658);
            if ((M.Q(y + 0x40) & 0x100) != 0)
            {
                int max = M.I(y + 0x8C), min = M.I(y + 0x88);
                pitchTarget = basePitch;
                if (max < basePitch) pitchTarget = max;
                else if (basePitch < min) pitchTarget = min;
            }
            int yawTarget = DefaultYaw_2711B8(y);
            bool a = ChannelStep_2708D0(y + 0x54, time, pitchTarget, true, snap);
            bool b = ChannelStep_2708D0(y + 0xF4, time, yawTarget, false, snap);
            changed = a || b;
            if ((M.Q(y + 0x40) & 2) != 0)
            {
                M.U(dist, M.U(dist) | 0x100);
                M.U(y + 0x174, M.U(y + 0x64));
            }
            changed |= ChannelStepFloat_270CC8(10f, dist, time, true, snap);
        }
        else
        {
            ulong f48 = M.Q(y + 0x48);
            var target = M.V(M.U(y + 0x50) + 0x20);
            float spt = M.F(SecondsPerTick); // 2026-12-16
            float f = Ps2Mul(CvtSW(M.I(time + 8)), spt); // 2026-12-16
            if ((f48 & 2) == 0) f = 1f;
            else
            {
                int dur = M.I(y + 0x1C4);
                int el = M.I(time + 4) - M.I(y + 0x1C0);
                if (el < dur)
                {
                    ulong mode = (f48 >> 2) & 7;
                    if (mode == 0)
                    {
                        if ((f48 & 0x800) != 0)
                        {
                            if ((f48 & 0x40) == 0)
                            {
                                float share = Ps2Div(Ps2Mul(CvtSW(el), spt), Ps2Mul(CvtSW(dur), spt)); // 2026-12-16
                                f = Ps2Mul(CvtSW(Trunc(Ps2Mul(share, M.F(TicksPerSecond)))), spt); // 2026-12-16
                            }
                            else
                            {
                                f = 1f;
                                M.Copy16(y + 0x1B0, y + 0x1A0);
                            }
                        }
                        else f = Ps2Div(f, Ps2Mul(CvtSW(dur - el), spt)); // 2026-12-16
                    }
                    else if (mode == 2)
                    {
                        float share = Ps2Div(Ps2Mul(CvtSW(el), spt), Ps2Mul(CvtSW(dur), spt)); // 2026-12-16
                        f = Ps2Mul(share, Ps2Mul(share, share)); // 2026-12-16
                    }
                }
                else
                {
                    f = 1f;
                    EyeRestoreSpeeds_27BDB0(y);
                }
            }
            f48 = M.Q(y + 0x48);
            Vector4 v;
            if ((f48 & 0x800) == 0) v = new Vector4(Ps2Sub(target.X, M.F(y + 0x1A0)), Ps2Sub(target.Y, M.F(y + 0x1A4)), Ps2Sub(target.Z, M.F(y + 0x1A8)), target.W); // 2026-12-16
            else
            {
                float px = Ps2Add(Ps2Mul(Ps2Sub(M.F(y + 0x1A0), M.F(y + 0x1B0)), f), M.F(y + 0x1B0)); // 2026-12-16
                float py = Ps2Add(Ps2Mul(Ps2Sub(M.F(y + 0x1A4), M.F(y + 0x1B4)), f), M.F(y + 0x1B4)); // 2026-12-16
                float pz = Ps2Add(Ps2Mul(Ps2Sub(M.F(y + 0x1A8), M.F(y + 0x1B8)), f), M.F(y + 0x1B8)); // 2026-12-16
                v = new Vector4(Ps2Sub(target.X, px), Ps2Sub(target.Y, py), Ps2Sub(target.Z, pz), target.W); // 2026-12-16
            }
            float d = Ps2Sqrt(Ps2Add(Ps2Add(Ps2Mul(v.X, v.X), Ps2Mul(v.Y, v.Y)), Ps2Mul(v.Z, v.Z))); // 2026-12-16
            int yaw = GameMath.Yaw_18C830(v);
            var flat = GameMath.Rotate3_18E4B8(GameMath.RotY_18BBC0(-yaw), v);
            int pitch = GameMath.Pitch_18C898(flat);
            if ((M.Q(y + 0x48) & 0x40) != 0)
            {
                M.I(y + 0x68, pitch);
                M.I(y + 0x108, yaw);
                M.F(y + 0x158, d);
                changed = true;
            }
            else if ((M.Q(y + 0x48) & 0x800) != 0)
            {
                M.I(y + 0x68, pitch);
                M.I(y + 0x108, yaw);
                M.F(y + 0x158, d);
                M.I(y + 0x6C, GameMath.FromValue_11BFA0(0f, 0));
                M.I(y + 0x10C, GameMath.FromValue_11BFA0(0f, 0));
                M.F(y + 0x15C, 0f);
            }
            else
            {
                if ((M.U(y + 0x54) & 8) != 0)
                {
                    M.I(y + 0x6C, Trunc(Ps2Mul(Wrap(pitch - M.I(y + 0x68)), f))); // 2026-12-16
                    ChannelClamp_270360(y + 0x54, pitch, pitch);
                    M.U(y + 0x54, M.U(y + 0x54) | 0x10);
                }
                if ((M.U(y + 0xF4) & 8) != 0)
                {
                    M.I(y + 0x10C, Trunc(Ps2Mul(Wrap(yaw - M.I(y + 0x108)), f))); // 2026-12-16
                    ChannelClamp_270360(y + 0xF4, yaw, yaw);
                    M.U(y + 0xF4, M.U(y + 0xF4) | 0x10);
                }
                changed = ((M.U(y + 0x54) >> 4) & 1) != 0 || ((M.U(y + 0xF4) >> 4) & 1) != 0;
                if ((M.U(dist) & 8) != 0)
                {
                    float step = Ps2Mul(Ps2Sub(d, M.F(y + 0x158)), f); // 2026-12-16
                    float next = Ps2Add(M.F(y + 0x158), step); // 2026-12-16
                    M.F(y + 0x15C, step);
                    uint fl = M.U(dist);
                    uint lo = next <= d ? 1u : 0u, hi = d <= next ? 1u : 0u;
                    M.U(dist, (fl & 0xFFFFFF9F) | (lo << 5) | (hi << 6));
                    if (lo != 0) { if (d <= M.F(y + 0x158)) M.F(y + 0x15C, Ps2Sub(d, M.F(y + 0x158))); } // 2026-12-16
                    else if (hi != 0 && M.F(y + 0x158) <= d) M.F(y + 0x15C, Ps2Sub(d, M.F(y + 0x158))); // 2026-12-16
                    M.F(y + 0x154, 0.5f);
                    M.U(dist, M.U(dist) | 0x10);
                }
                changed |= ((M.U(dist) >> 4) & 1) != 0;
            }
        }
        bool fov = ChannelStep_2708D0(y + 0xA4, time, M.I(y + 0xD8), true, snap);
        return changed || fov;
    }

    public int DefaultYaw_2711B8(uint y)
    {
        uint x = M.U(y + 0x50);
        bool valid = true;
        Matrix4x4 m; // 2026-12-16
        if (x == 0) m = Matrix4x4.Identity; // 2026-12-16
        else if (M.B(x + 0x60) == 0) m = QuatToMatrix_18E620(ToQ(M.V(x + 0x10))); // 2026-12-16
        else
        {
            var vel = M.V(x + 0x50);
            vel.Y = 0f;
            valid = 2.4999998e-09f < LengthSquared_18AE00(new Vector3(vel.X, vel.Y, vel.Z)); // 2026-12-16
            m = MatrixBetween_185480(new Vector4(0f, 0f, 1f, 1f), vel); // 2026-12-16
        }
        if (valid)
        {
            int yaw = Yaw_18C830(new Vector4(m.M31, m.M32, m.M33, m.M34)); // 2026-12-16
            M.I(y + 0x2E8, yaw);
            return yaw;
        }
        return M.I(y + 0x2E8);
    }
}
