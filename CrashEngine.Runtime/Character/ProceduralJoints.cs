using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Character;

// Amedo 2026-12-14
public interface IProceduralAgent
{
    int Kind();
    bool Animated();
    Matrix4x4 PlaceMatrix();
    Vector4 PlacePosition();
    Matrix4x4 ExitMatrix(int exit);
    CharacterLink? Link();
    ulong MoveBits();
    bool FootNormal(out Vector4 normal);
    bool FootHit(in Vector4 from, in Vector4 to, out Vector4 hit);
}

// 2026-12-14
public sealed class ProceduralJoint
{
    public const int Dangling = 1, Leg = 2, SlopeTilt = 3, Squash = 4;

    private const float LengthEpsilon = 2.4999998e-09f;

    public Vector4 Anchor_0;
    public Vector4 Motion_10;
    public Vector4 SlowMotion_20;
    public readonly int[] Angles_30 = new int[3];
    public Vector4 Normal_40;
    public int Kind_50;
    public float NormalSpeed_54;
    public int AnchorExit_58;
    public int Joint_5C;
    public float HalfLife_60;
    public float SlowHalfLife_64;
    public float Gain_68;
    public float SecondGain_6C;
    public float Unused_70;
    public float Limit_74;
    public float SecondLimit_78;
    public int Axis_7C;
    public int SecondAxis_80;
    public int Slot_84;
    public int SecondSlot_88;
    public bool Started_8C;

    public readonly int[] ShownFrom = new int[3]; // Amedo 2026-09-30
    public Vector4 FrameAnchor; // Amedo 2026-09-30
    public bool HasFrameAnchor; // Amedo 2026-09-30

    private static Vector4 Origin => new(GameMath.DefaultBoxMin_3234D0.X, GameMath.DefaultBoxMin_3234D0.Y, GameMath.DefaultBoxMin_3234D0.Z, 1f);

    // 2026-12-14
    public ProceduralJoint Construct_15F5B8()
    {
        Reset_15F5E0();
        return this;
    }

    // 2026-12-14
    public void Reset_15F5E0()
    {
        Kind_50 = 0;
        Anchor_0 = Origin;
        Motion_10 = Origin;
        SlowMotion_20 = Origin;
        Angles_30[0] = 0;
        Angles_30[1] = 0;
        Angles_30[2] = 0;
        Normal_40 = new Vector4(0f, 1f, 0f, 1f);
        Joint_5C = -1;
        Started_8C = false;
        NormalSpeed_54 = 0f;
        AnchorExit_58 = -1;
    }

    // 2026-12-14
    public void MakeDangling_15F6A0(int anchorExit, int joint, int slot, int secondSlot, int axis, int secondAxis, float halfLife, float slowHalfLife,
                                    float gain, float secondGain, float unused, float limit, float secondLimit)
    {
        Kind_50 = 0;
        Anchor_0 = Origin;
        Motion_10 = Origin;
        SlowMotion_20 = Origin;
        Angles_30[0] = 0;
        Angles_30[1] = 0;
        Angles_30[2] = 0;
        Normal_40 = new Vector4(0f, 1f, 0f, 1f);
        SecondAxis_80 = secondAxis;
        Kind_50 = Dangling;
        Joint_5C = joint;
        HalfLife_60 = halfLife;
        SlowHalfLife_64 = slowHalfLife;
        Gain_68 = gain;
        SecondGain_6C = secondGain;
        Unused_70 = unused;
        Limit_74 = limit;
        SecondLimit_78 = secondLimit;
        Slot_84 = slot;
        SecondSlot_88 = secondSlot;
        Axis_7C = axis;
        AnchorExit_58 = anchorExit;
        NormalSpeed_54 = 0f;
        Started_8C = false;
    }

    // 2026-12-14
    public void MakeLeg_15F828(int joint)
    {
        Joint_5C = joint;
        Kind_50 = Leg;
    }

    // 2026-12-14
    public void MakeSlopeTilt_15F838(int joint, float speed)
    {
        NormalSpeed_54 = speed;
        Kind_50 = SlopeTilt;
        Joint_5C = joint;
    }

    // 2026-12-14
    public void MakeSquash_15F850(int joint)
    {
        Joint_5C = joint;
        Kind_50 = Squash;
    }

