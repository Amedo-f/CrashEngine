using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo
public sealed partial class AgentLabAgent
{
    private byte _channel158 = RuntimeSounds.NoInstanceSound; // 2026-12-11
    private byte _contactFirst168 = 0xFF, _contactLast169 = 0xFF;
    private float _contactThreshold16C = -1f;
    private bool _noSurfaceSound41;
    private int _contactTicks170;

    // Amedo
    private void SetContactSounds_224BA8(uint arg0, uint arg1)
    {
        SetContactSounds_23DEC0((byte)(arg0 & 0xFF), (byte)((arg0 >> 8) & 0xFF), BitConverter.UInt32BitsToSingle(arg1));
        if ((arg0 & 0x10000) != 0) _noSurfaceSound41 = true;
    }

    // Amedo
    private void SetContactSounds_23DEC0(byte first, byte last, float threshold)
    {
        _contactThreshold16C = threshold;
        _contactFirst168 = first;
        _contactLast169 = last;
    }

    // Amedo
    internal void StopSound_23D4D8()
    {
        if (_channel158 == RuntimeSounds.NoInstanceSound) return; // 2026-12-11
        World.Sounds?.StopInstanceSound_1E50C8(_channel158);
        _channel158 = RuntimeSounds.NoInstanceSound;
    }

    // Amedo
    private void BindBodyContacts_2919E8(RigidBody body)
    {
        body.OnLanded = OnRigidBodyLanded_23D2E0;
        body.OnLandedHard = OnRigidBodyLandedHard_23D3D8;
        body.OnScraped = OnRigidBodyScraped_23D458;
    }

