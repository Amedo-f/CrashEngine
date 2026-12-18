using System.Numerics;
using CrashEngine.Core;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-27
internal sealed class AkuMask
{
    private const float LengthEpsilon = 2.4999998e-09f; // 2026-12-14

    private readonly AgentLabAgent _owner;

    internal byte Kind_0; // 2026-12-14
    internal byte State_C; // 2026-12-14
    internal byte Flags_D; // 2026-12-14
    internal readonly ushort[] Ids_10 = new ushort[3]; // 2026-12-14
    internal readonly ushort[] Unused16 = new ushort[5]; // 2026-12-14
    internal readonly uint[] BoostTrail_20 = new uint[28]; // 2026-12-14
    internal readonly uint[] UnusedTrail_90 = new uint[28]; // 2026-12-14
    internal readonly uint[][] Trails_100 = Enumerable.Range(0, 12).Select(_ => new uint[28]).ToArray(); // 2026-12-14
    internal readonly int[] TrailSlots_640 = new int[4]; // 2026-12-14
    internal AgentLabAgent? Character_670; // 2026-12-14
    internal float Progress_674; // 2026-12-14
    internal float Distance_678; // 2026-12-14
    internal Vector4 Offset_680; // 2026-12-14
    internal Vector4 LeavePoint_690; // 2026-12-14
    internal Matrix4x4 ExitPoint_6A0; // 2026-12-14

    public int State => State_C; // Amedo 2026-12-14

    public AkuMask(AgentLabAgent owner) => _owner = owner;

    // 2026-12-18
    internal void Stop_121A58()
    {
        if ((_owner.AgentFlags & 4) != 0) return;
        if (Character_670 is { HasLinkList: true } character) character.UnlinkInstance_196520(_owner, true); // 2026-12-18: only with its attachments node (GetGameNode kind 6, 0x121A98)
        _owner.Sleep_197508();
    }

    private AgentLabWorld World => _owner.World;

    // 2026-12-14
    internal AkuMask Construct_116D48(uint kind)
    {
        Kind_0 = (byte)kind;
        AgentLabAgent.ConstructTrailArguments_2348D0(BoostTrail_20);
        AgentLabAgent.ConstructTrailArguments_2348D0(UnusedTrail_90);
        foreach (var trail in Trails_100) AgentLabAgent.ConstructTrailArguments_2348D0(trail);
        State_C = 0;
        for (int i = 0; i < Ids_10.Length; i++) Ids_10[i] = 0xFFFF;
        Flags_D &= 0x03;
        for (int i = 0; i < TrailSlots_640.Length; i++) TrailSlots_640[i] = -1;
        return this;
    }

    // 2026-12-14
    internal void Start_1219C8()
    {
        Hide_1219F8();
        FindCharacter_116E70();
        State_C = 0;
    }

    private bool _trailBeforeCutscene; // Amedo 2026-11-21

    // 2026-12-14
    internal void Frame_117070()
    {
        if (World.CutsceneActive)
        {
            if ((Flags_D & 0x40) == 0)
            {
                Flags_D = (byte)((Flags_D & 0x7F) | (Character_670?.Rendered == true ? 0x80 : 0)); // Amedo 2026-12-14
                _trailBeforeCutscene = _owner.HasTrails; // Amedo 2026-11-21
                Hide_1219F8();
                Flags_D |= 0x40;
            }
        }
        else if ((Flags_D & 0x40) != 0)
        {
            if (State_C != 0) _owner.SetRendered(true);
            if (_trailBeforeCutscene && State_C == 4 && !_owner.HasTrails) _owner.AddTrailRecord(BoostTrail_20, 0); // Amedo 2026-11-21
            _trailBeforeCutscene = false; // Amedo 2026-11-21
            Flags_D &= 0x3F;
        }
        switch (State_C)
        {
            case 0: StepInactive_121AE8(); break;
            case 1: StepArriving_117488(); break;
            case 2: StepLeaving_118958(); break;
            case 3: StepGotMask_118310(); break;
            case 4: StepGotBoostedMask_118D78(); break;
            case 5: StepInvincible_117AD8(); break;
        }
    }

    // 2026-12-14
    internal void FindCharacter_116E70()
    {
        Character_670 = _owner.SpawnedBy;
        if (Character_670 is null) return; // Amedo 2026-12-14
        switch (Character_670.ParamInt_2619D8(0))
        {
            case 1:
            case 3:
            case 5:
                Flags_D |= 0x01;
                break;
            case 4:
                break;
            default:
                Flags_D &= 0xFE;
                break;
        }
    }

    // 2026-12-14
    internal void Hide_1219F8()
    {
        _owner.ClearTrails();
        _owner.ClearAgentFlags(0x8);
        _owner.SetRendered(false);
    }

