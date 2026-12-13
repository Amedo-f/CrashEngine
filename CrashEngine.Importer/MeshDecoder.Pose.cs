using CrashEngine.Renderer;
using SysVec3 = System.Numerics.Vector3;
using TwinAnimation = Twinsanity.TwinsanityInterchange.Common.Animation.TwinAnimation;
using TwinMorphAnimation = Twinsanity.TwinsanityInterchange.Common.Animation.TwinMorphAnimation;
using TwinTransformType = Twinsanity.TwinsanityInterchange.Common.Animation.Enums.TransformType;
using System.Numerics;
using CrashEngine.Core;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code;

namespace CrashEngine.Importer;

public static partial class MeshDecoder
{
    public static Dictionary<int, Matrix4x4> ComputeJointWorlds(PS2AnyOGI ogi)
    {
        var world = new Dictionary<int, Matrix4x4>();
        if (ogi.Joints.Count == 0) return world;

        world[ogi.Joints[0].Index] = BindLocal(ogi.Joints[0]); // Amedo 2026-09-26
        for (int i = 1; i < ogi.Joints.Count; i++)
        {
            var j = ogi.Joints[i];
            var local = BindLocal(j); // Amedo 2026-09-26
            var parent = world.TryGetValue(j.ParentIndex, out var pw) ? pw : Matrix4x4.Identity;
            world[j.Index] = local * parent;
        }
        return world;
    }

    // Amedo 2026-09-26
    private static Matrix4x4 BindLocal(Twinsanity.TwinsanityInterchange.Common.TwinJoint j)
    {
        var q = new Quaternion(j.LocalRotation.X, j.LocalRotation.Y, j.LocalRotation.Z, j.LocalRotation.W);
        return Matrix4x4.CreateFromQuaternion(q) *
               Matrix4x4.CreateTranslation(j.LocalTranslation.X, j.LocalTranslation.Y, j.LocalTranslation.Z);
    }


    public static Matrix4x4[] SampleAnimationPose(PS2AnyOGI ogi, TwinAnimation anim, float frameF, bool loop = false) // Amedo 2026-09-26
        => SampleAnimationPose(ogi, anim, frameF, out _, loop);

    // Amedo 2026-09-26
    public static Matrix4x4[] SampleAnimationPose(PS2AnyOGI ogi, TwinAnimation anim, float frameF,
        out Dictionary<int, Matrix4x4> jointWorlds, bool loop = false)
    {
        if (ogi.Joints.Count == 0 || anim.JointSettings.Count == 0 || anim.AnimatedTransformations.Count == 0)
        {
            jointWorlds = new Dictionary<int, Matrix4x4>();
            return IdentityBones();
        }
        var (f0, f1, t) = AnimFramePair(anim.AnimatedTransformations.Count, frameF, loop);
        return SampleLayeredPose(ogi, [new PoseLayer(anim, f0, f1, t, 1f)], out jointWorlds);
    }

    // Amedo 2026-09-27
    public readonly record struct PoseLayer(TwinAnimation? Anim, int F0, int F1, float Frac, float Weight);

    // Amedo 2026-09-28
    public interface IJointControllers
    {
        void Rotate(int reactId, ref Quaternion rot, bool hasRotation);
        bool Transform(int reactId, ref Matrix4x4 model);
    }

    // Amedo 2026-10-02
    public interface IJointBasis
    {
        bool WantsPreWorld(int reactId, out Quaternion rotBefore);
        void PreWorld(int reactId, in Matrix4x4 world);
    }

    // Amedo
    public interface IJointPoser
    {
        bool Pose(int reactId, int joint, ref SysVec3 translate, ref Quaternion rot, ref int flags, in Matrix4x4 current, in Matrix4x4 parent, bool hasParent);
    }

