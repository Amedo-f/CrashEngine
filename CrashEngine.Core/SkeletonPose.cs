using System.Numerics;

namespace CrashEngine.Core;

// 2026-12-10
public sealed class OgiJoint
{
    public Vector4 BindPosition_0, BindRotation_10, WorldPosition_20, UnusedRotation_30, AdditionalRotation_40;
    public byte Id_50, Index_51, Parent_52, Detail_53;

    public uint DetailLevel => (uint)(Detail_53 >> 4);
}

// 2026-12-10
public interface IJointHook
{
    void PoseJoint(JointAnimator animator, ref Matrix4x4 matrix);
}

// 2026-12-10
public sealed class JointCallback
{
    public JointCallback? Next_0;
    public IJointHook? Object_4;
}

// 2026-12-10
public sealed class AnimationChain
{
    public AnimationChain? Next_0;
    public AnimationStatus? Main_4, BlendShapes_8;
}

// 2026-12-10
public sealed class JointAnimation
{
    public const int MostChildren = 12;

    public Matrix4x4 Transform_0;
    public Vector4 Scale_40;
    public uint Bits_50;
    public OgiJoint? Joint_54;
    public JointCallback? Callbacks_58;
    public AnimationChain? Chain_5C;
    public JointAnimation? Parent_60;
    public JointAnimation?[] Children_64 = new JointAnimation?[MostChildren];

    public uint ChildCount => (Bits_50 >> 1) & 0x1F;
}

// 2026-12-10
public sealed class JointAnimator
{
    public const uint HasRotation = 1, HasTranslation = 2, HasScale = 4, IndependentScaling = 8, NoParent = 0x10, Done = 0x20;

    public uint Flags_0;
    public OgiJoint? Joint_4;
    public JointAnimation? Animation_8;
    public uint Unused_C;
    public Vector4 Rotation_10, Translation_20, Scale_30;
}

// 2026-12-10
public sealed class JointMatrices
{
    public byte Detail_0;
    public uint Frame_4;
    public Matrix4x4[] Start_8 = [];
    public int End_C;
}

// 2026-12-14
public sealed class BlendShapeWeights
{
    public const int MostShapes = 15;

    public byte Count_0, Index_1;
    public float[]? Room_4, Current_8, Next_C;
    private readonly float[] _roomA = new float[MostShapes], _roomB = new float[MostShapes]; // Amedo 2026-12-14

    // Amedo 2026-12-14
    public float[] TakeRoom(int count)
    {
        var room = ReferenceEquals(Current_8, _roomA) ? _roomB : _roomA;
        Array.Clear(room, 0, count);
        return room;
    }
}

// 2026-12-10
public static class SkeletonPose
{
    public static Vector4 JointScale_3234F0 = new(1f, 1f, 1f, 1f);

    [ThreadStatic] private static JointAnimator? StackAnimator;

    // 2026-12-10
    public static Vector4 Lerp(Vector4 from, Vector4 to, float share)
    {
        var lerp = GameMath.Ps2Sub(GameMath.Ps2Add(from, Vector4.Zero), GameMath.Ps2Mul(from, share)); // Amedo 2026-12-10
        lerp = GameMath.Ps2Madd(lerp, to, share);
        return new Vector4(lerp.X, lerp.Y, lerp.Z, 1f);
    }

    // Amedo 2026-12-10
    private static Vector4 Toward(Vector4 from, Vector4 to, float share)
    {
        var toward = GameMath.Ps2Madd(from, GameMath.Ps2Sub(to, from), share);
        return new Vector4(toward.X, toward.Y, toward.Z, 1f);
    }

    // 2026-12-10
    public static void PoseAtBind(float share, JointAnimator animator)
    {
        var joint = animator.Joint_4!;
        if (share < 1f)
        {
            var rotation = RotateJoint_297B40(share, animator, joint.BindRotation_10);
            ScaleJoint_297D88(share, animator, JointScale_3234F0);
            TranslateJoint_297E68(share, animator, joint.BindPosition_0);
            animator.Rotation_10 = rotation;
            return;
        }

        animator.Flags_0 |= JointAnimator.HasRotation;
        animator.Rotation_10 = joint.BindRotation_10;
        animator.Flags_0 |= JointAnimator.HasScale | JointAnimator.HasTranslation;
        animator.Scale_30 = JointScale_3234F0;
        animator.Translation_20 = joint.BindPosition_0;
    }

