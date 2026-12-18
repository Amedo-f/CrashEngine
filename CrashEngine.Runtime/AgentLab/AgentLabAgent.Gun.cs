using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo
public sealed partial class AgentLabAgent
{
    internal bool LockOnFlag_200 => OwnCharacter is { } c ? (c.MotionWord & 0x200) != 0 : (Motion10 & 0x200) != 0;
    internal bool HasLinkList => _hasLinkList;
    internal AgentLabAgent? FirstLink => LinkAt(0);

    // 2026-12-14
    internal AgentLabAgent? GunWeapon_14A2C8(AgentLabAgent? weapon)
    {
        foreach (var n in _attachments)
        {
            if (n.Kind != KindInstance) continue;
            var child = n.Child is { Destroyed: false } c ? c : null;
            if (ReferenceEquals(weapon, child)) continue;
            weapon = child;
        }
        return weapon;
    }

    internal AgentLabAgent? AimSlot118_14A910()
    {
        if (_slot118 is { } s && (s.Destroyed || (s.AgentFlags & 1) != 0)) _slot118 = null;
        return _slot118;
    }

    // Amedo 2026-12-12
    internal Vector3 BoxMiddle() => BoxMiddle(Cell.BoxMin_40, Cell.BoxMax_50); // 2026-12-18

    // 2026-12-18
    internal static Vector3 BoxMiddle(Vector3 min, Vector3 max) =>
        new(GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(max.X, min.X), 0.5f), min.X),
            GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(max.Y, min.Y), 0.5f), min.Y),
            GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(max.Z, min.Z), 0.5f), min.Z));

    internal static float LineDistanceSquared_184340(in Vector3 a, in Vector3 b, in Vector3 p)
    {
        // Amedo 2026-11-21
        static float D(in Vector3 u, in Vector3 v) => GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(u.X, v.X), GameMath.Ps2Mul(u.Y, v.Y)), GameMath.Ps2Mul(u.Z, v.Z));
        static float Sq(float x, float y, float z) => GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(x, x), GameMath.Ps2Mul(y, y)), GameMath.Ps2Mul(z, z));
        float t = GameMath.Ps2Sub(GameMath.Ps2Sub(D(b, p), D(a, p)), GameMath.Ps2Sub(D(b, a), D(a, a)));
        float m = GameMath.Ps2Mul(t, -t);
        float qx = GameMath.Ps2Sub(p.X, a.X), qy = GameMath.Ps2Sub(p.Y, a.Y), qz = GameMath.Ps2Sub(p.Z, a.Z);
        if (!(m < 0f)) return Sq(qx, qy, qz);
        float l = Sq(GameMath.Ps2Sub(a.X, b.X), GameMath.Ps2Sub(a.Y, b.Y), GameMath.Ps2Sub(a.Z, b.Z));
        float inv = 1e-10f < l || l < -1e-10f ? GameMath.Ps2Div(1f, l) : 0f;
        return MathF.Abs(GameMath.Ps2Add(GameMath.Ps2Mul(m, inv), Sq(qx, qy, qz)));
    }

    private float ShotHitMe_126708()
    {
        if (World.GunHolder_30A5B0 is not { Destroyed: false } holder || holder.OwnCharacter?.Gun is not { } gun) return 0f;
        if (!gun.ShotWithin_15F108(GameMath.Trunc(GameMath.Ps2Mul(GameMath.SecToTick, 0.2f)))) return 0f; // 2026-12-17
        var shooter = holder.Place;
        shooter.SyncPosition();
        var from = shooter.Position;
        shooter.RotateAndTranslate_18AFA8();
        var hm = shooter.Matrix;
        var me = SyncedPlacePosition();
        float dx = GameMath.Ps2Sub(me.X, from.X), dy = GameMath.Ps2Sub(me.Y, from.Y), dz = GameMath.Ps2Sub(me.Z, from.Z);
        float k = GameMath.InvLength_11C030(2.4999998e-09f, dx, dy, dz);
        float dot = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(hm.M31, GameMath.Ps2Mul(dx, k)), GameMath.Ps2Mul(hm.M32, GameMath.Ps2Mul(dy, k))),
            GameMath.Ps2Mul(hm.M33, GameMath.Ps2Mul(dz, k)));
        if (!(0f < dot)) return 0f;
        float r = CrashEngine.Runtime.Physics.CollisionWorld.GetBoxReach_1FF878(TreeBox.Min, TreeBox.Max); // 2026-12-07
        var a = new Vector3(from.X, 0f, from.Z);
        var b = new Vector3(GameMath.Ps2Add(GameMath.Ps2Mul(hm.M31, 1000f), from.X), 0f, GameMath.Ps2Add(GameMath.Ps2Mul(hm.M33, 1000f), from.Z));
        return !(LineDistanceSquared_184340(a, b, new Vector3(me.X, 0f, me.Z)) >= GameMath.Ps2Mul(r, r)) ? 1f : 0f;
    }
}
