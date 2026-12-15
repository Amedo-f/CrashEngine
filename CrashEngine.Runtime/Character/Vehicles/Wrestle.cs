using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Character.Vehicles;

// Amedo
public sealed class Wrestle : Vehicle
{
    private const float Eps = 2.4999998e-09f; // 2026-12-14
    private static readonly float[] RestTimes_2F35B8 = [3.5f, 3.5f, 3.5f, 3.5f, 3.5f, 4f]; // 2026-12-14
    private static readonly float[] StruggleTimes_2F35D0 = [2.2f, 3.4f, 5.5f, 3.5f, 2f, 1f]; // 2026-12-14

    public object? Creature { get; }
    public int State_E0; // 2026-12-14
    public int Tactic_E4; // 2026-12-14
    public float Radius_E8; // 2026-12-14
    public float Timer_F0, Timer2_F4; // 2026-12-14
    public Vector4 Heading_100; // 2026-12-14
    public int Unused_110; // 2026-12-14
    public Vector3 LastVelocity_120; // 2026-12-14
    public Vector4 WobbleAxis_130; // 2026-12-14
    public float Wobble_140; // 2026-12-14
    public Vector4 Home_150; // 2026-12-14
    public Vector4 UpProbe_160, DownProbe_170; // 2026-12-14
    public Matrix4x4 Squash_180 = Matrix4x4.Identity; // 2026-12-14
    public Vector4 SquashOffset_1C0; // 2026-12-14
    public float WobblePhase_1D0; // 2026-12-14
    public Vector4 PinPosition_1E0; // 2026-12-14
    public Quaternion PinFrom_1F0 = Quaternion.Identity, PinTo_200 = Quaternion.Identity; // 2026-12-14
    public Vector4 CrashPush_210, CreaturePushVector_220; // 2026-12-14
    public float StruggleX_230, StruggleZ_234; // 2026-12-14
    public bool Struggling_238; // 2026-12-14
    public int Level_23C; // 2026-12-14
    public float StruggleTime_240; // 2026-12-14

    public Wrestle(CharacterController owner, object? creature) : base(owner, null, true)
    {
        Creature = creature;
        Start_154AB8();
    }

    public override int Kind => Vehicle.Wrestle;
    public override bool AllowsLook => false; // 2026-12-14
    public RigidBody? Body => Owner.Body5;

    private static Vector4 ScaledXyz(in Vector4 v, float k) => new(Ps2Mul(v.X, k), Ps2Mul(v.Y, k), Ps2Mul(v.Z, k), v.W); // 2026-12-14

    // 2026-12-14
    public override void SetVelocity(Vector3 velocity)
    {
        if (Body is not { } body) return; // Amedo
        float inverse = InvLength_11C030(Eps, velocity.X, velocity.Y, velocity.Z);
        var scaled = new Vector3(Ps2Mul(Ps2Mul(velocity.X, inverse), 32f), Ps2Mul(Ps2Mul(velocity.Y, inverse), 32f), Ps2Mul(Ps2Mul(velocity.Z, inverse), 32f));
        body.SetVelocity_2915D0(Vector3.Zero);
        body.ApplyImpulse_289CC0(Vector3.Zero, scaled);
    }

    // 2026-12-14
    public float Gauge_161228()
    {
        switch (State_E0)
        {
            case 1:
            {
                float t = Ps2Mul(Timer_F0, BitConverter.Int32BitsToSingle(0x3F169696));
                if (t < 0f) t = 0f;
                else if (1f < t) t = 1f;
                return Ps2Add(Ps2Mul(t, 0.5f), 0.5f);
            }
            case 2:
            {
                float t = Ps2Mul(Timer_F0, BitConverter.Int32BitsToSingle(0x3F2AAAAB));
                if (t < 0f) t = 0f;
                else if (1f < t) t = 1f;
                return Ps2Sub(0.5f, Ps2Mul(t, 0.5f));
            }
            case 3: return 1f;
            case 4: return 0f;
            default: return 0.5f;
        }
    }

