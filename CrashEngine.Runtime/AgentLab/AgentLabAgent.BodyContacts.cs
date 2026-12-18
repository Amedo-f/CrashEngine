using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-29
public sealed partial class AgentLabAgent
{
    private bool _brokenByBody;
    private bool _bodyHitMissing, _bodyOwnerMissing;
    private readonly List<Character.CharacterBody> _contactBodies = new(); // Amedo 2026-12-08

    private void InstanceContacts(RigidBody body, CollisionWorld world)
    {
        if (!body.IsBox)
        {
            InstanceContacts_28E780(body, world);
            return;
        }
        BoxContacts_28F3F8(body); // Amedo 2026-10-01
    }

    // Amedo 2026-10-01
    private void BoxContacts_28F3F8(RigidBody body)
    {
        body.Hulls ??= body.BuildHulls?.Invoke();
        if (body.Hulls is not { Count: > 0 } hulls) return;
        var box = new MinMaxBox(); // 2026-12-08
        hulls[0].GetHullBoundingBox_2001C0(body.World, out box.Min, out box.Max); // 2026-12-08
        for (int i = 1; i < hulls.Count; i++)
        {
            var part = new MinMaxBox(); // 2026-12-08
            hulls[i].GetHullBoundingBox_2001C0(body.World, out part.Min, out part.Max); // 2026-12-08
            CollisionWorld.MergeBox_1FF718(ref box, part); // 2026-12-08
        }
        var query = World.StartQuery(0x14, 1, 0, true, this); // 2026-12-08
        World.QueryInstances(this, box.Min.AsVector3(), box.Max.AsVector3(), body.CollisionMask, query); // 2026-12-08
        AgentLabWorld.BodiesOf(query, _contactBodies); // 2026-12-08
        var hits = _contactBodies; // 2026-12-08
        body.LastContact = null;
        int count = hits.Count; // 2026-12-08
        for (int i = 0; i < count; i++)
        {
            if (hits[i].Owner is DynamicSceneryInstance scenery) // Amedo
            {
                if ((scenery.AgentFlags & 0x10) != 0) BoxVsInstance_28F668(body, scenery, hits[i].Parts, -1);
                continue;
            }
            if (hits[i].Owner is not AgentLabAgent target || ReferenceEquals(target.AttachedTo, this) || ReferenceEquals(target._ref28, this)) continue; // Amedo
            if (target.SteppedBody is { } other)
            {
                BoxPair_2924E8(body, target, other);
                continue;
            }
            if ((target.AgentFlags & 0x10) != 0) // Amedo
            {
                BoxVsInstance_28F668(body, target, hits[i].Parts, target.ControllerType);
                continue;
            }
            if (!(0f < body.Buoyancy) || World.Collision is not { } world) continue;
            if (target.HullCount_1F04B8() == 0) continue;
            var surface = world.SurfaceAt(target.HullSurfaceIndex_1F07D8(0));
            if (((surface.Mask >> 6) & 1) == 0) BoxBuoyancy_28F2A8(body, target.TreeBox.Max.Y);
        }
    }

