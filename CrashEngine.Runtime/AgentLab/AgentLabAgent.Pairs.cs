using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-12-14
public interface IRigidBodyInstances
{
    InstanceCell Instance_0 { get; }
    InstanceCell? Parent_D0 { get; }
    InstanceSearch PairsQuery_246D00 { get; }
    float SecondsPerClockUnit_3097E0 { get; }
    void QueryChunkInstances_1ECFC0(WorldChunk chunk, in MinMaxBox box, uint kinds, InstanceSearch query);
    void ForceVolumes_247930(PhysicsController ctrl);
    void RepelFromInstances_2482D8(PhysicsController ctrl, in Vector4 sphere, InstanceSearch query);
    object? GameNode_192118(InstanceCell instance, int kind);
    bool IsSphere_78(object body);
    bool TakesPackets_78(object node);
    PhysicsController? Controller_12C(object node);
    bool Below_246D00(InstanceCell other);
    bool ControllerVsBody_247410(PhysicsController ctrl, in Vector4 sphere, InstanceCell other, object body);
    bool HullPair_248428(PhysicsController ctrl, in Vector4 centre, in MinMaxBox box, InstanceCell other);
    bool SpherePair_253FD8(PhysicsController ctrl, in Vector4 sphere, PhysicsController other);
    void Touch_253ED8(PhysicsController ctrl, InstanceCell other);
    void ControllerVsBox_247AE0(PhysicsController ctrl, InstanceCell other, object body);
    void PairImpulse_247E10(PhysicsController ctrl, InstanceCell other);
    void Touched_22FC98(InstanceCell other, float strength);
    int ContextClockAdvance_197618();
    void Landing_24AC78(PhysicsController ctrl, float seconds);
    bool Carries_1C(object support);
    void KeepRidePosition_253F50(PhysicsController ctrl, in Vector4 position);
    void RideMovement_248918(PhysicsController ctrl, object support);
    void StopRiding_253F30(PhysicsController ctrl, object support);
}

// Amedo 2026-09-30
public sealed partial class AgentLabAgent : IRigidBodyInstances
{
    private const uint PairMask_309D78 = 0x5A010;
    private const ulong ClampImpulse = 0x200000;
    private const ulong FixedImpulse = 0x400000;
    private const ulong ForceVolumesState = 0x800000; // Amedo

    private List<object> _pairHits = new(); // Amedo

    // Amedo 2026-12-14
    internal void PairsPass_246D00()
    {
        if (_physics is not { } ctrl || ctrl.PairType >= 9) return;
        if (_destroyed || !(SteppedNow || _attachedTo is not null)) return;
        CollideRigidBodyWithInstances_246D00(ctrl, new Vector4(_sphereCenter, _logicalRadius), this);
    }

