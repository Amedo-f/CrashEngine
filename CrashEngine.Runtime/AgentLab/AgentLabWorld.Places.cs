using CrashEngine.Importer;

namespace CrashEngine.Runtime.AgentLab;

// Amedo
public sealed partial class AgentLabWorld
{
    internal readonly Dictionary<InstanceData, InstancePlaces> Places_13C = new();
    internal readonly Dictionary<InstanceData, InstancePlace> Information_40 = new();
    private readonly List<AgentLabAgent> _global = new();
    private readonly List<AgentLabAgent> _globalStep = new();

    public WorldChunk? UnloadingChunk { get; set; }
    public Action<AgentLabAgent>? StepGlobal_197428 { get; set; } // 2026-12-05

    // Amedo
    internal WorldChunk? ChunkNamed_1F0F58(string? name)
    {
        if (name is null) return null;
        foreach (var c in Chunks)
            if (c.Name == name) return c;
        return null;
    }

    // Amedo
    internal bool Unloading_1F0F58(WorldChunk chunk) => ReferenceEquals(chunk, UnloadingChunk);

    // Amedo
    internal void AddGlobal_198EA0(AgentLabAgent agent)
    {
        agent.InChunk_A0 = false; // Amedo 2026-11-28
        if (!_global.Contains(agent)) _global.Insert(0, agent); // 2026-12-03
    }

    // Amedo
    internal void MarkOrderDirty() => _orderDirty = true;

    // Amedo
    private readonly Dictionary<(object Model, int Hull), ushort> _ownHullSurfaces = new();

    // Amedo
    internal ushort OwnHullSurface_1F00A0(object? model, int hull) =>
        model is not null && _ownHullSurfaces.TryGetValue((model, hull), out var s) ? s : (ushort)0;

    // Amedo
    internal void SetOwnHullSurface_1F0730(object? model, int hull, ushort surface)
    {
        if (model is not null) _ownHullSurfaces[(model, hull)] = surface;
    }

    // Amedo
    internal void UpdateGlobalInstances_198F90() // 2026-12-04
    {
        if (_global.Count == 0) return;
        _globalStep.Clear();
        _globalStep.AddRange(_global);
        _global.Clear();
        foreach (var agent in _globalStep)
        {
            if (agent.Destroyed || agent.Released || !agent.Global) continue; // Amedo 2026-11-10
            StepGlobal_197428?.Invoke(agent); // 2026-12-05
        }
        _globalStep.Clear();
    }
}
