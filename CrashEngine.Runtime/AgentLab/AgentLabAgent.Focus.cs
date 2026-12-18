using System.Numerics;
using Twinsanity.TwinsanityInterchange.Enumerations;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.AgentLab;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Layout;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-27
public sealed partial class AgentLabAgent
{
    private const int SourceNone = 0xFF;
    private const int RefPlayer = 0xF2;
    private const int RefStored = 0xF6;
    private const int RefSlot11C = 0xF7;
    private const int RefSlot118 = 0xF8;
    private const int RefRouteNode = 0xFA;
    private const int RefFocusObject = 0xFB;
    private const int RefFocusPosition = 0xFC;
    private const int RefNextKey = 0xFD;
    private const int RefCurrentKey = 0xFE;

    private AgentLabAgent? _focusObject;
    private Vector3 _focusPosition;
    private bool _hasFocusObject;
    private bool _focusCamera; // Amedo
    private bool _hasFocusPosition;
    private Vector3 _storedPosition;
    private bool _hasStoredPosition;
    private AgentLabAgent? _slot118;
    private AgentLabAgent? _slot11C;
    private AgentLabAgent? _messageSource;
    private AgentLabAgent? _controller;

    private readonly List<Vector3> _keys = new();
    private int _keyCurrent;
    private int _keyFirst;
    private int _keyLast;
    private bool _endReached;

    public Vector3 GamePosition => GameMatrix.Translation; // Amedo 2026-12-07

    public AgentLabAgent? FocusObject
    {
        get
        {
            if (!_hasFocusObject || _focusObject is null) return null;
            if (!_focusObject.Destroyed && !_focusObject.Asleep) return _focusObject; // 2026-12-04
            _hasFocusObject = _hasFocusPosition = false;
            _focusObject = null;
            return null;
        }
    }

    // 2026-12-15
    internal AgentLabAgent? NodeFocus_1098B8(AgentLabAgent self) =>
        Pickup is { } pickup ? pickup.NodeFocus_1098B8(self) : !_hasFocusObject || _focusObject is null ? self : FocusObject;

    // Amedo 2026-12-11
    internal void SetEventFocus(AgentLabAgent? originator)
    {
        _focusObject = originator;
        if (originator is not null) _hasFocusObject = true;
        _hasFocusPosition = false;
    }

    public Vector3? FocusPosition => _hasFocusPosition ? _focusPosition : null;
    public Vector3? StoredPosition => _hasStoredPosition ? _storedPosition : null;
    public IReadOnlyList<Vector3> Keys => _keys;
    public int CurrentKey => _keyCurrent;

    // Amedo
    private bool FocusIsCamera => _hasFocusObject && _focusCamera && _focusObject is null;

    // Amedo
    private Vector3? FocusObjectPosition => FocusIsCamera ? World.CameraObjectPosition?.Invoke() : FocusObject?.GamePosition;

    // Amedo
    private void FocusOnCamera_120068()
    {
        bool has = World.CameraObjectPosition?.Invoke() is not null;
        _focusObject = null;
        _focusCamera = has;
        if (has) _hasFocusObject = true;
        _hasFocusPosition = false;
    }

    private void FocusOn(AgentLabAgent target)
    {
        _focusCamera      = false; // Amedo
        _focusObject      = target;
        _hasFocusObject   = true;
        _hasFocusPosition = false;
    }

    private void FocusAt(Vector3 position)
    {
        _focusPosition    = position;
        _hasFocusPosition = true;
        _hasFocusObject   = false;
    }

    // 2026-12-09
    private void SetFocusToPlayer_1211F8()
    {
        int slot = World.Progress.Character;
        if (slot == 6 || World.PlayerSlot_570(slot) is not { } played) return;
        FocusOn(played);
    }

    // 2026-12-09
    private void SetFocusPositionToPlayer_1212D0()
    {
        if (World.Player is not { } player) return;
        if (!TakesPackets) return;
        Store(player.SyncedPlacePosition()); // 2026-12-18
    }

    // 2026-12-09
    private void SetFocusToGameActor_121428(uint character)
    {
        if (!TakesPackets) return;
        int slot = (int)(character & 0xFF);
        if (slot == 6 || World.PlayerSlot_570(slot) is not { } actor) return;
        FocusOn(actor);
    }

    // Amedo
    private void FocusBesidePlayer_213970(float distance)
    {
        if (World.Player is not { } player) return;
        var me = SyncedPlacePosition(); // 2026-12-18
        var p = player.SyncedPlacePosition(); // 2026-12-18
        var playerPlace = player.Place; // 2026-12-18
        playerPlace.RotateAndTranslate_18AFA8(); // 2026-12-18
        var pm = playerPlace.Matrix; // 2026-12-18
        var n = new Vector3(GameMath.Ps2Sub(me.X, p.X), 0f, GameMath.Ps2Sub(me.Z, p.Z)); // 2026-12-18
        n = GameMath.Ps2Mul(n, GameMath.InverseLength(n)); // 2026-12-18
        float side = GameMath.Ps2Dot(new Vector3(pm.M11, pm.M12, pm.M13), n); // 2026-12-18
        var c = new Vector3(GameMath.Ps2Sub(GameMath.Ps2Mul(1f, n.Z), GameMath.Ps2Mul(0f, n.Y)), GameMath.Ps2Sub(GameMath.Ps2Mul(0f, n.X), GameMath.Ps2Mul(0f, n.Z)), GameMath.Ps2Sub(GameMath.Ps2Mul(0f, n.Y), GameMath.Ps2Mul(1f, n.X))); // 2026-12-18
        c = GameMath.Ps2Mul(c, side < 0f ? -distance : distance); // 2026-12-18
        FocusAt(GameMath.Ps2Add(c, me)); // 2026-12-18
    }

    private void Store(Vector3 position)
    {
        _storedPosition    = position;
        _hasStoredPosition = true;
    }

    internal void ForgetReleased()
    {
        if (_messageSource is { Released: true }) _messageSource = null;
        if (_slot118 is { Released: true }) _slot118 = null;
        if (_slot11C is { Released: true }) _slot11C = null;
        if (_controller is { Released: true }) _controller = null;
        if (Requester is { Released: true }) Requester = null;
        if (_lookAt is { Last.Released: true }) _lookAt.Last = null; // Amedo 2026-12-06
        if (_focusObject is { Released: true })
        {
            _focusObject = null;
            _hasFocusObject = _hasFocusPosition = false;
        }
    }

    // 2026-12-14
    private bool FocusOf(out Vector3 way, out AgentLabAgent? instance)
    {
        instance = null;
        way = default;
        if (_hasFocusObject)
        {
            if (FocusIsCamera && World.CameraObjectPosition?.Invoke() is { } camera)
            {
                way = camera;
                return true;
            }
            if (FocusObjectAwake_88() is not { } focus) return false;
            instance = focus;
            way = focus.SyncedPlacePosition();
            return true;
        }
        if (!_hasFocusPosition) return false;
        way = _focusPosition;
        return true;
    }

