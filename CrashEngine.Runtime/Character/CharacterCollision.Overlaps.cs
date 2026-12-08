using System.Numerics;
using CrashEngine.Core;
using CrashEngine.Runtime.AgentLab;
using CrashEngine.Runtime.Physics;

namespace CrashEngine.Runtime.Character;

public sealed partial class CharacterCollision
{
    private const float StillMotion = 5e-05f;

    // 2026-12-08
    public bool HullOverlaps_280C60(CollisionWorld? world, InstanceCell?[]? cells, ConvexHull hull, in Vector3 position, uint instanceMask,
                                    ReadOnlySpan<InstanceCell?> leftOut, Span<object?> touched, int mostTouched, ref int touchedCount,
                                    bool wantAway, ref Vector3 away)
    {
        int overlaps = 0;
        BeginContacts_287FC0();
        var motion = new Vector3(StillMotion);
        touchedCount = 0;
        if (wantAway) away = new Vector3(GameMath.DefaultBoxMin_3234D0.X, GameMath.DefaultBoxMin_3234D0.Y, GameMath.DefaultBoxMin_3234D0.Z);
        GatherTriangleContacts_284120(world, position, ref motion, hull);
        GatherInstanceContacts_2846E8(cells, position, motion, instanceMask, leftOut, hull);
        int at = 0;
        for (int index = 0; index < Solid_20.Count_1200; index++)
        {
            var contact = Solid_20.Contacts_0[index];
            if ((contact.Kind_10 & ContactKind.SphereBit) != 0) continue;
            int outside = -1;
            if (!PointInsidePlanes_2879A8(0f, contact.Space_0, position, ref outside)) continue;
            if (wantAway)
            {
                PushOutOfSpaceAgain_287988(contact.Space_0, position, out var push);
                away = new Vector3(GameMath.Ps2Add(away.X, push.X), GameMath.Ps2Add(away.Y, push.Y), GameMath.Ps2Add(away.Z, push.Z));
            }
            overlaps++;
            if ((contact.Kind_10 & ContactKind.Hull) == 0 || touched.IsEmpty) continue;
            touched[at++] = contact.Instance_8;
            touchedCount++;
            if (touchedCount == mostTouched) break;
        }
        if (wantAway)
        {
            float inverse = GameMath.InvLength_11C030(LengthEpsilon, away.X, away.Y, away.Z);
            away = new Vector3(GameMath.Ps2Mul(away.X, inverse), GameMath.Ps2Mul(away.Y, inverse), GameMath.Ps2Mul(away.Z, inverse));
        }
        return overlaps != 0;
    }

    // 2026-12-08
    public bool CastHullDown_280EA0(float distance, CollisionWorld? world, InstanceCell?[]? cells, ConvexHull hull, in Vector3 from, uint instanceMask,
                                    ref Vector3 found, ReadOnlySpan<InstanceCell?> leftOut)
    {
        const float FinestStep = 0.002f;
        hull.HullBox_200208(out var low, out var high);
        float step = GameMath.Ps2Mul(GameMath.Ps2Sub(high.Y, low.Y), 0.5f);
        var motion = new Vector3(StillMotion);
        var at = from;
        while (true)
        {
            var position = new Vector3(at.X, GameMath.Ps2Sub(at.Y, step), at.Z);
            BeginContacts_287FC0();
            GatherTriangleContacts_284120(world, position, ref motion, hull);
            GatherInstanceContacts_2846E8(cells, position, motion, instanceMask, leftOut, hull);
            if (!PointInsideSolidContact_283D08(0f, position, ContactKind.SphereBit))
            {
                at = position;
                if (!(distance >= GameMath.Ps2Sub(from.Y, at.Y))) return false;
                continue;
            }
            bool finer = GameMath.Ps2Mul(step, 0.5f) >= FinestStep;
            step = GameMath.Ps2Mul(step, 0.5f);
            if (finer) continue;
            found = at;
            return true;
        }
    }
}
