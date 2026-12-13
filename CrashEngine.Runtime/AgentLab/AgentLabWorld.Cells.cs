using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo
public sealed partial class AgentLabWorld
{
    private readonly List<InstanceCell> _moved_323540 = new();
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

    // Amedo
    internal void MoveToChunk_1ED188(AgentLabAgent agent, WorldChunk from)
    {
        if (!agent.InChunk_A0 || agent.Asleep) return;
        Reregister_198730(agent); // Amedo
        agent.LeaveTree();
        agent.SortIntoCells_1EB020();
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
