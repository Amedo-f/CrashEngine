using System.Numerics;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Layout;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.AgentLab;

// Amedo
public sealed class SoundBox
{
    public PS2AnyTrigger Source { get; }
    private readonly Vector3 _center, _half;
    private readonly float _radius2;
    private readonly Matrix4x4 _toLocal;

    // Amedo
    public SoundBox(PS2AnyTrigger source)
    {
        Source = source;
        var t = source.Trigger; // Amedo 2026-11-11
        _center = new Vector3(t.Position.X, t.Position.Y, t.Position.Z);
        _half = new Vector3(t.Scale.X, t.Scale.Y, t.Scale.Z);
        var m = QuatToMatrix_18E620(new Quaternion(t.Rotation.X, t.Rotation.Y, t.Rotation.Z, t.Rotation.W)); // 2026-12-07
        m.Translation = _center; // 2026-12-07
        _toLocal = RigidInverse_18E808(m); // 2026-12-07
        float x = Ps2Mul(Ps2Sub(-_half.X, _half.X), 0.5f), y = Ps2Mul(Ps2Sub(-_half.Y, _half.Y), 0.5f), z = Ps2Mul(Ps2Sub(-_half.Z, _half.Z), 0.5f); // 2026-12-07
        float radius = Ps2Sqrt(Ps2Add(Ps2Add(Ps2Mul(x, x), Ps2Mul(y, y)), Ps2Mul(z, z))); // 2026-12-07
        _radius2 = Ps2Mul(radius, radius); // 2026-12-07
    }

    // Amedo 2026-11-11
    public bool Contains_1E4BE0(Vector3 p)
    {
        if (_radius2 < Ps2DistanceSq(p, _center)) return false; // 2026-12-07
        var l = Transform_18E4F0(_toLocal, new Vector4(p, 1f)); // 2026-12-07
        return -_half.X <= l.X && l.X <= _half.X && -_half.Y <= l.Y && l.Y <= _half.Y && -_half.Z <= l.Z && l.Z <= _half.Z;
    }
}
