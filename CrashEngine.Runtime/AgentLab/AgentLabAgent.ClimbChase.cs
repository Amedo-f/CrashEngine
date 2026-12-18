using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.AgentLab;

// Amedo
public sealed partial class AgentLabAgent
{
    // 2026-12-15
    private uint StepClimbingChase_231538(float elapsed)
    {
        if (ChaseArrived(out var here)) return 1;
        var target = _moveLeg!.Target_10;
        var body = _physics;
        bool onFloor = body is null || !(0.3f >= body.GroundNormal.Y);
        bool grounded = onFloor && here.Y <= target.Y;
        var normal = default(Vector4);
        var direction = default(Vector4);
        var place = Place;
        if (grounded)
        {
            place.RotateAndTranslate_18AFA8();
            var physics = _forces!;
            SteerTowards_22CD68(new Vector3(target.X, target.Y, target.Z), Ps2Mul(physics.Parameter0_40, elapsed), physics.Parameter1_44, physics.Parameter3_4C);
        }
        else
        {
            if (body is null) // 2026-12-15
            {
                World.Unimplemented("motion", 13, "a climbing chase below its target with no rigid body (0x231538 reads its contact normal)"); // 2026-12-15
                return 0; // 2026-12-15
            }
            normal = new Vector4(body.GroundNormal, 1f);
            float inverse = InvLength_11C030(2.4999998e-09f, normal);
            normal.X = Ps2Mul(normal.X, inverse);
            normal.Y = Ps2Mul(normal.Y, inverse);
            normal.Z = Ps2Mul(normal.Z, inverse);
            var box = Cell.Collision_10.Box_30;
            var foot = box.Max;
            foot.X = Ps2Add(Ps2Mul(Ps2Sub(foot.X, box.Min.X), 0.5f), box.Min.X);
            foot.Y = Ps2Add(Ps2Mul(Ps2Sub(foot.Y, box.Min.Y), 0.5f), box.Min.Y);
            foot.Z = Ps2Add(Ps2Mul(Ps2Sub(foot.Z, box.Min.Z), 0.5f), box.Min.Z);
            normal.W = 1f;
            foot.W = 1f;
            float radius = _logicalRadius;
            foot.X = Ps2Sub(foot.X, Ps2Mul(normal.X, radius));
            foot.Y = Ps2Sub(foot.Y, Ps2Mul(normal.Y, radius));
            foot.Z = Ps2Sub(foot.Z, Ps2Mul(normal.Z, radius));
            var n3 = new Vector3(normal.X, normal.Y, normal.Z);
            var plane = PlaneThrough_18D130(n3, new Vector3(foot.X, foot.Y, foot.Z));
            var goal = new Vector3(target.X, target.Y, target.Z);
            if ((body.Flags & PhysicsController.TouchedTerrain) != 0) ProjectOntoPlane_18D400(plane, new Vector3(target.X, target.Y, target.Z), ref goal);
            direction = new Vector4(Ps2Sub(goal.X, foot.X), Ps2Sub(goal.Y, foot.Y), Ps2Sub(goal.Z, foot.Z), 1f);
            inverse = InvLength_11C030(2.4999998e-09f, direction);
            direction.X = Ps2Mul(direction.X, inverse);
            direction.Y = Ps2Mul(direction.Y, inverse);
            direction.Z = Ps2Mul(direction.Z, inverse);
            var side = new Vector4(Ps2Sub(Ps2Mul(normal.Y, direction.Z), Ps2Mul(normal.Z, direction.Y)),
                                   Ps2Sub(Ps2Mul(normal.Z, direction.X), Ps2Mul(normal.X, direction.Z)),
                                   Ps2Sub(Ps2Mul(normal.X, direction.Y), Ps2Mul(normal.Y, direction.X)), 1f);
            inverse = InvLength_11C030(2.4999998e-09f, side);
            side.X = Ps2Mul(side.X, inverse);
            side.Y = Ps2Mul(side.Y, inverse);
            side.Z = Ps2Mul(side.Z, inverse);
            var forward = direction;
            var across = side;
            if (Ps2Sub(target.Y, here.Y) < 0f)
            {
                forward = new Vector4(-forward.X, -forward.Y, -forward.Z, forward.W);
                across = new Vector4(-across.X, -across.Y, -across.Z, across.W);
            }
            var back = new Vector4(-normal.X, -normal.Y, -normal.Z, normal.W);
            float share = Ps2Mul(_forces!.Parameter0_40, elapsed);
            var facing = new Matrix4x4(across.X, across.Y, across.Z, across.W,
                                       forward.X, forward.Y, forward.Z, forward.W,
                                       back.X, back.Y, back.Z, back.W,
                                       0f, 0f, 0f, 1f);
            place.RotateAndTranslate_18AFA8();
            var from = MatrixToQuat_186900(place.Matrix);
            float scale = QuatInvLength_11C0B8(from, 0f, 1e-10f);
            from = new Quaternion(Ps2Mul(from.X, scale), Ps2Mul(from.Y, scale), Ps2Mul(from.Z, scale), Ps2Mul(from.W, scale));
            var to = MatrixToQuat_186900(facing);
            scale = QuatInvLength_11C0B8(to, 0f, 1e-10f);
            to = new Quaternion(Ps2Mul(to.X, scale), Ps2Mul(to.Y, scale), Ps2Mul(to.Z, scale), Ps2Mul(to.W, scale));
            var turned = Slerp_187100(Ps2Mul(Ps2Min(share, 1f), elapsed), from, to);
            place.SyncRotation();
            if (place.TurnTo(PlaceTransform.AsVector(turned))) PlaceMoved();
        }

        float speed = ChaseSpeed_20F1C0(0f);
        var motion = _motion;
        Vector4 move;
        if (grounded)
        {
            place.RotateAndTranslate_18AFA8();
            move = new Vector4(place.Matrix.M31, place.Matrix.M32, place.Matrix.M33, place.Matrix.M34);
            move.X = Ps2Mul(move.X, speed);
            move.Y = Ps2Mul(move.Y, speed);
            move.Z = Ps2Mul(move.Z, speed);
            float fall = motion.Velocity_20.Y;
            motion.StartVelocity_30 = motion.Velocity_20;
            motion.Velocity_20 = move;
            motion.Velocity_20.Y = Ps2Add(motion.Velocity_20.Y, fall);
        }
        else
        {
            if (direction.Y < 0f)
            {
                float press = -Ps2Add(Ps2Mul(MathF.Abs(Ps2Sub(0.5f, MathF.Abs(Ps2Sub(0.5f, normal.Y)))), 8f), 2f);
                move = new Vector4(Ps2Mul(Ps2Add(direction.X, Ps2Mul(normal.X, press)), 0.5f), Ps2Mul(Ps2Add(direction.Y, Ps2Mul(normal.Y, press)), 0.5f),
                                   Ps2Mul(Ps2Add(direction.Z, Ps2Mul(normal.Z, press)), 0.5f), 1f);
            }
            else move = new Vector4(Ps2Add(direction.X, -normal.X), Ps2Add(direction.Y, -normal.Y), Ps2Add(direction.Z, -normal.Z), 1f);
            move.X = Ps2Mul(move.X, speed);
            move.Y = Ps2Mul(move.Y, speed);
            move.Z = Ps2Mul(move.Z, speed);
            motion.StartVelocity_30 = motion.Velocity_20;
            motion.Velocity_20 = move;
        }

        move.X = Ps2Mul(move.X, elapsed);
        move.Y = Ps2Mul(move.Y, elapsed);
        move.Z = Ps2Mul(move.Z, elapsed);
        ChaseMove(HeldChaseMove(move));
        return 0;
    }

    // 2026-12-15
    private float ChaseSpeed_20F1C0(float turn)
    {
        float drag = _forces!.Parameter2_48;
        float speed = _motion.ChaseSpeed_10;
        if (0f < drag)
        {
            float share = Ps2Mul(turn, Ps2Mul(drag, 100f));
            speed = Ps2Sub(speed, Ps2Mul(speed, 0.9f < share ? 0.9f : share));
        }
        _motion.Speed_C = speed;
        return speed;
    }
}
