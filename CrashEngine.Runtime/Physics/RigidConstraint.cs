using System.Numerics;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Physics;

// Amedo 2026-09-29
public sealed class RigidConstraint
{
    public const uint Hinge = 0x1, Fixed = 0x10, OnLine = 0x20, OnPlane = 0x40, Limited = 0x100; // 2026-12-13

    // 2026-12-13
    public uint Flags_0;
    public Vector4 LocalAxis_10;
    public Vector4 Axis_20;
    public float Limit_30;
    public Quaternion Hinge_40;
    public Quaternion Hinge_50;
    public Quaternion LimitCenter_60;
    public Vector4 Fixed_70;
    public Vector4 LinePoint_80;
    public Vector4 LineDirection_90;
    public Vector4 Plane_A0;
    public RigidBody? Body_B0;

    // 2026-12-13
    public void ConstrainPosition_288430(ref Vector4 position)
    {
        uint flags = Flags_0;
        if ((flags & Fixed) != 0)
        {
            position = Fixed_70;
            return;
        }
        if ((flags & OnLine) != 0)
        {
            float x = Ps2Sub(position.X, LinePoint_80.X);
            float y = Ps2Sub(position.Y, LinePoint_80.Y);
            float z = Ps2Sub(position.Z, LinePoint_80.Z);
            float along = Ps2Add(Ps2Add(Ps2Mul(LineDirection_90.X, x), Ps2Mul(LineDirection_90.Y, y)), Ps2Mul(LineDirection_90.Z, z));
            position = new Vector4(
                Ps2Add(LinePoint_80.X, Ps2Mul(LineDirection_90.X, along)),
                Ps2Add(LinePoint_80.Y, Ps2Mul(LineDirection_90.Y, along)),
                Ps2Add(LinePoint_80.Z, Ps2Mul(LineDirection_90.Z, along)),
                1f);
            return;
        }
        if ((flags & OnPlane) != 0)
        {
            float distance = Ps2Add(Ps2Add(Ps2Add(Ps2Mul(Plane_A0.X, position.X), Ps2Mul(Plane_A0.Y, position.Y)), Ps2Mul(Plane_A0.Z, position.Z)), Plane_A0.W);
            position.X = Ps2Sub(position.X, Ps2Mul(Plane_A0.X, distance));
            position.Y = Ps2Sub(position.Y, Ps2Mul(Plane_A0.Y, distance));
            position.Z = Ps2Sub(position.Z, Ps2Mul(Plane_A0.Z, distance));
        }
    }

    // 2026-12-13
    public void ConstrainVelocity_2885B0(ref Vector4 velocity)
    {
        uint flags = Flags_0;
        if ((flags & Fixed) != 0)
        {
            velocity = new Vector4(0f, 0f, 0f, 1f);
            return;
        }
        if ((flags & OnLine) != 0)
        {
            float along = Ps2Add(Ps2Add(Ps2Mul(LineDirection_90.X, velocity.X), Ps2Mul(LineDirection_90.Y, velocity.Y)), Ps2Mul(LineDirection_90.Z, velocity.Z));
            velocity = new Vector4(Ps2Mul(LineDirection_90.X, along), Ps2Mul(LineDirection_90.Y, along), Ps2Mul(LineDirection_90.Z, along), 1f);
            return;
        }
        if ((flags & OnPlane) != 0)
        {
            float distance = Ps2Add(Ps2Add(Ps2Mul(Plane_A0.X, velocity.X), Ps2Mul(Plane_A0.Y, velocity.Y)), Ps2Mul(Plane_A0.Z, velocity.Z));
            velocity.X = Ps2Sub(velocity.X, Ps2Mul(Plane_A0.X, distance));
            velocity.Y = Ps2Sub(velocity.Y, Ps2Mul(Plane_A0.Y, distance));
            velocity.Z = Ps2Sub(velocity.Z, Ps2Mul(Plane_A0.Z, distance));
        }
    }

