using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// 2026-12-15
public sealed class PacketMotion
{
    public const uint TranslationDone = 0x1, RotationDone = 0x2, Unused2 = 0x4, Unused3 = 0x8, Unused4 = 0x10;

    public float Duration_0;
    public float InverseDuration_4;
    public uint Bits_8;
    public float Speed_C;
    public float ChaseSpeed_10;
    public Vector4 Velocity_20;
    public Vector4 StartVelocity_30;
    public float TurnSpeed_40;
    public Vector4 Turn_50;

    // 2026-12-15
    public PacketMotion Construct_20E700()
    {
        Reset_20E750();
        return this;
    }

    // 2026-12-15
    public void Reset_20E750()
    {
        Duration_0 = 0f;
        InverseDuration_4 = 0f;
        TurnSpeed_40 = 0f;
        ChaseSpeed_10 = 0f;
        Bits_8 = Bits_8 & ~TranslationDone & ~RotationDone & ~Unused2 & ~Unused3 & ~Unused4;
        Speed_C = 0f;
        StartVelocity_30 = GameMath.DefaultBoxMin_3234D0;
        StartVelocity_30.W = 1f;
        Velocity_20 = GameMath.DefaultBoxMin_3234D0;
        Velocity_20.W = 1f;
        Turn_50.Y = 0f;
        Turn_50.W = 0f;
        Turn_50.Z = 0f;
        Turn_50.X = 0f;
    }

    // 2026-12-15
    public void Stop_20E910()
    {
        Velocity_20 = GameMath.DefaultBoxMin_3234D0;
        Velocity_20.W = 1f;
        Speed_C = 0f;
    }

    // 2026-12-15
    public bool Has(uint bit) => (Bits_8 & bit) != 0;

    // 2026-12-15
    public void Set(uint bit, bool on) => Bits_8 = on ? Bits_8 | bit : Bits_8 & ~bit;
}

// 2026-12-15
public sealed class PacketMove
{
    public Vector4 Start_0;
    public Vector4 Target_10;
    public Vector4 Direction_20;
    public Vector4 Wander_40;
    public PacketMotion? Motion_50;
    public float Distance_54;

    // 2026-12-15
    public PacketMove Construct_20E640()
    {
        Reset_20E690();
        return this;
    }

    // 2026-12-15
    public void Reset_20E690()
    {
        Target_10 = GameMath.DefaultBoxMin_3234D0;
        Target_10.W = 1f;
        Wander_40 = GameMath.DefaultBoxMin_3234D0;
        Wander_40.W = 1f;
    }
}

// 2026-12-15
public sealed class PacketTurn
{
    public PacketMotion? Motion_0;
    public Vector4 Start_10;
    public Vector4 Target_20;
    public Vector4 Unused_30;

    // 2026-12-15
    public PacketTurn Construct_20F228()
    {
        Reset_20F278();
        return this;
    }

    // 2026-12-15
    public void Reset_20F278()
    {
        Target_20.Y = 0f;
        Target_20.W = 0f;
        Target_20.Z = 0f;
        Target_20.X = 0f;
        Unused_30.Y = 0f;
        Unused_30.W = 0f;
        Unused_30.Z = 0f;
        Unused_30.X = 0f;
    }
}

// 2026-12-15
public sealed class PacketForces
{
    public const ulong NegativeDeceleration = 0x2, KindMask = 0x3C;
    public const int KindShift = 2;
    public const ulong KindSpring = 0, KindMade = 1, KindChase = 3;

    public Vector4 Velocity_20;
    public Vector4 Unused_30;
    public float Parameter0_40;
    public float Parameter1_44;
    public float Parameter2_48;
    public float Parameter3_4C;
    public PacketMotion? Motion_50;
    public ulong Bits_58;

    // 2026-12-15
    public PacketForces Construct_20F0E8()
    {
        Reset_20F138();
        return this;
    }

    // 2026-12-15
    public void Reset_20F138()
    {
        Parameter0_40 = 0f;
        Parameter1_44 = 0f;
        Parameter2_48 = 0f;
        Bits_58 = Bits_58 & ~KindMask | KindMade << KindShift;
        Velocity_20 = GameMath.DefaultBoxMin_3234D0;
        Velocity_20.W = 1f;
        Unused_30.Y = 0f;
        Unused_30.W = 0f;
        Unused_30.Z = 0f;
        Unused_30.X = 0f;
    }

    // 2026-12-15
    public void SetKind(ulong kind) => Bits_58 = Bits_58 & ~KindMask | kind << KindShift;
}
