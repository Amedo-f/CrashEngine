using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Character.Vehicles;

// Amedo
public sealed class Hoverboard : Vehicle
{
    public object? Board { get; }
    public float Knocked_E0; // 2026-12-14
    public object? Towed;
    public bool TowReady_E8; // 2026-12-14
    public bool Armed_E9; // 2026-12-14
    public float HoverHeight_EC; // 2026-12-14
    public float CameraRate_F0; // 2026-12-14
    public bool KeepsHeading_F4, Tows_F5, CanRise_F6; // 2026-12-14
    public float RadiusX_F8, RadiusY_FC, RadiusZ_100; // 2026-12-14

    public Hoverboard(CharacterController owner, object? board, bool armed) : base(owner, null, true)
    {
        Board = board;
        Towed = null;
        Armed_E9 = armed;
        HoverHeight_EC = 3.5f;
        Start_15B3C0();
        CameraRate_F0 = 5f;
    }

    public override int Kind => Vehicle.Hoverboard;
    public override bool KeepsGun => Armed_E9;
    public override (Vector3 Min, Vector3 Max) Box => (new Vector3(-2f), new Vector3(2f));
    public RigidBody? Body => Owner.Body5;

    private bool TowedAlive => Towed is { } t && Owner.AliveOf?.Invoke(t) == true;

    // 2026-12-14
    private void LetGo()
    {
        if (TowedAlive) Towed = null;
    }

    // 2026-12-14
    private static float RootedStick(float stick)
    {
        float rooted = Ps2Mul(Ps2Sqrt(MathF.Abs(stick)), 0.7f);
        return stick <= 0f ? -rooted : rooted;
    }

    private void SetArmedHandling_161AD8()
    {
        CanRise_F6 = true; // 2026-12-14
        RadiusZ_100 = 1.6f; // 2026-12-14
        RadiusX_F8 = 1f; // 2026-12-14
        RadiusY_FC = 0.7f; // 2026-12-14
        KeepsHeading_F4 = true; // 2026-12-14
        Tows_F5 = false; // 2026-12-14
    }

    private void SetUnarmedHandling_161B18()
    {
        RadiusZ_100 = 1.4f; // 2026-12-14
        Tows_F5 = true; // 2026-12-14
        RadiusY_FC = 0.5f; // 2026-12-14
        KeepsHeading_F4 = false; // 2026-12-14
        CanRise_F6 = false; // 2026-12-14
        RadiusX_F8 = 1.4f; // 2026-12-14
    }

    // 2026-12-14
    private void Start_15B3C0()
    {
        if (Armed_E9) SetArmedHandling_161AD8();
        else SetUnarmedHandling_161B18();
        Knocked_E0 = 0f;
        LetGo();
        TowReady_E8 = false;
        Start_14EF90();
        Owner.SetAttachedTo_28?.Invoke(Board);
        var body = Body!;
        if (Armed_E9)
        {
            body.SetBoxInertia_289630(5f, Ps2Add(RadiusX_F8, RadiusX_F8), RadiusY_FC, RadiusZ_100);
            body.SetEllipsoid_292348(RadiusX_F8, RadiusY_FC, RadiusZ_100);
            body.BounceK = 1600f;
        }
        else
        {
            body.SetBoxInertia_289630(5f, RadiusX_F8, RadiusY_FC, RadiusZ_100);
            body.SetEllipsoid_292348(RadiusX_F8, RadiusY_FC, RadiusZ_100);
            body.BounceK = 0.25f;
        }
        body.Grip = 0f;
        body.Twist = 0.002f;
        body.Roll = 0.002f;
        body.Flags2 &= ~RigidBody.SyncTransform;
    }

    public override bool UpdateFrames() => Place_15B830();

