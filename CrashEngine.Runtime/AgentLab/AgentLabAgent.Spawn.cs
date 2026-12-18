using System.Numerics;
using Twinsanity.TwinsanityInterchange.Implementations.Base;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.AgentLab;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Layout;
using TwinVec4 = Twinsanity.TwinsanityInterchange.Common.Vector4;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-27
public sealed partial class AgentLabAgent
{
    private AgentLabAgent? _spawnedBy;
    private bool _keepCached;

    public AgentLabAgent? SpawnedBy => _spawnedBy;

    internal int InstanceId_154 { get; set; } = -1; // Amedo

    private (string Chunk, uint Id)? _stateSlot16; // 2026-12-17

    // 2026-12-17
    internal (string Chunk, uint Id) StateSlot_16() => _stateSlot16 ?? (Streaming.StreamLink.Normalize(Chunk.Name), 0xFFFFu);

    internal void SetStateSlot_16(string chunk, uint slot) => _stateSlot16 = (chunk, slot); // 2026-12-17

    public static bool SelfRespawnInitialRotation { get; set; } = true; // Amedo 2026-09-29

    // 2026-12-18
    private void PlaceAngles(out int x, out int y, out int z)
    {
        var place = Place;
        place.SyncRotation();
        GameMath.AnglesOfRotation_18D740(PlaceTransform.AsQuaternion(place.Rotation), out x, out y, out z);
    }

    // 2026-12-18
    private void InitialAngles(out int x, out int y, out int z)
    {
        if (InformationPointer is { } information)
            GameMath.AnglesOfRotation_18D740(PlaceTransform.AsQuaternion(information.Rotation), out x, out y, out z);
        else GameMath.EulerAngles_185180(_initMatrix, out x, out y, out z); // Amedo
    }

    internal AgentLabAgent? CachedTemplate() => AwakeSlot11C(); // 2026-12-04

    private void CacheLinkedInstance()
    {
        if (_slot11C is null)
        {
            _slot11C    = TakeFirstLink();
            _keepCached = true;
        }
        if (CachedTemplate() is not { } template) return;
        template.NodeSleep_58(); // 2026-12-18
        template.Sleep_197508(); // 2026-12-18
        Trace($"cached template {template.Entity.Name}");
    }

