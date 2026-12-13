using CrashEngine.Core;
using CrashEngine.Renderer;

namespace CrashEngine.Importer;

public sealed class AnimatedObject : CrashEngine.Core.Component
{
    public sealed class SlotGroup
    {
        public ushort SlotIndex;
        public ushort AnimId;
        public Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyAnimation Anim { get; set; } = null!;
        public Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyOGI Ogi { get; set; } = null!;
        public Entity MeshRoot { get; set; } = null!;
        public bool StaticMesh { get; set; } // Amedo 2026-09-28
        public List<(Entity Child, int JointIndex, System.Numerics.Matrix4x4 BindLocal)> AttachedRigidParts { get; } = new();
        public List<MeshDecoder.MorphMesh> MorphMeshes { get; } = new();
    }

    public List<SlotGroup> Groups { get; } = new();
    public List<SlotGroup> ModelGroups { get; } = new(); // Amedo 2026-09-28
    public SlotGroup? DefaultGroup { get; set; }
    public SlotGroup? CurrentGroup { get; private set; }
    private Entity? _modelRoot; // Amedo 2026-09-28
    public SlotGroup? ModelGroup { get; private set; } // Amedo 2026-10-01
    public Entity? VisibleRoot => _modelRoot ?? CurrentGroup?.MeshRoot ?? (NoModel ? null : DefaultGroup?.MeshRoot); // 2026-12-03
    public bool NoModel { get; private set; } // 2026-12-03

    // 2026-12-03
    public void HideDefault()
    {
        NoModel = true;
        if (_modelRoot is null && CurrentGroup is null && DefaultGroup is not null) DefaultGroup.MeshRoot.Active = false;
    }

    // 2026-12-03
    public void ShowDefault()
    {
        if (!NoModel) return;
        NoModel = false;
        if (_modelRoot is null && CurrentGroup is null && DefaultGroup is not null) DefaultGroup.MeshRoot.Active = true;
    }

    public Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyAnimation? Current => CurrentGroup?.Anim;
    public System.Numerics.Matrix4x4[] BoneMatrices { get; private set; } = RenderPipeline.IdentityBoneMatrices;
    public Dictionary<int, System.Numerics.Matrix4x4>? JointWorlds { get; private set; } // Amedo 2026-09-26
    public Dictionary<int, System.Numerics.Matrix4x4>? ShownJointWorlds { get; private set; } // Amedo 2026-10-01
    public MeshDecoder.IJointControllers? Controllers { get; set; } // Amedo 2026-09-28
    public int ReactSlots { get; set; } = 0xFF; // Amedo
    private readonly MeshDecoder.PoseBuffers _pose = new(); // Amedo 2026-09-29
    private readonly MeshDecoder.PoseBuffers _shownPose = new(); // Amedo 2026-10-01

    public static float LogicAlpha { get; set; } = 1f; // Amedo 2026-10-01
    public static int LogicNowTicks { get; set; } // Amedo 2026-10-02
    public static int LogicStepTicks { get; set; }
    public static bool InLogicCompose { get => _inLogicCompose; private set => _inLogicCompose = value; } // Amedo 2026-10-02
    [ThreadStatic] private static bool _inLogicCompose; // Amedo 2026-12-11
    private bool _logicDriven;
    private bool _rebase;
    private int _prevNow;
    private int _version, _shownVersion = -1, _shownTicks = int.MinValue;

    // Amedo 2026-10-01
    public bool LogicDriven
    {
        get => _logicDriven;
        set
        {
            if (_logicDriven == value) return;
            _logicDriven = value;
            if (value) _rebase = true;
            else _clock = _now * TickTime;
            _version++;
        }
    }

    public float Speed { get; set; } = 1f; // Amedo 2026-09-26

    // Amedo 2026-09-27
    public const uint LoopFlag = 0x1000, BlendFlag = 0x2000, StartPhaseFlag = 0x20000, SyncPhaseFlag = 0x40000, BackwardFlag = 0x80000, AppendFlag = 0x100000;

    private const float TickRate = 9000f;
    internal const float TickTime = 1f / 9000f; // Amedo 2026-11-18

    // 2026-12-10
    private readonly OgiAnimator _animator = new();
    private readonly AnimationSettings _settings = new();
    private MeshDecoder.LiteralSkeleton? _tree;

