using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo
public sealed partial class AgentLabAgent
{
    private uint _motion14 = 2; // 2026-12-05
    private Vector4 _velocity60 = new(0f, 0f, 0f, 1f);

    public uint Motion14 => _motion14;

    private void CreatureApplyState_13D688()
    {
        _motion14 = (_motion14 & ~1u) | ((Instance.Source.StateFlags & 0x40000) != 0 ? 1u : 0u);
        InitCreatureHitPoints();
        if ((_motion14 & 1) != 0) CreatureSnap();
    }

    internal void CreatureGroup_17A9A0()
    {
        if (_destroyed || !Entity.Active || ControllerType != 15 || OwnCharacter is not null) return;
        CreatureFrame_140A70();
    }

    private void CreatureFrame_140A70()
    {
        if ((_motion14 & 0x20) != 0)
        {
            if ((_motion14 & 4) != 0) _motion14 &= ~0x20u;
            return;
        }
        if ((_motion14 & 1) != 0)
        {
            CreatureSnap();
            return;
        }
        float down = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(_velocity60.X, 0f), GameMath.Ps2Mul(_velocity60.Y, -1f)), GameMath.Ps2Mul(_velocity60.Z, 0f)); // 2026-12-14
        if (FloatProp_2618B8(3) < down) _motion14 |= 0x20;
    }

    private void CreatureSnap()
    {
        bool hit = SnapInstanceToGround_13D428();
        _motion14 = (_motion14 & ~4u) | (hit ? 4u : 0u);
    }

    internal bool SnapInstanceToGround_13D428()
    {
        var pos = SyncedPlacePosition(); // 2026-12-18
        var start = new Vector3(pos.X, GameMath.Ps2Add(pos.Y, 1f), pos.Z); // 2026-12-14
        var ray = new Vector3(0f, -7f, 0f);
        if (!LineOfSight_141320(start, ref ray, 0x40, null, 0x15B010)) return false; // 2026-12-07
        float lift = FloatProp_2618B8(5);
        var p = new Vector3(GameMath.Ps2Add(start.X, ray.X), GameMath.Ps2Add(GameMath.Ps2Add(start.Y, ray.Y), lift), GameMath.Ps2Add(start.Z, ray.Z)); // 2026-12-14
        if (p != pos) SetLocalPosition(p);
        _motionUnused3 = true; // 2026-12-15
        return true;
    }
}
