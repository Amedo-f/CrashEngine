using System.Numerics;
using CrashEngine.Core;
using CrashEngine.Runtime.Physics; // Amedo 2026-12-08

namespace CrashEngine.Runtime.Character;

// Amedo 2026-10-05
public sealed partial class CharacterController
{
    public Vector3 Override1A0;
    public Func<object, Vector3?>? MotionVelocityOf;

    // 2026-12-08
    private float SolveLinked_13A500(float seconds, in Vector3 move, float turn, int mode, int steps)
    {
        var reach = new Vector3(0.5f, 2f, 0.5f);
        const float Margin = 0.1f, PushScale = 1.001f, Pushed = 1f, Crushing = 0.25f, Leaning = 5e-05f, SwingLength = 1.3f, CastAbove = 0.5f;
        const float CastBelow = 0.05f, SwingGravity = 120f, AboveGround = 0.001f, Lowest = 0.45f, Highest = 0.5f, Flat = 0.99f, Pull = 15f;
        if (Link?.Follower_15FE98()?.Link is not { } secondLink) return Solve_139708(0f, seconds, move, turn, mode); // Amedo
        bool onGround = IsGrounded;
        float stepCount = GameMath.CvtSW(steps);
        float share = GameMath.Ps2Div(1f, stepCount);
        seconds = GameMath.Ps2Div(seconds, stepCount);
        var stepMove = new Vector3(GameMath.Ps2Mul(share, move.X), GameMath.Ps2Mul(share, move.Y), GameMath.Ps2Mul(share, move.Z));
        float stepTurn = GameMath.Ps2Div(turn, stepCount);
        var from = Position;
        from.Y = GameMath.Ps2Add(from.Y, CenterOffset);
        Collision.BeginContacts_287FC0();
        var hull = (Crouch.LowShape && (MotionFlagsHigh & 1u) != 0) || InAirState ? LowHull : StandHull;
        var box = new MinMaxBox { Min = new Vector4(GameMath.Ps2Sub(from, reach), 1f), Max = new Vector4(GameMath.Ps2Add(from, reach), 1f) };
        var swing = secondLink.Target1F0;
        CollisionWorld.GrowBoxByPoint_1FF678(ref box, new Vector4(GameMath.Ps2Sub(swing, reach), 1f));
        CollisionWorld.GrowBoxByPoint_1FF678(ref box, new Vector4(GameMath.Ps2Add(swing, reach), 1f));
        var low = new Vector3(box.Min.X, box.Min.Y, box.Min.Z);
        var high = new Vector3(box.Max.X, box.Max.Y, box.Max.Z);
        CollisionWorld.GrowBox_1FF8F8(GameMath.Ps2Add(GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(move)), Margin), ref low, ref high);
        box = new MinMaxBox { Min = new Vector4(low, box.Min.W), Max = new Vector4(high, box.Max.W) };
        Collision.GatherBoxTriangleContacts_283F98(_world, box, hull);
        _leftOut[0] = CellOf?.Invoke(Self);
        _leftOut[1] = CellOf?.Invoke(secondLink.Owner.Self);
        var both = GameMath.Ps2Add(from, swing);
        var middle = GameMath.Ps2Mul(both, 0.5f);
        GatherInstances(Collision, middle, Vector3.One, 0x15B010u, 2, hull);
        float turnOut = stepTurn;
        for (int left = steps; left > 0; left--)
        {
            Collision.ClearContactMarks_287F88();
            from = Position;
            from.Y = GameMath.Ps2Add(from.Y, CenterOffset);
            var turned = _getMatrix();
            var facing = new Vector3(turned.M31, turned.M32, turned.M33);
            var started = from;
            swing = secondLink.Target1F0;
            var swingVelocity = secondLink.Vec200;
            var swingPush = new Vector3(GameMath.DefaultBoxMin_3234D0.X, GameMath.DefaultBoxMin_3234D0.Y, GameMath.DefaultBoxMin_3234D0.Z);
            if (Collision.PointInsideSolidContact_283D08(0f, swing, 0))
            {
                Collision.Depenetrate_2849C8(swing, out swingPush, true, true, false, null, out float swingPushed);
                float length = GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(swingPush));
                if (Pushed < swingPushed && Crushing < GameMath.Ps2Sub(swingPushed, length) && CrushedAgents_136478()) Crushed_1367D0();
                if (length != 0f) swingPush.Y = 0f;
            }
            var motion = Limbs.Push(StandHull, turned, from, stepMove, seconds, this);
            if (Platform_1357C0(out var rideMove, out float rideTurnNow))
            {
                motion = GameMath.Ps2Add(motion, rideMove);
                turnOut = GameMath.Ps2Add(stepTurn, rideTurnNow);
            }
            else
            {
                rideMove = new Vector3(GameMath.DefaultBoxMin_3234D0.X, GameMath.DefaultBoxMin_3234D0.Y, GameMath.DefaultBoxMin_3234D0.Z);
                turnOut = stepTurn;
            }
            LastPlatform = rideMove; // Amedo
            if (Leaning < GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(Override1A0))) motion = Override1A0;
            motion = GameMath.Ps2Add(motion, swingPush);
            Rotate(turnOut); // Amedo
            if (StateFlagsOf is { } flagsOf) Collision.ClassFilter(mode, flagsOf, MotionStateOf); // Amedo
            if (StandingOn is { } support && (State70 & 0xF00) == 0x300) Collision.MarkInstanceContact_287E90(support, StandingPart, ContactKind.Ridden);
            var groundNormal = GameMath.Ps2Add(from, rideMove);
            Collision.Depenetrate_2849C8(groundNormal, out var push, true, false, true, BodyOf, out float pushed);
            push = GameMath.Ps2Mul(push, PushScale);
            float pushSquared = GameMath.LengthSquared_18AE00(push);
            if (Pushed < pushed && Crushing < GameMath.Ps2Sub(pushed, pushSquared) && CrushedAgents_136478()) Crushed_1367D0();
            CapPush(ref push, ref pushSquared);
            Vector3 start;
            if (pushSquared == 0f) start = from;
            else
            {
                groundNormal = push;
                RemoveMotionAgainst(ref motion, ref groundNormal);
                var pushNormal = Vector3.Zero;
                Collision.MoveCharacter_2866F0(1f, from, push, out start, ref pushNormal, false);
            }
            int ground = Collision.MoveCharacter_2866F0(1f, start, motion, out var end, ref groundNormal, onGround);
            LastHit = ground; // Amedo
            LastMove = motion; // Amedo
            PlaceAt_1353B8(end);
            AfterSlide_138790(ground, move, groundNormal, end); // 2026-12-08
            var step = GameMath.Ps2Sub(end, from);
            if (Collision.StepUp_286F40(end, motion, ref step, onGround)) MoveInstanceBy(step);
            DispatchTouches_135960(); // 2026-12-10
            if (CollisionActive && !CutsceneMode) // 2026-12-08
            {
                SurfaceHazards();
                NonSolidContacts();
            }
            Push_134810(seconds); // Amedo
            secondLink.Value210 = SwingLength;
            var behind = GameMath.Ps2Mul(facing, SwingLength);
            var anchor = GameMath.Ps2Sub(started, behind);
            var hit = Vector3.Zero;
            var slope = new Vector4(GameMath.Ps2Sub(anchor, hit), 1f);
            var target = slope;
            float drop = Collision.CastDown_287470(CastAbove, CastBelow, swing, ref hit, ref slope, out _, out object? under);
            var nextSwing = new Vector3(target.X, GameMath.Ps2Add(swing.Y, GameMath.Ps2Mul(swingVelocity.Y, seconds)), target.Z);
            var nextVelocity = swingVelocity;
            if (drop == CharacterCollision.Infinite) nextVelocity.Y = GameMath.Ps2Sub(nextVelocity.Y, GameMath.Ps2Mul(seconds, SwingGravity));
            else
            {
                nextSwing.Y = GameMath.Ps2Add(hit.Y, AboveGround);
                nextVelocity.Y = 0f;
                if (under is not null) nextVelocity.Y = (MotionVelocityOf?.Invoke(under) ?? Vector3.Zero).Y;
            }
            float lowest = GameMath.Ps2Sub(start.Y, Lowest);
            if (nextSwing.Y < lowest)
            {
                nextSwing.Y = lowest;
                nextVelocity.Y = swingVelocity.Y;
            }
            Override1A0 = new Vector3(GameMath.DefaultBoxMin_3234D0.X, GameMath.DefaultBoxMin_3234D0.Y, GameMath.DefaultBoxMin_3234D0.Z);
            float highest = GameMath.Ps2Add(start.Y, Highest);
            if (highest < nextSwing.Y)
            {
                if (0f < nextVelocity.Y) nextVelocity.Y = swingVelocity.Y;
                if (drop == CharacterCollision.Infinite) nextSwing.Y = highest;
                else
                {
                    var matrix = _getMatrix();
                    if (Velocity.Y < swingVelocity.Y) Velocity.Y = swingVelocity.Y;
                    var linked = new Vector3(slope.X, slope.Y, slope.Z);
                    if (linked.Y < Flat) linked.Y = GameMath.Ps2Sub(linked.Y, GameMath.Ps2Div(1f, linked.Y));
                    else linked = new Vector3(matrix.M31, matrix.M32, matrix.M33);
                    float pull = GameMath.Ps2Mul(seconds, Pull);
                    Override1A0 = GameMath.Ps2Mul(linked, pull);
                    nextSwing.Y = GameMath.Ps2Add(start.Y, Highest);
                }
            }
            if (onGround) stepMove.Y = 0f;
            CheckLinkedCrush_136678(GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(swingPush)), from);
            secondLink.Target1F0 = nextSwing;
            secondLink.Vec200 = nextVelocity;
        }
        MotionFlagsHigh &= ~(1u << 23);
        return turnOut;
    }

    private void FollowerPlace_1302F8(CharacterLink link, float dt)
    {
        var leader = link.Leader_15FE50();
        if (PlaceOf?.Invoke() is { } place && leader?.PlaceOf?.Invoke() is { } from) // Amedo 2026-12-14
        {
            place.SyncPosition(); // 2026-12-14
            var old = place.Position; // 2026-12-14
            place.Matrix = from.Matrix; // 2026-12-14
            place.Position = from.Position; // 2026-12-14
            place.Rotation = from.Rotation; // 2026-12-14
            place.Bits = from.Bits; // 2026-12-14
            place.SyncPosition(); // 2026-12-14
            if (place.MoveTo(new Vector4(link.Target1F0, 1f))) PlaceMoved?.Invoke(); // 2026-12-14
            var d = GameMath.Ps2Sub(link.Target1F0, new Vector3(old.X, old.Y, old.Z)); // 2026-12-14
            var speed = GameMath.Ps2Mul(d, GameMath.Ps2Div(1f, dt)); // 2026-12-14
            from.RotateAndTranslate_18AFA8(); // 2026-12-14
            FollowerAnim_14E138(link, speed, new Vector3(from.Matrix.M31, from.Matrix.M32, from.Matrix.M33)); // 2026-12-14
            return;
        }
        var pos = Position;
        var m = leader is not null ? leader._getMatrix() : _getMatrix();
        m.Translation = link.Target1F0;
        _setMatrix(m);
        var vel = (link.Target1F0 - pos) * (1f / dt);
        FollowerAnim_14E138(link, vel, leader is not null ? leader.ForwardAxis : ForwardAxis);
    }

    private void FollowerAnim_14E138(CharacterLink link, Vector3 vel, Vector3 forward)
    {
        float speed = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(vel.X, vel.X), GameMath.Ps2Mul(vel.Z, vel.Z))); // 2026-12-14
        var along = GameMath.Ps2Mul(vel, GameMath.InverseLength(vel)); // 2026-12-14
        var facing = GameMath.Ps2Mul(forward, GameMath.InverseLength(forward)); // 2026-12-14
        float dot = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(along.X, facing.X), GameMath.Ps2Mul(along.Y, facing.Y)), GameMath.Ps2Mul(along.Z, facing.Z)); // 2026-12-14
        void Set(int state) => link.Flags = (link.Flags & ~(0xFUL << 36)) | ((ulong)state << 36);
        switch ((int)((link.Flags >> 36) & 0xF))
        {
            case 0:
                _trigger(0xC);
                Set(1);
                return;
            case 1:
                if (2f < speed) { Set(2); _trigger(0xE); return; }
                if (dot < 0.6f && 0.2f < speed) { Set(4); _trigger(0xD); return; }
                _trigger(0xC);
                return;
            case 2:
                if (dot < 0.6f && 0.2f < speed) { Set(4); _trigger(0xD); return; }
                if (4f < speed) { Set(3); _trigger(0xF); return; }
                if (speed < 0.5f) { Set(1); _trigger(0xC); return; }
                _trigger(0xE);
                return;
            case 3:
                if (3f <= speed) { _trigger(0xF); return; }
                Set(2);
                _trigger(0xE);
                return;
            case 4:
                if (dot <= 0.8f && speed <= 2f)
                {
                    if (0.2f <= speed) { _trigger(0xD); return; }
                    Set(1);
                    _trigger(0xC);
                    return;
                }
                Set(2);
                _trigger(0xE);
                return;
        }
    }
}
