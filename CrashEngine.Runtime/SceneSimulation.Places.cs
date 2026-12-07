using System.Numerics;
using CrashEngine.Core;
using CrashEngine.Runtime.AgentLab;

namespace CrashEngine.Runtime;

// Amedo
public sealed partial class SceneSimulation
{
    private void InitPlaces()
    {
        World.StepGlobal_197428 = Step_197428; // 2026-12-05
        World.SwitchCharacter_177A90 = SwitchCharacter_177A90;
        World.EnableCharacters_17C0C8 = () => EnableCharacters_17C0C8(true); // Amedo
        World.ApplyPlacement_1954A8 = ApplyPlacement_1954A8; // Amedo 2026-12-06
        World.ChunkLoaderIsLoaded = ChunkLoaderIsLoaded; // Amedo 2026-12-04
    }

    private bool SwitchCharacter_177A90(int slot, bool primary)
    {
        var target = slot == 6 ? null : World.PlayerSlot_570(slot);
        if (target is null) return false;
        int shift = primary ? 8 : 12;
        int old = (int)(World.Progression >> shift) & 0xF;
        var before = old == 6 ? null : World.PlayerSlot_570(old);
        if (before?.OwnCharacter is { } was)
        {
            was.Pad = null;
            was.Move = Vector3.Zero; // Amedo
            was.ActivePlayer = false;
        }
        if (primary)
        {
            if (target.OwnCharacter is not { } c)
            {
                if (!_playerPhysics || target.Chunk.Collision is not { } collision) return false;
                c = BindCharacter(target, collision);
            }
            c.Pad = Pad;
            c.ActivePlayer = true;
            World.SetPlayer_30A5A8(target, c);
            if (!ReferenceEquals(World.RootChunk, target.Chunk)) MovePlayer_1954A8(target.Chunk);
            World.CutsceneCamera?.SwitchPlayerCamera_177A90(); // Amedo 2026-11-11
            World.CutsceneCamera?.CameraFocusObject_10F2D8(null);
        }
        World.Progression = (World.Progression & ~(0xFu << shift)) | ((uint)slot & 0xF) << shift;
        _log?.Invoke($"[AgentLab {World.Now:0.00}s] switch character: slot {old} ({before?.Entity.Name ?? "-"}) -> slot {slot} ({target.Entity.Name}){(primary ? ", now the player" : ", second")} (0x177A90)");
        return true;
    }

    private void MakePlaces_12DF70(AgentLabAgent agent, WorldChunk chunk)
    {
        if (agent.GameObject is not { } go || (int)go.Type != 0) return;
        agent.OwnInformationStays = false; // 2026-12-04
        agent.MakeInstancePlaces_197E40(chunk);
    }

    private void AddStandIn_12DF70(AgentLabAgent taken, Entity standIn, WorldChunk chunk)
    {
        var places = taken.Places ?? taken.MakeInstancePlaces_197E40(taken.Chunk);
        if (standIn.Get<CrashEngine.Importer.InstanceData>() is not { } data) return; // Amedo 2026-12-07
        World.RegisterStandIn_265F88(data.Section, data.Source.GetID(), taken); // 2026-12-07
        places.Add_198130(World, AgentLabAgent.InstanceRecordPlace_25D828(standIn, data), chunk); // 2026-12-07
        _log?.Invoke($"[stream] {chunk.Name}: {standIn.Name} is a place of {taken.Entity.Name} ({places.Entries.Count} place(s): {string.Join(", ", places.Entries.Select(p => p.Chunk))})");
    }

    private bool ReleaseOnUnload_197570(AgentLabAgent agent, WorldChunk unloading)
    {
        if (agent.Places is not { } places || agent.SpawnedBy is not null) return false; // 2026-12-04
        World.UnloadingChunk = unloading;
        bool release = agent.ReleasePlaces_1981A8(places);
        World.UnloadingChunk = null;
        if (release) return false;
        _log?.Invoke($"[stream] {unloading.Name} unloads: {agent.Entity.Name} goes global, back next frame at its place in {agent.Information?.Chunk} (0x1981A8)");
        return true;
    }

