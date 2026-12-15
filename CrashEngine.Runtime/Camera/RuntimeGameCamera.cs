using System.Numerics;
using CrashEngine.Runtime.AgentLab;
using CrashEngine.Runtime.Character;
using CrashEngine.Runtime.Game;
using CrashEngine.Runtime.Physics;
using Twinsanity.TwinsanityInterchange.Common.CameraSubtypes;
using Twinsanity.TwinsanityInterchange.Enumerations;
using Twinsanity.TwinsanityInterchange.Implementations.Base;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Layout;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Camera;

// Amedo 2026-09-28
public sealed class RuntimeGameCamera : ICutsceneCamera, ICameraZones
{
    private sealed record Zone(uint Address, ConvexHull Hull, Matrix4x4 Matrix, (Vector3 Min, Vector3 Max) Bounds, uint Priority, uint Id,
                               Vector4 Position, Vector4 Rotation, Vector4 Scale, ZoneCell Cell, WorldChunk Chunk, PS2AnyCamera Cam); // Amedo 2026-12-15
    private readonly Dictionary<PS2AnyCamera, int> _zoneIndex = new(ReferenceEqualityComparer.Instance); // Amedo 2026-11-30

    private static readonly ButtonBindings RigBindings = MakeRigBindings(); // 2026-12-14

    // 2026-12-14
    private static ButtonBindings MakeRigBindings()
    {
        var b = new ButtonBindings(5, 3);
        b.AddAxis_2B3B58(0.3f, 0, 2);
        b.AddAxis_2B3B58(0.3f, 1, 3);
        b.AddAxis_2B3B58(0.3f, 3, 1);
        b.AddAxis_2B3B58(0.3f, 3, 5);
        b.AddAxis_2B3B58(0.3f, 4, 0);
        b.AddAxis_2B3B58(0.3f, 4, 4);
        b.SetDigitalBind_2B3B00(0, 19);
        b.SetDigitalBind_2B3B00(0, 20);
        b.SetDigitalBind_2B3B00(0, 16);
        b.SetDigitalBind_2B3B00(0, 17);
        return b;
    }

    private readonly AgentLabWorld _world;
    private readonly List<Zone> _zones = new();
    private readonly List<(AgentLabAgent Agent, uint Node, uint Zone)> _zoneTargets = new(); // Amedo 2026-12-15
    private readonly uint _inst, _node, _c, _motion;
    private uint _comp, _c9; // Amedo 2026-10-30
    private readonly record struct FollowKey(BaseTwinSection Section, uint Id); // Amedo 2026-12-04
    private readonly Dictionary<FollowKey, uint> _cameras = new(); // Amedo 2026-12-04
    private static FollowKey KeyOf(AgentLabAgent agent) => new(agent.Instance.Section, agent.Instance.Source.GetID()); // Amedo 2026-12-04
    private readonly uint _vehicle; // Amedo 2026-09-29
    private readonly List<uint> _overlapping = new();
    public IReadOnlyList<uint> OverlappingZones => _overlapping;
    private readonly Dictionary<AgentLabAgent, uint> _proxies = new(); // Amedo 2026-09-29
    private readonly Dictionary<uint, AgentLabAgent> _proxyAgents = new();
    private CharacterController? _bound; // Amedo
    private AgentLabAgent? _by;
    private Matrix4x4 _pose = Matrix4x4.Identity;

    public CamMemory Memory { get; } = new();
    public GameCamera Camera { get; }
    public Matrix4x4 Pose => _pose;
    public bool HasPose => _havePose; // Amedo

    // Amedo
    public (Matrix4x4 View, int Fov, float Near, float Far) CellView_1F4E50(Matrix4x4 rootToChunk) =>
        (_pose * rootToChunk, Memory.I(_c9 + 0x1C), Memory.F(_c9 + 0x24), Memory.F(_c9 + 0x28));

    private static float FrustumAspect => Screen.Oleg.OverlayQueue.Widescreen_30A744 ? 16f / 9f : 4f / 3f; // Amedo
    private static float RenderAspect => Screen.Oleg.OverlayQueue.Widescreen_30A744 ? 1.7066667f : 1.28f; // Amedo

    // Amedo 2026-10-05
    public bool InFrustum_227380(Vector3 p)
    {
        var m = _pose;
        var d = p - m.Translation;
        float x = d.X * m.M11 + d.Y * m.M12 + d.Z * m.M13;
        float y = d.X * m.M21 + d.Y * m.M22 + d.Z * m.M23;
        float z = d.X * m.M31 + d.Y * m.M32 + d.Z * m.M33;
        float sy = 1f / MathF.Tan(Memory.I(_c9 + 0x1C) * (MathF.PI / 65536f));
        float sx = sy / RenderAspect; // Amedo
        float n = Memory.F(_c9 + 0x24), f = Memory.F(_c9 + 0x28);
        float zc = (f + n) / (f - n) * z - 2f * f * n / (f - n);
        x *= sx;
        y *= sy;
        return !(z < x) && !(x < -z) && !(z < y) && !(y < -z) && !(z < zc) && !(zc < -z);
    }
    // Amedo 2026-10-06
    public int BoxVisibility_1F5F90(Vector3 min, Vector3 max) =>
        BoxVisibility_1F5F90(_pose, Memory.I(_c9 + 0x1C), Memory.F(_c9 + 0x24), Memory.F(_c9 + 0x28), min, max); // Amedo

