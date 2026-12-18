using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo
public sealed partial class AgentLabAgent
{
    private const int PacketPower = 16;
    private const float SpringRest = 0.08f;

    private ref float _springK => ref _forces!.Parameter0_40; // 2026-12-15
    private ref float _springDamping => ref _forces!.Parameter1_44; // 2026-12-15
    private ref Vector3 _springForce => ref System.Runtime.CompilerServices.Unsafe.As<Vector4, Vector3>(ref _forces!.Velocity_20); // 2026-12-15
    private bool _springNoOvershoot => (_forces!.Bits_58 & PacketForces.NegativeDeceleration) != 0; // 2026-12-15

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

    // 2026-12-15
    private uint StepSpring_232260(float elapsed)
    {
        float tolerance = _sqrTolerance;
        var target = _moveTarget;
        var place = Place;
        place.SyncPosition();
        byte joint = _joint_27; // 2026-12-15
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
            return 1; // 2026-12-15
        }
        if (_springNoOvershoot)
        {
            if (MathF.Abs(GameMath.Ps2Sub(target.X, position.X)) < MathF.Abs(step.X)) next.X = target.X;
            if (MathF.Abs(GameMath.Ps2Sub(target.Y, position.Y)) < MathF.Abs(step.Y)) next.Y = target.Y;
            if (MathF.Abs(GameMath.Ps2Sub(target.Z, position.Z)) < MathF.Abs(step.Z)) next.Z = target.Z;
            if (joint == NoJoint) MoveInstance_23C280(next); // 2026-12-15
            if (next.X == target.X && next.Y == target.Y && next.Z == target.Z) return 1; // 2026-12-15
            _keep88 |= 0x10; // 2026-12-15
            return 0; // 2026-12-15
        }
        bool settled = GameMath.Ps2Add(GameMath.LengthSquared_18AE00(_velocity), GameMath.LengthSquared_18AE00(_springForce)) < SpringRest; // 2026-12-15
        if (joint != NoJoint) return settled ? 1u : 0u; // 2026-12-15
        if (settled) // 2026-12-15
        {
            MoveInstance_23C280(target);
            return 1; // 2026-12-15
        }
        MoveInstance_23C280(next);
        _keep88 |= 0x10; // 2026-12-15
        return 0; // 2026-12-15
    }
}
