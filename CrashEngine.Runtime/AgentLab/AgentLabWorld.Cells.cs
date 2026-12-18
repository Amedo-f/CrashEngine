using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo
public sealed partial class AgentLabWorld : IInstanceNodes
{
    private readonly List<InstanceCell> _moved_323540 = new();

    public Func<AgentLabAgent, int>? ReleaseInstance_197570 { get; set; } // Amedo 2026-12-14

    // Amedo 2026-12-14
    void IInstanceNodes.AddNodes_198730(InstanceCell instance)
    {
        if (instance is not AgentCell { Agent: var agent }) return;
        if (agent.HasLinkList) AddAttachmentsNode_198C20(agent); // 2026-12-17
        if (agent.NodesListed) return;
        agent.NodesListed = true;
        Reregister_198730(agent);
    }

    // Amedo 2026-12-14
    void IInstanceNodes.RemoveNodes_198888(InstanceCell instance)
    {
        if (instance is not AgentCell { Agent: var agent }) return;
        agent.NodesListed = false;
        RemoveAttachmentsNode_198CA0(agent); // 2026-12-17
    }

    // Amedo 2026-12-14
    bool IInstanceNodes.FreeOne_1986A8() => false;
    public int MovedProcessed { get; private set; }

    // Amedo
    internal static InstanceCell?[] CellsOf_160(WorldChunk chunk) => chunk.Cells_160 ??= new InstanceCell?[InstanceCell.CellCount];

    // Amedo
    internal void MarkMoved_197048(InstanceCell cell)
    {
        if (cell.Queued_4) return;
        cell.Queued_4 = true;
        _moved_323540.Add(cell);
    }

    public static bool ParallelCompose { get; set; } = true; // Amedo 2026-12-11
    private const int ComposesPerThread = 2; // Amedo 2026-12-11
    private readonly List<CrashEngine.Importer.AnimatedObject> _composes = new(); // Amedo 2026-12-11
    private Action<int>? _composeOne; // Amedo 2026-12-11

    // Amedo 2026-12-11
    internal void Compose(CrashEngine.Importer.AnimatedObject anim)
    {
        if (ParallelCompose && anim.Controllers is null)
        {
            _composes.Add(anim);
            return;
        }
        FlushComposes();
        anim.Compose_294B18();
    }

    // Amedo 2026-12-11
    internal void FlushComposes()
    {
        int n = _composes.Count;
        if (n == 0) return;
        try
        {
            WorkerGang.Shared.For(n, _composeOne ??= i => _composes[i].Compose_294B18(), ComposesPerThread);
        }
        finally { _composes.Clear(); }
    }

    // Amedo
    internal void StepQueuedObjects_1985C0()
    {
        for (int i = 0; i < _moved_323540.Count; i++) StepQueued_197818(_moved_323540[i]);
        MovedProcessed += _moved_323540.Count;
        _moved_323540.Clear();
    }

    // Amedo
    private static void StepQueued_197818(InstanceCell cell)
    {
        if (cell is AgentCell { Agent: var agent }) // 2026-12-10
        {
            agent.StepQueued_197818(); // 2026-12-10
            return;
        }
        if ((cell.Flags_4 & 1) == 0 && cell is SceneryCell { Scenery: var scenery }) scenery.StepObjectCollision_1F0368(); // Amedo 2026-12-10
        cell.Queued_4 = false;
    }

    // 2026-12-10
    public Func<AgentLabAgent, WorldChunk?>? ChunkUpdateInstanceChunk_1ED690 { get; set; }

    // Amedo
    internal static void CellsSort_1EB020(InstanceCell cell, InstanceCell?[] grid)
    {
        int index = InstanceCell.InstanceCell_1E8C88(cell); // Amedo 2026-12-07
        var collision = cell.Collision_10; // Amedo 2026-12-07
        int old = collision.Cell_14; // Amedo 2026-12-07
        if (old == InstanceHulls.NoCell) InstanceCell.Insert_1999B0(grid, index, cell); // Amedo 2026-12-07
        else if (old != index)
        {
            InstanceCell.Remove_199938(grid, old, cell);
            InstanceCell.Insert_1999B0(grid, index, cell);
        }
        collision.Cell_14 = index; // Amedo 2026-12-07
        collision.Cells_10 = grid; // Amedo 2026-12-07
    }