    // 2026-12-13
    private Matrix4x4 MatrixFacingFrom_22DB40(AgentLabAgent other)
    {
        var theirs = other.Place;
        theirs.SyncPosition();
        var mine = Place;
        mine.SyncPosition();
        float x = GameMath.Ps2Sub(theirs.Position.X, mine.Position.X);
        float y = GameMath.Ps2Sub(theirs.Position.Y, mine.Position.Y);
        float z = GameMath.Ps2Sub(theirs.Position.Z, mine.Position.Z);
        float k = GameMath.InvLength_11C030(2.4999998e-09f, x, y, z);
        return GameMath.Along_185A40(new Vector3(GameMath.Ps2Mul(x, k), GameMath.Ps2Mul(y, k), GameMath.Ps2Mul(z, k)));
    }

    // 2026-12-18
    private void FaceTowardsCamera_10FC18()
    {
        if (World.CameraObjectMatrix?.Invoke() is not { } cam) return;
        var mine = PlaceMatrix_18AFA8();
        float dx = GameMath.Ps2Sub(cam.M41, mine.M41), dz = GameMath.Ps2Sub(cam.M43, mine.M43);
        if (MathF.Abs(dx) <= 5e-05f && MathF.Abs(dz) <= 5e-05f) return;
        float k = GameMath.InvLength_11C030(2.4999998e-09f, dx, 0f, dz);
        dx = GameMath.Ps2Mul(dx, k);
        float dy = GameMath.Ps2Mul(0f, k);
        dz = GameMath.Ps2Mul(dz, k);
        const float ux = 0f, uy = 1f, uz = 0f;
        var facing = new Matrix4x4(
            GameMath.Ps2Sub(GameMath.Ps2Mul(dy, uz), GameMath.Ps2Mul(dz, uy)), GameMath.Ps2Sub(GameMath.Ps2Mul(dz, ux), GameMath.Ps2Mul(dx, uz)), GameMath.Ps2Sub(GameMath.Ps2Mul(dx, uy), GameMath.Ps2Mul(dy, ux)), 0f,
            ux, uy, uz, 0f,
            dx, dy, dz, 0f,
            mine.M41, mine.M42, mine.M43, 1f);
        if (Place.SetPlaceMatrix_18AF40(facing) != 0) PlaceMoved();
    }

    private static AgentLabAgent? Alive(ref AgentLabAgent? slot)
    {
        if (slot is { Destroyed: true }) slot = null;
        return slot;
    }

    // 2026-12-04
    private AgentLabAgent? AwakeSlot118()
    {
        if (_slot118 is { } held && (held.Destroyed || held.Asleep)) _slot118 = null;
        return _slot118;
    }

    // 2026-12-04
    private AgentLabAgent? AwakeSlot11C()
    {
        if (_slot11C is { } held && (held.Destroyed || held.Asleep) && !_keepCached) _slot11C = null;
        return _slot11C;
    }

    private AgentLabAgent? Participant(int index) => index < Participants.Count ? Participants[index] : null;

    private void LoadKeys()
    {
        _keys.Clear();
        var sec = World.LayoutItems(Instance.Section, Constants.LAYOUT_POSITIONS_SECTION);
        if (sec is not null)
            foreach (var id in Instance.Source.Positions)
                if (sec.ContainsItem(id) && sec.GetItem<PS2AnyPosition>(id) is { } p)
                    _keys.Add(new Vector3(p.Position.X, p.Position.Y, p.Position.Z));
        _keyCurrent    = 0;
        _keyFirst      = 0;
        _keyLast       = Math.Max(0, _keys.Count - 1);
        _endReached    = false;
    }

    private void NextKey()
    {
        _keyCurrent = (_keyCurrent + 1) & 0xFF; // 2026-12-14
        if (_keyLast >= _keyCurrent) return;
        _endReached = true;
        _keyCurrent    = _keyFirst;
    }

    private Vector3? Key(int index) => index >= 0 && index < _keys.Count ? _keys[index] : null;

    // Amedo 2026-10-01
    private bool AtLastKey_22A658
    {
        get
        {
            var owner = _controller ?? this;
            return owner._keyCurrent != 0xFF && owner._keyCurrent >= owner._keys.Count - 1;
        }
    }

    private int RandomBelow(int n) => World.Rng.GetRandom_18C018(n); // Amedo

    private void PrevKey()
    {
        _keyCurrent = (_keyCurrent - 1) & 0xFF;
        if (_keyCurrent != 0xFF) return;
        _endReached = true;
        _keyCurrent = _keyLast;
    }

    private void SetKey(PS2BehaviourCommand cmd)
    {
        uint w = cmd.Arguments.Count > 0 ? cmd.Arguments[0] : 0u;
        if (World.KeyRangeFromZero_219890.Contains(cmd)) w &= ~0xFF00u; // 2026-12-04
        var owner = _controller ?? this;
        int count = owner._keys.Count;
        int key = (int)(w & 0xFF), lo = (int)((w >> 8) & 0xFF), hi = (int)((w >> 16) & 0xFF);
        int pick;
        if (key != SourceNone) pick = key;
        else if ((w & 0x08000000) != 0 && !(lo == 0xFF && hi == 0xFF))
        {
            if (lo == 0xFF) pick = RandomBelow(hi);
            else
            {
                int top = count - 1 < hi ? count - 1 : hi;
                pick = 0;
                if (count >= 2)
                    for (int tries = 0; tries < 64; tries++)
                    {
                        pick = lo + RandomBelow(top - lo + 1);
                        if ((w & 0x02000000) == 0 || pick != owner._keyCurrent) break;
                    }
            }
        }
        else if ((w & 0x04000000) != 0)
        {
            if (lo == 0xFF)
            {
                lo = 0;
                World.KeyRangeFromZero_219890.Add(cmd); // 2026-12-04
            }
            var here = SyncedPlacePosition(); // 2026-12-18
            float best = 1e8f;
            pick = 0;
            for (int i = lo; i < count && i < hi; i++)
            {
                float d = GameMath.Ps2DistanceSq(here, owner._keys[i]); // 2026-12-18
                if (d < best) { best = d; pick = i; }
            }
        }
        else if ((w & 0x10000000) != 0)
        {
            owner._endReached = false;
            owner._keyCurrent = (count - 1) & 0xFF;
            return;
        }
        else return;
        owner._endReached = pick == count;
        owner._keyCurrent = (pick < count ? pick : pick - count) & 0xFF;
    }

