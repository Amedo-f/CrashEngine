using System.Numerics;

namespace CrashEngine.Runtime.AgentLab;

// Amedo
public sealed partial class AgentLabAgent
{
    private bool _sleepHid;

    public bool Asleep => (AgentFlags & 1) != 0;
    public bool Global { get; private set; }
    public WorldChunk? ChunkA0 => Global ? null : Chunk;
    public InstancePlaces? Places => World.Places_13C.GetValueOrDefault(Instance);
    public InstancePlace? Information => World.Information_40.GetValueOrDefault(Instance);
    internal InstancePlace? InformationPointer => _comebackPlace ?? Information ?? _ownInformation; // 2026-12-04

    private InstancePlace? _ownInformation; // 2026-12-04
    private InstancePlace? _comebackPlace; // 2026-12-04

    // 2026-12-04
    private void SetOwner_23CFC0()
    {
        var information = new InstancePlace { Chunk = Chunk.Name }; // 2026-12-07
        Take_195278(information, OwnInformationStays ? 1u : 0u); // 2026-12-07
        _ownInformation = information; // 2026-12-07
    }

    internal bool OwnInformationStays { get; set; } = true; // 2026-12-04

    // 2026-12-04
    internal void MakeGlobal_198EA0(int way)
    {
        if (way < 2) ClearComebackPlacement_23CD30();
        Global = true;
        World.AddGlobal_198EA0(this);
    }

    // Amedo
    internal void Sleep_197508()
    {
        if (InstanceId_154 != -1) // Amedo 2026-11-21
        {
            DestroySelf();
            if (Cell.Chunk_A0 is { } home) AgentLabWorld.ChunkRemoveInstance_1ED0A8(home, Cell); // 2026-12-14
            return;
        }
        if (Cell.Chunk_A0 is { } chunk) AgentLabWorld.ChunkSleepInstance_1ED368(chunk, Cell); // 2026-12-14
        if (ChunkA0 is not null) HideAsleep(); // Amedo 2026-12-14
        AgentFlags |= 1;
        World.MarkOrderDirty();
    }

    // 2026-12-18
    internal void NodeSleep_58()
    {
        if (Pickup is { } pickup)
        {
            pickup.Sleep_11E648();
            return;
        }
        if (AgentLabWorld.ChangingChunk_309C53) return;
        if (Projectile is not null) ClearTrails();
        else ReleaseParts_23CF38();
    }

    // Amedo 2026-12-14
    private void HideAsleep()
    {
        if (Asleep || !Entity.Active) return;
        Entity.Active = false;
        _sleepHid = true;
    }

    // Amedo
    internal void Wake_1974C8()
    {
        if (Cell.Chunk_A0 is { } chunk) AgentLabWorld.ChunkWakeInstance_1F19F8(chunk, Cell); // 2026-12-14
        if (ChunkA0 is not null) ShowAwake(); // Amedo 2026-12-14
        AgentFlags &= ~1u;
        World.MarkOrderDirty();
    }

    // Amedo 2026-12-14
    private void ShowAwake()
    {
        if (!Asleep || !_sleepHid) return;
        Entity.Active = true;
        _sleepHid = false;
    }

    // Amedo
    internal void LeaveGlobal()
    {
        Global = false;
        ChunkAddInstance_1F1940(); // Amedo 2026-11-28
    }

    // Amedo
    internal void ReleaseParts_23CF38()
    {
        ClearTrails();
        ReleaseTrajectory_23DD80();
        ReleaseRigidBody_23DED8();
        ReleaseAttachments();
        DeleteLookAt_23DAE0();
        ReleasePerception_23DAA8();
        StopSound_23D4D8();
        PacketEnded_23D8B0(false); // 2026-12-18
    }