    // Amedo
    public static int BoxVisibility_1F5F90(Matrix4x4 m, int fov, float n, float f, Vector3 min, Vector3 max)
    {
        float sy = 1f / MathF.Tan(fov * (MathF.PI / 65536f));
        float sx = sy / FrustumAspect; // Amedo
        Span<int> outside = stackalloc int[6];
        bool crossing = false;
        for (int i = 0; i < 8; i++)
        {
            var p = new Vector3((i & 1) == 0 ? min.X : max.X, (i & 2) == 0 ? min.Y : max.Y, (i & 4) == 0 ? min.Z : max.Z);
            var d = p - m.Translation;
            float x = (d.X * m.M11 + d.Y * m.M12 + d.Z * m.M13) * sx;
            float y = (d.X * m.M21 + d.Y * m.M22 + d.Z * m.M23) * sy;
            float z = d.X * m.M31 + d.Y * m.M32 + d.Z * m.M33;
            float zc = (f + n) / (f - n) * z - 2f * f * n / (f - n);
            Span<float> s = [z - x, z + x, z - y, z + y, z - zc, z + zc];
            for (int k = 0; k < 6; k++)
                if (s[k] < 0f) { outside[k]++; crossing = true; }
        }
        for (int k = 0; k < 6; k++)
            if (outside[k] == 8) return 0;
        return crossing ? 2 : 1;
    }

    public float FovDegrees { get; private set; } = 45f;

    // Amedo 2026-09-30
    private Matrix4x4 _prevPose = Matrix4x4.Identity;
    private float _prevFov = 45f;
    private bool _havePose;

    // Amedo 2026-09-30
    public void Step(CharacterPad pad, uint dtTicks)
    {
        var pose = _pose;
        float fov = FovDegrees;
        Update(pad, dtTicks);
        if (!_havePose)
        {
            _prevPose = _pose;
            _prevFov = FovDegrees;
            _havePose = true;
        }
        else
        {
            _prevPose = pose;
            _prevFov = fov;
            var f0 = new Vector3(pose.M31, pose.M32, pose.M33);
            var f1 = new Vector3(_pose.M31, _pose.M32, _pose.M33);
            float l = GameMath.Length(f0) * GameMath.Length(f1);
            if (GameMath.DistanceSq(pose.Translation, _pose.Translation) > 9f || (l > 1e-6f && GameMath.Dot(f0, f1) / l < 0.85f))
            {
                _prevPose = _pose;
                _prevFov = FovDegrees;
            }
        }
    }

    // Amedo
    public void Hold()
    {
        _prevPose = _pose;
        _prevFov = FovDegrees;
    }

    // Amedo 2026-09-30
    public Matrix4x4 ShownPose
    {
        get
        {
            float a = SimulationClock.Active ? SimulationClock.Alpha : 1f;
            if (!_havePose || a >= 1f) return _pose;
            var p = _prevPose;
            var c = _pose;
            static Vector3 Row(Matrix4x4 m, int r) => r switch
            {
                1 => new Vector3(m.M11, m.M12, m.M13),
                2 => new Vector3(m.M21, m.M22, m.M23),
                3 => new Vector3(m.M31, m.M32, m.M33),
                _ => new Vector3(m.M41, m.M42, m.M43),
            };
            static Vector3 NLerp(Vector3 x, Vector3 y, float t)
            {
                var v = Vector3.Lerp(x, y, t);
                float len = GameMath.Length(v);
                return len > 1e-6f ? v * (GameMath.Length(x) + (GameMath.Length(y) - GameMath.Length(x)) * t) / len : v;
            }
            var right = NLerp(Row(p, 1), Row(c, 1), a);
            var up = NLerp(Row(p, 2), Row(c, 2), a);
            var fwd = NLerp(Row(p, 3), Row(c, 3), a);
            var eye = Vector3.Lerp(Row(p, 4), Row(c, 4), a);
            return new Matrix4x4(right.X, right.Y, right.Z, c.M14, up.X, up.Y, up.Z, c.M24, fwd.X, fwd.Y, fwd.Z, c.M34, eye.X, eye.Y, eye.Z, c.M44);
        }
    }

    // Amedo 2026-09-30
    public float ShownFov
    {
        get
        {
            float a = SimulationClock.Active ? SimulationClock.Alpha : 1f;
            if (!_havePose || a >= 1f) return FovDegrees;
            return _prevFov + (FovDegrees - _prevFov) * a;
        }
    }
    public float Near { get; private set; } = 0.1f;
    public float Far { get; private set; } = 1500f;
    public (uint Inst, uint Node, uint C, uint Motion, uint Comp, uint C9) Addresses => (_inst, _node, _c, _motion, _comp, _c9);
    public uint CurrentZone => Memory.U(_comp + 0x38);
    public ulong EyeFlags => Memory.Q(_comp + 0x50 + 0x2F0 + 0x40);
    public Vector4 RigTarget => Memory.V(_comp + 0x50 + 0xE0 + 0x20); // Amedo 2026-09-29
    public Vector4 RigEye => Memory.V(_comp + 0x50 + 0x2F0 + 0x20);
    public IReadOnlyDictionary<string, int> Unimplemented => Camera.Unimplemented;
    public float RigFloat(uint offset) => Memory.F(_comp + 0x50 + offset); // Amedo
    public Vector4 ShakeOffset => Memory.V(GameCamera.Shake);
    public Action<float, float>? Rumble { get; set; }