    // 2026-12-14
    private void Start_154AB8()
    {
        var place = Owner.GameMatrix;
        State_E0 = 0;
        Tactic_E4 = 0;
        Heading_100 = new Vector4(place.M31, place.M32, place.M33, place.M34);
        Radius_E8 = 0.8f;
        Unused_110 = 0;
        UpProbe_160 = new Vector4(-1.1f, 1f, 0.4f, 1f);
        UpProbe_160 = ScaledXyz(UpProbe_160, InvLength_11C030(Eps, UpProbe_160));
        DownProbe_170 = new Vector4(1.1f, -1f, -0.4f, 1f);
        DownProbe_170 = ScaledXyz(DownProbe_170, InvLength_11C030(Eps, DownProbe_170));
        Start_14EF90();
        var body = Body!;
        Radius_E8 = 0.8f;
        body.SetBoxInertia_289630(1f, 2.5f, 2.5f, 2.5f);
        body.IsEllipsoid = false;
        body.Radius = Radius_E8;
        body.Bounce = 0.35f;
        body.BounceK = 36f;
        body.Grip = 1.5f;
        body.Twist = 0.5f;
        body.Roll = 0.07f;
        body.Flags2 &= ~RigidBody.SyncTransform;
        body.Contact = Contact_161520;
        body.Substeps = 3;
        body.SetCacheMask_291C10(0x10); // 2026-12-13
        body.Decel = 0f;
        body.Damping = 0f;
        if (Creature is { } creature) Owner.ClearInstanceFlags?.Invoke(creature, 0x10);
        LastVelocity_120 = body.Velocity;
        WobbleAxis_130 = new Vector4(0f, 0f, 0f, 1f);
        Squash_180 = Matrix4x4.Identity;
        Wobble_140 = 0f;
        SquashOffset_1C0 = new Vector4(0f, 0f, 0f, 1f);
        WobblePhase_1D0 = 0f;
        Home_150 = new Vector4(place.M41, place.M42, place.M43, place.M44);
        Timer_F0 = 0f;
        Timer2_F4 = 0f;
        CrashPush_210 = new Vector4(0f, 0f, 0f, 1f);
        CreaturePushVector_220 = new Vector4(0f, 0f, 0f, 1f);
        StruggleTime_240 = 0f;
        Struggling_238 = false;
        StruggleX_230 = 0f;
        StruggleZ_234 = 0f;
        Level_23C = 0;
    }

    private void Contact_161520(CollisionWorld.Triangle tri) => Owner.SurfaceMessage_140958(Owner.CollisionWorld.SurfaceAt(tri.Surface));

    public override bool UpdateFrames() => Place_1552B0(); // 2026-12-10

    // 2026-12-14
    private bool Place_1552B0()
    {
        if (Body is not { } body) return true; // Amedo
        OtherMatrix_90 = Mul_18E5A0(Squash_180, body.World);
        MoveMatrix(ref OtherMatrix_90, SquashOffset_1C0);
        AgentMatrix_50 = Mul_18E5A0(Squash_180, body.World);
        MoveMatrix(ref AgentMatrix_50, SquashOffset_1C0);
        var w = body.World;
        float fx = Heading_100.X, fz = Heading_100.Z;
        float inverse = InvLength_11C030(Eps, fx, 0f, fz);
        fx = Ps2Mul(fx, inverse);
        float fy = Ps2Mul(0f, inverse);
        fz = Ps2Mul(fz, inverse);
        float sx = fz;
        float sy = Ps2Sub(Ps2Mul(0f, fx), Ps2Mul(0f, fz));
        float sz = Ps2Sub(Ps2Mul(0f, fy), Ps2Mul(1f, fx));
        inverse = InvLength_11C030(Eps, sx, sy, sz);
        Frame = new Matrix4x4(Ps2Mul(sx, inverse), Ps2Mul(sy, inverse), Ps2Mul(sz, inverse), 0f,
                              0f, 1f, 0f, 0f,
                              fx, fy, fz, 0f,
                              w.M41, Ps2Add(w.M42, Ps2Sub(0.05f, Radius_E8)), w.M43, w.M44);
        return true;
    }