    // 2026-12-10
    public static Vector4 RotateJoint_297B40(float share, JointAnimator animator, Vector4 to)
    {
        Vector4 from;
        if ((animator.Flags_0 & JointAnimator.HasRotation) != 0)
        {
            from = animator.Rotation_10;
        }
        else
        {
            animator.Flags_0 |= JointAnimator.HasRotation;
            from = animator.Joint_4!.BindRotation_10;
        }

        return GameMath.SlerpRotations_1C0(to, from, new Vector4(share, share, share, 1f));
    }

    // 2026-12-10
    public static void DoAnimation_294480(float weight, JointAnimator animator, AnimationChain? chain)
    {
        var status = chain?.Main_4;
        if (status is null)
        {
            PoseAtBind(weight, animator);
            return;
        }

        do
        {
            float share = GameMath.Ps2Mul(status.Weight_28, weight);
            var next = status.Next_2C;
            if (status.Main_4 is { } data)
            {
                AnimateJoint_293EC0(share, status.FrameShare_1C, animator, data);
            }
            else if (status.BlendShapes_8 is not null || chain!.Next_0 is null)
            {
                PoseAtBind(share, animator);
            }
            else
            {
                DoAnimation_294480(share, animator, chain.Next_0);
            }

            status = next;
        } while (status is not null);
    }

    // 2026-12-10
    public static void AnimateJoint_293EC0(float weight, float frameShare, JointAnimator animator, AnimationData data)
    {
        var joint = animator.Joint_4!;
        var settings = data.Settings_4[joint.Index_51];
        var reader = new TrackReader
        {
            Statics_0 = settings.Statics_2,
            Unused_2 = (ushort)((1 << ((settings.Flags_0 >> 8) & 0xF)) - 1),
            Values = data.Values,
            StaticValues_4 = data.Statics_8 + settings.StaticIndex_4,
            Current_8 = data.Current_C + settings.FrameIndex_6,
            Next_C = data.Next_10 + settings.FrameIndex_6,
        };
        Vector4 moveNow = default, moveNext = default;
        AnimationTrackReader.ReadChannels(ref reader, ref moveNow, ref moveNext);
        Vector4 anglesNow = default, anglesNext = default;
        AnimationTrackReader.ReadJointAngle_297BA8(ref reader, ref anglesNow.X, ref anglesNext.X);
        AnimationTrackReader.ReadJointAngle_297BA8(ref reader, ref anglesNow.Y, ref anglesNext.Y);
        AnimationTrackReader.ReadJointAngle_297BA8(ref reader, ref anglesNow.Z, ref anglesNext.Z);
        anglesNext.W = frameShare;
        Vector4 move = default;
        var rotation = GameMath.EulerRotation_818(anglesNow, anglesNext, moveNow, moveNext, ref move);
        Vector4 scaleNow = default, scaleNext = default;
        AnimationTrackReader.ReadChannels(ref reader, ref scaleNow, ref scaleNext);
        if ((settings.Flags_0 & 0x2000) != 0)
        {
            animator.Flags_0 |= JointAnimator.IndependentScaling;
        }

        var scale = Lerp(scaleNow, scaleNext, frameShare);
        if ((settings.Flags_0 & 0x1000) != 0)
        {
            rotation = GameMath.TurnRotation_A70(rotation, joint.AdditionalRotation_40);
        }

        if (weight < 1f)
        {
            var blended = RotateJoint_297B40(weight, animator, rotation);
            ScaleJoint_297D88(weight, animator, scale);
            TranslateJoint_297E68(weight, animator, move);
            animator.Rotation_10 = blended;
            return;
        }

        animator.Scale_30 = scale;
        animator.Translation_20 = move;
        animator.Flags_0 |= JointAnimator.HasScale | JointAnimator.HasTranslation;
        animator.Rotation_10 = rotation;
        animator.Flags_0 |= JointAnimator.HasRotation;
    }