    private RuntimeGameCamera(AgentLabWorld world, CharacterController c, AgentLabAgent player, Matrix4x4 crash, PlayerCameraValues? playerValues)
    {
        _world = world;
        Camera = new GameCamera(Memory, playerValues) { Collision = world.Collision }; // Amedo 2026-11-29
        Camera.CharacterVelocity = _ => new Vector4((_bound ?? c).Velocity, 1f); // Amedo
        Camera.CharacterKind = _ => _world.PlayerCharacter?.Kind ?? c.Kind; // Amedo
        Camera.LinkedSecond_15FE98 = () => _world.PlayerCharacter?.Link?.Follower_15FE98() is { } fc && _world.Agents.FirstOrDefault(a => ReferenceEquals(a.OwnCharacter, fc)) is { } fa ? Proxy(fa) : 0u; // Amedo
        Camera.CellAt = obj => obj != 0 && _proxyAgents.TryGetValue(obj, out var pa) ? pa.Cell : null; // Amedo 2026-12-07
        Camera.ChunkCells = () => _world.Player?.Chunk.Cells_160; // Amedo 2026-12-07
        _inst   = Camera.Alloc(0x160, "crash instance");
        _node   = Camera.Alloc(0x70, "crash node");
        _c      = Camera.Alloc(0x310, "crash controller");
        _motion = Camera.Alloc(0x40, "crash motion");
        _vehicle = Camera.Alloc(0x1B0, "crash vehicle"); // Amedo 2026-09-29
        Camera.VehicleKind = _ => (_bound ?? c).Vehicle?.Kind ?? 0;
        Camera.VehicleVelocity = _ => new Vector4((_bound ?? c).Vehicle?.Velocity ?? Vector3.Zero, 1f); // Amedo
        Memory.U(_inst + 8, _node);
        Memory.B(_inst + 0x153, 2);
        Memory.U(_c + 0x10, _motion);
        world.CameraZones = this; // 2026-12-15
        Sync(c, crash);
        Camera.SetTime((uint)world.NowTicks, 0);
        _comp = Camera.CreatePlayerCamera(_inst, _c);
        _bound = c; // Amedo
        _c9 = Camera.CameraComponent(Camera.Handle(_comp + 0x20));
        _cameras[KeyOf(player)] = _comp; // Amedo 2026-12-04
        uint comp12 = Camera.Alloc(0x20, "crash comp12"); // Amedo 2026-09-29
        Memory.U(comp12 + 0x18, _c);
        Memory.U(_inst + 0xD8 + 0xC * 4, comp12);
        Memory.U(_inst + 0xD8 + 0x16 * 4, _comp);
        Camera.CreateGlobals(_inst, Camera.Handle(_comp + 0x20));
        Camera.CodeObject = code => _by?.CameraCodeObject(code) is { } o ? Proxy(o) : 0u;
        Camera.CodePosition = code => _by?.CameraCodePosition(code) is { } p ? new Vector4(p, 1f) : null;
        Camera.AgentPath = index => _by?.PathAt(index);
        world.CutsceneCamera = this;
        Camera.Rumble = (word, seconds) =>
        {
            world.Pad1?.RumbleSet_2B36D0(word, seconds); // Amedo
            Rumble?.Invoke(((word >> 7) & 0xFF) / 255f, seconds);
        };
        Camera.ShakeInit_26F508(GameCamera.Shake);
        Camera.ShakeTarget_177A90(Camera.Handle(_comp + 0x20));
        world.CameraImpulse = (strength, falloff, source) => Camera.Impulse_26F5E8(strength, falloff, GameCamera.Shake, new Vector4(source, 1f));
        world.CameraImpulseAxes = (ax, ay, az, falloff, source) => Camera.ImpulseAxes_26F7E8(ax, ay, az, falloff, GameCamera.Shake, new Vector4(source, 1f));
        world.Rumble_27B4F0 = Camera.Rumble_27B4F0; // Amedo
        FovDegrees = Memory.I(_c9 + 0x1C) * 360f / 65536f;
        Near = Memory.F(_c9 + 0x24);
        Far = Memory.F(_c9 + 0x28);
    }

    public void UpdatePlayerValues(PlayerCameraValues values) => Camera.UpdatePlayerValues(values, _cameras.Values.Select(comp => comp + 0x50)); // Amedo 2026-12-04

    public static RuntimeGameCamera? Create(AgentLabWorld world, PlayerCameraValues? playerValues = null)
    {
        if (world.PlayerCharacter is not { } c || world.Player is not { } player) return null;
        return new RuntimeGameCamera(world, c, player, player.GameMatrix, playerValues); // Amedo 2026-12-04
    }

    // 2026-12-04
    public void LeftChunk_1729C8()
    {
        foreach (uint comp in _cameras.Values) ReleaseFollowed(comp);
        _followed = null; // Amedo 2026-12-04
    }

    // 2026-12-04
    private void ReleaseFollowed(uint comp)
    {
        uint obj = Camera.Handle(comp + 0x20);
        if (obj == 0) return;
        Camera.DestroyInstance_197328(obj);
        Camera.RemoveReference_11C118(comp + 0x20);
        Memory.U(comp + 0x20, 0);
    }

    // 2026-12-04
    public void Step_17B3F8()
    {
        Camera.SetTime((uint)_world.NowTicks, 0); // Amedo 2026-12-04
        foreach (var (key, comp) in _cameras.ToList())
        {
            if (_world.Find(key.Section, key.Id) is not { } agent || agent.Destroyed) // Amedo 2026-12-04
            {
                _cameras.Remove(key);
                continue;
            }
            if (!agent.InChunk_A0 || Camera.Handle(comp + 0x20) != 0) continue; // Amedo 2026-12-04
            RestartCamera(comp, agent);
        }
        if (_world.PlayerCharacter is { } c && _world.Player is { } player) Sync(c, player.GameMatrix); // Amedo 2026-12-04
        for (int i = 0; i < _zoneTargets.Count; i++) // Amedo 2026-12-04
        {
            var (agent, node, zone) = _zoneTargets[i];
            if (_world.Find(agent.Instance.Section, agent.Instance.Source.GetID()) is { } now) _zoneTargets[i] = (now, node, zone); // Amedo 2026-12-15
        }
        _bound = null; // Amedo 2026-12-04
    }

    // 2026-12-04
    public void StepFollowNode_17B3F8(AgentLabAgent agent)
    {
        if (!agent.InChunk_A0 || !_cameras.TryGetValue(KeyOf(agent), out uint comp)) return;
        Camera.SetTime((uint)_world.NowTicks, 0); // Amedo 2026-12-04
        RestartCamera(comp, agent);
        if (_world.PlayerCharacter is { } c && _world.Player is { } player) Sync(c, player.GameMatrix); // Amedo 2026-12-04
    }