    // 2026-12-14
    public Matrix4x4 AnchorOf(IProceduralAgent agent, out Vector4 anchor)
    {
        if (AnchorExit_58 == -1)
        {
            anchor = agent.PlacePosition();
            return agent.PlaceMatrix();
        }
        var matrix = agent.ExitMatrix(AnchorExit_58 & 0xFF);
        anchor = new Vector4(matrix.M41, matrix.M42, matrix.M43, matrix.M44);
        return matrix;
    }

    // 2026-12-14
    public void Step_14BE50(IProceduralAgent agent, float seconds)
    {
        if (Kind_50 == Dangling)
        {
            var matrix = AnchorOf(agent, out var anchor);
            Dangle(agent, matrix, anchor, seconds);
        }
        else if (Kind_50 == SlopeTilt) Tilt(agent, seconds);
    }

    private static int Slot(int slot) => slot == 1 ? 1 : slot == 2 ? 2 : 0;

    private static float Part(in Vector4 v, int axis) => axis switch { 1 => v.Y, 2 => v.Z, 3 => v.W, _ => v.X };

    // 2026-12-14
    public void Dangle(IProceduralAgent agent, in Matrix4x4 matrix, in Vector4 anchor, float seconds)
    {
        if (!Started_8C)
        {
            Started_8C = true;
            Anchor_0 = anchor;
        }
        var delta = new Vector4(GameMath.Ps2Sub(anchor.X, Anchor_0.X), GameMath.Ps2Sub(anchor.Y, Anchor_0.Y), GameMath.Ps2Sub(anchor.Z, Anchor_0.Z), 1f);
        Anchor_0 = anchor;
        float share = GameMath.HalfLifeShare_18C900(HalfLife_60, seconds);
        float slowShare = GameMath.HalfLifeShare_18C900(SlowHalfLife_64, seconds);
        float rest = GameMath.Ps2Sub(1f, share);
        Motion_10 = new Vector4(GameMath.Ps2Add(GameMath.Ps2Mul(Motion_10.X, share), GameMath.Ps2Mul(delta.X, rest)),
            GameMath.Ps2Add(GameMath.Ps2Mul(Motion_10.Y, share), GameMath.Ps2Mul(delta.Y, rest)),
            GameMath.Ps2Add(GameMath.Ps2Mul(Motion_10.Z, share), GameMath.Ps2Mul(delta.Z, rest)), 1f);
        float slowRest = GameMath.Ps2Sub(1f, slowShare);
        SlowMotion_20 = new Vector4(GameMath.Ps2Add(GameMath.Ps2Mul(SlowMotion_20.X, slowShare), GameMath.Ps2Mul(Motion_10.X, slowRest)),
            GameMath.Ps2Add(GameMath.Ps2Mul(SlowMotion_20.Y, slowShare), GameMath.Ps2Mul(Motion_10.Y, slowRest)),
            GameMath.Ps2Add(GameMath.Ps2Mul(SlowMotion_20.Z, slowShare), GameMath.Ps2Mul(Motion_10.Z, slowRest)), 1f);
        var swing = new Vector4(GameMath.Ps2Sub(Motion_10.X, SlowMotion_20.X), GameMath.Ps2Sub(Motion_10.Y, SlowMotion_20.Y), GameMath.Ps2Sub(Motion_10.Z, SlowMotion_20.Z), 1f);
        var local = GameMath.Rotate3_18E4B8(GameMath.RigidInverse_18E808(matrix), swing);
        if (agent.Link() is { } link)
            local = GameMath.Rotate3_18E4B8(GameMath.RotY_18BBC0(GameMath.FromValue_11BFA0(-GameMath.Ps2Mul(GameMath.Ps2Mul(link.Scale40, 0.25f), 3f), 0)), local);
        float turn = GameMath.Ps2Mul(-Part(local, Axis_7C), Gain_68);
        float secondTurn = GameMath.Ps2Mul(Part(local, SecondAxis_80), SecondGain_6C);
        if (Limit_74 < turn) turn = Limit_74;
        if (turn < -Limit_74) turn = -Limit_74;
        if (SecondLimit_78 < secondTurn) secondTurn = SecondLimit_78;
        if (secondTurn < -SecondLimit_78) secondTurn = -SecondLimit_78;
        int first = Slot(Slot_84);
        Angles_30[first] = GameMath.AddRadiansToAngle_15DE60(GameMath.Scale_15DE90(share, Angles_30[first]), GameMath.Ps2Mul(GameMath.Ps2Sub(1f, share), turn)); // 2026-12-15
        int second = Slot(SecondSlot_88);
        Angles_30[second] = GameMath.AddRadiansToAngle_15DE60(GameMath.Scale_15DE90(share, Angles_30[second]), GameMath.Ps2Mul(GameMath.Ps2Sub(1f, share), secondTurn)); // 2026-12-15
        Angles_30[Slot(3 - SecondSlot_88 - Slot_84)] = 0;
    }