    // 2026-12-10
    public static Matrix4x4[] SampleLayeredPose(PS2AnyOGI ogi, IReadOnlyList<PoseLayer> layers, out Dictionary<int, Matrix4x4> jointWorlds,
                                                       IJointControllers? controllers = null, PoseBuffers? buffers = null, int reactSlots = 0xFF)
    {
        var skeleton = SkeletonOf(ogi, buffers);
        var bind = Bind(ogi);
        while (skeleton.Statuses.Count < layers.Count)
        {
            skeleton.Statuses.Add(new AnimationStatus());
            skeleton.Datas.Add(new AnimationData());
        }

        AnimationStatus? first = null, previous = null;
        for (int li = 0; li < layers.Count; li++)
        {
            var layer = layers[li];
            var status = skeleton.Statuses[li];
            status.Weight_28 = layer.Weight;
            status.FrameShare_1C = layer.Frac;
            status.BlendShapes_8 = null;
            status.Next_2C = null;
            status.Main_4 = null;
            if (layer.Anim is { } anim && anim.AnimatedTransformations.Count > 0 && TrackOf(anim) is { } track && track.Settings.Length >= skeleton.MostIndex)
            {
                var data = skeleton.Datas[li];
                data.Information_0 = track.Information;
                AnimationTrackReader.FindFrames(data, (uint)layer.F0, (uint)layer.F1);
                status.Main_4 = data;
            }

            if (previous is null) first = status;
            else previous.Next_2C = status;
            previous = status;
        }

        skeleton.Chain.Main_4 = first;
        HookControllers(ogi, skeleton, bind, controllers, reactSlots);
        skeleton.Matrices.Detail_0 = 0;
        skeleton.Matrices.End_C = 0;
        SkeletonPose.TransformJoints_294B18(skeleton.Root!, null, null, skeleton.Matrices);
        return PoseOut(ogi, skeleton, bind, buffers, out jointWorlds);
    }

    // 2026-12-10
    internal static Matrix4x4[] SampleChainPose(PS2AnyOGI ogi, LiteralSkeleton tree, out Dictionary<int, Matrix4x4> jointWorlds,
                                                IJointControllers? controllers, PoseBuffers buffers, int reactSlots)
    {
        var bind = Bind(ogi);
        HookControllers(ogi, tree, bind, controllers, reactSlots);
        SetAsideUnfitData(tree); // Amedo
        tree.Matrices.Detail_0 = 0;
        tree.Matrices.End_C = 0;
        try { SkeletonPose.TransformJoints_294B18(tree.Root!, null, null, tree.Matrices); }
        finally { PutBackUnfitData(tree); } // Amedo
        return PoseOut(ogi, tree, bind, buffers, out jointWorlds);
    }

    // Amedo
    private static void SetAsideUnfitData(LiteralSkeleton tree)
    {
        tree.Unfit.Clear();
        foreach (var node in tree.Nodes)
            for (var status = node?.Chain_5C?.Main_4; status is not null; status = status.Next_2C)
                if (status.Main_4 is { } data && data.Settings_4.Length < tree.MostIndex)
                {
                    tree.Unfit.Add((status, data));
                    status.Main_4 = null;
                }
    }

    // Amedo
    private static void PutBackUnfitData(LiteralSkeleton tree)
    {
        foreach (var (status, data) in tree.Unfit) status.Main_4 = data;
        tree.Unfit.Clear();
    }

    // 2026-12-10
    private static void HookControllers(PS2AnyOGI ogi, LiteralSkeleton skeleton, BindData bind, IJointControllers? controllers, int reactSlots)
    {
        for (int i = 0; i < skeleton.Joints.Length; i++)
        {
            if (skeleton.Nodes[i] is not { } node) continue;
            var hook = skeleton.Hooks[i];
            hook.Controllers = controllers;
            node.Callbacks_58 = controllers is not null && ReactJoint_2952A0(ogi, bind, i, reactSlots) ? hook.Callback : null;
        }
    }