    private Vector3 SourcePosition(int participant, int key, int space, Vector3? offset, Vector3 unchanged = default)
    {
        Vector3 pos = Vector3.Zero;
        AgentLabAgent? target = null;
        bool found = false;

        if (participant != SourceNone)
        {
            target = participant == RefFocusObject ? FocusObject : Participant(participant);
            if (target is null && participant != RefFocusObject) return unchanged;
            if (participant == RefFocusObject && FocusIsCamera && FocusObjectPosition is { } camera) { pos = camera; found = true; }
        }
        else if (key != SourceNone)
        {
            switch (key)
            {
                case RefPlayer: target = World.Player; break;
                case 0xF4: World.Unimplemented("focus source", key, "[ctx+0x20] object"); break;
                case RefStored: if (_hasStoredPosition) { pos = _storedPosition; found = true; } break;
                case RefSlot11C: target = AwakeSlot11C(); break;
                case RefSlot118: target = AwakeSlot118(); break;
                case RefRouteNode: if (RouteNode(_routeIndex) is { } rn) { pos = rn.Position; found = true; } break;
                case RefFocusObject:
                    if (FocusIsCamera && FocusObjectPosition is { } cam) { pos = cam; found = true; }
                    else target = FocusObject;
                    break;
                case RefFocusPosition: if (FocusPosition is { } fp) { pos = fp; found = true; } break;
                case RefNextKey:
                {
                    var keys = _controller ?? this; // 2026-12-18
                    keys.NextKey(); // 2026-12-18
                    if (keys.Key(keys._keyCurrent) is { } nk) { pos = nk; found = true; } // 2026-12-18
                    break;
                }
                case RefCurrentKey: if ((_controller ?? this).Key((_controller ?? this)._keyCurrent) is { } ck) { pos = ck; found = true; } break; // 2026-12-18
                default: if (key < 0xF2 && (_controller ?? this).Key(key) is { } k) { pos = k; found = true; } break; // Amedo 2026-09-28
            }
        }

        if (target is not null)
        {
            pos   = target.SyncedPlacePosition(); // 2026-12-18
            found = true;
        }

        if (!found)
            switch (space)
            {
                case 1: pos = _initMatrix.Translation; break;
                case 2: pos = SyncedPlacePosition(); break; // 2026-12-18
                case 7: if (_storedPlace_F0 is { } ss) pos = SyncedPosition(ss); break; // 2026-12-18
                case 4: // Amedo
                    _slotAC ??= target;
                    if (Alive(ref _slotAC) is { } tracked) pos = tracked.SyncedPlacePosition(); // 2026-12-18
                    break;
                case 5: if (_physics?.RideObject_80 is { } ride && PlaceOf(ride) is { } ridePlace) pos = SyncedPosition(ridePlace); break; // 2026-12-18
            }

        if (offset is { } o)
            switch (space)
            {
                case 0: pos = GameMath.Ps2Add(pos, o); break; // 2026-12-18
                case 1: pos = GameMath.Ps2Add(pos, GameMath.Rotate3(_initMatrix, o)); break; // 2026-12-18
                case 2: pos = GameMath.Ps2Add(pos, PlaceTurned(Place, o)); break; // 2026-12-18
                case 3: if (target is not null) pos = GameMath.Ps2Add(pos, PlaceTurned(target.Place, o)); break; // 2026-12-18
                case 7: if (_storedPlace_F0 is { } so) pos = GameMath.Ps2Add(pos, PlaceTurned(so, o)); break; // 2026-12-18
                case 4: // Amedo
                    _slotAC ??= target;
                    if (Alive(ref _slotAC) is { } facing) pos = GameMath.Ps2Add(pos, GameMath.Rotate3(MatrixFacingFrom_22DB40(facing), o)); // 2026-12-18
                    break;
                case 5: if (_physics?.RideObject_80 is { } rideOn && PlaceOf(rideOn) is { } rideOnPlace) pos = GameMath.Ps2Add(pos, PlaceTurned(rideOnPlace, o)); break; // 2026-12-18
            }
        return pos;
    }

    // 2026-12-18
    private static Vector3 PlaceTurned(PlaceTransform place, Vector3 offset)
    {
        place.RotateAndTranslate_18AFA8();
        return GameMath.Rotate3(place.Matrix, offset);
    }

    // 2026-12-18
    private static PlaceTransform? PlaceOf(object instance) => instance switch
    {
        AgentLabAgent a => a.Place,
        DynamicSceneryInstance d => d.Place,
        _ => null,
    };

    private PlaceTransform? _storedPlace_F0; // 2026-12-15
    private AgentLabAgent? _slotAC; // Amedo
    private Quaternion _storedSpaceQuat => _storedPlace_F0 is { } place ? PlaceTransform.AsQuaternion(place.Rotation) : Quaternion.Identity; // 2026-12-15

    // 2026-12-15
    private Matrix4x4? _storedSpace
    {
        get
        {
            if (_storedPlace_F0 is not { } place) return null;
            var m = place.Matrix;
            m.M41 = place.Position.X;
            m.M42 = place.Position.Y;
            m.M43 = place.Position.Z;
            m.M44 = place.Position.W;
            return m;
        }
    }

    private void StoreSpace(uint w)
    {
        int participant = (int)(w & 0xFF), key = (int)((w >> 8) & 0xFF);
        var from = key == SourceNone ? participant == key ? this : Participant(participant)
                 : key == RefFocusObject ? FocusObject : null; // 2026-12-18
        if (from is null) return; // Amedo
        from.Place.RotateAndTranslate_18AFA8(); // 2026-12-18
        StorePlace_23D168(from);
    }

    // 2026-12-15
    private void StorePlace_23D168(AgentLabAgent from)
    {
        var place = from.Place;
        _storedPlace_F0 ??= new PlaceTransform();
        _storedPlace_F0.Matrix = place.Matrix;
        _storedPlace_F0.Position = place.Position;
        _storedPlace_F0.Rotation = place.Rotation;
        _storedPlace_F0.Bits = place.Bits;
    }

    // Amedo
    internal bool JointPosition_22DA00(int exit, out Vector3 position, Vector3? offset = null) // 2026-12-18: a3 the offset (0x22DA8C)
    {
        position = default;
        if (exit >= 0x3F || !HasExitNode_2952A0(exit)) return false; // Amedo
        var m = ExitAnchor_293B70(exit); // 2026-12-18
        position = m.Translation; // 2026-12-18
        if (offset is { } o) position = GameMath.Ps2Add(position, GameMath.Rotate3(m, o)); // 2026-12-18
        return true;
    }

    // Amedo
    private bool ExitPointPlace_23C900(int exit, out Vector3 position, out Vector3 direction)
    {
        position = direction = default;
        if (exit >= 0x3F || !HasExitNode_2952A0(exit)) return false; // Amedo
        var m = ExitAnchor_293B70(exit);
        position = m.Translation;
        direction = new Vector3(m.M31, m.M32, m.M33);
        return true;
    }