    // Amedo
    private void BoxVsInstance_28F668(RigidBody body, object target, List<(ConvexHull Hull, Matrix4x4 World)> parts, int controller)
    {
        body.Hulls ??= body.BuildHulls?.Invoke();
        if (body.Hulls is not { Count: > 0 } mine) return;
        bool touched = false;
        var world = World.Collision;
        foreach (var hull in mine)
        {
            for (int j = 0; j < parts.Count; j++)
            {
                var (other, m) = parts[j];
                PlaceBody(body.InstanceMatrix_28CC38(), (body.Flags2 & RigidBody.PositionOnly) == 0); // 2026-12-13
                var (amin, amax) = hull.Bounds(body.World);
                var (bmin, bmax) = other.Bounds(m);
                if (!CollisionWorld.Overlap(amin, amax, bmin, bmax)) continue;
                if (!ConvexHull.HullsContact_282778(hull, body.World, other, m, out var push, out var contact)) continue;
                var normal = GameMath.Ps2Mul(push, GameMath.InverseLength(push)); // 2026-12-13
                if (!ReferenceEquals(target, body.IgnoredContact))
                {
                    body.Decelerate(body.Decel, 1f);
                    var local = GameMath.Transform3(body.Inverse, contact); // 2026-12-13
                    var surface = target is AgentLabAgent t && world is not null && t.HullCount_1F04B8() > 0 ? world.SurfaceAt(t.HullSurfaceIndex_1F07D8(j)) : world?.SurfaceAt(0) ?? default;
                    bool respond = target is AgentLabAgent agent ? Response_28C738(body, agent, local, -normal, surface) : SceneryResponse(body, local, -normal, surface);
                    if (respond) body.PushOut_28D330(-push, true); // 2026-12-13
                }
                body.Flags |= RigidBody.TouchB;
                if (target is AgentLabAgent a2) body.InstanceContact?.Invoke(a2, j);
                touched = true;
            }
        }
        if (touched && target is AgentLabAgent last) body.LastContact = last;
    }

    // Amedo
    private static bool SceneryResponse(RigidBody body, Vector3 local, Vector3 normal, CollisionWorld.Surface surface)
    {
        body.SurfaceContact_28B7E8(local, normal, surface);
        return true;
    }

    // Amedo 2026-10-01
    private void BoxPair_2924E8(RigidBody box, AgentLabAgent other, RigidBody b)
    {
        if ((b.Flags & RigidBody.Asleep) == 0 && b.Order < box.Order) return;
        if (b.IsBox)
        {
            CollideHullBodies_28FAC8(box, this, b, other); // Amedo
            return;
        }
        if (Body() is { } mine) SphereBox_28E558(b, other, box, this, mine.Parts);
    }

    // Amedo
    private static void CollideHullBodies_28FAC8(RigidBody a, AgentLabAgent ownerA, RigidBody b, AgentLabAgent ownerB)
    {
        a.Hulls ??= a.BuildHulls?.Invoke();
        b.Hulls ??= b.BuildHulls?.Invoke();
        if (a.Hulls is not { Count: > 0 } ha || b.Hulls is not { Count: > 0 } hb) return;
        for (int i = 0; i < ha.Count; i++)
            for (int j = 0; j < hb.Count; j++)
            {
                ownerA.PlaceBody(a.World, (a.Flags2 & RigidBody.PositionOnly) != 0); // 2026-12-13
                ownerB.PlaceBody(b.World, (b.Flags2 & RigidBody.PositionOnly) == 0); // 2026-12-13
                var (amin, amax) = ha[i].Bounds(a.World);
                var (bmin, bmax) = hb[j].Bounds(b.World);
                if (!CollisionWorld.Overlap(amin, amax, bmin, bmax)) continue;
                if (!ConvexHull.HullsContact_282778(ha[i], a.World, hb[j], b.World, out var push, out var contact)) continue;
                var n = GameMath.Ps2Mul(push, GameMath.InverseLength(push)); // 2026-12-13
                push = -push; // 2026-12-13
                a.Decelerate(a.Decel, 1f);
                b.Decelerate(b.Decel, 1f);
                a.CorrectCapped_28D450(push);
                b.CorrectCapped_28D450(-GameMath.Ps2Mul(push, 0.50005f)); // 2026-12-13
                BodyResponse_28BE10(a, ownerA, contact, n, b, ownerB);
                a.Flags |= RigidBody.TouchB;
                a.InstanceContact?.Invoke(ownerB, j);
                b.Flags |= RigidBody.TouchB;
                b.InstanceContact?.Invoke(ownerA, i);
            }
    }