    // 2026-12-10
    private static Matrix4x4[] PoseOut(PS2AnyOGI ogi, LiteralSkeleton skeleton, BindData bind, PoseBuffers? buffers, out Dictionary<int, Matrix4x4> jointWorlds)
    {
        int n = skeleton.Joints.Length;
        Matrix4x4[] bones;
        Dictionary<int, Matrix4x4> worlds;
        if (buffers is null)
        {
            bones = IdentityBones();
            worlds = new Dictionary<int, Matrix4x4>();
        }
        else
        {
            bones = buffers.Bones;
            worlds = buffers.Worlds;
            if (!ReferenceEquals(buffers.Written, skeleton) || !ReferenceEquals(buffers.WrittenOgi, ogi)) // Amedo 2026-12-10
            {
                Array.Fill(bones, Matrix4x4.Identity);
                worlds.Clear();
                buffers.Written = skeleton;
                buffers.WrittenOgi = ogi;
                buffers.Used = 0;
                buffers.Fills++;
            }
        }

        for (int i = 0; i < n; i++)
        {
            if (skeleton.Nodes[i] is not { } node) continue;
            var j = ogi.Joints[i];
            worlds[j.Index] = node.Transform_0;
            if (j.Index < 0 || j.Index >= RenderPipeline.MaxBones || !bind.HasInverse[i]) continue;
            bones[j.Index] = bind.Inverse[i] * node.Transform_0;
            if (buffers is not null && buffers.Used <= j.Index) buffers.Used = j.Index + 1; // Amedo 2026-12-10
        }

        jointWorlds = worlds;
        return bones;
    }

    // 2026-12-10
    internal sealed class LiteralSkeleton
    {
        public PS2AnyOGI? Ogi;
        public OgiJoint[] Joints = [];
        public JointAnimation?[] Nodes = [];
        public JointAnimation? Root;
        public int MostIndex;
        public readonly JointMatrices Matrices = new();
        public readonly AnimationChain Chain = new();
        public readonly List<AnimationStatus> Statuses = new();
        public readonly List<AnimationData> Datas = new();
        public ControllerHook[] Hooks = [];
        public readonly List<(AnimationStatus Status, AnimationData Data)> Unfit = new(); // Amedo
    }

    // 2026-12-10
    private static LiteralSkeleton SkeletonOf(PS2AnyOGI ogi, PoseBuffers? buffers)
    {
        if (buffers?.Skeleton is { } kept && kept.Ogi == ogi && kept.Joints.Length == ogi.Joints.Count) return kept;
        var skeleton = NewSkeleton(ogi);
        skeleton.Root!.Chain_5C = skeleton.Chain;
        if (buffers is not null) buffers.Skeleton = skeleton;
        return skeleton;
    }

    // 2026-12-10
    internal static LiteralSkeleton NewSkeleton(PS2AnyOGI ogi)
    {
        int n = ogi.Joints.Count;
        var skeleton = new LiteralSkeleton { Ogi = ogi, Joints = new OgiJoint[n], Nodes = new JointAnimation?[n], Hooks = new ControllerHook[n] };
        for (int i = 0; i < n; i++)
        {
            skeleton.Joints[i] = OgiJointOf(ogi.Joints[i]);
            skeleton.MostIndex = Math.Max(skeleton.MostIndex, skeleton.Joints[i].Index_51 + 1);
            skeleton.Hooks[i] = new ControllerHook(ogi.Joints[i].ReactId, i);
        }

        skeleton.Root = SkeletonPose.SetJointAnimations(skeleton.Joints, skeleton.Nodes, null);
        skeleton.Matrices.Start_8 = new Matrix4x4[n];
        return skeleton;
    }

    // 2026-12-10
    private static OgiJoint OgiJointOf(Twinsanity.TwinsanityInterchange.Common.TwinJoint j)
    {
        static Vector4 V(Twinsanity.TwinsanityInterchange.Common.Vector4 v) => new(v.X, v.Y, v.Z, v.W);
        return new OgiJoint
        {
            BindPosition_0 = V(j.LocalTranslation),
            BindRotation_10 = V(j.LocalRotation),
            WorldPosition_20 = V(j.WorldTranslation),
            UnusedRotation_30 = V(j.UnusedRotation),
            AdditionalRotation_40 = V(j.AdditionalAnimationRotation),
            Id_50 = (byte)j.ReactId,
            Index_51 = (byte)j.Index,
            Parent_52 = (byte)j.ParentIndex,
            Detail_53 = (byte)((j.ChildrenAmt1 & 0xF) | ((j.ChildrenAmt2 & 0xF) << 4)),
        };
    }

