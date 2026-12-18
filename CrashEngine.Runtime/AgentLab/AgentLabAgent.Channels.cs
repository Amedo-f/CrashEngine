using Twinsanity.TwinsanityInterchange.Common.AgentLab;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.AgentLab;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-30
public sealed partial class AgentLabAgent
{
    private sealed class ChannelState
    {
        public List<Level> Levels = new();
        public int ActiveDepth;
        public PS2BehaviourGraph? Behaviour;
        public TwinBehaviourControlPacket? ControlPacket;
        public StarterReceivers? Receivers; // 2026-12-18
        public AgentLabAgent? Requester;
        public (PS2BehaviourGraph Graph, TwinBehaviourStarter? Starter, AgentLabAgent? Originator, AgentLabAgent? Requester)? Pending;
        public bool PendingDefault;
        public int Body = -1; // Amedo 2026-11-18
        public int LockDepth = 0xFF;
        public int Timer5C;
        public bool PacketApplied, PacketRunning;
        public int PacketStart; // 2026-12-15
        public int PacketEnd; // 2026-12-15
        public uint SyncUnit; // 2026-12-15
        public TwinBehaviourControlPacket? LastPacket; // 2026-12-15
        public byte Joint = NoJoint; // 2026-12-15
        public float SqrTolerance;
    }

    // 2026-12-18
    private sealed class StarterReceivers
    {
        public object? Starter;
        public List<AgentLabAgent?> Instances = new();
        public AgentLabAgent? Originator;
        public int Priority = -1;
        public int StartedPriority;
        public bool Restartable;
        public int AssignerCount;
        public int Users;
        public int Running;

        // 2026-12-18
        public StarterReceivers Construct_254280(TwinBehaviourStarter? starter, PS2BehaviourGraph graph)
        {
            Reset_2543E8(starter, graph);
            Originator = null;
            return this;
        }

        // 2026-12-18
        public void Reset_2543E8(TwinBehaviourStarter? starter, PS2BehaviourGraph graph)
        {
            Starter = (object?)starter ?? graph;
            StartedPriority = (starter?.Priority ?? graph.Priority) & 0x7F;
            Priority = -1;
            Restartable = false;
            AssignerCount = (starter?.Assigners.Count ?? 1) & 0xF;
        }

        // 2026-12-18
        public void ReleaseAll_2542F8(AgentLabAgent runner)
        {
            for (int index = 0; index < AssignerCount; index++)
            {
                if ((Running & 1 << index) == 0) continue;
                var node = index < Instances.Count ? Instances[index] : null;
                runner.Stop_20C4A8();
                node?.Cleanup_23D820();
            }
            Running = 0;
            Users = 0;
        }

        // 2026-12-18
        public void Resolve_24C0C8(AgentLabAgent runner, PS2BehaviourGraph graph, TwinBehaviourStarter? starter)
        {
            Users = 0;
            Running = 0;
            SetInstance(0, runner);
            Originator = runner.Requester;
            int slot = runner._channel;
            Running = 1;
            Users = 1;
            runner.Start_20C350(this, graph);
            for (int index = 1; index < AssignerCount; index++)
            {
                var assigner = starter!.Assigners[index];
                var instance = runner.InstanceOfConvention_20FA48(assigner);
                SetInstance(index, instance);
                var assigned = assigner.Behaviour > 0 ? runner.World.Behaviour((uint)(assigner.Behaviour - 1)) : null;
                if (assigned is null || instance is null) continue;
                var entered = instance.EnterChannel(slot);
                instance.Start_20C350(this, assigned);
                instance.LeaveChannel(entered);
                Running |= 1 << index;
                Users++;
            }
        }

        // Amedo 2026-12-18
        private void SetInstance(int index, AgentLabAgent? instance)
        {
            while (Instances.Count <= index) Instances.Add(null);
            Instances[index] = instance;
        }
    }

    private ChannelState? _otherChannel;
    private int _channel;

    public int Channel => _channel;

    private void Exchange(ChannelState s)
    {
        (Levels, s.Levels) = (s.Levels, Levels);
        (ActiveDepth, s.ActiveDepth) = (s.ActiveDepth, ActiveDepth);
        (Behaviour, s.Behaviour) = (s.Behaviour, Behaviour);
        (ControlPacket, s.ControlPacket) = (s.ControlPacket, ControlPacket);
        (_receivers, s.Receivers) = (s.Receivers, _receivers); // 2026-12-18
        (Requester, s.Requester) = (s.Requester, Requester);
        (_pendingBehaviour, s.Pending) = (s.Pending, _pendingBehaviour);
        (_pendingDefault, s.PendingDefault) = (s.PendingDefault, _pendingDefault);
        (_body, s.Body) = (s.Body, _body);
        (_lockDepth, s.LockDepth) = (s.LockDepth, _lockDepth);
        (_timer5C, s.Timer5C) = (s.Timer5C, _timer5C);
        (_packetApplied, s.PacketApplied) = (s.PacketApplied, _packetApplied);
        (_packetRunning, s.PacketRunning) = (s.PacketRunning, _packetRunning);
        (_packetStart, s.PacketStart) = (s.PacketStart, _packetStart);
        (_packetEnd_54, s.PacketEnd) = (s.PacketEnd, _packetEnd_54); // 2026-12-15
        (_syncUnit_50, s.SyncUnit) = (s.SyncUnit, _syncUnit_50); // 2026-12-15
        (_lastPacket, s.LastPacket) = (s.LastPacket, _lastPacket); // 2026-12-15
        (_joint_27, s.Joint) = (s.Joint, _joint_27); // 2026-12-15
        (_sqrTolerance, s.SqrTolerance) = (s.SqrTolerance, _sqrTolerance);
        _channel ^= 1;
    }

    // Amedo
    internal void StopRunners_23E498()
    {
        if (_hasRunner_A0) // 2026-12-19: runner 0 only when there is one (0x23E4B4)
        {
            var entered = EnterChannel(0); // Amedo
            Stop_20C4A8();
            _pendingBehaviour = null;
            _pendingDefault = false;
            Levels.Clear(); // 2026-12-18
            LeaveChannel(entered);
            _hasRunner_A0 = false; // 2026-12-19
        }
        if (_otherChannel is { } other) // Amedo
        {
            var second = EnterChannel(1);
            Stop_20C4A8();
            LeaveChannel(second);
        }
        _otherChannel = null;
        _channel = 0; // Amedo
    }

    // 2026-12-03
    private void ResetRunners_23E370()
    {
        _hasFocusObject = _hasFocusPosition = false;
        _slotAC = null;
    }

    private ChannelState? EnterChannel(int channel)
    {
        if (channel == _channel) return null;
        var other = _otherChannel ??= new ChannelState();
        Exchange(other);
        return other;
    }

    private void LeaveChannel(ChannelState? entered)
    {
        if (entered is not null) Exchange(entered);
    }

    private void StepChannel1()
    {
        if (_channel != 0 || _otherChannel is not { } c || (c.Behaviour is null && c.Pending is null)) return;
        Exchange(c);
        try { RunContext(); }
        finally { Exchange(c); }
    }
}
