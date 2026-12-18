using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Character.Vehicles;

// Amedo 2026-09-29
public sealed class RollerBrawl : Vehicle
{
    public int State_E0; // 2026-12-14
    public float Radius_E8; // 2026-12-14
    public float SnowScale_EC; // 2026-12-14
    public float Snow_F0; // 2026-12-14
    public bool OnSticky_F4; // 2026-12-14
    public Vector4 Heading_100; // 2026-12-14
    public uint Unused_110; // 2026-12-15
    public Vector3 LastVelocity_120; // 2026-12-14
    public Vector4 WobbleAxis_130; // 2026-12-14
    public float Wobble_140; // 2026-12-14
    public Matrix4x4 Squash_150 = Matrix4x4.Identity; // 2026-12-14
    public Vector4 SquashOffset_190; // 2026-12-14
    public float WobblePhase_1A0; // 2026-12-14
    public float StateTime_1A4; // 2026-12-14
    public float MeltTime_1A8; // 2026-12-14
    public Vector4 StopPosition_1B0; // 2026-12-14
    public Quaternion StopRotation_1C0 = Quaternion.Identity; // 2026-12-14
    public Quaternion UprightRotation_1D0 = Quaternion.Identity; // 2026-12-14
    public readonly SkidMark Marks1 = new(), Marks2 = new();

    public RollerBrawl(CharacterController owner, CharacterController? other) : base(owner, other, true)
    {
        Start_152B68();
        Owner.SkidMarks?.Invoke(Marks1.Ring, true); // Amedo
        Owner.SkidMarks?.Invoke(Marks2.Ring, true);
    }

    public override int Kind => Rollerbrawl;
    public override bool AllowsLook => false; // 2026-12-14
    public RigidBody? Body => Owner.Body5;
    public float CloudScale => SnowScale_EC; // 2026-12-14

    // 2026-12-14
    public override void SetVelocity(Vector3 velocity) => Body?.SetVelocity_2915D0(velocity);

    // 2026-12-14
    private void SetSnow(float amount)
    {
        Snow_F0 = amount;
        var body = Body!;
        if (3f < Snow_F0) Snow_F0 = 3f;
        SnowScale_EC = Ps2Add(Ps2Sub(Snow_F0, 0.2f), 0.8f);
        Radius_E8 = Ps2Add(Ps2Max(Ps2Sub(Snow_F0, 0.4f), 0f), 0.8f);
        body.SetBoxInertia_289630(Ps2Add(Ps2Mul(amount, 0.55f), 1f), 1.1f, 1.1f, 1.1f);
        body.IsEllipsoid = false;
        body.Radius = Radius_E8;
    }

    // 2026-12-14
    private void ClearSnow()
    {
        var body = Body!;
        Snow_F0 = 0f;
        Radius_E8 = 0.8f;
        SnowScale_EC = 0.6f;
        body.SetBoxInertia_289630(1f, 1.1f, 1.1f, 1.1f);
        body.IsEllipsoid = false;
        body.Radius = Radius_E8;
    }

    // 2026-12-14
    private void Start_152B68()
    {
        var place = Owner.GameMatrix;
        State_E0 = 0;
        Heading_100 = new Vector4(place.M31, place.M32, place.M33, place.M34);
        Radius_E8 = 0.8f;
        Unused_110 = 0; // 2026-12-15
        Marks1.Clear_161C68(); // Amedo
        Marks2.Clear_161C68();
        WobbleAxis_130 = new Vector4(0f, 0f, 0f, 1f);
        Wobble_140 = 0f;
        Squash_150 = Matrix4x4.Identity;
        SquashOffset_190 = new Vector4(0f, 0f, 0f, 1f);
        WobblePhase_1A0 = 0f;
        StateTime_1A4 = 0f;
        MeltTime_1A8 = 0f;
        Start_14EF90();
        ClearSnow();
        var body = Body!;
        body.Bounce = 0.15f;
        body.BounceK = 144f;
        body.Grip = 1.5f;
        body.Twist = 0.5f;
        body.Roll = 0.07f;
        body.Flags2 &= ~RigidBody.SyncTransform;
        body.Contact = ApplyStickySurface_160FF0;
        body.Substeps = 3;
        body.SetCacheMask_291C10(0x10); // 2026-12-13
        body.Decel = 0f;
        body.Damping = 0f;
        Other?.SetCollidable?.Invoke(false);
        LastVelocity_120 = body.Velocity;
        ClearSnow();
        OnSticky_F4 = false;
    }