    private void InstanceContacts_28E780(RigidBody body, CollisionWorld world)
    {
        body.LastContact = null;
        if (body.CollisionMask == 0) return;
        Vector3 min = body.Position, max = body.Position; // 2026-12-08
        CollisionWorld.GrowBox_1FF8F8(body.Radius, ref min, ref max); // 2026-12-08
        var query = World.StartQuery(0x14, 1, 0x10, true, this); // 2026-12-08
        World.QueryInstances(this, min, max, body.CollisionMask, query); // 2026-12-08
        AgentLabWorld.BodiesOf(query, _contactBodies); // 2026-12-08
        var hits = _contactBodies; // 2026-12-08
        int count = hits.Count; // 2026-12-08
        for (int i = 0; i < count; i++)
        {
            if (hits[i].Owner is DynamicSceneryInstance scenery) // Amedo 2026-10-06
            {
                ContactsWithScenery_28EBD0(body, scenery, hits[i].Parts, world);
                continue;
            }
            if (hits[i].Owner is not AgentLabAgent target || ReferenceEquals(target.AttachedTo, this)) continue;
            if (target.SteppedBody is { } other)
            {
                BodyPair_292288(body, target, other, hits[i].Parts); // Amedo 2026-10-01
                continue;
            }
            ContactsWithInstance_28EBD0(body, target, hits[i].Parts, world);
        }
    }

    private bool ContactsWithInstance_28EBD0(RigidBody body, AgentLabAgent target, List<(ConvexHull Hull, Matrix4x4 World)> parts, CollisionWorld world)
    {
        bool touched = false;
        for (int i = 0; i < parts.Count; i++)
        {
            var (hull, m) = parts[i];
            if (!body.ContactHull_28E900(hull, m, out var push, out var contact, out var normal)) continue;
            if (!ReferenceEquals(target, body.IgnoredContact))
            {
                body.Decelerate(body.Decel, 1f);
                var surface = target.HullCount_1F04B8() > 0 ? world.SurfaceAt(target.HullSurfaceIndex_1F07D8(i)) : world.SurfaceAt(0); // Amedo
                if (Response_28C738(body, target, contact, normal, surface)) body.PushOut_28D330(push, true); // 2026-12-13
            }
            body.Flags |= RigidBody.TouchB;
            body.InstanceContact?.Invoke(target, i);
            touched = true;
        }
        if (touched) body.LastContact = target;
        return touched;
    }

    // Amedo 2026-10-06
    private bool ContactsWithScenery_28EBD0(RigidBody body, DynamicSceneryInstance target, List<(ConvexHull Hull, Matrix4x4 World)> parts, CollisionWorld world)
    {
        bool touched = false;
        for (int i = 0; i < parts.Count; i++)
        {
            var (hull, m) = parts[i];
            if (!body.ContactHull_28E900(hull, m, out var push, out var contact, out var normal)) continue;
            if (!ReferenceEquals(target, body.IgnoredContact))
            {
                body.Decelerate(body.Decel, 1f);
                if (SceneryResponse_28C738(body, target, contact, normal)) body.PushOut_28D330(push, true); // 2026-12-13
            }
            body.Flags |= RigidBody.TouchB;
            body.InstanceContact?.Invoke(target, i);
            touched = true;
        }
        if (touched) body.LastContact = target;
        return touched;
    }

    // Amedo 2026-10-06
    private bool SceneryResponse_28C738(RigidBody body, DynamicSceneryInstance target, Vector3 contact, Vector3 normal)
    {
        var (prev, cur, dt) = target.MotionFrames_192360();
        var point = GameMath.Transform3(body.World, contact); // 2026-12-13
        var (surfaceVelocity, surfaceSpin) = SurfaceMotion_28B020(dt, prev, cur, point);
        var n = -normal;
        var local = GameMath.Transform3(body.Inverse, point); // 2026-12-13
        float j = body.ImpulseMagnitude_28AE38(local, surfaceVelocity, n, body.Bounce, body.BounceK);
        var impulse = GameMath.Ps2Mul(n, -j); // 2026-12-13
        BodyOwnerHit_23CD00(target, body.Velocity, -impulse);
        if ((AgentFlags & 0x8000) != 0) BodyHit_23D1E0(null, point, impulse);
        body.Flags2 &= ~RigidBody.ContactThisStep;
        body.RespondMoving_28C358(point, n, surfaceVelocity, surfaceSpin);
        return true;
    }

