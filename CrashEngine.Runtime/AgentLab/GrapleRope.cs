using System.Numerics;
using CrashEngine.Importer;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code;
using CrashEngine.Core;
using CrashEngine.Runtime.Physics;

namespace CrashEngine.Runtime.AgentLab;

// Amedo
public sealed class GrapleRope : MeshDecoder.IJointControllers, MeshDecoder.IJointPoser
{
    private const uint Attached = 1, TurnsAxis = 2, AxisTurned = 4;
    private const uint BlendedOut = 0, BlendingIn = 1, BlendedIn = 2, BlendingOut = 3, BlendNone = 4;
    private const int AnchorJoint = 0, HookJoint = 1, NoJoint = 0xFF;
    private const float LengthEpsilon = 2.4999998e-09f;
    private static readonly float SecondsPerClockUnit = AnimationPlayback.SecondsPerClockUnit; // 2026-12-14

    // 2026-12-10
    public static readonly Vector4 Gravity_30B770 = new(0f, -25f, 0f, 1f);

    public uint Flags_4;
    public float Blend_8;
    public int BlendStart_C, BlendTicks_10;
    public readonly MassSprings Body_20 = new();
    public AgentLabAgent? Instance_60;
    public Matrix4x4 InstanceMatrix_70, ToInstance_B0;
    public Vector4 Axis_F0, InstanceAxis_100;
    public MassSprings.Strand? Chain_110;

    // 2026-12-10
    public GrapleRope(float mass, AgentLabAgent? instance) => Construct_162128(mass, instance);

    // 2026-12-10
    public void Construct_162128(float mass, AgentLabAgent? instance)
    {
        Construct_190288(10, instance);
        Chain_110 = new MassSprings.Strand();
        Chain_110.Construct_191338(1, Body_20);
        Body_20.AddChain_191098(Chain_110);
        Body_20.SetDrag_190FF0(0f);
        Chain_110.SetSprings_190CE0(10000f, 100f);
        Chain_110.Last_1C.Mass_0 = mass;
    }

    // 2026-12-10
    public void Construct_190288(uint passes, AgentLabAgent? instance)
    {
        Body_20.Passes_0 = passes;
        Blend_8 = 0f;
        Body_20.PointCount_24 = 0;
        Body_20.PointGrowth_2C = 10;
        Body_20.PointCapacity_28 = 10;
        Body_20.Points_20 = new MassSprings.Point[10];
        Body_20.StrandCount_34 = 0;
        Body_20.StrandCapacity_38 = 10;
        Body_20.StrandGrowth_3C = 10;
        Body_20.Strands_30 = new MassSprings.Strand[10];
        Body_20.FixedAxis_10 = GameMath.DefaultBoxMin_3234D0;
        Body_20.FixedAxis_10.W = 1f;
        Instance_60 = instance;
        Flags_4 = 0;
        Flags_4 = (Flags_4 & ~(0xFu << 3) & ~(0xFu << 7)) | (BlendNone << 7);
    }

    // 2026-12-10
    public void Step_162220(TimeClock clock, Vector4? gravity, Vector4? hook, Vector4? anchor)
    {
        if (anchor is null)
        {
            Chain_110!.Pin_191428(hook);
            Body_20.Simulate_18F938(clock, null, gravity);
        }
        else Chain_110!.Lay_1909A0(anchor.Value, hook!.Value);
        StepBlend_18FFA8(clock);
    }

    // 2026-12-10
    public void Attach_1622A0(AnimatedObject anim)
    {
        if (anim.Controllers is null) anim.Controllers = this;
        else if (!ReferenceEquals(anim.Controllers, this))
            Instance_60!.World.Unimplemented("animation", 0x298378, "graple rope shares a model with another joint controller");
    }

    // 2026-12-10
    public void Detach_162300(AnimatedObject anim)
    {
        if (ReferenceEquals(anim.Controllers, this)) anim.Controllers = null;
    }

    // 2026-12-10
    public bool AttachToInstance_18FAF0()
    {
        if ((Flags_4 & Attached) != 0) return false;
        if (Instance_60 is not { Destroyed: false } instance || instance.Anim is not { } anim) return false;
        Flags_4 |= Attached;
        Attach_1622A0(anim);
        return true;
    }

    // 2026-12-10
    public bool DetachFromInstance_18FB98()
    {
        if ((Flags_4 & Attached) == 0) return false;
        if (Instance_60 is not { Destroyed: false } instance || instance.Anim is not { } anim) return false;
        Flags_4 &= ~Attached;
        Detach_162300(anim);
        return true;
    }

    // 2026-12-10
    public void BlendIn_1912A8(int ticks)
    {
        if (!AttachToInstance_18FAF0()) return;
        if (ticks == 0)
        {
            Flags_4 = (Flags_4 & ~(0xFu << 7)) | (BlendedIn << 7);
            return;
        }
        BlendTicks_10 = ticks;
        BlendStart_C = 0;
        Flags_4 = (Flags_4 & ~(0xFu << 7)) | (BlendingIn << 7);
    }