    private double _clock;
    private int _now;
    private bool _paused;
    private bool _defaultLoop = true;

    private float[]? _faceOut;
    private float[]? _faceSrc;
    private int _faceCount;
    private bool _faceApplied;
    public IReadOnlyList<float>? FaceWeights => _faceCount > 0 ? _faceOut : null; // Amedo 2026-09-26

    // Amedo 2026-12-10
    private AnimationChain? RootChain => _tree?.Root?.Chain_5C;

    // Amedo 2026-12-10
    public AnimationChain? RootAnimationChain => RootChain;

    // Amedo 2026-12-10
    public SlotGroup? GroupOf(AnimationStatus status)
    {
        var information = status.Main_4?.Information_0 ?? status.BlendShapes_8?.Information_0;
        if (information is null) return null;
        foreach (var g in Groups)
        {
            var game = MeshDecoder.GameAnimationOf(g.Anim);
            if (game.Main_C == information || game.BlendShapes_18 == information) return g;
        }
        return null;
    }

    // Amedo 2026-09-27
    public (SlotGroup? From, float FromFrame, bool FromLoop, float Weight) BlendState
    {
        get
        {
            var last = RootChain?.Main_4;
            if (last?.Next_2C is null) return (null, 0f, false, 1f);
            var before = last;
            while (last.Next_2C is { } next)
            {
                before = last;
                last = next;
            }
            return (GroupOf(before), FramePosition(before), before.Loops, last.Weight_28);
        }
    }

    // Amedo 2026-09-27
    public int LayerCount
    {
        get
        {
            int count = 0;
            for (var status = RootChain?.Main_4; status is not null; status = status.Next_2C) count++;
            return count;
        }
    }

    // Amedo 2026-12-10
    private static AnimationStatus? LastOf(AnimationStatus? status)
    {
        while (status?.Next_2C is not null) status = status.Next_2C;
        return status;
    }

    // Amedo 2026-12-10
    private bool AnyChain
    {
        get
        {
            if (_tree is null) return false;
            foreach (var node in _tree.Nodes)
                if (node?.Chain_5C is not null) return true;
            return false;
        }
    }

    // Amedo 2026-12-10
    private void TreeFor(Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyOGI ogi)
    {
        bool same = _tree is { Ogi: { } kept } && (ReferenceEquals(kept, ogi) || kept.GetID() == ogi.GetID()) && _tree.Joints.Length == ogi.Joints.Count;
        if (!same)
        {
            _tree = MeshDecoder.NewSkeleton(ogi);
            _animator.Root_8 = _tree.Root;
            _animator.ReactJoints_14 = [];
        }

        int slots = Math.Max(0, ReactSlots);
        if (_animator.ReactJoints_14.Length == slots) return;
        var table = new JointAnimation?[slots];
        int count = Math.Min((int)ogi.HeaderReactJointAmount, slots);
        for (int id = 0; id < count; id++)
        {
            int index = MeshDecoder.JointIndexByID_2989E8(ogi, id);
            table[id] = index == 0xFF ? null : _tree!.Nodes[index];
        }
        _animator.ReactJoints_14 = table;
    }

    public float Frame
    {
        get => LastOf(RootChain?.Main_4) is { } status ? FramePosition(status) : 0f;
        set
        {
            if (LastOf(RootChain?.Main_4) is { } body) Seek(body, true, value);
            if (LastOf(RootChain?.BlendShapes_8) is { } face) Seek(face, false, value);
        }
    }

    public bool Playing
    {
        get => !_paused && LastOf(RootChain?.Main_4) is { } status && (status.Bits_0 & AnimationPlayback.Ended) == 0;
        set => _paused = !value;
    }

    public bool Loop
    {
        get => LastOf(RootChain?.Main_4) is { } status ? status.Loops : _defaultLoop;
        set
        {
            _defaultLoop = value;
            SetLoop(LastOf(RootChain?.Main_4), value);
            SetLoop(LastOf(RootChain?.BlendShapes_8), value);
        }
    }

    // Amedo 2026-12-10
    private static void SetLoop(AnimationStatus? status, bool loop)
    {
        if (status is null) return;
        status.Bits_0 = loop ? status.Bits_0 | AnimationPlayback.StatusLoops : status.Bits_0 & ~AnimationPlayback.StatusLoops;
    }