    // 2026-12-14
    public static void CollideRigidBodyWithInstances_246D00(PhysicsController ctrl, in Vector4 sphere, IRigidBodyInstances pairs)
    {
        var me = pairs.Instance_0;
        if (me.Chunk_A0 is not { } chunk) return;
        ctrl.ContactSum_50 = Vector3.Zero;
        ctrl.ContactCount_60 = 0f;
        var standing = ctrl.Standing_84;
        ctrl.Standing_84 = null;
        int type = ctrl.PairType;
        float r = sphere.W;
        var centre = new Vector4(sphere.X, sphere.Y, sphere.Z, 1f);
        var box = new MinMaxBox
        {
            Min = new Vector4(Ps2Sub(centre.X, r), Ps2Sub(centre.Y, r), Ps2Sub(centre.Z, r), 1f),
            Max = new Vector4(Ps2Add(centre.X, r), Ps2Add(centre.Y, r), Ps2Add(centre.Z, r), 1f),
        };
        if (type == 5)
        {
            float midX = Ps2Mul(Ps2Add(box.Min.X, box.Max.X), 0.5f), midZ = Ps2Mul(Ps2Add(box.Min.Z, box.Max.Z), 0.5f);
            float side = Ps2Mul(r, ctrl.Ratio);
            box.Max.X = Ps2Add(midX, side);
            box.Max.Z = Ps2Add(midZ, side);
            box.Min.X = Ps2Sub(midX, side);
            box.Min.Z = Ps2Sub(midZ, side);
        }
        var query = pairs.PairsQuery_246D00.Start(0x40, 1, 0x10, true);
        query.SkipInQuery_1EFCC8(me);
        pairs.QueryChunkInstances_1ECFC0(chunk, box, PairMask_309D78, query);
        if ((ctrl.State & ForceVolumesState) != 0) pairs.ForceVolumes_247930(ctrl);
        if (type == 6) pairs.RepelFromInstances_2482D8(ctrl, sphere, query);
        else
        {
            var parent = pairs.Parent_D0;
            for (int i = 0; i < query.Count_4; i++)
            {
                var other = query.Results_0[i]!;
                if (ReferenceEquals(other.Collision_10.LeftOut_18, me) || ReferenceEquals(other, parent)) continue;
                if (pairs.GameNode_192118(other, 5) is { } body && pairs.IsSphere_78(body))
                {
                    if (!pairs.ControllerVsBody_247410(ctrl, sphere, other, body)) continue;
                    Touched_246D00(ctrl);
                    continue;
                }
                if ((other.Collision_10.Bits_20 & InstanceHulls.StopsBodies) != 0)
                {
                    if (!pairs.HullPair_248428(ctrl, centre, box, other)) continue;
                }
                else
                {
                    if (!pairs.Below_246D00(other)) continue;
                    var node = pairs.GameNode_192118(other, 1)!;
                    if (!pairs.TakesPackets_78(node) || pairs.Controller_12C(node) is not { } theirs) continue;
                    if (!pairs.SpherePair_253FD8(ctrl, sphere, theirs)) continue;
                }
                Touched_246D00(ctrl);
                if ((other.Flags_4 & 0x8000) != 0) pairs.Touch_253ED8(ctrl, other);
                if (pairs.GameNode_192118(other, 5) is { } rigid) pairs.ControllerVsBox_247AE0(ctrl, other, rigid);
                else if (ctrl.RideObject_80 is null && ctrl.Standing_84 is null) pairs.PairImpulse_247E10(ctrl, other);
                if ((me.Flags_4 & 0x8000) != 0) pairs.Touched_22FC98(other, 0f);
            }
        }
        if ((ctrl.Flags & PhysicsController.TouchedAgent) != 0)
        {
            int advance = pairs.ContextClockAdvance_197618();
            float inverse = Ps2Div(1f, ctrl.ContactCount_60);
            float seconds = Ps2Mul(CvtSW(advance), pairs.SecondsPerClockUnit_3097E0);
            var sum = ctrl.ContactSum_50;
            ctrl.ContactSum_50 = new Vector3(Ps2Mul(sum.X, inverse), Ps2Mul(sum.Y, inverse), Ps2Mul(sum.Z, inverse));
            pairs.Landing_24AC78(ctrl, seconds);
        }
        var place = me.Place_8;
        if (ctrl.Standing_84 is { } now && pairs.Carries_1C(now))
        {
            place.SyncPlacePosition_19A3D8();
            pairs.KeepRidePosition_253F50(ctrl, place.Position);
            pairs.RideMovement_248918(ctrl, ctrl.Standing_84!);
            return;
        }
        if (standing is null || !pairs.Carries_1C(standing)) return;
        ulong count = (((ctrl.State >> 15) & 0xF) + 1) & 0xF;
        ctrl.State = (ctrl.State & ~PhysicsController.StateRideCount) | (count << 15);
        if ((ctrl.State & PhysicsController.StateRideCount) == 0x28000)
        {
            pairs.StopRiding_253F30(ctrl, standing);
            return;
        }
        place.SyncPlacePosition_19A3D8();
        pairs.KeepRidePosition_253F50(ctrl, place.Position);
        pairs.RideMovement_248918(ctrl, standing);
        ctrl.Standing_84 = standing;
    }

    // 2026-12-14
    private static void Touched_246D00(PhysicsController ctrl)
    {
        float count = Ps2Add(ctrl.ContactCount_60, 1f);
        ctrl.Flags |= PhysicsController.TouchedAgent | PhysicsController.TouchedTerrainNow;
        ctrl.ContactCount_60 = count;
    }

    InstanceCell IRigidBodyInstances.Instance_0 => Cell; // Amedo 2026-12-14
    InstanceCell? IRigidBodyInstances.Parent_D0 => _attachedTo?.Cell; // Amedo 2026-12-14
    InstanceSearch IRigidBodyInstances.PairsQuery_246D00 => World.PairsQuery_246D00; // Amedo 2026-12-14
    float IRigidBodyInstances.SecondsPerClockUnit_3097E0 => World.Clocks.SecondsPerClockUnit_3097E0; // Amedo 2026-12-14

    // Amedo 2026-12-14
    void IRigidBodyInstances.QueryChunkInstances_1ECFC0(WorldChunk chunk, in MinMaxBox box, uint kinds, InstanceSearch query)
    {
        if (chunk.Cells_160 is not { } grid) return;
        InstanceCell.QueryChunkInstances_1ECFC0(grid, box, kinds, query);
        int kept = 0;
        for (int k = 0; k < query.Count_4; k++)
            if (query.Results_0[k] is { Gone: false } cell) query.Results_0[kept++] = cell;
        query.Count_4 = (ushort)kept;
    }

    void IRigidBodyInstances.ForceVolumes_247930(PhysicsController ctrl) => ForceVolumes_247930(); // Amedo 2026-12-14

    // Amedo 2026-12-14
    void IRigidBodyInstances.RepelFromInstances_2482D8(PhysicsController ctrl, in Vector4 sphere, InstanceSearch query)
    {
        _pairHits.Clear();
        for (int k = 0; k < query.Count_4; k++)
            if (query.Results_0[k] is { } cell) _pairHits.Add(cell.Owner);
        RepelFromInstances_2482D8(ctrl, new Vector3(sphere.X, sphere.Y, sphere.Z), sphere.W);
    }

