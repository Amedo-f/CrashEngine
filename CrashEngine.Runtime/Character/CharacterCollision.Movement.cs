using System.Numerics;
using CrashEngine.Core;
using CrashEngine.Runtime.Physics;

namespace CrashEngine.Runtime.Character;

public sealed partial class CharacterCollision
{
    public const float Infinite = 1e30f;
    public const int StuckFalling = -2, NoProbeHit = -2;
    private const int SegmentEnters = 1;

    private static float LengthSquared(in Vector3 v) => GameMath.LengthSquared_18AE00(v);

    private static Vector3 Scaled(in Vector3 v, float inverse, float length) =>
        new(GameMath.Ps2Mul(GameMath.Ps2Mul(v.X, inverse), length), GameMath.Ps2Mul(GameMath.Ps2Mul(v.Y, inverse), length),
            GameMath.Ps2Mul(GameMath.Ps2Mul(v.Z, inverse), length));

    // 2026-12-08
    public void Depenetrate_2849C8(in Vector3 position, out Vector3 push, bool hulls, bool triangles, bool pushBodies, Func<object, RigidBody?>? bodyOf,
                                   out float pushed)
    {
        pushed = 0f;
        push = new Vector3(GameMath.DefaultBoxMin_3234D0.X, GameMath.DefaultBoxMin_3234D0.Y, GameMath.DefaultBoxMin_3234D0.Z);
        for (int index = 0; index < Solid_20.Count_1200; index++)
        {
            var contact = Solid_20.Contacts_0[index];
            uint kind = contact.Kind_10;
            if ((kind & ContactKind.SphereBit) != 0) continue;
            if (!((hulls && (kind & ContactKind.Hull) != 0) || (triangles && (kind & ContactKind.Triangle) != 0))) continue;
            var at = GameMath.Ps2Add(position, push);
            if (!PointInsidePlanes_2879A8(0f, contact.Space_0, position, ref contact.Outside_14)) continue;
            kind = contact.Kind_10;
            if ((kind & ContactKind.NoPush) != 0)
            {
                contact.Kind_10 = kind | ContactKind.PushRefused;
                continue;
            }
            if (!PushOutOfSpace_283508(contact.Space_0, at, out var step)) continue;
            if (pushBodies)
            {
                contact.Kind_10 |= ContactKind.PushedOut;
                RigidBody? body = null;
                if ((contact.Kind_10 & ContactKind.Hull) != 0)
                {
                    body = contact.Instance_8 is { } owner ? bodyOf?.Invoke(owner) : null; // Amedo 2026-12-08
                    if (body is { IsBox: false }) body = null;
                }
                if (body is not null)
                {
                    body.MoveBy_291500(GameMath.Ps2Mul(step, -0.5f));
                    var half = GameMath.Ps2Mul(step, 0.5f);
                    contact.Kind_10 |= ContactKind.PushShared;
                    contact.Point_20 = new Vector4(GameMath.Ps2Add(contact.Point_20.X, half.X), GameMath.Ps2Add(contact.Point_20.Y, half.Y),
                                                   GameMath.Ps2Add(contact.Point_20.Z, half.Z), contact.Point_20.W);
                }
            }
            push = GameMath.Ps2Add(push, step);
            pushed = GameMath.Ps2Add(pushed, GameMath.Ps2Sqrt(LengthSquared(step)));
        }
    }