    // 2026-12-14
    private bool IsPlayer => ReferenceEquals(Character_670, World.Player);

    // 2026-12-14
    private uint PlayerHitPoints() => (uint)(World.PlayerCharacter?.HitPoints ?? 0); // Amedo 2026-12-14

    // 2026-12-14
    private bool PlayerInvincible() => World.PlayerCharacter?.Invincible == true; // Amedo 2026-12-14

    // 2026-12-14
    private float SecondsOf() => Ps2Mul((int)_owner.ContextClock_197618().Advance_08, World.Clocks.SecondsPerClockUnit_3097E0);

    // 2026-12-14
    private static float Ease(float s) => Ps2Sub(Ps2Mul(s, Ps2Mul(s, 3f)), Ps2Mul(Ps2Mul(Ps2Add(s, s), s), s));

    // 2026-12-14
    private Vector4 MaskPosition()
    {
        var place = _owner.Place;
        place.SyncPosition();
        return place.Position;
    }

    // 2026-12-14
    private void MoveMaskTo(Vector4 to)
    {
        var place = _owner.Place;
        place.SyncPosition();
        if (place.MoveTo(to)) _owner.PlaceMoved();
    }

    // 2026-12-14
    private void TurnMaskTo(Vector4 rotation)
    {
        var place = _owner.Place;
        place.SyncRotation();
        if (place.TurnTo(rotation)) _owner.PlaceMoved();
    }

    // 2026-12-14
    private Vector4 CharacterRotation()
    {
        var place = Character_670!.Place;
        place.SyncRotation();
        return place.Rotation;
    }

    // 2026-12-14
    private static Vector4 Way(Vector4 position, Vector4 target, float along)
    {
        float x = Ps2Sub(position.X, target.X), y = Ps2Sub(position.Y, target.Y), z = Ps2Sub(position.Z, target.Z);
        float inverse = InvLength_11C030(LengthEpsilon, x, y, z);
        return new Vector4(Ps2Add(Ps2Mul(Ps2Mul(x, inverse), along), target.X), Ps2Add(Ps2Mul(Ps2Mul(y, inverse), along), target.Y),
                           Ps2Add(Ps2Mul(Ps2Mul(z, inverse), along), target.Z), position.W);
    }

    // 2026-12-14
    private static float DistanceBetween(Vector4 a, Vector4 b)
    {
        float x = Ps2Sub(a.X, b.X), y = Ps2Sub(a.Y, b.Y), z = Ps2Sub(a.Z, b.Z);
        return Ps2Sqrt(Ps2Add(Ps2Add(Ps2Mul(x, x), Ps2Mul(y, y)), Ps2Mul(z, z)));
    }

    // 2026-12-14
    private Vector4 FollowPoint()
    {
        var place = Character_670!.Place;
        place.RotateAndTranslate_18AFA8();
        return Transform_18E4F0(place.Matrix, Offset_680);
    }

    // 2026-12-14
    private void StepInactive_121AE8()
    {
        if (!IsPlayer)
        {
            _owner.SetRendered(false);
            return;
        }
        uint hitPoints = PlayerHitPoints();
        if (hitPoints >= 2 && hitPoints <= 4) Arrive_117268();
    }

    // 2026-12-14
    private void StepArriving_117488()
    {
        if (!IsPlayer)
        {
            Hide_1219F8();
            State_C = 0;
            return;
        }
        var target = FollowPoint();
        var position = MaskPosition();
        Progress_674 = Ps2Add(Progress_674, Ps2Mul(SecondsOf(), 4f));
        if (1f <= Progress_674)
        {
            Arrived_121B80();
            return;
        }
        float along = Ps2Mul(Distance_678, Ease(Ps2Add(Ps2Mul(Progress_674, 0.5f), 0.5f)));
        MoveMaskTo(Way(position, target, along));
        TurnMaskTo(CharacterRotation());
    }

    // 2026-12-14
    private void StepLeaving_118958()
    {
        if (!IsPlayer)
        {
            Hide_1219F8();
            State_C = 0;
            return;
        }
        var target = LeavePoint_690;
        var position = MaskPosition();
        Progress_674 = Ps2Add(Progress_674, SecondsOf());
        if (1f <= Progress_674)
        {
            Hide_1219F8();
            State_C = 0;
            return;
        }
        float along = Ps2Mul(Distance_678, Ps2Sub(1f, Ease(Ps2Mul(Progress_674, 0.5f))));
        MoveMaskTo(Way(position, target, along));
        TurnMaskTo(CharacterRotation());
    }

    // 2026-12-14
    private void StepGotMask_118310()
    {
        if (!IsPlayer)
        {
            Hide_1219F8();
            State_C = 0;
            return;
        }
        uint hitPoints = PlayerHitPoints();
        if (hitPoints < 2) Leave_118828();
        else if (hitPoints < 3) Follow_1183D8();
        else Boost_121BD0();
    }

