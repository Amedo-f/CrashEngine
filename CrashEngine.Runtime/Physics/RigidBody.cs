using System.Numerics;
using CrashEngine.Core;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Physics;

// Amedo 2026-09-27
public sealed class RigidBody
{
    public const uint MomentumDirty = 0x1;
    public const uint OrientationDirty = 0x2;
    public const uint TouchA = 0x4;
    public const uint Asleep = 0x8;
    public const uint TouchB = 0x10;

    public const ulong SyncTransform = 0x1;
    public const ulong NoTerrain = 0x2;
    public const ulong ContactThisStep = 0x4;
    public const ulong HardImpact = 0x8;
    public const ulong LandedHardStep = 0x10; // Amedo
    public const ulong ScrapedStep = 0x20; // Amedo
    public const ulong PositionOnly = 0x40;

    public uint Flags = 3;
    private static int _nextOrder; // Amedo 2026-10-01
    public readonly int Order = Interlocked.Increment(ref _nextOrder); // Amedo 2026-10-01
    public float Mass = 1f;
    public float InvMass = 1f;
    public float MaxSpeed = 1e30f;
    public float MaxSpin = 1e30f;
    public Vector3 Inertia;
    public Vector3 InvInertia;
    public Vector3 InvInertiaRest;
    public int Substeps = 1;
    public Vector3 Momentum;
    public Quaternion Orientation = Quaternion.Identity;
    public Vector3 AngularMomentum;
    public Matrix4x4 World = Matrix4x4.Identity;
    public Matrix4x4 Inverse = Matrix4x4.Identity;
    public Quaternion OrientationRate;
    public Vector3 Spin;
    public Vector3 Velocity;
    public Vector3 PrevVelocity;
    public Matrix4x4 InvInertiaWorld = Matrix4x4.Identity;
    public Vector3 ImpulseTrail;
    public Vector3 Force;
    public Vector3 Torque;
    public Vector3 Force2;
    public Vector3 Torque2;
    public float ImpulseSum;
    public ulong Flags2 = 0x5;
    public Vector3 ComOffset;
    public TriangleCache? Terrain;
    public byte IdleFrames;
    public float Bounce = 0.3f;
    public float BounceK = 4f;
    public float Grip = 0.5f;
    public float Twist = 0.01f;
    public float Roll = 0.01f;
    public float Damping = 0.001f;
    public float Decel = 0.001f;
    public float Buoyancy = -1f;
    public uint CollisionMask;
    public Vector3 Correction;
    public float CorrectionSum;
    public float Radius = 0.5f;
    public Vector3 Ellipsoid = Vector3.One;
    public bool IsEllipsoid;
    public bool IsBox; // Amedo 2026-09-27
    public List<ConvexHull>? Hulls;
    public readonly RigidConstraint Constraint_220; // 2026-12-13
    public Func<List<ConvexHull>?>? BuildHulls;
    public Action<CollisionWorld.Triangle>? Contact; // Amedo 2026-09-29
    public Action<CollisionWorld.Surface>? SurfaceEvent; // Amedo 2026-09-30
    public Func<CollisionWorld.Surface, Vector3, Vector3, bool>? OnLanded, OnLandedHard, OnScraped; // Amedo
    public float ContactScale = 1f;
    public Vector3 InstanceCorrection;
    public object? LastContact;
    public object? IgnoredContact;
    public Action<object, int>? InstanceContact;
    public float WaterLevel = BitConverter.Int32BitsToSingle(unchecked((int)0xF149F2CA)); // Amedo

    public Vector3 Position
    {
        get => new(World.M41, World.M42, World.M43);
        set { World.M41 = value.X; World.M42 = value.Y; World.M43 = value.Z; }
    }

    public bool Touching => (Flags & (TouchA | TouchB)) != 0;

    public RigidBody()
    {
        Constraint_220 = new RigidConstraint { Body_B0 = this }; // 2026-12-13
        SetBoxInertia_289630(1f, 1.5f, 1.5f, 1.5f); // Amedo
    }

