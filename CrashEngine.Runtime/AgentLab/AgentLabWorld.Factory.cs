using CrashEngine.Core;
using CrashEngine.Importer;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code;

namespace CrashEngine.Runtime.AgentLab;

// 2026-12-12
public sealed partial class AgentLabWorld
{
    private const int Characters_80 = 6;

    // 2026-12-12
    private readonly AgentLabAgent?[] _characters_80 = new AgentLabAgent?[Characters_80];

    // 2026-12-12
    public AgentLabAgent? PlayerSlot_570(int n)
    {
        if ((uint)n >= Characters_80) return null;
        return _characters_80[n] is { Destroyed: false, Released: false } kept ? kept : null;
    }

    // 2026-12-17
    public AgentLabAgent? PlayedSlot()
    {
        int slot = (int)(Progression >> 8) & 0xF;
        return slot == 6 ? null : PlayerSlot_570(slot);
    }

    // Amedo 2026-12-12
    private void ForgetCharacter_80(AgentLabAgent agent)
    {
        for (int i = 0; i < Characters_80; i++)
            if (ReferenceEquals(_characters_80[i], agent)) _characters_80[i] = null;
    }

    // Amedo 2026-12-12
    internal AgentLabAgent? StandIn_12DF70(Entity standIn, InstanceData data, PS2AnyObject? gameObject, WorldChunk chunk, bool fromLayout)
    {
        if (gameObject is null || (int)gameObject.Type != 0) return null;
        int character = AgentLabAgent.ParamInt_2619D8(data, gameObject, 0);
        var kept = PlayerSlot_570(character);
        if (kept?.ChunkA0 is null || kept.Places is not { } places) return null;
        if (fromLayout) RegisterStandIn_265F88(data.Section, data.Source.GetID(), kept); // 2026-12-07
        places.Add_198130(this, AgentLabAgent.InstanceRecordPlace_25D828(standIn, data), chunk); // 2026-12-07
        Log?.Invoke($"[stream] {chunk.Name}: {standIn.Name} is a place of {kept.Entity.Name} ({places.Entries.Count} place(s): {string.Join(", ", places.Entries.Select(p => p.Chunk))}); not created (character slot {character} already alive)");
        return kept;
    }

    // 2026-12-12
    internal void GameFactoryStandIn_12DF70(AgentLabAgent context, WorldChunk chunk)
    {
        if (context.GameObject is not { } gameObject) return; // Amedo
        if ((int)gameObject.Type == 0)
        {
            context.OwnInformationStays = false;
            int character = context.ParamInt_2619D8(0);
            var kept = PlayerSlot_570(character);
            if (kept?.ChunkA0 is null)
            {
                kept = context;
                if ((uint)character < Characters_80) _characters_80[character] = context; // Amedo
            }
            kept.MakeInstancePlaces_197E40(chunk);
            kept.ControlsNode_17B130 = true;
        }
        else if ((int)gameObject.Type is 2 or 4 or 6)
        {
            context.Cell.Collision_10.Bits_20 |= InstanceHulls.StopsBodies;
        }
        context.Cell.Collision_10.MarkThinAndCopySurfaces_1EAF10();
    }
}