    // Amedo
    private bool OnRigidBodyLanded_23D2E0(CollisionWorld.Surface surface, Vector3 point, Vector3 change)
    {
        bool played = false;
        float hard = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(change.X, change.X), GameMath.Ps2Mul(change.Y, change.Y)), GameMath.Ps2Mul(change.Z, change.Z)); // 2026-12-14
        if (Tracing) Trace($"rigid body landed on surface {surface.Id} (|dv|² {hard:0.###}, sound 0x{surface.ImpactSound:X})"); // 2026-12-08
        if (surface.ImpactSound != 0xFFFF && 10f < hard) // 2026-12-08
        {
            PlaySurfaceContact_22FED8(surface, 0, point, change, GameMath.Ps2Sub(hard, 10f)); // 2026-12-14
            played = true;
        }
        if (10f < hard)
        {
            float loudness = GameMath.Ps2Mul(hard, 3f); // 2026-12-14
            if (1f < loudness) loudness = 1f; // 2026-12-14
            MakeNoise_209BC8(12f, loudness, point);
        }
        return played;
    }

    // Amedo
    private bool OnRigidBodyLandedHard_23D3D8(CollisionWorld.Surface surface, Vector3 point, Vector3 velocity)
    {
        float speed = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(velocity.X, velocity.X), GameMath.Ps2Mul(velocity.Y, velocity.Y)), GameMath.Ps2Mul(velocity.Z, velocity.Z)); // 2026-12-14
        if (surface.ImpactSound == 0xFFFF || !(15f < speed)) return false; // 2026-12-08
        if (Tracing) Trace($"rigid body hit surface {surface.Id} hard (|v|² {speed:0.###})");
        PlaySurfaceContactHard_2303F0(surface, 4, point, velocity, GameMath.Ps2Sub(speed, 15f)); // 2026-12-14
        return true;
    }

    // Amedo
    private bool OnRigidBodyScraped_23D458(CollisionWorld.Surface surface, Vector3 point, Vector3 velocity)
    {
        float speed = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(velocity.X, velocity.X), GameMath.Ps2Mul(velocity.Y, velocity.Y)), GameMath.Ps2Mul(velocity.Z, velocity.Z)); // 2026-12-18
        if (surface.ImpactSound == 0xFFFF || !(0.2f < speed)) return false; // 2026-12-08
        if (Tracing) Trace($"rigid body rolls on surface {surface.Id} (|0.3v|² {speed:0.###})");
        PlaySurfaceContactHard_2303F0(surface, 5, point, velocity, GameMath.Ps2Sub(speed, 0.2f)); // 2026-12-18
        return true;
    }

    // Amedo
    private void PlaySurfaceContact_22FED8(CollisionWorld.Surface surface, int kind, Vector3 point, Vector3 velocity, float excess)
    {
        if (!(GameMath.Ps2Mul(GameMath.CvtSW((int)(ContextClock_197618().Time_04 - (uint)_contactTicks170)), World.Clocks.SecondsPerClockUnit_3097E0) >= 0.5f)) return; // 2026-12-18
        _contactTicks170 = (int)ContextClock_197618().Time_04; // 2026-12-18
        float scale = -1f; // 2026-12-08
        ushort id = surface.GetSurfaceSound_2819C8((uint)kind, ref scale); // 2026-12-08
        ushort pid = surface.GetSurfaceParticle_281908((uint)kind); // 2026-12-08
        bool near = Metric < 0x1FA4;
        if (Tracing) Trace($"surface contact {kind}: sound 0x{id:X}, particle 0x{pid:X}, metric {Metric}{(_noSurfaceSound41 ? ", muted (bit 41)" : "")}");
        if (id != 0xFFFF && !_noSurfaceSound41 && near)
        {
            float root = GameMath.Ps2Sqrt(excess); // 2026-12-18
            float volume = GameMath.Ps2Add(GameMath.Ps2Mul(root, 0.06f), 0.2f); // 2026-12-18
            if (0f < scale) volume = GameMath.Ps2Mul(volume, scale); // 2026-12-18
            if (2.5f < volume) volume = 2.5f;
            float pitch = GameMath.Ps2Add(GameMath.Ps2Mul(root, 0.3f), 0.4f); // 2026-12-18
            if (2f < pitch) pitch = 2f;
            else if (pitch < 0.2f) pitch = 0.2f;
            World.Sounds?.PlayAt(id, SoundPlaceAt(point), volume, pitch, $"{Entity.Name} surface contact (0x22FED8)", SoundAlive); // 2026-12-11
            float shake = GameMath.Ps2Mul(GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(velocity.X, velocity.X), GameMath.Ps2Mul(velocity.Y, velocity.Y)), GameMath.Ps2Mul(velocity.Z, velocity.Z))), 0.001f); // 2026-12-18
            if (0.3f < shake) shake = 0.3f;
            float ax = GameMath.Ps2Mul(shake, RandomSpread(0.5f)); // 2026-12-18
            float az = GameMath.Ps2Mul(shake, RandomSpread(0.5f)); // 2026-12-18
            World.CameraImpulseAxes?.Invoke(ax, shake, az, 0.02f, RootPoint(point));
        }
        if (near && 50f < excess && ((surface.Mask >> 20) & 1) != 0)
        {
            if (ControllerType == 12) PlayRideSound_13FB68(excess); // 2026-12-18: the agent's virtual +0x8C (CharacterAgent's 0x13FB68; the plain agent's does nothing)
            if (_contactFirst168 != 0xFF) PlayContactSound_230298(excess);
        }
        if (pid != 0xFFFF) ContactParticle(pid, point, velocity);
    }

    // Amedo
    private void PlaySurfaceContactHard_2303F0(CollisionWorld.Surface surface, int kind, Vector3 point, Vector3 velocity, float excess)
    {
        float scale = -1f; // 2026-12-08
        ushort id = surface.GetSurfaceSound_2819C8((uint)kind, ref scale); // 2026-12-08
        ushort pid = surface.GetSurfaceParticle_281908((uint)kind); // 2026-12-08
        if (Tracing) Trace($"surface contact {kind}: sound 0x{id:X}, particle 0x{pid:X}, metric {Metric}{(_noSurfaceSound41 ? ", muted (bit 41)" : "")}");
        if (id != 0xFFFF && !_noSurfaceSound41 && Metric < 0x1FA4)
        {
            float root = GameMath.Ps2Sqrt(excess); // 2026-12-18
            float pitch, volume;
            if (kind == 5)
            {
                pitch = GameMath.Ps2Sub(GameMath.Ps2Add(GameMath.Ps2Mul(root, 0.055f), 1f), GameMath.Ps2Mul(_logicalRadius, 0.1f)); // 2026-12-18
                volume = GameMath.Ps2Add(GameMath.Ps2Mul(root, 0.05f), 0.75f); // 2026-12-18
                if (2.8f < pitch) pitch = 2.8f;
            }
            else
            {
                pitch = GameMath.Ps2Add(GameMath.Ps2Mul(root, 0.06f), 0.2f); // 2026-12-18
                volume = GameMath.Ps2Add(GameMath.Ps2Mul(root, 0.4f), 0.3f); // 2026-12-18
                if (2f < pitch) pitch = 2f;
            }
            if (0f < scale) volume = GameMath.Ps2Mul(volume, scale); // 2026-12-18
            if (1.5f < volume) volume = 1.5f;
            if (World.Sounds is { } sounds)
            {
                if (_channel158 == RuntimeSounds.NoInstanceSound) // 2026-12-11
                    _channel158 = (byte)sounds.PlayInstanceSoundById_1E54D8(volume, pitch, id, 0, SoundPosition, sounds.ReverbKey_22EA78?.Invoke() ?? 0, 0, $"{Entity.Name} surface contact {kind} (0x2303F0)");
                else
                {
                    sounds.SetInstanceSoundPitch_1E51C0(pitch, _channel158);
                    sounds.SetInstanceSoundVolume_1E5168(volume, _channel158);
                }
            }
        }
        if (pid != 0xFFFF) ContactParticle(pid, point, velocity);
    }

    // Amedo
    private void ContactParticle(ushort pid, Vector3 point, Vector3 velocity)
    {
        var m = GameMath.Along_185A40(GameMath.Ps2Mul(velocity, GameMath.InverseLength(velocity))); // 2026-12-18
        m.Translation = point;
        if (World.Particles is not { } fx || fx.Spawn(pid, 1, true, Vector3.Zero, Chunk.DrawnNow) is not (var h and >= 0)) return; // 2026-12-03
        fx.SetEmitMatrix(h, RootMatrix(m));
    }

    // Amedo
    private void PlayContactSound_230298(float excess)
    {
        ushort id = 0xFFFF;
        if (_contactThreshold16C < 0f) id = SoundForSlot((ushort)World.Rng.GetRandRange_18C060(_contactFirst168, _contactLast169 - _contactFirst168 + 1)); // Amedo
        if (id == 0xFFFF) return; // 2026-12-14
        float volume = GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sqrt(excess), 0.06f), 0.2f); // 2026-12-14
        float pitch = GameMath.Ps2Add(RandomSpread(0.07f), 1f); // 2026-12-14
        World.Sounds?.PlayAt(id, SoundPlaceAt(GamePosition), volume, pitch, $"{Entity.Name} contact sound (0x230298)", SoundAlive); // 2026-12-14
    }

    // Amedo
    private void PlayRideSound_13FB68(float excess)
    {
        if (ControllerType != 12 || OwnCharacter?.Vehicle?.Other?.Self is not AgentLabAgent node) return;
        if (!node.TakesPackets) return; // 2026-12-14
        if (node._contactFirst168 != 0) node.PlayContactSound_230298(excess);
    }
}
