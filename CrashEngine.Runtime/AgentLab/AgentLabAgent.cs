using System.Numerics;
using System.Runtime.CompilerServices;
using CrashEngine.Core;
using CrashEngine.Importer;
using Twinsanity.TwinsanityInterchange.Common.AgentLab;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.AgentLab;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-26
public sealed partial class AgentLabAgent : Component
{
    public sealed class Level
    {
        public PS2BehaviourGraph? Graph;
        public int Current = -1;
        public int Entered = -1;
        public int Else = -1; // Amedo 2026-11-18
        private Compiled.BehaviourScript? _script; // Amedo 2026-11-18
        private int _scriptVersion = -1;
        private PS2BehaviourGraph? _scriptGraph; // Amedo 2026-12-18

        // Amedo 2026-11-18
        public Compiled.BehaviourScript? Script
        {
            get
            {
                if (_scriptVersion == Compiled.CompiledBehaviours.Version && ReferenceEquals(_scriptGraph, Graph)) return _script; // Amedo 2026-12-18
                _script = Compiled.CompiledBehaviours.For(Graph);
                _scriptVersion = Compiled.CompiledBehaviours.Version;
                _scriptGraph = Graph; // Amedo 2026-12-18
                return _script;
            }
        }
        public double EnterTime;
        public bool Stopped;
        public bool Reenter;
        public int Depth;
        public ushort Value_1A = 0xFFFF; // Amedo

        // 2026-12-18
        public Level Construct_21FF00()
        {
            Stopped = false;
            Reenter = false;
            Value_1A = 0xFFFF;
            Graph = null;
            Else = -1;
            Current = -1;
            Entered = -1;
            EnterTime = 0;
            Depth = 0;
            return this;
        }

        // 2026-12-18
        public void Start_21FF80(PS2BehaviourGraph? graph, double time)
        {
            Graph = graph;
            Current = graph?.StartState ?? -1;
            Entered = -1;
            Stopped = false;
            Reenter = false;
            EnterTime = time;
            Else = -1;
            Depth = 0;
        }
    }

    public AgentLabWorld World { get; }
    public InstanceData Instance { get; }
    public PS2AnyObject? GameObject { get; }
    public AnimatedObject? Anim { get; private set; } // Amedo 2026-09-28

    public List<Level> Levels { get; private set; } = new(); // Amedo 2026-09-30
    public int ActiveDepth { get; private set; }
    public PS2BehaviourGraph? Behaviour { get; private set; }
    public TwinBehaviourControlPacket? ControlPacket { get; private set; }
    private StarterReceivers? _receivers; // 2026-12-18
    public int Priority { get => _receivers?.Priority ?? -1; private set => (_receivers ??= new()).Priority = value; } // 2026-12-18
    public bool Restartable { get => _receivers?.Restartable ?? false; private set => (_receivers ??= new()).Restartable = value; } // 2026-12-18
    private object? _startedBy { get => _receivers?.Starter; set => (_receivers ??= new()).Starter = value; } // 2026-12-18
    private int _startedPriority { get => _receivers?.StartedPriority ?? 0; set => (_receivers ??= new()).StartedPriority = value; } // 2026-12-18
    public int RunningPriority => Priority >= 0 ? Priority : _startedPriority;
    private uint _agentFlags; // Amedo 2026-10-01
    public uint AgentFlags
    {
        get => _agentFlags;
        internal set // Amedo 2026-12-09
        {
            uint before = _agentFlags; // Amedo 2026-12-10
            _agentFlags = value;
            if (ControllerType >= 0 && Instance is { } inst) inst.RuntimeFlags = value; // Amedo 2026-10-01
            if (((before ^ value) & 0x400) != 0 && ControllerType >= 0 && Entity is not null) ApplyRendered(); // Amedo 2026-12-10
        }
    }