    // 2026-12-10
    public static void ScaleJoint_297D88(float share, JointAnimator animator, Vector4 scale)
    {
        var from = (animator.Flags_0 & JointAnimator.HasScale) != 0 ? animator.Scale_30 : JointScale_3234F0;
        animator.Scale_30 = Toward(from, scale, share); // Amedo 2026-12-10
        animator.Flags_0 |= JointAnimator.HasScale;
    }

    // 2026-12-10
    public static void TranslateJoint_297E68(float share, JointAnimator animator, Vector4 translation)
    {
        var from = (animator.Flags_0 & JointAnimator.HasTranslation) != 0 ? animator.Translation_20 : animator.Joint_4!.BindPosition_0;
        animator.Translation_20 = Toward(from, translation, share); // Amedo 2026-12-10
        animator.Flags_0 |= JointAnimator.HasTranslation;
    }

    // 2026-12-10
    public static Matrix4x4 JointMatrix(Vector4? rotation, Vector4? parentScale, Vector4? scale, Vector4? translation, Matrix4x4? parent)
    {
        Vector4 row1 = default, row2 = default, row3 = default;
        if (rotation is { } turn)
        {
            var scaleOfParent = parentScale ?? new Vector4(1f, 1f, 1f, 1f);
            if (scale is { } own) GameMath.JointRotationScaled_668(turn, scaleOfParent, own, ref row1, ref row2, ref row3);
            else GameMath.JointRotation_548(turn, scaleOfParent, ref row1, ref row2, ref row3);
        }
        else
        {
            row1 = new Vector4(1f, 0f, 0f, 0f);
            row2 = new Vector4(0f, 1f, 0f, 0f);
            row3 = new Vector4(0f, 0f, 1f, 0f);
        }

        var row4 = translation ?? new Vector4(0f, 0f, 0f, 1f);
        var matrix = new Matrix4x4(row1.X, row1.Y, row1.Z, row1.W, row2.X, row2.Y, row2.Z, row2.W, row3.X, row3.Y, row3.Z, row3.W,
                                   row4.X, row4.Y, row4.Z, row4.W);
        return parent is { } p ? GameMath.MultiplyByParent_790(matrix, p) : matrix;
    }

    // 2026-12-10
    public static void CreateJointTransform_294300(JointAnimator animator, JointAnimation? parent, bool markDone, ref Matrix4x4 output)
    {
        if ((animator.Flags_0 & JointAnimator.Done) != 0)
        {
            return;
        }

        Vector4? rotation = null, parentScale = null, scale = null;
        if ((animator.Flags_0 & JointAnimator.HasRotation) != 0)
        {
            rotation = animator.Rotation_10;
            if ((animator.Flags_0 & JointAnimator.IndependentScaling) != 0 && parent is not null)
            {
                parentScale = parent.Scale_40;
            }

            if ((animator.Flags_0 & JointAnimator.HasScale) != 0)
            {
                scale = animator.Scale_30;
            }
        }

        var animation = animator.Animation_8!;
        if ((animator.Flags_0 & JointAnimator.HasScale) != 0) animation.Scale_40 = animator.Scale_30;
        else if (parent is null) animation.Scale_40 = new Vector4(1f, 1f, 1f, 1f);
        else animation.Scale_40 = parent.Scale_40;
        animation.Bits_50 |= 1;
        Vector4? translation = (animator.Flags_0 & JointAnimator.HasTranslation) != 0 ? animator.Translation_20 : null;
        Matrix4x4? parentMatrix = parent is not null && (animator.Flags_0 & JointAnimator.NoParent) == 0 ? parent.Transform_0 : null;
        if (markDone)
        {
            animator.Flags_0 |= JointAnimator.Done;
        }

        output = JointMatrix(rotation, parentScale, scale, translation, parentMatrix);
    }