    // 2026-12-14
    protected override void PlaceOther(in Matrix4x4 m)
    {
        if (Creature is { } creature) Owner.SetNodeOf?.Invoke(creature, m);
    }

    public override void Step(float dt) => Frame_154FF0(dt);

    // 2026-12-14
    private void Frame_154FF0(float seconds)
    {
        CrashPush_210 = new Vector4(0f, 0f, 0f, 1f);
        CreaturePushVector_220 = new Vector4(0f, 0f, 0f, 1f);
        if (State_E0 is 3 or 4) PinnedFrame_153C90();
        else RollFrame_153B58(seconds);
        StepTactic_154890();
        StepState_153D60();
        Timer_F0 = Ps2Add(Timer_F0, seconds);
        Timer2_F4 = Ps2Add(Timer2_F4, seconds);
        float crash = Ps2Dot(Xyz(CrashPush_210), Xyz(CrashPush_210));
        float creature = Ps2Dot(Xyz(CreaturePushVector_220), Xyz(CreaturePushVector_220));
        float struggle = 0f;
        if (1e-4f < crash && 1e-4f < creature)
        {
            if (1f < crash) CrashPush_210 = ScaledXyz(CrashPush_210, InvLength_11C030(Eps, CrashPush_210));
            if (1f < creature) CreaturePushVector_220 = ScaledXyz(CreaturePushVector_220, InvLength_11C030(Eps, CreaturePushVector_220));
            float d = Ps2Dot(Xyz(CrashPush_210), Xyz(CreaturePushVector_220));
            if (d <= 0f) struggle = -d;
        }
        Owner.TrailLevel?.Invoke(struggle);
        PlaceRiders(matrixToQuat: true); // 2026-12-15
    }

    // 2026-12-14
    private void RollFrame_153B58(float seconds)
    {
        var body = Body!;
        bool touching = (body.Flags & (RigidBody.TouchB | RigidBody.TouchA)) != 0;
        AddGravity(body);
        StickPush_153268(touching);
        Drag_153600();
        SpinDrag_153718();
        Wobble_153800(seconds);
        if (body.Velocity.Y < -40f) Owner.TriggerSelf(0xB); // 2026-12-04
    }

    // 2026-12-14
    private void PinnedFrame_153C90()
    {
        float t = Ps2Mul(Timer_F0, BitConverter.Int32BitsToSingle(0x3FB6DB6E));
        if (1f < t) t = 1f;
        float eased = Ps2Sub(Ps2Mul(t, Ps2Mul(t, 3f)), Ps2Mul(Ps2Mul(Ps2Add(t, t), t), t));
        var matrix = QuatToMatrix_18E620(Slerp_187100(eased, PinFrom_1F0, PinTo_200));
        matrix.M41 = PinPosition_1E0.X; matrix.M42 = PinPosition_1E0.Y; matrix.M43 = PinPosition_1E0.Z; matrix.M44 = PinPosition_1E0.W;
        Body!.SetMatrix_291460(matrix);
        UpdateFrames();
    }

