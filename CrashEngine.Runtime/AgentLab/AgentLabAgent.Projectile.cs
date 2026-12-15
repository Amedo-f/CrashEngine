using System.Numerics;
using Twinsanity.TwinsanityInterchange.Common.AgentLab;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-27
public sealed partial class AgentLabAgent
{
    private const int PacketDuration = 11;
    private const int PacketGravity = 16;
    private const int PacketBounce = 20;

    private bool _projectile;
    private bool _projectileKeepsPath;
    private bool _projectileTurn; // Amedo
    private Vector3 _projectileVelocity;
    private float _projectileGravity;
    private float _projectileDuration;

    private void StartProjectile(TwinBehaviourControlPacket packet)
    {
        float g = PacketFloat(packet, PacketGravity, out float gravity) ? gravity : 40f;
        var delta = GameMath.Ps2Sub(_moveTarget, _moveStart); // 2026-12-13
        float dy = delta.Y;
        float dist = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(delta.X, delta.X), GameMath.Ps2Mul(delta.Z, delta.Z))); // 2026-12-13
        float vy;
        float time = PacketFloat(packet, PacketDuration, out float duration) ? duration : 0f;
        if (time != 0f) vy = GameMath.Ps2Div(GameMath.Ps2Add(dy, GameMath.Ps2Mul(GameMath.Ps2Mul(g, GameMath.Ps2Mul(time, 0.5f)), time)), time); // 2026-12-13
        else
        {
            float apex;
            float twice = GameMath.Ps2Add(g, g); // 2026-12-13
            if (PacketFloat(packet, PacketBounce, out float bounce) && 0f < bounce)
            {
                vy = GameMath.Ps2Mul(-_velocity.Y, bounce); // Amedo
                apex = GameMath.Ps2Div(GameMath.Ps2Mul(vy, vy), twice); // 2026-12-13
            }
            else
            {
                PacketFloat(packet, PacketMoveSpeed, out apex);
                vy = GameMath.Ps2Sqrt(MathF.Abs(GameMath.Ps2Mul(twice, apex))); // 2026-12-13
            }
            time = GameMath.Ps2Div(GameMath.Ps2Add(GameMath.Ps2Sqrt(MathF.Abs(GameMath.Ps2Mul(twice, GameMath.Ps2Sub(apex, dy)))), vy), g); // 2026-12-13
        }

        _projectile          = true;
        _projectileKeepsPath = ((int)packet.ContinuousRotate & 1) != 0;
        _projectileGravity   = g;
        _projectileDuration  = time;
        float rate = GameMath.Ps2Div(1f, time); // 2026-12-13
        _moveRate            = rate; // Amedo
        float speed = GameMath.Ps2Mul(dist, rate); // 2026-12-13
        float inv = GameMath.InverseLength(new Vector3(delta.X, 0f, delta.Z)); // 2026-12-13
        _projectileVelocity = new Vector3(GameMath.Ps2Mul(GameMath.Ps2Mul(delta.X, inv), speed), vy, GameMath.Ps2Mul(GameMath.Ps2Mul(delta.Z, inv), speed)); // 2026-12-13
        _velocity = _projectileVelocity; // Amedo
    }

    private void UpdateProjectile(float dt)
    {
        var v = _projectileVelocity;
        var p = SyncedPlacePosition(); // 2026-12-13
        float w = Place.Position.W; // 2026-12-14
        float g = _projectileGravity;
        float drop = GameMath.Ps2Mul(g, GameMath.Ps2Mul(GameMath.Ps2Mul(dt, dt), 0.5f)); // 2026-12-13
        p = new Vector3(GameMath.Ps2Add(p.X, GameMath.Ps2Mul(v.X, dt)), GameMath.Ps2Sub(GameMath.Ps2Add(p.Y, GameMath.Ps2Mul(v.Y, dt)), drop), GameMath.Ps2Add(p.Z, GameMath.Ps2Mul(v.Z, dt))); // 2026-12-13
        _projectileVelocity.Y = GameMath.Ps2Sub(v.Y, GameMath.Ps2Mul(g, dt)); // 2026-12-13
        _prevVelocity = _velocity; // Amedo
        _velocity = _projectileVelocity;

        if (_sqrTolerance != 0f)
        {
            MoveInstance_23C280(new Vector4(p, w)); // 2026-12-14
            if (GameMath.Ps2DistanceSq(p, _moveTarget) < _sqrTolerance) _translationDone = true; // 2026-12-13
            return;
        }
        if (_projectileDuration <= GameMath.Ps2Mul((int)Math.Round((World.Now - _packetStart) * 9000.0), AnimationPlayback.SecondsPerClockUnit)) // 2026-12-13
        {
            MoveInstance_23C280(_projectileKeepsPath ? new Vector4(p, w) : new Vector4(_moveTarget, 1f)); // 2026-12-14
            if (ControlPacket is { InterpolatesAngles: true } rp && ((int)rp.ContinuousRotate & 2) == 0 && _projectileTurn)
                TurnInstance_23C468(_rotTarget); // Amedo
            _translationDone = true;
            return;
        }
        MoveInstance_23C280(new Vector4(p, w)); // 2026-12-14
    }
}