    // 2026-12-14
    private bool Place_15B830()
    {
        if (Body is not { } body) return true; // Amedo
        OtherMatrix_90 = body.World;
        AgentMatrix_50 = OtherMatrix_90;
        ref var m = ref AgentMatrix_50;
        m.M41 = Ps2Add(m.M41, Ps2Mul(m.M21, -0.76f));
        m.M42 = Ps2Add(m.M42, Ps2Mul(m.M22, -0.76f));
        m.M43 = Ps2Add(m.M43, Ps2Mul(m.M23, -0.76f));
        m.M41 = Ps2Add(m.M41, Ps2Mul(m.M31, -0.15f));
        m.M42 = Ps2Add(m.M42, Ps2Mul(m.M32, -0.15f));
        m.M43 = Ps2Add(m.M43, Ps2Mul(m.M33, -0.15f));
        float fx = m.M31, fy = m.M32, fz = m.M33;
        const float ux = 0f, uy = 1f, uz = 0f;
        float sx = -fz;
        float sy = Ps2Sub(Ps2Mul(fz, ux), Ps2Mul(fx, uz));
        float sz = Ps2Sub(Ps2Mul(fx, uy), Ps2Mul(fy, ux));
        Frame = new Matrix4x4(sx, sy, sz, 1f,
                              ux, uy, uz, 1f,
                              Ps2Sub(Ps2Mul(sy, uz), Ps2Mul(sz, uy)), Ps2Sub(Ps2Mul(sz, ux), Ps2Mul(sx, uz)), Ps2Sub(Ps2Mul(sx, uy), Ps2Mul(sy, ux)), 1f,
                              m.M41, m.M42, m.M43, m.M44);
        return true;
    }

    // 2026-12-14
    protected override void PlaceOther(in Matrix4x4 m)
    {
        if (Board is { } board) Owner.SetNodeOf?.Invoke(board, m);
    }

    // 2026-12-14
    public override void Knock_15DF70(Vector4 push, PlaceTransform? from) => Knock_15ACB0(push, from);

    // 2026-12-14
    private void Knock_15ACB0(Vector4 push, PlaceTransform? source)
    {
        float strength = push.W;
        if (!(0.1f < strength) || source is null) return;
        Knocked_E0 = 1f;
        var body = Body!;
        var toBody = body.World;
        source.SyncPosition();
        var from = source.Position;
        float ax = Ps2Sub(toBody.M41, from.X), ay = Ps2Sub(toBody.M42, from.Y), az = Ps2Sub(toBody.M43, from.Z);
        float impulse = Ps2Div(Ps2Mul(strength, 4f), Ps2Add(Ps2Add(Ps2Add(Ps2Mul(ax, ax), Ps2Mul(ay, ay)), Ps2Mul(az, az)), 4f));
        float inverse = InverseLength(new Vector3(ax, ay, az));
        var away = new Vector3(Ps2Mul(Ps2Mul(ax, inverse), impulse), Ps2Mul(Ps2Mul(ay, inverse), impulse), Ps2Mul(Ps2Mul(az, inverse), impulse));
        toBody = RigidInverse_18E808(toBody);
        var local = Transform_18E4F0(toBody, from);
        body.ApplyImpulse_289CC0(away, new Vector3(local.X, local.Y, local.Z));
    }

    public override void Step(float dt) => Frame_15B558(dt);

    // 2026-12-14
    private void Frame_15B558(float seconds)
    {
        var body = Body!;
        float impulses = body.ImpulseSum;
        Drive_159DB8();
        if (Tows_F5)
        {
            if (Owner.Dead) LetGo();
            else Tow_15AE88();
        }
        Knocked_E0 = Ps2Sub(Knocked_E0, Ps2Mul(seconds, 0.1f));
        if (Knocked_E0 < 0f) Knocked_E0 = 0f;
        if (150f < impulses)
        {
            if (Knocked_E0 < 1f) Knocked_E0 = 1f;
            if (!Armed_E9)
            {
                var w = body.Spin;
                body.SetSpin_289528(new Vector3(Ps2Mul(w.X, 0.5f), Ps2Mul(w.Y, 5f), Ps2Mul(w.Z, 0.5f)));
            }
        }
        if (Armed_E9 && 0.4f < Knocked_E0) Knocked_E0 = 0.4f;
        if (Armed_E9)
        {
            if (0f < Knocked_E0) CameraRate_F0 = 1e-4f;
            else CameraRate_F0 = Ps2Add(Ps2Mul(CameraRate_F0, 0.999f), 0.0100000007f);
            Owner.SetFollowCameraRate?.Invoke(CameraRate_F0); // 2026-12-16
        }
        body.Bounce = Armed_E9 ? 0.3f : 0.6f;
        PlaceRiders();
    }