    // 2026-12-14
    private void StickPush_153268(bool touching)
    {
        var body = Body!;
        float sx = Owner.MoveX, sy = 0f, sz = Owner.MoveZ;
        if (!touching)
        {
            float mass = body.Mass;
            body.Force.X = Ps2Add(body.Force.X, Ps2Mul(Ps2Mul(sx, 8f), mass));
            body.Force.Y = Ps2Add(body.Force.Y, Ps2Mul(sy, mass));
            body.Force.Z = Ps2Add(body.Force.Z, Ps2Mul(Ps2Mul(sz, 8f), mass));
            return;
        }
        var stick = new Vector3(sx, sy, sz);
        var p = body.Position;
        var point = new Vector3(Ps2Add(p.X, Ps2Add(sx, sx)), Ps2Add(p.Y, sy), Ps2Add(p.Z, Ps2Add(sz, sz)));
        float fy = -Ps2Mul(Ps2Sqrt(Ps2Dot(stick, stick)), 10f);
        CrashPush_210 = new Vector4(stick, 1f);
        var v = body.Velocity;
        float inverse = InvLength_11C030(Eps, v.X, 0f, v.Z);
        var heading = new Vector3(Ps2Mul(v.X, inverse), Ps2Mul(0f, inverse), Ps2Mul(v.Z, inverse));
        float against = Ps2Mul(Ps2Sub(1f, Ps2Dot(stick, heading)), 0.5f);
        if (against < 0f) against = 0f;
        if (1f < against) against = 1f;
        float strength = Ps2Add(Ps2Mul(against, 0.5f), 1f);
        body.AddForceAtPoint_289F08(new Vector3(Ps2Mul(0f, strength), Ps2Mul(fy, strength), Ps2Mul(0f, strength)), point);
    }

    // 2026-12-14
    private void CreaturePush_1534F8(in Vector4 d)
    {
        var body = Body!;
        CreaturePushVector_220 = d;
        var push = Xyz(d);
        var p = body.Position;
        float fy = -Ps2Mul(Ps2Sqrt(Ps2Dot(push, push)), 10f);
        var point = new Vector3(Ps2Add(p.X, Ps2Add(d.X, d.X)), Ps2Add(p.Y, Ps2Add(d.Y, d.Y)), Ps2Add(p.Z, Ps2Add(d.Z, d.Z)));
        body.AddForceAtPoint_289F08(new Vector3(0f, fy, 0f), point);
    }

    // 2026-12-14
    private void Drag_153600()
    {
        var body = Body!;
        var v = body.Velocity;
        float speed = Ps2Sqrt(Ps2Dot(v, v));
        float excess = 0f;
        if (!(speed < 0.09f)) excess = Ps2Sub(speed, 0.09f);
        float share = Ps2Mul(excess, -0.005f);
        float mass = body.Mass;
        body.Force.X = Ps2Add(body.Force.X, Ps2Mul(Ps2Mul(v.X, share), mass));
        body.Force.Y = Ps2Add(body.Force.Y, Ps2Mul(Ps2Mul(v.Y, share), mass));
        body.Force.Z = Ps2Add(body.Force.Z, Ps2Mul(Ps2Mul(v.Z, share), mass));
    }

    // 2026-12-14
    private void SpinDrag_153718()
    {
        var body = Body!;
        var w = body.Spin;
        float speed = Ps2Sqrt(Ps2Dot(w, w));
        float excess = 0f;
        if (!(speed < 0.09f)) excess = Ps2Sub(speed, 0.09f);
        float share = Ps2Mul(excess, -0.0025f);
        body.Torque.X = Ps2Add(body.Torque.X, Ps2Mul(w.X, share));
        body.Torque.Y = Ps2Add(body.Torque.Y, Ps2Mul(w.Y, share));
        body.Torque.Z = Ps2Add(body.Torque.Z, Ps2Mul(w.Z, share));
    }