    // 2026-12-14
    private void Tilt(IProceduralAgent agent, float seconds)
    {
        ulong bits = agent.MoveBits();
        if (((bits >> 41) & 1) == 0 && ((bits >> 32) & 1) == 0)
        {
            Normal_40 = new Vector4(0f, 1f, 0f, 1f);
            return;
        }
        var target = agent.FootNormal(out var found) ? found : new Vector4(0f, 1f, 0f, 1f);
        float dx = GameMath.Ps2Sub(target.X, Normal_40.X), dy = GameMath.Ps2Sub(target.Y, Normal_40.Y), dz = GameMath.Ps2Sub(target.Z, Normal_40.Z);
        float most = GameMath.Ps2Mul(NormalSpeed_54, seconds);
        if (!(most >= GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(dx, dx), GameMath.Ps2Mul(dy, dy)), GameMath.Ps2Mul(dz, dz)))))
        {
            float inverse = GameMath.InvLength_11C030(LengthEpsilon, dx, dy, dz);
            dx = GameMath.Ps2Mul(GameMath.Ps2Mul(dx, inverse), most);
            dy = GameMath.Ps2Mul(GameMath.Ps2Mul(dy, inverse), most);
            dz = GameMath.Ps2Mul(GameMath.Ps2Mul(dz, inverse), most);
        }
        Normal_40.X = GameMath.Ps2Add(Normal_40.X, dx);
        Normal_40.Y = GameMath.Ps2Add(Normal_40.Y, dy);
        Normal_40.Z = GameMath.Ps2Add(Normal_40.Z, dz);
    }

    // 2026-12-14
    public void Settle(IProceduralAgent agent)
    {
        var place = agent.PlaceMatrix();
        Motion_10 = GameMath.Rotate3_18E4B8(place, new Vector4(1f, 0f, 0f, 1f));
        SlowMotion_20 = GameMath.Rotate3_18E4B8(place, new Vector4(0f, 0f, 0f, 1f));
    }

    // 2026-12-14
    public void Still_15F8F0()
    {
        Motion_10 = Origin;
        SlowMotion_20 = Origin;
        HasFrameAnchor = false; // Amedo 2026-09-30
    }

    // 2026-12-14
    public bool ChangeChunk_15F960(in Matrix4x4 change)
    {
        Anchor_0 = GameMath.TransformVectorThroughLink_1E9A60(Anchor_0, change, true);
        Motion_10 = GameMath.TransformVectorThroughLink_1E9A60(Motion_10, change, false);
        SlowMotion_20 = GameMath.TransformVectorThroughLink_1E9A60(SlowMotion_20, change, false);
        Normal_40 = GameMath.TransformVectorThroughLink_1E9A60(Normal_40, change, false);
        FrameAnchor = GameMath.TransformVectorThroughLink_1E9A60(FrameAnchor, change, true); // Amedo 2026-09-30
        return true;
    }
}

// 2026-12-14
public sealed class ProceduralJoints
{
    public const int SpringStepTicks = 150; // Amedo 2026-09-30
    private const int MaxSpringSteps = 10; // Amedo 2026-09-30
    private static readonly float SecondsPerClockUnit = AnimationPlayback.SecondsPerClockUnit;
    private const float Far = 1e30f;

