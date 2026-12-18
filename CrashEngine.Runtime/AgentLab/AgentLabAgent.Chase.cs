using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-27
public sealed partial class AgentLabAgent
{
    private const int PacketHomePower = 11;
    private const int PacketBanking = 16;
    private const int PacketDamping = 17;
    private const int PacketMaxBank = 20;

    private float _sqrTolerance;

    // 2026-12-15
    private bool ChaseArrived(out Vector4 here)
    {
        var translator = _moveLeg!;
        var place = Place;
        float tolerance = _sqrTolerance;
        place.SyncPosition();
        here = place.Position;
        if (tolerance == 0f) return false;
        float dx = GameMath.Ps2Sub(here.X, translator.Target_10.X);
        float dy = GameMath.Ps2Sub(here.Y, translator.Target_10.Y);
        float dz = GameMath.Ps2Sub(here.Z, translator.Target_10.Z);
        return GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(dx, dx), GameMath.Ps2Mul(dy, dy)), GameMath.Ps2Mul(dz, dz)) < tolerance;
    }

    // 2026-12-15
    private void ChaseMove(Vector4 move)
    {
        if (Place.MoveBy(move)) PlaceMoved();
        _keep88 |= 0x10;
    }

    // 2026-12-15
    private Vector4 HeldChaseMove(Vector4 move)
    {
        if (_physics is null || (_physics.Flags & (0xFFUL << 32)) == 0) return move;
        var held = HoldRigidBodyMove_2540E8(new Vector3(move.X, move.Y, move.Z));
        return new Vector4(held, move.W);
    }

    // 2026-12-15
    private uint StepGroundChase_2309D0(float elapsed)
    {
        if (ChaseArrived(out _)) return 1;
        var translator = _moveLeg!;
        var target = new Vector3(translator.Target_10.X, translator.Target_10.Y, translator.Target_10.Z);
        bool free = _physics is null || !_physics.Has(PhysicsController.Airborne);
        var physics = _forces!;
        float turned = free ? SteerTowards_22CD68(target, GameMath.Ps2Mul(physics.Parameter0_40, elapsed), physics.Parameter1_44, physics.Parameter3_4C)
                            : SteerBodyTowards_22C330(target, GameMath.Ps2Mul(physics.Parameter0_40, elapsed), false, physics.Parameter1_44);
        float turn = GameMath.Ps2Mul(elapsed, turned);
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        float speed = ChaseSpeed_20F1C0(turn);
        var motion = _motion;
        Vector4 move;
        if (free)
        {
            place.RotateAndTranslate_18AFA8();
            move = new Vector4(place.Matrix.M31, place.Matrix.M32, place.Matrix.M33, place.Matrix.M34);
            move.X = GameMath.Ps2Mul(move.X, speed);
            move.Y = GameMath.Ps2Mul(move.Y, speed);
            move.Z = GameMath.Ps2Mul(move.Z, speed);
            float fall = motion.Velocity_20.Y;
            motion.StartVelocity_30 = motion.Velocity_20;
            motion.Velocity_20 = move;
            motion.Velocity_20.Y = GameMath.Ps2Add(motion.Velocity_20.Y, fall);
        }
        else
        {
            GroundTrack(_physics!, elapsed);
            place.RotateAndTranslate_18AFA8();
            move = new Vector4(place.Matrix.M31, place.Matrix.M32, place.Matrix.M33, place.Matrix.M34);
            move.X = GameMath.Ps2Mul(move.X, speed);
            move.Y = GameMath.Ps2Mul(move.Y, speed);
            move.Z = GameMath.Ps2Mul(move.Z, speed);
            motion.StartVelocity_30 = motion.Velocity_20;
            if ((_physics!.State & PhysicsController.StateHadContact) != 0) motion.Velocity_20 = move;
            else
            {
                motion.Velocity_20.X = move.X;
                motion.Velocity_20.Z = move.Z;
            }
        }
        move.X = GameMath.Ps2Mul(move.X, elapsed);
        move.Y = GameMath.Ps2Mul(move.Y, elapsed);
        move.Z = GameMath.Ps2Mul(move.Z, elapsed);
        ChaseMove(HeldChaseMove(move));
        return 0;
    }

    // 2026-12-15
    private uint StepAirChase_230DF0(float elapsed)
    {
        if (ChaseArrived(out _)) return 1;
        var translator = _moveLeg!;
        var physics = _forces!;
        float turned = SteerBodyTowards_22C330(new Vector3(translator.Target_10.X, translator.Target_10.Y, translator.Target_10.Z),
                                               GameMath.Ps2Mul(physics.Parameter0_40, elapsed), true, physics.Parameter1_44);
        float turn = GameMath.Ps2Mul(elapsed, turned);
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        var move = new Vector4(place.Matrix.M31, place.Matrix.M32, place.Matrix.M33, place.Matrix.M34);
        float speed = ChaseSpeed_20F1C0(turn);
        move.X = GameMath.Ps2Mul(GameMath.Ps2Mul(move.X, speed), elapsed);
        move.Y = GameMath.Ps2Mul(GameMath.Ps2Mul(move.Y, speed), elapsed);
        move.Z = GameMath.Ps2Mul(GameMath.Ps2Mul(move.Z, speed), elapsed);
        ChaseMove(HeldChaseMove(move));
        return 0;
    }

    // 2026-12-15
    private uint StepRiddenAirChase_2310B0(RigidBody body, float dt)
    {
        if (ChaseArrived(out var here)) return 1;
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        var m = place.Matrix;
        var forward = new Vector3(m.M31, m.M32, m.M33);
        var bodyForward = new Vector3(body.World.M31, body.World.M32, body.World.M33);
        // 2026-12-13
        float pull = -GameMath.Ps2Mul(GameMath.Ps2Mul(_forces!.Parameter0_40, dt), GameMath.Ps2Mul(body.Mass, 60f)); // 2026-12-15
        var d = GameMath.Ps2Sub(_moveTarget, new Vector3(here.X, here.Y, here.Z)); // 2026-12-15
        if (d.X == 0f && d.Z == 0f) d.X = 0.01f;
        d = GameMath.Ps2Mul(d, GameMath.InverseLength(d));
        int yaw = GameMath.SignedAngleAboutY_18DDD0(new Vector4(bodyForward, 1f), new Vector4(d, 1f)); // 2026-12-06
        body.Torque = GameMath.Ps2Add(body.Torque, new Vector3(0f, GameMath.Ps2Mul(GameMath.Ps2Mul(GameMath.CvtSW(yaw), 9.58738e-5f), pull), 0f));
        var w = GameMath.Ps2Cross(GameMath.Ps2Cross(Vector3.UnitY, d), d);
        w = -GameMath.Ps2Mul(w, GameMath.InverseLength(w));
        var level = GameMath.Ps2Cross(new Vector3(body.World.M21, body.World.M22, body.World.M23), w);
        body.Torque = GameMath.Ps2Add(body.Torque, GameMath.Ps2Mul(level, pull));
        float push = GameMath.Ps2Add(_chaseCurrentSpeed, _chaseCurrentSpeed);
        body.Force = GameMath.Ps2Add(body.Force, GameMath.Ps2Mul(GameMath.Ps2Mul(forward, push), body.Mass));
        return 0; // 2026-12-15
    }

    // 2026-12-14
    internal float SteerBodyTowards_22C330(Vector3 target, float rate, bool upright, float banking)
    {
        var place = Place;
        place.SyncPosition();
        var p = place.Position;
        var d = new Vector3(GameMath.Ps2Sub(target.X, p.X), GameMath.Ps2Sub(target.Y, p.Y), GameMath.Ps2Sub(target.Z, p.Z));
        float inv = GameMath.InverseLength(d);
        float t = GameMath.Ps2Min(rate, 1f);
        d = GameMath.Ps2Mul(d, inv);
        place.RotateAndTranslate_18AFA8();
        var forward = new Vector3(place.Matrix.M31, place.Matrix.M32, place.Matrix.M33);
        Vector3 next;
        Matrix4x4 rot;
        if (banking != 0f)
        {
            var wanted = new Vector3(GameMath.Ps2Mul(d.X, banking), GameMath.Ps2Add(GameMath.Ps2Mul(d.Y, banking), 1.5f), GameMath.Ps2Mul(d.Z, banking));
            place.RotateAndTranslate_18AFA8();
            var up = new Vector3(place.Matrix.M21, place.Matrix.M22, place.Matrix.M23);
            wanted = GameMath.Ps2Add(wanted, GameMath.Ps2Mul(up, 1.25f));
            wanted = GameMath.Ps2Mul(wanted, GameMath.InverseLength(wanted));
            next = GameMath.Slerp_188300(t, forward, d);
            next = GameMath.Ps2Mul(next, GameMath.InverseLength(next));
            rot = FacingRows_22C330(wanted, next);
        }
        else
        {
            place.RotateAndTranslate_18AFA8();
            var up = new Vector3(place.Matrix.M21, place.Matrix.M22, place.Matrix.M23);
            next = GameMath.Slerp_188300(t, forward, d);
            next = GameMath.Ps2Mul(next, GameMath.InverseLength(next));
            rot = upright ? GameMath.Along_185A40(next) : FacingRows_22C330(up, next);
        }
        float turn = GameMath.Ps2Sub(1f, GameMath.Ps2Dot(forward, next));
        place.SyncRotation();
        if (place.TurnTo(PlaceTransform.AsVector(GameMath.MatrixToQuat_186900(rot)))) PlaceMoved();
        return turn;
    }

    // 2026-12-14
    private static Matrix4x4 FacingRows_22C330(Vector3 wanted, Vector3 next)
    {
        var right = -GameMath.Ps2Cross(next, wanted);
        var up = GameMath.Ps2Cross(next, right);
        return new Matrix4x4(right.X, right.Y, right.Z, 1f,
                             up.X, up.Y, up.Z, 1f,
                             next.X, next.Y, next.Z, 0f,
                             0f, 0f, 0f, 1f);
    }

    // 2026-12-14
    internal float SteerTowards_22CD68(Vector3 target, float rate, float roll, float maxRoll)
    {
        bool rolls = roll != 0f;
        var place = Place;
        float t = GameMath.Ps2Min(rate, 1f);
        place.SyncPosition();
        var d = new Vector3(GameMath.Ps2Sub(target.X, place.Position.X), 0f, GameMath.Ps2Sub(target.Z, place.Position.Z));
        d = GameMath.Ps2Mul(d, GameMath.InverseLength(d));
        if (d.X == 0f && d.Z == 0f) return 0f;
        place.RotateAndTranslate_18AFA8();
        var forward = new Vector3(place.Matrix.M31, 0f, place.Matrix.M33);
        if (0.99999f < GameMath.Ps2Dot(forward, d)) return 0f;
        var next = GameMath.Slerp_188300(t, forward, d);
        next = GameMath.Ps2Mul(next, GameMath.InverseLength(next));
        float turn = GameMath.Ps2Sub(1f, GameMath.Ps2Dot(forward, next));
        float side = 1f;
        if (rolls && 0f < GameMath.Ps2Sub(GameMath.Ps2Mul(next.Z, d.X), GameMath.Ps2Mul(next.X, d.Z))) side = -1f;
        GameMath.Frame_1879D0(next, out var right, out var up);
        var q = GameMath.MatrixToQuat_186900(new Matrix4x4(right.X, right.Y, right.Z, 0f,
                                                           up.X, up.Y, up.Z, 0f,
                                                           next.X, next.Y, next.Z, 0f,
                                                           0f, 0f, 1f, 1f));
        place.SyncRotation();
        if (place.TurnTo(PlaceTransform.AsVector(q))) PlaceMoved();
        if (!rolls) return turn;
        float angle = GameMath.Ps2Mul(GameMath.Ps2Mul(turn, side), roll);
        if (maxRoll < angle) angle = maxRoll;
        else if (angle < -maxRoll) angle = -maxRoll;
        int units = GameMath.FromValue_11BFA0(angle, 1);
        if (units != 0 && place.TurnPlaceAboutZ_19A8F8(units) != 0) PlaceMoved();
        return turn;
    }

    private static Vector3 Unit(Vector3 v)
    {
        float lenSq = GameMath.LengthSquared(v);
        return lenSq > 2.4999998e-09f ? v / MathF.Sqrt(lenSq) : Vector3.Zero;
    }
}