    // Amedo
    internal static void CellsLeave(InstanceCell cell)
    {
        var collision = cell.Collision_10; // Amedo 2026-12-07
        if (collision.Cells_10 is not { } grid || collision.Cell_14 == InstanceHulls.NoCell) return; // Amedo 2026-12-07
        InstanceCell.Remove_199938(grid, collision.Cell_14, cell); // Amedo 2026-12-07
        collision.Cell_14 = InstanceHulls.NoCell; // Amedo 2026-12-07
    }

    // 2026-12-14
    public static int SortIntoCells_1EB020(InstanceCell instance, SceneryTree? tree, InstanceCell?[] grid)
    {
        var collision = instance.Collision_10;
        if (collision.HullMatrix_1C is null) instance.BoundsFromPlace();
        if (collision.SceneryCell_C is not null) return 0;
        if (tree?.Root is { } root) // Amedo
        {
            var cell = tree.Find(instance.BoxMin_40, instance.BoxMax_50) ?? root;
            collision.SceneryCell_C = cell;
            if ((instance.Flags_4 & 0x40000) == 0x40000) InstanceCell.CellListAdd_1EFC10(ref cell.DynamicInstances_24, instance);
            else InstanceCell.CellListAdd_1EFC10(ref cell.Instances_20, instance);
        }
        CellsSort_1EB020(instance, grid);
        return 1;
    }

    // 2026-12-14
    public static WorldChunk? MoveToCell_1F0418(InstanceCell instance, SceneryTree.Node cell)
    {
        var collision = instance.Collision_10;
        if (collision.SceneryCell_C is { } old)
        {
            if ((instance.Flags_4 & 0x40000) == 0x40000) InstanceCell.CellListRemove_1EFC40(ref old.DynamicInstances_24, instance);
            else InstanceCell.CellListRemove_1EFC40(ref old.Instances_20, instance);
        }
        if ((instance.Flags_4 & 0x40000) == 0x40000) InstanceCell.CellListAdd_1EFC10(ref cell.DynamicInstances_24, instance);
        else InstanceCell.CellListAdd_1EFC10(ref cell.Instances_20, instance);
        collision.SceneryCell_C = cell;
        return cell.Chunk_30;
    }

    // 2026-12-14
    internal static void LeaveCells(InstanceCell instance)
    {
        var collision = instance.Collision_10;
        if (collision.SceneryCell_C is { } cell)
        {
            if ((instance.Flags_4 & 0x40000) == 0x40000) InstanceCell.CellListRemove_1EFC40(ref cell.DynamicInstances_24, instance);
            else InstanceCell.CellListRemove_1EFC40(ref cell.Instances_20, instance);
            collision.SceneryCell_C = null;
        }
        CellsLeave(instance);
    }

    // 2026-12-14
    public static int ChunkAddInstance_1F1940(WorldChunk chunk, InstanceCell instance)
    {
        if (instance.Chunk_A0 is not null) return 0;
        instance.Chunk_A0 = chunk;
        if ((instance.Flags_4 & 1) != 1) SortIntoCells_1EB020(instance, chunk.Tree, CellsOf_160(chunk));
        return chunk.Instances_15C is { } instances ? instances.AddInstance_198B30(instance) & 0xFF : 0; // Amedo
    }

    // 2026-12-14
    public static int ChunkRemoveInstance_1ED0A8(WorldChunk chunk, InstanceCell instance)
    {
        if (instance.Chunk_A0 is null) return 0;
        if ((instance.Flags_4 & 1) != 1) LeaveCells(instance);
        instance.Chunk_A0 = null;
        return chunk.Instances_15C is { } instances ? instances.RemoveInstance_198B90(instance) & 0xFF : 0; // Amedo
    }

    [ThreadStatic] private static bool _changingChunk_309C53; // Amedo 2026-12-14
    public static bool ChangingChunk_309C53 { get => _changingChunk_309C53; private set => _changingChunk_309C53 = value; } // 2026-12-14