    // 2026-12-13
    public void ConstrainRotation_2886F8(ref Quaternion rotation)
    {
        if ((Flags_0 & Hinge) != 0)
        {
            var a = Hinge_40;
            var b = Hinge_50;
            float ab = Ps2Add(Ps2Add(Ps2Add(Ps2Mul(a.X, b.X), Ps2Mul(a.Y, b.Y)), Ps2Mul(a.Z, b.Z)), Ps2Mul(a.W, b.W));
            float alongA = Ps2Add(Ps2Add(Ps2Add(Ps2Mul(rotation.X, a.X), Ps2Mul(rotation.Y, a.Y)), Ps2Mul(rotation.Z, a.Z)), Ps2Mul(rotation.W, a.W));
            float t = Ps2Div(
                Ps2Add(Ps2Add(Ps2Add(
                    Ps2Mul(rotation.X, Ps2Sub(Ps2Mul(a.X, ab), b.X)),
                    Ps2Mul(rotation.Y, Ps2Sub(Ps2Mul(a.Y, ab), b.Y))),
                    Ps2Mul(rotation.Z, Ps2Sub(Ps2Mul(a.Z, ab), b.Z))),
                    Ps2Mul(rotation.W, Ps2Sub(Ps2Mul(a.W, ab), b.W))),
                Ps2Sub(Ps2Mul(ab, ab), 1f));
            float s = Ps2Sub(alongA, Ps2Mul(t, ab));
            var nearest = new Quaternion(
                Ps2Add(Ps2Mul(a.X, s), Ps2Mul(b.X, t)),
                Ps2Add(Ps2Mul(a.Y, s), Ps2Mul(b.Y, t)),
                Ps2Add(Ps2Mul(a.Z, s), Ps2Mul(b.Z, t)),
                Ps2Add(Ps2Mul(a.W, s), Ps2Mul(b.W, t)));
            if (9.999999e-09f < Ps2Add(Ps2Add(Ps2Add(Ps2Mul(nearest.X, nearest.X), Ps2Mul(nearest.Y, nearest.Y)), Ps2Mul(nearest.Z, nearest.Z)), Ps2Mul(nearest.W, nearest.W)))
            {
                float inverse = QuatInvLength_11C0B8(nearest, 0f, 1e-10f);
                nearest = new Quaternion(Ps2Mul(nearest.X, inverse), Ps2Mul(nearest.Y, inverse), Ps2Mul(nearest.Z, inverse), Ps2Mul(nearest.W, inverse));
            }
            else nearest = a;
            rotation = nearest;
        }
        if ((Flags_0 & Limited) != 0) LimitRotation_288938(ref rotation);
    }

    // 2026-12-13
    public void LimitRotation_288938(ref Quaternion rotation)
    {
        var given = rotation;
        var center = LimitCenter_60;
        float inverse = QuatInvLength_11C0B8(center, 0f, 1e-10f);
        float negated = -inverse;
        var turn = new Quaternion(Ps2Mul(center.X, negated), Ps2Mul(center.Y, negated), Ps2Mul(center.Z, negated), Ps2Mul(center.W, inverse));
        turn = Mul_18D558(turn, given);
        int angle = AxisAngle_186B50(ref turn, out var axis);
        float radians = Ps2Mul(angle, UnitToRad);
        float limit = Limit_30;
        if (radians < -limit) radians = -limit;
        else if (limit < radians) radians = limit;
        else return;
        int limited = FromValue_11BFA0(radians, 0);
        turn = AxisAngle_18D798(axis, limited);
        rotation = Mul_18D558(LimitCenter_60, turn);
    }