    // 2026-12-10
    private bool BlendShare(uint now, out float share)
    {
        int elapsed = unchecked((int)(now - (uint)BlendStart_C));
        if (!(elapsed < BlendTicks_10))
        {
            share = 1f;
            return true;
        }
        share = GameMath.Ps2Div(GameMath.Ps2Mul(elapsed, SecondsPerClockUnit), GameMath.Ps2Mul(BlendTicks_10, SecondsPerClockUnit));
        return false;
    }

    // 2026-12-10
    public void StepBlend_18FFA8(TimeClock clock)
    {
        uint requested = (Flags_4 >> 7) & 0xF;
        if (requested != BlendNone)
        {
            Flags_4 = (Flags_4 & ~(0xFu << 3)) | (requested << 3);
            BlendStart_C = (int)clock.Time_04;
            Flags_4 = (Flags_4 & ~(0xFu << 7)) | (BlendNone << 7);
        }
        float share;
        switch ((Flags_4 >> 3) & 0xF)
        {
            case BlendedIn:
                Blend_8 = 1f;
                break;
            case BlendingIn:
                bool doneIn = BlendShare(clock.Time_04, out share);
                Blend_8 = share;
                if (doneIn) Flags_4 = (Flags_4 & ~(0xFu << 7)) | (BlendedIn << 7);
                break;
            case BlendingOut:
                bool doneOut = BlendShare(clock.Time_04, out share);
                if (doneOut) Flags_4 &= ~(0xFu << 7);
                Blend_8 = GameMath.Ps2Sub(1f, share);
                break;
        }
        if (((Flags_4 >> 3) & 0xF) == BlendedOut || Instance_60 is not { Destroyed: false } instance) return;
        var place = instance.Place; // 2026-12-13
        place.RotateAndTranslate_18AFA8(); // 2026-12-13
        InstanceMatrix_70 = place.Matrix; // 2026-12-13
        ToInstance_B0 = GameMath.RigidInverse_18E808(InstanceMatrix_70);
        if ((Flags_4 & TurnsAxis) != 0)
        {
            InstanceAxis_100 = GameMath.Rotate3_18E4B8(ToInstance_B0, Axis_F0);
            Flags_4 |= AxisTurned;
        }
    }

    public bool Rotate(int reactId, ref Quaternion rot, bool hasRotation) => false; // 2026-12-15

    public bool Transform(int reactId, ref Matrix4x4 model) => false;

    bool MeshDecoder.IJointPoser.Pose(int reactId, int joint, ref Vector3 translate, ref Quaternion rot, ref int flags, in Matrix4x4 current, in Matrix4x4 parent, bool hasParent) =>
        PoseJoint_162360(reactId, joint, ref translate, ref rot, ref flags, current, parent, hasParent);

    // 2026-12-10
    public bool PoseJoint_162360(int jointId, int joint, ref Vector3 translate, ref Quaternion rot, ref int flags, in Matrix4x4 current, in Matrix4x4 parent, bool hasParent)
    {
        int toward;
        if (jointId == HookJoint) toward = NoJoint;
        else if (jointId == AnchorJoint) toward = HookJoint;
        else return false;
        return PoseJointFromPoints_191170(jointId, toward, joint, ref translate, ref rot, ref flags, current, parent, hasParent);
    }

    // 2026-12-10
    private bool PoseJointFromPoints_191170(int jointId, int towardId, int joint, ref Vector3 translate, ref Quaternion rot, ref int flags, in Matrix4x4 current, in Matrix4x4 parent, bool hasParent)
    {
        if (towardId != NoJoint) return TurnJointToward_18FC50(jointId, towardId, joint, ref translate, ref rot, ref flags, current, parent, hasParent);
        if (((Flags_4 >> 3) & 0xF) == BlendedOut) return false;
        var place = GameMath.Transform_18E4F0(ToInstance_B0, Body_20.Points_20[jointId].Position_10);
        if (hasParent) place = GameMath.Transform_18E4F0(GameMath.RigidInverse_18E808(parent), place);
        Translate_297E68(joint, ref translate, ref flags, place);
        return true;
    }