    public IProceduralAgent? Agent_4;
    public int Count_8;
    public ProceduralJoint[] Elements_C = [];
    public bool Attached_10;
    public float LegStretchA_14;
    public float LegStretchB_18;
    public float FootTiltA_1C;
    public float FootTiltB_20;
    public bool PlacesFeet_24;
    public bool Squashes_25;
    public float Squash_28;
    public float SquashSpeed_2C;

    public bool SubstepsDangling; // Amedo 2026-09-30
    private int _danglingTicks; // Amedo 2026-09-30
    private int _frameTicks; // Amedo 2026-09-30

    private static float SecondsOf(int advance) => GameMath.Ps2Mul(GameMath.CvtSW(advance), SecondsPerClockUnit);

    // 2026-12-14
    public ProceduralJoints Construct_15F238(IProceduralAgent agent)
    {
        Count_8 = 0;
        Elements_C = [];
        Attached_10 = false;
        PlacesFeet_24 = false;
        Squashes_25 = false;
        Agent_4 = agent;
        _danglingTicks = 0; // Amedo 2026-09-30
        SetUp_14A9D0();
        return this;
    }

    // 2026-12-14
    public void MakeElements_15F158(int count)
    {
        Count_8 = count;
        Elements_C = new ProceduralJoint[count];
        for (int i = 0; i < count; i++) Elements_C[i] = new ProceduralJoint().Construct_15F5B8();
    }

    // 2026-12-14
    public void SetUp_14A9D0()
    {
        switch ((uint)Agent_4!.Kind())
        {
            case 0:
                MakeElements_15F158(0xC);
                Elements_C[0].MakeDangling_15F6A0(1, 0x14, 2, 0, 0, 2, 0.05f, 0.1f, -165f, -70f, 3.3f, 2.1f, 1.6f);
                Elements_C[1].MakeDangling_15F6A0(0, 0x15, 2, 0, 0, 2, 0.05f, 0.1f, -165f, -70f, 3.3f, 2.1f, 1.6f);
                Elements_C[2].MakeDangling_15F6A0(9, 0x1A, 1, 2, 0, 1, 0.05f, 0.1f, -23f, 25f, 3.2f, 1.1f, 1.1f);
                Elements_C[3].MakeDangling_15F6A0(0xA, 0x1B, 1, 2, 0, 1, 0.05f, 0.1f, -23f, -25f, 3.2f, 1.1f, 1.1f);
                Elements_C[4].MakeLeg_15F828(6);
                Elements_C[5].MakeLeg_15F828(9);
                Elements_C[6].MakeLeg_15F828(7);
                Elements_C[7].MakeLeg_15F828(0xA);
                Elements_C[8].MakeLeg_15F828(8);
                Elements_C[9].MakeLeg_15F828(0xB);
                Elements_C[10].MakeSlopeTilt_15F838(5, 1.3f);
                Elements_C[11].MakeSquash_15F850(0x1C);
                Squashes_25 = true;
                PlacesFeet_24 = true;
                break;
            case 1:
                MakeElements_15F158(8);
                Elements_C[0].MakeLeg_15F828(6);
                Elements_C[1].MakeLeg_15F828(9);
                Elements_C[2].MakeLeg_15F828(7);
                Elements_C[3].MakeLeg_15F828(0xA);
                Elements_C[4].MakeLeg_15F828(8);
                Elements_C[5].MakeLeg_15F828(0xB);
                Elements_C[6].MakeDangling_15F6A0(9, 0x1A, 1, 2, 0, 1, 0.05f, 0.1f, -23f, 45f, 5.2f, 2f, 1.1f);
                Elements_C[7].MakeDangling_15F6A0(0xA, 0x1B, 1, 2, 0, 1, 0.05f, 0.1f, -23f, -45f, 5.2f, 2f, 1.1f);
                PlacesFeet_24 = true;
                break;
            case 2:
            case 3:
                PlacesFeet_24 = true;
                MakeElements_15F158(6);
                Elements_C[0].MakeLeg_15F828(6);
                Elements_C[1].MakeLeg_15F828(9);
                Elements_C[2].MakeLeg_15F828(7);
                Elements_C[3].MakeLeg_15F828(0xA);
                Elements_C[4].MakeLeg_15F828(8);
                Elements_C[5].MakeLeg_15F828(0xB);
                break;
            case 5:
                PlacesFeet_24 = false;
                break;
        }
        Squash_28 = 1f;
        SquashSpeed_2C = 0f;
        LegStretchB_18 = 1f;
        LegStretchA_14 = 1f;
        FootTiltB_20 = 0f;
        FootTiltA_1C = 0f;
    }

