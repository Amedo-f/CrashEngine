using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo
public sealed partial class AgentLabAgent
{
    private Vector4 _grapleStart, _grapleEnd;

    internal bool IsGrabbable => ControllerType == 17;
    internal bool IsHookGrabbable_17AAB0 => ParamInt_2619D8(0) == 1;
    internal uint GrabbableFlags_14 { get; private set; } // 2026-12-09

    // 2026-12-09
    private void SetChiChiGrass_11F348(uint setting)
    {
        if ((setting & 1) == 0 || !IsGrabbable) return;
        GrabbableFlags_14 = (GrabbableFlags_14 & ~1u) | ((setting >> 16) & 1);
    }

    // 2026-12-14
    internal Vector4? GrabbableLandingPoint_1724E8(Matrix4x4 node)
    {
        int n = ParamInt_2619D8(0);
        if (n == 1) return null;
        uint need = n != 0 ? (uint)n : 1u;
        if ((uint)_keys.Count < need) return null;
        Vector3? best = null;
        float bestDot = -1e30f;
        for (int i = 0; (uint)i < need; i++)
        {
            var p = _keys[i];
            var d = new Vector4(GameMath.Ps2Sub(p.X, node.M41), GameMath.Ps2Sub(p.Y, node.M42), GameMath.Ps2Sub(p.Z, node.M43), 1f);
            float k = GameMath.InvLength_11C030(2.4999998e-09f, d);
            float dot = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Mul(d.X, k), node.M31), GameMath.Ps2Mul(GameMath.Ps2Mul(d.Y, k), node.M32)),
                                        GameMath.Ps2Mul(GameMath.Ps2Mul(d.Z, k), node.M33));
            if (bestDot < dot)
            {
                bestDot = dot;
                best = p;
            }
        }
        return best is { } b ? new Vector4(b, 1f) : null;
    }

    internal void SetMotionVelocity(Vector3 v) // 2026-12-14
    {
        _prevVelocity = _velocity;
        _velocity = v;
    }

    // 2026-12-14
    internal void MovePlace(Vector4 position) => SetLocalPosition(position);

    internal void SetNodePosition(Vector3 p)
    {
        if (p != GamePosition) SetLocalPosition(p);
    }

    internal void SetGrapleEnds_140FA8(Vector4 start, Vector4 end)
    {
        _grapleStart = start;
        _grapleEnd = end;
    }

    internal void GrapleGroup_140FC0()
    {
        if (ControllerType != 19 || _destroyed || !Entity.Active) return;
        if ((AgentFlags & 0x400) != 0) Swing_13D8A8();
    }

    private void Swing_13D8A8()
    {
        var start = new Vector3(_grapleStart.X, _grapleStart.Y, _grapleStart.Z);
        var d = GameMath.Ps2Sub(new Vector3(_grapleEnd.X, _grapleEnd.Y, _grapleEnd.Z), start); // 2026-12-14
        float len = GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(d)); // 2026-12-14
        if (MathF.Abs(len) <= 5e-05f) return;
        var old = PlaceMatrix_18AFA8(); // 2026-12-18
        var move = d;
        LineOfSight_141320(start, ref move, 0x10, World.StartQuery(0x20, 1, 0x10, true, null), 0x15B010); // 2026-12-07
        float cut = GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(move)); // 2026-12-14
        float k;
        if (MathF.Abs(cut) <= 5e-05f)
        {
            move = d;
            k = GameMath.Ps2Div(0.01f, len); // 2026-12-14
        }
        else k = GameMath.Ps2Div(cut >= 0.51f ? GameMath.Ps2Sub(cut, 0.5f) : 0.01f, cut); // 2026-12-14
        var head = GameMath.Ps2Add(GameMath.Ps2Mul(move, k), start); // 2026-12-14
        SetLocalPosition(new Vector4(head, _grapleEnd.W)); // 2026-12-18
        if (_rope is not { } rope) return;
        rope.Step_162220(World.Clocks.Clocks_08[GameClocks.ObjectClock], GrapleRope.Gravity_30B770, new Vector4(head, _grapleEnd.W), _grapleStart); // 2026-12-10
        var inv = GameMath.RigidInverse_18E808(old);
        var p1 = GameMath.Transform_18E4F0(inv, rope.Chain_110!.Last_1C.Position_10); // 2026-12-10
        var p2 = GameMath.Transform_18E4F0(inv, rope.Chain_110!.First_18.Position_10); // 2026-12-10
        var min = new Vector3(1e30f);
        var max = new Vector3(-1e30f);
        foreach (var p in (ReadOnlySpan<Vector4>)[p1, p2])
        {
            if (p.X < min.X) min.X = p.X;
            if (p.Y < min.Y) min.Y = p.Y;
            if (p.Z < min.Z) min.Z = p.Z;
            if (max.X < p.X) max.X = p.X;
            if (max.Y < p.Y) max.Y = p.Y;
            if (max.Z < p.Z) max.Z = p.Z;
        }
        _boxMin = GameMath.Ps2Sub(min, new Vector3(0.5f)); // 2026-12-14
        _boxMax = GameMath.Ps2Add(max, new Vector3(0.5f)); // 2026-12-14
        _hasBox = true;
    }

    private GrapleRope? _rope;
    public GrapleRope? Rope => _rope;

    private void GrapleInit_140EB0()
    {
        if (_rope is not null) return;
        _rope = new GrapleRope(1f, this); // 2026-12-10
        _rope.BlendIn_1912A8(0); // 2026-12-10
    }
}