    // 2026-12-07
    internal void AddCreationFlags_25D828(uint creationFlags) => AgentFlags |= creationFlags;
    public ushort Message { get; private set; } = NoMessage; // Amedo 2026-09-28
    public double MessageTime { get; private set; } = double.NegativeInfinity;
    public const ushort NoMessage = 0xFFFF;
    private (ushort Message, AgentLabAgent? Sender)? _inbox;
    public Dictionary<int, int> Counters { get; } = new();
    public List<AgentLabAgent?> Participants { get => _receivers?.Instances ?? NoParticipants; private set => (_receivers ??= new()).Instances = value; } // 2026-12-18
    private static readonly List<AgentLabAgent?> NoParticipants = new(); // Amedo 2026-12-18

    private (PS2BehaviourGraph Graph, TwinBehaviourStarter? Starter, AgentLabAgent? Originator, AgentLabAgent? Requester)? _pendingBehaviour; // Amedo 2026-09-27
    private bool _hasRunner_A0; // 2026-12-19: the node's runner 0 (+0xA0): made on its first queued start, gone at StopRunners (ours' channel 1 = _otherChannel)

    // 2026-12-19: ObjectNodeBase::StartBehaviour (the runner of the channel made when it has none: 0x23E42C)
    private void QueueStart_23E3F8(PS2BehaviourGraph graph, TwinBehaviourStarter? starter, AgentLabAgent? originator, AgentLabAgent? requester)
    {
        if (_channel == 0) _hasRunner_A0 = true;
        _pendingBehaviour = (graph, starter, originator, requester);
    }
    private bool _pendingDefault;
    private bool _destroyed;
    private Vector3 _initPosition;

    public AgentLabAgent(AgentLabWorld world, InstanceData instance, PS2AnyObject? gameObject, AnimatedObject? anim)
    {
        LiveProbe.Track("agent", this);
        World      = world;
        Instance   = instance;
        GameObject = gameObject;
        Anim       = anim;
        Chunk      = world.RootChunk; // Amedo 2026-09-28
        anim?.MarkExitPoints_295690(); // Amedo
        if (StartsWithoutModel_260DB8) anim?.HideDefault(); // 2026-12-03
    }

    private WorldChunk _chunk = null!; // Amedo
    public WorldChunk Chunk // Amedo 2026-09-28
    {
        get => _chunk;
        set => _chunk = value; // Amedo 2026-12-14
    }

    // Amedo 2026-09-28
    internal Vector3 RootPoint(Vector3 p) => ReferenceEquals(Chunk, World.RootChunk) ? p : Vector3.Transform(p, Chunk.ToRoot);
    internal Matrix4x4 RootMatrix(Matrix4x4 m) => ReferenceEquals(Chunk, World.RootChunk) ? m : m * Chunk.ToRoot;

    public string StateLabel =>
        Behaviour is null ? "(no behaviour)"
        : $"{(string.IsNullOrEmpty(Behaviour.Name) ? "?" : Behaviour.Name)} " +
          string.Join(" > ", Levels.Take(ActiveDepth + 1).Select(l => l.Current.ToString()));

    private Vector3 WorldPosition => Entity.Transform.World.Translation;

    public bool Destroyed => _destroyed;

    public void Begin()
    {
        _initPosition = WorldPosition;
        _initMatrix   = LocalMatrix;
        SetOwner_23CFC0(); // 2026-12-04
        LoadKeys();
        LoadPaths();
        LoadLinks();
        LoadBox();
        InitController(); // Amedo 2026-09-27
        if (ControllerType == 13) AgentFlags |= 0x8000; // 2026-12-04
        bool custom = CreateCustomAgent(); // Amedo 2026-09-27
        var p3 = Instance.Source.ParamList3;
        SetActivityRadius(p3.Count > 1 ? p3[1] & 0xFF : 0);
        _animExtra = _extra; // Amedo 2026-10-01
        RunObjectPack_2511E0(); // 2026-12-02
        Place.RotateAndTranslate_18AFA8(); // 2026-12-07
        Place.RotateAndTranslate_18AFA8(); // 2026-12-07
        _wakeOnce = true;
        if (!custom) RestartSpawnBehaviour();
        MarkMoved_197048(); // Amedo
    }

