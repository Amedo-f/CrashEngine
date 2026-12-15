using System.Numerics;
using Twinsanity.TwinsanityInterchange.Common.AgentLab;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo
public sealed partial class AgentLabAgent
{
    private const int PacketPower = 16;
    private const float SpringRest = 0.08f;

    private bool _springing;
    private float _springK, _springDamping;
    private Vector3 _springForce;
    private bool _springNoOvershoot;

    private void StartSpring_20CDD4(TwinBehaviourControlPacket packet, Vector3 target)
    {
        PacketFloat(packet, PacketPower, out float k);
        PacketFloat(packet, PacketDamping, out float damping);
        PacketFloat(packet, PacketDecDist, out float dec);
        _moveTarget = target;
        _springK = k;
        _springDamping = damping;
        _springForce = (target - _moveStart) * k;
        _springNoOvershoot = dec < 0f;
        _springing = true;
        Trace($"spring motion to {target} (k {k}, damping {damping}{(_springNoOvershoot ? ", no overshoot" : "")})");
    }

    private bool SpringFlat => _gravity88; // Amedo

    private void StepSpringPhysics_20B920(Vector3 force, float dt)
    {
        _springForce = force;
        _prevVelocity = _velocity;
        float damping = _springDamping;
        if (0f <= damping)
        {
            _springForce = GameMath.Ps2Sub(force, GameMath.Ps2Mul(_velocity, damping)); // 2026-12-14
            _velocity = GameMath.Ps2Add(_velocity, GameMath.Ps2Mul(_springForce, dt)); // 2026-12-14
            return;
        }
        _velocity = GameMath.Ps2Add(_velocity, GameMath.Ps2Mul(force, dt)); // 2026-12-14
        if (GameMath.Ps2Mul(damping, damping) < GameMath.LengthSquared_18AE00(_velocity)) // 2026-12-14
            _velocity = GameMath.Ps2Mul(GameMath.Ps2Mul(_velocity, GameMath.InverseLength(_velocity)), -damping); // 2026-12-14
    }

    // 2026-12-14
    private void StepSpring_232260(float elapsed)
    {
        float tolerance = _sqrTolerance;
        var target = _moveTarget;
        var place = Place;
        place.SyncPosition();
        var position = place.Position;
        var force = new Vector3(GameMath.Ps2Sub(target.X, position.X), GameMath.Ps2Sub(target.Y, position.Y), GameMath.Ps2Sub(target.Z, position.Z));
        if (SpringFlat) force.Y = 0f;
        StepSpringPhysics_20B920(GameMath.Ps2Mul(force, _springK), elapsed);
        var step = GameMath.Ps2Mul(_velocity, elapsed);
        var next = new Vector4(GameMath.Ps2Add(position.X, step.X), GameMath.Ps2Add(position.Y, step.Y), GameMath.Ps2Add(position.Z, step.Z), position.W);
        SetTrajectoryRest50(new Vector3(next.X, next.Y, next.Z));
        if (tolerance != 0f && GameMath.Ps2DistanceSq(new Vector3(next.X, next.Y, next.Z), target) < tolerance)
        {
            MoveInstance_23C280(next);
            _translationDone = true;
            return;
        }
        if (_springNoOvershoot)
        {
            if (MathF.Abs(GameMath.Ps2Sub(target.X, position.X)) < MathF.Abs(step.X)) next.X = target.X;
            if (MathF.Abs(GameMath.Ps2Sub(target.Y, position.Y)) < MathF.Abs(step.Y)) next.Y = target.Y;
            if (MathF.Abs(GameMath.Ps2Sub(target.Z, position.Z)) < MathF.Abs(step.Z)) next.Z = target.Z;
            MoveInstance_23C280(next);
            if (next.X == target.X && next.Y == target.Y && next.Z == target.Z) _translationDone = true;
            return;
        }
        if (GameMath.Ps2Add(GameMath.LengthSquared_18AE00(_velocity), GameMath.LengthSquared_18AE00(_springForce)) < SpringRest)
        {
            MoveInstance_23C280(target);
            _translationDone = true;
            return;
        }
        MoveInstance_23C280(next);
    }
}