    // Amedo 2026-12-14
    object? IRigidBodyInstances.GameNode_192118(InstanceCell instance, int kind) => instance switch
    {
        AgentCell { Agent: var a } when kind == 5 => a.Component5,
        AgentCell { Agent: var a } when kind == 1 => a,
        _ => null,
    };

    bool IRigidBodyInstances.IsSphere_78(object body) => !((RigidBody)body).IsBox; // Amedo 2026-12-14
    bool IRigidBodyInstances.TakesPackets_78(object node) => ((AgentLabAgent)node).TakesPackets; // Amedo 2026-12-14
    PhysicsController? IRigidBodyInstances.Controller_12C(object node) => ((AgentLabAgent)node)._physics; // Amedo 2026-12-14
    bool IRigidBodyInstances.Below_246D00(InstanceCell other) => other is AgentCell { Agent: var o } && Phase > o.Phase; // Amedo 2026-12-14

    // Amedo 2026-12-14
    bool IRigidBodyInstances.ControllerVsBody_247410(PhysicsController ctrl, in Vector4 sphere, InstanceCell other, object body) =>
        ControllerVsBody_247410(ctrl, (RigidBody)body, ((AgentCell)other).Agent, new Vector3(sphere.X, sphere.Y, sphere.Z), sphere.W);

    // Amedo 2026-12-14
    bool IRigidBodyInstances.HullPair_248428(PhysicsController ctrl, in Vector4 centre, in MinMaxBox box, InstanceCell other)
    {
        var c = new Vector3(centre.X, centre.Y, centre.Z);
        var min = new Vector3(box.Min.X, box.Min.Y, box.Min.Z);
        var max = new Vector3(box.Max.X, box.Max.Y, box.Max.Z);
        return other.Owner switch
        {
            AgentLabAgent a => a.Body() is { } body && HullPair_248428(ctrl, a, a.AgentFlags, a.ControllerType, body.Parts, c, min, max),
            DynamicSceneryInstance d => HullPair_248428(ctrl, d, d.AgentFlags, -1, d.Body.Parts, c, min, max),
            _ => false,
        };
    }

    // Amedo 2026-12-14
    bool IRigidBodyInstances.SpherePair_253FD8(PhysicsController ctrl, in Vector4 sphere, PhysicsController other) =>
        SpherePair_249138(ctrl, other, (AgentLabAgent)other.Owner_94!, new Vector3(sphere.X, sphere.Y, sphere.Z), sphere.W);

    // Amedo 2026-12-14
    void IRigidBodyInstances.Touch_253ED8(PhysicsController ctrl, InstanceCell other)
    {
        if (other.Owner is AgentLabAgent o) o.Touched_22FC98(0f, this);
    }

    // Amedo 2026-12-14
    void IRigidBodyInstances.ControllerVsBox_247AE0(PhysicsController ctrl, InstanceCell other, object body) =>
        ControllerVsBox_247AE0(ctrl, (RigidBody)body, ((AgentCell)other).Agent, _sphereCenter);

    // Amedo 2026-12-14
    void IRigidBodyInstances.PairImpulse_247E10(PhysicsController ctrl, InstanceCell other)
    {
        if (other.Owner is AgentLabAgent o) PairImpulse_247E10(ctrl, o);
    }

    void IRigidBodyInstances.Touched_22FC98(InstanceCell other, float strength) => Touched_22FC98(strength, other.Owner); // Amedo 2026-12-14
    int IRigidBodyInstances.ContextClockAdvance_197618() => (int)ContextClock_197618().Advance_08; // Amedo 2026-12-14
    void IRigidBodyInstances.Landing_24AC78(PhysicsController ctrl, float seconds) => Landing(ctrl, ctrl.ContactSum_50, seconds); // Amedo 2026-12-14
    bool IRigidBodyInstances.Carries_1C(object support) => Carries_1C(support); // Amedo 2026-12-14
    void IRigidBodyInstances.KeepRidePosition_253F50(PhysicsController ctrl, in Vector4 position) => KeepRidePosition_253F50(ctrl, new Vector3(position.X, position.Y, position.Z)); // Amedo 2026-12-14
    void IRigidBodyInstances.RideMovement_248918(PhysicsController ctrl, object support) => RideMovement_248918(ctrl, support); // Amedo 2026-12-14
    void IRigidBodyInstances.StopRiding_253F30(PhysicsController ctrl, object support) => StopRiding_253F30(ctrl); // Amedo 2026-12-14

    // Amedo
    internal bool MotionCarries_18 { get; private set; } = true;

    private static bool Carries_1C(object support) => support switch
    {
        AgentLabAgent a => a.HasMotionComponent && a.MotionCarries_18,
        DynamicSceneryInstance => true,
        _ => false,
    };

    private static (Matrix4x4 Prev, Matrix4x4 Cur) SupportFrames(object support) => support switch
    {
        AgentLabAgent a => a.MotionFrames_192360() is var f ? (f.Prev, f.Cur) : default,
        DynamicSceneryInstance d => d.MotionFrames_192360() is var g ? (g.Prev, g.Cur) : default,
        _ => (Matrix4x4.Identity, Matrix4x4.Identity),
    };