    // 2026-12-10
    private sealed class AnimationTrack
    {
        public AnimationDataInformation Information = new();
        public JointTrackSettings[] Settings = [];
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TwinAnimation, AnimationTrack> Tracks = new();

    // 2026-12-10
    public static void AnimationChanged(TwinAnimation animation)
    {
        if (!Tracks.TryGetValue(animation, out var kept)) return;
        var fresh = BuildTrack(animation);
        kept.Information.Layout_0 = fresh.Information.Layout_0;
        kept.Information.Frames_4 = fresh.Information.Frames_4;
        kept.Information.Disk_8 = fresh.Information.Disk_8;
        kept.Information.DiskSettings = fresh.Information.DiskSettings;
        kept.Settings = fresh.Settings;
    }

    private static AnimationTrack TrackOf(TwinAnimation animation) => Tracks.GetValue(animation, BuildTrack);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PS2AnyAnimation, GameAnimation> GameAnimations = new();
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<AnimationDataInformation, PS2AnyAnimation> FaceSources = new();

    // 2026-12-10
    public static GameAnimation GameAnimationOf(PS2AnyAnimation animation)
    {
        var game = GameAnimations.GetValue(animation, a =>
        {
            var made = new GameAnimation();
            FaceSources.Add(made.BlendShapes_18, a);
            return made;
        });
        var main = animation.MainAnimation;
        bool fits = animation.HasAnimationData && main.JointSettings.Count > 0 && 0 < animation.TotalFrames &&
                    animation.TotalFrames <= main.AnimatedTransformations.Count; // Amedo
        if (fits) game.Main_C = TrackOf(main).Information;
        game.Id_4 = animation.GetID();
        game.Bits_8 = (fits ? 1u : 0u) | (animation.HasFacialAnimationData ? 2u : 0u) | ((uint)animation.TotalFrames << 2) |
                      ((uint)(animation.DefaultFPS & 0x1F) << 18);
        return game;
    }

    // 2026-12-10
    public static PS2AnyAnimation? FaceSourceOf(AnimationDataInformation information) =>
        FaceSources.TryGetValue(information, out var animation) ? animation : null;

    // 2026-12-10
    private static AnimationTrack BuildTrack(TwinAnimation animation)
    {
        byte[] raw;
        using (var stream = new MemoryStream())
        {
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.Default, true)) animation.Write(writer);
            raw = stream.ToArray();
        }

        uint layout = BitConverter.ToUInt32(raw, 0);
        int joints = (int)(layout & 0x7F);
        var settings = new JointTrackSettings[joints];
        int at = 6;
        for (int i = 0; i < joints; i++, at += 8)
        {
            settings[i] = new JointTrackSettings
            {
                Flags_0 = BitConverter.ToUInt16(raw, at), Statics_2 = BitConverter.ToUInt16(raw, at + 2),
                StaticIndex_4 = BitConverter.ToUInt16(raw, at + 4), FrameIndex_6 = BitConverter.ToUInt16(raw, at + 6),
            };
        }

