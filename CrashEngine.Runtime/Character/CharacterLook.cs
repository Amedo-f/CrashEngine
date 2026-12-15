using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Character;

// Amedo 2026-12-14
public interface ILookAgent
{
    int Kind();
    bool LookingNowhere();
    bool HeadTrackingFollowed();
    bool Crouching();
    Matrix4x4 HeadMatrix();
    Matrix4x4 PlaceMatrix();
    int ContextAdvance();
}

// 2026-12-14
public sealed class CharacterLook
{
    public const int Bones = 5;
    private const int CharacterCrash = 0, CharacterMecha = 5, MechaArm = 0xE, MechaArmEnd = 0x12;
    private const float ArmRadiansPerSecond = 1.3f, RelaxRadiansPerSecond = 32f;
    private const float FollowStiffness = 26f, FollowDamping = 5.6f, RestStiffness = 20f, RestDamping = 5f;
    private const float CarryLeanBase = 0.56f, CarryLeanScale = -5f, CarryYawShare = -1.1f, CarryPitchShare = -1.2f;
    private const float FreeLookLeast = 0.01f, FreeLookPitchSpeed = 5f, FreeLookYawSpeed = -8f, FollowCosine = 0.7f;
    private const float ArmAhead = 1000f, AimAxisLeast = 5e-05f, LengthEpsilon = 2.4999998e-09f, MechaShare = 0.25f;
    private static readonly float SecondsPerClockUnit = AnimationPlayback.SecondsPerClockUnit;
    private static readonly float[] StandingShares = { 0.25f, 0.4f, 0.3f, 0.2f, 0.2f };
    private static readonly float[] CarryShares = { -0.3f, -0.3f, 0.05f, 0.35f, 0.35f };

    public ILookAgent? Agent_4;
    public bool Attached_8;
    public float CarrySide_C, CarryForward_10, CarrySize_14;
    public bool Carrying_18;
    public Vector4 LookPoint_20;
    public bool LooksAtPoint_30;
    public float FreeLookX_34, FreeLookY_38;
    public float PitchMin_3C, PitchMax_40, CarryPitchMax_44, YawMin_48, YawMax_4C;
    public float Pitch_50, Yaw_54, PitchSpeed_58, YawSpeed_5C, RestSeconds_60;
    public Quaternion Aim_70 = Quaternion.Identity;
    public Vector4 AimPoint_80;
    public bool HasAimPoint_90;
    public readonly int[] Angles0_94 = new int[3], Angles1_A0 = new int[3], Angles2_AC = new int[3], Angles3_B8 = new int[3], Angles4_C4 = new int[3];
    private readonly int[][] _angles;
    private readonly int[][] _targets = { new int[3], new int[3], new int[3], new int[3], new int[3] };
    private Quaternion _aimBefore = Quaternion.Identity;

    public CharacterLook() => _angles = new[] { Angles0_94, Angles1_A0, Angles2_AC, Angles3_B8, Angles4_C4 }; // Amedo

    public float DeathTimer { get => RestSeconds_60; set => RestSeconds_60 = value; } // Amedo

    // 2026-12-14
    public void Construct_1473A0(ILookAgent agent)
    {
        Attached_8 = false;
        Agent_4 = agent;
        PitchMax_40 = 0.5f;
        YawMin_48 = -1f;
        YawMax_4C = 1f;
        PitchMin_3C = -1f;
        Reset_147410();
        CarryPitchMax_44 = GameMath.Ps2Add(PitchMax_40, PitchMax_40);
    }