    // Amedo
    public override void SplashSphere_160278(out Vector3 position, out float radius)
    {
        if (Body is not { } body)
        {
            base.SplashSphere_160278(out position, out radius);
            return;
        }
        position = body.Position;
        radius = Radius_E8;
    }

    public override bool UpdateFrames() => Place_152FF8();

    // 2026-12-14
    private bool Place_152FF8()
    {
        if (Body is not { } body) return true; // Amedo
        OtherMatrix_90 = Mul_18E5A0(Squash_150, body.World);
        MoveMatrix(ref OtherMatrix_90, SquashOffset_190);
        AgentMatrix_50 = Mul_18E5A0(Squash_150, body.World);
        MoveMatrix(ref AgentMatrix_50, SquashOffset_190);
        var w = body.World;
        float by = Ps2Add(w.M42, Ps2Sub(0.05f, Radius_E8));
        float fx = Heading_100.X, fy = 0f, fz = Heading_100.Z;
        float inverse = InvLength_11C030(2.4999998e-09f, fx, fy, fz);
        fx = Ps2Mul(fx, inverse);
        fy = Ps2Mul(fy, inverse);
        fz = Ps2Mul(fz, inverse);
        const float ux = 0f, uy = 1f, uz = 0f;
        float sx = fz;
        float sy = Ps2Sub(Ps2Mul(uz, fx), Ps2Mul(ux, fz));
        float sz = Ps2Sub(Ps2Mul(ux, fy), Ps2Mul(uy, fx));
        inverse = InvLength_11C030(2.4999998e-09f, sx, sy, sz);
        Frame = new Matrix4x4(Ps2Mul(sx, inverse), Ps2Mul(sy, inverse), Ps2Mul(sz, inverse), 0f,
                              ux, uy, uz, 0f,
                              fx, fy, fz, 0f,
                              w.M41, by, w.M43, w.M44);
        return true;
    }

    public override void Step(float dt) => Frame_152DE8(dt);

    // 2026-12-14
    private void Frame_152DE8(float seconds)
    {
        if (Body is not { } body) return; // Amedo
        bool touching = (body.Flags & (RigidBody.TouchB | RigidBody.TouchA)) != 0;
        if (State_E0 is 0 or 1)
        {
            if (State_E0 == 0) RollFrame_151758(seconds);
            else StoppedFrame_151A20(seconds);
            if (touching)
            {
                var v = body.Velocity;
                float travelled = Ps2Mul(Ps2Sqrt(Ps2Add(Ps2Add(Ps2Mul(v.X, v.X), Ps2Mul(v.Y, v.Y)), Ps2Mul(v.Z, v.Z))), seconds);
                if (OnSticky_F4) GrowSnow_160C78(Ps2Mul(travelled, 0.01f));
                else WearSnow_160D78(Ps2Mul(travelled, 0.02f));
            }
            if (0f < MeltTime_1A8) WearSnow_160D78(Ps2Mul(seconds, 0.5f));
            OnSticky_F4 = false;
        }
        else if (State_E0 == 2) SquashedFrame_151D28(seconds);
        PlaceSnowShell_150AD0(seconds);
        LaySkidMarks_152468((body.Flags & RigidBody.TouchA) != 0);
        Touches_1526F0();
    }