    public void Step()
    {
        if (_destroyed || !Entity.Active) return;
        bool character = OwnCharacter is not null; // Amedo 2026-09-29
        if (character) BeginCharacterStep_22F758();
        UpdateLookAt(); // Amedo 2026-09-28
        UpdateSensors_2378C0(); // Amedo 2026-10-05
        StepBehaviour(); // Amedo 2026-09-27
        if (Pickup is not null || Projectile is not null || !HasScript_22FA24) TrajectoryFrame_23A6D8(); // Amedo
        if (character) EndCharacterStep_22F758(); // Amedo 2026-09-29
        if (!_destroyed && Entity.Active && Projectile is null && Pickup is null) UpdateTrails(); // Amedo 2026-11-16
    }

    private bool HasScript_22FA24 => Behaviour is not null || _otherChannel is { Behaviour: not null }; // Amedo

    private void StepBehaviour()
    {
        if (_inbox is { } received) { _inbox = null; Message = received.Message; _messageSource = received.Sender; MessageTime = World.Now; } // Amedo 2026-09-28
        if (Pickup is { } pickup) { pickup.Update(World.NowTicks); return; } // Amedo 2026-09-27
        if (Projectile is { } projectile) { projectile.Update_10A9C8(World.NowTicks, (int)Math.Round(World.Dt * 9000.0)); return; } // Amedo 2026-10-06
        StepChannel1(); // Amedo 2026-09-30
        RunContext();
    }

    // Amedo 2026-09-30
    private void RunContext()
    {
        if (_pendingBehaviour is { } next) { _pendingBehaviour = null; _pendingDefault = false; StartBehaviour(next.Graph, next.Starter, next.Originator, next.Requester); }
        if (Behaviour is null || Levels.Count == 0) return;

        if (NonBlockingPass())
        {
            if (ControlPacket is not null) StartPacket();
            TrajectoryFrame_23A6D8(); // Amedo
        }
        else if (_packetRunning && ControlPacket is not null)
        {
            UpdateMotion();
            TrajectoryFrame_23A6D8(); // Amedo
            if (PacketFinished() is { } done) RunStateStack(0, done);
        }
        else
        {
            _packetApplied = false;
            RunStateStack(0, null);
            if (_packetApplied && ControlPacket is not null) StartPacket();
            if (!Levels[0].Stopped) TrajectoryFrame_23A6D8(); // Amedo
        }

        // Amedo 2026-11-21
        if (_pendingBehaviour is not null) { if (Levels[0].Stopped) Finish(); }
        else if (_pendingDefault)
        {
            _pendingDefault = false;
            if (Levels[0].Stopped) Finish(); // 2026-12-18
            RestartSpawnBehaviour();
        }
        else if (Levels[0].Stopped) Finish();
    }

    public void StartBehaviour(PS2BehaviourGraph graph, TwinBehaviourStarter? starter = null, AgentLabAgent? originator = null,
                               AgentLabAgent? requester = null)
    {
        Trace($"start behaviour '{graph.Name}' ({graph.ScriptStates.Count} states, start {graph.StartState}){(_channel != 0 ? $" on channel {_channel}" : "")}"); // Amedo 2026-09-30
        if (IsCharacterObject && !ReferenceEquals(this, World.Player) && graph.Name?.Contains("DEATH", StringComparison.Ordinal) == true)
            World.Log?.Invoke($"[AgentLab {World.Now:0.00}s] {Entity.Name} (not the player) starts '{graph.Name}' (by {(requester ?? originator)?.Entity.Name ?? "-"})");
        if (_receivers is { } taken) // 2026-12-18
        {
            taken.ReleaseAll_2542F8(this);
            _receivers = taken;
            taken.Reset_2543E8(starter, graph);
        }
        else _receivers = new StarterReceivers().Construct_254280(starter, graph); // 2026-12-18
        _lockDepth = 0xFF; // 2026-12-18
        Requester = requester; // 2026-12-18
        _receivers.Resolve_24C0C8(this, graph, starter); // 2026-12-18
        _timer5C         = 0; // 2026-12-02
    }