    // 2026-12-14
    private void StepGotBoostedMask_118D78()
    {
        if (!IsPlayer)
        {
            Hide_1219F8();
            State_C = 0;
            return;
        }
        if (PlayerHitPoints() < 3) Unboost_121C50();
        else if (PlayerInvincible()) BecomeInvincible_1178E8();
        else Follow_1183D8();
    }

    private object? _faceChunk; // Amedo 2026-10-04
    private bool _fxLost; // Amedo 2026-10-04

    // 2026-12-14
    private void StepInvincible_117AD8()
    {
        if (!IsPlayer)
        {
            Hide_1219F8();
            State_C = 0;
            return;
        }
        if (PlayerHitPoints() < 2)
        {
            Leave_118828();
            return;
        }
        if (!PlayerInvincible())
        {
            EndInvincibility_1181D8();
            return;
        }
        var character = Character_670!;
        ExitPoint_6A0 = character.ExitAnchor_293B70(1);
        float sx = Ps2Mul(ExitPoint_6A0.M31, 0.1f), sy = Ps2Sub(Ps2Mul(ExitPoint_6A0.M32, 0.1f), 0.2f), sz = Ps2Mul(ExitPoint_6A0.M33, 0.1f);
        ExitPoint_6A0.M41 = Ps2Add(ExitPoint_6A0.M41, sx);
        ExitPoint_6A0.M42 = Ps2Add(ExitPoint_6A0.M42, sy);
        ExitPoint_6A0.M43 = Ps2Add(ExitPoint_6A0.M43, sz);
        var at = new Vector4(ExitPoint_6A0.M41, ExitPoint_6A0.M42, ExitPoint_6A0.M43, ExitPoint_6A0.M44);
        var position = MaskPosition();
        if (!ReferenceEquals(_faceChunk, character.Chunk)) // Amedo 2026-10-04
        {
            _faceChunk = character.Chunk;
            if (!World.ClassicAku)
            {
                StopFaceFx();
                _fxLost = true;
            }
        }
        for (int i = 0; i < 3 && !_fxLost; i++) TrailSlots_640[i] = UpdateTrail_23E8F8(Trails_100[i], TrailSlots_640[i]); // Amedo 2026-10-04
        _owner.SetRendered(character.Rendered);
        if ((Flags_D & 0x02) != 0)
        {
            World.PlayerCharacter?.Bones.SetNose_15F388(0.5f);
            return;
        }
        Progress_674 = Ps2Add(Progress_674, Ps2Mul(SecondsOf(), 8f));
        float along = Ps2Mul(Distance_678, Ease(Ps2Add(Ps2Mul(Progress_674, 0.5f), 0.5f)));
        MoveMaskTo(Way(position, at, along));
        TurnMaskTo(PlaceTransform.AsVector(MatrixToQuat_186900(ExitPoint_6A0)));
        if (1f <= Progress_674)
        {
            MoveMaskTo(at);
            Flags_D |= 0x02;
            character.AttachAtExit_195C78(_owner, 1);
        }
    }

    // 2026-12-14
    private int UpdateTrail_23E8F8(uint[] trail, int emitter) =>
        _owner.UpdateEmitter_23E8F8((ushort)(trail[3] & 0xFFFF), (int)((trail[8] >> 16) & 0xFF), Character_670!, emitter);

    // Amedo 2026-10-04
    private void StopFaceFx()
    {
        for (int i = 0; i < 3; i++) TrailSlots_640[i] = _owner.StopEmitter_23EB00(TrailSlots_640[i]);
    }

    // 2026-12-14
    private void Arrive_117268()
    {
        Offset_680 = new Vector4(0.7f, 2f, 0f, 1f);
        Progress_674 = 0f;
        var characterPlace = Character_670!.Place;
        characterPlace.SyncPosition();
        var at = characterPlace.Position;
        var from = at;
        from.Y = Ps2Add(from.Y, 20f);
        from.Z = Ps2Add(from.Z, 3f);
        MoveMaskTo(from);
        Distance_678 = DistanceBetween(from, at);
        _owner.SetRendered(true);
        State_C = 1;
    }

    // 2026-12-14
    private void Arrived_121B80()
    {
        State_C = 3;
        _owner.PlaySlot(0, 0f, true);
        _owner.PlaySoundSlot(0);
    }

    // 2026-12-14
    private void Leave_118828()
    {
        Progress_674 = 0f;
        var characterPlace = Character_670!.Place;
        characterPlace.SyncPosition();
        var at = characterPlace.Position;
        LeavePoint_690 = at;
        LeavePoint_690.Y = Ps2Add(LeavePoint_690.Y, 20f);
        LeavePoint_690.Z = Ps2Add(LeavePoint_690.Z, 3f);
        State_C = 2;
        Distance_678 = DistanceBetween(at, LeavePoint_690);
        _owner.PlaySlot(2, 0f, false);
        _owner.PlaySoundSlot(1);
        _owner.ClearTrails();
    }