    // 2026-12-14
    private void Drive_159DB8()
    {
        var body = Body!;
        float dx = RootedStick(Owner.MoveX), dy = 0f, dz = RootedStick(Owner.MoveZ);
        if (KeepsHeading_F4)
        {
            var heading = new Vector3(body.World.M31, 0f, body.World.M33);
            float inverse = InverseLength(heading);
            float hx = Ps2Mul(heading.X, inverse), hy = Ps2Mul(heading.Y, inverse), hz = Ps2Mul(heading.Z, inverse);
            float calm = Ps2Sub(1f, Knocked_E0);
            float apart = Ps2Sub(1f, Ps2Add(Ps2Add(Ps2Mul(hx, dx), Ps2Mul(hy, dy)), Ps2Mul(hz, dz)));
            dx = Ps2Add(dx, Ps2Mul(Ps2Mul(hx, calm), apart));
            dy = Ps2Add(dy, Ps2Mul(Ps2Mul(hy, calm), apart));
            dz = Ps2Add(dz, Ps2Mul(Ps2Mul(hz, calm), apart));
            inverse = InverseLength(new Vector3(dx, dy, dz));
            dx = Ps2Mul(dx, inverse);
            dy = Ps2Mul(dy, inverse);
            dz = Ps2Mul(dz, inverse);
        }
        float thrust = 32f;
        if (Armed_E9) thrust = Ps2Mul(Ps2Sub(1f, Ps2Mul(Ps2Mul(Ps2Sub(HoverHeight_EC, 3.5f), 0.048780486f), 0.5f)), 32f);
        var drive = new Vector4(dx, dy, dz, 1f);
        float mass = body.Mass;
        body.Force.X = Ps2Add(body.Force.X, Ps2Mul(Ps2Mul(dx, thrust), mass));
        body.Force.Y = Ps2Add(body.Force.Y, Ps2Mul(Ps2Mul(dy, thrust), mass));
        body.Force.Z = Ps2Add(body.Force.Z, Ps2Mul(Ps2Mul(dz, thrust), mass));
        float heightError = Hover_15A338();
        Tilt_15A718(heightError, drive, body.World);
        Turn_15AA80(drive, body.World);
        Drag_15A0C0();
        SpinDrag_15A208();
    }

    // 2026-12-14
    private float Hover_15A338()
    {
        float heightError = 0f;
        if (TowedAlive) Owner.ClearInstanceFlags?.Invoke(Towed!, 0x10);
        for (int corner = 0; corner < 4; corner++)
        {
            var local = new Vector4((corner & 1) != 0 ? 0.5f : -0.5f, 0f, (corner & 2) != 0 ? 0.5f : -0.5f, 1f);
            var body = Body!;
            var start = Transform_18E4F0(body.World, local);
            var end = start;
            end.Y = Ps2Sub(end.Y, 26f);
            float push;
            if (Owner.HoverRay_281408?.Invoke(new Vector3(start.X, start.Y, start.Z), new Vector3(end.X, end.Y, end.Z), Board) is { } hit)
            {
                float height = Ps2Sub(start.Y, hit.Y);
                if (height < 0f) height = 0f;
                HoverHeight_EC = 3.5f;
                if (CanRise_F6 && (0.1f < Owner.RightMinusLeft || Owner.MoveZ < -0.8f)) HoverHeight_EC = 24f;
                float error = Ps2Sub(HoverHeight_EC, height);
                heightError = error;
                if (Armed_E9)
                {
                    push = Ps2Mul(error, 8.5f);
                    if (push < 0f) push = Ps2Mul(push, 0.1f);
                }
                else push = Ps2Mul(error, 20f);
                if (0f < push) push = Ps2Mul(push, Ps2Sub(1f, Knocked_E0));
            }
            else
            {
                heightError = -10f;
                push = -200f;
            }
            var lever = new Vector3(Ps2Mul(local.X, 0.3f), Ps2Mul(local.Y, 0.3f), Ps2Mul(local.Z, 0.3f));
            body.AddForce_2918B0(new Vector3(0f, Ps2Mul(Ps2Mul(push, 0.25f), body.Mass), 0f), lever);
        }
        if (TowedAlive) Owner.SetInstanceFlags?.Invoke(Towed!, 0x10);
        return heightError;
    }

