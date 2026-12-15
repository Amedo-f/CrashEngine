using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Character;

// Amedo 2026-09-30
public sealed partial class CharacterController
{
    public object? Pushed;
    public float PushDistance;
    public float SlideKickCooldown;
    public float SpinKickCooldown;
    public object? LimbTouched;
    public Vector3 LimbTouchPush;
    public Func<object, RigidBody?>? BodyOf;
    public Action<object>? WakeBody;
    private readonly List<object> _pushTouched = new();

    // 2026-12-08
    private Vector3 Center_13F8C8()
    {
        var position = SyncedPosition(); // 2026-12-13
        position.Y = GameMath.Ps2Add(position.Y, CenterOffset);
        return position;
    }

    private static bool IsSphere(RigidBody body) => !body.IsBox;

    private void Push_134810(float dt)
    {
        if (BodyOf is not { } bodyOf) return;
        const float HoldGap = 0.1f, LeastStick = 0.1f, SlideHitSeconds = 1f;
        SlideKickCooldown = GameMath.Ps2Sub(SlideKickCooldown, dt); // 2026-12-08
        if (SlideKickCooldown < 0f) SlideKickCooldown = 0f;
        SpinKickCooldown = GameMath.Ps2Sub(SpinKickCooldown, dt); // 2026-12-08
        if (SpinKickCooldown < 0f) SpinKickCooldown = 0f;
        _pushTouched.Clear();
        var solid = Collision.Solid_20; // Amedo 2026-12-08
        for (int index = 0; index < solid.Count_1200; index++) // Amedo 2026-12-08
        {
            var r = solid.Contacts_0[index]; // Amedo 2026-12-08
            if ((r.Kind_10 & ContactKind.Hull) == 0 || r.Instance_8 is not { } owner || bodyOf(owner) is null) continue; // 2026-12-08
            if ((r.Kind_10 & ContactKind.PushShared) != 0) _pushTouched.Add(owner); // 2026-12-08
        }
        if (!Carrying)
        {
            if (MotionState is 6 or 10)
            {
                if (Pushed is not null && SpinKickCooldown == 0f) SpinKick_133B18();
                Pushed = null;
            }
            else
            {
                if (Pushed is not null) Keep_133CE8();
                if (Pushed is null) Start_133FF0();
            }
            if (Pushed is { } pushed)
            {
                if (bodyOf(pushed) is not { } body) Pushed = null;
                else if (_pushTouched.Contains(pushed))
                    PushDistance = GameMath.Ps2Add(GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(GameMath.Ps2Sub(body.Position, Center_13F8C8()))), HoldGap); // 2026-12-08
                else if (LeastStick < GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(new Vector3(MoveX, 0f, MoveZ)))) PushDistance = GameMath.Ps2Sub(PushDistance, dt); // 2026-12-08
            }
            Force_134318();
        }
        for (int index = 0; index < solid.Count_1200; index++) // Amedo 2026-12-08
        {
            var r = solid.Contacts_0[index]; // Amedo 2026-12-08
            if ((r.Kind_10 & ContactKind.Hull) == 0 || r.Instance_8 is not { } owner || bodyOf(owner) is not { } body) continue; // 2026-12-08
            if ((r.Kind_10 & ContactKind.Marked) != 0 && Velocity.Y < 0f) Stand_133990(body); // 2026-12-08
            if ((r.Kind_10 & ContactKind.PushShared) == 0) continue; // 2026-12-08
            var push = new Vector3(r.Point_20.X, r.Point_20.Y, r.Point_20.Z); // 2026-12-08
            float across = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(push.X, push.X), GameMath.Ps2Mul(push.Z, push.Z))); // 2026-12-08
            if (MotionState is 8 or 12 && SlideKickCooldown == 0f && IsGrounded && MathF.Abs(push.Y) < GameMath.Ps2Add(across, across)) // 2026-12-08
            {
                SlideKick_133140(owner, body);
                SlideKickCooldown = SlideHitSeconds;
            }
            else Contact_133360(owner, body, push);
        }
        if (LimbTouched is { } limb && bodyOf(limb) is { } touched && !ReferenceEquals(limb, Pushed))
            Contact_133360(limb, touched, LimbTouchPush);
    }

    private void Start_133FF0()
    {
        foreach (var owner in _pushTouched)
        {
            if (ReferenceEquals(owner, StandingOn) || BodyOf!(owner) is not { } body) continue;
            if ((body.Flags & 0x60) == 0 || !IsGrounded) continue;
            // 2026-12-13
            var d = GameMath.Ps2Sub(body.Position, Center_13F8C8());
            var input = new Vector3(MoveX, 0f, MoveZ);
            var flat = new Vector3(d.X, 0f, d.Z);
            flat = GameMath.Ps2Mul(flat, GameMath.InverseLength(flat));
            if (!(0.1f < GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(input)))) continue;
            var m = PlaceMatrix();
            if (!(0.5f < GameMath.Ps2Dot(new Vector3(m.M31, m.M32, m.M33), flat))) continue;
            Pushed = owner;
            PushDistance = GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(d));
            WakeBody?.Invoke(owner);
        }
    }

    private void Keep_133CE8()
    {
        // 2026-12-13
        if (BodyOf!(Pushed!) is { } body
            && !(GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(body.Velocity)) < 0.2f && GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(Velocity)) < 0.2f)
            && IsGrounded)
        {
            var d = GameMath.Ps2Sub(body.Position, Center_13F8C8());
            d = GameMath.Ps2Mul(d, GameMath.InverseLength(d));
            var m = PlaceMatrix();
            if (0f < GameMath.Ps2Dot(d, new Vector3(m.M31, m.M32, m.M33)) && GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(d)) < 4f)
            {
                var input = new Vector3(MoveX, 0f, MoveZ);
                var flat = new Vector3(d.X, 0f, d.Z);
                flat = GameMath.Ps2Mul(flat, GameMath.InverseLength(flat));
                if (GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(input)) < 0.2f || -0.35f < GameMath.Ps2Dot(input, flat)) return;
            }
        }
        Pushed = null;
    }

    private void Force_134318()
    {
        bool look = Bones.Kind != 4;
        if (Pushed is not { } pushed)
        {
            if (look) Bones.Look.Push_15EE38(0f, 0f, 0f, false);
            return;
        }
        if (BodyOf!(pushed) is not { } body)
        {
            Pushed = null;
            return;
        }
        float r = IsSphere(body) ? body.Radius : 0.5f;
        // 2026-12-13
        var centre = Center_13F8C8();
        var m = PlaceMatrix();
        var fwd = new Vector3(m.M31, m.M32, m.M33);
        var target = GameMath.Ps2Add(centre, GameMath.Ps2Mul(fwd, (MotionFlagsHigh & 1u) != 0 ? GameMath.Ps2Add(r, 1.15f) : PushDistance));
        var dv = GameMath.Ps2Sub(target, body.Position);
        if (1.3f < GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(dv)))
        {
            Pushed = null;
            return;
        }
        var f = GameMath.Ps2Sub(GameMath.Ps2Mul(dv, 350f), GameMath.Ps2Mul(GameMath.Ps2Sub(body.Velocity, Velocity), 90f));
        float lateral = GameMath.Ps2Dot(dv, new Vector3(m.M11, m.M12, m.M13));
        float along = GameMath.Ps2Dot(dv, fwd);
        f.Y = 0f;
        if (80f < GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(f.X, f.X), GameMath.Ps2Mul(f.Z, f.Z))))
            f = GameMath.Ps2Mul(GameMath.Ps2Mul(f, GameMath.InverseLength(f)), 80f);
        if (r < 0.6f) f = GameMath.Ps2Mul(f, GameMath.Ps2Mul(r, 1.6666666f));
        body.AddForce_2918B0(f, Vector3.Zero);
        if (look) Bones.Look.Push_15EE38(lateral, along, r, true);
    }

    private void SpinKick_133B18()
    {
        if (BodyOf!(Pushed!) is not { } body) return;
        // 2026-12-13
        body.AngularMomentum = GameMath.Ps2Add(body.AngularMomentum, new Vector3(0f, -1f, 0f));
        body.Flags |= RigidBody.MomentumDirty;
        var m = PlaceMatrix();
        var fwd = new Vector3(m.M31, m.M32, m.M33);
        float k = GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Dot(fwd, Velocity), 0.6f), 15f);
        float flat = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(fwd.X, fwd.X), GameMath.Ps2Mul(fwd.Z, fwd.Z)));
        var j = new Vector3(GameMath.Ps2Mul(fwd.X, k), GameMath.Ps2Mul(GameMath.Ps2Add(fwd.Y, GameMath.Ps2Mul(flat, 0.1f)), k), GameMath.Ps2Mul(fwd.Z, k));
        var p = Center_13F8C8();
        p.Y = GameMath.Ps2Add(p.Y, 0.8f);
        body.ApplyImpulse_289CC0(j, GameMath.Transform3(body.Inverse, p));
        SpinKickCooldown = 0.8f;
    }

    private void SlideKick_133140(object owner, RigidBody body)
    {
        var c = Center_13F8C8();
        // 2026-12-13
        var local = GameMath.Transform3(body.Inverse, c);
        var d = new Vector3(GameMath.Ps2Sub(body.Position.X, c.X), 0f, GameMath.Ps2Sub(body.Position.Z, c.Z));
        d = GameMath.Ps2Mul(d, GameMath.InverseLength(d));
        float k = Crouch.SlideScale < 0f ? 0f : Crouch.SlideScale;
        if (1f < k) k = 1f;
        d = GameMath.Ps2Mul(d, 4f);
        body.ApplyImpulse_289CC0(GameMath.Ps2Mul(d, 1.2f), local);
        body.ApplyImpulse_289CC0(new Vector3(0f, GameMath.Ps2Mul(GameMath.Ps2Add(GameMath.Ps2Mul(k, 5.8f), 3.2f), 1.2f), 0f), Vector3.Zero);
        Crouch.Friction = 0f;
        if (ReferenceEquals(owner, Pushed)) Pushed = null;
    }

    private void Contact_133360(object owner, RigidBody body, Vector3 push)
    {
        // 2026-12-13
        if (!(GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(push.X, push.X), GameMath.Ps2Mul(push.Z, push.Z))) >= MathF.Abs(push.Y))) return;
        var p = Center_13F8C8();
        p.Y = GameMath.Ps2Add(p.Y, 0.8f);
        var local = GameMath.Transform3(body.Inverse, p);
        var dv = GameMath.Ps2Sub(Velocity, body.PointVelocityAt_289408(p));
        var f = GameMath.Ps2Mul(dv, 3.5f);
        if (!(GameMath.Ps2Dot(dv, ForwardAxis) >= 0f)) return;
        if (IsSphere(body))
        {
            var away = new Vector3(GameMath.Ps2Sub(p.X, body.Position.X), 0f, GameMath.Ps2Sub(p.Z, body.Position.Z));
            if (!(0.001f >= GameMath.Ps2Add(GameMath.Ps2Mul(away.X, away.X), GameMath.Ps2Mul(away.Z, away.Z))))
            {
                away = GameMath.Ps2Mul(away, GameMath.InverseLength(away));
                var along = new Vector3(Velocity.X, 0f, Velocity.Z);
                if (0.001f < GameMath.Ps2Add(GameMath.Ps2Mul(along.X, along.X), GameMath.Ps2Mul(along.Z, along.Z)))
                {
                    along = GameMath.Ps2Mul(along, GameMath.InverseLength(along));
                    if (0f < GameMath.Ps2Dot(away, along)) f = GameMath.Ps2Add(f, Vector3.Zero);
                }
            }
        }
        if (MotionState is 6 or 10)
        {
            if (SpinKickCooldown == 0f && !ReferenceEquals(owner, Pushed))
            {
                body.AngularMomentum = GameMath.Ps2Add(body.AngularMomentum, new Vector3(0f, -1f, 0f));
                body.Flags |= RigidBody.MomentumDirty;
                body.ApplyImpulse_289CC0(new Vector3(GameMath.Ps2Mul(f.X, 0.5f), 0f, GameMath.Ps2Mul(f.Z, 0.5f)), local);
                SpinKickCooldown = 0.8f;
            }
            f = GameMath.Ps2Mul(f, 1.4f);
        }
        body.AddForce_2918B0(f, local);
    }

    private void Stand_133990(RigidBody body)
    {
        bool sphere = IsSphere(body);
        var c = Center_13F8C8();
        // 2026-12-13
        var local = GameMath.Transform3(body.Inverse, c);
        if (!sphere) body.AddForce_2918B0(new Vector3(0f, -30f, 0f), local);
        else if (GameMath.Ps2Sub(Velocity.Y, body.PointVelocityAt_289408(c).Y) < 2f) body.AddForceAtPoint_289F08(new Vector3(0f, -30f, 0f), c);
        if (sphere || (Jump.Flags & 0x800000) == 0) return;
        body.ApplyImpulse_289CC0(new Vector3(GameMath.Ps2Mul(Velocity.X, 0.7f), Velocity.Y, GameMath.Ps2Mul(Velocity.Z, 0.7f)), local);
        Jump.Flags &= ~0x800000u;
    }
}