    // 2026-12-14
    private void Boost_121BD0()
    {
        State_C = 4;
        _owner.PlaySlot(1, 0f, true);
        _owner.PlaySoundSlot(2);
        _owner.ClearTrails();
        _owner.AddTrailRecord(BoostTrail_20, 0);
    }

    // 2026-12-14
    private void Unboost_121C50()
    {
        State_C = 3;
        _owner.PlaySlot(0, 0f, true);
        _owner.PlaySoundSlot(3);
        _owner.ClearTrails();
    }

    // 2026-12-14
    private void BecomeInvincible_1178E8()
    {
        State_C = 5;
        _owner.ClearTrails();
        _owner.PlaySoundSlot(4);
        _owner.PlaySlot(2, 0f, true);
        Flags_D &= 0xFD;
        Progress_674 = 0f;
        var character = Character_670!;
        ExitPoint_6A0 = character.ExitAnchor_293B70(1);
        float sx = Ps2Mul(ExitPoint_6A0.M31, 0.15f), sy = Ps2Mul(ExitPoint_6A0.M32, 0.15f), sz = Ps2Mul(ExitPoint_6A0.M33, 0.15f);
        ExitPoint_6A0.M41 = Ps2Add(ExitPoint_6A0.M41, sx);
        ExitPoint_6A0.M42 = Ps2Add(ExitPoint_6A0.M42, sy);
        ExitPoint_6A0.M43 = Ps2Add(ExitPoint_6A0.M43, sz);
        var at = new Vector4(ExitPoint_6A0.M41, ExitPoint_6A0.M42, ExitPoint_6A0.M43, ExitPoint_6A0.M44);
        Distance_678 = DistanceBetween(MaskPosition(), at);
        _faceChunk = character.Chunk; // Amedo 2026-10-04
        _fxLost = false; // Amedo 2026-10-04
    }

    // 2026-12-14
    private void EndInvincibility_1181D8()
    {
        State_C = 4;
        _owner.SetRendered(true);
        for (int i = 0; i < 3; i++) TrailSlots_640[i] = _owner.StopEmitter_23EB00(TrailSlots_640[i]);
        Character_670?.DetachExitPoint_1965F8(1, keepLink: true); // Amedo
        _owner.PlaySoundSlot(6);
        _owner.PlaySlot(1, 0f, true);
        Character_670?.ClearTrails();
        _owner.ClearTrails();
        _owner.AddTrailRecord(BoostTrail_20, 0);
    }

    // 2026-12-14
    private void Follow_1183D8()
    {
        float seconds = SecondsOf();
        var position = MaskPosition();
        Vector4 target;
        if (World.PlayerCharacter?.Vehicle is not null) // Amedo 2026-09-29
        {
            var cell = Character_670!.Cell;
            Vector3 min = cell.BoxMin_40, max = cell.BoxMax_50;
            target = new Vector4(Ps2Add(Ps2Add(Ps2Mul(Ps2Sub(max.X, min.X), 0.5f), min.X), Offset_680.X),
                                 Ps2Add(Ps2Add(Ps2Mul(Ps2Sub(max.Y, min.Y), 0.5f), min.Y), Offset_680.Y),
                                 Ps2Add(Ps2Add(Ps2Mul(Ps2Sub(max.Z, min.Z), 0.5f), min.Z), Offset_680.Z), 1f);
            _owner.SteerTowards_22CD68(new Vector3(target.X, target.Y, target.Z), Ps2Mul(seconds, 8f), 0f, 90f);
        }
        else
        {
            target = FollowPoint();
            TurnMaskTo(CharacterRotation());
        }
        float share = Ps2Mul(seconds, 4f);
        var move = new Vector4(Ps2Mul(Ps2Sub(target.X, position.X), share), Ps2Mul(Ps2Sub(target.Y, position.Y), share),
                               Ps2Mul(Ps2Sub(target.Z, position.Z), share), target.W);
        if (_owner.Place.MoveBy(move)) _owner.PlaceMoved();
    }

    // 2026-12-14
    internal void SetIdHalf(int at, ushort id)
    {
        if (at < 3) Ids_10[at] = id;
        else if (at < 8) Unused16[at - 3] = id;
        else
        {
            int word = (at - 8) >> 1, shift = ((at - 8) & 1) * 16;
            BoostTrail_20[word] = (BoostTrail_20[word] & ~(0xFFFFu << shift)) | ((uint)id << shift);
        }
    }
}