    private static Matrix4x4 SupportMatrix(object support) => support switch
    {
        AgentLabAgent a => a.PlaceMatrix_18AFA8(), // 2026-12-18
        DynamicSceneryInstance d => d.GameMatrix,
        _ => Matrix4x4.Identity,
    };

    // Amedo
    private static void KeepRidePosition_253F50(PhysicsController ctrl, Vector3 position)
    {
        if (ctrl.RideObject_80 is not { } ride) return;
        ctrl.RideLocal_70 = Transform3(RigidInverse_18E808(SupportFrames(ride).Cur), position); // 2026-12-13
    }

    // 2026-12-13
    private Vector3 PlacePosition()
    {
        var place = Place;
        place.SyncPosition();
        return new Vector3(place.Position.X, place.Position.Y, place.Position.Z);
    }

    // Amedo
    private void StopRiding_253F30(PhysicsController ctrl)
    {
        ctrl.RideObject_80 = null;
        ctrl.Standing_84 = null; // 2026-12-14
        _keep88 &= ~0x40u;
    }

    // Amedo
    private void ResetContacts_2541B8(PhysicsController ctrl)
    {
        bool touched = (ctrl.Flags & (PhysicsController.TouchedAgent | PhysicsController.TouchedTerrain)) != 0;
        ctrl.State = (ctrl.State & ~(PhysicsController.StateHadContact | PhysicsController.StateFloor | PhysicsController.StateWall)) | (touched ? PhysicsController.StateHadContact : 0UL);
        ctrl.Flags &= ~(PhysicsController.TouchedAgent | PhysicsController.TouchedTerrain | PhysicsController.TouchedTerrainNow);
        StopRiding_253F30(ctrl);
    }

    // Amedo
    private void RideMovement_248918(PhysicsController ctrl, object support)
    {
        // 2026-12-13
        var place = Place;
        var position = PlacePosition();
        if (!ReferenceEquals(support, ctrl.RideObject_80))
        {
            _keep88 |= 0x40;
            ctrl.RideObject_80 = support;
            ctrl.RideLocal_70 = Transform3(RigidInverse_18E808(SupportMatrix(support)), position);
            if (Tracing) Trace($"rides {(support as AgentLabAgent)?.Entity.Name ?? "dynamic scenery"}");
            return;
        }
        var (prev, cur) = SupportFrames(support);
        var delta = Ps2Sub(Transform3(cur, ctrl.RideLocal_70), position);
        int yaw = -Asin16_18B7F8(Mul_18E5A0(RigidInverse_18E808(prev), cur).M13);
        MoveBy(delta);
        if (yaw != 0)
        {
            place.SyncRotation();
            place.MarkTurned();
            place.Rotation = PlaceTransform.AsVector(Mul_18D558(RotationY_18D620(yaw), PlaceTransform.AsQuaternion(place.Rotation)));
            PlaceMoved();
        }
        float seconds = Ps2Mul(CvtSW((int)Math.Round(World.Dt * 9000.0)), AnimationPlayback.SecondsPerClockUnit);
        var next = Ps2Add(_prevVelocity, Ps2Mul(delta, seconds));
        _prevVelocity = _velocity;
        _velocity = next;
    }

    private bool HullPair_248428(PhysicsController ctrl, object other, uint otherFlags, int otherController, List<(ConvexHull Hull, Matrix4x4 World)> parts, Vector3 center, Vector3 qmin, Vector3 qmax) // Amedo
    {
        if (other is AgentLabAgent o && !Unrelated(o)) return false; // 2026-12-14
        bool contact = false;
        // 2026-12-13
        float r = Ps2Sub(qmax.Y, center.Y);
        var frame = PlaceMatrix_18AFA8(); // 2026-12-18
        frame.M41 = Ps2Add(frame.M41, Ps2Sub(center.X, frame.M41));
        frame.M42 = Ps2Add(frame.M42, Ps2Sub(center.Y, frame.M42));
        frame.M43 = Ps2Add(frame.M43, Ps2Sub(center.Z, frame.M43));
        for (int hull = 0; hull < parts.Count; hull++) // Amedo
        {
            var (shape, m) = parts[hull];
            var (hmin, hmax) = shape.Bounds(m);
            if (!CollisionWorld.Overlap(qmin, qmax, hmin, hmax)) continue; // Amedo
            Vector3 push;
            if (ctrl.PairType == 5)
            {
                float side = Ps2Mul(r, ctrl.Ratio);
                if (!HullQueries.EllipsoidTouchesHull_1FD178(shape, frame, new Vector4(side, r, side, 1f), m, out var push4, out _)) continue; // 2026-12-07
                push = new Vector3(push4.X, push4.Y, push4.Z);
            }
            else
            {
                if (!HullQueries.SphereInHull_200890(r, shape, new Vector4(Transform3(RigidInverse_18E808(m), center), 1f), out var pushedLocal)) continue; // 2026-12-07
                push = Rotate3(m, new Vector3(pushedLocal.X, pushedLocal.Y, pushedLocal.Z));
            }
            contact = true;
            if (ctrl.Has(PhysicsController.Bit55)) continue;
            push = Ps2Mul(push, 0.99f);
            MoveBy(push);
            _prevVelocity = _velocity;
            ContactLanding_24A9D8(ctrl, other, otherFlags, push); // Amedo 2026-10-06
            if (HullSurface_1EB3B0(other, hull) is { HurtsAgents: true } surface) SurfaceContact_vt4C(surface, other as AgentLabAgent); // Amedo
        }
        return contact;
    }