    // 2026-12-04
    private void RestartCamera(uint comp, AgentLabAgent agent)
    {
        if (agent.OwnCharacter is { } owner) Sync(owner, agent.GameMatrix); // Amedo 2026-12-04
        Camera.RemoveReference_11C118(comp + 0x20); // 2026-12-04
        Memory.U(comp + 8, Memory.U(GameCamera.TimeStruct + 4));
        if (agent.Chunk?.Collision is { } collision) Camera.Collision = collision; // 2026-12-05
        Camera.PlayerComponentInit_17B310(comp, _inst, _c);
    }

    // Amedo 2026-12-04
    public uint ActiveCamera => Camera.Handle(Camera.G + 0x200);
    public bool HasActiveCamera => ActiveCamera != 0;
    public Matrix4x4 ActivePose => ActiveCamera is var a && a != 0 && a != Camera.Handle(_comp + 0x20) ? Memory.M(Memory.U(a + 8)) : ShownPose;
    // Amedo 2026-12-11
    private uint ListenerNode_30A520 => ActiveCamera is var a && a != 0 ? Memory.U(a + 8) : 0u;

    // Amedo 2026-12-11
    public Matrix4x4 ListenerMatrix_18AFA8()
    {
        uint node = ListenerNode_30A520;
        if (node == 0) return Matrix4x4.Identity;
        Camera.NodeRefresh_18AFA8(node);
        return Memory.M(node);
    }

    // Amedo 2026-12-11
    public Vector4? ListenerPosition_22EA78()
    {
        uint node = ListenerNode_30A520;
        if (node == 0) return null;
        ulong flags = Memory.Q(node + 0x60);
        if ((flags & 4) != 0)
        {
            Memory.V(node + 0x40, Memory.V(node + 0x30));
            Memory.Q(node + 0x60, flags & ~1UL & ~4UL);
        }
        return Memory.V(node + 0x40);
    }

    public float ActiveFov => ActiveCamera is var a && a != 0 && a != Camera.Handle(_comp + 0x20)
        ? Memory.I(Camera.CameraComponent(a) + 0x1C) * 360f / 65536f : ShownFov;

    // 2026-12-15
    public void LoadZonesOf_26DF60(WorldChunk chunk, BaseTwinSection cameras, BaseTwinSection? instances, long order)
    {
        for (int i = 0; i < cameras.GetItemsAmount(); i++)
            if (cameras.GetItem(i) is PS2AnyCamera cam) AddZone(cam, instances, chunk, order + i);
    }

    // Amedo 2026-12-15
    public void DropZonesOf(WorldChunk? chunk)
    {
        for (int i = _zones.Count - 1; i >= 0; i--)
        {
            var z = _zones[i];
            if (chunk is not null && !ReferenceEquals(z.Chunk, chunk)) continue;
            _world.RemoveZoneCell(z.Cell);
            _zoneTargets.RemoveAll(t => t.Zone == z.Address);
            _overlapping.Remove(z.Address);
            _zones.RemoveAt(i);
        }
        _zoneIndex.Clear();
        for (int i = 0; i < _zones.Count; i++) _zoneIndex[_zones[i].Cam] = i;
    }

    // 2026-12-15
    public void TakeChosenCamera_15E9D8()
    {
        if (_comp == 0) return; // Amedo
        Camera.ZoneRequestReset_15E9D8(_comp + 0x30);
        _overlapping.Clear(); // Amedo
    }

    // 2026-12-15
    public void OfferCamera(ZoneCell zone)
    {
        if (_comp == 0) return; // Amedo
        if (((Memory.Q(zone.Address + 0x18) >> 20) & 1) == 0) return;
        _overlapping.Add(zone.Address); // Amedo
        Camera.ZoneRequest_15E9F0(_comp + 0x30, zone.Address, zone.Priority, _c);
    }

    // 2026-12-04
    private static uint ZoneFlags_27DB90(uint header, uint act)
    {
        uint flags = header & 0xFF;
        if (((header >> 12) & 1) != 0 || (act & 1) != 0) flags |= (uint)LayoutTrigger.CharacterFlag;
        return flags | 0x40000u;
    }

    private void AddZone(PS2AnyCamera cam, BaseTwinSection? instances, WorldChunk chunk, long order)
    {
        uint zd = Camera.Alloc(0x90, "zone data");
        var m = Memory;
        WriteZoneData(zd, cam); // Amedo 2026-11-30
        m.U(zd + 8, AddSub(cam.MainCamera1)); // Amedo 2026-09-29
        m.U(zd + 0xC, AddSub(cam.MainCamera2));
        uint obj = Camera.Alloc(0x180, "zone object");
        var t = cam.CamTrigger;
        m.U(obj + 0x18, ZoneFlags_27DB90(t.Header, (uint)t.ObjectActivatorMask)); // 2026-12-04
        m.U(obj + 0x170, zd);
        m.V(obj + 0x40, new Vector4(t.Position.X, t.Position.Y, t.Position.Z, 1f));
        int count = 0; // Amedo 2026-09-29
        if (instances is not null)
            foreach (var id in t.Instances)
            {
                if (count >= 32 || _world.Find(instances, id) is not { } agent) continue;
                uint inst = Camera.Alloc(0x160, "zone target instance");
                uint node = Camera.Alloc(0x70, "zone target node");
                m.U(inst + 8, node);
                _zoneTargets.Add((agent, node, obj)); // Amedo 2026-12-15
                m.U(obj + 0xE4 + (uint)count * 4, inst);
                count++;
            }
        m.B(obj + 0x19, (byte)count);
        var position = new Vector4(t.Position.X, t.Position.Y, t.Position.Z, t.Position.W); // Amedo 2026-11-30
        var rotation = new Vector4(t.Rotation.X, t.Rotation.Y, t.Rotation.Z, t.Rotation.W);
        var scale = new Vector4(t.Scale.X, t.Scale.Y, t.Scale.Z, t.Scale.W);
        var (hull, matrix) = ZoneBox(position, rotation, scale);
        var bounds = hull.Bounds(matrix);
        var cell = new ZoneCell { Address = obj, Priority = m.U(obj + 0x18) & 0xFF, Hull = hull, Matrix = matrix, Order = order }; // 2026-12-15
        _world.PlaceZoneCell(cell, chunk, bounds.Min, bounds.Max); // 2026-12-15
        _zoneIndex[cam] = _zones.Count;
        _zones.Add(new Zone(obj, hull, matrix, bounds, cell.Priority, cam.GetID(), position, rotation, scale, cell, chunk, cam)); // Amedo 2026-12-15
    }