    private void SetFocusPosition(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        ulong flags = Arg(5) | ((ulong)Arg(6) << 32);
        int key = (int)((flags >> 8) & 0xFF);
        var offset = new Vector3(F(1), F(2), F(3));
        Vector3 pos = Vector3.Zero;

        if (key is RefRouteNode or 0xEF)
        {
            RouteStepPosition_20AF58(ref pos, key == RefRouteNode, F(9), F(15), F(10), F(13), F(14)); // 2026-12-03
            if ((flags & 0x200000) != 0) pos = GameMath.Ps2Add(pos, offset); // 2026-12-03
        }
        else
        {
            if (F(11) != 0f)
            {
                if (_sensors110 is not null) pos = GameMath.Ps2Add(GameMath.Ps2Mul(_sensorDir170, F(11)), SyncedPlacePosition()); // 2026-12-18
            }
            else if (F(12) != 0f)
            {
                pos = SyncedPlacePosition(); // 2026-12-18
                if (World.Player is { } player)
                {
                    var away = GameMath.Ps2Sub(pos, player.SyncedPlacePosition()); // 2026-12-18
                    float k = GameMath.InvLength_11C030(2.4999998e-09f, away.X, away.Y, away.Z); // 2026-12-18
                    pos = GameMath.Ps2Add(pos, GameMath.Ps2Mul(GameMath.Ps2Mul(away, k), F(12))); // 2026-12-18
                }
            }
            else if ((Arg(16) & 0xFF) == SourceNone)
                pos = SourcePosition((int)(flags & 0xFF), key, (int)((flags >> 16) & 0xF), (flags & 0x200000) != 0 ? offset : null);
            else
            {
                var target = (flags & 0x100000000) != 0 ? FocusObjectAwake_88() : this; // Amedo
                if (target is not null && target.JointPosition_22DA00((int)(Arg(16) & 0xFF), out var joint)) pos = joint;
            }

            if ((flags & 0x400000) != 0) pos = World.Rng.JitterVector_23C848(pos, F(7), F(8), 1f, 1f); // Amedo
        }

        if ((flags & 0x1C000000) != 0)
        {
            bool initial = (flags & 0x20000000) != 0;
            var frame = initial ? _initMatrix : PlaceMatrix_18AFA8(); // 2026-12-18
            var origin = initial ? frame.Translation : SyncedPlacePosition(); // 2026-12-18
            var delta = GameMath.Ps2Sub(pos, origin); // 2026-12-18
            pos = origin;
            if ((flags & 0x04000000) != 0) { var ax = new Vector3(frame.M11, frame.M12, frame.M13); pos = GameMath.Ps2Add(pos, GameMath.Ps2Mul(ax, GameMath.Ps2Dot(delta, ax))); } // 2026-12-18
            if ((flags & 0x08000000) != 0) { var ay = new Vector3(frame.M21, frame.M22, frame.M23); pos = GameMath.Ps2Add(pos, GameMath.Ps2Mul(ay, GameMath.Ps2Dot(delta, ay))); } // 2026-12-18
            if ((flags & 0x10000000) != 0) { var az = new Vector3(frame.M31, frame.M32, frame.M33); pos = GameMath.Ps2Add(pos, GameMath.Ps2Mul(az, GameMath.Ps2Dot(delta, az))); } // 2026-12-18
            if ((flags & 0xA0000000) == 0xA0000000) pos = GameMath.Ps2Add(SyncedPlacePosition(), GameMath.Ps2Sub(pos, origin)); // 2026-12-18
        }

        if ((flags & 0x200000000) != 0)
        {
            var here = SyncedPlacePosition(); // 2026-12-18
            var m = PlaceMatrix_18AFA8(); // 2026-12-18
            float reach = GameMath.Ps2Sqrt(GameMath.Ps2DistanceSq(pos, here)); // 2026-12-18
            pos = GameMath.Ps2Add(here, GameMath.Ps2Mul(new Vector3(m.M31, m.M32, m.M33), reach)); // 2026-12-18
        }

        if (Tracing) Trace($"SetFocusPosition source 0x{key:X2} ({FocusObject?.Entity.Name ?? "no focus"}) -> {pos} into {(flags >> 23) & 7}"); // Amedo 2026-10-05
        switch ((int)((flags >> 23) & 7))
        {
            case 0: FocusAt(pos); break;
            case 3: Store(pos); break;
        }
    }

    private void AddNoiseToFocus(PS2BehaviourCommand cmd)
    {
        var a = cmd.Arguments;
        if (a.Count < 5) return;
        float radius = RootController().FloatValueOf(a[1]); // 2026-12-14
        float F(int i) => BitConverter.UInt32BitsToSingle(a[i]);
        switch (a[0] & 7)
        {
            case 0:
                if (FocusPosition is { } fp) FocusAt(World.Rng.JitterVector_23C848(fp, radius, F(3), F(2), F(4))); // Amedo
                break;
            case 3:
                if (_hasStoredPosition) Store(World.Rng.JitterVector_23C848(_storedPosition, radius, F(3), F(2), F(4))); // Amedo
                break;
        }
    }

    // Amedo
    private const float FocusEps = 2.4999998e-09f;

    private Vector3 FlatDirectionToFocus(Vector3 focus)
    {
        var pos = SyncedPlacePosition(); // 2026-12-18
        var d = new Vector4(GameMath.Ps2Sub(focus.X, pos.X), 0f, GameMath.Ps2Sub(focus.Z, pos.Z), 1f); // 2026-12-18
        return GameMath.Ps2Mul(new Vector3(d.X, d.Y, d.Z), GameMath.InvLength_11C030(FocusEps, d)); // 2026-12-18
    }

    private void SetFocusPositionOffset_2150C0(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        uint flags = Arg(7);
        var p = _hasFocusPosition ? _focusPosition : Vector3.Zero;
        if ((flags & 1) != 0) p.X = F(0);
        if ((flags & 2) != 0) p.Y = F(1);
        if ((flags & 4) != 0) p.Z = F(2);
        float dist = F(6);
        if (0f < dist)
        {
            var n = FlatDirectionToFocus(p);
            var pos = SyncedPlacePosition(); // 2026-12-18
            p = GameMath.Ps2Add(new Vector3(pos.X, p.Y, pos.Z), GameMath.Ps2Mul(n, dist)); // 2026-12-18
            if ((flags & 8) != 0) p = GameMath.Ps2Add(p, GameMath.Ps2Mul(GameMath.Ps2Cross(Vector3.UnitY, n), -F(3))); // 2026-12-18
            if ((flags & 0x10) != 0) p.Y = GameMath.Ps2Add(p.Y, F(4)); // 2026-12-18
            if ((flags & 0x20) != 0) p = GameMath.Ps2Add(p, GameMath.Ps2Mul(n, -F(5))); // 2026-12-18
        }
        else
        {
            if ((flags & 8) != 0) p.X = GameMath.Ps2Add(p.X, F(3)); // 2026-12-18
            if ((flags & 0x10) != 0) p.Y = GameMath.Ps2Add(p.Y, F(4)); // 2026-12-18
            if ((flags & 0x20) != 0) p.Z = GameMath.Ps2Add(p.Z, F(5)); // 2026-12-18
        }
        FocusAt(p);
    }