    // Amedo 2026-09-26
    public void Play(SlotGroup group, float blendSeconds = 0f, float speed = 1f) =>
        Request(group, (_defaultLoop ? LoopFlag : 0u) | (0f < blendSeconds ? BlendFlag : 0u), blendSeconds, speed);

    // 2026-12-10
    public void Request(SlotGroup group, uint flags, float blendSeconds, float speed, float startPhase = 0f, uint joint = OgiAnimator.RootJoint)
    {
        TreeFor(group.Ogi); // Amedo 2026-12-10
        var settings = AnimationPlayback.ConstructAnimationSettings_297740(speed, _settings, MeshDecoder.GameAnimationOf(group.Anim));
        if ((flags & LoopFlag) != 0) settings.Bits_0 |= AnimationSettings.Loops;
        if ((flags & BackwardFlag) != 0) settings.Bits_0 |= AnimationSettings.Backward;
        if ((flags & AppendFlag) != 0) settings.Bits_0 |= AnimationSettings.QueuedAlways;
        if ((flags & BlendFlag) != 0)
        {
            int ticks = GameMath.Trunc(GameMath.Ps2Mul(blendSeconds, AnimationPlayback.ClockUnitsPerSecond));
            settings.BlendTime_C = ticks;
            if (ticks != 0) settings.Bits_0 |= AnimationSettings.Queued;
        }

        if ((flags & SyncPhaseFlag) != 0)
        {
            settings.Bits_0 = (settings.Bits_0 & ~AnimationSettings.StartsPartWay) | AnimationSettings.Continues;
        }
        else if ((flags & StartPhaseFlag) != 0)
        {
            settings.Start_4 = startPhase;
            settings.Bits_0 = (settings.Bits_0 | AnimationSettings.StartsPartWay) & ~AnimationSettings.Continues;
        }

        AnimationPlayback.PlayOgiAnimation_298450(_animator, settings, joint);
        settings.Animation_8 = null; // Amedo 2026-12-10

        if (_modelRoot is not null && _modelRoot != group.MeshRoot) _modelRoot.Active = false; // Amedo 2026-09-28
        _modelRoot = null;
        ModelGroup = null; // Amedo 2026-10-01
        var previouslyVisible = CurrentGroup ?? DefaultGroup;
        if (previouslyVisible is not null && previouslyVisible.MeshRoot != group.MeshRoot)
            previouslyVisible.MeshRoot.Active = false;
        group.MeshRoot.Active = true;

        CurrentGroup = group;
        Speed = speed;
        _version++; // Amedo 2026-10-01
    }

    // Amedo 2026-09-28
    public void ShowModel(SlotGroup group, float blendSeconds)
    {
        TreeFor(group.Ogi); // Amedo 2026-12-10
        var visible = VisibleRoot;
        if (visible is not null && visible != group.MeshRoot) visible.Active = false;
        group.MeshRoot.Active = true;
        _modelRoot = group.MeshRoot;
        ModelGroup = group; // Amedo 2026-10-01
        RequestNone(blendSeconds);
    }

    // 2026-12-10
    public void RequestNone(float blendSeconds, uint joint = OgiAnimator.RootJoint)
    {
        _version++; // Amedo 2026-10-01
        if (_tree is null) return; // Amedo 2026-12-10
        int blendTicks = GameMath.Trunc(GameMath.Ps2Mul(blendSeconds, AnimationPlayback.ClockUnitsPerSecond));
        AnimationPlayback.StopOgiAnimation_298518(_animator, blendTicks, joint);
    }