    // 2026-12-13
    public void ApplyConstraint_288F58()
    {
        var c = Constraint_220;
        var position = new Vector4(World.M41, World.M42, World.M43, World.M44);
        c.ConstrainPosition_288430(ref position);
        World.M41 = position.X; World.M42 = position.Y; World.M43 = position.Z; World.M44 = position.W;
        var momentum = new Vector4(Momentum, 1f);
        c.ConstrainVelocity_2885B0(ref momentum);
        Momentum = new Vector3(momentum.X, momentum.Y, momentum.Z);
        var velocity = new Vector4(Velocity, 1f);
        c.ConstrainVelocity_2885B0(ref velocity);
        Velocity = new Vector3(velocity.X, velocity.Y, velocity.Z);
        c.ConstrainRotation_2886F8(ref Orientation);
        if ((c.Flags_0 & RigidConstraint.Hinge) != 0)
        {
            var axis = c.Axis_20;
            float along = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(AngularMomentum.X, axis.X), GameMath.Ps2Mul(AngularMomentum.Y, axis.Y)), GameMath.Ps2Mul(AngularMomentum.Z, axis.Z));
            AngularMomentum = new Vector3(GameMath.Ps2Mul(axis.X, along), GameMath.Ps2Mul(axis.Y, along), GameMath.Ps2Mul(axis.Z, along));
        }
        if ((c.Flags_0 & RigidConstraint.Hinge) != 0)
        {
            var axis = c.Axis_20;
            float along = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(Spin.X, axis.X), GameMath.Ps2Mul(Spin.Y, axis.Y)), GameMath.Ps2Mul(Spin.Z, axis.Z));
            Spin = new Vector3(GameMath.Ps2Mul(axis.X, along), GameMath.Ps2Mul(axis.Y, along), GameMath.Ps2Mul(axis.Z, along));
        }
    }

    public void SetBoxInertia_289630(float mass, float ex, float ey, float ez)
    {
        // 2026-12-13
        const float third = 0.33333334f;
        float thirdY = Ps2Mul(ey, third), thirdZ = Ps2Mul(ez, third), thirdX = Ps2Mul(ex, third);
        float sizeX = thirdY;
        if (sizeX < thirdZ) sizeX = thirdZ;
        if (sizeX < ex) sizeX = ex;
        float sizeY = thirdX;
        if (sizeY < thirdZ) sizeY = thirdZ;
        if (sizeY < ey) sizeY = ey;
        float sizeZ = thirdX;
        if (sizeZ < thirdY) sizeZ = thirdY;
        if (sizeZ < ez) sizeZ = ez;
        float zz = Ps2Mul(sizeZ, sizeZ);
        float yy = Ps2Mul(sizeY, sizeY);
        Mass = mass;
        InvMass = Ps2Div(1f, mass);
        float xx = Ps2Mul(sizeX, sizeX);
        float share = Ps2Mul(mass, 0.083333336f);
        Inertia = new Vector3(Ps2Mul(share, Ps2Add(yy, zz)), Ps2Mul(share, Ps2Add(xx, zz)), Ps2Mul(share, Ps2Add(xx, yy)));
        InvInertia = new Vector3(Ps2Div(1f, Inertia.X), Ps2Div(1f, Inertia.Y), Ps2Div(1f, Inertia.Z));
        InvInertiaRest = InvInertia;
        UpdateDerived();
    }

    public void MoveTo_28CE88(Matrix4x4 scene, (Matrix4x4 Prev, Matrix4x4 Cur, float Dt)? motion = null)
    {
        // 2026-12-13
        var center = Rotate3(scene, ComOffset);
        World.M41 = Ps2Add(scene.M41, center.X); World.M42 = Ps2Add(scene.M42, center.Y); World.M43 = Ps2Add(scene.M43, center.Z); World.M44 = scene.M44;
        Orientation = MatrixToQuat_186900(Transpose3(scene));
        Flags |= MomentumDirty | OrientationDirty;
        if (motion is not { } m) return;
        float rate = Ps2Div(1f, m.Dt);
        Velocity = new Vector3(Ps2Mul(Ps2Sub(m.Cur.M41, m.Prev.M41), rate), Ps2Mul(Ps2Sub(m.Cur.M42, m.Prev.M42), rate), Ps2Mul(Ps2Sub(m.Cur.M43, m.Prev.M43), rate));
        Flags &= ~MomentumDirty;
        Momentum = Ps2Mul(Velocity, Mass);
        UpdateDerived();
        var q = MatrixToQuat_186900(Mul_18E5A0(RigidInverse_18E808(m.Prev), m.Cur));
        int angle = AxisAngle_186B50(ref q, out var axis);
        float radians = Ps2Mul(angle, 9.58738e-05f);
        SetSpin_289528(Ps2Mul(Ps2Mul(axis, radians), Ps2Div(1f, -m.Dt)));
    }

    // 2026-12-04
    public void SetMatrix_291460(Matrix4x4 m)
    {
        World.M41 = m.M41; World.M42 = m.M42; World.M43 = m.M43; World.M44 = m.M44; // 2026-12-13
        Orientation = MatrixToQuat_186900(Transpose3(m)); // 2026-12-13
        Flags |= MomentumDirty | OrientationDirty;
    }

    // 2026-12-13
    public TriangleCache Cache_291A48() => Terrain ??= new TriangleCache();

    // 2026-12-13
    public void SetCacheMask_291C10(uint mask) => Cache_291A48().Mask = mask;

    // 2026-12-13
    public void Sleep_291280()
    {
        Flags |= Asleep;
        Momentum = Vector3.Zero;
        AngularMomentum = Vector3.Zero;
        LastContact = null;
    }

    // 2026-12-13
    public void ClearForces_2913E8()
    {
        UpdateDerived();
        Force = Vector3.Zero;
        Torque = Vector3.Zero;
    }

    public void UpdateDerived()
    {
        // 2026-12-13
        if ((Flags & MomentumDirty) != 0)
        {
            Velocity = Ps2Mul(Momentum, InvMass);
            if (Ps2Mul(MaxSpeed, MaxSpeed) < LengthSquared_18AE00(Velocity))
            {
                float inverse = InverseLength(Velocity);
                Velocity = Ps2Mul(Velocity, inverse);
                Velocity = Ps2Mul(Velocity, MaxSpeed);
                Momentum = Ps2Mul(Velocity, Mass);
            }
            Flags &= ~MomentumDirty;
        }
        if ((Flags & OrientationDirty) == 0) return;
        ApplyConstraint_288F58();
        var turn = QuatToMatrix_18E620(Orientation);
        turn.M41 = 0f; turn.M42 = 0f; turn.M43 = 0f; turn.M44 = 1f;
        turn = RigidInverse_18E808(turn);
        World.M11 = turn.M11; World.M12 = turn.M12; World.M13 = turn.M13; World.M14 = turn.M14;
        World.M21 = turn.M21; World.M22 = turn.M22; World.M23 = turn.M23; World.M24 = turn.M24;
        World.M31 = turn.M31; World.M32 = turn.M32; World.M33 = turn.M33; World.M34 = turn.M34;
        Inverse = RigidInverse_18E808(World);
        var scaled = Inverse;
        scaled.M11 = Ps2Mul(scaled.M11, InvInertia.X); scaled.M12 = Ps2Mul(scaled.M12, InvInertia.Y); scaled.M13 = Ps2Mul(scaled.M13, InvInertia.Z);
        scaled.M21 = Ps2Mul(scaled.M21, InvInertia.X); scaled.M22 = Ps2Mul(scaled.M22, InvInertia.Y); scaled.M23 = Ps2Mul(scaled.M23, InvInertia.Z);
        scaled.M31 = Ps2Mul(scaled.M31, InvInertia.X); scaled.M32 = Ps2Mul(scaled.M32, InvInertia.Y); scaled.M33 = Ps2Mul(scaled.M33, InvInertia.Z);
        InvInertiaWorld = Mul_18E5A0(scaled, World);
        Spin = Rotate3(InvInertiaWorld, AngularMomentum);
        if (Ps2Mul(MaxSpin, MaxSpin) < LengthSquared_18AE00(Spin))
        {
            float inverse = InverseLength(Spin);
            Spin = Ps2Mul(Spin, inverse);
            Spin = Ps2Mul(Spin, MaxSpin);
            AngularMomentum = Rotate3(RigidInverse_18E808(InvInertiaWorld), Spin);
        }
        var q = Orientation;
        var w = Spin;
        OrientationRate = new Quaternion(
            Ps2Mul(Ps2Add(Ps2Sub(Ps2Mul(q.W, w.X), Ps2Mul(q.Z, w.Y)), Ps2Mul(q.Y, w.Z)), 0.5f),
            Ps2Mul(Ps2Sub(Ps2Add(Ps2Mul(q.Z, w.X), Ps2Mul(q.W, w.Y)), Ps2Mul(q.X, w.Z)), 0.5f),
            Ps2Mul(Ps2Add(Ps2Add(Ps2Mul(-q.Y, w.X), Ps2Mul(q.X, w.Y)), Ps2Mul(q.W, w.Z)), 0.5f),
            Ps2Mul(Ps2Sub(Ps2Sub(Ps2Mul(-q.X, w.X), Ps2Mul(q.Y, w.Y)), Ps2Mul(q.Z, w.Z)), 0.5f));
        Flags &= ~OrientationDirty;
    }

    public void Substep(float h)
    {
        // 2026-12-13
        UpdateDerived();
        var move = Ps2Mul(Velocity, h);
        if (0.5f < Ps2Sqrt(LengthSquared_18AE00(move)))
        {
            float inverse = InverseLength(move);
            move = new Vector3(Ps2Mul(Ps2Mul(move.X, inverse), 0.5f), Ps2Mul(Ps2Mul(move.Y, inverse), 0.5f), Ps2Mul(Ps2Mul(move.Z, inverse), 0.5f));
        }
        World.M41 = Ps2Add(World.M41, move.X); World.M42 = Ps2Add(World.M42, move.Y); World.M43 = Ps2Add(World.M43, move.Z);
        Momentum = Ps2Add(Momentum, Ps2Mul(Force, h));
        AngularMomentum = Ps2Add(AngularMomentum, Ps2Mul(Torque, h));
        Momentum = Ps2Add(Momentum, Ps2Mul(Force2, h));
        AngularMomentum = Ps2Add(AngularMomentum, Ps2Mul(Torque2, h));
        var q = new Quaternion(Ps2Add(Orientation.X, Ps2Mul(OrientationRate.X, h)), Ps2Add(Orientation.Y, Ps2Mul(OrientationRate.Y, h)),
                               Ps2Add(Orientation.Z, Ps2Mul(OrientationRate.Z, h)), Ps2Add(Orientation.W, Ps2Mul(OrientationRate.W, h)));
        float inv = QuatInvLength_11C0B8(q, 0f, 1e-10f);
        Orientation = new Quaternion(Ps2Mul(q.X, inv), Ps2Mul(q.Y, inv), Ps2Mul(q.Z, inv), Ps2Mul(q.W, inv));
        Flags |= MomentumDirty | OrientationDirty;
        InvInertia = InvInertiaRest;
        UpdateDerived();
        Force2 = Vector3.Zero;
        Torque2 = Vector3.Zero;
    }

    public void Decelerate(float a, float dt)
    {
        // 2026-12-13
        float cut = Ps2Mul(a, dt);
        float length = Ps2Sqrt(LengthSquared_18AE00(Momentum));
        if (!(MathF.Abs(length) <= 5e-5f))
        {
            float left = Ps2Sub(length, cut);
            if (left < 0f) left = 0f;
            float scale = Ps2Div(left, length);
            if (scale < 1f) Momentum = Ps2Mul(Momentum, scale);
        }
        length = Ps2Sqrt(LengthSquared_18AE00(AngularMomentum));
        if (MathF.Abs(length) <= 5e-5f) return;
        float leftSpin = Ps2Sub(length, cut);
        if (leftSpin < 0f) leftSpin = 0f;
        float scaleSpin = Ps2Div(leftSpin, length);
        if (scaleSpin < 1f) AngularMomentum = Ps2Mul(AngularMomentum, scaleSpin);
        Flags |= MomentumDirty;
    }

    public void Integrate(float dt, bool sphere)
    {
        // 2026-12-13
        Decelerate(Decel, dt);
        float keep;
        if (Buoyancy < 0f) keep = Ps2Sub(1f, Ps2Mul(Ps2Mul(Damping, dt), 60f));
        else
        {
            if (!(0.01f < LengthSquared_18AE00(Force2))) return;
            keep = Ps2Sub(1f, Ps2Mul(Ps2Mul(Ps2Mul(Damping, sphere ? 4f : 70f), dt), 60f));
        }
        if (keep < 0f) keep = 0f;
        Momentum = Ps2Mul(Momentum, keep);
        AngularMomentum = Ps2Mul(AngularMomentum, keep);
        Flags |= MomentumDirty;
    }

    public Vector3 PointVelocity(Vector3 local)
    {
        UpdateDerived();
        return LocalPointVelocity(local); // 2026-12-13
    }

    // 2026-12-13
    private Vector3 LocalPointVelocity(in Vector3 local)
    {
        var arm = Rotate3(World, local);
        return Ps2Add(Velocity, Ps2Cross(arm, Spin));
    }

    // Amedo 2026-09-30
    public Vector3 PointVelocityAt_289408(Vector3 point)
    {
        // 2026-12-13
        UpdateDerived();
        return Ps2Add(Velocity, Ps2Cross(Ps2Sub(point, Position), Spin));
    }

    public float EffectiveMass(Vector3 local, Vector3 n)
    {
        // 2026-12-13
        var localNormal = Rotate3(Inverse, n);
        var worldTurn = Rotate3(World, Ps2Cross(localNormal, local));
        var spinChange = Rotate3(InvInertiaWorld, worldTurn);
        var arm = Rotate3(World, local);
        var c = Ps2Cross(arm, spinChange);
        return Ps2Add(Ps2Add(Ps2Add(Ps2Mul(c.X, n.X), Ps2Mul(c.Y, n.Y)), Ps2Mul(c.Z, n.Z)), InvMass);
    }

    // 2026-12-13
    private static float SoftenedRestitution(float restitution, float softness, float closing)
    {
        if (softness != 0f)
        {
            float squared = Ps2Mul(closing, closing);
            restitution = Ps2Mul(restitution, Ps2Div(squared, Ps2Add(squared, softness)));
        }
        return restitution;
    }

    // 2026-12-13
    private static float ContactImpulse(float restitution, float closing, float response) =>
        Ps2Div(Ps2Mul(-Ps2Add(restitution, 1f), closing), response);

    public float ImpulseMagnitude(Vector3 local, Vector3 n, float e, float k)
    {
        // 2026-12-13
        UpdateDerived();
        UpdateDerived();
        float closing = Ps2Dot(LocalPointVelocity(local), n);
        if (0f < closing) return 0f;
        e = SoftenedRestitution(e, k, closing);
        return ContactImpulse(e, closing, EffectiveMass(local, n));
    }

    // 2026-12-13
    public float PairImpulse_28AB68(float e, float k, in Vector3 local, RigidBody other, in Vector3 otherLocal, in Vector3 n)
    {
        UpdateDerived();
        UpdateDerived();
        var pointVelocity = LocalPointVelocity(local);
        other.UpdateDerived();
        var otherVelocity = other.LocalPointVelocity(otherLocal);
        float closing = Ps2Dot(Ps2Sub(otherVelocity, pointVelocity), n);
        if (0f < closing) return 0f;
        e = SoftenedRestitution(e, k, closing);
        float response = EffectiveMass(local, n);
        response = Ps2Add(response, other.EffectiveMass(otherLocal, n));
        return ContactImpulse(e, closing, response);
    }

    public void ApplyImpulse_289CC0(Vector3 j, Vector3 local) // Amedo
    {
        // 2026-12-13
        UpdateDerived();
        Momentum = Ps2Add(Momentum, j);
        Flags |= MomentumDirty;
        var jb = Rotate3(Inverse, j);
        var worldTurn = Rotate3(World, Ps2Cross(local, jb));
        ImpulseTrail = Ps2Add(Ps2Mul(ImpulseTrail, 0.7f), Ps2Mul(worldTurn, 0.3f));
        AngularMomentum = Ps2Sub(AngularMomentum, worldTurn);
        Flags |= OrientationDirty;
        ImpulseSum = Ps2Add(ImpulseSum, Ps2Sqrt(LengthSquared_18AE00(j)));
    }

    // Amedo
    public void SetInstancePosition_291B60(Vector3 position)
    {
        Position = Ps2Add(position, ComOffset); // 2026-12-13
        Inverse = RigidInverse_18E808(World); // 2026-12-13
    }

    // Amedo
    public void SetPosition_2914B0(Vector3 position)
    {
        Position = position;
        Inverse = RigidInverse_18E808(World); // 2026-12-13
    }

    // Amedo
    public void SetCenterOfMass_28B6F0(Vector3 com)
    {
        var d = Rotate3(World, Ps2Sub(com, ComOffset)); // 2026-12-13
        Position = Ps2Add(Position, d); // 2026-12-13
        Inverse = RigidInverse_18E808(World); // 2026-12-13
        ComOffset = com;
        if (IsBox && BuildHulls is { } build) Hulls = build();
    }

    // Amedo
    public void Spring_28A198(in Vector3 target, in Vector3 local, bool pullOnly, float length, float stiffness, float damping)
    {
        // 2026-12-13
        var direction = Ps2Sub(target, Transform3(World, local));
        float stretch = Ps2Sub(Ps2Sqrt(LengthSquared_18AE00(direction)), length);
        if (pullOnly && stretch < 0f) return;
        direction = Ps2Mul(direction, InverseLength(direction));
        UpdateDerived();
        var v = LocalPointVelocity(local);
        float pull = Ps2Sub(Ps2Mul(stretch, stiffness), Ps2Mul(Ps2Dot(v, direction), damping));
        AddForce_2918B0(Ps2Mul(direction, pull), local);
    }

    // Amedo
    public void LevelSpring_28A4F0(in Vector3 target, in Vector3 local, float stiffness, float damping, float sideways)
    {
        // 2026-12-13
        var p = Transform3(World, local);
        var flat = new Vector3(Ps2Sub(target.X, p.X), 0f, Ps2Sub(target.Z, p.Z));
        float height = Ps2Sub(target.Y, p.Y);
        float distance = Ps2Sqrt(Ps2Add(Ps2Mul(flat.X, flat.X), Ps2Mul(flat.Z, flat.Z)));
        flat = Ps2Mul(flat, InverseLength(flat));
        UpdateDerived();
        var v = LocalPointVelocity(local);
        float lift = Ps2Sub(Ps2Mul(height, stiffness), Ps2Mul(v.Y, damping));
        float pull = Ps2Sub(Ps2Mul(distance, Ps2Mul(stiffness, sideways)), Ps2Mul(Ps2Mul(Ps2Dot(v, flat), damping), sideways));
        AddForce_2918B0(new Vector3(
            Ps2Add(Ps2Mul(0f, lift), Ps2Mul(flat.X, pull)),
            Ps2Add(Ps2Mul(1f, lift), Ps2Mul(flat.Y, pull)),
            Ps2Add(Ps2Mul(0f, lift), Ps2Mul(flat.Z, pull))), local);
    }

    // Amedo 2026-09-29
    public void AddForce_2918B0(Vector3 force, Vector3 local)
    {
        // 2026-12-13
        var localPush = Rotate3(Inverse, force);
        UpdateDerived();
        Force = Ps2Add(Force, Rotate3(World, localPush));
        Torque = Ps2Add(Torque, Rotate3(World, Ps2Cross(localPush, local)));
    }

    // 2026-12-13
    private void AddForceTo(in Vector3 push, in Vector3 point, ref Vector3 force, ref Vector3 torque)
    {
        var localPush = Rotate3(Inverse, push);
        var localPoint = Transform3(Inverse, point);
        UpdateDerived();
        force = Ps2Add(force, Rotate3(World, localPush));
        torque = Ps2Add(torque, Rotate3(World, Ps2Cross(localPush, localPoint)));
    }

    // Amedo 2026-09-29
    public void AddForceAtPoint_289F08(Vector3 force, Vector3 point) => AddForceTo(force, point, ref Force, ref Torque); // 2026-12-13

    public void ApplyForceAt(Vector3 force, Vector3 point) => AddForceTo(force, point, ref Force2, ref Torque2); // 2026-12-13

    public Matrix4x4 WorldInertia()
    {
        // 2026-12-13
        var m = Inverse;
        m.M11 = Ps2Mul(m.M11, Inertia.X); m.M12 = Ps2Mul(m.M12, Inertia.X); m.M13 = Ps2Mul(m.M13, Inertia.X);
        m.M21 = Ps2Mul(m.M21, Inertia.Y); m.M22 = Ps2Mul(m.M22, Inertia.Y); m.M23 = Ps2Mul(m.M23, Inertia.Y);
        m.M31 = Ps2Mul(m.M31, Inertia.Z); m.M32 = Ps2Mul(m.M32, Inertia.Z); m.M33 = Ps2Mul(m.M33, Inertia.Z);
        return Mul_18E5A0(m, World);
    }

    public void SpinFriction(Vector3 j, Vector3 targetSpin, float twist, float roll)
    {
        // 2026-12-13
        var inertia = WorldInertia();
        var change = Rotate3(inertia, Ps2Sub(targetSpin, Spin));
        var axis = Ps2Mul(j, InverseLength(j));
        float aboutAxis = Ps2Dot(axis, change);
        var a = Ps2Mul(axis, aboutAxis);
        float most = Ps2Mul(Ps2Sqrt(LengthSquared_18AE00(j)), twist);
        if (most < Ps2Sqrt(LengthSquared_18AE00(a)))
        {
            float scale = InverseLength(a);
            a = new Vector3(Ps2Mul(Ps2Mul(a.X, scale), most), Ps2Mul(Ps2Mul(a.Y, scale), most), Ps2Mul(Ps2Mul(a.Z, scale), most));
        }
        aboutAxis = Ps2Dot(axis, change);
        var b = Ps2Sub(change, Ps2Mul(axis, aboutAxis));
        most = Ps2Mul(Ps2Sqrt(LengthSquared_18AE00(j)), roll);
        if (most < Ps2Sqrt(LengthSquared_18AE00(b)))
        {
            float scale = InverseLength(b);
            b = new Vector3(Ps2Mul(Ps2Mul(b.X, scale), most), Ps2Mul(Ps2Mul(b.Y, scale), most), Ps2Mul(Ps2Mul(b.Z, scale), most));
        }
        AngularMomentum = Ps2Add(AngularMomentum, a);
        AngularMomentum = Ps2Add(AngularMomentum, b);
    }

    // 2026-12-13
    public void PushOut_28D330(Vector3 push, bool limited)
    {
        var half = Ps2Mul(push, 0.5f);
        Correction = Ps2Add(Correction, half);
        CorrectionSum = Ps2Add(CorrectionSum, Ps2Sqrt(LengthSquared_18AE00(half)));
        if (limited)
        {
            CorrectCapped_28D450(half);
            return;
        }
        Position = Ps2Add(Position, half);
        Inverse = RigidInverse_18E808(World);
    }

    public bool TerrainContacts(CollisionWorld world, Action<CollisionWorld.Triangle, Vector3>? water, out bool wet)
    {
        wet = false;
        if ((Flags2 & NoTerrain) != 0) return false;
        if (IsBox) return BoxTerrainContacts(world, water, out wet);
        Cache_291A48(); // 2026-12-13
        UpdateDerived();
        var reach = new Vector3(Radius);
        var center = Position;
        var min = Ps2Sub(center, reach); // 2026-12-13
        var max = Ps2Add(center, reach); // 2026-12-13
        var margin = new Vector3(0.01f);
        Terrain.Refresh(world, min - margin, max + margin);
        float deepest = 0f;
        var scale = Matrix4x4.CreateScale(Ps2Div(1f, Ellipsoid.X), Ps2Div(1f, Ellipsoid.Y), Ps2Div(1f, Ellipsoid.Z)); // 2026-12-13
        foreach (var tri in Terrain.Triangles)
        {
            var local = CollisionWorld.TransformCollisionHit_281E50(tri, Inverse); // 2026-12-13
            if (IsEllipsoid) local = CollisionWorld.TransformCollisionHit_281E50(local, scale); // 2026-12-13
            if (!CollisionWorld.SphereTouchesTriangle_27F980(Radius, local, Vector3.Zero, out var pushed)) continue; // 2026-12-07
            var surface = world.SurfaceAt(tri.Surface);
            if (((surface.Mask >> 6) & 1) != 0)
            {
                // 2026-12-13
                float inverse = InverseLength(pushed);
                float back = -Radius;
                var contact = new Vector3(Ps2Mul(Ps2Mul(pushed.X, inverse), back), Ps2Mul(Ps2Mul(pushed.Y, inverse), back), Ps2Mul(Ps2Mul(pushed.Z, inverse), back));
                var push = pushed;
                if (IsEllipsoid) push = new Vector3(Ps2Mul(push.X, Ellipsoid.X), Ps2Mul(push.Y, Ellipsoid.Y), Ps2Mul(push.Z, Ellipsoid.Z));
                var pushWorld = Rotate3(World, push);
                PushOut_28D330(pushWorld, false);
                var normal = Ps2Mul(push, InverseLength(push));
                if (IsEllipsoid)
                {
                    normal = new Vector3(Ps2Div(normal.X, Ellipsoid.X), Ps2Div(normal.Y, Ellipsoid.Y), Ps2Div(normal.Z, Ellipsoid.Z));
                    contact = new Vector3(Ps2Mul(contact.X, Ellipsoid.X), Ps2Mul(contact.Y, Ellipsoid.Y), Ps2Mul(contact.Z, Ellipsoid.Z));
                }
                normal = Rotate3(World, normal);
                normal = Ps2Mul(normal, InverseLength(normal));
                Decelerate(Decel, 1f);
                Flags2 |= ContactThisStep;
                SurfaceContact_28B7E8(contact, normal, surface);
                Flags |= TouchA;
                Contact?.Invoke(tri); // Amedo 2026-09-29
                continue;
            }
            wet = true;
            water?.Invoke(tri, Position);
            if (0f < Buoyancy)
            {
                // 2026-12-13
                var sunk = IsEllipsoid ? new Vector3(Ps2Mul(pushed.X, Ellipsoid.X), Ps2Mul(pushed.Y, Ellipsoid.Y), Ps2Mul(pushed.Z, Ellipsoid.Z)) : pushed;
                float depth = Rotate3(World, sunk).Y;
                if (deepest < depth) deepest = depth;
            }
            Flags |= TouchA;
            Contact?.Invoke(tri); // Amedo 2026-09-29
        }
        if (wet && 0f < deepest)
            ApplyForceAt(new Vector3(0f, Ps2Sub(Ps2Mul(Ps2Mul(deepest, Mass), Buoyancy), Ps2Mul(Velocity.Y, 0.3f)), 0f), Position); // 2026-12-13
        return true;
    }

    private bool BoxTerrainContacts(CollisionWorld world, Action<CollisionWorld.Triangle, Vector3>? water, out bool wet) // Amedo 2026-09-27
    {
        wet = false;
        Hulls ??= BuildHulls?.Invoke();
        if (Hulls is not { Count: > 0 } hulls) return true;
        float ownerY = Ps2Sub(Position, Rotate3(World, ComOffset)).Y; // 2026-12-13
        var (ownerMin, ownerMax) = OwnerBox?.Invoke() ?? (new Vector3(ownerY), new Vector3(ownerY)); // Amedo
        float deepest = 0f;
        foreach (var hull in hulls)
        {
            Cache_291A48(); // 2026-12-13
            var (min, max) = hull.Bounds(World);
            UpdateDerived();
            Terrain.Refresh(world, min, max);
            foreach (var tri in Terrain.Triangles)
            {
                CollisionWorld.TriangleBounds_201400(out var tmin, out var tmax, tri.A, tri.B, tri.C); // 2026-12-14
                if (!CollisionWorld.Overlap(tmin, tmax, min, max)) continue;
                if (hull.HullSideOfPlane_2003E0(World, HullQueries.PlaneFrom3_18D0A0(tri.A, tri.B, tri.C)) != 0) continue; // 2026-12-13
                Vector3 push = default, contact = default;
                if (!hull.HullTriangleContact_282C18(tri, World, ref push, ref contact)) continue; // 2026-12-13
                var surface = world.SurfaceAt(tri.Surface);
                if (((surface.Mask >> 6) & 1) != 0)
                {
                    var normal = Ps2Mul(push, InverseLength(push)); // 2026-12-13
                    PushOut_28D330(push, false); // 2026-12-13
                    Flags2 |= ContactThisStep;
                    SurfaceContact_28B7E8(Transform3(Inverse, contact), normal, surface); // 2026-12-13
                    Decelerate(Decel, 1f);
                    Flags |= TouchA;
                    Contact?.Invoke(tri); // Amedo 2026-11-30
                    continue;
                }
                wet = true;
                water?.Invoke(tri, contact);
                if (!(0f < Buoyancy)) continue; // 2026-12-13
                float depth = Ps2Sub(contact.Y, ownerMin.Y); // 2026-12-13
                if (deepest < depth)
                {
                    WaterLevel = contact.Y;
                    deepest = depth;
                }
                Flags |= TouchA;
                Contact?.Invoke(tri); // Amedo 2026-11-30
            }
        }
        if (0f < Buoyancy && (wet ? 0f < deepest : ownerMax.Y < WaterLevel)) BoxFloat?.Invoke(); // Amedo
        return true;
    }

    public Action? BoxFloat;
    public Func<(Vector3 Min, Vector3 Max)>? OwnerBox; // Amedo

    // Amedo 2026-09-29
    public bool ContactHull_28E900(ConvexHull hull, Matrix4x4 m, out Vector3 push, out Vector3 contact, out Vector3 normal)
    {
        push = contact = normal = Vector3.Zero;
        // 2026-12-13
        Vector3 min = Position, max = Position;
        CollisionWorld.GrowBox_1FF8F8(Radius, ref min, ref max);
        var (hmin, hmax) = hull.Bounds(m);
        if (!CollisionWorld.Overlap(min, max, hmin, hmax)) return false;
        float back = -Radius;
        if (IsEllipsoid)
        {
            var radii = new Vector4(Ps2Mul(Radius, Ellipsoid.X), Ps2Mul(Radius, Ellipsoid.Y), Ps2Mul(Radius, Ellipsoid.Z), 1f);
            if (!HullQueries.EllipsoidTouchesHull_1FD178(hull, World, radii, m, out var push4, out var normal4)) return false; // 2026-12-07
            push = new Vector3(push4.X, push4.Y, push4.Z);
            normal = new Vector3(normal4.X, normal4.Y, normal4.Z);
            var point = Rotate3(RigidInverse_18E808(World), push);
            contact = Ps2Mul(Ps2Mul(point, InverseLength(point)), back);
            return true;
        }
        var local = Transform3(RigidInverse_18E808(m), Position);
        if (!HullQueries.SphereInHull_200890(Radius, hull, new Vector4(local, 1f), out var pushed4)) return false; // 2026-12-07
        push = Rotate3(m, new Vector3(pushed4.X, pushed4.Y, pushed4.Z));
        normal = Ps2Mul(push, InverseLength(push));
        contact = Ps2Mul(Rotate3(RigidInverse_18E808(World), normal), back);
        return true;
    }

    // Amedo 2026-10-01
    public float ImpulseMagnitude_28AE38(in Vector3 local, in Vector3 surfaceVelocity, in Vector3 n, float e, float k)
    {
        // 2026-12-13
        UpdateDerived();
        UpdateDerived();
        float closing = Ps2Dot(Ps2Sub(surfaceVelocity, LocalPointVelocity(local)), n);
        if (0f < closing) return 0f;
        e = SoftenedRestitution(e, k, closing);
        return ContactImpulse(e, closing, EffectiveMass(local, n));
    }

    // Amedo 2026-10-01
    public void RespondMoving_28C358(in Vector3 point, in Vector3 n, in Vector3 surfaceVelocity, in Vector3 surfaceSpin)
    {
        float grip = MathF.Min(1f, Grip), twist = MathF.Min(1f, Twist), roll = MathF.Min(1f, Roll);
        // 2026-12-13
        var local = Transform3(Inverse, point);
        float j = ImpulseMagnitude_28AE38(local, surfaceVelocity, n, Bounce, BounceK);
        ApplyImpulse_289CC0(Ps2Mul(n, -j), local);
        float limit = Ps2Mul(j, grip);
        UpdateDerived();
        var slide = Ps2Sub(LocalPointVelocity(local), surfaceVelocity);
        slide = Ps2Sub(slide, Ps2Mul(n, Ps2Dot(slide, n)));
        var dir = Ps2Mul(slide, InverseLength(slide));
        var friction = Ps2Mul(dir, -ImpulseMagnitude_28AE38(local, surfaceVelocity, dir, 0f, 0f));
        if (limit < Ps2Sqrt(LengthSquared_18AE00(friction)))
        {
            float scale = InverseLength(friction);
            friction = new Vector3(Ps2Mul(Ps2Mul(friction.X, scale), limit), Ps2Mul(Ps2Mul(friction.Y, scale), limit), Ps2Mul(Ps2Mul(friction.Z, scale), limit));
        }
        ApplyImpulse_289CC0(friction, local);
        SpinFriction(friction, surfaceSpin, twist, roll);
    }

    // Amedo 2026-10-01
    public void CorrectCapped_28D450(Vector3 v)
    {
        // 2026-12-13
        float length = Ps2Sqrt(LengthSquared_18AE00(v));
        InstanceCorrection = Ps2Add(InstanceCorrection, v);
        float pushed = Ps2Sqrt(LengthSquared_18AE00(InstanceCorrection));
        Vector3 move;
        if (0.2f < pushed)
        {
            float left = Ps2Sub(0.2f, Ps2Sub(pushed, length));
            if (!(0f < left)) return;
            float inverse = InverseLength(v);
            move = new Vector3(Ps2Mul(Ps2Mul(v.X, inverse), left), Ps2Mul(Ps2Mul(v.Y, inverse), left), Ps2Mul(Ps2Mul(v.Z, inverse), left));
        }
        else move = v;
        Position = Ps2Add(Position, Ps2Mul(move, 0.5f));
        Inverse = RigidInverse_18E808(World);
    }

    // Amedo
    public void SurfaceContact_28B7E8(Vector3 contact, Vector3 normal, CollisionWorld.Surface surface)
    {
        // 2026-12-13
        float limitK = MathF.Min(surface.Grip, Grip);
        float twist = Ps2Mul(Twist, surface.Twist);
        float roll = Ps2Mul(Roll, surface.Roll);
        float j = ImpulseMagnitude(contact, normal, Ps2Mul(Bounce, surface.Bounce), BounceK);
        var impulse = Ps2Mul(normal, j);
        ApplyImpulse_289CC0(impulse, contact);
        if (((surface.Mask >> 8) & 1) != 0) SurfaceEvent?.Invoke(surface); // Amedo 2026-09-30
        var before = Velocity;
        if ((Flags2 & ContactThisStep) != 0)
        {
            var change = Ps2Mul(impulse, InvMass);
            if (1.8f < LengthSquared_18AE00(change))
            {
                bool played = OnLanded?.Invoke(surface, Transform3(World, contact), change) ?? false;
                Flags2 = played ? Flags2 | HardImpact : Flags2 & ~HardImpact;
            }
        }
        UpdateDerived();
        var slide = -LocalPointVelocity(contact);
        slide = Ps2Sub(slide, Ps2Mul(normal, Ps2Dot(slide, normal)));
        if (0.01f < Ps2Sqrt(LengthSquared_18AE00(slide)))
        {
            float limit = Ps2Mul(j, limitK);
            slide = Ps2Mul(slide, InverseLength(slide));
            var friction = Ps2Mul(slide, ImpulseMagnitude(contact, slide, 0f, 0f));
            if (limit < Ps2Sqrt(LengthSquared_18AE00(friction)))
            {
                float scale = InverseLength(friction);
                friction = new Vector3(Ps2Mul(Ps2Mul(friction.X, scale), limit), Ps2Mul(Ps2Mul(friction.Y, scale), limit), Ps2Mul(Ps2Mul(friction.Z, scale), limit));
            }
            ApplyImpulse_289CC0(friction, contact);
        }
        var at = Transform3(World, contact);
        if (!IsBox)
        {
            bool played = OnScraped?.Invoke(surface, at, Ps2Mul(before, 0.3f)) ?? false;
            Flags2 = played ? Flags2 | ScrapedStep : Flags2 & ~ScrapedStep;
        }
        else if ((Flags2 & HardImpact) == 0)
        {
            bool played = OnLandedHard?.Invoke(surface, at, before) ?? false;
            Flags2 = played ? Flags2 | LandedHardStep : Flags2 & ~LandedHardStep;
        }
        SpinFriction(impulse, Vector3.Zero, twist, roll);
    }

    // Amedo 2026-09-29
    public bool CanChangeChunk_28D698(bool ready, Matrix4x4 obj, Vector4 kept)
    {
        // 2026-12-13
        if (!ready)
        {
            World.M41 = kept.X; World.M42 = kept.Y; World.M43 = kept.Z; World.M44 = kept.W;
            Inverse = RigidInverse_18E808(World);
            Velocity = Ps2Mul(Velocity, 0.8f);
            Flags &= ~MomentumDirty;
            Momentum = Ps2Mul(Velocity, Mass);
            UpdateDerived();
            SetSpin_289528(Ps2Mul(Spin, 0.8f));
            return false;
        }
        var momentum = TransformVectorThroughLink_1E9A60(new Vector4(Momentum, 1f), obj, false);
        Momentum = new Vector3(momentum.X, momentum.Y, momentum.Z);
        var angular = TransformVectorThroughLink_1E9A60(new Vector4(AngularMomentum, 1f), obj, false);
        AngularMomentum = new Vector3(angular.X, angular.Y, angular.Z);
        var turn = QuatToMatrix_18E620(Orientation);
        turn.M41 = 0f; turn.M42 = 0f; turn.M43 = 0f; turn.M44 = 1f;
        turn = RigidInverse_18E808(turn);
        turn = Mul_18E5A0(turn, obj);
        turn = RigidInverse_18E808(turn);
        Orientation = MatrixToQuat_186900(turn);
        var position = TransformVectorThroughLink_1E9A60(new Vector4(World.M41, World.M42, World.M43, World.M44), obj, true);
        World.M41 = position.X; World.M42 = position.Y; World.M43 = position.Z; World.M44 = position.W;
        Inverse = RigidInverse_18E808(World);
        Flags |= MomentumDirty | OrientationDirty;
        return true;
    }

    // Amedo
    public void MoveBy_291500(Vector3 d)
    {
        Position = Ps2Add(Position, d); // 2026-12-13
        Inverse = RigidInverse_18E808(World); // 2026-12-13
    }

    // Amedo
    public void SetEllipsoid_292348(float x, float y, float z)
    {
        IsEllipsoid = true;
        Radius = x;
        if (x < y) Radius = y;
        if (Radius < z) Radius = z;
        float r = Radius;
        Ellipsoid = new Vector3(Ps2Div(x, r), Ps2Div(y, r), Ps2Div(z, r)); // 2026-12-13
    }

    // Amedo
    public void Slow_291650(float amount, float dt)
    {
        // 2026-12-13
        float keep = Ps2Sub(1f, Ps2Mul(Ps2Mul(amount, dt), 60f));
        if (keep < 0f) keep = 0f;
        Momentum = Ps2Mul(Momentum, keep);
        AngularMomentum = Ps2Mul(AngularMomentum, keep);
        Flags |= MomentumDirty;
    }

    // Amedo 2026-09-30
    public void SetVelocity_2915D0(Vector3 v)
    {
        Velocity = v;
        Flags &= ~MomentumDirty;
        Momentum = Ps2Mul(v, Mass); // 2026-12-13
        UpdateDerived();
    }

    // Amedo 2026-09-30
    public void SetSpin_289528(Vector3 spin)
    {
        Spin = spin;
        AngularMomentum = Rotate3(WorldInertia(), Spin); // 2026-12-13
    }

    // Amedo
    public void Stop_291398()
    {
        SetSpin_289528(Vector3.Zero);
        SetVelocity_2915D0(Vector3.Zero);
    }

    // Amedo 2026-09-30
    public void SetOrientation_291588(Matrix4x4 m)
    {
        Orientation = MatrixToQuat_186900(Transpose3(m)); // 2026-12-13
        Flags |= MomentumDirty | OrientationDirty;
    }

    // 2026-12-13
    private static Matrix4x4 Transpose3(in Matrix4x4 m) =>
        new(m.M11, m.M21, m.M31, 0f, m.M12, m.M22, m.M32, 0f, m.M13, m.M23, m.M33, 0f, 0f, 0f, 0f, 1f);

    // 2026-12-13
    public Matrix4x4 InstanceMatrix_28CC38()
    {
        var com = Rotate3(World, ComOffset);
        var scene = World;
        scene.M41 = Ps2Sub(World.M41, com.X); scene.M42 = Ps2Sub(World.M42, com.Y); scene.M43 = Ps2Sub(World.M43, com.Z);
        return scene;
    }
}