    private void SetFocusPositionAtAngle_2154D8(uint distWord, uint angleWord)
    {
        var p = _hasFocusPosition ? _focusPosition : Vector3.Zero;
        var n = FlatDirectionToFocus(p);
        int angle = GameMath.FromValue_11BFA0(BitConverter.UInt32BitsToSingle(angleWord), 1);
        var r = GameMath.RotateAxis_18DE00(new Vector4(n, 1f), new Vector4(0f, 1f, 0f, 1f), angle, true);
        Store(GameMath.Ps2Add(p, GameMath.Ps2Mul(new Vector3(r.X, r.Y, r.Z), BitConverter.UInt32BitsToSingle(distWord)))); // 2026-12-18
    }


    private void PositionWarp(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        uint w = Arg(0);
        bool face = (w & 0x400000) != 0;
        var offset = (w & 0x200000) != 0 ? new Vector3(F(1), F(2), F(3)) : (Vector3?)null;
        var pos = SyncedPlacePosition(); // 2026-12-18
        if (face)
        {
            Place.RotateAndTranslate_18AFA8(); // 2026-12-18
            var ahead = Place.Matrix; // 2026-12-18
            pos = GameMath.Ps2Add(pos, new Vector3(ahead.M31, ahead.M32, ahead.M33)); // 2026-12-18
        }
        if ((w & 0x1000000) != 0)
        {
            var at = _waterPoint; // Amedo 2026-12-14
            if (MathF.Abs(at.X) <= 5e-5f && MathF.Abs(at.Y) <= 5e-5f && MathF.Abs(at.Z) <= 5e-5f)
            {
                pos = SyncedPlacePosition(); // 2026-12-18
                pos.Y = GameMath.Ps2Add(pos.Y, 1.5f); // 2026-12-18
            }
            else
            {
                pos = at;
                if (offset is { } o)
                {
                    Place.RotateAndTranslate_18AFA8(); // 2026-12-18
                    var m = Place.Matrix; // 2026-12-18
                    pos = new Vector3(GameMath.Ps2Add(pos.X, GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(m.M11, o.X), GameMath.Ps2Mul(m.M21, o.Y)), GameMath.Ps2Mul(m.M31, o.Z))), // 2026-12-18
                                      GameMath.Ps2Add(pos.Y, GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(m.M12, o.X), GameMath.Ps2Mul(m.M22, o.Y)), GameMath.Ps2Mul(m.M32, o.Z))),
                                      GameMath.Ps2Add(pos.Z, GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(m.M13, o.X), GameMath.Ps2Mul(m.M23, o.Y)), GameMath.Ps2Mul(m.M33, o.Z))));
                }
            }
            Trace($"PositionWarp from A+0x140 {at} -> {pos}");
        }
        else pos = SourcePosition((int)(w & 0xFF), (int)((w >> 8) & 0xFF), (int)((w >> 16) & 0xF), offset, pos);

        var before = LocalMatrix; // Amedo
        if (!face) { SetLocalPosition(pos); KeepWarp(pos); } // Amedo 2026-09-29
        else if ((w & 0x800000) != 0) SteerBodyTowards_22C330(pos, 1f, true, 0f);
        else SteerTowards_22CD68(pos, 1f, 0f, 90f);
        if (Tracing) Trace($"PositionWarp w 0x{w:X8} to {pos}, forward {new Vector3(before.M31, before.M32, before.M33)} -> {new Vector3(LocalMatrix.M31, LocalMatrix.M32, LocalMatrix.M33)}"); // Amedo
    }

    // Amedo 2026-09-29
    private void WarpAgent_216B70(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        uint w = Arg(0);
        int targetCode = (int)(w >> 24), sourceCode = (int)(Arg(1) & 0xFF);
        bool face = (w & 0x400000) != 0;
        var target = targetCode == 0xFF ? this : targetCode < 0xDE ? Participant(targetCode) : CodeObject(targetCode);
        if (target is null) return;
        var pos = SyncedPlacePosition(); // 2026-12-18
        if (face) // 2026-12-18
        {
            var turned = Place; // 2026-12-18
            turned.RotateAndTranslate_18AFA8(); // 2026-12-18
            pos = GameMath.Ps2Add(pos, new Vector3(turned.Matrix.M31, turned.Matrix.M32, turned.Matrix.M33)); // 2026-12-18
        }
        if (sourceCode == 0xFF)
        {
            var offset = (w & 0x200000) != 0 ? new Vector3(F(5), F(6), F(7)) : (Vector3?)null;
            pos = SourcePosition((int)(w & 0xFF), (int)((w >> 8) & 0xFF), (int)((w >> 16) & 0xF), offset, pos);
        }
        else if ((sourceCode < 0xDE ? Participant(sourceCode) : CodeObject(sourceCode)) is { } from) pos = from.SyncedPlacePosition(); // 2026-12-18
        else if (CodePosition(sourceCode, out var at)) pos = at;
        Trace($"WarpAgent {target.Entity.Name} {(face ? "faces" : "to")} {pos}");
        if (!face) { target.SetLocalPosition(pos); target.KeepWarp(pos); } // Amedo 2026-09-29
        else if ((w & 0x800000) != 0) target.SteerBodyTowards_22C330(pos, 1f, true, 0f);
        else target.SteerTowards_22CD68(pos, 1f, 0f, 90f);
        if (target.OwnCharacter is { } pc) pc.Warped_13FAE0(); // Amedo 2026-09-29
    }

    // Amedo
    private void StrafeTowardsTarget_218278(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        uint w = Arg(0);
        var target = Vector3.Zero;
        switch ((int)(w & 0xFF))
        {
            case RefSlot118:
                if (AwakeSlot118() is { } slot) target = slot.SyncedPlacePosition(); // 2026-12-18
                break;
            case RefStored:
                if (_hasStoredPosition) target = _storedPosition;
                break;
            case RefFocusObject:
                if (FocusIsCamera && FocusObjectPosition is { } focused) target = focused; // 2026-12-18
                else if (FocusObject is { } fo) target = fo.SyncedPlacePosition(); // 2026-12-18
                else if (_hasFocusPosition) target = _focusPosition;
                break;
            case RefFocusPosition:
                if (_hasFocusPosition) target = _focusPosition;
                break;
        }
        float dt = StepDt;
        var me = SyncedPlacePosition(); // 2026-12-18
        var d = GameMath.Ps2Sub(target, me); // 2026-12-18
        Vector3 axis, origin = Vector3.Zero;
        switch ((int)((w >> 8) & 0xF))
        {
            case 1:
                axis = new Vector3(_initMatrix.M11, _initMatrix.M12, _initMatrix.M13);
                origin = _initMatrix.Translation;
                break;
            case 2:
                var turned = Place; // 2026-12-18
                turned.RotateAndTranslate_18AFA8(); // 2026-12-18
                axis = new Vector3(turned.Matrix.M11, turned.Matrix.M12, turned.Matrix.M13); // 2026-12-18
                break;
            default:
                axis = d;
                break;
        }
        var p = GameMath.Ps2Mul(axis, GameMath.Ps2Dot(d, axis)); // 2026-12-18
        if (!(0.1f < GameMath.Ps2Sqrt(GameMath.Ps2Dot(p, p)))) return; // 2026-12-18
        var pos = GameMath.Ps2Add(me, GameMath.Ps2Mul(GameMath.Ps2Mul(GameMath.Ps2Mul(p, GameMath.InverseLength(p)), F(1)), dt)); // 2026-12-18
        float limit = F(2);
        if (!(limit <= 0f))
        {
            var o = GameMath.Ps2Sub(pos, origin); // 2026-12-18
            if (!(MathF.Abs(GameMath.Ps2Dot(axis, o)) <= limit)) return; // 2026-12-18
        }
        if (pos != me) SetLocalPosition(pos);
        if ((w & 0x1000) != 0) SteerTowards_22CD68(target, 1f, 0f, 90f);
        if (_wobble is { } wobble) wobble.RestPose = pos;
    }

    private static Quaternion RotationOf(Matrix4x4 m) // Amedo 2026-09-27
    {
        m.Translation = Vector3.Zero;
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(m));
    }

    // 2026-12-18
    private void SnapRotation_222608(uint flags, float x, float y, float z)
    {
        if ((flags & 1) != 0) SnapRotation_22DC80(0, x);
        if ((flags & 2) != 0) SnapRotation_22DC80(1, y);
        if ((flags & 4) != 0) SnapRotation_22DC80(2, z);
    }

    // 2026-12-18
    private void SnapRotation_22DC80(int axis, float step)
    {
        var place = Place;
        place.SyncRotation();
        GameMath.AnglesOfRotation_18D740(PlaceTransform.AsQuaternion(place.Rotation), out int x, out int y, out int z);
        int angle = axis == 0 ? x : axis == 1 ? y : z;
        float steps = GameMath.Ps2Div(GameMath.Ps2Add(GameMath.Ps2Mul(angle, GameMath.UnitToRad), GameMath.Ps2Mul(step, 0.5f)), step);
        int snapped = GameMath.FromValue_11BFA0(GameMath.Ps2Mul(step, GameMath.Trunc(steps)), 0);
        place.SyncRotation();
        place.MarkTurned();
        GameMath.AnglesOfRotation_18D740(PlaceTransform.AsQuaternion(place.Rotation), out x, out y, out z);
        if (axis == 0) x = snapped;
        else if (axis == 1) y = snapped;
        else z = snapped;
        place.Rotation = PlaceTransform.AsVector(GameMath.Euler_186780(x, y, z));
        PlaceMoved();
    }

    private void RotationWarp(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        RotateWarp(Arg(0), new Quaternion(F(1), F(2), F(3), F(4))); // Amedo
    }

    // Amedo
    private void RotateAgent_217A38(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        int code = (int)(Arg(1) & 0xFF);
        var target = code == 0xFF ? this : code < 0xDE ? Participant(code) : CodeObject(code);
        if (target is null) return;
        target.RotateWarp(Arg(0), new Quaternion(F(5), F(6), F(7), F(8)));
    }

    // 2026-12-18
    private void RotateWarp(uint w, Quaternion turn)
    {
        bool relative = (w & 0x200000) != 0;
        var place = Place;
        Quaternion? q = null;
        switch ((w >> 16) & 0xF)
        {
            case 0:
                q = turn;
                break;
            case 1:
                var initial = RotationOf(_initMatrix);
                q = relative ? GameMath.Mul_18D558(initial, turn) : initial;
                break;
            case 2:
                if (!relative) break;
                place.SyncRotation();
                q = GameMath.Mul_18D558(PlaceTransform.AsQuaternion(place.Rotation), turn);
                break;
            case 7:
                if (_storedPlace_F0 is not { } stored) break;
                stored.SyncRotation();
                var kept = PlaceTransform.AsQuaternion(stored.Rotation);
                q = relative ? GameMath.Mul_18D558(kept, turn) : kept;
                break;
        }
        if (q is { } r)
        {
            place.SyncRotation();
            if (place.TurnTo(PlaceTransform.AsVector(r))) PlaceMoved();
        }
        if ((w & 0x400000) == 0) return;
        place.RotateAndTranslate_18AFA8();
        var forward = new Vector3(place.Matrix.M31, place.Matrix.M32, place.Matrix.M33);
        forward = GameMath.Ps2Mul(forward, GameMath.InverseLength(forward));
        var facing = GameMath.MatrixToQuat_186900(GameMath.Along_185A40(forward));
        place.SyncRotation();
        if (place.TurnTo(PlaceTransform.AsVector(facing))) PlaceMoved();
    }

    private void SetKeyNearestPlayer(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        if (World.PlayedSlot() is not { } player) return; // 2026-12-18
        float range = BitConverter.UInt32BitsToSingle(Arg(0));
        float lead = BitConverter.UInt32BitsToSingle(Arg(1)); // 2026-12-18
        uint w = Arg(2);
        bool includeCurrent = (w & 0xFF) != 0;
        int first = (int)((w >> 8) & 0xFF), last = (int)((w >> 16) & 0xFF);
        var target = player.SyncedPlacePosition(); // 2026-12-18
        var velocity = player.OwnCharacter is { } c ? c.Vehicle is { } v ? v.Velocity ?? Vector3.Zero : c.Velocity : Vector3.Zero; // 2026-12-18
        if (lead != 0f) target = GameMath.Ps2Add(target, GameMath.Ps2Mul(velocity, lead)); // 2026-12-18
        var me = range != 0f ? SyncedPlacePosition() : Vector3.Zero; // 2026-12-18
        int best = -1;
        float bestSq = 1e30f;
        for (int i = 0; i < _keys.Count; i++)
        {
            if (i < first || i > last || (!includeCurrent && i == _keyCurrent)) continue;
            float dSq = GameMath.Ps2DistanceSq(_keys[i], target); // 2026-12-18
            if (range != 0f)
            {
                if (!(dSq < range)) continue; // 2026-12-18
                dSq = GameMath.Ps2DistanceSq(_keys[i], me); // 2026-12-18
            }
            if (!(dSq < bestSq)) continue; // 2026-12-18
            bestSq = dSq;
            best   = i;
        }
        if (best < 0) return;
        _keyCurrent = best;
        _endReached = false;
    }

    private AgentLabAgent? AgentRef(int sel)
    {
        switch (sel)
        {
            case 0xDE: return _attachedTo; // 2026-12-18
            case 0xDF: return World.Spawner_04(this); // 2026-12-17
            case RefSlot11C: return AwakeSlot11C();
            case RefSlot118: return AwakeSlot118();
            case RefFocusObject: return FocusObject;
            default: return Participant(sel);
        }
    }

    private void AssignAgent(AgentLabAgent? target, uint mode)
    {
        if (target is null) return;
        switch (mode & 7)
        {
            case 0: FocusOn(target); break;
            case 1: _slot118 = target; break;
            case 2: _slot11C = target; break;
            case 3: Store(target.SyncedPlacePosition()); break; // 2026-12-18
        }
    }

    private void AssignFromLinks(uint w) // Amedo 2026-09-27
    {
        AgentLabAgent? target;
        var owner = (w & 0x400) != 0 ? FocusObject : (w & 0x800) != 0 ? AwakeSlot118() : _controller ?? this; // 2026-12-18
        if ((w & 0x100) != 0)
        {
            if (owner is null) return;
            int index;
            if ((w & 0x200) != 0) index = owner._linkCursor; // Amedo
            else if ((w & 0x8000) != 0) index = (owner.LinkCount - 1) & 0xFF;
            else if ((index = (int)(w & 0xFF)) >= owner.LinkCount) return;
            target = owner.LinkAt(index);
        }
        else
        {
            int code = (int)(w & 0xFF);
            target = code < 0xDE ? Participant(code) : CodeObject(code);
        }
        if (target is null) return;
        switch ((w >> 12) & 7)
        {
            case 0: FocusOn(target); break;
            case 1: _slot118 = target; break;
            case 3: Store(target.SyncedPlacePosition()); break; // 2026-12-18
        }
    }

    private void SetController(uint arg0, bool set) // Amedo 2026-09-27
    {
        int code = (int)(arg0 & 0xFF);
        if (code == SourceNone)
        {
            if (!set && (arg0 & 0x100) != 0) _controller = null;
            return;
        }
        if (CodeObject(code) is { } target) target._controller = set ? this : null;
    }

    private void SetFocusToKey(uint w)
    {
        var owner = _controller ?? this; // Amedo 2026-09-28
        if ((w & 0x1000) != 0) owner = FocusObject ?? owner;
        else if ((w & 0x2000) != 0) owner = AwakeSlot118() ?? owner;

        int key = (int)(w & 0xFF);
        if (key == RefNextKey) owner.NextKey();
        if ((key is RefNextKey or RefCurrentKey ? owner.Key(owner._keyCurrent) : owner.Key(key)) is not { } pos) return;

        switch ((w >> 9) & 7)
        {
            case 0: FocusAt(pos); break;
            case 3: Store(pos); break;
        }
    }

    private void RequestFocus(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        ulong sel = Arg(7) | ((ulong)Arg(8) << 32);
        ulong opt = Arg(9) | ((ulong)Arg(10) << 32);
        int participant = (sel & 0xF000000000) == 0xF000000000 ? SourceNone : (int)((sel >> 36) & 0xF);
        var offset = new Vector3(BitConverter.UInt32BitsToSingle(Arg(1)), BitConverter.UInt32BitsToSingle(Arg(2)), BitConverter.UInt32BitsToSingle(Arg(3)));
        var center = SourcePosition(participant, (int)((Arg(8) >> 8) & 0xFF), (int)((sel >> 32) & 0xF),
                                    (sel & (1UL << 52)) != 0 ? offset : null);
        float radius = BitConverter.UInt32BitsToSingle(Arg(11));

        int mode = (int)(opt & 3);
        AgentLabAgent? current = mode switch
        {
            0 => FocusObject,
            1 => AwakeSlot118(),
            2 => AwakeSlot11C(),
            _ => null,
        };

        int count = (int)((Arg(8) >> 16) & 7);
        int heldCount = (int)((opt >> 3) & 3); // Amedo
        bool nearest = (Arg(8) & 0x80000) != 0; // Amedo 2026-10-05

        // Amedo 2026-09-30
        uint require = (opt & 4) != 0 ? 0u : 8u, exclude = 1u;
        switch ((int)((sel >> 55) & 0xF))
        {
            case 1: case 7: require |= 0x80; break;
            case 2: case 6: case 8: exclude = 0x81; break;
            case 3: case 5: require |= 0x40; break;
            case 4: exclude = 0x41; break;
        }
        switch ((int)((sel >> 59) & 3))
        {
            case 1: require |= 0x100; break;
            case 2: exclude |= 0x100; break;
        }
        if ((opt & 0x40) != 0) require |= 0x400;
        uint components = (uint)(opt >> 32);

        AgentLabAgent? best = null;
        float bestSq = 1e30f;
        bool picked = false;
        var matches = (Arg(8) & 0x400000) != 0 && heldCount == 0 ? new List<AgentLabAgent>() : null; // Amedo 2026-10-05
        foreach (var o in World.QuerySphere(center, radius, components, exclude, this, true, require, true, 0x80)) // Amedo
        {
            if (heldCount != 0 && count != 0) // Amedo
            {
                if (o is AgentLabAgent held && MatchesObject(a, held.Instance.ObjectId, heldCount, 7)
                    && held.AttachedTo is { } holder && MatchesObject(a, holder.Instance.ObjectId, count))
                {
                    best = holder;
                    break;
                }
                continue;
            }
            if (picked) break;
            if (o is not AgentLabAgent other) continue;
            if (!nearest) // Amedo 2026-10-05
            {
                if (count > 0 && !MatchesObject(a, other.Instance.ObjectId, count)) continue;
                if (matches is not null && count > 0) { if (matches.Count < 0x80) matches.Add(other); continue; } // Amedo
                best = other;
                picked = true;
                continue;
            }
            if ((opt & 0x20) == 0 && other == current) continue;
            if (count > 0 && !MatchesObject(a, other.Instance.ObjectId, count)) continue;
            float dSq = GameMath.Ps2DistanceSq(center, other.SyncedPlacePosition()); // 2026-12-18
            if (!(dSq < bestSq)) continue; // 2026-12-18
            best = other;
            bestSq = dSq;
        }
        if (matches is { Count: > 0 }) best = matches[World.Rng.GetRandom_18C018(matches.Count)]; // Amedo
        Trace($"RequestFocus require 0x{require:X} exclude 0x{exclude:X} -> {best?.Entity.Name ?? "none"}"); // Amedo 2026-09-30

        if (best is null)
        {
            switch (mode)
            {
                case 0: _hasFocusObject = _hasFocusPosition = false; break;
                case 1: _slot118 = null; break;
                case 2: _slot11C = null; break;
            }
            return;
        }
        switch (mode)
        {
            case 0: FocusOn(best); break;
            case 1: _slot118 = best; break;
            case 2: _slot11C = best; break;
        }
        if ((Arg(8) & 0x40000000) != 0) _slot11C = best;
        if ((Arg(8) & 0x20000000) != 0) best._busy = true; // Amedo 2026-09-30
    }

    private static bool MatchesObject(List<uint> a, ushort objectId, int count, int first = 5) // Amedo
    {
        for (int i = 0; i < count; i++)
        {
            int word = first + i / 2;
            if (word >= a.Count) return false;
            if ((ushort)(a[word] >> (16 * (i & 1))) == objectId) return true;
        }
        return false;
    }

    private void CopyTarget(uint w)
    {
        int src = (int)(w & 0xFF), dst = (int)((w >> 8) & 0xFF), who = (int)((w >> 16) & 0xFF);
        var from = who == 0xF0 ? this : CodeObject(who);
        if (from is null) return;

        var obj = from.CodeObject(src);
        Vector3 pos = default;
        bool found = obj is not null;
        if (obj is not null) pos = obj.SyncedPlacePosition(); // 2026-12-18
        else found = from.CodePosition(src, out pos);
        if (!found) return;
        if (!SetCodeObject(dst, obj)) SetCodePosition(dst, pos);
    }

    private AgentLabAgent? CodeObject(int code)
    {
        switch (code)
        {
            case 0xF0: return this;
            case RefPlayer: return World.Player;
            case RefSlot11C: return _slot11C;
            case RefSlot118: return _slot118;
            case RefFocusObject: return FocusObject;
            case 0xDF: return World.Spawner_04(this); // 2026-12-17
            case 0xF5: return HeadTarget(); // 2026-12-04
        }
        return null;
    }

    // 2026-12-04
    private AgentLabAgent? HeadTarget() => _lookAt?.Target is { Destroyed: false } target ? target : null;

    // 2026-12-04
    private static void MoveInstanceTo(AgentLabAgent moved, Vector3 position) => moved.SetLocalPosition(position); // 2026-12-18

    private bool CodePosition(int code, out Vector3 pos)
    {
        pos = default;
        switch (code)
        {
            case RefStored:
                pos = _storedPosition;
                return _hasStoredPosition;
            case RefSlot11C:
                if (AwakeSlot11C() is null || _slot118 is not { } bugged) return false;
                pos = SyncedPosition(bugged.Place); // 2026-12-17
                return true;
            case RefSlot118:
                if (AwakeSlot118() is not { } s) return false;
                pos = SyncedPosition(s.Place); // 2026-12-17
                return true;
            case RefFocusObject:
                if (FocusObject is not { } f) return false;
                pos = SyncedPosition(f.Place); // 2026-12-17
                return true;
            case RefFocusPosition:
                pos = _focusPosition;
                return _hasFocusPosition;
            case 0xF5: // 2026-12-04
                if (HeadTarget() is null || _slot118 is not { } tracked) return false;
                pos = SyncedPosition(tracked.Place); // 2026-12-17
                return true;
        }
        return false;
    }

    private bool SetCodeObject(int code, AgentLabAgent? obj)
    {
        switch (code)
        {
            case RefFocusObject:
                _focusObject = obj;
                if (obj is not null) _hasFocusObject = true;
                _hasFocusPosition = false;
                return true;
            case RefSlot118: _slot118 = obj; return true;
            case RefSlot11C: _slot11C = obj; return true;
            case 0xF5: // 2026-12-04
                if (_lookAt is null) return false;
                _lookAt.SetTarget_237620(1f, obj, false);
                return true;
        }
        return false;
    }

    private void SetCodePosition(int code, Vector3 pos)
    {
        switch (code)
        {
            case RefFocusPosition: FocusAt(pos); break;
            case RefStored: Store(pos); break;
            case RefFocusObject: // 2026-12-04
                if (FocusObject is { } focus) MoveInstanceTo(focus, pos);
                break;
            case RefSlot118:
                if (AwakeSlot118() is { } held) MoveInstanceTo(held, pos);
                break;
            case RefSlot11C:
                if (AwakeSlot11C() is not null && _slot118 is { } bugged) MoveInstanceTo(bugged, pos);
                break;
            case 0xF5:
                if (HeadTarget() is not null && _slot118 is { } tracked) MoveInstanceTo(tracked, pos);
                break;
        }
    }

    private float MeToFocusSqrDist()
    {
        if (FocusTarget() is not { } focus) return 0f; // 2026-12-17
        return GameMath.Ps2DistanceSq(SyncedPlacePosition(), focus);
    }

    // Amedo
    private float HeightAboveFocus_226B30()
    {
        if (!FocusOf(out var focus, out _)) return 0f; // 2026-12-14
        return GameMath.Ps2Sub(SyncedPlacePosition().Y, focus.Y); // 2026-12-14
    }

    // Amedo
    private void ClearAssignment_23DF90(int mode)
    {
        switch (mode)
        {
            case 0: _hasFocusObject = _hasFocusPosition = false; break;
            case 1: _slot118 = null; break;
            case 2: _slot11C = null; break;
            case 3: _hasStoredPosition = false; break;
        }
    }

    // Amedo 2026-10-05
    private void CopyFromMessenger_2144F0(uint arg0)
    {
        int mode = (int)(arg0 & 7);
        if (_messageSource is not { } other)
        {
            ClearAssignment_23DF90(mode); // Amedo
            return;
        }
        switch (mode)
        {
            case 0:
                _focusObject = other._focusObject;
                _focusCamera = other._focusCamera; // Amedo
                _focusPosition = other._focusPosition;
                _hasFocusObject = other._hasFocusObject;
                _hasFocusPosition = !other._hasFocusObject && other._hasFocusPosition;
                break;
            case 1: _slot118 = other.AwakeSlot118(); break;
            case 2: _slot11C = other.CachedTemplate(); break;
            case 3: if (other._hasStoredPosition) Store(other._storedPosition); break;
        }
    }

    // Amedo 2026-10-05
    private void SetFocusCounter_212AA8(uint arg0, uint from, uint valueWord)
    {
        if (!_hasFocusObject || _focusObject is null) return;
        if (_focusObject.Destroyed || _focusObject.Asleep) // 2026-12-04
        {
            _focusObject = null;
            _hasFocusObject = _hasFocusPosition = false;
            return;
        }
        int value = from == 0xFF ? RootController().ValueOf(valueWord) : Counters.GetValueOrDefault((int)from); // 2026-12-13
        _focusObject.Counters[(int)(arg0 & 0xFF)] = value & 0xFF;
    }

    // Amedo
    private void ModifyFocusCounter_212870(uint arg0, uint valueWord)
    {
        if (!_hasFocusObject || _focusObject is null) return;
        if (_focusObject.Destroyed || _focusObject.Asleep) // 2026-12-04
        {
            _focusObject = null;
            _hasFocusObject = _hasFocusPosition = false;
            return;
        }
        int index = (int)(arg0 & 0xFF);
        int value = _focusObject.Counters.GetValueOrDefault(index) + RootController().ValueOf(valueWord);
        _focusObject.Counters[index] = value >= 0x100 ? 0xFF : value < 0 ? 0 : value;
    }
}