    // 2026-12-08
    public void PushOutOfSpheres_284DF0(float height, float halfWidth, in Vector3 position, in Vector3 offset, out Vector3 push)
    {
        push = new Vector3(GameMath.DefaultBoxMin_3234D0.X, GameMath.DefaultBoxMin_3234D0.Y, GameMath.DefaultBoxMin_3234D0.Z);
        for (int index = 0; index < Solid_20.Count_1200; index++)
        {
            var contact = Solid_20.Contacts_0[index];
            uint kind = contact.Kind_10;
            if ((kind & ContactKind.Hull) == 0 || (kind & ContactKind.SphereBit) == 0) continue;
            var min = new Vector3(-halfWidth, 0f, -halfWidth);
            var max = new Vector3(halfWidth, height, halfWidth);
            var centre = new Vector3(GameMath.Ps2Sub(contact.Sphere_30.X, GameMath.Ps2Add(position.X, offset.X)),
                                     GameMath.Ps2Sub(contact.Sphere_30.Y, GameMath.Ps2Add(position.Y, offset.Y)),
                                     GameMath.Ps2Sub(contact.Sphere_30.Z, GameMath.Ps2Add(position.Z, offset.Z)));
            if (!HullQueries.SphereBox_1F8988(contact.Sphere_30.W, min, max, centre, out var away))
            {
                contact.SpherePush_40 = GameMath.DefaultBoxMin_3234D0;
                continue;
            }
            var half = GameMath.Ps2Mul(away, 0.5f);
            contact.Kind_10 |= ContactKind.PushShared | ContactKind.Touched;
            contact.SpherePush_40 = new Vector4(half, 1f);
            push = GameMath.Ps2Sub(push, half);
            contact.Point_20 = new Vector4(GameMath.Ps2Sub(contact.Point_20.X, half.X), GameMath.Ps2Sub(contact.Point_20.Y, half.Y),
                                           GameMath.Ps2Sub(contact.Point_20.Z, half.Z), contact.Point_20.W);
        }
    }

    // 2026-12-08
    public bool GroundAhead_287780(in Vector3 position, in Vector3 velocity)
    {
        const float Below = 0.8f, Near = 0.5f, Far = 1.6f;
        var ahead = new Vector3(GameMath.Ps2Add(position.X, GameMath.Ps2Mul(velocity.X, Near)),
                                GameMath.Ps2Sub(GameMath.Ps2Add(position.Y, GameMath.Ps2Mul(velocity.Y, Near)), Below),
                                GameMath.Ps2Add(position.Z, GameMath.Ps2Mul(velocity.Z, Near)));
        if (PointInsideSolidContact_283D08(0f, ahead, ContactKind.SphereBit)) return true;
        ahead = new Vector3(GameMath.Ps2Add(position.X, GameMath.Ps2Mul(velocity.X, Far)),
                            GameMath.Ps2Sub(GameMath.Ps2Add(position.Y, GameMath.Ps2Mul(velocity.Y, Far)), Below),
                            GameMath.Ps2Add(position.Z, GameMath.Ps2Mul(velocity.Z, Far)));
        return PointInsideSolidContact_283D08(0f, ahead, ContactKind.SphereBit);
    }

