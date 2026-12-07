using Twinsanity.TwinsanityInterchange.Enumerations;
using Twinsanity.TwinsanityInterchange.Implementations.Base;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Layout;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-28
public sealed partial class AgentLabWorld
{
    private const int TriggerListCap = 0x20;

    private readonly List<LayoutTrigger> _touching = new();
    private readonly List<AgentLabAgent> _activators = new();
    private bool _triggersLoaded;

    public List<LayoutTrigger> Triggers { get; } = new();
    public bool TraceTriggers { get; set; }

    private int Ticks => (int)(Now * 9000.0);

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
        Log?.Invoke($"[triggers] {Triggers.Count} layout triggers ({Triggers.Count(t => (t.Flags & LayoutTrigger.CharacterFlag) != 0)} tested by the character, {Chunks.Sum(c => c.SoundBoxes_198.Count)} sound boxes)");
    }

    private int _nextTriggerIndex; // Amedo 2026-10-01
    private static readonly BaseTwinSection NoInstances = new(); // Amedo 2026-12-07

    // Amedo 2026-10-01
    private void LoadTriggersOf(WorldChunk chunk)
    {
        chunk.SoundBoxes_198.Clear(); // Amedo
        for (int lid = Constants.LEVEL_LAYOUT_1_SECTION; lid <= Constants.LEVEL_LAYOUT_8_SECTION; lid++)
        {
            var layout = chunk.Rm2.GetItem<BaseTwinSection>((uint)lid);
            var instances = layout?.GetItem<BaseTwinSection>((uint)Constants.LAYOUT_INSTANCES_SECTION);
            var triggers = layout?.GetItem<BaseTwinSection>((uint)Constants.LAYOUT_TRIGGERS_SECTION);
            if (triggers is null) continue; // 2026-12-07
            for (int i = 0; i < triggers.GetItemsAmount(); i++)
                if (triggers.GetItem(i) is PS2AnyTrigger t)
                {
                    if ((t.Trigger.Header & 0xFF) == 0) // Amedo
                    {
                        chunk.AddSoundBox_1F1E30(new SoundBox(t));
                        continue;
                    }
                    var trigger = new LayoutTrigger(this, t, instances ?? NoInstances, lid - Constants.LEVEL_LAYOUT_1_SECTION) { Index = _nextTriggerIndex++, Chunk = chunk }; // Amedo 2026-12-07
                    Triggers.Add(trigger);
                    trigger.Cell.BoxMin_40 = trigger.Bounds.Min; // Amedo
                    trigger.Cell.BoxMax_50 = trigger.Bounds.Max;
                    CellsSort_1EB020(trigger.Cell, CellsOf_160(chunk));
                }
        }
    }

    // Amedo 2026-10-01
    private void DropTriggersOf(WorldChunk chunk)
    {
        chunk.SoundBoxes_198.Clear(); // Amedo
        foreach (var t in Triggers) if (ReferenceEquals(t.Chunk, chunk)) { CellsLeave(t.Cell); t.Gone(); } // 2026-12-04
        Triggers.RemoveAll(t => ReferenceEquals(t.Chunk, chunk));
        foreach (var a in Agents) a.OwnCharacter?.Triggers_110.RemoveAll(t => ReferenceEquals(t.Chunk, chunk)); // 2026-12-04
    }

    // Amedo 2026-09-29
    private void ResetTriggers()
    {
        foreach (var chunk in Chunks) chunk.SoundBoxes_198.Clear(); // Amedo
        foreach (var t in Triggers) { CellsLeave(t.Cell); t.Gone(); } // 2026-12-04
        Triggers.Clear();
        foreach (var a in Agents) a.OwnCharacter?.Triggers_110.Clear(); // 2026-12-04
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
        var p = t.Source.Trigger.Position;
        var data = e.Add(new CrashEngine.Importer.InstanceData { ObjectId = 0xFFFF, Source = new PS2AnyInstance { Position = new(p.X, p.Y, p.Z, 1f) } });
        var agent = e.Add(new AgentLabAgent(this, data, null, null) { Chunk = t.Chunk ?? RootChunk });
        var r = t.Source.Trigger.Rotation;
        agent.MakePlace_25D828(new System.Numerics.Vector4(p.X, p.Y, p.Z, p.W), new System.Numerics.Vector4(r.X, r.Y, r.Z, r.W)); // 2026-12-07
        return agent;
    }

    // 2026-12-03
    private void GatherTriggerInstances_1F4540(LayoutTrigger t, List<AgentLabAgent> into)
    {
        if (t.Chunk?.Cells_160 is not { } grid) return;
        var (qmin, qmax) = t.Bounds;
        int n = InstanceCell.CellsOfVolume_1E8D50(qmin, qmax, _volumeCells);
        for (int i = 0; i < n && into.Count < TriggerListCap; i++)
            for (var c = grid[_volumeCells[i]]; c is not null && into.Count < TriggerListCap; c = c.Next_14C)
            {
                if (c is not AgentCell { Agent: var a } || a.Destroyed || !a.Entity.Active || !c.Filter_1EA1E8(t.Mask, 1, 0, true)) continue;
                if (!Physics.CollisionWorld.Overlap(qmin, qmax, c.BoxMin_40, c.BoxMax_50)) continue;
                if (HitsTrigger(t, a)) into.Add(a);
            }
    }

    // 2026-12-03
    private bool HitsTrigger(LayoutTrigger t, AgentLabAgent a)
    {
        if (ReferenceEquals(a, Player) && PlayerCharacter is { } pc) return HullHitsTrigger(t, pc.TriggerHull, a.GameMatrix);
        if (a.Body() is not { } body) return false;
        foreach (var (hull, m) in body.Parts)
            if (HullHitsTrigger(t, hull, m)) return true;
        return false;
    }

    // 2026-12-03
    private static bool HullHitsTrigger(LayoutTrigger t, Physics.ConvexHull hull, in System.Numerics.Matrix4x4 m)
    {
        var (min, max) = hull.Bounds(m);
        return Physics.CollisionWorld.Overlap(t.Bounds.Min, t.Bounds.Max, min, max) && Physics.ConvexHull.Overlaps_200370(t.Hull, t.Matrix, hull, m);
    }

    // 2026-12-04
    internal void CheckTriggers_131320(AgentLabAgent agent, Character.CharacterController c)
    {
        if (c.InstanceInt_2619D8?.Invoke(0) == 4 && (int)(Progression >> 8 & 0xF) != 4) return;
        CharacterTriggers(agent, c);
    }

    // 2026-12-04
    internal void ClearTriggers_110(Character.CharacterController c) => c.Triggers_110.Clear();

    private void CharacterTriggers(AgentLabAgent agent, Character.CharacterController c) // 2026-12-04
    {
        if (!_triggersLoaded) LoadTriggers();
        if (agent.Destroyed) return; // 2026-12-04
        var m = agent.GameMatrix;
        var held = c.Triggers_110; // 2026-12-04
        _touching.Clear();
        foreach (var t in Triggers)
        {
            if (!ReferenceEquals(t.Chunk, agent.Chunk)) continue; // Amedo 2026-09-28
            if (!t.Overlaps(c.TriggerHull, m)) continue;
            _touching.Add(t);
            if (_touching.Count >= TriggerListCap) break;
        }
        int i = 0, j = 0;
        while (i < held.Count && j < _touching.Count)
        {
            var o = held[i];
            var n = _touching[j];
            if (ReferenceEquals(o, n)) { CharacterInTrigger(n, agent, true); i++; j++; }
            else if (o.Index < n.Index) { CharacterInTrigger(o, agent, false); i++; }
            else { CharacterInTrigger(n, agent, true); j++; }
        }
        for (; i < held.Count; i++) CharacterInTrigger(held[i], agent, false);
        for (; j < _touching.Count; j++) CharacterInTrigger(_touching[j], agent, true);
        held.Clear();
        held.AddRange(_touching);
    }

    private void CharacterInTrigger(LayoutTrigger t, AgentLabAgent character, bool inside)
    {
        if ((t.Flags & LayoutTrigger.CharacterFlag) == 0) return;
        if (!t.AnyActivator && !ReferenceEquals(character, Player)) return;
        _activators.Clear();
        if (inside) _activators.Add(character);
        t.Process(_activators);
        t.LastCheck = Ticks;
    }
}
