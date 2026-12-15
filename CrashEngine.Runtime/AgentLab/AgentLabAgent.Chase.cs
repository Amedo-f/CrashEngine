using System.Numerics;
using CrashEngine.Runtime.Physics;
using Twinsanity.TwinsanityInterchange.Common.AgentLab;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-27
public sealed partial class AgentLabAgent
{
    private const int PacketHomePower = 11;
    private const int PacketBanking = 16;
    private const int PacketDamping = 17;
    private const int PacketMaxBank = 20;

    private bool _chasing;
    private bool _chaseAir;
    private float _chaseSpeed;
    private float _chaseCurrentSpeed;
    private float _homePower = 1f;
    private float _banking;
    private float _damping;
    private float _maxBank = 80f;
    private float _sqrTolerance;

    private void StartChase(TwinBehaviourControlPacket packet)
    {
        _chaseAir = packet.Motion is TwinBehaviourControlPacket.MotionType.AIR_CHASE or TwinBehaviourControlPacket.MotionType.UNKNOWN_12; // Amedo
        _chaseClimb = packet.Motion == TwinBehaviourControlPacket.MotionType.UNKNOWN_13; // Amedo
        PacketFloat(packet, PacketMoveSpeed, out _chaseSpeed);
        _chaseCurrentSpeed = PacketHas(packet, PacketDamping) ? 0f : _chaseSpeed;
        _homePower = PacketFloat(packet, PacketHomePower, out float hp) ? hp : 1f;
        _banking   = PacketFloat(packet, PacketBanking, out float bank) ? bank : 0f;
        _maxBank   = PacketFloat(packet, PacketMaxBank, out float maxBank) ? maxBank : 80f;
        _damping   = PacketFloat(packet, PacketDamping, out float damping) ? damping : 0f;
        _physics?.SetState(PhysicsController.StateSmoothNormal, _chaseClimb); // Amedo
        _chasing   = true;
    }

    private void UpdateChase(float dt)
    {
        var here = PlacePosition(); // 2026-12-14
        if (_sqrTolerance != 0f && GameMath.Ps2DistanceSq(here, _moveTarget) < _sqrTolerance) // 2026-12-14
        {
            _translationDone = _rotationDone = true;
            return;
        }
        if (_chaseClimb) // Amedo
        {
            StepClimbingChase_231538(here, dt);
            return;
        }
        if (_chaseAir && _physics?.Body is { } ridden) // Amedo
        {
            StepRiddenAirChase_2310B0(ridden, dt);
            return;
        }

        var tracking = !_chaseAir && _physics is { } physics && physics.Has(PhysicsController.Airborne) ? physics : null; // Amedo 2026-09-27
        float rate = GameMath.Ps2Mul(_homePower, dt); // 2026-12-14
        float turn = _chaseAir || tracking is not null ? SteerBodyTowards_22C330(_moveTarget, rate, _chaseAir, _banking) // 2026-12-14
                                                       : SteerTowards_22CD68(_moveTarget, rate, _banking, _maxBank); // 2026-12-14
        float speed = ChaseSpeed_20F1C0(GameMath.Ps2Mul(dt, turn)); // 2026-12-14

        if (tracking is not null) GroundTrack(tracking, dt);
        var m = LocalMatrix;
        var velocity = GameMath.Ps2Mul(new Vector3(m.M31, m.M32, m.M33), speed); // 2026-12-14
        if (!_chaseAir) RecordGroundVelocity(velocity, tracking);
        var move = ClampToRadius(GameMath.Ps2Mul(velocity, dt)); // 2026-12-14
        if (!(MathF.Abs(move.X) <= 5e-5f && MathF.Abs(move.Y) <= 5e-5f && MathF.Abs(move.Z) <= 5e-5f)) // 2026-12-14
            SetLocalPosition(GameMath.Ps2Add(PlacePosition(), move)); // 2026-12-14
        _keep88 |= 0x10; // 2026-12-14
    }

    private void RecordGroundVelocity(Vector3 velocity, PhysicsController? tracking) // Amedo 2026-09-27
    {
        _prevVelocity = _velocity;
        if (tracking is not null)
        {
            if ((tracking.State & PhysicsController.StateHadContact) != 0) _velocity = velocity;
            else { _velocity.X = velocity.X; _velocity.Z = velocity.Z; }
            return;
        }
        float oldY = _velocity.Y;
        _velocity = velocity;
        _velocity.Y = GameMath.Ps2Add(_velocity.Y, oldY); // 2026-12-14
    }

    // Amedo
    private void StepRiddenAirChase_2310B0(RigidBody body, float dt)
    {
        var m = LocalMatrix;
        var forward = new Vector3(m.M31, m.M32, m.M33);
        var bodyForward = new Vector3(body.World.M31, body.World.M32, body.World.M33);
        // 2026-12-13
        float pull = -GameMath.Ps2Mul(GameMath.Ps2Mul(_homePower, dt), GameMath.Ps2Mul(body.Mass, 60f));
        var d = GameMath.Ps2Sub(_moveTarget, PlacePosition());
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

    private static (Vector3 Right, Vector3 Up) FacingAxes(Vector3 forward)
    {
        float k = 1f - forward.Y * forward.Y;
        if (k == 0f)
        {
            float s = forward.Y > 0f ? 1f : -1f;
            return (new Vector3(0f, 0f, s), new Vector3(s, 0f, 0f));
        }
        var up = Unit(new Vector3(-forward.X * forward.Y, k, -forward.Y * forward.Z));
        return (Unit(Vector3.Cross(up, forward)), up);
    }

    private void SetFacing(Vector3 forward)
    {
        var (right, up) = FacingAxes(forward);
        var rot = new Matrix4x4(right.X, right.Y, right.Z, 0f,
                                up.X, up.Y, up.Z, 0f,
                                forward.X, forward.Y, forward.Z, 0f,
                                0f, 0f, 0f, 1f);
        SetLocalRotation(Quaternion.CreateFromRotationMatrix(rot));
    }

    private static Vector3 Unit(Vector3 v)
    {
        float lenSq = GameMath.LengthSquared(v);
        return lenSq > 2.4999998e-09f ? v / MathF.Sqrt(lenSq) : Vector3.Zero;
    }
}
