using System.Numerics;
using CrashEngine.Runtime.Physics;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Character.Vehicles;

// Amedo 2026-09-29
public abstract class Vehicle
{
    public const int Rollerbrawl = 1, Humiliskate = 3, Hoverboard = 5, Wrestle = 6, Kind7 = 7, Passenger = 8;
    public const uint BodyMask = 0x1A030; // 2026-12-14

    protected Vehicle(CharacterController owner, CharacterController? other, bool driver)
    {
        Owner = owner;
        Other = other;
        Driver = driver;
    }

    public CharacterController Owner { get; }
    public CharacterController? Other { get; private set; }
    public bool Driver { get; }
    public Matrix4x4 Frame = Matrix4x4.Identity;
    public Matrix4x4 AgentMatrix_50 = Matrix4x4.Identity; // 2026-12-14
    public Matrix4x4 OtherMatrix_90 = Matrix4x4.Identity; // 2026-12-14
    public float Height_D0; // 2026-12-14
    public bool Suspended; // Amedo

    public abstract int Kind { get; }
    public virtual bool HasBody => true; // 2026-12-14
    public virtual bool AllowsLook => true; // 2026-12-14
    public virtual bool KeepsGun => false; // Amedo
    public virtual (Vector3 Min, Vector3 Max) Box => (new Vector3(-1f), new Vector3(1f));
    public virtual Vector3? Velocity => Owner.Body5?.Velocity; // 2026-12-14
    public float Value_D0 => Height_D0; // 2026-12-14

    public virtual void SetPosition(Vector3 position) => SetBodyPosition_160120(position); // 2026-12-14
    public virtual void SetVelocity(Vector3 velocity) { }

    // 2026-12-14
    public virtual void Push_160168(Vector3 velocity, Matrix4x4? sourceNode)
    {
        if (sourceNode is not { } node || Owner.Body5 is not { } body) return;
        var push = Rotate3_18E4B8(node, new Vector4(velocity, 1f));
        var moving = body.Velocity;
        body.SetVelocity_2915D0(new Vector3(Ps2Add(moving.X, push.X), Ps2Add(moving.Y, push.Y), Ps2Add(moving.Z, push.Z)));
    }

    // 2026-12-14
    public virtual void Knock_15DF70(Vector4 push, CrashEngine.Core.PlaceTransform? from) { }

    // 2026-12-10
    public void ForgetOther_1602A0() => Other = null;

    // 2026-12-10
    protected Vector4 KeptPosition_C0 => Owner.Self is AgentLab.AgentLabAgent agent ? agent.KeptPosition_C0 : new Vector4(0f, 0f, 0f, 1f);
    public virtual bool UpdateFrames() => false;
    public virtual void Step(float dt) => PlaceRiders(); // 2026-12-14
    public virtual void Transfer(Matrix4x4 obj) { }
    public virtual void RefuseUnloadedCrossing() { } // 2026-12-04
    public virtual void Destroy() => RemoveBody_15FF58(); // 2026-12-14
    public virtual void SplashSphere_160278(out Vector3 position, out float radius) => Owner.SplashPoint_13F4C0(out position, out radius); // Amedo

    // 2026-12-14
    protected void Start_14EF90()
    {
        var place = Owner.GameMatrix;
        Frame = Matrix4x4.Identity;
        AgentMatrix_50 = Matrix4x4.Identity;
        OtherMatrix_90 = Matrix4x4.Identity;
        Height_D0 = 0f;
        RemoveBody_15FF58();
        if (HasBody)
        {
            var body = new RigidBody { Radius = 0.5f };
            body.SetBoxInertia_289630(1f, 1.3f, 1.3f, 1.3f);
            body.SetMatrix_291460(place);
            body.Flags2 &= ~RigidBody.SyncTransform;
            body.CollisionMask = BodyMask;
            Owner.Body5 = body;
        }
        UpdateFrames();
    }

    // 2026-12-14
    protected void PlaceRiders(bool matrixToQuat = false)
    {
        if (!UpdateFrames()) return;
        if (matrixToQuat) _ = MatrixToQuat_186900(AgentMatrix_50); // 2026-12-15
        Owner.SetNode_18AF40(AgentMatrix_50);
        PlaceOther(OtherMatrix_90);
    }

    // 2026-12-14
    protected virtual void PlaceOther(in Matrix4x4 m) => Other?.SetNode_18AF40(m);

    // 2026-12-14
    protected void RemoveBody_15FF58() => Owner.Body5 = null;

    // 2026-12-14
    private void SetBodyPosition_160120(Vector3 position) => Owner.Body5?.SetPosition_2914B0(position);

    // 2026-12-14
    protected static void AddGravity(RigidBody body)
    {
        body.Force.X = Ps2Add(body.Force.X, 0f);
        body.Force.Y = Ps2Add(body.Force.Y, Ps2Mul(body.Mass, -35f));
        body.Force.Z = Ps2Add(body.Force.Z, 0f);
    }

    // 2026-12-14
    protected static void MoveMatrix(ref Matrix4x4 m, in Vector4 offset)
    {
        m.M41 = Ps2Add(m.M41, offset.X);
        m.M42 = Ps2Add(m.M42, offset.Y);
        m.M43 = Ps2Add(m.M43, offset.Z);
    }

    // 2026-12-14
    protected static Matrix4x4 ScaledAlong(Matrix4x4 m, in Vector4 axis, float k, bool add, float spread)
    {
        Span<float> a = stackalloc float[3] { axis.X, axis.Y, axis.Z };
        Span<float> cells = stackalloc float[9] { m.M11, m.M12, m.M13, m.M21, m.M22, m.M23, m.M31, m.M32, m.M33 };
        for (int row = 0; row < 3; row++)
            for (int column = 0; column < 3; column++)
            {
                float part = Ps2Mul(Ps2Mul(k, a[row]), a[column]);
                ref float cell = ref cells[row * 3 + column];
                cell = add ? Ps2Mul(Ps2Add(cell, part), spread) : Ps2Sub(cell, part);
            }
        m.M11 = cells[0]; m.M12 = cells[1]; m.M13 = cells[2];
        m.M21 = cells[3]; m.M22 = cells[4]; m.M23 = cells[5];
        m.M31 = cells[6]; m.M32 = cells[7]; m.M33 = cells[8];
        return m;
    }
}

// Amedo 2026-09-29
public sealed class PassengerVehicle : Vehicle
{
    public PassengerVehicle(int kind, CharacterController owner, CharacterController driver) : base(owner, driver, false) => Kind = kind;

    public override int Kind { get; }
    public override bool HasBody => false; // 2026-12-14

    // 2026-12-14
    public override void Push_160168(Vector3 velocity, Matrix4x4? sourceNode) { }

    // Amedo
    public override void SplashSphere_160278(out Vector3 position, out float radius) =>
        (Other ?? Owner).SplashPoint_13F4C0(out position, out radius);
}
