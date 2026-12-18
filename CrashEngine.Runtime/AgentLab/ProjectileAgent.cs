using System.Numerics;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.AgentLab;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-10-06
public sealed class ProjectileAgent
{
    public const uint Gravity = 0x40, HomingTimed = 0x80, Homing = 0x100, CharacterGun = 0x200;
    public const ulong KeepVelocity = 0x80000, HasTarget = 0x100000, NoDeflect = 0x200000;

    public readonly record struct Settings(float Scale, float Speed, float HomingTime, float Turn, float TurnScale, float Gravity, uint Flags);

    private const float TargetLift = 0.6f;

    private readonly AgentLabAgent _owner;
    private ulong _c0;
    private Vector3 _velocity;
    private AgentLabAgent? _target;
    private int _stateTicks;
    private float _speed;
    private float _deflected;

    public ProjectileAgent(AgentLabAgent owner) => _owner = owner;

    public AgentLabAgent? Shooter { get; set; }
    public ushort Message { get; set; } = 0xFFFF;
    public int State => (int)(_c0 & 0x1F);
    private int SettingsIndex => (int)((_c0 >> 10) & 0x1F);
    private AgentLabWorld World => _owner.World;
    private Settings S => World.ProjectileSettings(SettingsIndex); // 2026-12-15

    public void SetSettingsIndex(int index) => _c0 = (_c0 & ~0x7C00UL) | (ulong)((index & 0x1F) << 10);

    public void SetFlag(ulong bit, bool on) => _c0 = on ? _c0 | bit : _c0 & ~bit;

    public void SetTarget(AgentLabAgent? target)
    {
        _target = target;
        _c0 |= HasTarget; // 2026-12-04
    }