        var disk = new short[(raw.Length - at) / 2];
        for (int i = 0; i < disk.Length; i++) disk[i] = BitConverter.ToInt16(raw, at + 2 * i);
        return new AnimationTrack
        {
            Information = new AnimationDataInformation { Layout_0 = layout, Frames_4 = BitConverter.ToUInt16(raw, 4), Disk_8 = disk, DiskSettings = settings },
            Settings = settings,
        };
    }

    // 2026-12-10
    internal sealed class ControllerHook : IJointHook
    {
        public readonly int ReactId, Joint;
        public readonly JointCallback Callback;
        public IJointControllers? Controllers;

        public ControllerHook(int reactId, int joint)
        {
            ReactId = reactId;
            Joint = joint;
            Callback = new JointCallback { Object_4 = this };
        }

        public void PoseJoint(JointAnimator animator, ref Matrix4x4 matrix)
        {
            if (Controllers is not { } controllers) return;
            var parent = animator.Animation_8!.Parent_60;
            var rotation = Turn(animator.Rotation_10);
            controllers.Rotate(ReactId, ref rotation, (animator.Flags_0 & JointAnimator.HasRotation) != 0);
            animator.Rotation_10 = Turn(rotation);
            if (controllers is IJointPoser poser)
            {
                var world = default(Matrix4x4);
                SkeletonPose.CreateJointTransform_294300(animator, parent, false, ref world);
                var move = new SysVec3(animator.Translation_20.X, animator.Translation_20.Y, animator.Translation_20.Z);
                var turn = Turn(animator.Rotation_10);
                int flags = (int)(animator.Flags_0 & 7);
                if (poser.Pose(ReactId, Joint, ref move, ref turn, ref flags, world, parent?.Transform_0 ?? Matrix4x4.Identity, parent is not null))
                {
                    animator.Translation_20 = new Vector4(move, 1f);
                    animator.Rotation_10 = Turn(turn);
                    animator.Flags_0 = (animator.Flags_0 & ~7u) | (uint)(flags & 7);
                }
            }

            if (controllers is IJointBasis basis && basis.WantsPreWorld(ReactId, out var before))
            {
                var kept = animator.Rotation_10;
                animator.Rotation_10 = Turn(before);
                var pre = default(Matrix4x4);
                SkeletonPose.CreateJointTransform_294300(animator, parent, false, ref pre);
                animator.Rotation_10 = kept;
                basis.PreWorld(ReactId, pre);
            }

            var made = default(Matrix4x4);
            SkeletonPose.CreateJointTransform_294300(animator, parent, true, ref made);
            controllers.Transform(ReactId, ref made);
            matrix = made;
        }

        private static Quaternion Turn(Vector4 v) => new(v.X, v.Y, v.Z, v.W);
        private static Vector4 Turn(Quaternion q) => new(q.X, q.Y, q.Z, q.W);
    }

    // Amedo
    public static int JointIndexByID_2989E8(PS2AnyOGI ogi, int reactId)
    {
        for (int i = 0; i < ogi.Joints.Count; i++)
            if (ogi.Joints[i].ReactId == (reactId & 0xFF)) return i;
        return 0xFF;
    }

    // Amedo
    private static bool ReactJoint_2952A0(PS2AnyOGI ogi, BindData bind, int joint, int reactSlots)
    {
        int react = ogi.Joints[joint].ReactId;
        return react < Math.Min((int)ogi.HeaderReactJointAmount, reactSlots) && bind.ReactFirst[joint];
    }

    // Amedo 2026-09-29
    public sealed class PoseBuffers
    {
        internal Matrix4x4[] Bones = new Matrix4x4[RenderPipeline.MaxBones]; // Amedo 2026-12-10
        internal readonly Dictionary<int, Matrix4x4> Worlds = new();
        internal readonly List<PoseLayer> Layers = new();
        internal LiteralSkeleton? Skeleton;
        internal LiteralSkeleton? Written; // Amedo 2026-12-10
        internal PS2AnyOGI? WrittenOgi; // Amedo 2026-12-10
        internal int Used; // Amedo 2026-12-10
        internal int Fills; // Amedo 2026-12-10
    }

    // Amedo 2026-09-29
    private sealed class BindData
    {
        public Matrix4x4[] Inverse = [];
        public bool[] HasInverse = [];
        public bool[] ReactFirst = []; // Amedo
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PS2AnyOGI, BindData> Binds = new(); // Amedo 2026-09-29

    // Amedo 2026-09-29
    private static BindData Bind(PS2AnyOGI ogi) => Binds.GetValue(ogi, o =>
    {
        var world = ComputeJointWorlds(o);
        var data = new BindData { Inverse = new Matrix4x4[o.Joints.Count], HasInverse = new bool[o.Joints.Count], ReactFirst = new bool[o.Joints.Count] };
        for (int i = 0; i < o.Joints.Count; i++) data.ReactFirst[i] = JointIndexByID_2989E8(o, o.Joints[i].ReactId) == i; // Amedo
        for (int i = 0; i < o.Joints.Count; i++)
            if (world.TryGetValue(o.Joints[i].Index, out var bw) && Matrix4x4.Invert(bw, out var inv))
            {
                data.Inverse[i] = inv;
                data.HasInverse[i] = true;
            }
        return data;
    });

    // Amedo 2026-09-26
    private static Matrix4x4[] IdentityBones()
    {
        var bones = new Matrix4x4[RenderPipeline.MaxBones];
        for (int i = 0; i < bones.Length; i++) bones[i] = Matrix4x4.Identity;
        return bones;
    }

    // Amedo 2026-09-26
    private static (int F0, int F1, float T) AnimFramePair(int frames, float frameF, bool loop)
    {
        int last = frames - 1;
        if (loop && frames > 1)
        {
            frameF %= frames;
            if (frameF < 0f) frameF += frames;
            if (frameF >= frames) frameF = 0f;
            int cur = (int)frameF;
            return (cur, cur == last ? 0 : cur + 1, frameF - cur);
        }
        frameF = Math.Clamp(frameF, 0, last);
        int f0 = (int)frameF;
        return (f0, Math.Min(f0 + 1, last), frameF - f0);
    }

    private static float GsAlpha(float a) => Math.Clamp(a * (255f / 128f), 0f, 1f); // Amedo 2026-09-27

    // Amedo 2026-09-27
    public static float[] SampleFacialWeights(TwinMorphAnimation facialAnim, int f0, int f1, float t)
    {
        var weights = new float[MaxMorphShapes];
        int frames = facialAnim.AnimatedTransformations.Count;
        if (facialAnim.JointSettings.Count == 0 || frames == 0)
            return weights;
        f0 = Math.Clamp(f0, 0, frames - 1);
        f1 = Math.Clamp(f1, 0, frames - 1);

        var js = facialAnim.JointSettings[0];
        int staticIdx = js.TransformationIndex;
        int curIdx    = js.AnimationTransformationIndex;
        int nextIdx   = js.AnimationTransformationIndex;

        int shapes = Math.Min((int)js.FacialShapesAmount, MaxMorphShapes);
        for (int i = 0; i < shapes; i++)
        {
            if (js.AnimationMorph[i] == TwinTransformType.Animated)
            {
                float w0 = facialAnim.AnimatedTransformations[f0].Transforms[curIdx++].Value;
                float w1 = facialAnim.AnimatedTransformations[f1].Transforms[nextIdx++].Value;
                weights[i] = w1 * t + w0 * (1f - t); // Amedo 2026-09-26
            }
            else
            {
                weights[i] = facialAnim.StaticTransformations[staticIdx++].Value;
            }
        }
        return weights;
    }

    // Amedo 2026-09-26
    public static Quaternion GameEulerToQuaternion(float rx, float ry, float rz) // Amedo 2026-10-04
    {
        float hx = rx * 0.5f, hy = ry * 0.5f, hz = rz * 0.5f;
        float sx = MathF.Sin(hx), cx = MathF.Cos(hx);
        float sy = MathF.Sin(hy), cy = MathF.Cos(hy);
        float sz = MathF.Sin(hz), cz = MathF.Cos(hz);
        return new Quaternion(
            sx * cy * cz - cx * sy * sz,
            cx * sy * cz + sx * cy * sz,
            cx * cy * sz - sx * sy * cz,
            cx * cy * cz + sx * sy * sz);
    }
}