    private bool Response_28C738(RigidBody body, AgentLabAgent target, Vector3 contact, Vector3 normal, CollisionWorld.Surface surface)
    {
        if (target.HasMotionComponent) return MovingResponse_28C738(body, target, contact, normal); // Amedo 2026-10-01
        float j = body.ImpulseMagnitude(contact, normal, body.Bounce, body.BounceK);
        var impulse = GameMath.Ps2Mul(normal, j); // 2026-12-13
        var reaction = -impulse;
        var point = GameMath.Transform3(body.World, contact); // 2026-12-13
        bool respond = target.BodyHit_23D1E0(this, point, GameMath.Ps2Mul(reaction, body.ContactScale)); // 2026-12-13
        BodyOwnerHit_23CD00(target, body.Velocity, reaction);
        if ((AgentFlags & 0x8000) != 0) BodyHit_23D1E0(target, point, impulse);
        body.Flags2 &= ~RigidBody.ContactThisStep;
        if (!respond) return false;
        body.SurfaceContact_28B7E8(contact, normal, surface);
        return true;
    }

    // Amedo 2026-10-01
    private void BodyPair_292288(RigidBody a, AgentLabAgent other, RigidBody b, List<(ConvexHull Hull, Matrix4x4 World)> parts)
    {
        bool asleep = (b.Flags & RigidBody.Asleep) != 0;
        if (b.IsBox)
        {
            if (!asleep && b.Order < a.Order) return;
            SphereBox_28E558(a, this, b, other, parts);
            return;
        }
        if (!asleep && b.Order < a.Order) return;
        if (a.IsEllipsoid || b.IsEllipsoid)
        {
            bool meet = CollideEllipsoids_28E218(a, this, b, other); // Amedo
            if (Tracing) Trace($"ellipsoid pair with {other.Entity.Name}: {(meet ? "meet" : "apart")}");
            return;
        }
        SphereSphere_28DF40(a, this, b, other);
    }

    // Amedo
    private static bool CollideEllipsoids_28E218(RigidBody a, AgentLabAgent ownerA, RigidBody b, AgentLabAgent ownerB) // 2026-12-13
    {
        var ea = GameMath.Ps2Mul(a.Ellipsoid, a.Radius); // 2026-12-13
        var eb = GameMath.Ps2Mul(b.Ellipsoid, b.Radius); // 2026-12-13
        bool meet = Ellipsoids.Meet_2906D0(a.World, ea, b.World, eb, out var offset, out _);
        if (!meet) return false;
        // 2026-12-13
        var push = -GameMath.Ps2Sub(GameMath.Ps2Add(a.Position, offset), b.Position);
        var back = -GameMath.Ps2Mul(push, 0.50005f);
        a.CorrectCapped_28D450(push);
        b.CorrectCapped_28D450(back);
        var point = GameMath.Ps2Mul(GameMath.Ps2Add(a.Position, b.Position), 0.5f);
        var n = GameMath.Ps2Mul(push, GameMath.InverseLength(push));
        a.Decelerate(a.Decel, 1f);
        b.Decelerate(b.Decel, 1f);
        BodyResponse_28BE10(a, ownerA, point, -n, b, ownerB);
        a.Flags |= RigidBody.TouchB;
        a.InstanceContact?.Invoke(ownerB, 0);
        b.Flags |= RigidBody.TouchB;
        b.InstanceContact?.Invoke(ownerA, 0);
        return true;
    }

