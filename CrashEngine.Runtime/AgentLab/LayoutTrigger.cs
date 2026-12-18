using System.Numerics;
using CrashEngine.Runtime.Physics;
using Twinsanity.TwinsanityInterchange.Implementations.Base;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Layout;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-28
public sealed class LayoutTrigger
{
    public const ulong FirstEnterFlag = 0x10000;
    public const ulong EnterFlag      = 0x20000;
    public const ulong InsideFlag     = 0x40000;
    public const ulong ExitFlag       = 0x80000;
    public const ulong CharacterFlag  = 0x100000;
    public const ulong OccupiedFlag   = 0x200000;
    public const ushort CameraEventMessage = 0x900; // 2026-12-16

    private static readonly (uint Bit, uint Mask)[] ActivatorMasks =
    [
        (0x1, 0x1000), (0x4, 0x2000), (0x8, 0x8000), (0x2, 0x4000), (0x10, 0x10000),
        (0x20, 0x20000), (0x80, 0x80000), (0x40, 0x40000), (0x100, 0x100000), (0x200, 0x200000),
    ];

    private readonly AgentLabWorld _world;
    private readonly List<AgentLabAgent> _inside = new();
    private AgentLabAgent?[]? _targets;

    public PS2AnyTrigger? Source { get; } // 2026-12-16
    public Twinsanity.TwinsanityInterchange.Common.TwinTrigger Data { get; } // 2026-12-16
    public bool CameraNode { get; } // 2026-12-16
    private readonly uint _id; // 2026-12-16
    public BaseTwinSection Instances { get; }
    public int Layout { get; }
    public ulong Flags;
    public uint Mask { get; }
    public int Interval { get; }
    public bool AnyActivator { get; }
    public ushort[] Messages { get; } = new ushort[4];
    public ConvexHull Hull { get; }
    public Matrix4x4 Matrix { get; }
    public CrashEngine.Core.PlaceTransform Place { get; } // 2026-12-18
    public (Vector3 Min, Vector3 Max) Bounds { get; }
    public int Index { get; init; }
    public long Order { get; init; } // Amedo 2026-12-15
    public int LastCheck;
    public bool KeepsTime; // Amedo 2026-12-02
    public Vector4 Force = new(0f, 0f, 0f, 1f); // Amedo 2026-09-29
    public bool ForceOn;

    public WorldChunk? Chunk { get; init; } // Amedo 2026-09-28
    private TriggerCell? _cell; // Amedo
    internal TriggerCell Cell => _cell ??= new TriggerCell(this);

    public LayoutTrigger(AgentLabWorld world, PS2AnyTrigger source, BaseTwinSection instances, int layout)
        : this(world, source.Trigger, source.GetID(), instances, layout, source.TriggerMessages) // 2026-12-16
    {
        Source = source;
    }

    // 2026-12-16
    public LayoutTrigger(AgentLabWorld world, PS2AnyCamera camera, BaseTwinSection instances, int layout)
        : this(world, camera.CamTrigger, camera.GetID(), instances, layout, null)
    {
        CameraNode = true;
        Flags |= InsideFlag;
    }

    private LayoutTrigger(AgentLabWorld world, Twinsanity.TwinsanityInterchange.Common.TwinTrigger t, uint id, BaseTwinSection instances, int layout, ushort[]? messages) // 2026-12-16
    {
        _world    = world;
        Data      = t; // 2026-12-16
        _id       = id; // 2026-12-16
        Instances = instances;
        Layout    = layout;
        uint header = t.Header;
        Flags = header & 0xFF;
        if (((header >> 12) & 1) != 0) Flags |= CharacterFlag;
        if (((header >> 11) & 1) != 0) { Flags |= FirstEnterFlag; if (messages is not null) Messages[0] = messages[0]; } // 2026-12-16
        if (((header >> 8) & 1) != 0)  { Flags |= EnterFlag;      if (messages is not null) Messages[1] = messages[1]; } // 2026-12-16
        if (((header >> 9) & 1) != 0)  { Flags |= InsideFlag;     if (messages is not null) Messages[2] = messages[2]; } // 2026-12-16
        if (((header >> 10) & 1) != 0) { Flags |= ExitFlag;       if (messages is not null) Messages[3] = messages[3]; } // 2026-12-16

        uint act = (uint)t.ObjectActivatorMask;
        if (act == 1 && (Flags & ExitFlag) == 0)
        {
            Flags |= CharacterFlag;
            AnyActivator = false;
        }
        else if (act == 0)
        {
            if ((Flags & ExitFlag) == 0) Flags |= CharacterFlag;
            AnyActivator = true;
        }
        else
        {
            foreach (var (bit, mask) in ActivatorMasks)
                if ((act & bit) != 0) Mask |= mask;
        }

        Interval = CrashEngine.Core.GameMath.Trunc(CrashEngine.Core.GameMath.Ps2Mul(t.UnkFloat, 9000f)); // 2026-12-18
        var scale = new Vector3(t.Scale.X, t.Scale.Y, t.Scale.Z);
        Hull   = ConvexHull.Box(-scale, scale);
        Place = new CrashEngine.Core.PlaceTransform().Construct_18AE40(); // 2026-12-18
        Place.SyncRotation(); // 2026-12-18
        Place.TurnTo(new Vector4(t.Rotation.X, t.Rotation.Y, t.Rotation.Z, t.Rotation.W)); // 2026-12-18
        Place.SyncPosition(); // 2026-12-18
        Place.MoveTo(new Vector4(t.Position.X, t.Position.Y, t.Position.Z, t.Position.W)); // 2026-12-18
        Place.RotateAndTranslate_18AFA8(); // 2026-12-18
        Matrix = Place.Matrix; // 2026-12-18
        Bounds = Hull.Bounds(Matrix);
    }