    // Amedo
    private CollisionWorld.Surface? HullSurface_1EB3B0(object owner, int hull)
    {
        if (Chunk.Collision is not { } world) return null;
        return owner switch
        {
            AgentLabAgent a => a.HullCount_1F04B8() == 0 ? null : world.SurfaceAt(a.HullSurfaceIndex_1F07D8(hull)),
            DynamicSceneryInstance => world.SurfaceAt(0), // Amedo
            _ => null,
        };
    }

    // Amedo
    private void SurfaceContact_vt4C(CollisionWorld.Surface surface, AgentLabAgent? from)
    {
        if (ControllerType < 0) return;
        Trace($"surface {surface.Id} contact (kind 0x{surface.HitKind:X}, damage {surface.HitAmount}) from {from?.Entity.Name ?? "scenery"}");
        if (ControllerType == 12 && OwnCharacter is { } c) c.Damage(new Vector4(surface.HitSource, 1f), surface.HitKind, surface.HitAmount, from ?? (object)this); // Amedo 2026-12-14
        else if (from is not null) ReceiveDamage(surface.HitKind, surface.HitAmount, 0f, from, false);
    }

    private List<uint>? _ownedResponse;

    private List<uint> WritableResponse()
    {
        if (ReferenceEquals(_contactResponse, _ownedResponse) && _ownedResponse is not null) return _ownedResponse;
        var copy = new List<uint>(_contactResponse!);
        while (copy.Count < MotionBlockWords) copy.Add(0u); // Amedo
        if (_wobble is { } w && ReferenceEquals(w.Args, _contactResponse)) w.Args = copy;
        _contactResponse = _ownedResponse = copy;
        return copy;
    }

    private void SetTouchMessage_253498(List<uint> a)
    {
        if (_contactResponse is null)
        {
            _contactResponse = a.Count > 1 ? a.GetRange(1, a.Count - 1) : new List<uint>();
            AgentFlags |= 0x8000;
        }
        uint message = a.Count > 0 ? a[0] : 0u;
        if (message == 0) return;
        var p = WritableResponse();
        p[30] = message;
        p[27] |= 0x10000;
        Trace($"touch message {message}");
    }

    // 2026-12-13
    private void SetTouchMessageOn_253528(bool on)
    {
        if (_contactResponse is null) return;
        var p = WritableResponse();
        p[27] &= ~0x10000u;
        if (on) p[27] |= 0x10000;
    }

    private void ClearTouchMessage_2534F8()
    {
        if (_contactResponse is null) return;
        var p = WritableResponse();
        p[30] = 0;
        p[27] &= ~0x10000u;
    }

    // 2026-12-14
    private bool Unrelated(AgentLabAgent other) =>
        !((AgentFlags & 0x40) != 0 && HasParent_1979E8(other)) && !((other.AgentFlags & 0x40) != 0 && other.HasParent_1979E8(this));

    private bool SpherePair_249138(PhysicsController ctrl, PhysicsController theirs, AgentLabAgent other, Vector3 center, float r)
    {
        if (!Unrelated(other)) return false; // 2026-12-14
        if (ctrl.PairType == 5 || theirs.PairType == 5) return EllipsoidPair_2498E8(ctrl, theirs, other, center, r); // Amedo 2026-10-05
        // 2026-12-13
        var d = Ps2Sub(center, other._sphereCenter);
        float dist = Ps2Sqrt(LengthSquared_18AE00(d));
        if (!(0f < dist)) return false;
        float ro = other._logicalRadius;
        float overlap = Ps2Sub(Ps2Add(r, ro), dist);
        if (0f >= overlap) return false;
        float k = Ps2Div(Ps2Mul(overlap, 0.5f), dist);
        var half = Ps2Mul(d, k);
        Vector3 push;
        if (ctrl.Has(PhysicsController.Bit55)) other.MoveBy(push = ClampLength_254080(Ps2Mul(half, Ps2Div(-overlap, dist)), ro));
        else if (theirs.Has(PhysicsController.Bit55)) MoveBy(push = ClampLength_254080(Ps2Mul(half, Ps2Div(overlap, dist)), r));
        else
        {
            push = ClampLengthToShorter_254010(Ps2Mul(half, k), ro, r); // 2026-12-13
            MoveBy(push);
            push = -push;
            other.MoveBy(push);
        }
        PairImpact_249138(push, other);
        return true;
    }

