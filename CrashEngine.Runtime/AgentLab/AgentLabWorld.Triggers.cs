using System.Numerics;
using Twinsanity.TwinsanityInterchange.Enumerations;
using Twinsanity.TwinsanityInterchange.Implementations.Base;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Layout;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-12-15
public interface ICameraZones
{
    void LoadZonesOf_26DF60(WorldChunk chunk, BaseTwinSection cameras, BaseTwinSection? instances, long order);
    void DropZonesOf(WorldChunk? chunk);
    void TakeChosenCamera_15E9D8(AgentLabAgent character); // 2026-12-16
    void OfferCamera(AgentLabAgent character, ZoneCell zone); // 2026-12-16
}

// Amedo 2026-09-28
public sealed partial class AgentLabWorld
{
    private const int TriggerListCap = 0x20;
    private const uint TriggerZoneMask_30A1A0 = TriggerCell.TriggerComponent_80 | ZoneCell.ZoneComponent_100; // 2026-12-15

    private readonly List<InstanceCell> _touching = new(); // 2026-12-15
    private ICameraZones? _cameraZones; // Amedo 2026-12-15
    private readonly Dictionary<WorldChunk, int> _loadOrder = new(ReferenceEqualityComparer.Instance); // Amedo 2026-12-15
    private int _nextLoadOrder; // Amedo 2026-12-15
    private static readonly Comparison<InstanceCell> ByOrder = (a, b) => OrderOf(a).CompareTo(OrderOf(b)); // Amedo 2026-12-15

    // Amedo 2026-12-15
    public ICameraZones? CameraZones
    {
        get => _cameraZones;
        set
        {
            _cameraZones = value;
            if (_triggersLoaded) ReloadCameraZones();
        }
    }
    private readonly List<AgentLabAgent> _activators = new();
    private bool _triggersLoaded;

    public List<LayoutTrigger> Triggers { get; } = new();
    public bool TraceTriggers { get; set; }

    private int Ticks => (int)Clocks.Clocks_08[GameClocks.ObjectClock].Time_04; // 2026-12-18

    // 2026-12-18
    internal TimeClock ContextClock_197618(byte clockNumber) =>
        Clocks.Clocks_08[clockNumber < GameClocks.Count ? clockNumber : GameClocks.ObjectClock]; // Amedo 2026-12-14

    // Amedo
    internal void LoadChunkTriggers_26DDE8(WorldChunk? chunk = null)
    {
        if (!_triggersLoaded) LoadTriggers();
        else if (chunk is not null && !Triggers.Any(t => ReferenceEquals(t.Chunk, chunk))) LoadTriggersOf(chunk);
    }

    private void LoadTriggers()
    {
        _triggersLoaded = true;
        foreach (var chunk in Chunks) LoadTriggersOf(chunk); // Amedo 2026-10-01
        foreach (var t in Triggers) if (_keptLastCheck.TryGetValue((t.Chunk, (uint)t.Order), out int last)) t.LastCheck = last; // 2026-12-18
        _keptLastCheck.Clear(); // 2026-12-18
        Log?.Invoke($"[triggers] {Triggers.Count} layout triggers ({Triggers.Count(t => (t.Flags & LayoutTrigger.CharacterFlag) != 0)} tested by the character, {Chunks.Sum(c => c.SoundBoxes_198.Count)} sound boxes)");
    }

    private int _nextTriggerIndex; // Amedo 2026-10-01
    private readonly Dictionary<(WorldChunk?, uint), int> _keptLastCheck = new(); // 2026-12-18
    private static readonly BaseTwinSection NoInstances = new(); // Amedo 2026-12-07