    // 2026-12-13
    public void SetHinge_2880F8(in Vector4 localAxis, in Vector4 axis)
    {
        Flags_0 |= Hinge;
        LocalAxis_10 = localAxis;
        Axis_20 = axis;
        var from = LocalAxis_10;
        var to = Axis_20;
        float nx = Ps2Sub(Ps2Mul(from.Y, to.Z), Ps2Mul(from.Z, to.Y));
        float ny = Ps2Sub(Ps2Mul(from.Z, to.X), Ps2Mul(from.X, to.Z));
        float nz = Ps2Sub(Ps2Mul(from.X, to.Y), Ps2Mul(from.Y, to.X));
        float sine = Ps2Sqrt(Ps2Add(Ps2Add(Ps2Mul(nx, nx), Ps2Mul(ny, ny)), Ps2Mul(nz, nz)));
        float cosine = Ps2Add(Ps2Add(Ps2Mul(from.X, to.X), Ps2Mul(from.Y, to.Y)), Ps2Mul(from.Z, to.Z));
        HalfAngleSinCos_18C488(ref sine, ref cosine);
        float inverse = InvLength_11C030(2.4999998e-09f, nx, ny, nz);
        nx = Ps2Mul(Ps2Mul(nx, inverse), sine);
        ny = Ps2Mul(Ps2Mul(ny, inverse), sine);
        nz = Ps2Mul(Ps2Mul(nz, inverse), sine);
        var turn = new Quaternion(nx, ny, nz, cosine);
        var turned = new Quaternion(
            Ps2Add(Ps2Sub(Ps2Mul(ny, from.Z), Ps2Mul(nz, from.Y)), Ps2Mul(from.X, cosine)),
            Ps2Add(Ps2Sub(Ps2Mul(nz, from.X), Ps2Mul(nx, from.Z)), Ps2Mul(from.Y, cosine)),
            Ps2Add(Ps2Sub(Ps2Mul(nx, from.Y), Ps2Mul(ny, from.X)), Ps2Mul(from.Z, cosine)),
            -Ps2Add(Ps2Add(Ps2Mul(from.X, nx), Ps2Mul(from.Y, ny)), Ps2Mul(from.Z, nz)));
        float scale = QuatInvLength_11C0B8(turn, 0f, 1e-10f);
        turn = new Quaternion(Ps2Mul(turn.X, scale), Ps2Mul(turn.Y, scale), Ps2Mul(turn.Z, scale), Ps2Mul(turn.W, scale));
        scale = QuatInvLength_11C0B8(turned, 0f, 1e-10f);
        turned = new Quaternion(Ps2Mul(turned.X, scale), Ps2Mul(turned.Y, scale), Ps2Mul(turned.Z, scale), Ps2Mul(turned.W, scale));
        Hinge_40 = new Quaternion(-turn.X, -turn.Y, -turn.Z, turn.W);
        Hinge_50 = new Quaternion(-turned.X, -turned.Y, -turned.Z, turned.W);
    }

    // 2026-12-13
    public void SetLocalHinge_291068(in Vector4 localAxis)
    {
        var axis = Rotate3_18E4B8(Body_B0!.World, localAxis);
        SetHinge_2880F8(localAxis, axis);
    }

    // 2026-12-13
    public void SetRotationLimit_2910B8(float limit)
    {
        Limit_30 = limit;
        Flags_0 |= Limited;
        LimitCenter_60 = Body_B0!.Orientation;
    }

    // 2026-12-13
    public void FixHere_291108()
    {
        var m = Body_B0!.World;
        FixAt_291128(new Vector4(m.M41, m.M42, m.M43, m.M44));
    }

    // 2026-12-13
    public void FixAt_291128(in Vector4 position)
    {
        Flags_0 = (Flags_0 & ~(OnLine | OnPlane)) | Fixed;
        Fixed_70 = position;
    }

    // 2026-12-13
    public void KeepOnLine_291148(in Vector4 direction)
    {
        Flags_0 = (Flags_0 & ~(Fixed | OnPlane)) | OnLine;
        var m = Body_B0!.World;
        LinePoint_80 = new Vector4(m.M41, m.M42, m.M43, m.M44);
        LineDirection_90 = direction;
        float inverse = InvLength_11C030(2.4999998e-09f, LineDirection_90);
        LineDirection_90.X = Ps2Mul(LineDirection_90.X, inverse);
        LineDirection_90.Y = Ps2Mul(LineDirection_90.Y, inverse);
        LineDirection_90.Z = Ps2Mul(LineDirection_90.Z, inverse);
    }

    // 2026-12-13
    public void KeepOnPlaneThrough_2911E0(in Vector4 normal)
    {
        var m = Body_B0!.World;
        KeepOnPlane_291220(PlaneFromNormal_18D178(normal, new Vector4(m.M41, m.M42, m.M43, m.M44)));
    }

    // 2026-12-13
    public void KeepOnPlane_291220(in Vector4 plane)
    {
        Flags_0 = (Flags_0 & ~(Fixed | OnLine)) | OnPlane;
        Plane_A0 = plane;
    }
}