    // Amedo 2026-11-30
    private static (ConvexHull Hull, Matrix4x4 Matrix) ZoneBox(Vector4 position, Vector4 rotation, Vector4 scale)
    {
        var half = new Vector3(scale.X, scale.Y, scale.Z);
        var hull = ConvexHull.Box(-half, half);
        var matrix = Matrix4x4.CreateFromQuaternion(new Quaternion(rotation.X, rotation.Y, rotation.Z, rotation.W))
                   * Matrix4x4.CreateTranslation(position.X, position.Y, position.Z);
        return (hull, matrix);
    }

    // Amedo 2026-11-30
    public void RefreshZone(PS2AnyCamera cam, Vector4 position, Vector4 rotation, Vector4 scale, bool subs)
    {
        if (!_zoneIndex.TryGetValue(cam, out int i)) return;
        var z = _zones[i];
        uint zd = Memory.U(z.Address + 0x170);
        WriteZoneData(zd, cam);
        if (subs)
        {
            RefreshSub(Memory.U(zd + 8), cam.MainCamera1);
            RefreshSub(Memory.U(zd + 0xC), cam.MainCamera2);
        }
        uint priority = cam.CamTrigger.Header & 0xFF;
        if (priority != z.Priority)
        {
            Memory.B(z.Address + 0x18, (byte)priority);
            _zones[i] = z = z with { Priority = priority };
            z.Cell.Priority = priority; // Amedo 2026-12-15
        }
        if (position == z.Position && rotation == z.Rotation && scale == z.Scale) return;
        var (hull, matrix) = ZoneBox(position, rotation, scale);
        Memory.V(z.Address + 0x40, new Vector4(position.X, position.Y, position.Z, 1f));
        var bounds = hull.Bounds(matrix); // Amedo 2026-12-15
        _zones[i] = z with { Hull = hull, Matrix = matrix, Bounds = bounds, Position = position, Rotation = rotation, Scale = scale };
        z.Cell.Hull = hull; // Amedo 2026-12-15
        z.Cell.Matrix = matrix;
        _world.PlaceZoneCell(z.Cell, z.Chunk, bounds.Min, bounds.Max);
    }

    // Amedo 2026-12-09
    private static Vector4 ZeroDenormals(Twinsanity.TwinsanityInterchange.Common.Vector4 v) =>
        new(GameMath.ZeroDenormal(v.X), GameMath.ZeroDenormal(v.Y), GameMath.ZeroDenormal(v.Z), GameMath.ZeroDenormal(v.W));

    // Amedo 2026-11-30
    private void WriteZoneData(uint zd, PS2AnyCamera cam)
    {
        var m = Memory;
        m.U(zd, cam.CameraHeader);
        m.U(zd + 4, cam.UnkShort); // Amedo 2026-10-06
        m.F(zd + 0x10, GameMath.ZeroDenormal(cam.UnkFloat1)); // Amedo 2026-12-09
        m.V(zd + 0x20, ZeroDenormals(cam.UnkVector1)); // Amedo 2026-12-09
        m.V(zd + 0x30, ZeroDenormals(cam.UnkVector2)); // Amedo 2026-12-09
        m.F(zd + 0x40, GameMath.ZeroDenormal(cam.UnkFloat2)); // Amedo 2026-12-09
        m.F(zd + 0x44, GameMath.ZeroDenormal(cam.UnkFloat3)); // Amedo 2026-12-09
        m.U(zd + 0x48, cam.UnkInt1);
        m.U(zd + 0x4C, cam.UnkInt2);
        m.U(zd + 0x50, cam.UnkInt3);
        m.U(zd + 0x54, cam.UnkInt4);
        m.U(zd + 0x58, cam.UnkInt5);
        m.U(zd + 0x5C, cam.UnkInt6);
        m.F(zd + 0x60, GameMath.ZeroDenormal(cam.UnkFloat4)); // Amedo 2026-12-09
        m.F(zd + 0x64, GameMath.ZeroDenormal(cam.UnkFloat5)); // Amedo 2026-12-09
        m.F(zd + 0x68, GameMath.ZeroDenormal(cam.UnkFloat6)); // Amedo 2026-12-09
        m.F(zd + 0x6C, GameMath.ZeroDenormal(cam.UnkFloat7)); // Amedo 2026-12-09
        m.U(zd + 0x70, cam.UnkInt7);
        m.U(zd + 0x74, cam.UnkInt8);
        m.U(zd + 0x78, cam.UnkInt9);
        m.F(zd + 0x7C, GameMath.ZeroDenormal(cam.UnkFloat8)); // Amedo 2026-12-09
        m.B(zd + 0x80, cam.UnkByte);
    }

    // Amedo 2026-11-30
    private void RefreshSub(uint a, CameraSubBase? sub)
    {
        if (a == 0 || sub is null) return;
        Memory.U(a, sub.UnkInt);
        Memory.F(a + 4, sub.UnkFloat1);
        Memory.F(a + 8, sub.UnkFloat2);
        Camera.SubCameras[a] = SubCamera.Create(sub);
    }

    // Amedo 2026-09-29
    private uint AddSub(CameraSubBase? sub)
    {
        if (sub is null) return 0;
        uint a = Camera.Alloc(0x30, "zone sub-camera");
        Memory.U(a, sub.UnkInt);
        Memory.F(a + 4, sub.UnkFloat1);
        Memory.F(a + 8, sub.UnkFloat2);
        Camera.SubCameras[a] = SubCamera.Create(sub);
        return a;
    }