    // Amedo 2026-10-01
    private void LoadTriggersOf(WorldChunk chunk)
    {
        chunk.SoundBoxes_198.Clear(); // Amedo
        int seq = _loadOrder[chunk] = _nextLoadOrder++; // Amedo 2026-12-15
        for (int lid = Constants.LEVEL_LAYOUT_1_SECTION; lid <= Constants.LEVEL_LAYOUT_8_SECTION; lid++)
        {
            var layout = chunk.Rm2.GetItem<BaseTwinSection>((uint)lid);
            var instances = layout?.GetItem<BaseTwinSection>((uint)Constants.LAYOUT_INSTANCES_SECTION);
            var triggers = layout?.GetItem<BaseTwinSection>((uint)Constants.LAYOUT_TRIGGERS_SECTION);
            for (int i = 0; triggers is not null && i < triggers.GetItemsAmount(); i++) // 2026-12-15
                if (triggers.GetItem(i) is PS2AnyTrigger t)
                {
                    if ((t.Trigger.Header & 0xFF) == 0) // Amedo
                    {
                        chunk.AddSoundBox_1F1E30(new SoundBox(t));
                        continue;
                    }
                    var trigger = new LayoutTrigger(this, t, instances ?? NoInstances, lid - Constants.LEVEL_LAYOUT_1_SECTION)
                    {
                        Index = _nextTriggerIndex++, Chunk = chunk, // Amedo 2026-12-07
                        Order = LayoutOrder(seq, lid, Constants.LAYOUT_TRIGGERS_SECTION, i), // Amedo 2026-12-15
                    };
                    Triggers.Add(trigger);
                    trigger.Cell.BoxMin_40 = trigger.Bounds.Min; // Amedo
                    trigger.Cell.BoxMax_50 = trigger.Bounds.Max;
                    GiveHull(trigger.Cell, trigger.Hull, trigger.Bounds.Min, trigger.Bounds.Max); // 2026-12-15
                    CellsSort_1EB020(trigger.Cell, CellsOf_160(chunk));
                }
            if (layout?.GetItem<BaseTwinSection>((uint)Constants.LAYOUT_CAMERAS_SECTION) is { } cameras) // 2026-12-15
            {
                _cameraZones?.LoadZonesOf_26DF60(chunk, cameras, instances, LayoutOrder(seq, lid, Constants.LAYOUT_CAMERAS_SECTION, 0));
                for (int i = 0; i < cameras.GetItemsAmount(); i++) // 2026-12-16
                    if (cameras.GetItem(i) is PS2AnyCamera cam && (LayoutTrigger.BaseFlags_1F5898(cam.CamTrigger.Header, (uint)cam.CamTrigger.ObjectActivatorMask) & LayoutTrigger.CharacterFlag) == 0)
                        Triggers.Add(new LayoutTrigger(this, cam, instances ?? NoInstances, lid - Constants.LEVEL_LAYOUT_1_SECTION)
                        {
                            Index = _nextTriggerIndex++, Chunk = chunk, Order = LayoutOrder(seq, lid, Constants.LAYOUT_CAMERAS_SECTION, i),
                        });
            }
        }
    }

    // Amedo 2026-12-15
    private static long LayoutOrder(int seq, int layout, int section, int item) => ((long)seq << 32) | ((long)layout << 24) | ((long)section << 16) | (uint)item;

    // Amedo 2026-12-15
    internal void ReloadCameraZones()
    {
        if (_cameraZones is not { } zones) return;
        zones.DropZonesOf(null);
        foreach (var chunk in Chunks)
        {
            if (!_loadOrder.TryGetValue(chunk, out int seq)) continue;
            for (int lid = Constants.LEVEL_LAYOUT_1_SECTION; lid <= Constants.LEVEL_LAYOUT_8_SECTION; lid++)
            {
                var layout = chunk.Rm2.GetItem<BaseTwinSection>((uint)lid);
                if (layout?.GetItem<BaseTwinSection>((uint)Constants.LAYOUT_CAMERAS_SECTION) is not { } cameras) continue;
                zones.LoadZonesOf_26DF60(chunk, cameras, layout.GetItem<BaseTwinSection>((uint)Constants.LAYOUT_INSTANCES_SECTION),
                    LayoutOrder(seq, lid, Constants.LAYOUT_CAMERAS_SECTION, 0));
            }
        }
    }

    // Amedo 2026-12-15
    internal void PlaceZoneCell(ZoneCell cell, WorldChunk chunk, Vector3 min, Vector3 max)
    {
        CellsLeave(cell);
        cell.Chunk_A0 = chunk;
        cell.BoxMin_40 = min;
        cell.BoxMax_50 = max;
        GiveHull(cell, cell.Hull, min, max);
        CellsSort_1EB020(cell, CellsOf_160(chunk));
    }

    // 2026-12-15
    private static void GiveHull(InstanceCell cell, Physics.ConvexHull hull, Vector3 min, Vector3 max)
    {
        cell.Collision_10.Hull_4 = hull;
        cell.Collision_10.Box_30 = new Physics.MinMaxBox { Min = new Vector4(min, 1f), Max = new Vector4(max, 1f) };
    }