    public void Stop()
    {
        _tree = null; // Amedo 2026-12-10
        _animator.Root_8 = null;
        _animator.ReactJoints_14 = [];
        _animator.Bits_0 = 0;
        _paused = false;
        _faceOut = null;
        _faceSrc = null;
        _faceCount = 0;
        _faceApplied = false;
        BoneMatrices = RenderPipeline.IdentityBoneMatrices;
        JointWorlds  = null; // Amedo 2026-09-26
        ShownJointWorlds = null; // Amedo 2026-10-01
        _stepPoseWorlds = null; // Amedo 2026-12-10
        _version++;
        if (_modelRoot is not null) // Amedo 2026-09-28
        {
            _modelRoot.Active = false;
            if (DefaultGroup is not null) DefaultGroup.MeshRoot.Active = true;
            _modelRoot = null;
            ModelGroup = null; // Amedo 2026-10-01
        }
        if (CurrentGroup is not null)
        {
            foreach (var (child, _, bindLocal) in CurrentGroup.AttachedRigidParts)
                child.Transform.LocalMatrix = bindLocal;
            ResetFace(CurrentGroup);

            if (DefaultGroup is not null && CurrentGroup.MeshRoot != DefaultGroup.MeshRoot)
            {
                CurrentGroup.MeshRoot.Active = false;
                DefaultGroup.MeshRoot.Active = true;
            }
        }
        CurrentGroup = null;
        ShowDefault(); // 2026-12-03
    }

    private static void ResetFace(SlotGroup g)
    {
        if (g.MorphMeshes.Count == 0) return;
        var gl   = Engine.Instance.GL;
        var zero = new float[MeshDecoder.MaxMorphShapes];
        foreach (var mm in g.MorphMeshes) mm.ApplyWeights(gl, zero);
    }

    public override void OnUpdate()
    {
        if (!AnyChain && (!_logicDriven || _version == _shownVersion)) return; // Amedo 2026-11-13
        if (_logicDriven) // Amedo 2026-10-01
        {
            ShowLogicPose();
            return;
        }
        if (!_paused)
        {
            _clock += EngineTime.Delta;
            _now = (int)(_clock * TickRate);
        }
        Progress();
        if (PoseGroup is not { } g) return; // Amedo 2026-11-28
        ComposeBody(g);
        UpdateFace(g);
    }

    // Amedo 2026-11-28
    private SlotGroup? PoseGroup => ModelGroup ?? CurrentGroup;

    // 2026-12-10
    private void Progress()
    {
        if (_animator.Root_8 is null) return;
        AnimationPlayback.ProgressAnimator_298798(_animator, _now, 0);
    }

    // Amedo 2026-10-01
    public void AdvanceTo_294980(int ticks)
    {
        if (_rebase)
        {
            Rebase(ticks - _now);
            _rebase = false;
        }
        _prevNow = _now;
        if (!_paused) _now = ticks;
        _animator.Bits_0 &= ~OgiAnimator.Animated; // 2026-12-10
        Progress();
        _version++;
    }

    // 2026-12-10
    public void SkipLogicStep(bool drawn)
    {
        _animator.Bits_0 = drawn ? _animator.Bits_0 | OgiAnimator.Animated : _animator.Bits_0 & ~OgiAnimator.Animated;
    }

    // Amedo
    private System.Numerics.Matrix4x4[] _exitPoints = [];
    private ulong _exitPointsKept;

    // Amedo
    public void MarkExitPoints_295690() => _exitPointsKept = 0;

    // Amedo
    public bool KeptExitPoint(int exit, out System.Numerics.Matrix4x4 m)
    {
        if ((uint)exit < 64 && (_exitPointsKept & (1UL << exit)) != 0)
        {
            m = _exitPoints[exit];
            return true;
        }
        m = default;
        return false;
    }

    // 2026-12-10
    public void MoveExitPointsThroughLink_295778(System.Numerics.Matrix4x4 link)
    {
        for (int exit = 0; exit < _exitPoints.Length && exit < 64; exit++)
            if ((_exitPointsKept & (1UL << exit)) != 0) _exitPoints[exit] = CrashEngine.Core.GameMath.Mul_18E5A0(_exitPoints[exit], link);
    }

    // Amedo
    public void KeepExitPoint(int exit, System.Numerics.Matrix4x4 m)
    {
        if ((uint)exit >= 64) return;
        if (_exitPoints.Length <= exit) Array.Resize(ref _exitPoints, exit + 1);
        _exitPoints[exit] = m;
        _exitPointsKept |= 1UL << exit;
    }