    // 2026-12-14
    private void RollFrame_151758(float seconds)
    {
        var body = Body!;
        bool touching = (body.Flags & (RigidBody.TouchB | RigidBody.TouchA)) != 0;
        AddGravity(body);
        StickPush_150DA8(touching);
        Drag_151270();
        SpinDrag_151388();
        Wobble_151470(seconds);
        if (body.Velocity.Y < -120f) Owner.TriggerSelf(0xB); // 2026-12-04
        float stickX = Owner.MoveX, stickZ = Owner.MoveZ;
        var v = body.Velocity;
        var w = body.Spin;
        float flat = Ps2Add(Ps2Mul(v.X, v.X), Ps2Mul(v.Z, v.Z));
        float spin = Ps2Add(Ps2Add(Ps2Mul(w.X, w.X), Ps2Mul(w.Y, w.Y)), Ps2Mul(w.Z, w.Z));
        if (Ps2Add(flat, spin) < 0.4f && Ps2Add(Ps2Mul(stickX, stickX), Ps2Mul(stickZ, stickZ)) < 0.0100000007f)
        {
            StateTime_1A4 = Ps2Add(StateTime_1A4, seconds);
            if (0.35f < StateTime_1A4)
            {
                if (Snow_F0 == 0f && OnGround_152328()) Stop_152000();
                else StateTime_1A4 = 0f;
            }
        }
        else StateTime_1A4 = 0f;
        PlaceRiders();
    }