    // Amedo 2026-12-15
    internal void RemoveZoneCell(ZoneCell cell)
    {
        CellsLeave(cell);
        foreach (var a in Agents) a.OwnCharacter?.Triggers_110.Remove(cell);
    }

    // Amedo 2026-10-01
    private void DropTriggersOf(WorldChunk chunk)
    {
        chunk.SoundBoxes_198.Clear(); // Amedo
        foreach (var t in Triggers) if (ReferenceEquals(t.Chunk, chunk)) { CellsLeave(t.Cell); t.Gone(); } // 2026-12-04
        Triggers.RemoveAll(t => ReferenceEquals(t.Chunk, chunk));
        foreach (var a in Agents) a.OwnCharacter?.Triggers_110.RemoveAll(t => t is TriggerCell tc && ReferenceEquals(tc.Trigger.Chunk, chunk)); // 2026-12-15
        _cameraZones?.DropZonesOf(chunk); // 2026-12-15
        _loadOrder.Remove(chunk); // Amedo 2026-12-15
    }

    // Amedo 2026-09-29
    private void ResetTriggers()
    {
        foreach (var chunk in Chunks) chunk.SoundBoxes_198.Clear(); // Amedo
        foreach (var t in Triggers) { CellsLeave(t.Cell); t.Gone(); } // 2026-12-04
        foreach (var t in Triggers) _keptLastCheck[(t.Chunk, (uint)t.Order)] = t.LastCheck; // 2026-12-18
        Triggers.Clear();
        foreach (var a in Agents) a.OwnCharacter?.Triggers_110.Clear(); // 2026-12-04
        _cameraZones?.DropZonesOf(null); // 2026-12-15
        _loadOrder.Clear(); // Amedo 2026-12-15
        _touching.Clear();
        _activators.Clear();
        _triggersLoaded = false;
    }

    private void StepTriggers(WorldChunk chunk) // Amedo 2026-10-01
    {
        if (!_triggersLoaded) LoadTriggers();
        int now = Ticks;
        foreach (var t in Triggers)
        {
            if (!ReferenceEquals(t.Chunk, chunk)) continue; // Amedo 2026-10-01
            if ((t.Flags & LayoutTrigger.CharacterFlag) != 0) continue;
            if (!(now - t.LastCheck < t.Interval))
            {
                _activators.Clear();
                GatherTriggerInstances_1F4540(t, _activators); // 2026-12-03
                t.Process(_activators);
            }
            else t.KeepsTime = true; // Amedo 2026-12-02
            if (!t.KeepsTime || t.LastCheck == 0) t.LastCheck = now; // Amedo 2026-12-02
            else t.KeepsTime = false; // Amedo 2026-12-02
        }
    }

    // 2026-12-04
    internal AgentLabAgent MakeTriggerInstance_25DD00(LayoutTrigger t)
    {
        var e = new CrashEngine.Core.Entity(t.Name);
        e.Transform.LocalMatrix = t.Matrix;
        var p = t.Data.Position; // 2026-12-16
        var data = e.Add(new CrashEngine.Importer.InstanceData { ObjectId = 0xFFFF, Source = new PS2AnyInstance { Position = new(p.X, p.Y, p.Z, 1f) } });
        var agent = e.Add(new AgentLabAgent(this, data, null, null) { Chunk = t.Chunk ?? RootChunk });
        var r = t.Data.Rotation; // 2026-12-16
        agent.MakePlace_25D828(new System.Numerics.Vector4(p.X, p.Y, p.Z, p.W), new System.Numerics.Vector4(r.X, r.Y, r.Z, r.W)); // 2026-12-07
        return agent;
    }

    // 2026-12-18
    private void GatherTriggerInstances_1F4540(LayoutTrigger t, List<AgentLabAgent> into)
    {
        if (t.Chunk?.Cells_160 is not { } grid) return; // Amedo
        var cell = t.Cell;
        var matrix = default(Matrix4x4);
        cell.Collision_10.GetInstanceHull_1F0538(0, out var hull, ref matrix);
        if (hull is null) return; // Amedo
        var query = StartQuery(TriggerListCap, 1, 0, true, null);
        query.SkipInQuery_1EFCC8(cell);
        InstanceCell.ChunkInstancesInHull_1F17C8(grid, hull, matrix, t.Mask, query, false);
        for (int k = 0; k < query.Count_4; k++)
            if (query.Results_0[k] is AgentCell { Agent: var a } found && !found.Gone) into.Add(a); // Amedo
        SortReferences_1F5818(into); // 2026-12-19 (0x1F46F4)
    }