    // Amedo 2026-10-01
    public void Compose_294B18()
    {
        _animator.Bits_0 |= OgiAnimator.Animated; // 2026-12-10
        if (PoseGroup is not { } g) return; // Amedo 2026-11-28
        TreeFor(g.Ogi); // Amedo 2026-12-10
        if (!AnyChain && Controllers is null) // Amedo
        {
            JointWorlds = null;
            return;
        }
        KeepPreviousLogicPose(); // Amedo 2026-12-10
        InLogicCompose = true; // Amedo 2026-10-02
        try { _logicBones = MeshDecoder.SampleChainPose(g.Ogi, _tree!, out var worlds, Controllers, _pose, ReactSlots); JointWorlds = worlds; }
        finally { InLogicCompose = false; }
        if (ReferenceEquals(BoneMatrices, _previousBones)) BoneMatrices = _logicBones; // Amedo 2026-12-10
        _composedVersion = _version;
        _composedTicks = _now; // Amedo 2026-12-10
    }

    private System.Numerics.Matrix4x4[]? _logicBones; // Amedo 2026-10-01
    private int _composedVersion = -1;

    // Amedo 2026-12-10
    private System.Numerics.Matrix4x4[] _previousBones = IdentityBones(); // Amedo 2026-12-10
    private object? _previousBonesSkeleton, _previousBonesOgi; // Amedo 2026-12-10
    private readonly Dictionary<int, System.Numerics.Matrix4x4> _previousWorlds = new();
    private int _previousUsed = RenderPipeline.MaxBones; // Amedo 2026-12-10
    private int _previousFills = -1; // Amedo 2026-12-10

    // Amedo 2026-12-10
    private static System.Numerics.Matrix4x4[] IdentityBones()
    {
        var bones = new System.Numerics.Matrix4x4[RenderPipeline.MaxBones];
        Array.Fill(bones, System.Numerics.Matrix4x4.Identity);
        return bones;
    }
    private int _composedTicks = int.MinValue, _previousTicks = int.MinValue;
    private Dictionary<int, System.Numerics.Matrix4x4>? _stepPoseWorlds;

    // Amedo 2026-12-10
    private void KeepPreviousLogicPose()
    {
        _previousTicks = int.MinValue;
        if (_composedTicks == int.MinValue || _logicBones is null || JointWorlds is null) return;
        if (ReferenceEquals(_logicBones, _pose.Bones) && _pose.Written is not null) // Amedo 2026-12-10
        {
            var current = _pose.Bones;
            bool sameOwner = ReferenceEquals(_previousBonesSkeleton, _pose.Written) && ReferenceEquals(_previousBonesOgi, _pose.WrittenOgi);
            _previousBonesSkeleton = _pose.Written;
            _previousBonesOgi = _pose.WrittenOgi;
            _pose.Bones = _previousBones;
            _previousBones = current;
            _previousUsed = _pose.Used;
            if (!sameOwner) _pose.Written = null; // Amedo 2026-12-10
        }
        else
        {
            int used = ReferenceEquals(_logicBones, _pose.Bones) ? _pose.Used : _logicBones.Length; // Amedo 2026-12-10
            Array.Copy(_logicBones, _previousBones, Math.Min(Math.Max(used, _previousUsed), Math.Min(_logicBones.Length, _previousBones.Length))); // Amedo 2026-12-10
            _previousUsed = used; // Amedo 2026-12-10
            _previousBonesSkeleton = _previousBonesOgi = null; // Amedo 2026-12-10
        }
        int fills = ReferenceEquals(JointWorlds, _pose.Worlds) && _pose.Written is not null ? _pose.Fills : -1; // Amedo 2026-12-10
        if (fills < 0 || fills != _previousFills || _previousWorlds.Count != JointWorlds.Count) _previousWorlds.Clear(); // Amedo 2026-12-10
        _previousFills = fills; // Amedo 2026-12-10
        foreach (var (joint, world) in JointWorlds) _previousWorlds[joint] = world;
        _previousTicks = _composedTicks;
    }