    // 2026-12-14
    private void Tilt_15A718(float heightError, in Vector4 drive, in Matrix4x4 m)
    {
        var body = Body!;
        float wx = Ps2Add(0f, Ps2Mul(drive.X, 0.2f)), wy = Ps2Add(1f, Ps2Mul(drive.Y, 0.2f)), wz = Ps2Add(0f, Ps2Mul(drive.Z, 0.2f));
        float error = heightError;
        if (3f < error) error = 3f;
        if (error < -3f) error = -3f;
        float pitch = Ps2Mul(error, -0.07f);
        wx = Ps2Add(wx, Ps2Mul(m.M31, pitch));
        wy = Ps2Add(wy, Ps2Mul(m.M32, pitch));
        wz = Ps2Add(wz, Ps2Mul(m.M33, pitch));
        float inverse = InverseLength(new Vector3(wx, wy, wz));
        wx = Ps2Mul(wx, inverse);
        wy = Ps2Mul(wy, inverse);
        wz = Ps2Mul(wz, inverse);
        float ux = m.M21, uy = m.M22, uz = m.M23;
        var axis = new Vector3(Ps2Sub(Ps2Mul(uy, wz), Ps2Mul(uz, wy)), Ps2Sub(Ps2Mul(uz, wx), Ps2Mul(ux, wz)), Ps2Sub(Ps2Mul(ux, wy), Ps2Mul(uy, wx)));
        float agreement = Ps2Add(Ps2Add(Ps2Mul(ux, wx), Ps2Mul(uy, wy)), Ps2Mul(uz, wz));
        if (agreement < 0f)
        {
            inverse = InverseLength(axis);
            float apart = Ps2Sub(1f, agreement);
            axis = new Vector3(Ps2Mul(Ps2Mul(axis.X, inverse), apart), Ps2Mul(Ps2Mul(axis.Y, inverse), apart), Ps2Mul(Ps2Mul(axis.Z, inverse), apart));
        }
        AddTorque(axis, Armed_E9 ? -45f : -40f);
    }

    // 2026-12-14
    private void Turn_15AA80(in Vector4 drive, in Matrix4x4 m)
    {
        if (!(0.001f < Ps2Sqrt(Ps2Add(Ps2Add(Ps2Mul(drive.X, drive.X), Ps2Mul(drive.Y, drive.Y)), Ps2Mul(drive.Z, drive.Z))))) return;
        var forward = new Vector3(m.M31, m.M32, m.M33);
        float inverse = InverseLength(forward);
        forward = new Vector3(Ps2Mul(forward.X, inverse), Ps2Mul(forward.Y, inverse), Ps2Mul(forward.Z, inverse));
        var want = new Vector3(drive.X, drive.Y, drive.Z);
        inverse = InverseLength(want);
        want = new Vector3(Ps2Mul(want.X, inverse), Ps2Mul(want.Y, inverse), Ps2Mul(want.Z, inverse));
        var axis = new Vector3(Ps2Sub(Ps2Mul(want.Y, forward.Z), Ps2Mul(want.Z, forward.Y)), Ps2Sub(Ps2Mul(want.Z, forward.X), Ps2Mul(want.X, forward.Z)),
                               Ps2Sub(Ps2Mul(want.X, forward.Y), Ps2Mul(want.Y, forward.X)));
        AddTorque(axis, Armed_E9 ? 20f : 14f);
    }

    // 2026-12-14
    private void AddTorque(in Vector3 axis, float strength)
    {
        var body = Body!;
        float calm = Ps2Sub(1f, Knocked_E0);
        body.Torque.X = Ps2Add(body.Torque.X, Ps2Mul(Ps2Mul(Ps2Mul(axis.X, strength), calm), 5f));
        body.Torque.Y = Ps2Add(body.Torque.Y, Ps2Mul(Ps2Mul(Ps2Mul(axis.Y, strength), calm), 5f));
        body.Torque.Z = Ps2Add(body.Torque.Z, Ps2Mul(Ps2Mul(Ps2Mul(axis.Z, strength), calm), 5f));
    }