    public void Launch_11EE18(Vector3 v)
    {
        _velocity = v;
        _c0 |= KeepVelocity;
        _speed = GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(v)); // Amedo 2026-12-11
    }

    // 2026-12-13
    public void Restart_11EE88(long now)
    {
        _owner.ClearTrails();
        _owner.SetLastStep_8(now);
    }

    // Amedo
    public void ApplyState_141C28() => _owner.SetAgentFlags(0x20000);

    // Amedo
    public void CanChangeChunk_11EFB8(Matrix4x4 obj)
    {
        var turned = GameMath.TransformVectorThroughLink_1E9A60(new Vector4(_velocity, 0f), obj, false); // Amedo 2026-12-11
        _velocity = new Vector3(turned.X, turned.Y, turned.Z);
    }

    public bool Request_10C120(ushort id, AgentLabAgent? sender, int now, int advance)
    {
        ushort state = (ushort)(id & 0x7FFF); // 2026-12-13
        if (World.ProjectileStateOfId_11EED8(ref state) == 0) return false; // 2026-12-15
        _owner.SetEventFocus(sender); // Amedo 2026-12-11
        SetState_10A778(state, now, advance); // Amedo 2026-12-11
        return true;
    }

    public void SetState_10A778(int next, int now, int advance)
    {
        int cur = State;
        if (cur != next)
        {
            _c0 = (_c0 & ~0x3E0UL) | ((ulong)cur << 5);
            _c0 = (_c0 & ~0x1FUL) | (uint)(next & 0x1F);
            switch (next)
            {
                case 0:
                    _owner.SetActivityExtra(0);
                    _owner.ClearTrails();
                    _owner.TraceText($"projectile done (state {cur} -> 0)");
                    _owner.Sleep_197508(); // 2026-12-04
                    return;
                case 2:
                    if ((_c0 & KeepVelocity) == 0)
                    {
                        _speed = S.Speed;
                        var place = _owner.Place; // Amedo 2026-12-11
                        place.RotateAndTranslate_18AFA8();
                        var m = place.Matrix;
                        _velocity = new Vector3(GameMath.Ps2Mul(m.M31, _speed), GameMath.Ps2Mul(m.M32, _speed), GameMath.Ps2Mul(m.M33, _speed));
                    }
                    _c0 = (_c0 & ~0x1FUL) | 3;
                    _deflected = 0f;
                    _stateTicks = now;
                    if ((S.Flags & CharacterGun) != 0) Aim_10B910();
                    _owner.TraceText($"projectile launched at {_owner.GamePosition} velocity {_velocity}{(_target is not null ? $" target {_target.Entity.Name}" : "")}");
                    break;
                case 11:
                    _stateTicks = now;
                    _owner.SetRendered(false);
                    _owner.ClearCollidable();
                    _owner.ClearTrails();
                    break;
                case 12:
                    Retarget_10B820(now, advance); // Amedo 2026-12-11
                    _c0 = (_c0 & ~0x1FUL) | 3;
                    break;
            }
        }
        RunPack(State);
    }

    public void Update_10A9C8(int now, int frameTicks)
    {
        switch (State)
        {
            case 2:
                _owner.UpdateTrailsNow();
                break;
            case 3:
                _owner.UpdateTrailsNow();
                Fly_10AAE0(now, frameTicks);
                break;
            case 4: case 5: case 6: case 7: case 8:
                SetState_10A778(11, now, frameTicks);
                break;
            case 11:
                if (0.5f < GameMath.Ps2Mul(now - _stateTicks, World.Clocks.SecondsPerClockUnit_3097E0)) SetState_10A778(0, now, frameTicks); // Amedo 2026-12-11
                break;
        }
    }

    // Amedo 2026-12-12
    private void Fly_10AAE0(int now, int frameTicks)
    {
        float perUnit = World.Clocks.SecondsPerClockUnit_3097E0;
        float flown = GameMath.Ps2Mul(now - _stateTicks, perUnit);
        float step = GameMath.Ps2Mul(frameTicks, perUnit);
        if (2.2f < flown)
        {
            SetState_10A778(8, now, frameTicks);
            return;
        }
        var s = S;
        var place = _owner.Place;
        place.SyncPosition();
        var start = place.Position;
        place.RotateAndTranslate_18AFA8();
        var facing = place.Matrix;
        var way = new Vector3(facing.M31, facing.M32, facing.M33);
        if ((s.Flags & Homing) != 0 && (_c0 & HasTarget) != 0)
        {
            var target = _target is { Destroyed: false } held ? held : null; // 2026-12-04
            if (target is null)
            {
                _c0 &= ~HasTarget;
                way = _velocity;
            }
            else if ((s.Flags & HomingTimed) != 0 && !(flown < s.HomingTime)) way = _velocity;
            else
            {
                var targetPlace = target.Place;
                targetPlace.SyncPosition();
                var aim = targetPlace.Position;
                aim.Y = GameMath.Ps2Add(aim.Y, TargetLift);
                Turn_22C950(GameMath.Ps2Mul(s.Turn, s.TurnScale), s.Turn, aim);
                way = new Vector3(GameMath.Ps2Mul(way.X, _speed), GameMath.Ps2Mul(way.Y, _speed), GameMath.Ps2Mul(way.Z, _speed));
                _velocity = way;
            }
        }
        else
        {
            if ((s.Flags & Gravity) != 0) _velocity.Y = GameMath.Ps2Sub(_velocity.Y, GameMath.Ps2Mul(s.Gravity, step));
            way = _velocity;
        }
        var move = new Vector3(GameMath.Ps2Mul(way.X, step), GameMath.Ps2Mul(way.Y, step), GameMath.Ps2Mul(way.Z, step));
        uint mask = (s.Flags & CharacterGun) != 0 ? 0x27A000u : 0x27B000u;
        var pos = new Vector3(start.X, start.Y, start.Z);
        bool hit = Sweep_280958(pos, ref move, mask, out var other);
        _owner.MoveBy(move);
        if (!hit) return;
        if (other is null)
        {
            _owner.TraceText($"projectile hit the scene at {_owner.GamePosition}");
            SetState_10A778(8, now, frameTicks);
            return;
        }
        if (Message != 0xFFFF) other.Deliver(Message, _owner);
        if ((_c0 & NoDeflect) == 0 && Deflects(other))
        {
            Deflect_10B328(now, frameTicks, other, pos);
            return;
        }
        int state = other.ControllerType switch
        {
            15 => 5,
            13 => 4,
            16 or 18 or 21 => 6,
            12 => 7,
            _ => -1,
        };
        _owner.TraceText($"projectile hit {other.Entity.Name} (component {other.ControllerType}) at {_owner.GamePosition} -> state {state}");
        if (state >= 0) SetState_10A778(state, now, frameTicks);
    }

    private bool Sweep_280958(Vector3 from, ref Vector3 move, uint mask, out AgentLabAgent? other)
    {
        var query = World.StartQuery(0x28, 1, 0x10, true, _owner); // 2026-12-07
        bool hit = _owner.LineOfSight_141320(from, ref move, 0x40, query, mask); // 2026-12-07
        other = AgentLabAgent.HitAgent(query); // 2026-12-07
        return hit;
    }

    private static bool Deflects(AgentLabAgent other) =>
        other.OwnCharacter is { } c ? (c.MotionWord & 0x1000) != 0 : (other.Motion10 & 0x1000) != 0;

    // Amedo 2026-12-11
    private void Deflect_10B328(int now, int frameTicks, AgentLabAgent other, Vector3 from)
    {
        float perUnit = World.Clocks.SecondsPerClockUnit_3097E0;
        float t = GameMath.Ps2Mul(now, perUnit);
        if (!(0.3f < GameMath.Ps2Sub(t, _deflected))) return;
        _deflected = t;
        RunPack(12);
        _owner.Place.RotateAndTranslate_18AFA8();
        var middle = other.BoxMiddle(); // Amedo 2026-12-12
        float ax = GameMath.Ps2Sub(from.X, middle.X), ay = GameMath.Ps2Sub(from.Y, middle.Y), az = GameMath.Ps2Sub(from.Z, middle.Z);
        float sx = GameMath.Ps2Add(Random(0.75f), 0.25f);
        float sy = GameMath.Ps2Add(Random(0.75f), 0.25f);
        float sz = GameMath.Ps2Add(Random(0.75f), 0.25f);
        ax = GameMath.Ps2Mul(ax, sx);
        ay = GameMath.Ps2Mul(ay, sy);
        az = GameMath.Ps2Mul(az, sz);
        float inverse = GameMath.InvLength_11C030(2.4999998e-09f, ax, ay, az);
        var away = new Vector3(GameMath.Ps2Mul(ax, inverse), GameMath.Ps2Mul(ay, inverse), GameMath.Ps2Mul(az, inverse));
        _velocity = GameMath.Reflect_18D920(_velocity, away, false); // 2026-12-06
        inverse = GameMath.InvLength_11C030(2.4999998e-09f, _velocity.X, _velocity.Y, _velocity.Z);
        var dir = new Vector3(GameMath.Ps2Mul(_velocity.X, inverse), GameMath.Ps2Mul(_velocity.Y, inverse), GameMath.Ps2Mul(_velocity.Z, inverse));
        GameMath.Frame_1879D0(dir, out var side, out var up);
        var axes = new Matrix4x4(side.X, side.Y, side.Z, 0f, up.X, up.Y, up.Z, 0f, dir.X, dir.Y, dir.Z, 0f, 0f, 0f, 0f, 1f);
        _owner.SetLocalRotation(GameMath.MatrixToQuat_186900(axes));
        float distance = GameMath.Ps2Mul(_speed, GameMath.Ps2Mul(frameTicks, perUnit));
        _owner.MoveBy(new Vector3(GameMath.Ps2Mul(dir.X, distance), GameMath.Ps2Mul(dir.Y, distance), GameMath.Ps2Mul(dir.Z, distance)));
        _c0 &= ~HasTarget;
        _owner.TraceText($"projectile deflected by {other.Entity.Name} -> velocity {_velocity}");
    }

    // Amedo 2026-12-11
    private void Retarget_10B820(int now, int advance)
    {
        if (_owner.FocusObject is not { } focus) return;
        var place = _owner.Place;
        place.SyncPosition();
        var position = place.Position;
        Deflect_10B328(now, advance, focus, new Vector3(position.X, position.Y, position.Z));
    }

    private void Aim_10B910()
    {
        var shooter = Shooter is { Destroyed: false } s ? s : null;
        var holder = shooter?.AttachedTo ?? shooter;
        World.GunHolder_30A5B0 = holder; // Amedo
        if (holder?.OwnCharacter is not { } c)
        {
            World.Unimplemented("projectile", 0x10B910, "aim without a character holder");
            return;
        }
        if (c.Vehicle?.Velocity is { } carried) // Amedo 2026-12-12
            _velocity = new Vector3(GameMath.Ps2Add(_velocity.X, carried.X), GameMath.Ps2Add(_velocity.Y, carried.Y), GameMath.Ps2Add(_velocity.Z, carried.Z));
        var gun = c.Gun; // Amedo
        Vector3 aim;
        bool found = gun is not null ? gun.AimPoint_14A860(out aim) : Slot118Center(holder, out aim);
        if (!found)
        {
            var operatedPlace = holder.Place; // Amedo 2026-12-12
            operatedPlace.SyncRotation();
            _owner.SetLocalRotation(PlaceTransform.AsQuaternion(operatedPlace.Rotation));
            if (c.HasJump && c.Jump.Phase is >= 12 and <= 14) _owner.TurnByPitch(GameMath.FromValue_11BFA0(90f, 1));
            return;
        }
        var place = _owner.Place; // Amedo 2026-12-12
        place.SyncPosition();
        var pos = place.Position;
        float x = GameMath.Ps2Sub(aim.X, pos.X), y = GameMath.Ps2Sub(aim.Y, pos.Y), z = GameMath.Ps2Sub(aim.Z, pos.Z);
        if (1e-4f < GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(x, x), GameMath.Ps2Mul(y, y)), GameMath.Ps2Mul(z, z)))
        {
            float k = GameMath.InvLength_11C030(2.4999998e-09f, x, y, z);
            var way = new Vector3(GameMath.Ps2Mul(x, k), GameMath.Ps2Mul(y, k), GameMath.Ps2Mul(z, k));
            _owner.SetLocalRotation(GameMath.MatrixToQuat_186900(GameMath.Along_185A40(way)));
        }
        _target = gun?.Target_14A7C0() ?? holder.AimSlot118_14A910(); // Amedo
        _c0 = _target is not null ? _c0 | HasTarget : _c0 & ~HasTarget;
    }

    // Amedo
    private static bool Slot118Center(AgentLabAgent holder, out Vector3 aim)
    {
        aim = default;
        if (holder.AimSlot118_14A910() is not { } t) return false;
        aim = t.BoxMiddle(); // Amedo 2026-12-12
        return true;
    }

    // Amedo 2026-12-11
    private float Turn_22C950(float share, float upShare, Vector4 target)
    {
        var place = _owner.Place;
        place.SyncPosition();
        var here = place.Position;
        float tx = GameMath.Ps2Sub(target.X, here.X), ty = GameMath.Ps2Sub(target.Y, here.Y), tz = GameMath.Ps2Sub(target.Z, here.Z);
        float inverse = GameMath.InvLength_11C030(2.4999998e-09f, tx, ty, tz);
        share = share < 1f ? share : 1f;
        upShare = upShare < 1f ? upShare : 1f;
        tx = GameMath.Ps2Mul(tx, inverse);
        ty = GameMath.Ps2Mul(ty, inverse);
        tz = GameMath.Ps2Mul(tz, inverse);
        place.RotateAndTranslate_18AFA8();
        var m = place.Matrix;
        float fx = m.M31, fy = m.M32, fz = m.M33;
        place.RotateAndTranslate_18AFA8(); // 2026-12-18: the original rebuilds the place again before it reads the up row (0x22CA74)
        m = place.Matrix; // 2026-12-18
        float ux = m.M21, uy = m.M22, uz = m.M23;
        float wx = fx, wy = fy, wz = fz;
        fx = GameMath.Ps2Add(fx, GameMath.Ps2Mul(GameMath.Ps2Sub(tx, fx), share));
        fy = GameMath.Ps2Add(fy, GameMath.Ps2Mul(GameMath.Ps2Sub(ty, fy), upShare));
        fz = GameMath.Ps2Add(fz, GameMath.Ps2Mul(GameMath.Ps2Sub(tz, fz), share));
        if (fx == 0f && fz == 0f) return 0f;
        inverse = GameMath.InvLength_11C030(2.4999998e-09f, fx, fy, fz);
        fx = GameMath.Ps2Mul(fx, inverse);
        fy = GameMath.Ps2Mul(fy, inverse);
        fz = GameMath.Ps2Mul(fz, inverse);
        float sx = -GameMath.Ps2Sub(GameMath.Ps2Mul(fy, uz), GameMath.Ps2Mul(fz, uy));
        float sy = -GameMath.Ps2Sub(GameMath.Ps2Mul(fz, ux), GameMath.Ps2Mul(fx, uz));
        float sz = -GameMath.Ps2Sub(GameMath.Ps2Mul(fx, uy), GameMath.Ps2Mul(fy, ux));
        float rx = GameMath.Ps2Sub(GameMath.Ps2Mul(fy, sz), GameMath.Ps2Mul(fz, sy));
        float ry = GameMath.Ps2Sub(GameMath.Ps2Mul(fz, sx), GameMath.Ps2Mul(fx, sz));
        float rz = GameMath.Ps2Sub(GameMath.Ps2Mul(fx, sy), GameMath.Ps2Mul(fy, sx));
        float turned = GameMath.Ps2Sub(1f, GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(wx, fx), GameMath.Ps2Mul(wy, fy)), GameMath.Ps2Mul(wz, fz)));
        var axes = new Matrix4x4(sx, sy, sz, 1f, rx, ry, rz, 1f, fx, fy, fz, 1f, 0f, 0f, 0f, 1f);
        _owner.SetLocalRotation(GameMath.MatrixToQuat_186900(axes));
        return turned;
    }

    private float Random(float range) => World.Rng.RandomBelowFloat_18C180(range); // Amedo

    private void RunPack(int state)
    {
        if (World.ProjectilePack(SettingsIndex, state) is not { } commands) return;
        foreach (var c in commands)
        {
            if (c is not PS2BehaviourCommand cmd) continue;
            switch (cmd.CommandIndex)
            {
                case 541:
                case 542:
                case 544:
                case 545:
                case 546: _owner.RunPackCommand(cmd); break;
                default: World.Unimplemented("command", cmd.CommandIndex, AgentLabWorld.CommandName(cmd.CommandIndex)); break;
            }
        }
    }
}