    // 2026-12-13
    private void PairImpact_249138(Vector3 push, AgentLabAgent other)
    {
        float into = Ps2Mul(Ps2Dot(push, _velocity), 0.3f);
        Impact_23D6A8(Ps2Mul(Ps2Add(into, into), Ps2Add(Ps2Mul(push.X, push.X), Ps2Mul(push.Z, push.Z))));
        var mine = HullSurface_1EB3B0(this, 0); // Amedo
        var theirs = HullSurface_1EB3B0(other, 0);
        if (mine is { HurtsAgents: true } m) other.SurfaceContact_vt4C(m, this);
        if (theirs is { HurtsAgents: true } t) SurfaceContact_vt4C(t, other);
    }

    // Amedo 2026-10-05
    private bool EllipsoidPair_2498E8(PhysicsController ctrl, PhysicsController theirs, AgentLabAgent other, Vector3 center, float r)
    {
        var oc = other._sphereCenter;
        float ro = other._logicalRadius;
        // 2026-12-13
        if (!(Ps2Add(oc.Y, ro) >= Ps2Sub(center.Y, r)) || Ps2Add(center.Y, r) < Ps2Sub(oc.Y, ro)) return false;
        float reach = Ps2Add(Ps2Mul(r, ctrl.Ratio), Ps2Mul(ro, theirs.Ratio));
        float dx = Ps2Sub(center.X, oc.X), dz = Ps2Sub(center.Z, oc.Z);
        float dist = Ps2Sqrt(Ps2Add(Ps2Mul(dx, dx), Ps2Mul(dz, dz)));
        float overlap = Ps2Sub(reach, dist);
        if (0f >= overlap) return false;
        float k = Ps2Div(Ps2Mul(overlap, 0.5f), dist);
        var half = new Vector3(Ps2Mul(dx, k), 0f, Ps2Mul(dz, k));
        Vector3 push;
        if (ctrl.Has(PhysicsController.Bit55))
        {
            float back = Ps2Div(-overlap, dist);
            other.MoveBy(push = ClampLength_254080(new Vector3(Ps2Mul(half.X, back), 0f, Ps2Mul(half.Z, back)), ro));
        }
        else if (theirs.Has(PhysicsController.Bit55))
        {
            float out2 = Ps2Div(overlap, dist);
            MoveBy(push = ClampLength_254080(new Vector3(Ps2Mul(half.X, out2), 0f, Ps2Mul(half.Z, out2)), r));
        }
        else
        {
            push = ClampLengthToShorter_254010(new Vector3(Ps2Mul(half.X, k), 0f, Ps2Mul(half.Z, k)), ro, r); // 2026-12-13
            MoveBy(push);
            push = -push;
            other.MoveBy(push);
        }
        PairImpact_249138(push, other);
        return true;
    }

    // 2026-12-13
    private static Vector3 ClampLengthToShorter_254010(Vector3 v, float first, float second) => ClampLength_254080(v, GameMath.Ps2Min(second, first));