    // 2026-12-19: ReferenceSet::Sort: 2 or more by the instances' addresses (qsort 0x2C7850, compare 0x1F56A0); ours by their
    // creation order (Phase: deviations 18 / 69)
    private static void SortReferences_1F5818(List<AgentLabAgent> set)
    {
        if (set.Count < 2) return;
        set.Sort(ByPhase);
    }

    private static readonly Comparison<AgentLabAgent> ByPhase = static (a, b) => a.Phase.CompareTo(b.Phase); // Amedo 2026-12-19

    // 2026-12-15
    internal void CheckTriggers_131320(AgentLabAgent agent, Character.CharacterController c)
    {
        if (!agent.ControlsNode_17B130) return; // 2026-12-16
        if (c.InstanceInt_2619D8?.Invoke(0) == 4 && (int)(Progression >> 8 & 0xF) != 4) return;
        if (!_triggersLoaded) LoadTriggers(); // Amedo
        if (agent.Destroyed) return; // Amedo 2026-12-04
        GatherTriggerInstances_1F4540(agent, c);
        _cameraZones?.TakeChosenCamera_15E9D8(agent); // 2026-12-16
        var held = c.Triggers_110;
        int i = 0, j = 0;
        while (i < held.Count && j < _touching.Count)
        {
            var o = held[i];
            var n = _touching[j];
            if (ReferenceEquals(o, n)) { TellTrigger_131218(agent, n, true); i++; j++; }
            else if (OrderOf(o) < OrderOf(n)) { TellTrigger_131218(agent, o, false); i++; }
            else { TellTrigger_131218(agent, n, true); j++; }
        }
        for (; i < held.Count; i++) TellTrigger_131218(agent, held[i], false);
        for (; j < _touching.Count; j++) TellTrigger_131218(agent, _touching[j], true);
        held.Clear();
        held.AddRange(_touching);
    }

    // 2026-12-04
    internal void ClearTriggers_110(Character.CharacterController c) => c.Triggers_110.Clear();

    // 2026-12-15
    private void GatherTriggerInstances_1F4540(AgentLabAgent agent, Character.CharacterController c)
    {
        _touching.Clear();
        if (agent.Chunk?.Cells_160 is not { } grid) return;
        var matrix = default(Matrix4x4);
        agent.Cell.Collision_10.GetInstanceHull_1F0538(0, out var hull, ref matrix);
        if (hull is null) return; // Amedo
        var query = StartQuery(TriggerListCap, 1, 0, true, agent);
        InstanceCell.ChunkInstancesInHull_1F17C8(grid, hull, matrix, TriggerZoneMask_30A1A0, query, false);
        for (int k = 0; k < query.Count_4; k++)
            if (query.Results_0[k] is TriggerCell or ZoneCell) _touching.Add(query.Results_0[k]!);
        _touching.Sort(ByOrder); // Amedo 2026-12-15
    }

    // Amedo 2026-12-15
    private static long OrderOf(InstanceCell cell) => cell switch
    {
        TriggerCell tc => tc.Trigger.Order,
        ZoneCell zc => zc.Order,
        _ => long.MaxValue,
    };

    // 2026-12-15
    private void TellTrigger_131218(AgentLabAgent character, InstanceCell cell, bool inside)
    {
        if (cell is TriggerCell tc) CharacterInTrigger(tc.Trigger, character, inside);
        else if (cell is ZoneCell zc && inside) _cameraZones?.OfferCamera(character, zc); // 2026-12-16
    }

    private void CharacterInTrigger(LayoutTrigger t, AgentLabAgent character, bool inside)
    {
        if ((t.Flags & LayoutTrigger.CharacterFlag) == 0) return;
        if (!t.AnyActivator && !ReferenceEquals(character, Player)) return;
        var clock = ContextClock_197618(GameClocks.ObjectClock); // 2026-12-18: the trigger instance's clock (0x1F5A94; GetTriggerNode 0x12DE10 numbers it 1)
        _activators.Clear();
        if (inside) _activators.Add(character);
        t.Process(_activators);
        t.LastCheck = (int)clock.Time_04; // 2026-12-18
    }
}