    // 2026-12-14
    public static int MoveToChunk_1ED188(WorldChunk target, InstanceCell instance)
    {
        ChangingChunk_309C53 = false;
        bool awake = (instance.Flags_4 & 1) == 0;
        if (instance.Chunk_A0 is { } from)
        {
            ChangingChunk_309C53 = true;
            if (awake) LeaveCells(instance);
            instance.Chunk_A0 = null;
            int removed = from.Instances_15C is { } old ? old.RemoveInstance_198B90(instance) : 0; // Amedo
            if ((removed & 0xFF) == 0) return 0;
            ChangingChunk_309C53 = false;
        }
        if (target.Instances_15C is not { } instances) return instance.Release_A4_20();
        instance.Chunk_A0 = target;
        if (awake) SortIntoCells_1EB020(instance, target.Tree, CellsOf_160(target));
        return instances.AddInstance_198B30(instance) & 0xFF;
    }

    // 2026-12-14
    public static int ChunkSleepInstance_1ED368(WorldChunk chunk, InstanceCell instance)
    {
        if (instance.Chunk_A0 is null) return 0;
        if ((instance.Flags_4 & 1) != 1) LeaveCells(instance);
        return chunk.Instances_15C is { } instances ? instances.SleepInstance_198AD0(instance) : 0; // Amedo
    }

    // 2026-12-14
    public static int ChunkWakeInstance_1F19F8(WorldChunk chunk, InstanceCell instance)
    {
        if (instance.Chunk_A0 is null) return 0;
        int woke = chunk.Instances_15C is { } instances ? instances.WakeInstance_198A70(instance) : 0; // Amedo
        if ((instance.Flags_4 & 1) == 0) return woke;
        SortIntoCells_1EB020(instance, chunk.Tree, CellsOf_160(chunk));
        return woke;
    }

    // 2026-12-14
    internal static bool Releasing_120(WorldChunk chunk)
    {
        uint state = chunk.Flags_120 & 0x3C0000;
        return state == 0x80000 || state == 0xC0000;
    }

    // 2026-12-14
    public static int ChunkMakeGlobal_1F1B40(WorldChunk chunk, int checkState, int way, InstanceCell instance)
    {
        if (checkState != 0 && Releasing_120(chunk)) return 0;
        if ((instance.Flags_4 & 1) != 1) instance.Sleep_A4_18();
        chunk.Instances_15C?.MakeGlobal_198D78(way, instance);
        return 1;
    }

    // 2026-12-14
    public static int ChunkMakeGlobalWhere_1F1BF0(WorldChunk chunk, int checkState, int way, in InstanceFilter filter)
    {
        if (checkState != 0 && Releasing_120(chunk)) return 0;
        chunk.RigidBodies_164?.Release_2524F8();
        chunk.Tree?.Root?.SleepInstances_1F0A20(filter);
        chunk.Instances_15C?.MakeGlobalWhere_198DC8(way, filter);
        return 1;
    }

    // 2026-12-14
    public static void ChunkListMakeGlobalWhere_1F1038(WorldChunk? current, IReadOnlyList<WorldChunk> chunks, int way, in InstanceFilter filter)
    {
        if (current is not null) ChunkMakeGlobalWhere_1F1BF0(current, 1, way, filter);
        for (int i = 0; i < chunks.Count; i++)
            if (!ReferenceEquals(chunks[i], current)) ChunkMakeGlobalWhere_1F1BF0(chunks[i], 1, way, filter);
    }

    // 2026-12-14
    public static int LinkedChunkTakeInstance_1EF9A0(WorldChunk? target, InstanceCell instance) =>
        target is not null ? MoveToChunk_1ED188(target, instance) : 0;

    // 2026-12-14
    public static void MoveThroughLink_1EF9D0(in Matrix4x4 link, InstanceCell instance)
    {
        var place = instance.Place_8;
        place.RotateAndTranslate_18AFA8();
        var moved = GameMath.Mul_18E5A0(place.Matrix, link);
        if (place.SetPlaceMatrix_18AF40(moved) != 0) instance.QueueObject_197048();
    }