    // 2026-12-14
    private void Drag_15A0C0()
    {
        float calm = Ps2Sub(1f, Knocked_E0);
        var body = Body!;
        var local = Rotate3_18E4B8(body.Inverse, new Vector4(body.Velocity, 1f));
        local.X = Ps2Mul(Ps2Mul(Ps2Mul(local.X, MathF.Abs(local.X)), -1.4f), calm);
        local.Y = Ps2Mul(Ps2Mul(Ps2Mul(local.Y, MathF.Abs(local.Y)), -1.5f), calm);
        local.Z = Ps2Mul(Ps2Mul(Ps2Mul(local.Z, MathF.Abs(local.Z)), -0.015f), calm);
        local = Rotate3_18E4B8(body.World, local);
        body.Force.X = Ps2Add(body.Force.X, Ps2Mul(local.X, 5f));
        body.Force.Y = Ps2Add(body.Force.Y, Ps2Mul(local.Y, 5f));
        body.Force.Z = Ps2Add(body.Force.Z, Ps2Mul(local.Z, 5f));
    }

    // 2026-12-14
    private void SpinDrag_15A208()
    {
        float calm = Ps2Sub(1f, Knocked_E0);
        var body = Body!;
        var local = Rotate3_18E4B8(body.Inverse, new Vector4(body.Spin, 1f));
        local.Y = Ps2Mul(Ps2Mul(local.Y, -4.2f), calm);
        local.Z = Ps2Mul(local.Z, -2.6f);
        local.X = Ps2Mul(local.X, -2.6f);
        local = Rotate3_18E4B8(body.World, local);
        body.Torque.X = Ps2Add(body.Torque.X, Ps2Mul(local.X, 5f));
        body.Torque.Y = Ps2Add(body.Torque.Y, Ps2Mul(local.Y, 5f));
        body.Torque.Z = Ps2Add(body.Torque.Z, Ps2Mul(local.Z, 5f));
    }

    // 2026-12-14
    private void Tow_15AE88()
    {
        bool pressed = 0.1f <= Owner.Circle;
        var towedBody = TowedAlive ? Owner.BodyOf?.Invoke(Towed!) : null;
        if (towedBody is not null)
        {
            var position = Body!.Position;
            var towedPosition = towedBody.Position;
            float x = Ps2Sub(position.X, towedPosition.X), y = Ps2Sub(position.Y, towedPosition.Y), z = Ps2Sub(position.Z, towedPosition.Z);
            if (2.6f < Ps2Sqrt(Ps2Add(Ps2Add(Ps2Mul(x, x), Ps2Mul(y, y)), Ps2Mul(z, z))))
            {
                Body!.Spring_28A198(towedPosition, Vector3.Zero, false, 2.6f, 50f, 5f);
                towedBody.Spring_28A198(position, Vector3.Zero, false, 2.6f, 50f, 5f);
            }
        }
        if (!pressed)
        {
            TowReady_E8 = true;
            return;
        }
        if (!TowReady_E8) return;
        if (towedBody is not null)
        {
            LetGo();
            TowReady_E8 = false;
            return;
        }
        var p = Body!.Position;
        var min = new Vector3(Ps2Sub(p.X, 3f), Ps2Sub(p.Y, 15f), Ps2Sub(p.Z, 3f));
        var max = new Vector3(Ps2Add(p.X, 3f), p.Y, Ps2Add(p.Z, 3f));
        object? found = null;
        float nearest = 1e30f;
        if (Owner.TowCandidates_1ECFC0?.Invoke(min, max) is { } candidates)
            foreach (var o in candidates)
            {
                if (Owner.PositionOf?.Invoke(o) is not { } at) continue;
                float dx = Ps2Sub(at.X, p.X), dz = Ps2Sub(at.Z, p.Z);
                float below = Ps2Sub(p.Y, at.Y);
                float distanceSquared = Ps2Add(Ps2Mul(dx, dx), Ps2Mul(dz, dz));
                if (0f < below && below < 12f && distanceSquared < nearest)
                {
                    nearest = distanceSquared;
                    found = o;
                }
            }
        if (found is null) return;
        Owner.WakeBody?.Invoke(found);
        Towed = found;
        TowReady_E8 = false;
    }

    // 2026-12-14
    public override void Destroy()
    {
        Towed = null;
        base.Destroy();
    }
}