    public const byte NoJoint = 0xFF;

    private static JointAnimation NewJointAnimation(OgiJoint joint, JointAnimation? parent) =>
        new() { Joint_54 = joint, Callbacks_58 = null, Chain_5C = null, Parent_60 = parent, Transform_0 = Matrix4x4.Identity };

    // 2026-12-10
    public static JointAnimation? GetJointAnimationFromParentJoint(JointAnimation parent, OgiJoint joint)
    {
        uint count = parent.ChildCount;
        if (!(count < JointAnimation.MostChildren))
        {
            return null;
        }

        for (var child = 0; child < count; child++)
        {
            if (parent.Children_64[child]!.Joint_54 == joint)
            {
                return parent.Children_64[child];
            }
        }

        var animation = NewJointAnimation(joint, parent);
        animation.Bits_50 = 0;
        parent.Children_64[parent.ChildCount] = animation;
        parent.Bits_50 = (parent.Bits_50 & ~0x3Eu) | (((parent.ChildCount + 1) & 0x1F) << 1);
        return animation;
    }

    // 2026-12-10
    public static JointAnimation? SetJointAnimations(OgiJoint[] joints, JointAnimation?[] animations, JointAnimation? root)
    {
        for (var index = 0; index < joints.Length; index++)
        {
            var joint = joints[index];
            JointAnimation? animation;
            if (joint.Parent_52 == NoJoint)
            {
                if (root is null)
                {
                    root = NewJointAnimation(joint, null);
                    root.Bits_50 = 0;
                }

                animation = root;
            }
            else
            {
                animation = GetJointAnimationFromParentJoint(animations[joint.Parent_52]!, joint);
            }

            animations[index] = animation;
        }

        return root;
    }

    // 2026-12-10
    public static void TransformJoints_294B18(JointAnimation joint, AnimationChain? chain, JointAnimation? parent, JointMatrices matrices)
    {
        if (joint.Chain_5C is not null)
        {
            chain = joint.Chain_5C;
        }

        var animator = StackAnimator ??= new JointAnimator();
        animator.Animation_8 = joint;
        animator.Joint_4 = joint.Joint_54;
        animator.Flags_0 = 0;
        DoAnimation_294480(1f, animator, chain);
        var matrix = default(Matrix4x4);
        for (var callback = joint.Callbacks_58; callback is not null; callback = callback.Next_0)
        {
            callback.Object_4?.PoseJoint(animator, ref matrix);
        }

        CreateJointTransform_294300(animator, parent, true, ref matrix);
        joint.Transform_0 = matrix;
        matrices.Start_8[matrices.End_C++] = joint.Transform_0;
        if (joint.Joint_54!.DetailLevel < matrices.Detail_0)
        {
            return;
        }

        for (var child = 0; child < joint.ChildCount; child++)
        {
            TransformJoints_294B18(joint.Children_64[child]!, chain, joint, matrices);
        }
    }

    // 2026-12-14
    public static void FacialAnimation_294E58(OgiAnimator animator, BlendShapeWeights weights)
    {
        var chain = animator.Root_8!.Chain_5C;
        var status = chain?.BlendShapes_8;
        while (status is not null)
        {
            var next = status.Next_2C;
            float weight = status.Weight_28;
            if (status.BlendShapes_8 is { } data)
            {
                AnimationTrackReader.BlendShapesFrame_293958(weights, data, weight, status.FrameShare_1C);
            }
            else
            {
                for (int shape = 0; shape < weights.Count_0; shape++)
                {
                    weights.Index_1 = (byte)shape;
                    float value = weights.Current_8 is { } current ? GameMath.Ps2Mul(current[weights.Index_1], GameMath.Ps2Sub(1f, weight)) : 0f;
                    weights.Next_C![weights.Index_1++] = value;
                }
            }

            status = next;
        }
    }

    // 2026-12-14
    public static void ResetBlendShapeWeights_297AC8(BlendShapeWeights weights)
    {
        weights.Count_0 = 0;
        weights.Room_4 = null;
    }
}