    // Amedo
    public string CellStats()
    {
        int inGrid = 0, missing = 0, stale = 0, moved = 0, scenery = 0;
        var staleNames = new List<string>();
        foreach (var a in Agents)
        {
            if (!a.InChunk_A0 || a.Asleep || a.Destroyed) continue;
            var c = a.Cell;
            if (c.Collision_10.Cell_14 == InstanceHulls.NoCell) { missing++; continue; } // Amedo 2026-12-07
            inGrid++;
            if (c.Queued_4) continue;
            if (a.CellBoxStale()) { stale++; if (staleNames.Count < 12) staleNames.Add(a.Entity.Name.Split("_act_").Last()); }
            if ((c.Place_8.Bits & (PlaceTransform.Moved | PlaceTransform.Turned)) == 0 && c.Collision_10.Cell_14 != InstanceCell.InstanceCell_1E8C88(c)) moved++; // Amedo 2026-12-07
        }
        foreach (var d in DynamicScenery) if (d.Cell.Collision_10.Cell_14 != InstanceHulls.NoCell) scenery++; // Amedo 2026-12-07
        return $"in grid {inGrid}, missing {missing}, stale box {stale}, off cell {moved}, scenery {scenery}, moved processed {MovedProcessed}, draw list {DrawQueued.Front}+{DrawQueued.Back}" + (staleNames.Count > 0 ? $" (stale: {string.Join(", ", staleNames)})" : "");
    }

    private readonly InstanceSearch _query = new(new InstanceCell?[0x100]); // Amedo 2026-12-07
    internal readonly InstanceSearch PairsQuery_246D00 = new(new InstanceCell?[0x40]); // Amedo 2026-12-14

    // Amedo 2026-12-07
    internal InstanceSearch StartQuery(int most, uint unwanted, uint wanted, bool allWanted, AgentLabAgent? skip)
    {
        var query = _query.Start(most, unwanted, wanted, allWanted);
        if (skip is not null) query.SkipInQuery_1EFCC8(skip.Cell);
        return query;
    }

    // Amedo 2026-12-07
    private static void OwnersOf(InstanceSearch query, List<object> into)
    {
        for (int k = 0; k < query.Count_4; k++)
            if (query.Results_0[k] is { } cell && !cell.Gone) into.Add(cell.Owner);
    }

    // Amedo 2026-12-07
    private static void AgentsOf(InstanceSearch query, List<AgentLabAgent> into)
    {
        for (int k = 0; k < query.Count_4; k++)
            if (query.Results_0[k] is AgentCell { Agent: var a } cell && !cell.Gone) into.Add(a);
    }

    // Amedo 2026-12-07
    private static Physics.MinMaxBox BoxOf(in Vector3 min, in Vector3 max) => new() { Min = new Vector4(min, 1f), Max = new Vector4(max, 1f) };

    // Amedo
    public IReadOnlyList<object> QuerySphere(Vector3 center, float r, uint mask, uint exclude, AgentLabAgent? skip, bool boxes = true,
                                             uint require = 0, bool requireAll = true, int cap = 0xB4)
    {
        _sphere.Clear();
        if (ChunkOf(skip).Cells_160 is not { } grid) return _sphere.ToList();
        var query = StartQuery(cap, exclude, require, requireAll, skip); // Amedo 2026-12-07
        Physics.CollisionWorld.ChunkInstancesInSphere_1F1778(grid, new Vector4(center, r), mask, query, boxes); // Amedo 2026-12-07
        OwnersOf(query, _sphere); // Amedo 2026-12-07
        return _sphere.ToList();
    }

    // Amedo
    public List<AgentLabAgent> QueryCylinder_1E9018(Vector3 center, float r, float height, uint mask, uint exclude, AgentLabAgent? skip, int cap)
    {
        var hits = new List<AgentLabAgent>();
        if (ChunkOf(skip).Cells_160 is not { } grid) return hits;
        var query = StartQuery(cap, exclude, 0, true, skip); // Amedo 2026-12-07
        Physics.CollisionWorld.ChunkInstancesInCylinder_1F18F0(height, grid, new Vector4(center, r), mask, query); // Amedo 2026-12-07
        AgentsOf(query, hits); // Amedo 2026-12-07
        return hits;
    }