    // 2026-12-14
    private void Wobble_153800(float seconds)
    {
        var body = Body!;
        Squash_180 = Matrix4x4.Identity;
        var v = body.Velocity;
        var change = new Vector3(Ps2Sub(v.X, LastVelocity_120.X), Ps2Sub(v.Y, LastVelocity_120.Y), Ps2Sub(v.Z, LastVelocity_120.Z));
        float knock = Ps2Sqrt(Ps2Dot(change, change));
        LastVelocity_120 = v;
        if (43f < knock)
            WobbleAxis_130 = Rotate3_18E4B8(body.Inverse, new Vector4(Ps2Mul(change, InvLength_11C030(Eps, change.X, change.Y, change.Z)), 1f));
        else if (15f < knock && Wobble_140 < knock)
        {
            Wobble_140 = Ps2Mul(knock, 0.016666668f);
            if (0.5f < Wobble_140) Wobble_140 = 0.5f;
            else if (Wobble_140 < -0.5f) Wobble_140 = -0.5f;
            WobbleAxis_130 = Rotate3_18E4B8(body.Inverse, new Vector4(Ps2Mul(change, InvLength_11C030(Eps, change.X, change.Y, change.Z)), 1f));
            float strength = MathF.Abs(Wobble_140);
            Owner.CameraImpulse?.Invoke(Ps2Add(strength, strength), 0.01f, body.Position);
            WobblePhase_1D0 = 0f;
        }
        if (Wobble_140 == 0f) return;
        float squeeze = Ps2Mul(Wobble_140, Cos_18B8E8(FromValue_11BFA0(WobblePhase_1D0, 0)));
        WobblePhase_1D0 = Ps2Add(WobblePhase_1D0, Ps2Mul(seconds, 21f));
        Wobble_140 = Ps2Mul(Wobble_140, Ps2Sub(1f, Ps2Mul(seconds, 1.5f)));
        Squash_180 = ScaledAlong(Squash_180, WobbleAxis_130, squeeze, false, 1f);
        SquashOffset_1C0 = new Vector4(0f, 0f, 0f, 1f);
    }

    // 2026-12-14
    private void StepState_153D60()
    {
        float y = Rotate3_18E4B8(Body!.World, UpProbe_160).Y;
        switch (State_E0)
        {
            case 0:
                if (0.68f < y)
                {
                    Timer_F0 = 0f;
                    State_E0 = 1;
                }
                else if (y < -0.68f)
                {
                    Timer_F0 = 0f;
                    State_E0 = 2;
                }
                return;
            case 1:
                if (y < 0.58f)
                {
                    Timer_F0 = 0f;
                    State_E0 = 0;
                    return;
                }
                if (!(1.7f < Timer_F0)) return;
                Owner.Trigger(0x67);
                Timer_F0 = 0f;
                State_E0 = 3;
                StartPin_154DE0(new Vector4(0f, 1f, 0f, 1f));
                return;
            case 2:
                if (-0.58f < y)
                {
                    Timer_F0 = 0f;
                    State_E0 = 0;
                    return;
                }
                if (!(1.5f < Timer_F0)) return;
                Owner.Trigger(0x69);
                Timer_F0 = 0f;
                State_E0 = 4;
                StartPin_154DE0(new Vector4(0f, -1f, 0f, 1f));
                return;
            case 3:
            case 4:
                if (4f < Timer_F0)
                {
                    Timer_F0 = 0f;
                    State_E0 = 0;
                }
                return;
        }
    }

    // 2026-12-14
    private void StartPin_154DE0(in Vector4 dir)
    {
        var place = Owner.GameMatrix;
        PinPosition_1E0 = new Vector4(place.M41, place.M42, place.M43, place.M44);
        PinFrom_1F0 = MatrixToQuat_186900(place);
        var up = Rotate3_18E4B8(place, new Vector4(0f, 1f, 0f, 1f));
        var axis = new Vector3(Ps2Sub(Ps2Mul(up.Y, dir.Z), Ps2Mul(up.Z, dir.Y)), Ps2Sub(Ps2Mul(up.Z, dir.X), Ps2Mul(up.X, dir.Z)),
                               Ps2Sub(Ps2Mul(up.X, dir.Y), Ps2Mul(up.Y, dir.X)));
        if (!(5e-5f < Ps2Dot(axis, axis)))
        {
            PinTo_200 = PinFrom_1F0;
            return;
        }
        float inverse = InvLength_11C030(Eps, axis.X, axis.Y, axis.Z);
        float cosine = Ps2Dot(Xyz(up), Xyz(dir));
        axis = Ps2Mul(axis, inverse);
        PinTo_200 = Mul_18D558(AxisAngle_18D798(axis, Acos_18B738(cosine)), PinFrom_1F0);
    }