    // 2026-12-18
    private void Start_20C350(StarterReceivers started, PS2BehaviourGraph graph)
    {
        if (_channel == 0) _hasRunner_A0 = true; // Amedo 2026-12-19: a runner started is there (a participant's is read straight, 0x24C1E4)
        _receivers = started;
        Behaviour = graph;
        for (int i = 1; i < Levels.Count; i++) Levels[i].Start_21FF80(null, World.Now);
        _lastPacket = null;
        _packetRunning = false;
        _packetApplied = false;
        _lockDepth = 0xFF;
        ControlPacket = null;
        _packetEnd_54 = 0;
        _syncUnit_50 = 0;
        _packetStart = 0;
        _pendingBehaviour = null;
        Requester = started.Originator;
        if (Levels.Count == 0) Levels.Add(new Level().Construct_21FF00());
        Levels[0].Start_21FF80(graph, World.Now);
        ActiveDepth = 0;
    }

    public void Deliver(ushort message, AgentLabAgent? sender = null) => World.PostMessage_197A30(this, message, sender); // Amedo 2026-09-30

    internal void MessageArrived_22E770() => _wakeOnce = true; // Amedo 2026-11-17

    internal void Receive_22E770(ushort message, AgentLabAgent? sender) // Amedo 2026-09-30
    {
        _inbox    = (message, sender); // Amedo 2026-09-28
        MessageArrived_22E770(); // Amedo 2026-11-17
        Trace($"message {message} from {sender?.Entity.Name ?? "-"}"); // Amedo
        if (GameObject is null) return;
        if (GameObject.TriggerBehaviours.Count != 0) OnTriggerMessage_233F28(message, sender); // 2026-12-18: the node's virtual +0x9C when its object lists triggers (0x22E848)
    }

    // 2026-12-18
    private void OnTriggerMessage_233F28(ushort message, AgentLabAgent? sender)
    {
        foreach (var tb in GameObject!.TriggerBehaviours)
            if (tb.MessageID == message && World.ResolveBehaviour(tb.TriggerBehaviour) is { Graph: { } g } r)
            {
                var entered = EnterChannel(tb.BehaviourCallerIndex & 1); // Amedo 2026-09-30
                if (CanRequest(g, r.Starter)) QueueStart_23E3F8(g, r.Starter, sender, sender); // 2026-12-19
                LeaveChannel(entered);
                break;
            }
    }

    // Amedo 2026-09-28
    private bool CanRequest(PS2BehaviourGraph g, TwinBehaviourStarter? starter)
    {
        object requested = (object?)starter ?? g;
        int priority = starter?.Priority ?? g.Priority;
        if (_pendingBehaviour is { } pending && priority < (pending.Starter?.Priority ?? pending.Graph.Priority)) return false;
        if (_receivers is null) return true; // 2026-12-18
        int running = RunningPriority;
        if (priority < running) return false;
        return !(priority == running && ReferenceEquals(requested, _startedBy) && !Restartable);
    }

    // Amedo 2026-09-27
    public bool TriggerEventSlot(int slot) => TriggerEventSlot(slot, null);

    // Amedo 2026-09-27
    public bool TriggerEventSlot(int slot, AgentLabAgent? originator, bool force = false, int channel = 0)
    {
        if (EventsHeld_18) return false; // Amedo
        if (Pickup is not null) return RequestPickup(slot, originator); // Amedo 2026-09-27
        if (Projectile is not null) return RequestProjectile(slot, originator); // Amedo 2026-10-06
        if (Slot(slot) is not { Graph: not null }) return false;
        World.PostSlotRequest_260E68(this, slot, originator, force, channel); // Amedo
        return true;
    }

    // Amedo
    internal void RequestSlot_20E5A8(int slot, AgentLabAgent? originator, bool force, int channel = 0)
    {
        if (Slot(slot) is not { Graph: { } g } r) return;
        var entered = EnterChannel(channel);
        if (!force && !CanRequest(g, r.Starter))
            Trace($"event slot 0x{slot:X} -> '{g.Name}' refused (priority {r.Starter?.Priority ?? g.Priority}, running {RunningPriority}, pending {_pendingBehaviour?.Graph.Name ?? "-"})"); // Amedo 2026-10-01
        else
        {
            Trace($"event slot 0x{slot:X} -> '{g.Name}'{(channel != 0 ? $" on channel {channel}" : "")}");
            QueueStart_23E3F8(g, r.Starter, originator, originator); // 2026-12-19
        }
        LeaveChannel(entered);
    }