    private void SpawnResidentAgent(PS2BehaviourCommand cmd)
    {
        var a = cmd.Arguments;
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        ulong x = Arg(7) | ((ulong)Arg(8) << 32);
        bool Bit(int b) => (x & (1UL << b)) != 0;

        AgentLabAgent? source = null;
        ushort objectId;
        if (Bit(36))
        {
            source   = this;
            objectId = (ushort)(Instance.ObjectId & 0x7FFF);
        }
        else if (Bit(40))
        {
            if (CachedTemplate() is not { } template) return;
            source   = template;
            var node = template.GetGameNode_192118(1) as AgentLabAgent ?? template; // 2026-12-19: its agent node (0x21F1C8); Amedo: itself without one
            objectId = (ushort)(node.Instance.ObjectId & 0x7FFF); // 2026-12-19
        }
        else objectId = (ushort)(Arg(6) & 0x7FFF);

        int ax = 0, ay = 0, az = 0; // 2026-12-18
        if (!Bit(35) || (x & 0x1F000000) == 0x2000000) PlaceAngles(out ax, out ay, out az); // 2026-12-18
        else
        {
            int mode = (int)((x >> 24) & 0x1F);
            if (mode == 1) InitialAngles(out ax, out ay, out az); // 2026-12-18
            else if (mode != 0) World.Unimplemented("spawn", mode, "rotation source space"); // Amedo: the original's angles are the stack's
        }
        int? subtype = Bit(47) ? RootController().ValueOf(Arg(5)) & 0xFF : null; // Amedo

        var offset = new Vector3(F(1), F(2), F(3));
        int joint = (int)((Arg(7) >> 16) & 0xFF);
        Vector3 position;
        if (Bit(31))
        {
            position = SyncedPlacePosition(); // 2026-12-18
            source   = null;
        }
        else if (joint != 0xFF)
        {
            if (HasExitNode_2952A0(joint)) GameMath.EulerAngles_185180(ExitAnchor_293B70(joint), out ax, out ay, out az); // 2026-12-18
            if (!JointPosition_22DA00(joint, out position, (x & 0x40000000) != 0 ? offset : null)) // 2026-12-18 (0x21F5F4)
                position = AnchorMatrix(joint).Translation; // Amedo
        }
        else
        {
            int key = Bit(34) ? RefFocusObject : Bit(33) ? RefFocusPosition : Bit(48) ? RefStored : (int)((Arg(6) >> 16) & 0xFF);
            int space = (int)((x >> 24) & 0x1F);
            position = SourcePosition(SourceNone, key, space, (x & 0x40000000) != 0 ? offset : null);
            if (SelfRespawnInitialRotation && Bit(36) && !Bit(35) && key == 0xFF && space == 1) // Amedo 2026-09-29
                InitialAngles(out ax, out ay, out az); // 2026-12-18
        }

        var spawned = Spawn(objectId, source, position, Matrix4x4.Identity, subtype, (ax, ay, az)); // 2026-12-18
        if (spawned is null)
        {
            if (Bit(32) && !Bit(31)) AddLink(null); // 2026-12-18
            return;
        }
        var spawnedNode = spawned.GetGameNode_192118(1) as AgentLabAgent ?? spawned; // 2026-12-19: its agent node (0x21F6D8); Amedo: itself without one
        if (Bit(39)) // 2026-12-17
        {
            string home = Streaming.StreamLink.Normalize(Chunk.Name);
            if ((spawned.Instance.Source.StateFlags & 0x40) != 0) World.NextPersistentFlagSlot_268060(home);
            spawnedNode._stateSlot16 = (home, StateSlot_16().Id); // 2026-12-19
        }

        if (Bit(31)) // Amedo
        {
            AttachmentsOf_196E20();
            if (joint != WholeBody) HangOnExitPoint_195C78(spawned, joint, 0, null, false);
            else AttachInstance_196220(spawned, 0, null);
            spawned.SetAttachedTo_28(this); // 2026-12-18
            SetAttachedTo_28(spawned); // 2026-12-18
        }
        if (Bit(32) && !Bit(31)) AddLink(spawned); // 2026-12-18
        if (Bit(41)) spawned.AddLink(this);
        ushort message = (ushort)(Arg(7) & 0xFFFF);
        if (message != 0xFFFF) spawned.Deliver(message, this); // Amedo 2026-10-05
        if (Bit(29)) spawned.AgentFlags &= ~(0x10u | 0x8u); // 2026-12-04

        if (Bit(37))
        {
            _focusObject      = spawned;
            _focusCamera      = false; // Amedo
            _hasFocusObject   = true;
            _hasFocusPosition = false;
        }
        if (Bit(38)) _slot11C = spawned;
        if (Bit(42)) spawned._slot118 = AwakeSlot118();
        if (Bit(43)) spawned._slot11C = CachedTemplate();
        if (Bit(44))
        {
            spawned._focusObject      = _focusObject;
            spawned._focusCamera      = _focusCamera; // Amedo
            spawned._focusPosition    = _focusPosition;
            spawned._hasFocusObject   = _hasFocusObject;
            spawned._hasFocusPosition = _hasFocusPosition;
        }
        if (Bit(45) && _hasStoredPosition) spawned.Store(_storedPosition);
        if (Bit(46) && GetGameNode_192118(6) is not null) // 2026-12-19: this one's attachments node (0x21FAC4)
        {
            spawned.AttachmentsOf_196E20(); // 2026-12-19
            LinkAllOf_195B90(spawned);
        }
        if (Bit(49)) spawned._busy = true;
        if (Bit(50)) spawned._busy = false;
        uint radius = Arg(6) >> 24;
        if (radius != 0) spawned.SetActivityRadius(radius);
        if (Bit(51) && spawned.TakesPackets) spawned.InheritKeys(this); // 2026-12-18
        if (Bit(52) && spawned.TakesPackets) spawned.InheritPaths(this); // 2026-12-18
        spawned.Rank_8C = Rank_8C; // 2026-12-18
        Trace($"spawned {spawned.Entity.Name} at {position}{(source is null ? "" : $" (copy of {source.Entity.Name})")}");
    }

    private AgentLabAgent? Spawn(ushort objectId, AgentLabAgent? source, Vector3 position, Matrix4x4 rotation, int? subtype) =>
        Spawn(objectId, source, position, rotation, subtype, null); // 2026-12-18