    // Amedo
    internal void Restart_22F5A8(Action<AgentLabAgent> apply_1954A8) // 2026-12-05
    {
        if (Pickup is { } pickup)
        {
            pickup.Restart_11E7E0(apply_1954A8, World.NowTicks); // 2026-12-15
            return; // 2026-12-05
        }
        if (Projectile is { } projectile) // 2026-12-13
        {
            projectile.Restart_11EE88(World.NowTicks);
            return;
        }
        _bossAim?.Reset_121880(); // Amedo
        ReleaseParts_23CF38(); // Amedo
        StopRunners_23E498();
        ObjectNodeReset_22F460();
        apply_1954A8(this); // 2026-12-05
        _initPosition = WorldPosition;
        _initMatrix   = LocalMatrix;
    }

    // Amedo
    private void ObjectNodeReset_22F460()
    {
        ResetRunners_23E370(); // 2026-12-03
        _motion.Reset_20E750(); // 2026-12-15
        if (HasWaypoints_124) ClearRoute_20EAD8(); // 2026-12-18 (0x22F494)
        PacketEnded_23D8B0(false); // 2026-12-18
        CharacterDisplacement = Vector3.Zero; // 2026-12-18
        _controller = null;
        ReleaseTrajectory_23DD80();
        ClearTrails();
        ReleaseRigidBody_23DED8();
        ReleaseAttachments();
        _slot118 = null;
        ReleasePerception_23DAA8();
        if (!_keepCached) _slot11C = null; // 2026-12-03
        _hasStoredPosition = false;
        ReleaseStoredPlace_23E028(); // 2026-12-14
        DeleteLookAt_23DAE0();
        ReleaseMotionBlock_23DDD0();
        Message = NoMessage;
        _messageSource = null;
        MessageTime = double.NegativeInfinity;
        AgentFlags &= ~0x100u;
        _countedValue174 = 0f; // 2026-12-03
        StopStoredSound_23DB30(); // Amedo 2026-12-03
    }

    // 2026-12-14
    private void ReleaseStoredPlace_23E028() => _storedPlace_F0 = null; // 2026-12-15

    // 2026-12-07
    internal InstancePlace PlaceOf_195398(WorldChunk chunk, uint flag)
    {
        var p = new InstancePlace { Chunk = chunk.Name };
        var place = Place;
        place.SyncRotation();
        p.Rotation = place.Rotation;
        place.SyncPosition();
        p.Position = place.Position;
        p.Flags = flag & 1;
        return p;
    }

    // 2026-12-07
    internal void Take_195278(InstancePlace p, uint flag)
    {
        var chunk = ChunkA0;
        var place = Place;
        place.SyncRotation();
        p.Rotation = place.Rotation;
        place.SyncPosition();
        p.Position = place.Position;
        if (chunk is not null) p.Chunk = chunk.Name;
        p.Flags = (p.Flags & ~1u) | (flag & 1);
    }

    // 2026-12-07
    internal void ApplyPlace_1954A8(InstancePlace placement)
    {
        var place = Place;
        place.SyncRotation();
        if (place.TurnTo(placement.Rotation)) MarkMoved_197048();
        place.SyncPosition();
        if (place.MoveTo(placement.Position)) MarkMoved_197048();
        ShowPlace(); // Amedo
    }

    // Amedo
    internal InstancePlaces MakeInstancePlaces_197E40(WorldChunk chunk)
    {
        if (Places is { } p) return p;
        p = InstancePlaces.Construct_198068(this, chunk);
        World.Places_13C[Instance] = p;
        return p;
    }

    // Amedo
    internal void SetInformation(InstancePlace p)
    {
        ClearComebackPlacement_23CD30(); // Amedo
        World.Information_40[Instance] = p;
        var m = p.Matrix; // Amedo 2026-12-07
        _initMatrix = m;
        if (Entity.Parent is { } parent && ChunkA0 is { } c && c.Name == p.Chunk)
            _initPosition = Vector3.Transform(m.Translation, parent.Transform.World);
    }