    private (PS2BehaviourGraph? Graph, TwinBehaviourStarter? Starter) Slot(int slot) =>
        GameObject is not null && slot < GameObject.BehaviourSlots.Count && GameObject.BehaviourSlots[slot] != 0xFFFF
            ? World.ResolveBehaviour(GameObject.BehaviourSlots[slot])
            : (null, null);

    internal void RestartDefaultBehaviour() => RestartSpawnBehaviour(); // Amedo 2026-09-28

    // Amedo 2026-11-17
    private void RestartSpawnBehaviour()
    {
        var spawnId = Instance.Source.OnSpawnHeaderScriptID;
        if (spawnId != 0xFFFF) World.PostBehaviourRequest_260C30(this, (ushort)spawnId);
        else World.PostSlotRequest_260E68(this, 0, null, true);
    }

    // Amedo 2026-11-17
    internal void RequestById_20E5A8(ushort id, AgentLabAgent? originator)
    {
        if (World.ResolveBehaviour(id) is not { Graph: { } g } r) return;
        Trace($"behaviour 0x{id:X} -> '{g.Name}'");
        QueueStart_23E3F8(g, r.Starter, originator, originator); // 2026-12-19
    }

    // 2026-12-18
    private AgentLabAgent? InstanceOfConvention_20FA48(TwinBehaviourAssigner a) => (int)a.AssignType switch
    {
        0 => this,
        2 => a.GlobalObjectId != 0xFFFF ? LinkAt(a.GlobalObjectId) : null, // Amedo
        3 => a.GlobalObjectId != 0xFFFF ? World.GlobalAgent_3B5750(a.GlobalObjectId & 0xFF) : null, // Amedo
        4 => World.Player,
        8 => Requester,
        _ => null,
    };

    private void Finish()
    {
        Trace("behaviour finished");
        Stop_20C4A8(); // Amedo
        Cleanup_23D820(); // Amedo 2026-09-30
    }

    // Amedo
    private void Stop_20C4A8()
    {
        if (_receivers is { } used) used.Users = (used.Users - 1) & 0xF; // 2026-12-18
        _receivers = null; // 2026-12-18
        EndPacket();
        Behaviour = null;
        if (Levels.Count > 0) Levels[0].Graph = null; // 2026-12-18
        _lockDepth = 0xFF; // 2026-12-18
        _packetStart = 0; // 2026-12-18
        _packetEnd_54 = 0; // 2026-12-18
        _timer5C = 0; // 2026-12-02
        ActiveDepth = 0; // 2026-12-18
    }

    private bool Tracing => World.TraceFilter is not null && World.TraceMatches(Entity.Name); // Amedo 2026-10-05

    private void Trace(string text)
    {
        if (Tracing) World.Log?.Invoke($"[AgentLab {World.Now:0.00}s] {Entity.Name}: {text}");
    }

    // Amedo 2026-12-15
    private void Trace([InterpolatedStringHandlerArgument("")] ref TraceBuilder text)
    {
        if (text.Enabled) World.Log?.Invoke($"[AgentLab {World.Now:0.00}s] {Entity.Name}: {text.ToStringAndClear()}");
    }

    // Amedo 2026-12-15
    [InterpolatedStringHandler]
    private ref struct TraceBuilder
    {
        private DefaultInterpolatedStringHandler _text;
        public readonly bool Enabled;

        public TraceBuilder(int literalLength, int formattedCount, AgentLabAgent agent, out bool enabled)
        {
            Enabled = enabled = agent.Tracing;
            _text = enabled ? new DefaultInterpolatedStringHandler(literalLength, formattedCount) : default;
        }

        public void AppendLiteral(string value) => _text.AppendLiteral(value);
        public void AppendFormatted<T>(T value) => _text.AppendFormatted(value);
        public void AppendFormatted<T>(T value, string? format) => _text.AppendFormatted(value, format);
        public void AppendFormatted<T>(T value, int alignment) => _text.AppendFormatted(value, alignment);
        public void AppendFormatted<T>(T value, int alignment, string? format) => _text.AppendFormatted(value, alignment, format);
        public string ToStringAndClear() => _text.ToStringAndClear();
    }
}