    // Amedo 2026-10-06
    public static ulong BaseFlags_1F5898(uint header, uint act)
    {
        ulong flags = header & 0xFF;
        if (((header >> 12) & 1) != 0) flags |= CharacterFlag;
        if (((header >> 11) & 1) != 0) flags |= FirstEnterFlag;
        if (((header >> 8) & 1) != 0) flags |= EnterFlag;
        if (((header >> 9) & 1) != 0) flags |= InsideFlag;
        if (((header >> 10) & 1) != 0) flags |= ExitFlag;
        if (act is 0 or 1 && (flags & ExitFlag) == 0) flags |= CharacterFlag;
        return flags;
    }

    public string Name => $"{(CameraNode ? "camera" : "trigger")} L{Layout}:0x{_id:X}"; // 2026-12-16

    public bool Overlaps(ConvexHull hull, Matrix4x4 m)
    {
        var (min, max) = hull.Bounds(m);
        return CollisionWorld.Overlap(min, max, Bounds.Min, Bounds.Max) && ConvexHull.Overlaps(hull, m, Hull, Matrix);
    }

    public void Process(List<AgentLabAgent> now)
    {
        int i = 0, j = 0; // 2026-12-19: the list comes sorted (GatherTriggerInstances' SortReferences_1F5818, as the original)
        while (i < _inside.Count && j < now.Count)
        {
            var o = _inside[i];
            var n = now[j];
            if (ReferenceEquals(o, n))
            {
                if ((Flags & InsideFlag) != 0) Send(2, n);
                i++;
                j++;
            }
            else if (o.Destroyed || o.Phase < n.Phase) // 2026-12-18: a released activator's reference reads instance 0 (0x1F47DC), below every other
            {
                if ((Flags & ExitFlag) != 0) Send(3, o);
                i++;
            }
            else
            {
                Enter(n);
                j++;
            }
        }
        if ((Flags & ExitFlag) != 0)
            for (; i < _inside.Count; i++) Send(3, _inside[i]);
        for (; j < now.Count; j++) Enter(now[j]);
        _inside.Clear();
        _inside.AddRange(now);
        if (now.Count != 0) Flags |= OccupiedFlag;
    }

    private void Enter(AgentLabAgent n)
    {
        if ((Flags & (FirstEnterFlag | OccupiedFlag)) == FirstEnterFlag) Send(0, n);
        else if ((Flags & EnterFlag) != 0) Send(1, n);
        else if ((Flags & InsideFlag) != 0) Send(2, n);
    }

    private void Send(int kind, AgentLabAgent activator)
    {
        if (CameraNode && kind != 2) return; // 2026-12-16
        ushort message = CameraNode ? CameraEventMessage : Messages[kind]; // 2026-12-16
        _targets ??= Data.Instances.Select(id => _world.Find(Instances, id)).ToArray(); // 2026-12-16
        if (kind != 2 || _world.TraceTriggers)
            _world.Log?.Invoke($"[{Name}] {(kind switch { 0 => "first enter", 1 => "enter", 2 => "inside", _ => "exit" })} " +
                               $"by {activator.Entity.Name} -> message 0x{message:X} to activator + " +
                               $"[{string.Join(", ", Data.Instances.Select((id, k) => $"0x{id:X}{(_targets[k] is null ? "?" : "")}"))}]"); // 2026-12-16
        AgentLabAgent? sender = activator.Destroyed ? null : activator; // 2026-12-18: a released activator's reference reads 0 (0x1F4A24)
        if (sender is not null) activator.Deliver(message, Instance_25DD00); // Amedo 2026-12-18: the original posts to instance 0 (0x2072F4, undefined)
        foreach (var target in _targets) target?.Deliver(message, sender);
    }

    private AgentLabAgent? _instance; // 2026-12-04
    internal AgentLabAgent Instance_25DD00 => _instance ??= _world.MakeTriggerInstance_25DD00(this); // 2026-12-04

    // 2026-12-04
    internal void Gone()
    {
        _instance?.TriggerInstanceGone();
        _instance = null;
    }
}