    private void ReleaseGlobal_197570(AgentLabAgent agent)
    {
        if (agent.Places is { } places && !agent.ReleasePlaces_1981A8(places)) return;
        _log?.Invoke($"[AgentLab {World.Now:0.00}s] {agent.Entity.Name}: global with no loaded place, released (0x197570)");
        agent.Entity.Active = false;
        ReleaseAgent(agent);
    }

    private bool _releaseAfterStep; // 2026-12-05

    // 2026-12-05
    private void Step_197428(AgentLabAgent agent)
    {
        _releaseAfterStep = false;
        World.ClearEvents_197B98(agent); // Amedo
        agent.Restart_22F5A8(Apply_1954A8);
        agent.ModelNodeStep_1A1180(); // 2026-12-04
        agent.AttachmentsStep_1959D8(); // Amedo
        agent.OwnCharacter?.ControlsNodeStep_17B258(); // 2026-12-05
        agent.AgentNodeStep_17A950();
        GameCamera?.StepFollowNode_17B3F8(agent); // 2026-12-04
        if (_releaseAfterStep) ReleaseGlobal_197570(agent); // Amedo
    }

    // 2026-12-05
    private void Apply_1954A8(AgentLabAgent agent)
    {
        var info = agent.InformationPointer;
        if (info is null || World.ChunkNamed_1F0F58(info.Chunk) is not { } target)
        {
            if (info is null || (info.Flags & 1) == 0) _releaseAfterStep = true;
            else _log?.Invoke($"[AgentLab {World.Now:0.00}s] {agent.Entity.Name}: global, its place chunk {info.Chunk} is not loaded (left out of every list, 0x1954A8 flag 1)");
            return;
        }
        var from = agent.Chunk;
        if (!MoveToPlace(info, agent, target)) return;
        _log?.Invoke($"[AgentLab {World.Now:0.00}s] {agent.Entity.Name}: restarted at its place in {target.Name} at {info.Position} (from {from.Name}, 0x198F90 -> 0x22F5A8 -> 0x1954A8)");
    }

    // 2026-12-06
    private void ApplyPlacement_1954A8(InstancePlace place, AgentLabAgent agent)
    {
        if (World.ChunkNamed_1F0F58(place.Chunk) is not { } target)
        {
            if ((place.Flags & 1) != 0) return;
            _log?.Invoke($"[AgentLab {World.Now:0.00}s] {agent.Entity.Name}: its checkpoint place chunk {place.Chunk} is not loaded: let go (0x1954A8 -> 0x197570)"); // Amedo 2026-12-06
            ReleaseGlobal_197570(agent);
            return;
        }
        var from = agent.Chunk;
        if (!MoveToPlace(place, agent, target)) return;
        _log?.Invoke($"[AgentLab {World.Now:0.00}s] {agent.Entity.Name}: put at its checkpoint place in {target.Name} at {place.Position} (from {from.Name}, 0x171E90 -> 0x1954A8)"); // Amedo 2026-12-06
    }

    // 2026-12-06
    private bool MoveToPlace(InstancePlace place, AgentLabAgent agent, WorldChunk target)
    {
        if (InstancesOf(target) is not { } home) return false; // Amedo
        agent.ApplyPlace_1954A8(place); // 2026-12-07
        var e = agent.Entity;
        if (!ReferenceEquals(e.Parent, home))
        {
            RememberHome(e); // Amedo
            e.Parent?.RemoveChild(e);
            home.AddChild(e);
        }
        agent.CanChangeChunk_23D060(target); // Amedo
        agent.Chunk = target;
        agent.LeaveGlobal();
        SnapDisplay(e);
        if (agent.OwnCharacter is { } c && target.Collision is { } collision) c.CollisionWorld = collision;
        return true;
    }
}