    // 2026-12-10
    private bool TurnJointToward_18FC50(int jointId, int towardId, int joint, ref Vector3 translate, ref Quaternion rot, ref int flags, in Matrix4x4 current, in Matrix4x4 parent, bool hasParent)
    {
        if (((Flags_4 >> 3) & 0xF) == BlendedOut || Ogi is not { } ogi || ChildByReact_297FA0(ogi, joint, towardId) is not { } child) return false;
        var points = Body_20.Points_20;
        var start = GameMath.Transform_18E4F0(ToInstance_B0, points[jointId].Position_10);
        var way = GameMath.Transform_18E4F0(ToInstance_B0, points[towardId].Position_10);
        var bind = child.LocalTranslation;
        var bindWay = GameMath.Transform_18E4F0(current, new Vector4(bind.X, bind.Y, bind.Z, bind.W));
        bindWay.X = GameMath.Ps2Sub(bindWay.X, current.M41);
        bindWay.Y = GameMath.Ps2Sub(bindWay.Y, current.M42);
        bindWay.Z = GameMath.Ps2Sub(bindWay.Z, current.M43);
        way.X = GameMath.Ps2Sub(way.X, start.X);
        way.Y = GameMath.Ps2Sub(way.Y, start.Y);
        way.Z = GameMath.Ps2Sub(way.Z, start.Z);
        if ((Flags_4 & AxisTurned) != 0)
        {
            GameMath.RemoveAlong_18DC90(ref bindWay, InstanceAxis_100, false);
            GameMath.RemoveAlong_18DC90(ref way, InstanceAxis_100, false);
        }
        float inverse = GameMath.InvLength_11C030(LengthEpsilon, bindWay);
        bindWay.X = GameMath.Ps2Mul(bindWay.X, inverse);
        bindWay.Y = GameMath.Ps2Mul(bindWay.Y, inverse);
        bindWay.Z = GameMath.Ps2Mul(bindWay.Z, inverse);
        inverse = GameMath.InvLength_11C030(LengthEpsilon, way);
        way.X = GameMath.Ps2Mul(way.X, inverse);
        way.Y = GameMath.Ps2Mul(way.Y, inverse);
        way.Z = GameMath.Ps2Mul(way.Z, inverse);
        int angle = GameMath.VectorAngle_187BC8(new Vector3(bindWay.X, bindWay.Y, bindWay.Z), new Vector3(way.X, way.Y, way.Z));
        int turn = GameMath.Trunc(GameMath.Ps2Mul(angle, Blend_8));
        var rotation = Quaternion.Identity;
        if (turn != 0)
        {
            if ((Flags_4 & AxisTurned) != 0) rotation = GameMath.AxisAngle_18D798(new Vector3(InstanceAxis_100.X, InstanceAxis_100.Y, InstanceAxis_100.Z), turn);
            else
            {
                var about = new Vector3(GameMath.Ps2Sub(GameMath.Ps2Mul(bindWay.Y, way.Z), GameMath.Ps2Mul(bindWay.Z, way.Y)),
                                        GameMath.Ps2Sub(GameMath.Ps2Mul(bindWay.Z, way.X), GameMath.Ps2Mul(bindWay.X, way.Z)),
                                        GameMath.Ps2Sub(GameMath.Ps2Mul(bindWay.X, way.Y), GameMath.Ps2Mul(bindWay.Y, way.X)));
                rotation = GameMath.AxisAngle_18D798(about, turn);
            }
        }
        if (hasParent) start = GameMath.Transform_18E4F0(GameMath.RigidInverse_18E808(parent), start);
        if ((flags & 1) != 0) rot = GameMath.Mul_18D558(rotation, rot);
        else
        {
            rot = rotation;
            flags |= 1;
        }
        Translate_297E68(joint, ref translate, ref flags, start);
        return true;
    }

    private void Translate_297E68(int joint, ref Vector3 translate, ref int flags, Vector4 p)
    {
        if ((flags & 2) != 0)
        {
            translate = new Vector3(GameMath.Ps2Add(translate.X, GameMath.Ps2Mul(GameMath.Ps2Sub(p.X, translate.X), Blend_8)), // 2026-12-10
                                    GameMath.Ps2Add(translate.Y, GameMath.Ps2Mul(GameMath.Ps2Sub(p.Y, translate.Y), Blend_8)), // 2026-12-10
                                    GameMath.Ps2Add(translate.Z, GameMath.Ps2Mul(GameMath.Ps2Sub(p.Z, translate.Z), Blend_8))); // 2026-12-10
            return;
        }
        Twinsanity.TwinsanityInterchange.Common.Vector4? bind = Ogi is { } ogi && joint < ogi.Joints.Count ? ogi.Joints[joint].LocalTranslation : null; // Amedo
        float bx = bind?.X ?? 0f, by = bind?.Y ?? 0f, bz = bind?.Z ?? 0f;
        translate = new Vector3(GameMath.Ps2Add(bx, GameMath.Ps2Mul(GameMath.Ps2Sub(p.X, bx), Blend_8)), // 2026-12-10
                                GameMath.Ps2Add(by, GameMath.Ps2Mul(GameMath.Ps2Sub(p.Y, by), Blend_8)), // 2026-12-10
                                GameMath.Ps2Add(bz, GameMath.Ps2Mul(GameMath.Ps2Sub(p.Z, bz), Blend_8))); // 2026-12-10
        flags |= 2;
    }

    private PS2AnyOGI? Ogi => (Instance_60?.Anim?.ModelGroup ?? Instance_60?.Anim?.CurrentGroup)?.Ogi; // 2026-12-10

    private static Twinsanity.TwinsanityInterchange.Common.TwinJoint? ChildByReact_297FA0(PS2AnyOGI ogi, int joint, int react)
    {
        int index = ogi.Joints[joint].Index;
        foreach (var c in ogi.Joints)
        {
            if (c.ParentIndex != index || ReferenceEquals(c, ogi.Joints[joint])) continue;
            if (c.ReactId == react) return c;
            int at = ogi.Joints.IndexOf(c);
            if (ChildByReact_297FA0(ogi, at, react) is { } deeper) return deeper;
        }
        return null;
    }
}