    // 2026-12-14
    private void StepTactic_154890()
    {
        if (State_E0 is 3 or 4) return;
        if (Level_23C == 5) Tactic_E4 = 4;
        switch (Tactic_E4)
        {
            case 0:
                Tactic_E4 = 3;
                return;
            case 1:
                HeadHome_153F60();
                return;
            case 2:
            {
                var v = Body!.Velocity;
                var d = new Vector4(Ps2Sub(Home_150.X, v.X), Ps2Sub(Home_150.Y, v.Y), Ps2Sub(Home_150.Z, v.Z), 1f);
                if (2f < Ps2Sqrt(Ps2Dot(Xyz(d), Xyz(d))))
                {
                    d = ScaledXyz(d, InvLength_11C030(Eps, d));
                    d = new Vector4(Ps2Add(d.X, d.X), Ps2Add(d.Y, d.Y), Ps2Add(d.Z, d.Z), d.W);
                }
                CreaturePush_1534F8(d);
                if (1.5f < Timer2_F4) Tactic_E4 = 0;
                return;
            }
            case 3:
                Struggle_1541D8();
                return;
            case 4:
                PressDown_1544E8();
                return;
        }
    }

    // 2026-12-14
    private void HeadHome_153F60()
    {
        var body = Body!;
        var w = body.Spin;
        if (30f < Ps2Sqrt(Ps2Dot(w, w)))
        {
            Tactic_E4 = 0;
            return;
        }
        var p = body.Position;
        var flat = new Vector3(Ps2Sub(Home_150.X, p.X), 0f, Ps2Sub(Home_150.Z, p.Z));
        var toward = Ps2Mul(flat, InvLength_11C030(Eps, flat.X, flat.Y, flat.Z));
        var v = body.Velocity;
        var push = new Vector4(Ps2Sub(Ps2Mul(toward.X, 6f), v.X), Ps2Sub(Ps2Mul(toward.Y, 6f), v.Y), Ps2Sub(Ps2Mul(toward.Z, 6f), v.Z), 1f);
        if (2f < Ps2Sqrt(Ps2Dot(Xyz(push), Xyz(push))))
        {
            push = ScaledXyz(push, InvLength_11C030(Eps, push));
            push = new Vector4(Ps2Add(push.X, push.X), Ps2Add(push.Y, push.Y), Ps2Add(push.Z, push.Z), push.W);
        }
        CreaturePush_1534F8(push);
        if (Ps2Sqrt(Ps2Dot(flat, flat)) < 6f) Tactic_E4 = 0;
    }

    // 2026-12-14
    private bool FarFromHome()
    {
        var p = Body!.Position;
        float dx = Ps2Sub(Home_150.X, p.X), dz = Ps2Sub(Home_150.Z, p.Z);
        if (!(9f < Ps2Sqrt(Ps2Add(Ps2Mul(dx, dx), Ps2Mul(dz, dz))))) return false;
        Tactic_E4 = 1;
        return true;
    }

