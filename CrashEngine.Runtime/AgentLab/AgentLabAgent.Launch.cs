using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-30
public sealed partial class AgentLabAgent
{
    private bool _launched;

    private void Launch_24E358(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        if (CachedTemplate() is not { } bomb) return;
        ulong flags = Arg(39) | ((ulong)Arg(40) << 32);
        if ((AgentFlags & 0x80) != 0 && _hasLinkList && UnlinkInstance_196520(bomb, update: true) && _links.Count == 0) AgentFlags &= ~0x80u; // Amedo
        if ((flags & (1UL << 35)) != 0) bomb.AgentFlags &= ~0x100u;
        bomb._attachedTo = null;
        bomb.AgentFlags &= ~0x40u;
        if (bomb.ControllerType < 0) return; // 2026-12-18

        int space = (int)((flags >> 8) & 0xF);
        int participant = (int)((flags >> 12) & 0xFF), key = (int)((flags >> 20) & 0xFF);
        Vector3? offset = (flags & (1UL << 33)) != 0 ? new Vector3(F(1), F(2), F(3)) : null;
        var target = SourcePosition(participant, key, space, offset);
        if ((flags & (1UL << 34)) != 0) target = World.Rng.JitterVector_23C848(target, F(42), 1f, 1f, 1f); // Amedo

        var from = bomb.SyncedPlacePosition(); // 2026-12-18
        float dx = GameMath.Ps2Sub(target.X, from.X), dz = GameMath.Ps2Sub(target.Z, from.Z), dy = GameMath.Ps2Sub(target.Y, from.Y); // 2026-12-18
        float hd = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(dx, dx), GameMath.Ps2Mul(dz, dz))); // 2026-12-18
        float speed = RootController().FloatValueOf(Arg(41)); // 2026-12-18
        float t = GameMath.Ps2Div(hd, speed), k = GameMath.Ps2Div(speed, hd); // 2026-12-18
        float vy = GameMath.Ps2Div(GameMath.Ps2Add(dy, GameMath.Ps2Mul(GameMath.Ps2Mul(F(8), GameMath.Ps2Mul(t, 0.5f)), t)), t); // 2026-12-18
        var v = new Vector3(GameMath.Ps2Mul(dx, k), vy, GameMath.Ps2Mul(dz, k)); // 2026-12-18
        if ((flags & (1UL << 39)) != 0)
        {
            bomb._slot118 = AwakeSlot118();
            bomb._slot118?.SetAttachedTo_28(bomb); // 2026-12-18
        }
        Trace($"launch {bomb.Entity.Name} at {target} v {v}");
        bomb.Launch_2331F8(a.GetRange(5, Math.Max(0, a.Count - 5)), v, F(44), F(43));
    }

    // Amedo
    private void LaunchTimer_254160(PhysicsController ctrl, float time)
    {
        StorePlace_23D168(this);
        ctrl.TurnTime_C4 = time; // 2026-12-13
        ctrl.AirTime = 0f;
        ctrl.Flags |= PhysicsController.LaunchTimed;
    }

    // 2026-12-18
    private void Launch_2331F8(List<uint> block, Vector3 v, float spinY, float spinX)
    {
        ReleaseRigidBody_23DED8();
        _physics = new PhysicsController();
        _launched = true;
        ReleaseMotionBlock_23DDD0();
        ReleaseTrajectory_23DD80();
        _contactResponse = block;
        FollowMotionBlock_23DB78(block, ContextClock_197618()); // 2026-12-18: the original has it inline (0x2332F8..0x233350)
        AgentFlags |= 0x8000;
        var body = _physics.Body; // Amedo 2026-12-18: none yet (the original's +0xD4 is 0 here: its writes through it go to low memory, §87)
        body?.SetVelocity_2915D0(v);
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        var m = place.Matrix;
        if (((WArg(block, 27) >> 10) & 1) != 0)
        {
            var forward = new Vector4(m.M31, m.M32, m.M33, m.M34);
            float k = GameMath.InvLength_11C030(2.4999998e-09f, forward);
            m = GameMath.Along_185A40(new Vector3(GameMath.Ps2Mul(forward.X, k), GameMath.Ps2Mul(forward.Y, k), GameMath.Ps2Mul(forward.Z, k)));
            place.SyncRotation();
            if (place.TurnTo(PlaceTransform.AsVector(GameMath.MatrixToQuat_186900(m)))) PlaceMoved();
        }
        if (body is null) return; // Amedo 2026-12-18
        if (spinX != 0f) body.SetSpin_289528(GameMath.Ps2Mul(new Vector3(m.M11, m.M12, m.M13), spinX));
        else if (spinY != 0f) body.SetSpin_289528(GameMath.Ps2Mul(new Vector3(m.M21, m.M22, m.M23), spinY));
        if (_slot118 is { } owner) body.IgnoredContact = owner;
    }

    private void LaunchSelf_244B60(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        uint flags = Arg(5);
        Vector3 v;
        if ((flags & 0x100000) != 0) v = TurnedByPlace(new Vector4(F(1), F(2), F(3), F(4))); // 2026-12-13
        else
        {
            var p = SyncedPlacePosition(); // 2026-12-13
            Vector3? offset = (flags & 0x200000) != 0 ? new Vector3(F(1), F(2), F(3)) : null;
            var target = SourcePosition((int)((flags >> 4) & 0xFF), (int)((flags >> 12) & 0xFF), (int)(flags & 0xF), offset);
            float g = _physics?.Gravity ?? 0f;
            if ((flags & 0x800000) != 0) // Amedo 2026-10-05
            {
                float h = F(6), rise = GameMath.Ps2Sub(target.Y, p.Y); // 2026-12-13
                if ((flags & 0x1000000) != 0 && 0f < rise) h = GameMath.Ps2Add(rise, h); // 2026-12-13
                v = Apex_22C0E0(g, p, target, h);
            }
            else if ((flags & 0x400000) == 0)
            {
                World.Unimplemented("command", 193, "launch without a velocity rule (flags 0xC00000 clear)");
                return;
            }
            else v = Ballistic_22C210(g, p, target, F(6));
        }
        _prevVelocity = _velocity;
        _velocity = v;
        Trace($"launch self v {v}");
        Launch_2335D8(F(8), F(7), v);
    }

    // 2026-12-13
    private Vector3 TurnedByPlace(Vector4 v)
    {
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        var turned = GameMath.Rotate3_18E4B8(place.Matrix, v);
        return new Vector3(turned.X, turned.Y, turned.Z);
    }

    // 2026-12-13
    internal Vector3 SyncedPlacePosition() => SyncedPosition(Place);

    // 2026-12-13
    private static Vector3 SyncedPosition(PlaceTransform place)
    {
        place.SyncPosition();
        return new Vector3(place.Position.X, place.Position.Y, place.Position.Z);
    }

    // 2026-12-13
    private void ContinueColliderMotion_243F80(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        if (_physics is not { } ctrl) return;
        ctrl.Flags |= PhysicsController.Launched;
        uint flags = Arg(0);
        if ((flags & 1) != 0)
        {
            var place = Place;
            place.RotateAndTranslate_18AFA8();
            _prevVelocity = _velocity;
            _velocity = Vector3.Zero; // Amedo 2026-12-13
        }
        if ((flags & 4) != 0) ctrl.SetGrip_253AE8(F(6));
        if ((flags & 2) != 0) ctrl.SetDamping_253A88(F(5));
        if ((flags & 8) != 0) ctrl.SetB4_253A48(F(7));
        if ((flags & 0x10) == 0) return;
        ctrl.Flags |= PhysicsController.Bit57;
        ctrl.State &= ~PhysicsController.StateCounter;
    }

    private void ColliderLaunchNow_244538(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        if (_physics is not { } ctrl) return;
        ctrl.Flags |= PhysicsController.Launched;
        ulong flags = Arg(5) | ((ulong)Arg(6) << 32);
        Vector3 v = _velocity;
        var target = Vector3.Zero; // Amedo 2026-09-30
        if ((flags & 0x100000) != 0) v = TurnedByPlace(new Vector4(F(1), F(2), F(3), F(4))); // 2026-12-13
        else
        {
            var p = SyncedPlacePosition(); // 2026-12-13
            if ((flags & 0xFF000) is 0xFA000 or 0xEF000) RouteStepPosition_20AF58(ref target, true, F(11), F(12), F(13), 0f, 0f); // 2026-12-03
            else
            {
                Vector3? offset = (flags & 0x200000) != 0 ? new Vector3(F(1), F(2), F(3)) : null;
                target = SourcePosition((int)((flags >> 4) & 0xFF), (int)((flags >> 12) & 0xFF), (int)(flags & 0xF), offset);
            }
            if ((flags & 0x20000000) != 0)
            {
                float h = F(14);
                float rise = GameMath.Ps2Sub(target.Y, p.Y); // 2026-12-13
                if ((flags & 0x800000000) != 0 && 0f < rise) h = GameMath.Ps2Add(rise, h); // 2026-12-13
                v = Apex_22C0E0(ctrl.Gravity, p, target, h);
            }
            else if ((flags & 0x10000000) != 0) v = Ballistic_22C210(ctrl.Gravity, p, target, F(14));
            else World.Unimplemented("command", 72, "launch without a velocity rule (flags 0x30000000 clear)");
        }
        _prevVelocity = _velocity;
        _velocity = v;
        if ((flags & 0x1000000) != 0) ctrl.SetB4_253A48(F(9)); // 2026-12-13
        if ((flags & 0x800000) != 0) ctrl.SetGrip_253AE8(F(8)); // 2026-12-13
        if ((flags & 0x400000) != 0) ctrl.SetDamping_253A88(F(7)); // 2026-12-13
        if ((flags & 0x2000000) != 0) LaunchTimer_254160(ctrl, F(10)); // Amedo
        ctrl.SetState(0x4, (flags & 0x1000000000) != 0);
        if ((flags & 0x8000000) != 0)
        {
            ctrl.Flags |= PhysicsController.Bit57;
            ctrl.State &= ~PhysicsController.StateCounter;
        }
        ResetContacts_2541B8(ctrl); // Amedo
        Trace($"collider launch v {v} from {GamePosition} to {target} (g {ctrl.Gravity}, h {F(14)}, flags 0x{flags:X}, offset ({F(1)}, {F(2)}, {F(3)}), stored forward {(_storedSpace is { } sf ? new Vector3(sf.M31, sf.M32, sf.M33) : default)}, forward now {new Vector3(LocalMatrix.M31, LocalMatrix.M32, LocalMatrix.M33)})"); // Amedo
    }

    private static Vector3 Apex_22C0E0(float g, Vector3 p, Vector3 target, float h)
    {
        // Amedo 2026-11-21
        float g2 = GameMath.Ps2Add(g, g);
        float vy = GameMath.Ps2Sqrt(MathF.Abs(GameMath.Ps2Mul(g2, h)));
        float dy = GameMath.Ps2Sub(target.Y, p.Y);
        float dx = GameMath.Ps2Sub(target.X, p.X), dz = GameMath.Ps2Sub(target.Z, p.Z);
        float speed = GameMath.Ps2Div(GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(dx, dx), GameMath.Ps2Mul(dz, dz))), GameMath.Ps2Div(GameMath.Ps2Add(GameMath.Ps2Sqrt(MathF.Abs(GameMath.Ps2Mul(g2, GameMath.Ps2Sub(h, dy)))), vy), g));
        float inv = GameMath.InverseLength(new Vector3(dx, 0f, dz));
        return new Vector3(GameMath.Ps2Mul(GameMath.Ps2Mul(dx, inv), speed), vy, GameMath.Ps2Mul(GameMath.Ps2Mul(dz, inv), speed));
    }

    private static Vector3 Ballistic_22C210(float g, Vector3 p, Vector3 target, float t)
    {
        // Amedo 2026-11-21
        float dx = GameMath.Ps2Sub(target.X, p.X), dz = GameMath.Ps2Sub(target.Z, p.Z);
        float hd = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(dx, dx), GameMath.Ps2Mul(dz, dz)));
        float vy = GameMath.Ps2Div(GameMath.Ps2Add(GameMath.Ps2Sub(target.Y, p.Y), GameMath.Ps2Mul(GameMath.Ps2Mul(g, GameMath.Ps2Mul(t, 0.5f)), t)), t);
        if (MathF.Abs(hd) <= 5e-5f) return new Vector3(0f, vy, 0f);
        float k = GameMath.Ps2Div(GameMath.Ps2Div(hd, t), hd);
        return new Vector3(GameMath.Ps2Mul(dx, k), vy, GameMath.Ps2Mul(dz, k));
    }

    // 2026-12-18
    private void Launch_2335D8(float spinY, float spinX, Vector3 v)
    {
        if (_physics?.Body is not { } body) return; // Amedo
        body.ClearForces_2913E8();
        body.SetVelocity_2915D0(v);
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        var m = place.Matrix;
        if (spinX != 0f) body.SetSpin_289528(GameMath.Ps2Mul(new Vector3(m.M11, m.M12, m.M13), spinX));
        else if (spinY != 0f) body.SetSpin_289528(GameMath.Ps2Mul(new Vector3(m.M21, m.M22, m.M23), spinY));
    }

    private void Projectile_23B3E0(WobbleState w)
    {
        if (_physics?.Body is not { } body) return;
        var r = w.Args;
        if ((body.Flags & RigidBody.TouchB) == 0)
        {
            if ((body.Flags & RigidBody.TouchA) == 0)
            {
                var place = Place; // 2026-12-13
                place.RotateAndTranslate_18AFA8(); // 2026-12-13
                var m = place.Matrix; // 2026-12-13
                float k = GameMath.InvLength_11C030(2.4999998e-09f, m.M31, m.M32, m.M33); // 2026-12-13
                body.SetOrientation_291588(GameMath.Along_185A40(new Vector3(GameMath.Ps2Mul(m.M31, k), GameMath.Ps2Mul(m.M32, k), GameMath.Ps2Mul(m.M33, k)))); // 2026-12-13
            }
            else
            {
                if (_ref28 is { } partner) partner._ref28 = null; // Amedo
                if (0f < WFloat(r, 15))
                {
                    _launched = false;
                    HoldWithAttachments_2403D8(w, WFloat(r, 15)); // 2026-12-04
                }
            }
            return;
        }
        var other = body.LastContact;
        _launched = false;
        var owner = AwakeSlot118();
        float grip; // Amedo
        if (0f < WFloat(r, 16) && owner is not null && ReferenceEquals(owner, other)) grip = WFloat(r, 16);
        else if (other is not null && 0f < WFloat(r, 15)) grip = WFloat(r, 15);
        else return;
        if (other is not AgentLabAgent touched) return; // Amedo
        GrabTouched_2402E8(w, touched, grip);
        var ctrl = _physics!; // Amedo
        ctrl.SetB8(3f);
        if (ctrl.Body is { } sized) SetMassAndSize_2462F8(ctrl, sized, 3f);
        ctrl.SetDamping_253A88(0.03f); // 2026-12-13
        ctrl.SetBounce_253AB8(0.01f); // 2026-12-13
    }

    // 2026-12-04
    private void HoldWithAttachments_2403D8(WobbleState w, float length)
    {
        AttachmentsOf_196E20();
        HoldInPlace_1961C8(length, WFloat(w.Args, 9));
    }

    // Amedo
    private void GrabTouched_2402E8(WobbleState w, AgentLabAgent other, float length)
    {
        _launched = false;
        uint bits = WArg(w.Args, 27);
        float stiffness = WFloat(w.Args, 9);
        bool holdsOther = ((bits >> 11) & 1) != 0 || (((bits >> 12) & 1) != 0 && ReferenceEquals(other, AwakeSlot118()));
        Trace($"grab {(holdsOther ? $"holds {other.Entity.Name}" : $"held by {other.Entity.Name}")} on a spring (length {length}, stiffness {stiffness}) (0x2402E8)");
        if (holdsOther)
        {
            AttachmentsOf_196E20();
            HoldOnSpring_196130(other, length, stiffness);
            return;
        }
        other.AttachmentsOf_196E20();
        other.HoldOnSpring_196130(this, length, stiffness);
    }
}