    private AgentLabAgent? Spawn(ushort objectId, AgentLabAgent? source, Vector3 position, Matrix4x4 rotation, int? subtype,
                                 (int X, int Y, int Z)? angles) // 2026-12-18
    {
        var inst = new PS2AnyInstance
        {
            Position              = new TwinVec4(position.X, position.Y, position.Z, 1f),
            ObjectId              = objectId,
            RefListIndex          = -1, // 2026-12-07
            OnSpawnHeaderScriptID = 0xFFFF,
        };
        if (source is not null)
        {
            var holder = source.RootController(); // 2026-12-18
            var s = holder.Instance.Source; // 2026-12-18
            // 2026-12-19: each count = the holder class's own (its vtable +0x4C / +0x54 / +0x5C, 0x25E5A4..0x25E5EC) + the extras
            // past it (ours: the rest of the instance's list)
            int flags = holder.HolderTaggedCount_13E630(), floats = holder.HolderFloatCount_13E638(), ints = holder.HolderIntCount_13E640();
            _ = holder.HolderClassId_13E648(); // 2026-12-19: the class id (+0x64), handed to the block (0x262608) only
            flags = Math.Max(flags, s.ParamList1.Count); // 2026-12-19
            floats = Math.Max(floats, s.ParamList2.Count); // 2026-12-19
            ints = Math.Max(ints, s.ParamList3.Count); // 2026-12-19
            inst.StateFlags            = s.StateFlags;
            inst.ParamList1            = Enumerable.Range(0, flags).Select(i => (uint)holder.AngleVariable_261778(i)).ToList(); // 2026-12-19
            inst.ParamList2            = Enumerable.Range(0, floats).Select(holder.FloatProp_2618B8).ToList(); // 2026-12-19
            inst.ParamList3            = Enumerable.Range(0, ints).Select(i => (uint)holder.ParamInt_2619D8(i)).ToList(); // 2026-12-19
        }
        else if (World.GameObject(objectId) is { } obj)
        {
            inst.StateFlags = (uint)obj.InstanceStateFlags;
            inst.ParamList1 = new List<uint>(obj.InstFlags);
            inst.ParamList2 = new List<float>(obj.InstFloats);
            inst.ParamList3 = new List<uint>(obj.InstIntegers);
        }
        else
        {
            World.Unimplemented("spawn", objectId, $"object 0x{objectId:X4} not resident");
            return null;
        }
        GiveFactorySubtype_261ED0(inst, subtype); // 2026-12-03

        var local = rotation;
        local.Translation = position;
        if (angles is { } an) // 2026-12-18
        {
            inst.RotationX = new() { Angle = (ushort)an.X, Fract = (ushort)(an.X >> 16) }; // 2026-12-18
            inst.RotationY = new() { Angle = (ushort)an.Y, Fract = (ushort)(an.Y >> 16) }; // 2026-12-18
            inst.RotationZ = new() { Angle = (ushort)an.Z, Fract = (ushort)(an.Z >> 16) }; // 2026-12-18
            local = CrashEngine.Importer.ChunkImporter.InstanceMatrix(inst); // 2026-12-18
        }
        var spawned = World.CreateSpawned(this, inst, local);
        if (spawned is null) return null;
        spawned._spawnedBy = this;
        World.SetSpawner_04(spawned, this); // 2026-12-17
        spawned.Begin();
        return spawned;
    }

    // 2026-12-03
    private static void GiveFactorySubtype_261ED0(PS2AnyInstance inst, int? subtype)
    {
        if (subtype is not { } st || st == 0xFF) return;
        if (inst.ParamList3.Count == 0) inst.ParamList3.Add(0);
        inst.ParamList3[0] = (uint)st;
    }

    private void InheritKeys(AgentLabAgent from)
    {
        _keys.Clear();
        _keys.AddRange(from._keys);
        _keyFirst   = from._keyFirst;
        _keyLast    = from._keyLast;
        _keyCurrent = from._keyCurrent;
        _endReached = from._endReached;
    }

    private float PlayerNearerAnotherKey()
    {
        if (PlayedSlot() is not { } player) return 0f; // 2026-12-17
        var p = SyncedPosition(player.Place);
        if (Key(_keyCurrent) is not { } current) return 0f;
        float best = GameMath.Ps2DistanceSq(current, p);
        for (int i = 0; i < _keys.Count; i++)
            if (i != _keyCurrent && GameMath.Ps2DistanceSq(_keys[i], p) < best) return 1f;
        return 0f;
    }
}