    private (Matrix4x4 OwnMatrix, Vector3 OwnPosition)? _comeback70; // Amedo

    // 2026-12-04
    internal void SetComebackPlacement_23CD80(InstancePlace place)
    {
        var m = place.Matrix;
        _comebackPlace = place.Copy();
        _comeback70 ??= (_initMatrix, _initPosition);
        _initMatrix = m;
        _initPosition = Entity.Parent is { } parent ? Vector3.Transform(m.Translation, parent.Transform.World) : m.Translation;
        if (Tracing) Trace($"comeback placement at {m.Translation} (0x23CD80)");
    }

    // Amedo
    internal void ClearComebackPlacement_23CD30()
    {
        _comebackPlace = null; // 2026-12-04
        if (_comeback70 is not { } kept) return;
        _comeback70 = null;
        _initMatrix = kept.OwnMatrix;
        _initPosition = kept.OwnPosition;
    }

    // Amedo
    internal void ChunkMakeGlobal_1F1B40()
    {
        if (Cell.Chunk_A0 is { } chunk)
        {
            AgentLabWorld.ChunkMakeGlobal_1F1B40(chunk, 0, 1, Cell); // 2026-12-14
            return;
        }
        if (!Asleep) Sleep_197508(); // Amedo
        if (_destroyed) return;
        Global = true;
        World.AddGlobal_198EA0(this);
    }

    // Amedo
    private bool PlacePlacesInChunk_1982C0(InstancePlaces places, WorldChunk? chunk) // 2026-12-17
    {
        if (places.KeepLoaded_197E98(World) == 0) return false;
        if (places.FindIn_1982C0(World, chunk) is not { } found) return false;
        var info = found.Copy();
        if (ReferenceEquals(ChunkA0, chunk)) Take_195278(info, 0);
        SetInformation(info);
        if (!ReferenceEquals(ChunkA0, chunk)) ChunkMakeGlobal_1F1B40();
        places.Chunk = info.Chunk;
        Trace($"placed in {chunk?.Name ?? "an unloaded chunk"} at {info.Position}{(Global ?" (global until the next frame)" : " (already there: its place is where it stands)")}");
        return true;
    }

    // Amedo
    internal bool ReleasePlaces_1981A8(InstancePlaces places)
    {
        if (places.KeepLoaded_197E98(World) == 0) return true;
        var chunk = ChunkA0;
        if (chunk is not null && places.DropInChunk_197FA0(World, chunk) == 0) return true;
        var info = places.Entries[0].Copy();
        SetInformation(info);
        if (chunk is null)
        {
            Sleep_197508();
            Global = true;
            World.AddGlobal_198EA0(this);
            return false;
        }
        ChunkMakeGlobal_1F1B40();
        places.Chunk = info.Chunk;
        return false;
    }

    // Amedo
    private void PlaceCharacterInChunk_122AF8(uint slot)
    {
        var who = slot == 6 ? null : World.PlayerSlot_570((int)slot);
        if (who?.Places is not { } places) return;
        who.PlacePlacesInChunk_1982C0(places, ChunkA0); // 2026-12-17
    }

    // Amedo
    private void SetCharacterHomeChunk_122B68()
    {
        int slot = (int)(World.Progression >> 8) & 0xF;
        var who = slot == 6 ? null : World.PlayerSlot_570(slot);
        if (who?.OwnCharacter is not { } c) return;
        c.HomeChunk_90 = who.ChunkA0;
        Trace($"home chunk of {who.Entity.Name} = {who.ChunkA0?.Name ?? "none"}");
    }

    // Amedo
    private float CharacterHasHomeChunk_12C898()
    {
        int slot = (int)(World.Progression >> 8) & 0xF;
        var who = slot == 6 ? null : World.PlayerSlot_570(slot);
        if (who?.OwnCharacter is not { } c) return 0f;
        return ReferenceEquals(c.HomeChunk_90, who.ChunkA0) ? 0f : 1f;
    }
}