    // 2026-12-14
    private void Struggle_1541D8()
    {
        var up = Rotate3_18E4B8(Body!.World, UpProbe_160);
        int odds = 60 - Trunc(Ps2Mul(Ps2Mul(up.Y, up.Y), 40f));
        if (!Struggling_238)
        {
            if (Owner.Rng.GetRandom_18C018(odds) == 0)
            {
                float lo, hi;
                if (Struggling_238)
                {
                    lo = 0.25f;
                    hi = 0.35f;
                }
                else if (Level_23C < 5)
                {
                    lo = 0.5f;
                    hi = 0.8f;
                }
                else
                {
                    lo = 0.75f;
                    hi = 1.05f;
                }
                float r;
                do
                {
                    StruggleX_230 = Owner.Rng.GetRandFloat__18C130(1f);
                    float z = Owner.Rng.GetRandFloat__18C130(1f);
                    r = Ps2Add(Ps2Mul(StruggleX_230, StruggleX_230), Ps2Mul(z, z));
                    StruggleZ_234 = z;
                }
                while (r < lo || hi < r);
            }
            if (RestTimes_2F35B8[Level_23C] < Timer2_F4)
            {
                int level = Level_23C + 1;
                Struggling_238 = true;
                Timer2_F4 = 0f;
                StruggleTime_240 = StruggleTimes_2F35D0[Level_23C];
                Level_23C = level < 6 ? level : 5;
                StruggleX_230 = 0f;
                StruggleZ_234 = 0f;
            }
        }
        else if (StruggleTime_240 < Timer2_F4)
        {
            Struggling_238 = false;
            Timer2_F4 = 0f;
        }
        CreaturePush_1534F8(new Vector4(StruggleX_230, 0f, StruggleZ_234, 1f));
        if (FarFromHome()) return;
        if (0.707f < Rotate3_18E4B8(Body!.World, DownProbe_170).Y) Tactic_E4 = 4;
    }

    // 2026-12-14
    private void PressDown_1544E8()
    {
        var body = Body!;
        var up = Rotate3_18E4B8(body.World, UpProbe_160);
        _ = Acos_18B738(Ps2Add(Ps2Add(Ps2Mul(up.X, 0f), Ps2Mul(up.Y, -1f)), Ps2Mul(up.Z, 0f))); // 2026-12-15
        float tilt = Ps2Sqrt(Ps2Dot(Xyz(up), Xyz(up)));
        var side = new Vector3(up.X, 0f, up.Z);
        side = Ps2Mul(side, InvLength_11C030(Eps, side.X, side.Y, side.Z));
        float reach = Ps2Add(Ps2Mul(tilt, 5f), 2f);
        float most = Ps2Add(Ps2Mul(Timer2_F4, 0.3f), 0.4f);
        var v = body.Velocity;
        var push = new Vector4(Ps2Mul(Ps2Sub(Ps2Mul(side.X, reach), v.X), 0.25f), Ps2Mul(Ps2Sub(Ps2Mul(side.Y, reach), v.Y), 0.25f),
                               Ps2Mul(Ps2Sub(Ps2Mul(side.Z, reach), v.Z), 0.25f), 1f);
        float pushed = Ps2Sqrt(Ps2Dot(Xyz(push), Xyz(push)));
        if (1.3f < most) most = 1.3f;
        if (most < pushed) push = ScaledXyz(ScaledXyz(push, InvLength_11C030(Eps, push)), most);
        CreaturePush_1534F8(push);
        if (FarFromHome()) return;
        float down = Rotate3_18E4B8(Body!.World, DownProbe_170).Y;
        if (2.4f < Timer2_F4 || down < -0.707f) Tactic_E4 = 0;
    }

    // 2026-12-10
    private bool CanChangeChunk_1614B0(bool linkLoaded, in Matrix4x4 obj)
    {
        if (!linkLoaded) return false;
        LastVelocity_120 = TransformVector3ThroughLink_1E9A60(LastVelocity_120, 0f, obj, false); // 2026-12-14
        return true;
    }

    // 2026-12-10
    public override void Transfer(Matrix4x4 obj) => CanChangeChunk_1614B0(true, obj);

    // 2026-12-10
    public override void RefuseUnloadedCrossing() => CanChangeChunk_1614B0(false, Matrix4x4.Identity);

    // 2026-12-14
    public override void Destroy()
    {
        if (Creature is { } creature) Owner.SetInstanceFlags?.Invoke(creature, 0x10);
        if (Body is { } body) body.Contact = null;
        base.Destroy();
    }
}