    // 2026-12-14
    public void Reset_147410()
    {
        Pitch_50 = 0f;
        Yaw_54 = 0f;
        PitchSpeed_58 = 0f;
        YawSpeed_5C = 0f;
        CarrySide_C = 0f;
        CarryForward_10 = 0f;
        Carrying_18 = false;
        LookPoint_20.X = GameMath.DefaultBoxMin_3234D0.X;
        LookPoint_20.Y = GameMath.DefaultBoxMin_3234D0.Y;
        LookPoint_20.Z = GameMath.DefaultBoxMin_3234D0.Z;
        LookPoint_20.W = 1f;
        LooksAtPoint_30 = false;
        FreeLookY_38 = 0f;
        FreeLookX_34 = 0f;
        foreach (var a in _angles) Array.Clear(a);
        Aim_70 = new Quaternion(0f, 0f, 0f, 1f);
        _aimBefore = Aim_70; // Amedo
        HasAimPoint_90 = false;
    }

    // 2026-12-14
    public void Push_15EE38(float lateral, float along, float radius, bool pushing)
    {
        Carrying_18 = pushing;
        CarrySide_C = lateral;
        CarryForward_10 = along;
        CarrySize_14 = radius;
    }

    // 2026-12-14
    public void SetLookPoint_15EE50(in Vector4 point, bool has)
    {
        LooksAtPoint_30 = has;
        LookPoint_20 = point;
    }

    // 2026-12-14
    public void Aim_15EE60(Vector3 point, bool valid)
    {
        HasAimPoint_90 = valid;
        AimPoint_80 = new Vector4(point, 1f);
    }

    private static float SecondsOf(int advance) => GameMath.Ps2Mul(GameMath.CvtSW(advance), SecondsPerClockUnit);

    private static int AngleOf(float radians) => GameMath.Trunc(GameMath.Ps2Mul(radians, GameMath.RadToUnit));

    private static int Share(int angle, float share) => GameMath.Trunc(GameMath.Ps2Mul(GameMath.CvtSW(angle), share));

    private static void SetTurn(int[] turn, int x, int y, int z)
    {
        turn[0] = x;
        turn[1] = y;
        turn[2] = z;
    }

    // 2026-12-14
    private void StandingTargets()
    {
        int pitch = AngleOf(Pitch_50);
        int yaw = AngleOf(Yaw_54);
        int yawBack = AngleOf(-Yaw_54);
        SetTurn(_targets[0], Share(pitch, StandingShares[0]), 0, Share(yawBack, StandingShares[0]));
        if (Agent_4!.Kind() == CharacterCrash) SetTurn(_targets[1], Share(pitch, StandingShares[1]), Share(yaw, StandingShares[1]), 0);
        else SetTurn(_targets[1], Share(pitch, StandingShares[1]), 0, Share(yawBack, StandingShares[1]));
        for (int joint = 2; joint < Bones; joint++) SetTurn(_targets[joint], Share(pitch, StandingShares[joint]), Share(yaw, StandingShares[joint]), 0);
    }

    // 2026-12-14
    private void CarryTargets()
    {
        int pitch = AngleOf(Pitch_50);
        int yaw = AngleOf(Yaw_54);
        int yawBack = AngleOf(-Yaw_54);
        SetTurn(_targets[0], Share(pitch, CarryShares[0]), 0, Share(yawBack, CarryShares[0]));
        for (int joint = 1; joint < Bones; joint++) SetTurn(_targets[joint], Share(pitch, CarryShares[joint]), Share(yaw, CarryShares[joint]), 0);
    }

    private void TurnJoints(float seconds)
    {
        for (int joint = 0; joint < Bones; joint++) Follow_1474D8(seconds, _angles[joint], _targets[joint]);
    }

    // 2026-12-14
    public void Update_1476A8(int advance)
    {
        float seconds = SecondsOf(advance);
        if (0f < RestSeconds_60)
        {
            Death_147B18(advance);
            RestSeconds_60 = GameMath.Ps2Sub(RestSeconds_60, seconds);
            return;
        }
        if (!Attached_8) Attached_8 = true;
        Dynamics_146E28(advance);
        if (Agent_4!.Kind() == CharacterMecha)
        {
            int pitchTurn = Share(AngleOf(Pitch_50), MechaShare);
            int yawTurn = Share(AngleOf(Yaw_54), MechaShare);
            for (int joint = 0; joint < 3; joint++) SetTurn(_targets[joint], pitchTurn, yawTurn, 0);
        }
        else if (Carrying_18) CarryTargets();
        else StandingTargets();
        TurnJoints(seconds);
    }