    // 2026-12-14
    private void StickPush_150DA8(bool touching)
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
        var p = body.Position;
        float length = Ps2Sqrt(Ps2Add(Ps2Add(Ps2Mul(sx, sx), Ps2Mul(sy, sy)), Ps2Mul(sz, sz)));
        var point = new Vector3(Ps2Add(p.X, Ps2Add(sx, sx)), Ps2Add(p.Y, sy), Ps2Add(p.Z, Ps2Add(sz, sz)));
        float lengthSquared = Ps2Mul(length, length);
        float fy = -Ps2Mul(Ps2Mul(lengthSquared, lengthSquared), 10f);
        var v = body.Velocity;
        float inverse = InvLength_11C030(2.4999998e-09f, v.X, 0f, v.Z);
        float hx = Ps2Mul(v.X, inverse), hy = Ps2Mul(0f, inverse), hz = Ps2Mul(v.Z, inverse);
        float along = Ps2Add(Ps2Add(Ps2Mul(sx, hx), Ps2Mul(sy, hy)), Ps2Mul(sz, hz));
        float against = Ps2Mul(Ps2Sub(1f, along), 0.5f);
        if (against < 0f) against = 0f;
        if (1f < against) against = 1f;
        float strength = Ps2Add(Ps2Mul(against, 0.5f), 1f);
        var force = new Vector3(Ps2Mul(0f, strength), Ps2Mul(fy, strength), Ps2Mul(0f, strength));
        float speed = Ps2Sqrt(Ps2Add(Ps2Mul(v.X, v.X), Ps2Mul(v.Z, v.Z)));
        if (1f < along) along = 1f;
        else if (along < -1f) along = -1f;
        float roll;
        if (4f < speed)
        {
            if (0f < along || length < 0.1f) roll = 8f < speed ? 0f : 0.5f;
            else
            {
                float alongSquared = Ps2Mul(along, along);
                float alongFourth = Ps2Mul(alongSquared, alongSquared);
                roll = Ps2Add(Ps2Mul(Ps2Mul(alongFourth, alongFourth), 18f), 1f);
            }
        }
        else if (0.001f < speed)
        {
            if (0.01f < along) roll = 1f;
            else if (length < 0.1f) roll = 5f;
            else roll = Ps2Add(Ps2Mul(along, Ps2Mul(along, 10f)), 1f);
        }
        else roll = Ps2Div(1.2f, Ps2Add(length, 0.2f));
        body.Twist = 0.5f;
        body.Roll = Ps2Mul(roll, 0.07f);
        body.AddForceAtPoint_289F08(force, point);
    }

    // 2026-12-14
    private void Drag_151270()
    {
        var body = Body!;
        var v = body.Velocity;
        float speed = Ps2Sqrt(Ps2Add(Ps2Add(Ps2Mul(v.X, v.X), Ps2Mul(v.Y, v.Y)), Ps2Mul(v.Z, v.Z)));
        float excess = 0f;
        if (!(speed < 0.09f)) excess = Ps2Sub(speed, 0.09f);
        float share = Ps2Mul(excess, -0.005f);
        float mass = body.Mass;
        body.Force.X = Ps2Add(body.Force.X, Ps2Mul(Ps2Mul(v.X, share), mass));
        body.Force.Y = Ps2Add(body.Force.Y, Ps2Mul(Ps2Mul(v.Y, share), mass));
        body.Force.Z = Ps2Add(body.Force.Z, Ps2Mul(Ps2Mul(v.Z, share), mass));
    }

    // 2026-12-14
    private void SpinDrag_151388()
    {
        var body = Body!;
        var w = body.Spin;
        float speed = Ps2Sqrt(Ps2Add(Ps2Add(Ps2Mul(w.X, w.X), Ps2Mul(w.Y, w.Y)), Ps2Mul(w.Z, w.Z)));
        float excess = 0f;
        if (!(speed < 0.09f)) excess = Ps2Sub(speed, 0.09f);
        float share = Ps2Mul(excess, -0.0025f);
        body.Torque.X = Ps2Add(body.Torque.X, Ps2Mul(w.X, share));
        body.Torque.Y = Ps2Add(body.Torque.Y, Ps2Mul(w.Y, share));
        body.Torque.Z = Ps2Add(body.Torque.Z, Ps2Mul(w.Z, share));
    }

    // 2026-12-14
    private void Wobble_151470(float seconds)
    {
        var body = Body!;
        Squash_150 = Matrix4x4.Identity;
        var v = body.Velocity;
        float cx = Ps2Sub(v.X, LastVelocity_120.X), cy = Ps2Sub(v.Y, LastVelocity_120.Y), cz = Ps2Sub(v.Z, LastVelocity_120.Z);
        float knock = Ps2Sqrt(Ps2Add(Ps2Add(Ps2Mul(cx, cx), Ps2Mul(cy, cy)), Ps2Mul(cz, cz)));
        LastVelocity_120 = v;
        if (15f < knock && Wobble_140 < knock)
        {
            Wobble_140 = Ps2Mul(knock, 0.016666668f);
            if (0.5f < Wobble_140) Wobble_140 = 0.5f;
            else if (Wobble_140 < -0.5f) Wobble_140 = -0.5f;
            float inverse = InvLength_11C030(2.4999998e-09f, cx, cy, cz);
            WobbleAxis_130 = Rotate3_18E4B8(body.Inverse, new Vector4(Ps2Mul(cx, inverse), Ps2Mul(cy, inverse), Ps2Mul(cz, inverse), 1f));
            float strength = MathF.Abs(Wobble_140);
            Owner.CameraImpulse?.Invoke(Ps2Add(strength, strength), 0.01f, body.Position);
            WobblePhase_1A0 = 0f;
        }
        if (Wobble_140 == 0f) return;
        float squeeze = Ps2Mul(Wobble_140, Cos_18B8E8(FromValue_11BFA0(WobblePhase_1A0, 0)));
        WobblePhase_1A0 = Ps2Add(WobblePhase_1A0, Ps2Mul(seconds, 21f));
        Wobble_140 = Ps2Mul(Wobble_140, Ps2Sub(1f, Ps2Mul(seconds, 1.5f)));
        Squash_150 = ScaledAlong(Squash_150, WobbleAxis_130, squeeze, false, 1f);
        SquashOffset_190 = new Vector4(0f, 0f, 0f, 1f);
    }

    // 2026-12-14
    private bool OnGround_152328()
    {
        var query = Owner.StartQuery?.Invoke(8, 1, 0x10, true); // 2026-12-07
        if (query is not null) query.Skipped_1C = (Other?.Self as AgentLab.AgentLabAgent)?.Cell; // 2026-12-07
        return GroundBelow_152328(Owner.CollisionWorld, Owner.ChunkCells?.Invoke(), query, new Vector4(Body!.Position, 1f), Radius_E8); // Amedo 2026-12-07
    }

    // 2026-12-07
    public static bool GroundBelow_152328(CollisionWorld? world, AgentLab.InstanceCell?[]? cells, AgentLab.InstanceSearch? query, in Vector4 node, float radius)
    {
        var from = node; // 2026-12-07
        from.Y = Ps2Add(Ps2Sub(node.Y, radius), 0.05f); // 2026-12-07
        var way = new Vector4(0f, -0.1f, 0f, 1f); // 2026-12-07
        return CollisionWorld.LineOfSight_280958(world, cells, from, ref way, 0x10, query, 0x15B010); // 2026-12-07
    }

    // 2026-12-14
    private void Stop_152000()
    {
        var place = Owner.GameMatrix;
        StopPosition_1B0 = new Vector4(place.M41, place.M42, place.M43, place.M44);
        StopRotation_1C0 = MatrixToQuat_186900(place);
        var placeUp = Rotate3_18E4B8(place, new Vector4(0f, 1f, 0f, 1f));
        float inverse = InvLength_11C030(2.4999998e-09f, placeUp);
        float ux = Ps2Mul(placeUp.X, inverse), uy = Ps2Mul(placeUp.Y, inverse), uz = Ps2Mul(placeUp.Z, inverse);
        const float wx = 0f, wy = 1f, wz = 0f;
        var axis = new Vector3(Ps2Sub(Ps2Mul(uy, wz), Ps2Mul(uz, wy)), Ps2Sub(Ps2Mul(uz, wx), Ps2Mul(ux, wz)), Ps2Sub(Ps2Mul(ux, wy), Ps2Mul(uy, wx)));
        if (5e-05f < Ps2Add(Ps2Add(Ps2Mul(axis.X, axis.X), Ps2Mul(axis.Y, axis.Y)), Ps2Mul(axis.Z, axis.Z)))
        {
            inverse = InverseLength(axis);
            float cosine = Ps2Add(Ps2Add(Ps2Mul(ux, wx), Ps2Mul(uy, wy)), Ps2Mul(uz, wz));
            axis = new Vector3(Ps2Mul(axis.X, inverse), Ps2Mul(axis.Y, inverse), Ps2Mul(axis.Z, inverse));
            var upright = AxisAngle_18D798(axis, Acos_18B738(cosine));
            UprightRotation_1D0 = Mul_18D558(upright, StopRotation_1C0);
            int angle = FromValue_11BFA0(Owner.Rng.RandomBelowFloat_18C180(360f), 0); // Amedo
            UprightRotation_1D0 = Mul_18D558(UprightRotation_1D0, RotationY_18D620(angle));
        }
        else UprightRotation_1D0 = StopRotation_1C0;
        byte countdown = (byte)Owner.Rng.GetRandom_18C018(0xFF); // Amedo
        Owner.SetBump154?.Invoke(countdown);
        Other?.SetBump154?.Invoke(countdown);
        Owner.Trigger(0x4C);
        Other?.Trigger(0x4C);
        Wobble_140 = 0f;
        State_E0 = 1;
        StateTime_1A4 = 0f;
        MeltTime_1A8 = 0f;
    }

    // 2026-12-14
    private void StoppedFrame_151A20(float seconds)
    {
        var body = Body!;
        float sx = Owner.MoveX, sy = 0f, sz = Owner.MoveZ;
        body.SetPosition_2914B0(new Vector3(StopPosition_1B0.X, StopPosition_1B0.Y, StopPosition_1B0.Z));
        float mass = body.Mass;
        body.Force.X = Ps2Add(body.Force.X, Ps2Mul(0f, mass));
        body.Force.Y = Ps2Add(body.Force.Y, Ps2Mul(-35f, mass));
        body.Force.Z = Ps2Add(body.Force.Z, Ps2Mul(0f, mass));
        Drag_151270();
        SpinDrag_151388();
        Wobble_151470(seconds);
        var v = body.Velocity;
        var w = body.Spin;
        float motion = Ps2Add(Ps2Add(Ps2Add(Ps2Mul(v.X, v.X), Ps2Mul(v.Y, v.Y)), Ps2Mul(v.Z, v.Z)),
                              Ps2Add(Ps2Add(Ps2Mul(w.X, w.X), Ps2Mul(w.Y, w.Y)), Ps2Mul(w.Z, w.Z)));
        float share = Ps2Add(StateTime_1A4, StateTime_1A4);
        if (1f < share) share = 1f;
        float eased = Ps2Sub(Ps2Mul(share, Ps2Mul(share, 3f)), Ps2Mul(Ps2Mul(Ps2Add(share, share), share), share));
        var matrix = QuatToMatrix_18E620(Slerp_187100(eased, StopRotation_1C0, UprightRotation_1D0));
        var world = body.World;
        matrix.M41 = world.M41; matrix.M42 = world.M42; matrix.M43 = world.M43; matrix.M44 = world.M44;
        body.SetMatrix_291460(matrix);
        UpdateFrames();
        PlaceRiders();
        StateTime_1A4 = Ps2Add(StateTime_1A4, seconds);
        if (8f < StateTime_1A4 || 0.040000003f < Ps2Add(Ps2Add(Ps2Mul(sx, sx), Ps2Mul(sy, sy)), Ps2Mul(sz, sz)) || 0.8f < motion) Roll_160C10();
    }

    // 2026-12-14
    private void Roll_160C10()
    {
        Owner.Trigger(0x4D);
        Other?.Trigger(0x4D);
        StateTime_1A4 = 0f;
        State_E0 = 0;
    }

    // 2026-12-14
    private void SquashedFrame_151D28(float seconds)
    {
        var body = Body!;
        AddGravity(body);
        WobbleAxis_130 = new Vector4(0f, 1f, 0f, 1f);
        float flat = Ps2Sub(1f, Ps2Mul(Ps2Mul(StateTime_1A4, 0.33333334f), 20f));
        if (flat < 0.1f) flat = 0.1f;
        float spread = Ps2Add(Ps2Mul(Ps2Sub(flat, 0.1f), -1.1111112f), 2f);
        float scale = Ps2Sub(Ps2Div(flat, spread), 1f);
        Squash_150 = ScaledAlong(Matrix4x4.Identity, WobbleAxis_130, scale, true, spread);
        SquashOffset_190 = new Vector4(0f, 0f, 0f, 1f);
        UpdateFrames();
        PlaceRiders();
        StateTime_1A4 = Ps2Add(StateTime_1A4, seconds);
        if (3f < StateTime_1A4) Owner.TriggerSelf(0xB); // 2026-12-04
    }

    // 2026-12-14
    private void GrowSnow_160C78(float amount) => SetSnow(Ps2Add(Snow_F0, amount));

    // 2026-12-14
    private void WearSnow_160D78(float amount)
    {
        Snow_F0 = Ps2Sub(Snow_F0, amount);
        if (Snow_F0 < 0f) Snow_F0 = 0f;
        SetSnow(Snow_F0);
    }

    // 2026-12-14
    private void ApplyStickySurface_160FF0(CollisionWorld.Triangle tri)
    {
        var surface = Owner.CollisionWorld.SurfaceAt(tri.Surface);
        if (((surface.Mask >> 10) & 1) != 0) OnSticky_F4 = true;
        if ((surface.HitKind & 8) != 0 && 0f < Snow_F0)
        {
            if (MeltTime_1A8 < 0.6f) MeltTime_1A8 = 0.6f;
        }
        else Owner.SurfaceMessage_140958(surface);
        if (0f < MeltTime_1A8) OnSticky_F4 = false;
    }

    // 2026-12-14
    private void PlaceSnowShell_150AD0(float seconds)
    {
        if (Body is { } body && 0f < Snow_F0)
        {
            var m = body.World;
            float scale = SnowScale_EC;
            m.M11 = Ps2Mul(m.M11, scale); m.M12 = Ps2Mul(m.M12, scale); m.M13 = Ps2Mul(m.M13, scale);
            m.M21 = Ps2Mul(m.M21, scale); m.M22 = Ps2Mul(m.M22, scale); m.M23 = Ps2Mul(m.M23, scale);
            m.M31 = Ps2Mul(m.M31, scale); m.M32 = Ps2Mul(m.M32, scale); m.M33 = Ps2Mul(m.M33, scale);
            Owner.SnowCloud?.Invoke(m);
        }
        else Owner.SnowCloud?.Invoke(null);
        if (0f < MeltTime_1A8)
        {
            MeltTime_1A8 = Ps2Sub(MeltTime_1A8, seconds);
            if (MeltTime_1A8 < 0f) MeltTime_1A8 = 0f;
        }
    }

    private float Signed(float x) => Owner.Rng.GetRandFloat__18C130(x); // Amedo

    // 2026-12-14
    private void LaySkidMarks_152468(bool touching)
    {
        if (touching && Body is { } body)
        {
            var bottom = new Vector4(body.World.M41, body.World.M42, body.World.M43, body.World.M44);
            bottom.Y = Ps2Sub(bottom.Y, Ps2Mul(Radius_E8, 0.866f));
            var v = body.Velocity;
            if (0.1f < Ps2Sqrt(Ps2Add(Ps2Mul(v.X, v.X), Ps2Mul(v.Z, v.Z))))
            {
                const float eps = 2.4999998e-09f;
                float k = InvLength_11C030(eps, v.X, 0f, v.Z);
                float hx = Ps2Mul(v.X, k), hy = Ps2Mul(0f, k), hz = Ps2Mul(v.Z, k);
                const float ux = 0f, uy = 1f, uz = 0f;
                var side = new Vector4(Ps2Sub(Ps2Mul(hy, uz), Ps2Mul(hz, uy)), Ps2Sub(Ps2Mul(hz, ux), Ps2Mul(hx, uz)), Ps2Sub(Ps2Mul(hx, uy), Ps2Mul(hy, ux)), 1f);
                float ks = InvLength_11C030(eps, side);
                side = new Vector4(Ps2Mul(side.X, ks), Ps2Mul(side.Y, ks), Ps2Mul(side.Z, ks), 1f);
                float offset = Ps2Mul(Radius_E8, 0.5f);
                IReadOnlyList<CollisionWorld.Triangle> tris = body.Cache_291A48().Triangles; // 2026-12-13
                var world = Owner.CollisionWorld;
                Marks1.Lay_15BDB0(bottom, side, tris, world, offset, 0.16f, Signed);
                Marks2.Lay_15BDB0(bottom, new Vector4(-side.X, -side.Y, -side.Z, side.W), tris, world, offset, 0.16f, Signed);
                return;
            }
        }
        Marks1.Idle_161C40();
        Marks2.Idle_161C40();
    }

    private void Touches_1526F0()
    {
        if (Owner.BallBodies_1ECFC0 is not { } query || Body is not { } body) return;
        var p = body.Position;
        Vector3 min = p, max = p; // 2026-12-08
        CollisionWorld.GrowBox_1FF8F8(Radius_E8, ref min, ref max); // 2026-12-08
        var bodies = query(min, max, Other?.Self); // 2026-12-08
        for (int i = 0; i < bodies.Count; i++)
        {
            var target = bodies[i];
            if (((Owner.InstanceFlagsOf?.Invoke(target.Owner) ?? 0u) & 0x10) != 0) continue;
            for (int part = 0; part < target.Parts.Count; part++) // Amedo
            {
                var (hull, m) = target.Parts[part];
                var at = body.World;
                var local = Transform_18E4F0(RigidInverse_18E808(m), new Vector4(at.M41, at.M42, at.M43, at.M44)); // 2026-12-16
                if (!HullQueries.SphereInHull_200890(Radius_E8, hull, local, out _)) continue; // 2026-12-16
                Owner.SurfaceMessage_140958(Owner.CollisionWorld.SurfaceAt(Owner.HullSurfaceOf?.Invoke(target.Owner, part) ?? 0)); // Amedo
                Owner.TouchFrom_137858(target.Owner, body.Velocity, -body.Velocity);
                if (Owner.Self is { } self && ((Owner.InstanceFlagsOf?.Invoke(self) ?? 0u) & 0x8000) != 0) // Amedo
                    Owner.BodyHit_23D1E0?.Invoke(self, target.Owner, body.Position, -body.Velocity);
            }
        }
    }

    public override void Transfer(Matrix4x4 obj) => LastVelocity_120 = TransformVector3ThroughLink_1E9A60(LastVelocity_120, 0f, obj, false); // 2026-12-14

    public override void Destroy()
    {
        Other?.SetCollidable?.Invoke(true); // 2026-12-14
        Marks2.Destroy_161B98(); // Amedo
        Marks1.Destroy_161B98();
        Owner.SkidMarks?.Invoke(Marks2.Ring, false);
        Owner.SkidMarks?.Invoke(Marks1.Ring, false);
        if (Body is { } body) body.Contact = null;
        base.Destroy(); // 2026-12-14
    }
}