    // Amedo 2026-10-01
    private static bool SphereSphere_28DF40(RigidBody a, AgentLabAgent ownerA, RigidBody b, AgentLabAgent ownerB) // 2026-12-13
    {
        // 2026-12-13
        var pa = a.Position;
        var pb = b.Position;
        var d = GameMath.Ps2Sub(pa, pb);
        float depth = GameMath.Ps2Sub(GameMath.Ps2Add(a.Radius, b.Radius), GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(d)));
        if (!(0f < depth)) return false;
        var point = GameMath.Ps2Add(pa, GameMath.Ps2Mul(GameMath.Ps2Sub(pb, pa), a.Radius));
        var n = GameMath.Ps2Mul(d, GameMath.InverseLength(d));
        var push = GameMath.Ps2Mul(n, depth);
        a.CorrectCapped_28D450(push);
        b.CorrectCapped_28D450(-GameMath.Ps2Mul(push, 0.50005f));
        a.Decelerate(a.Decel, 1f);
        b.Decelerate(b.Decel, 1f);
        BodyResponse_28BE10(a, ownerA, point, -n, b, ownerB);
        a.Flags |= RigidBody.TouchB;
        a.InstanceContact?.Invoke(ownerB, 0);
        b.Flags |= RigidBody.TouchB;
        b.InstanceContact?.Invoke(ownerA, 0);
        return true;
    }

    // Amedo 2026-10-01
    private static bool SphereBox_28E558(RigidBody a, AgentLabAgent ownerA, RigidBody b, AgentLabAgent ownerB, List<(ConvexHull Hull, Matrix4x4 World)> parts)
    {
        bool touched = false;
        for (int i = 0; i < parts.Count; i++)
        {
            if (!a.ContactHull_28E900(parts[i].Hull, b.World, out var push, out var contact, out var normal)) continue;
            a.Decelerate(a.Decel, 1f);
            b.Decelerate(b.Decel, 1f);
            a.CorrectCapped_28D450(push);
            b.CorrectCapped_28D450(-GameMath.Ps2Mul(push, 0.50005f)); // 2026-12-13
            var point = GameMath.Transform3(a.World, contact); // 2026-12-13
            BodyResponse_28BE10(a, ownerA, point, -normal, b, ownerB);
            a.Flags |= RigidBody.TouchB;
            a.InstanceContact?.Invoke(ownerB, i);
            b.Flags |= RigidBody.TouchB;
            b.InstanceContact?.Invoke(ownerA, 0);
            touched = true;
        }
        return touched;
    }

    // Amedo 2026-10-01
    private static void BodyResponse_28BE10(RigidBody a, AgentLabAgent ownerA, Vector3 point, Vector3 n, RigidBody b, AgentLabAgent ownerB)
    {
        // 2026-12-13
        float e = GameMath.Ps2Mul(a.Bounce, b.Bounce);
        float grip = MathF.Min(b.Grip, a.Grip);
        var la = GameMath.Transform3(a.Inverse, point);
        var lb = GameMath.Transform3(b.Inverse, point);
        float j = a.PairImpulse_28AB68(e, a.BounceK, la, b, lb, n);
        var impulse = GameMath.Ps2Mul(n, -j);
        a.ApplyImpulse_289CC0(impulse, la);
        if ((ownerA.AgentFlags & 0x8000) != 0) ownerA.BodyHit_23D1E0(ownerB, point, impulse);
        if ((ownerB.AgentFlags & 0x8000) != 0) ownerB.BodyHit_23D1E0(ownerA, point, -impulse);
        b.ApplyImpulse_289CC0(-impulse, lb);
        float limit = GameMath.Ps2Mul(j, grip);
        var slide = GameMath.Ps2Sub(a.PointVelocity(la), b.PointVelocity(lb));
        slide = GameMath.Ps2Sub(slide, GameMath.Ps2Mul(n, GameMath.Ps2Dot(slide, n)));
        slide = GameMath.Ps2Mul(slide, GameMath.InverseLength(slide));
        var friction = GameMath.Ps2Mul(slide, -a.PairImpulse_28AB68(0f, 0f, la, b, lb, slide));
        if (limit < GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(friction)))
        {
            float scale = GameMath.InverseLength(friction);
            friction = new Vector3(GameMath.Ps2Mul(GameMath.Ps2Mul(friction.X, scale), limit), GameMath.Ps2Mul(GameMath.Ps2Mul(friction.Y, scale), limit), GameMath.Ps2Mul(GameMath.Ps2Mul(friction.Z, scale), limit));
        }
        a.ApplyImpulse_289CC0(friction, la);
        b.ApplyImpulse_289CC0(-friction, lb);
    }

    // Amedo 2026-10-01
    private bool MovingResponse_28C738(RigidBody body, AgentLabAgent target, Vector3 contact, Vector3 normal)
    {
        var (prev, cur, dt) = target.MotionFrames_192360();
        var point = GameMath.Transform3(body.World, contact); // 2026-12-13
        var (surfaceVelocity, surfaceSpin) = SurfaceMotion_28B020(dt, prev, cur, point);
        var n = -normal;
        var local = GameMath.Transform3(body.Inverse, point); // 2026-12-13
        float j = body.ImpulseMagnitude_28AE38(local, surfaceVelocity, n, body.Bounce, body.BounceK);
        var impulse = GameMath.Ps2Mul(n, -j); // 2026-12-13
        var reaction = -impulse;
        bool respond = target.BodyHit_23D1E0(this, point, GameMath.Ps2Mul(reaction, body.ContactScale)); // 2026-12-13
        BodyOwnerHit_23CD00(target, body.Velocity, reaction);
        if ((AgentFlags & 0x8000) != 0) BodyHit_23D1E0(target, point, impulse);
        body.Flags2 &= ~RigidBody.ContactThisStep;
        if (!respond) return false;
        body.RespondMoving_28C358(point, n, surfaceVelocity, surfaceSpin);
        return true;
    }

    // Amedo 2026-10-01
    private static (Vector3 Velocity, Vector3 Spin) SurfaceMotion_28B020(float dt, Matrix4x4 prev, Matrix4x4 cur, Vector3 point)
    {
        // 2026-12-13
        var onSurface = GameMath.Transform3(GameMath.RigidInverse_18E808(cur), point);
        var moved = GameMath.Transform3(prev, onSurface);
        float rate = GameMath.Ps2Div(1f, dt);
        var velocity = new Vector3(GameMath.Ps2Mul(rate, GameMath.Ps2Sub(point.X, moved.X)), GameMath.Ps2Mul(rate, GameMath.Ps2Sub(point.Y, moved.Y)), GameMath.Ps2Mul(rate, GameMath.Ps2Sub(point.Z, moved.Z)));
        var q = GameMath.MatrixToQuat_186900(GameMath.Mul_18E5A0(cur, GameMath.RigidInverse_18E808(prev)));
        int angle = GameMath.AxisAngle_186B50(ref q, out var axis);
        float radians = GameMath.Ps2Mul(angle, 9.58738e-05f);
        float backRate = GameMath.Ps2Div(1f, -dt);
        return (velocity, GameMath.Ps2Mul(GameMath.Ps2Mul(axis, radians), backRate));
    }

    internal bool BodyHit_23D1E0(AgentLabAgent? sender, Vector3 point, Vector3 force)
    {
        if (sender is not null) HitWhileMoving_23D520(sender, point, force); // Amedo
        float hard = GameMath.Ps2Dot(force, force); // 2026-12-18
        if (_physics is { Body: not null } && 10f < hard) MakeNoise_209BC8(12f, MathF.Min(GameMath.Ps2Mul(hard, 3f), 1f), point); // 2026-12-18
        return RecordHit_3C(sender, force); // Amedo 2026-09-30
    }

    // Amedo
    private void HitWhileMoving_23D520(AgentLabAgent sender, Vector3 point, Vector3 force)
    {
        if (_contactResponse is not { } args) return;
        if (_wobble is null || !ReferenceEquals(_wobble.Args, args))
        {
            if (((WArg(args, 27) >> 14) & 1) != 0) FollowMotionBlock_23DB78(args, ContextClock_197618()); // 2026-12-18
        }
        else if (_physics is { Body: { } body } && (body.Flags & RigidBody.Asleep) != 0)
        {
            Wake_291308();
            if (1.0000001e-06f < GameMath.Ps2Dot(force, force)) Knock_24BC60(force, point); // 2026-12-18
        }
        ContactReply_23B5A0(args, sender);
    }

    // Amedo 2026-09-30
    internal bool RecordHit_3C(AgentLabAgent? sender, Vector3 force) => ControllerType switch
    {
        13 => CrateBodyHit_13D220(sender, force),
        12 or 15 => CharacterBodyHit_140C20(sender, force),
        14 or 17 or 18 or 19 or 20 => true, // Amedo
        16 => GenericBodyHit_141150(sender),
        _ => UnknownBodyHit(),
    };

    private bool GenericBodyHit_141150(AgentLabAgent? sender)
    {
        bool respond = ((Motion10 >> 13) & 1) != 0;
        if (respond) TriggerEventSlot(3, sender);
        return respond;
    }

    private bool UnknownBodyHit()
    {
        if (!_bodyHitMissing) World.Unimplemented("physics", ControllerType, "controller vt+0x3C (hit by rigid body)");
        _bodyHitMissing = true;
        return true;
    }

    private bool CrateBodyHit_13D220(AgentLabAgent? sender, Vector3 force)
    {
        float power = GameMath.Ps2Dot(force, force); // 2026-12-18
        var d = GameMath.Ps2Mul(force, GameMath.InverseLength(force)); // 2026-12-18
        uint flags = Instance.Source.StateFlags;
        bool respond = !_brokenByBody;
        int slot;
        if (d.Y < -0.707f)
        {
            if (25f < power) return CrateBroken(sender, flags, respond);
            slot = 5f < power ? 5 : 3;
        }
        else if (d.Y <= 0.707f)
        {
            if (25f < power) return CrateBroken(sender, flags, respond);
            slot = 3;
        }
        else
        {
            if (25f < power) return CrateBroken(sender, flags, respond);
            slot = 5f < power ? 4 : 3;
        }
        TriggerEventSlot(slot, sender);
        return respond;
    }

    private bool CrateBroken(AgentLabAgent? sender, uint flags, bool respond)
    {
        TriggerEventSlot(2, sender);
        if ((flags & 0x800) != 0) return respond;
        _brokenByBody = true;
        return false;
    }

    private bool CharacterBodyHit_140C20(AgentLabAgent? sender, Vector3 force)
    {
        float power = force.X * force.X + force.Y * force.Y + force.Z * force.Z;
        if (200f < power)
        {
            TriggerEventSlot(3, sender);
            TriggerEventSlot(2, sender);
        }
        else if (10f < power) TriggerEventSlot(3, sender);
        return true;
    }

    private void BodyOwnerHit_23CD00(object target, Vector3 velocity, Vector3 direction) // Amedo 2026-10-06
    {
        if (OwnCharacter is { } c)
        {
            c.TouchFrom_137858(target, velocity, direction);
            return;
        }
        if (ControllerType is >= 13 and <= 20) return; // Amedo
        if (!_bodyOwnerMissing) World.Unimplemented("physics", ControllerType, "controller vt+0x44 (its rigid body hit something)");
        _bodyOwnerMissing = true;
    }
}