    // 2026-12-14
    private static void RelaxAngle(ref float angle, float step)
    {
        if (0f < angle)
        {
            angle = GameMath.Ps2Sub(angle, step);
            if (angle < 0f) angle = 0f;
        }
        else if (!(angle >= 0f))
        {
            angle = GameMath.Ps2Add(angle, step);
            if (0f < angle) angle = 0f;
        }
    }

    // 2026-12-14
    private bool FollowPoint(float seconds)
    {
        var head = Agent_4!.HeadMatrix();
        var toward = new Vector4(GameMath.Ps2Sub(LookPoint_20.X, head.M41), GameMath.Ps2Sub(LookPoint_20.Y, head.M42), GameMath.Ps2Sub(LookPoint_20.Z, head.M43), 1f);
        float inverse = GameMath.InvLength_11C030(LengthEpsilon, toward);
        toward.X = GameMath.Ps2Mul(toward.X, inverse);
        toward.Y = GameMath.Ps2Mul(toward.Y, inverse);
        toward.Z = GameMath.Ps2Mul(toward.Z, inverse);
        var place = Agent_4.PlaceMatrix();
        float facing = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(toward.X, place.M31), GameMath.Ps2Mul(toward.Y, place.M32)), GameMath.Ps2Mul(toward.Z, place.M33));
        if (FollowCosine >= facing) return false;
        float across = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(head.M11, toward.X), GameMath.Ps2Mul(head.M12, toward.Y)), GameMath.Ps2Mul(head.M13, toward.Z));
        float up = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(head.M21, toward.X), GameMath.Ps2Mul(head.M22, toward.Y)), GameMath.Ps2Mul(head.M23, toward.Z));
        YawSpeed_5C = GameMath.Ps2Add(YawSpeed_5C, GameMath.Ps2Mul(GameMath.Ps2Sub(GameMath.Ps2Mul(across, FollowStiffness), GameMath.Ps2Mul(YawSpeed_5C, FollowDamping)), seconds));
        PitchSpeed_58 = GameMath.Ps2Add(PitchSpeed_58, GameMath.Ps2Mul(GameMath.Ps2Sub(GameMath.Ps2Mul(up, -FollowStiffness), GameMath.Ps2Mul(PitchSpeed_58, FollowDamping)), seconds));
        return true;
    }

    // 2026-12-14
    private void Dynamics_146E28(int advance)
    {
        if (Agent_4!.Kind() == CharacterMecha && HasAimPoint_90)
        {
            LooksAtPoint_30 = true;
            LookPoint_20 = AimPoint_80;
        }
        bool lookingNowhere = Agent_4.LookingNowhere();
        if (!(RestSeconds_60 <= 0f)) return;
        float seconds = SecondsOf(advance);
        bool moved = false;
        if (lookingNowhere)
        {
            LooksAtPoint_30 = false;
            Carrying_18 = false;
        }
        else
        {
            if (!Agent_4.HeadTrackingFollowed()) LooksAtPoint_30 = false;
            if (Carrying_18)
            {
                float lean = GameMath.Ps2Mul(GameMath.Ps2Sub(GameMath.Ps2Div(1f, GameMath.Ps2Add(CarrySize_14, 1f)), CarryLeanBase), CarryLeanScale);
                CarryForward_10 = GameMath.Ps2Add(CarryForward_10, lean);
                YawSpeed_5C = GameMath.Ps2Add(YawSpeed_5C, GameMath.Ps2Mul(GameMath.Ps2Sub(GameMath.Ps2Mul(GameMath.Ps2Sub(GameMath.Ps2Mul(CarrySide_C, CarryYawShare), Yaw_54), FollowStiffness),
                    GameMath.Ps2Mul(YawSpeed_5C, FollowDamping)), seconds));
                PitchSpeed_58 = GameMath.Ps2Add(PitchSpeed_58, GameMath.Ps2Mul(GameMath.Ps2Sub(GameMath.Ps2Mul(GameMath.Ps2Sub(GameMath.Ps2Add(GameMath.Ps2Mul(CarryForward_10, CarryPitchShare), lean),
                    Pitch_50), FollowStiffness), GameMath.Ps2Mul(PitchSpeed_58, FollowDamping)), seconds));
                moved = true;
            }
            else if (FreeLookLeast < GameMath.Ps2Add(GameMath.Ps2Mul(FreeLookX_34, FreeLookX_34), GameMath.Ps2Mul(FreeLookY_38, FreeLookY_38)))
            {
                PitchSpeed_58 = GameMath.Ps2Mul(FreeLookY_38, FreeLookPitchSpeed);
                YawSpeed_5C = GameMath.Ps2Mul(FreeLookX_34, FreeLookYawSpeed);
                moved = true;
            }
            else if (LooksAtPoint_30 && !Agent_4.Crouching()) moved = FollowPoint(seconds);
        }
        if (!moved)
        {
            YawSpeed_5C = GameMath.Ps2Add(YawSpeed_5C, GameMath.Ps2Mul(GameMath.Ps2Sub(GameMath.Ps2Mul(-Yaw_54, RestStiffness), GameMath.Ps2Mul(YawSpeed_5C, RestDamping)), seconds));
            PitchSpeed_58 = GameMath.Ps2Add(PitchSpeed_58, GameMath.Ps2Mul(GameMath.Ps2Sub(GameMath.Ps2Mul(-Pitch_50, RestStiffness), GameMath.Ps2Mul(PitchSpeed_58, RestDamping)), seconds));
        }
        Pitch_50 = GameMath.Ps2Add(Pitch_50, GameMath.Ps2Mul(PitchSpeed_58, seconds));
        Yaw_54 = GameMath.Ps2Add(Yaw_54, GameMath.Ps2Mul(YawSpeed_5C, seconds));
        float highest = Carrying_18 ? CarryPitchMax_44 : PitchMax_40;
        if (Pitch_50 < PitchMin_3C) Pitch_50 = PitchMin_3C;
        else if (highest < Pitch_50) Pitch_50 = highest;
        if (Yaw_54 >= YawMin_48)
        {
            if (!(YawMax_4C >= Yaw_54)) Yaw_54 = YawMax_4C;
        }
        else Yaw_54 = YawMin_48;
    }

    // 2026-12-14
    public void Death_147B18(int advance)
    {
        if (!Attached_8) return;
        float seconds = SecondsOf(advance);
        RelaxAngle(ref Pitch_50, GameMath.Ps2Mul(seconds, RelaxRadiansPerSecond));
        RelaxAngle(ref Yaw_54, GameMath.Ps2Mul(seconds, RelaxRadiansPerSecond));
        StandingTargets();
        TurnJoints(seconds);
    }

    private static void Follow_1474D8(float dt, int[] current, int[] target)
    {
        float max = GameMath.Ps2Mul(dt, 1.6f); // 2026-12-09
        for (int k = 0; k < 3; k++)
        {
            float d = GameMath.Ps2Mul(target[k] - current[k], 9.58738e-05f); // 2026-12-09
            if (max < d) d = max;
            else if (d < -max) d = -max;
            current[k] += GameMath.Trunc(GameMath.Ps2Mul(d, GameMath.RadToUnit)); // 2026-12-09
        }
    }

    // 2026-12-14
    public bool Rotate_148148(int reactId, ref Quaternion rot, bool hasRotation)
    {
        if (!Attached_8) return false;
        int turned = -1;
        if (Agent_4!.Kind() == CharacterMecha)
        {
            if (reactId == 0) turned = 0;
            else if (reactId == 2) turned = 1;
            else if (reactId == 4) turned = 2;
        }
        else if ((uint)reactId < Bones) turned = reactId;
        if (turned < 0) return false;
        var a = _angles[turned];
        var q = GameMath.Euler_186780(a[0], a[1], a[2]);
        rot = hasRotation ? GameMath.Mul_18D558(q, rot) : q;
        return true;
    }

    // 2026-12-14
    public bool Transform_148148(int reactId, ref Matrix4x4 matrix)
    {
        if (!Attached_8 || Agent_4!.Kind() != CharacterMecha || (reactId != MechaArm && reactId != MechaArmEnd)) return false;
        if (reactId != MechaArm) return true;
        if (CrashEngine.Importer.AnimatedObject.InLogicCompose)
        {
            _aimBefore = Aim_70; // Amedo
            AimArm(ref matrix);
            return true;
        }
        var aim = SimulationClock.Active ? GameMath.Slerp_187100(SimulationClock.Alpha, _aimBefore, Aim_70) : Aim_70; // Amedo
        TurnByAim(ref matrix, aim);
        return true;
    }

    // 2026-12-14
    private void AimArm(ref Matrix4x4 matrix)
    {
        Quaternion turn;
        if (HasAimPoint_90) turn = AimRotation_147E50(matrix, 0, true, AimPoint_80);
        else
        {
            var place = Agent_4!.PlaceMatrix();
            var position = new Vector4(place.M41, place.M42, place.M43, place.M44);
            var forward = new Vector4(place.M31, place.M32, place.M33, place.M34);
            var point = new Vector4(GameMath.Ps2Add(position.X, GameMath.Ps2Mul(forward.X, ArmAhead)), GameMath.Ps2Add(position.Y, GameMath.Ps2Mul(forward.Y, ArmAhead)),
                GameMath.Ps2Add(position.Z, GameMath.Ps2Mul(forward.Z, ArmAhead)), 1f);
            turn = AimRotation_147E50(matrix, 0, true, point);
        }
        var undo = Conjugate_15DEF0(Aim_70);
        var change = GameMath.Mul_18D558(turn, undo);
        int angle = GameMath.AxisAngle_186B50(ref change, out var axis);
        float most = GameMath.Ps2Mul(SecondsOf(Agent_4!.ContextAdvance()), ArmRadiansPerSecond);
        if (AngleOf(most) < angle) angle = GameMath.FromValue_11BFA0(most, 0);
        else
        {
            bool within = angle >= AngleOf(-most);
            most = -most;
            if (!within) angle = GameMath.FromValue_11BFA0(most, 0);
        }
        change = GameMath.AxisAngle_18D798(axis, angle);
        Aim_70 = GameMath.Mul_18D558(change, Aim_70);
        TurnByAim(ref matrix, Aim_70);
    }

    // 2026-12-14
    private static void TurnByAim(ref Matrix4x4 matrix, Quaternion aim)
    {
        var turned = GameMath.QuatToMatrix_18E620(aim);
        turned.M41 = GameMath.DefaultBoxMin_3234D0.X;
        turned.M42 = GameMath.DefaultBoxMin_3234D0.Y;
        turned.M43 = GameMath.DefaultBoxMin_3234D0.Z;
        turned.M44 = 1f;
        var joint = matrix;
        float px = matrix.M41, py = matrix.M42, pz = matrix.M43, pw = matrix.M44;
        joint.M41 = GameMath.DefaultBoxMin_3234D0.X;
        joint.M42 = GameMath.DefaultBoxMin_3234D0.Y;
        joint.M43 = GameMath.DefaultBoxMin_3234D0.Z;
        joint.M44 = 1f;
        matrix = GameMath.Mul_18E5A0(joint, turned);
        matrix.M41 = px;
        matrix.M42 = py;
        matrix.M43 = pz;
        matrix.M44 = pw;
    }

    // 2026-12-14
    public Quaternion AimRotation_147E50(in Matrix4x4 joint, int axis, bool negate, in Vector4 point)
    {
        var place = Agent_4!.PlaceMatrix();
        var row = axis switch
        {
            0 => new Vector4(joint.M11, joint.M12, joint.M13, joint.M14),
            1 => new Vector4(joint.M21, joint.M22, joint.M23, joint.M24),
            2 => new Vector4(joint.M31, joint.M32, joint.M33, joint.M34),
            _ => new Vector4(joint.M41, joint.M42, joint.M43, joint.M44),
        };
        var along = GameMath.Rotate3_18E4B8(place, row);
        float inverse = GameMath.InvLength_11C030(LengthEpsilon, along);
        along.X = GameMath.Ps2Mul(along.X, inverse);
        along.Y = GameMath.Ps2Mul(along.Y, inverse);
        along.Z = GameMath.Ps2Mul(along.Z, inverse);
        if (negate)
        {
            along.X = -along.X;
            along.Y = -along.Y;
            along.Z = -along.Z;
        }
        place = Agent_4.PlaceMatrix();
        var from = GameMath.Transform_18E4F0(place, new Vector4(joint.M41, joint.M42, joint.M43, joint.M44));
        var toward = new Vector4(GameMath.Ps2Sub(point.X, from.X), GameMath.Ps2Sub(point.Y, from.Y), GameMath.Ps2Sub(point.Z, from.Z), 1f);
        inverse = GameMath.InvLength_11C030(LengthEpsilon, toward);
        toward.X = GameMath.Ps2Mul(toward.X, inverse);
        toward.Y = GameMath.Ps2Mul(toward.Y, inverse);
        toward.Z = GameMath.Ps2Mul(toward.Z, inverse);
        var about = new Vector4(GameMath.Ps2Sub(GameMath.Ps2Mul(along.Y, toward.Z), GameMath.Ps2Mul(along.Z, toward.Y)),
            GameMath.Ps2Sub(GameMath.Ps2Mul(along.Z, toward.X), GameMath.Ps2Mul(along.X, toward.Z)),
            GameMath.Ps2Sub(GameMath.Ps2Mul(along.X, toward.Y), GameMath.Ps2Mul(along.Y, toward.X)), 1f);
        if (!(AimAxisLeast < GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(about.X, about.X), GameMath.Ps2Mul(about.Y, about.Y)), GameMath.Ps2Mul(about.Z, about.Z))))
            return new Quaternion(0f, 0f, 0f, 1f);
        inverse = GameMath.InvLength_11C030(LengthEpsilon, about);
        about.X = GameMath.Ps2Mul(about.X, inverse);
        about.Z = GameMath.Ps2Mul(about.Z, inverse);
        about.Y = GameMath.Ps2Mul(about.Y, inverse);
        int angle = GameMath.Acos_18B738(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(along.X, toward.X), GameMath.Ps2Mul(along.Y, toward.Y)), GameMath.Ps2Mul(along.Z, toward.Z)));
        place = Agent_4.PlaceMatrix();
        var into = GameMath.RigidInverse_18E808(place);
        about = GameMath.Rotate3_18E4B8(into, about);
        return GameMath.AxisAngle_18D798(new Vector3(about.X, about.Y, about.Z), angle);
    }

    private static Quaternion Conjugate_15DEF0(Quaternion q)
    {
        float k = GameMath.QuatInvLength_11C0B8(q, 0f, 1e-10f);
        return new Quaternion(GameMath.Ps2Mul(q.X, -k), GameMath.Ps2Mul(q.Y, -k), GameMath.Ps2Mul(q.Z, -k), GameMath.Ps2Mul(q.W, k)); // Amedo 2026-11-21
    }
}