    private static Vector3 ClampLength_254080(Vector3 v, float max)
    {
        float len = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(v.X, v.X), GameMath.Ps2Mul(v.Y, v.Y)), GameMath.Ps2Mul(v.Z, v.Z))); // Amedo 2026-11-21
        if (!(max < len)) return v;
        float k = GameMath.Ps2Div(max, len);
        return new Vector3(GameMath.Ps2Mul(v.X, k), GameMath.Ps2Mul(v.Y, k), GameMath.Ps2Mul(v.Z, k));
    }

    // Amedo 2026-12-18: the original's place move inline in each caller, then QueueObject 0x197048 (MarkMoved_197048)
    internal void MoveBy(Vector3 push)
    {
        if (!Place.MoveBy(new Vector4(push, 0f))) return; // 2026-12-10
        ShowPlace(); // 2026-12-10
        MarkMoved_197048(); // 2026-12-10
    }

    private bool ContactLanding_24A9D8(PhysicsController ctrl, object other, uint otherFlags, Vector3 push) // Amedo 2026-10-06
    {
        bool airborne = ctrl.Has(PhysicsController.Airborne);
        if (!airborne && 0f <= Ps2Dot(_velocity, push)) return true; // 2026-12-13
        var n = Ps2Mul(push, InverseLength(push)); // 2026-12-13
        if (ctrl.Has(PhysicsController.Gripped) && ctrl.GripNow == 0f) ctrl.GripNow = 0.8f;
        if (0.7f < n.Y)
        {
            ctrl.State |= PhysicsController.StateFloor;
            if ((otherFlags & 0x4000) != 0 && (other is DynamicSceneryInstance || other is AgentLabAgent { HasMotionComponent: true })) ctrl.Standing_84 = other; // Amedo
        }
        else if (MathF.Abs(n.Y) < 0.3f) ctrl.State |= PhysicsController.StateWall;
        if (ctrl.Has(PhysicsController.MaxTiltSet) && n.Y < ctrl.MaxTilt)
        {
            _velocity.Y = 0f;
            return false;
        }
        if (airborne || (ctrl.State & PhysicsController.StateSmoothNormal) != 0)
        {
            if (-0.1f < Ps2Dot(n, ctrl.GroundNormal)) // 2026-12-13
            {
                ctrl.ContactSum_50 = Ps2Add(ctrl.ContactSum_50, n);
                ctrl.ContactCount_60 = Ps2Add(ctrl.ContactCount_60, 1f);
            }
            ctrl.AirTime = 0f;
        }
        return true;
    }

    private void PairImpulse_247E10(PhysicsController ctrl, AgentLabAgent other)
    {
        if (other.ControllerType < 0) return;
        // 2026-12-13
        var theirs = other.OwnCharacter is { } oc ? oc.Velocity : other._velocity;
        var impulse = LimitedImpulse(ctrl, Ps2Mul(Ps2Sub(_prevVelocity, theirs), FloatVar(0)));
        if (!(0.001f < LengthSquared_18AE00(impulse))) return;
        if (Tracing) Trace($"pair impulse {impulse} -> {other.Entity.Name}");
        other.RecordHit_3C(this, impulse);
        RecordHit_3C(other, -impulse);
    }

    // 2026-12-13
    private static Vector3 LimitedImpulse(PhysicsController ctrl, Vector3 impulse)
    {
        float limit = ctrl.ParamBC;
        if ((ctrl.State & ClampImpulse) != 0)
        {
            if (limit >= Ps2Sqrt(LengthSquared_18AE00(impulse))) return impulse;
        }
        else if ((ctrl.State & FixedImpulse) == 0) return Ps2Mul(impulse, limit);
        float inverse = InverseLength(impulse);
        return new Vector3(Ps2Mul(Ps2Mul(impulse.X, inverse), limit), Ps2Mul(Ps2Mul(impulse.Y, inverse), limit), Ps2Mul(Ps2Mul(impulse.Z, inverse), limit));
    }

    // 2026-12-13
    private bool ControllerVsBody_247410(PhysicsController ctrl, RigidBody body, AgentLabAgent owner, Vector3 center, float r)
    {
        var at = new Vector3(body.World.M41, body.World.M42, body.World.M43);
        var d = Ps2Sub(at, center);
        float reach = Ps2Add(r, body.Radius);
        float dist = Ps2Sqrt(LengthSquared_18AE00(d));
        if (!(dist < reach)) return false;
        float m = FloatVar(0);
        float inv = Ps2Div(1f, dist);
        float gap = Ps2Sub(reach, dist);
        float k = Ps2Div(m, Ps2Add(m, body.Mass));
        var n = Ps2Mul(d, inv);
        body.SetInstancePosition_291B60(Ps2Add(at, Ps2Mul(n, Ps2Mul(gap, k))));
        var rel = Ps2Sub(_prevVelocity, body.Velocity);
        var relk = Ps2Mul(rel, k);
        bool approaching = !(0f >= Ps2Dot(_prevVelocity, relk));
        float rest = Ps2Sub(1f, k);
        if (approaching) body.ApplyImpulse_289CC0(relk, Transform3(RigidInverse_18E808(body.World), center));
        var impulse = LimitedImpulse(ctrl, relk);
        if (0.01f < LengthSquared_18AE00(impulse))
        {
            impulse = -impulse;
            if (Tracing) Trace($"rigid body {owner.Entity.Name} pushes back {impulse}");
            BodyHit_23D1E0(owner, center, impulse);
            RecordHit_3C(owner, impulse);
        }
        if (approaching) _velocity = Ps2Add(_velocity, Ps2Mul(rel, -rest));
        return true;
    }

    // 2026-12-13
    private void ControllerVsBox_247AE0(PhysicsController ctrl, RigidBody body, AgentLabAgent owner, Vector3 center)
    {
        float m = FloatVar(0);
        float k = Ps2Div(m, Ps2Add(m, body.Mass));
        var rel = Ps2Sub(_prevVelocity, body.Velocity);
        var relk = Ps2Mul(rel, k);
        float rest = Ps2Sub(1f, k);
        body.ApplyImpulse_289CC0(relk, Transform3(RigidInverse_18E808(body.World), center));
        var impulse = LimitedImpulse(ctrl, relk);
        if (0.001f < LengthSquared_18AE00(impulse))
        {
            if (Tracing) Trace($"box body {owner.Entity.Name} pushes back {-impulse}");
            RecordHit_3C(owner, -impulse);
        }
        _velocity = Ps2Add(_velocity, Ps2Mul(rel, -rest));
    }

    // 2026-12-10
    private void RepelFromInstances_2482D8(PhysicsController ctrl, Vector3 sphere, float radius) => MoveBy(Repel_2480A8(ctrl, sphere, radius));

    // Amedo
    private Vector3 Repel_2480A8(PhysicsController ctrl, Vector3 center, float r)
    {
        // 2026-12-13
        var c = center;
        float r2 = Ps2Mul(r, r);
        void From(Vector3 min, Vector3 max)
        {
            var d = new Vector3(Ps2Sub(Ps2Mul(Ps2Add(min.X, max.X), 0.5f), c.X), Ps2Sub(Ps2Mul(Ps2Add(min.Y, max.Y), 0.5f), c.Y), Ps2Sub(Ps2Mul(Ps2Add(min.Z, max.Z), 0.5f), c.Z));
            float e = CollisionWorld.GetBoxReach_1FF878(min, max);
            float q = MathF.Max(Ps2Sub(LengthSquared_18AE00(d), Ps2Mul(e, e)), 0.01f);
            float s = Ps2Mul(Ps2Mul(ctrl.Grip, r2), Ps2Div(1f, q));
            if (r < s) s = r;
            float inverse = InverseLength(d);
            c = new Vector3(Ps2Add(c.X, Ps2Mul(Ps2Mul(d.X, inverse), s)), Ps2Add(c.Y, Ps2Mul(Ps2Mul(d.Y, inverse), s)), Ps2Add(c.Z, Ps2Mul(Ps2Mul(d.Z, inverse), s)));
        }
        foreach (var hit in _pairHits) // Amedo
        {
            var cell = InstanceCell.Of(hit)!; // Amedo 2026-12-08
            From(cell.BoxMin_40, cell.BoxMax_50);
        }
        return Ps2Sub(center, c);
    }

    // Amedo
    private void ForceVolumes_247930()
    {
        if (_physics is not { } ctrl) return;
        var (min, max) = CommittedBox; // Amedo
        foreach (var t in World.TriggersIn_1ECFC0(min, max, Chunk))
        {
            if (!t.ForceOn) continue;
            if (ctrl.Body is not null) ActivateResponse_23D648();
            ApplyForce_24BD78(ctrl, Rotate3(t.Matrix, new Vector3(t.Force.X, t.Force.Y, t.Force.Z)), PlacePosition()); // 2026-12-13
        }
    }

    // Amedo
    private void SetPhysicsSizes_253380(float value98, float magnet, uint direction, uint strength)
    {
        var ctrl = RigidBody_23DE78();
        ctrl.Magnet_98 = value98; // 2026-12-13
        ctrl.Magnet_9C = magnet;
        ctrl.State = (ctrl.State & ~0xC0UL) | ((ulong)(strength & 3) << 6);
        ctrl.State = (ctrl.State & ~0x300UL) | ((ulong)(direction & 3) << 8);
    }

    // Amedo
    private Vector3 MagnetForce_24BF00(PhysicsController ctrl, Vector3 point)
    {
        var p = SyncedPlacePosition(); // 2026-12-13
        var d = Vector3.Zero;
        switch ((ctrl.State >> 8) & 3)
        {
            case 0: d = GameMath.Ps2Sub(point, p); break; // 2026-12-13
            case 1:
                var place = Place; // 2026-12-13
                place.RotateAndTranslate_18AFA8(); // 2026-12-13
                d = new Vector3(place.Matrix.M31, place.Matrix.M32, place.Matrix.M33); // 2026-12-13
                break;
        }
        d = GameMath.Ps2Mul(d, GameMath.InverseLength(d)); // 2026-12-13
        ulong strength = (ctrl.State >> 6) & 3;
        if (strength is 1 or 2) return Vector3.Zero;
        return GameMath.Ps2Mul(d, ctrl.Magnet_9C); // 2026-12-13
    }

    // Amedo
    private void MagnetPullToFocus_245340()
    {
        if (FocusObject is not { } focus) return;
        if (!focus.TakesPackets) return; // 2026-12-18
        var focusCtrl = focus.RigidBody_23DE78(); // 2026-12-13
        var me = SyncedPlacePosition(); // 2026-12-13
        var force = focus.MagnetForce_24BF00(focusCtrl, me); // 2026-12-13
        force = GameMath.Ps2Mul(force, GameMath.Ps2Mul(StepTicks, AnimationPlayback.SecondsPerClockUnit)); // 2026-12-13
        ActivateResponse_23D648();
        if (_physics is not { } ctrl) return;
        ctrl.Flags |= PhysicsController.Launched | PhysicsController.Bit57;
        ctrl.State &= ~PhysicsController.StateCounter;
        var point = _sphereCenter;
        AgentLabAgent? holder = null;
        PhysicsController? held = null;
        if ((focus.AgentFlags & 0x40) != 0 && focus._attachedTo is { TakesPackets: true } h && h._physics is { } hc) // 2026-12-18
        {
            holder = h;
            held = hc;
            point = h._sphereCenter;
        }
        if (holder is null)
        {
            ApplyForce_24BD78(ctrl, force, point);
            return;
        }
        point = GameMath.Ps2Mul(GameMath.Ps2Add(point, me), 0.5f); // 2026-12-13
        force = GameMath.Ps2Mul(force, 0.5f); // 2026-12-13
        ApplyForce_24BD78(ctrl, force, point);
        holder.ApplyForce_24BD78(held!, -force, point);
    }

    // Amedo
    private void ApplyForce_24BD78(PhysicsController ctrl, Vector3 force, Vector3 point)
    {
        switch (ctrl.PairType)
        {
            case >= 1 and <= 5:
            case 8:
                _velocity = Ps2Add(_velocity, Ps2Mul(force, Ps2Mul(StepTicks, AnimationPlayback.SecondsPerClockUnit))); // 2026-12-13
                break;
            case >= 9 and <= 11:
                if (ctrl.Body is { } body) body.AddForce_2918B0(force, ToPlaceSpace(point)); // 2026-12-13
                break;
        }
    }
}
