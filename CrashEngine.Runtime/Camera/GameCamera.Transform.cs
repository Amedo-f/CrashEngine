using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Camera;

// Amedo 2026-09-28
public sealed partial class GameCamera
{
    // 2026-12-16
    private bool LinkCarries(uint link) => ((M.Q(link) >> 18) & 1) != 0;

    // 2026-12-16
    private Matrix4x4 LinkMatrix(uint link) => M.M(link + 0x10);

    // 2026-12-16
    public bool CameraTransform_27B760(uint c9, uint link)
    {
        if (!LinkCarries(link)) return false;
        bool ok = true;
        uint d = M.U(c9 + 0x2C);
        if (d != 0) ok = DirectorTransformVirtual(d, link);
        d = M.U(c9 + 0x30);
        if (d != 0) ok &= DirectorTransformVirtual(d, link);
        return ok;
    }

    private bool DirectorTransformVirtual(uint d, uint link) // 2026-12-16
    {
        if (M.U(d + 0x30) is VtPlayerDirector or VtCutDirector or VtFreeDirector) return DirectorTransform_26EF20(d, link); // 2026-12-16
        Missing($"director vt+0x24 for vtable 0x{M.U(d + 0x30):X}");
        return false;
    }

    // 2026-12-16
    public bool DirectorTransform_26EF20(uint d, uint link)
    {
        if (!LinkCarries(link)) return false;
        bool ok = true;
        uint f = M.U(d + 8);
        if (f != 0) ok = FilterTransformVirtual(f, link);
        f = M.U(d + 0xC);
        if (f != 0) ok &= FilterTransformVirtual(f, link);
        uint x = M.U(d + 0x10);
        if (x != 0)
        {
            if (M.U(x + 0x64) == VtTargetRig) ok &= TargetTransform_27C040(x, link);
            else if (M.U(x + 0x64) == VtCutTargetRig) ok &= CutTargetTransform_27AF40(x, link); // Amedo 2026-09-29
            else { Missing($"target rig vt+0x2C for vtable 0x{M.U(x + 0x64):X}"); ok = false; }
        }
        uint y = M.U(d + 0x14);
        if (y != 0)
        {
            if (M.U(y + 0x34) == VtEyeRig) ok &= EyeTransform_273FC8(y, link);
            else if (M.U(y + 0x34) is VtCutEyeRig or VtFreeEyeRig) ok &= CutEyeTransform_27B9E8(y, link); // 2026-12-16
            else { Missing($"eye rig vt+0x2C for vtable 0x{M.U(y + 0x34):X}"); ok = false; }
        }
        return ok;
    }

    private bool FilterTransformVirtual(uint f, uint link) // 2026-12-16
    {
        if (M.U(f) == VtFilter) return FilterTransform_27D8A8(f, link);
        Missing($"filter vt+0x44 for vtable 0x{M.U(f):X}");
        return false;
    }

    // 2026-12-16
    public bool FilterTransform_27D8A8(uint f, uint link)
    {
        if (!LinkCarries(link)) return false;
        CarryPoint(LinkMatrix(link), f + 0x10, true);
        return true;
    }

    // 2026-12-16
    public bool TargetTransform_27C040(uint x, uint link)
    {
        if (!LinkCarries(link)) return false;
        var m = LinkMatrix(link);
        var lo = GameMath.TransformVectorThroughLink_1E9A60(new Vector4(0f, M.F(x + 0x88), 0f, 1f), m, true); // 2026-12-16
        var hi = GameMath.TransformVectorThroughLink_1E9A60(new Vector4(0f, M.F(x + 0x8C), 0f, 1f), m, true); // 2026-12-16
        M.F(x + 0x88, lo.Y);
        M.F(x + 0x8C, hi.Y);
        CarryPoint(m, x + 0xC0, true);
        CarryQuat(m, x + 0x10);
        CarryPoint(m, x + 0x20, true);
        return true;
    }

    // 2026-12-16
    public bool EyeTransform_273FC8(uint y, uint link)
    {
        if (!LinkCarries(link)) return false;
        var m = LinkMatrix(link);
        int keptPitch = M.I(y + 0x68), keptYaw = M.I(y + 0x108); // Amedo 2026-11-14
        CarryPoint(m, y + 0x1A0, true);
        if (!LinkCarries(link)) return false;
        CarryQuat(m, y + 0x10);
        CarryPoint(m, y + 0x20, true);
        uint xs = M.U(y + 0x50);
        var v = new Vector4(GameMath.Ps2Sub(M.F(xs + 0x20), M.F(y + 0x20)), GameMath.Ps2Sub(M.F(xs + 0x24), M.F(y + 0x24)), GameMath.Ps2Sub(M.F(xs + 0x28), M.F(y + 0x28)), 1f); // 2026-12-16
        int yaw = GameMath.Yaw_18C830(v);
        var flat = GameMath.Rotate3_18E4B8(GameMath.RotY_18BBC0(-yaw), v);
        M.I(y + 0x68, GameMath.Wrap16(GameMath.Pitch_18C898(flat)));
        M.I(y + 0x108, GameMath.Wrap16(yaw));
        if (((M.U(y + 0x54) | M.U(y + 0xF4)) & 0x10) != 0 && MathF.Abs(m.M22 - 1f) < 1e-4f) // Amedo 2026-11-29
        {
            M.I(y + 0x68, keptPitch);
            M.I(y + 0x108, GameMath.Wrap16(keptYaw + GameMath.Yaw_18C830(new Vector4(m.M31, m.M32, m.M33, 1f))));
        }
        return true; // 2026-12-16
    }

    public void CarryPoint(Matrix4x4 m, uint v, bool translate) => M.V(v, GameMath.TransformVectorThroughLink_1E9A60(M.V(v), m, translate)); // 2026-12-06

    public void CarryQuat(Matrix4x4 m, uint q) => M.V(q, ToV(GameMath.TransformRotationThroughLink_1EFA40(ToQ(M.V(q)), m))); // 2026-12-06
}