    // Amedo 2026-12-10
    private bool BlendLogicPoses(int shown, out System.Numerics.Matrix4x4[] bones, out Dictionary<int, System.Numerics.Matrix4x4> worlds)
    {
        bones = [];
        worlds = null!;
        if (_composedVersion != _version || _logicBones is not { } current || JointWorlds is not { } currentWorlds) return false;
        if (shown == _composedTicks)
        {
            bones = current;
            worlds = currentWorlds;
            return true;
        }

        if (_previousTicks == int.MinValue || _previousTicks != _prevNow || _composedTicks == _previousTicks || shown < _previousTicks || shown > _composedTicks) return false;
        float share = (float)(shown - _previousTicks) / (_composedTicks - _previousTicks);
        _shownPose.Written = null; // Amedo 2026-12-10
        bones = _shownPose.Bones;
        for (int i = 0; i < bones.Length && i < current.Length; i++) bones[i] = System.Numerics.Matrix4x4.Lerp(_previousBones[i], current[i], share);
        worlds = _shownPose.Worlds;
        worlds.Clear();
        foreach (var (joint, world) in currentWorlds)
            worlds[joint] = _previousWorlds.TryGetValue(joint, out var before) ? System.Numerics.Matrix4x4.Lerp(before, world, share) : world;
        return true;
    }

    // Amedo 2026-10-01
    private void Rebase(int delta)
    {
        if (delta == 0) return;
        _now += delta;
        if (_tree is null) return; // Amedo 2026-12-10
        foreach (var node in _tree.Nodes)
        {
            if (node?.Chain_5C is not { } chain) continue;
            for (var status = chain.Main_4; status is not null; status = status.Next_2C) { status.Began_10 += delta; status.BlendStart_20 += delta; }
            for (var status = chain.BlendShapes_8; status is not null; status = status.Next_2C) { status.Began_10 += delta; status.BlendStart_20 += delta; }
        }
    }

    // Amedo 2026-10-01
    private void ShowLogicPose()
    {
        if (PoseGroup is not { } g) return; // Amedo 2026-11-28
        if (_rebase && LogicStepTicks > 0) // Amedo 2026-10-02
        {
            Rebase(LogicNowTicks - _now);
            _prevNow = _now;
            _rebase = false;
        }
        int shown = _paused || _rebase || LogicStepTicks <= 0 || _now != LogicNowTicks ? _now // Amedo 2026-10-02
            : _now - GameMath.Trunc((1f - Math.Clamp(LogicAlpha, 0f, 1f)) * (_now - _prevNow));
        if (Controllers is null && shown == _shownTicks && _version == _shownVersion) return;
        _shownTicks = shown;
        _shownVersion = _version;
        if (!AnyChain && Controllers is null) // Amedo
        {
            BoneMatrices = RenderPipeline.IdentityBoneMatrices;
            ShownJointWorlds = null;
            foreach (var (child, _, bindLocal) in g.AttachedRigidParts)
                child.Transform.LocalMatrix = bindLocal;
        }
        else
        {
            Dictionary<int, System.Numerics.Matrix4x4> worlds;
            if (BlendLogicPoses(shown, out var bones, out var logicWorlds)) // Amedo 2026-12-10
            {
                BoneMatrices = bones;
                worlds = logicWorlds;
            }
            else if (LogicDriven && _composedVersion != _version && _logicBones is { } lastBones && JointWorlds is { } lastWorlds) // Amedo 2026-12-10
            {
                BoneMatrices = lastBones;
                worlds = lastWorlds;
            }
            else if (LogicDriven && _composedVersion != _version && _stepPoseWorlds is { } kept) // Amedo 2026-12-10
            {
                BoneMatrices = _shownPose.Bones;
                worlds = kept;
            }
            else
            {
                TreeFor(g.Ogi); // Amedo 2026-12-10
                BoneMatrices = MeshDecoder.SampleChainPose(g.Ogi, _tree!, out worlds, Controllers, _shownPose, ReactSlots);
                if (LogicDriven) _stepPoseWorlds = worlds; // Amedo 2026-12-10
            }
            ShownJointWorlds = worlds;
            foreach (var (child, jointIndex, _) in g.AttachedRigidParts)
                if (worlds.TryGetValue(jointIndex, out var jw))
                    child.Transform.LocalMatrix = jw;
        }
        UpdateFace(g);
    }