    private void Sync(CharacterController c, Matrix4x4 crash)
    {
        var m = Memory;
        m.M(_node, crash);
        m.V(_node + 0x40, new Vector4(crash.Translation, 1f));
        m.V(_node + 0x50, ToV(Quaternion.CreateFromRotationMatrix(crash)));
        m.Q(_node + 0x60, 0);
        m.V(_c + 0x60, new Vector4(c.Velocity, 1f)); // Amedo
        m.Q(_c + 0x70, c.State70);
        m.U(_c + 0xB0, c.Link is not null ? 1u : 0u); // Amedo
        if (c.Vehicle is { } vehicle) // Amedo 2026-09-29
        {
            m.U(_c + 0xB8, _vehicle);
            m.M(_vehicle + 0x10, vehicle.Frame);
            m.F(_vehicle + 0xEC, vehicle switch { Character.Vehicles.RollerBrawl ball => ball.CloudScale, Character.Vehicles.Humiliskate board => board.Reach, _ => 0f }); // Amedo
        }
        else m.U(_c + 0xB8, 0);
        m.V(_c + 0xD0, new Vector4(c.GroundPoint, 1f));
        m.F(_c + 0x278, c.CenterOffset);
        m.F(_c + 0x300, 0f);
        m.I(_motion + 0x14, c.MotionFlags);
        SyncFollowed(); // Amedo
        foreach (var (agent, node, _) in _zoneTargets) // Amedo 2026-12-15
        {
            var g = agent.GameMatrix;
            m.M(node, g);
            m.V(node + 0x40, new Vector4(g.Translation, 1f));
            m.V(node + 0x50, ToV(Quaternion.CreateFromRotationMatrix(g)));
            m.Q(node + 0x60, 0);
        }
    }

    private static Vector4 ToV(Quaternion q) => new(q.X, q.Y, q.Z, q.W);

    // Amedo 2026-09-29
    private uint Proxy(AgentLabAgent agent)
    {
        if (!_proxies.TryGetValue(agent, out uint obj))
        {
            obj = Camera.Alloc(0x80, "cutscene target");
            Memory.U(obj + 8, Camera.Alloc(0x70, "cutscene target node"));
            _proxies[agent] = obj;
            _proxyAgents[obj] = agent;
        }
        SyncProxy(obj, agent);
        return obj;
    }

    private void SyncProxy(uint obj, AgentLabAgent agent)
    {
        var m = Memory;
        uint node = m.U(obj + 8);
        var g = agent.GameMatrix;
        m.M(node, g);
        m.V(node + 0x40, new Vector4(g.Translation, 1f));
        m.V(node + 0x50, ToV(Quaternion.CreateFromRotationMatrix(g)));
        m.Q(node + 0x60, 0);
        agent.LocalBox(out var min, out var max);
        m.V(obj + 0x60, min);
        m.V(obj + 0x70, max);
    }

    private void SyncShotTargets()
    {
        for (uint n = 0; n < 2; n++)
            if (_proxyAgents.TryGetValue(Memory.U(Camera.G + 0x254 + n * 4), out var a)) SyncProxy(Memory.U(Camera.G + 0x254 + n * 4), a);
    }

    private string Tag(IReadOnlyList<uint> args, int op) => string.Create(System.Globalization.CultureInfo.InvariantCulture,
        $"[cutcam {_world.Now:0.00}s] {op} 0x{(args.Count > 0 ? args[0] : 0u):X8}");

    public void ToggleCutsceneCamera_111520(IReadOnlyList<uint> args)
    {
        if (_world.PlayerCharacter is { } c && _world.Player is { } player) Sync(c, player.GameMatrix);
        Camera.LoadCommand(args);
        Camera.ToggleCutsceneCamera_111520();
        _world.Log?.Invoke($"{Tag(args, 594)} t {(args.Count > 1 ? BitConverter.UInt32BitsToSingle(args[1]) : 0f):0.##}s -> camera {Camera.CameraIndex}"); // Amedo 2026-09-29
    }