    // 2026-12-08
    public int CollectCrossedPlanes_285100(in Vector3 from, in Vector3 motion, Span<Vector4> planes, Span<int> contacts, int most, ref int lastContact)
    {
        const uint Skipped = ContactKind.SphereBit | ContactKind.NoPush | ContactKind.PushedOut;
        const float Near = 0.0001f, Same = 0.001f;
        int count = 0;
        for (int index = 0; index < Solid_20.Count_1200; index++)
        {
            var contact = Solid_20.Contacts_0[index];
            if ((contact.Kind_10 & Skipped) != 0) continue;
            var to = GameMath.Ps2Add(from, motion);
            if (!PointInsidePlanes_2879A8(0f, contact.Space_0, to, ref contact.Outside_14)) continue;
            int planeCount = contact.Space_0.Count_0;
            var spacePlanes = contact.Space_0.Planes_4;
            for (int planeIndex = 0; planeIndex < planeCount; planeIndex++)
            {
                var plane = spacePlanes[planeIndex];
                float atFrom = PlaneDistance(plane, from);
                float atTo = PlaneDistance(plane, to);
                if (!(-Near < atFrom) || !(atTo < Near)) continue;
                int known = 0;
                for (; known < count; known++)
                {
                    var other = planes[known];
                    float x = GameMath.Ps2Sub(plane.X, other.X), y = GameMath.Ps2Sub(plane.Y, other.Y);
                    float z = GameMath.Ps2Sub(plane.Z, other.Z), w = GameMath.Ps2Sub(plane.W, other.W);
                    if (GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(x, x), GameMath.Ps2Mul(y, y)), GameMath.Ps2Mul(z, z)),
                                        GameMath.Ps2Mul(w, w)) < Same) break;
                }
                if (known != count) continue;
                planes[count] = plane;
                contacts[count] = index;
                count++;
                lastContact = index;
                if (count == most) return count;
            }
        }
        return count;
    }

    // 2026-12-08
    public void TouchContact_285460(int index, in Vector3 motion, in Vector3 from, in Vector3 to)
    {
        const float Share = 20f, Margin = -0.01f, Above = 0.05f;
        var contact = Solid_20.Contacts_0[index];
        var moved = GameMath.Ps2Sub(to, from);
        uint kind = contact.Kind_10;
        if ((kind & ContactKind.Hull) != 0 && (kind & ContactKind.SphereBit) == 0)
        {
            contact.Point_20 = new Vector4(GameMath.Ps2Add(contact.Point_20.X, GameMath.Ps2Mul(GameMath.Ps2Sub(moved.X, motion.X), Share)),
                                           GameMath.Ps2Add(contact.Point_20.Y, GameMath.Ps2Mul(GameMath.Ps2Sub(moved.Y, motion.Y), Share)),
                                           GameMath.Ps2Add(contact.Point_20.Z, GameMath.Ps2Mul(GameMath.Ps2Sub(moved.Z, motion.Z), Share)), contact.Point_20.W);
            contact.Kind_10 |= ContactKind.PushShared;
        }
        bool stood = false;
        if (0f < motion.Y)
        {
            var above = new Vector3(GameMath.Ps2Add(to.X, 0f), GameMath.Ps2Add(to.Y, Above), GameMath.Ps2Add(to.Z, 0f));
            stood = PointInsidePlanes_2879A8(Margin, contact.Space_0, above, ref contact.Outside_14);
        }
        contact.Kind_10 |= stood ? ContactKind.StoodOn : ContactKind.Touched;
    }

    private static Vector3 Nudged(in Vector3 motion, in Vector3 normal, float into, float nudge) =>
        new(GameMath.Ps2Add(GameMath.Ps2Sub(motion.X, GameMath.Ps2Mul(normal.X, into)), GameMath.Ps2Mul(normal.X, nudge)),
            GameMath.Ps2Add(GameMath.Ps2Sub(motion.Y, GameMath.Ps2Mul(normal.Y, into)), GameMath.Ps2Mul(normal.Y, nudge)),
            GameMath.Ps2Add(GameMath.Ps2Sub(motion.Z, GameMath.Ps2Mul(normal.Z, into)), GameMath.Ps2Mul(normal.Z, nudge)));

    // 2026-12-08
    public bool SlideStep_285730(in Vector3 from, in Vector3 motion, out Vector3 to, bool limitClimb)
    {
        const int MostPlanes = 4;
        const float Nudge = 2e-5f;
        const float NoSlide = Infinite;
        const uint MayEndInside = ContactKind.SphereBit | ContactKind.NoPush | ContactKind.PushedOut | ContactKind.Ridden;
        float shortSlide = BitConverter.Int32BitsToSingle(0x358637BE);
        Span<Vector4> planes = stackalloc Vector4[MostPlanes];
        Span<int> contacts = stackalloc int[MostPlanes];
        int best0 = -1, best1 = -1;
        int lastContact = -1;
        int count = CollectCrossedPlanes_285100(from, motion, planes, contacts, MostPlanes, ref lastContact);
        if (count == 0)
        {
            to = GameMath.Ps2Add(from, motion);
            return true;
        }
        float nearest = NoSlide;
        var bestEnd = Vector3.Zero;
        for (int index = 0; index < count; index++)
        {
            Solid_20.Contacts_0[contacts[index]].Kind_10 |= ContactKind.Touched;
            var normal = new Vector3(planes[index].X, planes[index].Y, planes[index].Z);
            float into = GameMath.Ps2Dot(motion, normal);
            var slide = Nudged(motion, normal, into, Nudge);
            if (limitClimb && GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(slide.X, slide.X), GameMath.Ps2Mul(slide.Z, slide.Z))) < slide.Y) continue;
            var end = GameMath.Ps2Add(from, slide);
            if (PointInsideSolidContact_283D08(0f, end, MayEndInside)) continue;
            float distance = GameMath.Ps2Distance(end, slide);
            if (!(distance < nearest)) continue;
            nearest = distance;
            bestEnd = end;
            best0 = contacts[index];
        }
        if (nearest != NoSlide)
        {
            to = bestEnd;
            TouchContact_285460(best0, motion, from, bestEnd);
            return true;
        }
        nearest = NoSlide;
        Span<Vector4> crossed = stackalloc Vector4[MostPlanes];
        Span<int> crossedContacts = stackalloc int[MostPlanes];
        for (int index = 0; index < count; index++)
        {
            var normal = new Vector3(planes[index].X, planes[index].Y, planes[index].Z);
            float into = GameMath.Ps2Dot(motion, normal);
            var slide = Nudged(motion, normal, into, Nudge);
            int crossedCount = CollectCrossedPlanes_285100(from, slide, crossed, crossedContacts, MostPlanes, ref lastContact);
            for (int other = 0; other < crossedCount; other++)
            {
                Solid_20.Contacts_0[crossedContacts[other]].Kind_10 |= ContactKind.Touched;
                var otherNormal = new Vector3(crossed[other].X, crossed[other].Y, crossed[other].Z);
                var crease = GameMath.Ps2Cross(normal, otherNormal);
                float along = GameMath.Ps2Dot(crease, motion);
                var away = GameMath.Ps2Add(normal, otherNormal);
                var creaseSlide = new Vector3(GameMath.Ps2Add(GameMath.Ps2Mul(crease.X, along), GameMath.Ps2Mul(away.X, Nudge)),
                                              GameMath.Ps2Add(GameMath.Ps2Mul(crease.Y, along), GameMath.Ps2Mul(away.Y, Nudge)),
                                              GameMath.Ps2Add(GameMath.Ps2Mul(crease.Z, along), GameMath.Ps2Mul(away.Z, Nudge)));
                float xx = GameMath.Ps2Mul(creaseSlide.X, creaseSlide.X);
                float zz = GameMath.Ps2Mul(creaseSlide.Z, creaseSlide.Z);
                if (GameMath.Ps2Add(GameMath.Ps2Add(xx, GameMath.Ps2Mul(creaseSlide.Y, creaseSlide.Y)), zz) < shortSlide) continue;
                if (limitClimb && GameMath.Ps2Sqrt(GameMath.Ps2Add(xx, zz)) < creaseSlide.Y) continue;
                var end = GameMath.Ps2Add(from, creaseSlide);
                if (PointInsideSolidContact_283D08(0f, end, MayEndInside)) continue;
                float distance = GameMath.Ps2Distance(end, creaseSlide);
                if (!(distance < nearest)) continue;
                nearest = distance;
                bestEnd = end;
                best0 = contacts[index];
                best1 = crossedContacts[other];
            }
        }
        if (nearest == NoSlide)
        {
            to = from;
            return false;
        }
        to = bestEnd;
        TouchContact_285460(best0, motion, from, bestEnd);
        TouchContact_285460(best1, motion, from, bestEnd);
        return true;
    }

    // 2026-12-08
    public int FindGround_285FA0(in Vector3 point, ref Vector3 normal)
    {
        const uint Skipped = ContactKind.SphereBit | ContactKind.NoPush;
        for (int index = 0; index < Solid_20.Count_1200; index++)
        {
            var contact = Solid_20.Contacts_0[index];
            if ((contact.Kind_10 & Skipped) != 0) continue;
            if (!PointInsidePlanes_2879A8(0f, contact.Space_0, point, ref contact.Outside_14)) continue;
            PushOutOfSpace_283508(contact.Space_0, point, out var push);
            float aside = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(push.X, push.X), GameMath.Ps2Mul(push.Z, push.Z)));
            if (!(aside == 0f) && !(aside < push.Y)) continue;
            contact.Kind_10 |= ContactKind.Ground | ContactKind.Marked;
            float inverse = GameMath.InvLength_11C030(LengthEpsilon, push.X, push.Y, push.Z);
            normal = GameMath.Ps2Mul(push, inverse);
            return index;
        }
        return -1;
    }

    // 2026-12-08
    public int ProbeAlong_2861F8(in Vector3 from, in Vector3 motion, ref Vector3 lastOutside, ref Vector3 normal)
    {
        const uint Skipped = ContactKind.SphereBit | ContactKind.NoPush;
        const float Smallest = 0.0001f, Upward = 0.707f, Lowest = -1e10f;
        var step = motion;
        var outside = from;
        var inside = from;
        for (int index = 0; index < Solid_20.Count_1200; index++)
        {
            var contact = Solid_20.Contacts_0[index];
            if ((contact.Kind_10 & Skipped) != 0 || PointInsidePlanes_2879A8(0f, contact.Space_0, from, ref contact.Outside_14))
                contact.Kind_10 |= ContactKind.ProbeStart;
        }
        int found = -1;
        while (Smallest < GameMath.Ps2Sqrt(LengthSquared(step)))
        {
            var probe = GameMath.Ps2Add(outside, step);
            int count = CountContactsContaining_283E50(0f, probe, ContactKind.ProbeStart);
            if (count > 0)
            {
                found = count;
                inside = probe;
            }
            else outside = probe;
            step = GameMath.Ps2Mul(step, 0.5f);
        }
        if (found == -1) return NoProbeHit;
        int result = -1;
        float highest = Lowest;
        lastOutside = outside;
        for (int index = 0; index < Solid_20.Count_1200; index++)
        {
            var contact = Solid_20.Contacts_0[index];
            if ((contact.Kind_10 & ContactKind.ProbeStart) != 0) continue;
            if (!PointInsidePlanes_2879A8(0f, contact.Space_0, inside, ref contact.Outside_14)) continue;
            int upward = 0;
            var spacePlanes = contact.Space_0.Planes_4;
            for (int planeIndex = 0; planeIndex < contact.Space_0.Count_0; planeIndex++)
            {
                var plane = spacePlanes[planeIndex];
                if (!(0f <= PlaneDistance(plane, outside))) continue;
                if (Upward < plane.Y) upward++;
                if (!(Upward <= plane.Y) || !(highest < plane.Y)) continue;
                highest = plane.Y;
                result = index;
                normal = new Vector3(plane.X, plane.Y, plane.Z);
            }
            if (upward != 0) contact.Kind_10 |= ContactKind.Ground | ContactKind.Marked;
        }
        return result;
    }

    // 2026-12-08
    public int Move_286970(float frameTime, in Vector3 from, in Vector3 motion, out Vector3 end, ref Vector3 groundNormal, bool limitClimb)
    {
        const int MostSteps = 6;
        const float Moving = 2.5e-5f, Stuck = 0.001f, Rising = 0.001f, Short = 0.05f, StepLength = 0.05f, LeastReach = 0.1f;
        const int Directions = 9;
        float maxStep = GameMath.Ps2Div(StepLength, frameTime);
        var position = from;
        bool stuck = false;
        float length = GameMath.Ps2Sqrt(LengthSquared(motion));
        int steps = GameMath.Trunc(GameMath.Ps2Div(length, maxStep)) + 1;
        if (!(steps < MostSteps + 1)) steps = MostSteps;
        float stepLength = GameMath.Ps2Div(length, GameMath.CvtSW(steps));
        float inverse = GameMath.InvLength_11C030(LengthEpsilon, motion.X, motion.Y, motion.Z);
        float squared = LengthSquared(motion);
        var step = Scaled(motion, inverse, stepLength);
        end = from;
        if (Moving < squared)
        {
            int index = 0;
            do
            {
                SlideStep_285730(position, step, out var next, limitClimb);
                index++;
                if (GameMath.Ps2Distance(next, position) < Stuck)
                {
                    stuck = true;
                    break;
                }
                position = next;
                if (index == steps) end = next;
            } while (index != steps);
        }
        else position = from;
        var normal = Vector3.Zero;
        int ground = FindGround_285FA0(position, ref normal);
        if (ground != -1) groundNormal = normal;
        else
        {
            float aside = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(motion.X, motion.X), GameMath.Ps2Mul(motion.Z, motion.Z)));
            float reach = LeastReach;
            if (LeastReach < aside) reach = aside;
            if (reach < stepLength) reach = stepLength;
            float down = -reach;
            var lastOutside = Vector3.Zero;
            var landing = Vector3.Zero;
            bool probed = false;
            int found = ProbeAlong_2861F8(position, new Vector3(0f, down, 0f), ref lastOutside, ref normal);
            if (found != NoProbeHit && found != -1)
            {
                ground = found;
                probed = true;
                landing = lastOutside;
                groundNormal = normal;
            }
            if (ground == -1)
            {
                Span<float> around = [reach, 0f, down];
                for (int index = 0; index < Directions; index++)
                {
                    var direction = new Vector3(around[index % 3], down, around[index / 3]);
                    float scale = GameMath.InvLength_11C030(LengthEpsilon, direction.X, direction.Y, direction.Z);
                    direction = Scaled(direction, scale, reach);
                    found = ProbeAlong_2861F8(position, direction, ref lastOutside, ref normal);
                    if (found < 0) continue;
                    ground = found;
                    probed = true;
                    landing = lastOutside;
                    groundNormal = normal;
                    break;
                }
            }
            if (motion.Y < Rising && probed)
            {
                var toLanding = GameMath.Ps2Sub(landing, position);
                float distance = GameMath.Ps2Sqrt(LengthSquared(toLanding));
                if (Short < distance)
                {
                    float scale = GameMath.InvLength_11C030(LengthEpsilon, toLanding.X, toLanding.Y, toLanding.Z);
                    position = GameMath.Ps2Add(position, Scaled(toLanding, scale, GameMath.Ps2Sub(distance, Short)));
                }
            }
        }
        end = position;
        if (ground != -1) return ground;
        int sphere = MarkSphereContactBelow_287F20();
        if (sphere != -1)
        {
            groundNormal = Vector3.UnitY;
            return sphere;
        }
        return stuck && motion.Y < 0f ? StuckFalling : -1;
    }

    // 2026-12-08
    public int MoveCharacter_2866F0(float frameTime, in Vector3 from, in Vector3 motion, out Vector3 end, ref Vector3 groundNormal, bool limitClimb)
    {
        const float Fall = -0.125f;
        int result = Move_286970(frameTime, from, motion, out end, ref groundNormal, limitClimb);
        if (result != StuckFalling) return result;
        var fall = new Vector3(0f, Fall, 0f);
        result = Move_286970(frameTime, from, fall, out end, ref groundNormal, limitClimb);
        if (result != StuckFalling) return result;
        var below = GameMath.Ps2Add(from, fall);
        for (int index = 0; index < Solid_20.Count_1200; index++)
        {
            var contact = Solid_20.Contacts_0[index];
            if ((contact.Kind_10 & ContactKind.SphereBit) != 0) continue;
            if (!PointInsidePlanes_2879A8(0f, contact.Space_0, below, ref contact.Outside_14)) continue;
            if ((contact.Kind_10 & ContactKind.Hull) != 0) contact.Kind_10 |= ContactKind.Ground | ContactKind.Marked;
            groundNormal = Vector3.UnitY;
            result = index;
        }
        return result != StuckFalling ? result : 0;
    }

    // 2026-12-08
    public float CastDown_287470(float above, float below, in Vector3 point, ref Vector3 hit, ref Vector4 normal, out int triangle, out object? instance)
    {
        float highest = -Infinite;
        float drop = Infinite;
        triangle = -1;
        instance = null;
        for (int index = 0; index < Solid_20.Count_1200; index++)
        {
            var contact = Solid_20.Contacts_0[index];
            var top = new Vector3(point.X, GameMath.Ps2Add(point.Y, above), point.Z);
            var bottom = new Vector3(point.X, GameMath.Ps2Sub(point.Y, below), point.Z);
            uint kind = contact.Kind_10;
            if ((kind & ContactKind.SphereBit) != 0)
            {
                if (contact.SpherePush_40.Y < 0f)
                {
                    triangle = -1;
                    instance = null;
                    return 0f;
                }
                continue;
            }
            if ((kind & ContactKind.NoPush) != 0) continue;
            if (!PointInsidePlanes_2879A8(0f, contact.Space_0, bottom, ref contact.Outside_14)) continue;
            if (ClipSegmentToSpace_283328(contact.Space_0, top, bottom, out var entry, out var plane) != SegmentEnters || !(highest < entry.Y)) continue;
            highest = entry.Y;
            if ((contact.Kind_10 & ContactKind.Hull) != 0)
            {
                instance = contact.Instance_8;
                triangle = -1;
            }
            else
            {
                triangle = index;
                instance = null;
            }
            hit = entry;
            drop = GameMath.Ps2Sub(point.Y, entry.Y);
            normal = plane;
        }
        return drop;
    }

    // 2026-12-08
    public bool StepUp_286F40(in Vector3 position, in Vector3 velocity, ref Vector3 outVelocity, bool allowed)
    {
        const float Small = 0.0001f, Moving = 0.01f, MostLift = 0.2f, Turned = 0.866f, Rising = 0.001f, LiftPerSpeed = 3f, LowerShare = 0.2f;
        var flat = new Vector3(velocity.X, 0f, velocity.Z);
        float speed = GameMath.Ps2Sqrt(LengthSquared(velocity));
        var way = flat;
        float wayLength = GameMath.Ps2Sqrt(LengthSquared(way));
        float outSpeed = GameMath.Ps2Sqrt(LengthSquared(outVelocity));
        var outFlat = new Vector3(outVelocity.X, 0f, outVelocity.Z);
        if (Small < wayLength) way = GameMath.Ps2Mul(way, GameMath.InvLength_11C030(LengthEpsilon, way.X, way.Y, way.Z));
        var outWay = outFlat;
        if (Small < GameMath.Ps2Sqrt(LengthSquared(outWay))) outWay = GameMath.Ps2Mul(outWay, GameMath.InvLength_11C030(LengthEpsilon, outWay.X, outWay.Y, outWay.Z));
        if (!allowed) return false;
        float flatSpeed = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(velocity.X, velocity.X), GameMath.Ps2Mul(velocity.Z, velocity.Z)));
        if (!(Moving < flatSpeed) || !(outSpeed < MostLift) || !(outSpeed < speed) || !(GameMath.Ps2Dot(outWay, way) < Turned)) return false;
        var lost = GameMath.Ps2Sub(flat, outFlat);
        var step = new Vector3(velocity.X, 0f, velocity.Z);
        float lostLength = GameMath.Ps2Sqrt(LengthSquared(lost));
        float inverse = GameMath.InvLength_11C030(LengthEpsilon, step.X, step.Y, step.Z);
        float lift = GameMath.Ps2Mul(GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(velocity.X, velocity.X), GameMath.Ps2Mul(velocity.Z, velocity.Z))), LiftPerSpeed);
        step = new Vector3(GameMath.Ps2Mul(GameMath.Ps2Mul(step.X, inverse), lostLength), MostLift < lift ? MostLift : lift,
                           GameMath.Ps2Mul(GameMath.Ps2Mul(step.Z, inverse), lostLength));
        var probe = GameMath.Ps2Add(position, step);
        if (PointInsideSolidContact_283D08(0f, probe, ContactKind.SphereBit)) return false;
        var groundNormal = new Vector4(lost, 1f);
        var unusedHit = Vector3.Zero;
        float drop = CastDown_287470(0f, MathF.Abs(step.Y), probe, ref unusedHit, ref groundNormal, out _, out _);
        if (!(drop == Infinite) && !(Turned < groundNormal.Y)) return false;
        outVelocity = step;
        if (!(velocity.Y < Rising) || !(Rising < speed)) return true;
        float lower = speed;
        while (true)
        {
            var test = GameMath.Ps2Add(position, outVelocity);
            test.Y = GameMath.Ps2Sub(test.Y, lower);
            if (!PointInsideSolidContact_283D08(0f, test, ContactKind.SphereBit | ContactKind.NoPush))
            {
                outVelocity.Y = GameMath.Ps2Sub(outVelocity.Y, lower);
                return true;
            }
            lower = GameMath.Ps2Sub(lower, GameMath.Ps2Mul(speed, LowerShare));
            if (!(Rising < lower)) return true;
        }
    }

    // Amedo 2026-09-27
    public void ClassFilter(int shapeClass, Func<object, uint> stateFlags, Func<object, int>? motionStateOf = null) // Amedo
    {
        if (shapeClass == 0) return;
        for (int index = 0; index < Solid_20.Count_1200; index++) // Amedo 2026-12-08
        {
            var r = Solid_20.Contacts_0[index]; // Amedo 2026-12-08
            if ((r.Kind_10 & ContactKind.Hull) == 0 || r.Instance_8 is not { } owner) continue; // 2026-12-08
            if ((stateFlags(owner) & (1u << (shapeClass & 31))) == 0) r.Kind_10 |= ContactKind.NoPush; // 2026-12-08
            else if (motionStateOf?.Invoke(owner) is 13 or 14) r.Kind_10 |= ContactKind.NoPush; // Amedo
        }
    }
}