    // Amedo 2026-09-27
    private void ComposeBody(SlotGroup g)
    {
        _animator.Bits_0 |= OgiAnimator.Animated; // 2026-12-10
        TreeFor(g.Ogi); // Amedo 2026-12-10
        if (!AnyChain)
        {
            BoneMatrices = RenderPipeline.IdentityBoneMatrices;
            JointWorlds  = null;
            ShownJointWorlds = null; // Amedo 2026-10-01
            foreach (var (child, _, bindLocal) in g.AttachedRigidParts)
                child.Transform.LocalMatrix = bindLocal;
            return;
        }
        BoneMatrices = MeshDecoder.SampleChainPose(g.Ogi, _tree!, out var jointWorlds, Controllers, _pose, ReactSlots); // 2026-12-10
        JointWorlds  = jointWorlds;
        ShownJointWorlds = jointWorlds;
        foreach (var (child, jointIndex, _) in g.AttachedRigidParts)
            if (jointWorlds.TryGetValue(jointIndex, out var jw))
                child.Transform.LocalMatrix = jw;
    }

    // Amedo 2026-09-27
    private void UpdateFace(SlotGroup g)
    {
        _faceCount = 0;
        float[]? current = null;
        for (var status = RootChain?.BlendShapes_8; status is not null; status = status.Next_2C) // 2026-12-10
        {
            float w = status.Weight_28;
            if (status.BlendShapes_8 is { Information_0: { } information } && MeshDecoder.FaceSourceOf(information) is { HasFacialAnimationData: true } source)
            {
                uint f0 = 0, f1 = 0;
                AnimationTrackReader.FramesOf_293498(status, false, ref f0, ref f1); // 2026-12-10
                var anim  = source.FacialAnimation;
                int count = anim.JointSettings.Count > 0 ? Math.Min((int)anim.JointSettings[0].FacialShapesAmount, MeshDecoder.MaxMorphShapes) : 0;
                var value = MeshDecoder.SampleFacialWeights(anim, (int)f0, (int)f1, status.FrameShare_1C);
                _faceSrc = _faceOut;
                if (_faceCount < count)
                {
                    current = new float[MeshDecoder.MaxMorphShapes];
                    _faceCount = count;
                }
                _faceOut = current;
                for (int i = 0; i < count; i++)
                    _faceOut![i] = _faceSrc is null ? value[i] * w : value[i] * w + _faceSrc[i] * (1f - w);
            }
            else
                for (int i = 0; i < _faceCount; i++)
                    _faceOut![i] = _faceSrc is null ? 0f : _faceSrc[i] * (1f - w);
        }
        if (g.MorphMeshes.Count == 0) return;
        if (_faceCount == 0)
        {
            if (!_faceApplied) return;
            _faceApplied = false;
            ResetFace(g);
            return;
        }
        var gl = Engine.Instance.GL;
        var weights = new float[MeshDecoder.MaxMorphShapes];
        Array.Copy(_faceOut!, weights, _faceCount);
        foreach (var mm in g.MorphMeshes) mm.ApplyWeights(gl, weights);
        _faceApplied = true;
    }

    // Amedo 2026-12-10
    private void Seek(AnimationStatus status, bool main, float frame)
    {
        int n = (int)status.FrameCount, span = status.Loops ? n : n - 1;
        if (span <= 0 || status.Length_14 <= 0) return;
        int e = (int)(Math.Clamp(frame / span, 0f, 1f) * status.Length_14);
        status.Began_10 = _now - e;
        status.Time_18 = e;
        status.Bits_0 = (status.Bits_0 | AnimationPlayback.Started) & ~(AnimationPlayback.Ended | AnimationPlayback.StatusStartsPartWay);
        if (!status.Loops && status.Length_14 <= e) status.Bits_0 |= AnimationPlayback.Ended;
        AnimationTrackReader.SetAnimationData_293498(status, main);
        _version++; // Amedo 2026-10-01
    }

    // Amedo 2026-12-10
    private static float FramePosition(AnimationStatus status)
    {
        uint frame = 0, next = 0;
        if (!AnimationTrackReader.FramesOf_293498(status, status.Main_4 is not null || status.BlendShapes_8 is null, ref frame, ref next)) return 0f;
        return frame + status.FrameShare_1C;
    }

    // 2026-12-10
    public static float NaturalDuration(SlotGroup g) =>
        GameMath.Ps2Div(GameMath.CvtSW(g.Anim.TotalFrames), GameMath.CvtSW(g.Anim.DefaultFPS & 0x1F));

    // 2026-12-10
    public float RemainingSeconds => _animator.Root_8 is null ? 0f : AnimationPlayback.GetAnimationProgress_2985F8(_animator, OgiAnimator.RootJoint);
}
