using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo
internal sealed class SplineFollower_121F48
{
    public Vector4 Offset = new(0f, 0f, 0f, 1f);
    public float Gain = 1f;
    public float Turn = 1f;
    public float Unused28; // 2026-12-14
    public float Slope;
}

// Amedo
public sealed partial class AgentLabAgent
{
    private SplineFollower_121F48? _spline;

    private void SetSpline_1196A8(List<uint> a)
    {
        if (_spline is not { } f) return;
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        var root = RootController(); // 2026-12-14
        f.Offset = new Vector4(root.FloatValueOf(Arg(0)), root.FloatValueOf(Arg(1)), root.FloatValueOf(Arg(2)), 1f); // 2026-12-14
        f.Gain = root.FloatValueOf(Arg(3)); // 2026-12-14
        f.Turn = root.FloatValueOf(Arg(4)); // 2026-12-14
        f.Unused28 = root.FloatValueOf(Arg(5)); // 2026-12-14
        f.Slope = root.FloatValueOf(Arg(6)); // 2026-12-14
    }

    // 2026-12-18
    private void SplineUpdate_118E48(SplineFollower_121F48 f)
    {
        if (_paths.Count == 0 || _paths[0] is not { } path || World.Player is not { } player) return;
        float seconds = GameMath.Ps2Mul((int)ContextClock_197618().Advance_08, World.Clocks.SecondsPerClockUnit_3097E0);
        var held = player.Place;
        held.SyncPosition();
        var place = Place;
        place.SyncPosition();
        float heldAlong = path.Closest(held.Position, out Vector4 cp); // 2026-12-18
        float along = path.Closest(place.Position, out Vector4 cm); // 2026-12-18
        _ = Clamp_18C2A0(heldAlong, 0f, 1f); // 2026-12-18: the original clamps the player's too (0x118FD0), never read
        along = Clamp_18C2A0(along, 0f, 1f); // 2026-12-18
        var dir = path.DirectionAt(along);
        _ = GameMath.Along_185A40(new Vector3(dir.X, dir.Y, dir.Z)); // 2026-12-18: the original faces the direction (0x119008) for an offset point it never reads (0x40($sp))
        _pathAlong = along;
        _pathDirection = dir;
        bool grounded = _physics is { } ctrl && (ctrl.State & PhysicsController.StateHadContact) != 0;
        var tilt = new Vector4(dir.X, GameMath.Ps2Sub(dir.Y, f.Slope), dir.Z, 1f);
        float k = GameMath.InvLength_11C030(2.4999998e-09f, tilt);
        var aim = new Vector3(GameMath.Ps2Add(cm.X, GameMath.Ps2Mul(GameMath.Ps2Mul(tilt.X, k), 6f)),
                              GameMath.Ps2Add(cm.Y, GameMath.Ps2Mul(GameMath.Ps2Mul(tilt.Y, k), 6f)),
                              GameMath.Ps2Add(cm.Z, GameMath.Ps2Mul(GameMath.Ps2Mul(tilt.Z, k), 6f)));
        SteerBodyTowards_22C330(aim, grounded ? GameMath.Ps2Mul(f.Turn, seconds) : GameMath.Ps2Mul(f.Turn, GameMath.Ps2Mul(seconds, 0.3f)), true, 0f);
        if (_physics is { } track)
        {
            Place.RotateAndTranslate_18AFA8(); // 2026-12-18: the original rebuilds the place for RightRigidBody's up row (0x119224)
            GroundTrack(track, seconds);
        }
        var m = PlaceMatrix_18AFA8();
        float dx = GameMath.Ps2Sub(cm.X, cp.X), dy = GameMath.Ps2Sub(cm.Y, cp.Y), dz = GameMath.Ps2Sub(cm.Z, cp.Z);
        float dist = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(dx, dx), GameMath.Ps2Mul(dy, dy)), GameMath.Ps2Mul(dz, dz)));
        float speed = GameMath.Ps2Add(_chaseCurrentSpeed, GameMath.Ps2Mul(GameMath.Ps2Mul(GameMath.Ps2Sub(dist, f.Offset.Z), f.Gain), seconds));
        var velocity = new Vector3(GameMath.Ps2Mul(m.M31, speed), GameMath.Ps2Mul(m.M32, speed), GameMath.Ps2Mul(m.M33, speed));
        _motion.StartVelocity_30 = _motion.Velocity_20;
        if (grounded) _motion.Velocity_20 = new Vector4(velocity, m.M34);
        else
        {
            _velocity.X = velocity.X;
            _velocity.Z = velocity.Z;
        }
        var move = ClampToRadius(GameMath.Ps2Mul(velocity, seconds));
        if (place.MoveBy(new Vector4(move, 0f))) PlaceMoved();
        _keep88 |= 0x10;
    }

    private float SplineGap_225338()
    {
        if (AwakeSlot118() is not { } t || CurrentPath is not { } path) return -1f;
        var place = t.Place; // 2026-12-16
        place.SyncPosition(); // 2026-12-16
        float along = Clamp_18C2A0(path.Closest(place.Position, out Vector4 _), 0f, 1f); // 2026-12-16
        return MathF.Abs(GameMath.Ps2Mul(GameMath.Ps2Sub(along, _pathAlong), path.TotalLength)); // 2026-12-14
    }
}