    // 2026-12-14
    public void Frame(int advance)
    {
        var agent = Agent_4!;
        bool animated = agent.Animated();
        if (!Attached_10) Attached_10 = true;
        if (animated)
        {
            float seconds = SecondsOf(advance);
            int steps = SubstepsDangling ? DanglingSteps(advance) : 0; // Amedo 2026-09-30
            for (int i = 0; i < Count_8; i++)
            {
                var element = Elements_C[i];
                if (SubstepsDangling && element.Kind_50 == ProceduralJoint.Dangling) StepDangling(element, steps); // Amedo 2026-09-30
                else element.Step_14BE50(agent, seconds);
            }
        }
        if (PlacesFeet_24) PlaceFeet_14AE60(SecondsOf(advance));
        if (Squashes_25)
        {
            float seconds = SecondsOf(advance);
            float squash = GameMath.Ps2Add(Squash_28, GameMath.Ps2Mul(SquashSpeed_2C, seconds));
            float speed = GameMath.Ps2Add(SquashSpeed_2C, GameMath.Ps2Mul(GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(Squash_28, 1f), -300f),
                GameMath.Ps2Mul(SquashSpeed_2C, -9f)), seconds));
            Squash_28 = squash;
            SquashSpeed_2C = speed;
            if (1.3f < squash) Squash_28 = 1.3f;
            else if (squash < 0.5f) Squash_28 = 0.5f;
        }
    }

    // Amedo 2026-09-30
    private int DanglingSteps(int advance)
    {
        if (advance < 0) advance = 0;
        _frameTicks = advance;
        _danglingTicks += advance;
        int steps = _danglingTicks / SpringStepTicks;
        _danglingTicks -= steps * SpringStepTicks;
        if (steps > MaxSpringSteps) steps = MaxSpringSteps;
        return steps;
    }

    // Amedo 2026-09-30
    private void StepDangling(ProceduralJoint element, int steps)
    {
        var agent = Agent_4!;
        var matrix = element.AnchorOf(agent, out var now);
        for (int i = 0; i < steps; i++)
        {
            int before = _danglingTicks + (steps - 1 - i) * SpringStepTicks;
            var at = before <= 0 || !element.HasFrameAnchor || _frameTicks <= 0 ? now : Vector4.Lerp(now, element.FrameAnchor, (float)before / _frameTicks);
            Array.Copy(element.Angles_30, element.ShownFrom, 3);
            element.Dangle(agent, matrix, at, SecondsOf(SpringStepTicks));
        }
        element.FrameAnchor = now;
        element.HasFrameAnchor = true;
    }

    // Amedo 2026-09-30
    public void HoldDangling()
    {
        for (int i = 0; i < Count_8; i++)
            if (Elements_C[i].Kind_50 == ProceduralJoint.Dangling) Array.Copy(Elements_C[i].Angles_30, Elements_C[i].ShownFrom, 3);
    }

    // Amedo 2026-09-30
    private float DisplayAlpha => SimulationClock.Active ? SimulationClock.Alpha : _danglingTicks / (float)SpringStepTicks;

    // Amedo 2026-09-30
    private int Shown(ProceduralJoint element, int i, float alpha) =>
        !SubstepsDangling ? element.Angles_30[i]
        : alpha <= 0f ? element.ShownFrom[i]
        : (int)MathF.Round(element.ShownFrom[i] + (element.Angles_30[i] - element.ShownFrom[i]) * alpha);

    // Amedo 2026-09-30
    public int ShownAngle(int joint, int i)
    {
        int at = Find(joint);
        return at >= 0 && Elements_C[at].Kind_50 == ProceduralJoint.Dangling ? Shown(Elements_C[at], i, DisplayAlpha) : 0;
    }

    private float Probe(in Vector4 point)
    {
        var from = new Vector4(point.X, GameMath.Ps2Add(point.Y, 0.5f), point.Z, point.W);
        var to = new Vector4(point.X, GameMath.Ps2Sub(point.Y, 0.5f), point.Z, point.W);
        return Agent_4!.FootHit(from, to, out var hit) ? GameMath.Ps2Sub(hit.Y, point.Y) : Far;
    }

    private static float StretchOf(float height)
    {
        if (height == Far) return 1f;
        float clamped = height;
        if (!(0.3f >= height)) clamped = 0.3f;
        else if (!(height >= -0.3f)) clamped = -0.3f;
        return GameMath.Ps2Sub(1f, GameMath.Ps2Mul(clamped, 0.8333333f));
    }

    private static float TiltOf(float back, float front)
    {
        if (back == Far || front == Far) return 0f;
        float tilt = GameMath.Ps2Mul(GameMath.Ps2Sub(back, front), 6.4f);
        if (!(0.25f >= tilt)) tilt = 0.25f;
        else if (tilt < -0.25f) tilt = -0.25f;
        return tilt;
    }

    private static Vector4 Beside(in Matrix4x4 place, float side) =>
        new(GameMath.Ps2Add(place.M41, GameMath.Ps2Mul(place.M11, side)), GameMath.Ps2Add(place.M42, GameMath.Ps2Mul(place.M12, side)),
            GameMath.Ps2Add(place.M43, GameMath.Ps2Mul(place.M13, side)), 1f);

    private static Vector4 Ahead(in Matrix4x4 place, float side) =>
        new(GameMath.Ps2Add(GameMath.Ps2Add(place.M41, GameMath.Ps2Mul(place.M11, side)), GameMath.Ps2Mul(place.M31, 0.15f)),
            GameMath.Ps2Add(GameMath.Ps2Add(place.M42, GameMath.Ps2Mul(place.M12, side)), GameMath.Ps2Mul(place.M32, 0.15f)),
            GameMath.Ps2Add(GameMath.Ps2Add(place.M43, GameMath.Ps2Mul(place.M13, side)), GameMath.Ps2Mul(place.M33, 0.15f)), 1f);

    // 2026-12-14
    public void PlaceFeet_14AE60(float seconds)
    {
        var place = Agent_4!.PlaceMatrix();
        float left = Probe(Beside(place, -0.23f));
        float right = Probe(Beside(place, 0.23f));
        float leftStretch = StretchOf(left);
        float rightStretch = StretchOf(right);
        float share = GameMath.Ps2Mul(seconds, 5f);
        if (1f < share) share = 1f;
        float rest = GameMath.Ps2Sub(1f, share);
        LegStretchB_18 = GameMath.Ps2Add(GameMath.Ps2Mul(rest, LegStretchB_18), GameMath.Ps2Mul(share, rightStretch));
        LegStretchA_14 = GameMath.Ps2Add(GameMath.Ps2Mul(rest, LegStretchA_14), GameMath.Ps2Mul(share, leftStretch));
        float leftAhead = Probe(Ahead(place, -0.23f));
        float rightAhead = Probe(Ahead(place, 0.23f));
        float tiltShare = GameMath.Ps2Mul(seconds, 14f);
        if (1f < tiltShare) tiltShare = 1f;
        FootTiltA_1C = GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(1f, tiltShare), FootTiltA_1C), GameMath.Ps2Mul(tiltShare, TiltOf(left, leftAhead)));
        FootTiltB_20 = GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(1f, tiltShare), FootTiltB_20), GameMath.Ps2Mul(tiltShare, TiltOf(right, rightAhead)));
    }

    private int Find(int joint)
    {
        for (int i = 0; i < Count_8; i++)
            if (Elements_C[i].Joint_5C == joint) return i;
        return -1;
    }

    // 2026-12-14
    public bool PoseRotation_14B860(int joint, ref Quaternion rotation, bool hasRotation)
    {
        int at = Find(joint);
        if (at < 0 || Elements_C[at].Kind_50 != ProceduralJoint.Dangling) return false;
        var element = Elements_C[at];
        float alpha = SubstepsDangling ? DisplayAlpha : 0f; // Amedo 2026-09-30
        var turn = GameMath.Euler_186780(Shown(element, 0, alpha), Shown(element, 1, alpha), Shown(element, 2, alpha));
        rotation = hasRotation ? GameMath.Mul_18D558(turn, rotation) : turn;
        return true;
    }

    private static Matrix4x4 Turned(in Matrix4x4 matrix)
    {
        var turned = matrix;
        turned.M41 = 0f;
        turned.M42 = 0f;
        turned.M43 = 0f;
        turned.M44 = 1f;
        return turned;
    }

    // 2026-12-14
    public bool PoseMatrix_14B860(int joint, ref Matrix4x4 matrix)
    {
        int at = Find(joint);
        if (at < 0) return false;
        var element = Elements_C[at];
        var turned = Turned(matrix);
        Matrix4x4 posed;
        switch (element.Kind_50)
        {
            case ProceduralJoint.Leg:
            {
                var stretch = Matrix4x4.Identity;
                if (joint == 6) stretch.M22 = LegStretchA_14;
                else if (joint == 9) stretch.M22 = LegStretchB_18;
                if (joint == 7 || joint == 0xA) stretch.M22 = 1f;
                if (joint == 8)
                {
                    stretch.M32 = -FootTiltA_1C;
                    stretch.M22 = GameMath.Ps2Div(1f, LegStretchA_14);
                }
                else if (joint == 0xB)
                {
                    stretch.M32 = -FootTiltB_20;
                    stretch.M22 = GameMath.Ps2Div(1f, LegStretchB_18);
                }
                posed = GameMath.Mul_18E5A0(turned, stretch);
                break;
            }
            case ProceduralJoint.SlopeTilt:
            {
                var n = element.Normal_40;
                float ax = -GameMath.Ps2Sub(GameMath.Ps2Mul(n.Y, 0f), GameMath.Ps2Mul(n.Z, 1f));
                float ay = -GameMath.Ps2Sub(GameMath.Ps2Mul(n.Z, 0f), GameMath.Ps2Mul(n.X, 0f));
                float az = -GameMath.Ps2Sub(GameMath.Ps2Mul(n.X, 1f), GameMath.Ps2Mul(n.Y, 0f));
                if (!(0.001f < GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(ax, ax), GameMath.Ps2Mul(ay, ay)), GameMath.Ps2Mul(az, az)))))
                {
                    posed = turned;
                    break;
                }
                int angle = GameMath.Acos_18B738(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(0f, n.X), GameMath.Ps2Mul(1f, n.Y)), GameMath.Ps2Mul(0f, n.Z)));
                var turn = GameMath.AxisAngle_18D798(new Vector3(ax, ay, az), angle);
                var place = Turned(Agent_4!.PlaceMatrix());
                var back = GameMath.RigidInverse_18E808(place);
                var about = Turned(GameMath.QuatToMatrix_18E620(turn));
                about = GameMath.Mul_18E5A0(place, about);
                about = GameMath.Mul_18E5A0(about, back);
                posed = GameMath.Mul_18E5A0(turned, about);
                break;
            }
            case ProceduralJoint.Squash:
            {
                var squash = Matrix4x4.Identity;
                squash.M33 = Squash_28;
                posed = GameMath.Mul_18E5A0(squash, turned);
                break;
            }
            default:
                return false;
        }
        posed.M41 = matrix.M41;
        posed.M42 = matrix.M42;
        posed.M43 = matrix.M43;
        posed.M44 = matrix.M44;
        matrix = posed;
        return true;
    }

    // 2026-12-14
    public void Squash(float squash)
    {
        float before = Squash_28;
        if (!(squash < before)) return;
        Squash_28 = squash;
        SquashSpeed_2C = GameMath.Ps2Mul(GameMath.Ps2Sub(squash, before), 20f);
    }

    // 2026-12-14
    public void SetSquash(float squash)
    {
        Squash_28 = squash;
        SquashSpeed_2C = 0f;
    }

    // 2026-12-14
    public void Still()
    {
        for (int i = 0; i < Count_8; i++) Elements_C[i].Still_15F8F0();
    }

    // 2026-12-14
    public bool ChangeChunk(ulong linkBits, in Matrix4x4 change)
    {
        if (((linkBits >> 0x12) & 1) == 0) return false;
        bool all = true;
        for (int i = 0; i < Count_8; i++) all &= Elements_C[i].ChangeChunk_15F960(change);
        return all;
    }
}
