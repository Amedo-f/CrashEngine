using System.Numerics;

namespace CrashEngine.Runtime.Physics;

// Amedo 2026-09-27
public sealed class PhysicsController
{
    public const ulong VerticalGravity = 1UL << 40;
    public const ulong FullGravity = 1UL << 41;
    public const ulong Inactive = 3UL << 42;
    public const ulong InPairList = 1UL << 44;
    public const ulong Damped = 1UL << 45;
    public const ulong Gripped = 1UL << 46;
    public const ulong HasB4 = 1UL << 47;
    public const ulong HasB8 = 1UL << 48;
    public const ulong Gravitates = 1UL << 49;
    public const ulong TouchedAgent = 1UL << 51;
    public const ulong TouchedTerrain = 1UL << 52;
    public const ulong TouchedTerrainNow = 1UL << 53;
    public const ulong Bit55 = 1UL << 55;
    public const ulong Launched = 1UL << 56;
    public const ulong Bit57 = 1UL << 57;
    public const ulong LaunchTimed = 1UL << 58; // Amedo
    public const ulong Airborne = 1UL << 59;
    public const ulong MaxTiltSet = 1UL << 60;
    public const ulong TiltPowerSet = 1UL << 61;
    public const ulong Bounces = 1UL << 62;

    public const ulong StateFloor = 0x2;
    public const ulong StateWall = 0x20;
    public const ulong StateSmoothNormal = 0x10;
    public const ulong StateSurfaceEvent = 0x100000;
    public const ulong StateHadContact = 0x1000000;
    public const ulong StateCounter = 0x7800;
    public const ulong StateRideCount = 0x78000; // Amedo
    public const ulong StateDeactivated = 0x400; // Amedo

    public ulong Flags = 0xFFFFFFFFUL;
    public ulong State = 0x87801;
    public Vector3 GroundNormal = Vector3.UnitY;
    public Vector3 ContactSum_50; // 2026-12-13
    public float ContactCount_60; // 2026-12-13
    public float Ratio = 1f;
    public float Gravity;
    public float Damping = 1f;
    public float Bounce;
    public float Grip = 1f;
    public float ParamB4;
    public float MaxTilt;
    public float ParamBC = 1f;
    public float AirTime;
    public float TurnTime_C4; // 2026-12-13
    public float Magnet_98; // 2026-12-13
    public float Magnet_9C; // Amedo
    public float GripNow;
    public TriangleCache? Terrain;
    public RigidBody? Body;
    public object? RideObject_80; // Amedo
    public object? Standing_84; // Amedo 2026-12-14
    public Vector3 RideLocal_70;

    public int PairType => (int)(Flags >> 32) & 0xF;
    public int TerrainType => (int)(Flags >> 36) & 0xF;
    public bool Has(ulong bit) => (Flags & bit) != 0;

    public ChunkRigidBodies? Lists_D8; // Amedo
    public ushort First_DC = 0xFFFF; // Amedo 2026-12-12
    public byte Second_DE = 0xFF; // Amedo 2026-12-12
    public object? Owner_94; // Amedo

    // Amedo
    public void SetPairTypeBits(int type) => Flags = (Flags & ~(0xFUL << 32)) | ((ulong)(type & 0xF) << 32);

    // Amedo
    public void SetTerrainTypeBits(int type) => Flags = (Flags & ~(0xFUL << 36)) | ((ulong)(type & 0xF) << 36);

    // 2026-12-13
    public void SetDamping_253A88(float v)
    {
        Flags |= Damped;
        Damping = v;
        if (Body is { } body) body.Damping = v;
    }

    // 2026-12-13
    public void SetBounce_253AB8(float v)
    {
        Flags |= Bounces;
        Bounce = v;
        if (Body is { } body) body.Decel = Damping;
    }

    // 2026-12-13
    public void SetGrip_253AE8(float v)
    {
        Grip = v;
        Flags |= Gripped;
        if (Body is { } body) body.Grip = v;
    }

    // 2026-12-13
    public void SetB4_253A48(float v)
    {
        ParamB4 = v;
        Flags |= HasB4;
        if (Body is { } body) body.Bounce = v;
    }

    // 2026-12-13
    public void SetSpinFriction_253B28(float v)
    {
        if (Body is not { } body) return;
        body.Roll = v;
        body.Twist = v;
    }

    // 2026-12-13
    public void RevertColliderMotion_253E48() => Flags &= ~(Launched | Bit57);

    public void SetB8(float v) { MaxTilt = v; Flags |= HasB8; }

    public void SetState(ulong bit, bool on) => State = on ? State | bit : State & ~bit;
}