    public void CutsceneTargets_1118C8(AgentLabAgent by, IReadOnlyList<uint> args)
    {
        _by = by;
        Camera.LoadCommand(args);
        Camera.CutsceneTargets_1118C8();
        _by = null;
        uint g = Camera.G;
        string Name(uint o)
        {
            if (o == 0) return "-";
            if (!_proxyAgents.TryGetValue(o, out var a)) return $"0x{o:X}";
            var p = Memory.V(Memory.U(o + 8) + 0x40);
            return string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"{a.Entity.Name} ({p.X:0.##},{p.Y:0.##},{p.Z:0.##}) box y {Memory.F(o + 0x64):0.##}..{Memory.F(o + 0x74):0.##} w {Memory.F(o + 0x6C):0.##}");
        }
        _world.Log?.Invoke($"{Tag(args, 595)} by {by.Entity.Name}: 1 {Name(Memory.U(g + 0x254))} 2 {Name(Memory.U(g + 0x258))} flags 0x{Memory.Q(g + 0x250):X}");
    }

    public void CutsceneShot_110360(List<uint> args)
    {
        SyncShotTargets();
        Camera.LoadCommand(args);
        Camera.CutsceneShot_110360();
        if (args.Count > 11) args[11] = Memory.U(Camera.Command + 0x38);
        uint g = Camera.G;
        var t = Memory.V(g + 0x3C0);
        var e = Memory.V(g + 0x440);
        _world.Log?.Invoke(string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{Tag(args, 591)} eye ({e.X:0.##},{e.Y:0.##},{e.Z:0.##}) at ({t.X:0.##},{t.Y:0.##},{t.Z:0.##}) in {Memory.I(g + 0x3E0 + 0x7C) / 9000f:0.##}s"));
    }

    private AgentLabAgent? _followed; // Amedo
    private uint _followedObj;

    // Amedo
    public void SetCamera_10F1D0(uint flags, int angle, float value)
    {
        Camera.SetCamera_10F1D0(flags, angle, value);
        _world.Log?.Invoke($"[cutcam {_world.Now:0.00}s] 559 camera channels: flags 0x{flags & 3:X}, angle {angle}, value {value} (0x10F1D0)");
    }

    // Amedo
    public void Prepare_27DEC0() => Camera.CutDirectorPrepare_27DEC0(Camera.G + 0x210);
    // Amedo
    public void PlayerCameraReset_15E538()
    {
        if (_world.PlayerCharacter is { } c && _world.Player is { } player) Sync(c, player.GameMatrix); // Amedo 2026-11-17
        Camera.PlayerCameraReset_15E538(_comp + 0x50);
    }

    // Amedo
    public void CameraFocusObject_10F2D8(AgentLabAgent? focus)
    {
        uint obj;
        if (focus is null || ReferenceEquals(focus, _world.Player))
        {
            obj = Camera.PlayerObject();
            _followed = null;
        }
        else
        {
            if (!ReferenceEquals(_followed, focus))
            {
                _followedObj = Camera.Alloc(0x180, "camera follow object");
                Memory.U(_followedObj + 8, Camera.Alloc(0x70, "camera follow node"));
                _followed = focus;
            }
            SyncProxy(_followedObj, focus);
            obj = _followedObj;
        }
        if (Camera.Handle(_comp + 0x1A4) == obj) return;
        Memory.U(_comp + 0x1A4, obj == 0 ? 0u : Camera.HandleOf(obj));
        _world.Log?.Invoke($"[cutcam {_world.Now:0.00}s] {(focus is null ? 607 : 606)} the follow camera looks at {(_followed is { } f ? f.Entity.Name : "the player")} (0x10F2D8, node +0x1A4)");
    }

    // Amedo
    public void CameraNodeSetTarget_120110(AgentLabAgent target)
    {
        if ((Memory.Q(_comp + 0x30) & 0x80) != 0) return;
        uint obj;
        if (ReferenceEquals(target, _world.Player))
        {
            obj = Camera.PlayerObject();
            _followed = null;
        }
        else
        {
            if (!ReferenceEquals(_followed, target))
            {
                _followedObj = Camera.Alloc(0x180, "camera follow object");
                Memory.U(_followedObj + 8, Camera.Alloc(0x70, "camera follow node"));
                _followed = target;
            }
            SyncProxy(_followedObj, target);
            obj = _followedObj;
        }
        uint rig = _comp + 0x50;
        Memory.Q(rig + 0x150, ((Memory.Q(rig + 0x150) & ~0x21UL) | 0x20 | 0x2000) & ~0x8000UL);
        Memory.B(rig + 0x141, 0);
        if (Camera.Handle(rig + 0x154) != obj) Memory.U(rig + 0x154, obj == 0 ? 0u : Camera.HandleOf(obj));
        Memory.Q(rig + 0x338, (Memory.Q(rig + 0x338) | 0x40) & ~0x80UL);
        Memory.Q(rig + 0x330, (Memory.Q(rig + 0x330) & ~0x2000UL) | 0x2000);
        Memory.B(rig + 0x320, 0);
        _world.Log?.Invoke($"[cutcam {_world.Now:0.00}s] 623 the follow camera rig targets {target.Entity.Name} (0x1433F8)");
    }

    private void SyncFollowed()
    {
        if (_followed is null) return;
        if (_followed.Destroyed || _followed.Released)
        {
            CameraFocusObject_10F2D8(null);
            return;
        }
        SyncProxy(_followedObj, _followed);
    }

    // Amedo
    public void CameraNode_1201B8(int op, IReadOnlyList<uint> args)
    {
        Camera.LoadCommand(args);
        switch (op)
        {
            case 626: Camera.CameraNodeEnableFlags_1201B8(); break;
            case 627: Camera.CameraNodeClearFlags_111A90(); break;
            case 628: Camera.SetCameraNodeValue_111C68(); break;
            case 560: Camera.RestoreCameraDefaults_11FDC0(); break;
            case 652: Camera.CameraTopdownMode_112060(); break; // Amedo
        }
        _world.Log?.Invoke($"{Tag(args, op)} follow node: positioner flags 0x{Memory.Q(_comp + 0x380):X} target flags 0x{Memory.Q(_comp + 0x1A0):X} 0x630 0x{Memory.Q(_comp + 0x630):X}");
    }

    private static float Axis(CharacterPad pad, int slot) => RigBindings.AxisValue_2B32C0(pad, slot); // 2026-12-14

    private static float Button(CharacterPad pad) => RigBindings.Pressure_2B3128(pad, 0); // 2026-12-14

    public void Update(CharacterPad pad, uint dtTicks)
    {
        if (_world.PlayerCharacter is not { } c || _world.Player is not { } player) return;
        int mode = _world.RespawnMode != 0 ? _world.RespawnMode : _world.GameMode;
        bool play = mode == AgentLabWorld.ModePlay || mode == AgentLabWorld.ModeExitCutscene; // Amedo 2026-09-29
        bool cutscene = mode == AgentLabWorld.ModeCutscene || mode == AgentLabWorld.ModeCutsceneAlt || Camera.CameraIndex != 0;
        if (!play && !cutscene) return;
        Sync(c, player.GameMatrix);
        if (!ReferenceEquals(c, _bound)) // Amedo 2026-12-04
        {
            _bound = c;
            FollowNodeOf(player);
        }
        if (_c9 == 0 || Camera.Handle(_comp + 0x20) == 0) return; // Amedo 2026-12-04
        Camera.SetTime((uint)_world.NowTicks, dtTicks);
        if (play) PlayUpdate(pad, c);
        else Camera.PlayerCameraUpdate_172A48(_comp, GameCamera.TimeStruct, _inst, _c); // Amedo 2026-11-09
        FinishUpdate(Memory.U(Camera.Handle(_comp + 0x20) + 8));
    }

    // Amedo 2026-12-04
    private void FollowNodeOf(AgentLabAgent player)
    {
        var key = KeyOf(player);
        if (!_cameras.TryGetValue(key, out uint comp))
        {
            comp = Camera.CreatePlayerCamera(_inst, _c);
            _cameras[key] = comp;
        }
        _comp = comp;
        _c9 = Camera.CameraComponent(Camera.Handle(_comp + 0x20));
        Memory.U(_inst + 0xD8 + 0x16 * 4, _comp);
    }

    // 2026-12-14
    public bool ControlsLocked_162F68() => Camera.Component_192118(_inst, 0x16) is var comp && comp != 0 && ((Memory.Q(comp + 0x30) >> 4) & 1) != 0;

    // Amedo 2026-12-04
    public void SwitchPlayerCamera_177A90()
    {
        if (_world.PlayerCharacter is not { } c || _world.Player is not { } player) return;
        Sync(c, player.GameMatrix);
        _bound = c;
        SwitchCamera_177A90(player);
    }

    // 2026-12-04
    private void SwitchCamera_177A90(AgentLabAgent player)
    {
        FollowNodeOf(player);
        if (Camera.Handle(_comp + 0x1A4) != _inst)
        {
            Camera.RemoveReference_11C118(_comp + 0x1A4);
            Memory.U(_comp + 0x1A4, Camera.HandleOf(_inst));
        }
        uint obj = Camera.Handle(_comp + 0x20);
        if (obj == 0) return;
        Camera.SetActiveCamera_177A90(obj);
        Camera.ShakeTarget_177A90(obj);
        FovDegrees = Memory.I(_c9 + 0x1C) * 360f / 65536f;
        Near = Memory.F(_c9 + 0x24);
        Far = Memory.F(_c9 + 0x28);
    }

    // Amedo 2026-09-29
    private void PlayUpdate(CharacterPad pad, CharacterController c)
    {
        Camera.SetInput(_comp + 0x50, Axis(pad, 0), Axis(pad, 1), Axis(pad, 2), Axis(pad, 3), Axis(pad, 4), Button(pad), 0f, 0f);
        c.LookStickX = Axis(pad, 0); // Amedo 2026-09-29
        c.LookStickY = Axis(pad, 1);
        Camera.PlayerCameraUpdate_172A48(_comp, GameCamera.TimeStruct, _inst, _c);
    }

    // Amedo 2026-09-29
    private void FinishUpdate(uint node)
    {
        Camera.NodeRefresh_18AFA8(node);
        var (pose, fov) = Camera.CameraUpdate_26FD80(_c9, GameCamera.TimeStruct, Memory.M(node));
        Memory.U(_c9 + 0x18, Memory.U(_c9 + 0x18) | 1);
        Memory.I(_c9 + 0x1C, fov);
        Camera.NodeSetMatrix_18AF40(node, pose);
        _pose = pose;
        FovDegrees = fov * 360f / 65536f;
    }

    public void Warp(Matrix4x4 transform)
    {
        if (_c9 != 0 && Camera.Handle(_comp + 0x20) != 0) Camera.CameraTransform_27B760(_c9, transform); // Amedo 2026-12-04
        _pose *= transform; // Amedo 2026-10-02
        _prevPose *= transform; // Amedo 2026-11-14
    }

    // Amedo 2026-09-29
    public string DescribeZone(uint address)
    {
        foreach (var z in _zones)
        {
            if (z.Address != address) continue;
            uint zd = Memory.U(z.Address + 0x170);
            string Sub(uint a) => a == 0 ? "-" : Camera.SubCameras.TryGetValue(a, out var s) ? s.Kind.ToString() : $"0x{Memory.U(a):X}";
            var t = z.Matrix.Translation;
            return string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"zone 0x{address:X} id {z.Id} (#{_zones.IndexOf(z)}) at ({t.X:0.##},{t.Y:0.##},{t.Z:0.##}) box ({z.Bounds.Min.X:0.#},{z.Bounds.Min.Y:0.#},{z.Bounds.Min.Z:0.#})..({z.Bounds.Max.X:0.#},{z.Bounds.Max.Y:0.#},{z.Bounds.Max.Z:0.#}) prio {z.Priority} header 0x{Memory.Q(zd):X} subs {Sub(Memory.U(zd + 8))}/{Sub(Memory.U(zd + 0xC))}");
        }
        return $"zone 0x{address:X} (unknown)";
    }

    // Amedo 2026-10-06
    public int CameraIndex => Camera.CameraIndex;

    // Amedo 2026-10-06
    public bool ZoneShape(uint address, out ConvexHull hull, out Matrix4x4 matrix)
    {
        foreach (var z in _zones)
        {
            if (z.Address != address) continue;
            hull = z.Hull;
            matrix = z.Matrix;
            return true;
        }
        hull = null!;
        matrix = default;
        return false;
    }

    // Amedo 2026-10-06
    public string? ZoneLabel(uint address)
    {
        for (int i = 0; i < _zones.Count; i++)
        {
            var z = _zones[i];
            if (z.Address != address) continue;
            uint zd = Memory.U(z.Address + 0x170);
            string Sub(uint a) => a == 0 ? "-" : Camera.SubCameras.TryGetValue(a, out var s) ? s.Kind.ToString() : "?";
            uint s1 = Memory.U(zd + 8), s2 = Memory.U(zd + 0xC);
            return $"Camera_{z.Id:X4} (zone #{i}), priority {z.Priority}, sub cameras: {(s1 == 0 && s2 == 0 ? "none" : $"{Sub(s1)} / {Sub(s2)}")}";
        }
        return null;
    }

    // Amedo 2026-09-28
    public void ReloadZones() => _world.ReloadCameraZones(); // Amedo 2026-12-15
}