    // Amedo
    public List<AgentLabAgent> QueryBox_1ECFC0(Vector3 qmin, Vector3 qmax, uint mask, uint exclude, uint require, bool requireAll, AgentLabAgent? skip, int cap)
    {
        var hits = new List<AgentLabAgent>();
        if (ChunkOf(skip).Cells_160 is not { } grid) return hits;
        var query = StartQuery(cap, exclude, require, requireAll, skip); // Amedo 2026-12-07
        InstanceCell.QueryChunkInstances_1ECFC0(grid, BoxOf(qmin, qmax), mask, query); // Amedo 2026-12-07
        AgentsOf(query, hits); // Amedo 2026-12-07
        return hits;
    }

    // Amedo
    public List<object> QueryBoxObjects_1ECFC0(Vector3 qmin, Vector3 qmax, uint mask, uint exclude, uint require, bool requireAll, AgentLabAgent? skip, int cap)
    {
        var hits = new List<object>();
        if (ChunkOf(skip).Cells_160 is not { } grid) return hits;
        var query = StartQuery(cap, exclude, require, requireAll, skip); // Amedo 2026-12-07
        InstanceCell.QueryChunkInstances_1ECFC0(grid, BoxOf(qmin, qmax), mask, query); // Amedo 2026-12-07
        OwnersOf(query, hits); // Amedo 2026-12-07
        return hits;
    }

    // Amedo
    internal List<LayoutTrigger> TriggersIn_1ECFC0(Vector3 qmin, Vector3 qmax, WorldChunk chunk, uint exclude = 1, uint require = 0, bool requireAll = true)
    {
        var hits = new List<LayoutTrigger>();
        if (!_triggersLoaded) LoadTriggers();
        if (chunk.Cells_160 is not { } grid) return hits;
        var query = StartQuery(TriggerListCap, exclude, require, requireAll, null); // Amedo 2026-12-07
        InstanceCell.QueryChunkInstances_1ECFC0(grid, BoxOf(qmin, qmax), TriggerCell.TriggerComponent_80, query); // Amedo 2026-12-07
        for (int k = 0; k < query.Count_4; k++) // Amedo 2026-12-07
            if (query.Results_0[k] is TriggerCell { Trigger: var t }) hits.Add(t);
        return hits;
    }

    // Amedo
    public List<object> QueryKinds_1F16B0(WorldChunk chunk, uint mask, uint exclude, uint require, bool requireAll, int cap)
    {
        var hits = new List<object>();
        if (chunk.Cells_160 is not { } grid) return hits;
        var query = StartQuery(cap, exclude, require, requireAll, null); // Amedo 2026-12-07
        InstanceCell.QueryChunkInstancesOfKinds_1F16B0(grid, mask, query); // Amedo 2026-12-07
        OwnersOf(query, hits); // Amedo 2026-12-07
        return hits;
    }

    // Amedo
    public IReadOnlyList<object> QueryOverlap(Physics.ConvexHull hull, Matrix4x4 m, uint mask, uint exclude, AgentLabAgent? skip, int max = 0xB4, bool points = false)
    {
        _overlap.Clear();
        if (ChunkOf(skip).Cells_160 is not { } grid) return _overlap;
        var query = StartQuery(max, exclude, 0, true, skip); // Amedo 2026-12-07
        InstanceCell.ChunkInstancesInHull_1F17C8(grid, hull, m, mask, query, points); // Amedo 2026-12-07
        for (int k = 0; k < query.Count_4; k++) // Amedo 2026-12-07
            if (query.Results_0[k] is AgentCell { Agent: var a } cell && !cell.Gone) _overlap.Add(a);
        return _overlap;
    }

    // Amedo 2026-12-08
    internal void QueryInstances(AgentLabAgent? of, in Vector3 min, in Vector3 max, uint mask, InstanceSearch query)
    {
        if (ChunkOf(of).Cells_160 is { } grid) InstanceCell.QueryChunkInstances_1ECFC0(grid, BoxOf(min, max), mask, query);
    }

    // Amedo 2026-12-08
    internal static void BodiesOf(InstanceSearch query, List<Character.CharacterBody> into)
    {
        into.Clear();
        for (int k = 0; k < query.Count_4; k++)
        {
            var body = query.Results_0[k] switch
            {
                AgentCell { Agent: var a } cell when !cell.Gone => a.Body(),
                SceneryCell { Scenery: var d } => d.Body,
                _ => null,
            };
            if (body is not null) into.Add(body);
        }
    }
}
