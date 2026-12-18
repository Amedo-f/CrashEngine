using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Character.Vehicles;

// Amedo
public interface ISkateSounds
{
    void Surface_1199D8(int index, CollisionWorld.Surface surface, Vector3 velocity);
    void Land_119C70(float impact);
    void Lean_122148(float lean);
}

// Amedo
public sealed class Humiliskate : Vehicle
{
    private const float Eps = 2.4999998e-09f;
    private const int NoEvent = 0x6F;
    private const float FlipTime = 0.51887906f, SpinTime = 0.36179939f; // 2026-12-14
    private const float Pi = 3.1415927f, TwoPi = 6.2831855f, InvPi = 0.31830987f, InvTwoPi = 0.15915494f; // 2026-12-14

    public float RadiusX_E0, RadiusY_E4, RadiusZ_E8; // 2026-12-14
    public float Reach_EC; // 2026-12-14
    public float Gravity_F0; // 2026-12-14
    public float Seat_F4; // 2026-12-14
    public Matrix4x4 Board_100 = Matrix4x4.Identity; // 2026-12-14
    public int Unused_140; // 2026-12-14
    public Vector4 Vel_150, PrevVel_160; // 2026-12-14
    public Vector4 NormalSum_170; // 2026-12-14
    public Vector4 TargetUp_180; // 2026-12-14
    public bool Grounded_190, WasGrounded_191; // 2026-12-14
    public int State_194; // 2026-12-14
    public float StateTimer_198; // 2026-12-14
    public bool Crouch_19C, LeanLeft_19D, LeanRight_19E, Fakie_19F; // 2026-12-14
    public float Squash_1A0, SquashVel_1A4; // 2026-12-14
    public CollisionWorld.Surface GroundSurface;
    public int GroundSurfaceIndex = -1;
    public float AirTime_204; // 2026-12-14
    public float Spin_208, Flip_20C, SpinTarget_210, FlipTarget_214; // 2026-12-14
    public bool Jumped_218; // 2026-12-14
    public int LastEvent_21C, LastPartnerEvent_220; // 2026-12-14
    public float Unused_224; // 2026-12-14
    public bool Grinding_228; // 2026-12-14
    public Vector4 RailStart_230, RailEnd_240; // 2026-12-14
    public int Unused_250, Unused_254; // 2026-12-14
    public float RailCooldown_258; // 2026-12-14
    public int Unused_25C; // 2026-12-14
    public bool Contact_260; // 2026-12-14
    public float CrouchSpeed_264, MaxSpeed_268; // 2026-12-14
    public float JumpCooldown_26C, JumpReleased_270; // 2026-12-14
    public bool JumpedFromRail_274; // 2026-12-14
    public uint Unused_640; // 2026-12-15

    private readonly TriangleCache _cache = new(0x10);
    private readonly List<Vector4> _railStarts = new(), _railEnds = new(); // 2026-12-14
    private readonly List<int> _candidates = new();
    private readonly List<MinMaxBox> _candidateBoxes = new(); // 2026-12-14
    private readonly HullBuilder _builder = new();
    private readonly ConvexHull _railHull = new();
    public readonly SkidMark Marks1 = new(), Marks2 = new();

    public Humiliskate(CharacterController owner, CharacterController? other) : base(owner, other, true)
    {
        Start_158C18();
        Owner.SkidMarks?.Invoke(Marks1.Ring, true); // Amedo
        Owner.SkidMarks?.Invoke(Marks2.Ring, true);
    }

    public override int Kind => Humiliskate;
    public override bool HasBody => false; // 2026-12-14
    public override Vector3? Velocity => new Vector3(Vel_150.X, Vel_150.Y, Vel_150.Z); // 2026-12-14
    public float Reach => Reach_EC; // 2026-12-14

    // 2026-12-14
    public override void SetVelocity(Vector3 velocity)
    {
        PrevVel_160 = new Vector4(velocity, 1f);
        Vel_150 = new Vector4(velocity, 1f);
    }

    private Vector3 Row0 => new(Board_100.M11, Board_100.M12, Board_100.M13);
    private Vector3 Row1 => new(Board_100.M21, Board_100.M22, Board_100.M23);
    private Vector3 Row2 => new(Board_100.M31, Board_100.M32, Board_100.M33);
    private Vector4 Row3 => new(Board_100.M41, Board_100.M42, Board_100.M43, Board_100.M44);

    private void SetRow3(in Vector4 v)
    {
        Board_100.M41 = v.X;
        Board_100.M42 = v.Y;
        Board_100.M43 = v.Z;
        Board_100.M44 = v.W;
    }

    // 2026-12-14
    private void Start_158C18()
    {
        RadiusX_E0 = 0.6f;
        Seat_F4 = 0.4f;
        RadiusY_E4 = 0.6f;
        RadiusZ_E8 = 0.8f;
        Reach_EC = 1f;
        Gravity_F0 = 35f;
        var place = Owner.GameMatrix;
        Board_100 = place;
        Unused_140 = 0;
        Board_100.M42 = Ps2Add(Board_100.M42, RadiusY_E4);
        var start = new Vector4(Ps2Mul(place.M31, 10f), Ps2Mul(place.M32, 10f), Ps2Mul(place.M33, 10f), 1f);
        PrevVel_160 = start;
        Vel_150 = start;
        TargetUp_180 = new Vector4(0f, 1f, 0f, 1f);
        Grounded_190 = true;
        WasGrounded_191 = false;
        State_194 = 0;
        StateTimer_198 = 0f;
        Squash_1A0 = 0f;
        SquashVel_1A4 = 0f;
        Crouch_19C = false;
        LeanLeft_19D = false;
        CrouchSpeed_264 = 35f;
        Unused_224 = 1f;
        JumpReleased_270 = 1f;
        LeanRight_19E = false;
        Fakie_19F = false;
        AirTime_204 = 0f;
        Spin_208 = 0f;
        Flip_20C = 0f;
        SpinTarget_210 = 0f;
        FlipTarget_214 = 0f;
        Jumped_218 = false;
        Unused_250 = 0;
        Unused_254 = 0;
        Grinding_228 = false;
        RailCooldown_258 = 0f;
        Unused_25C = 0;
        Contact_260 = false;
        JumpCooldown_26C = 0f;
        JumpedFromRail_274 = false;
        LastPartnerEvent_220 = NoEvent;
        MaxSpeed_268 = 25f;
        LastEvent_21C = NoEvent;
        Marks1.Clear_161C68(); // Amedo
        Marks2.Clear_161C68();
        RailStart_230 = new Vector4(0f, 0f, 0f, 1f);
        RailEnd_240 = new Vector4(0f, 0f, 0f, 1f);
        GroundSurfaceIndex = -1;
        Unused_640 = (uint)Owner.Ticks; // 2026-12-15
        Start_14EF90();
    }

    public override bool UpdateFrames() => Place_159AB8();

    public override void Step(float dt) => Frame_1597C0(dt);

    // 2026-12-14
    private void Frame_1597C0(float seconds)
    {
        if (!Suspended)
        {
            float step = Ps2Mul(seconds, 0.25f);
            for (int i = 3; 0 <= i; i--)
            {
                Steer_155690(step);
                Contact_260 = false;
                Grounded_190 = false;
                Collide_155A08(step);
                CollideInstances_157FC0(step);
                if (!Contact_260)
                {
                    TargetUp_180.Y = Ps2Add(TargetUp_180.Y, Ps2Mul(step, 2.5f));
                    float k = InvLength_11C030(Eps, TargetUp_180);
                    TargetUp_180 = new Vector4(Ps2Mul(TargetUp_180.X, k), Ps2Mul(TargetUp_180.Y, k), Ps2Mul(TargetUp_180.Z, k), TargetUp_180.W);
                }
                if (Grounded_190)
                {
                    if (!WasGrounded_191) Jumped_218 = false;
                    if (Grounded_190 && !WasGrounded_191)
                    {
                        Flip_20C = FlipTarget_214;
                        Spin_208 = SpinTarget_210;
                    }
                }
                LimitSpeed_157068(step);
                AlignUp_156DB0(TargetUp_180);
                Suspension_158E48(step);
                if (!Grinding_228)
                {
                    Board_100.M41 = Ps2Add(Board_100.M41, Ps2Mul(Vel_150.X, step));
                    Board_100.M42 = Ps2Add(Board_100.M42, Ps2Mul(Vel_150.Y, step));
                    Board_100.M43 = Ps2Add(Board_100.M43, Ps2Mul(Vel_150.Z, step));
                    Vel_150.Y = Ps2Add(Vel_150.Y, Ps2Mul(-Gravity_F0, step));
                }
                WasGrounded_191 = Grounded_190;
                PrevVel_160 = Vel_150;
                if (!Grounded_190) AirTime_204 = Ps2Add(AirTime_204, step);
                else AirTime_204 = 0f;
                Tricks_159450(step);
                Jump_155520(step);
            }
            SendEvents_158F88(seconds);
            Owner.TrailLevel?.Invoke(Grounded_190 ? 1f : 0f);
            LaySkidMarks_158850();
        }
        PlaceRiders(); // 2026-12-14
    }

    private ISkateSounds? PartnerSounds() => Other?.SkateSounds?.Invoke();

    // 2026-12-14
    private void Steer_155690(float seconds)
    {
        var sounds = PartnerSounds();
        float lean = Ps2Add(Ps2Mul(Owner.MoveX, Board_100.M11), Ps2Mul(Owner.MoveZ, Board_100.M13));
        float sign = 0f < lean ? 1f : -1f;
        float turn = Ps2Mul(sign, Ps2Mul(Ps2Sqrt(MathF.Abs(lean)), 1.2f));
        if (turn < -1f) turn = -1f;
        else if (1f < turn) turn = 1f;
        float rate;
        if (Grounded_190)
        {
            float wobble = Owner.Rng.GetRandFloat__18C130(1.4f); // Amedo
            var v = Xyz(Vel_150);
            turn = Ps2Add(turn, Ps2Mul(Ps2Mul(wobble, Ps2Sqrt(Ps2Dot(v, v))), 0.03125f));
            rate = Ps2Mul(turn, Crouch_19C ? 1.3f : 4f);
        }
        else rate = Ps2Mul(turn, 2f);
        var spin = RotY_18BBC0(FromValue_11BFA0(Ps2Mul(rate, seconds), 0));
        var kept = Row3;
        Board_100 = Mul_18E5A0(spin, Board_100);
        SetRow3(kept);
        Crouch_19C = Owner.Circle != 0f;
        if (LeanLeft_19D)
        {
            if (!(lean < -0.3f)) LeanLeft_19D = false;
        }
        else if (lean < -0.6f)
        {
            if (sounds is not null && Grounded_190) sounds.Lean_122148(lean);
            LeanRight_19E = false;
            LeanLeft_19D = true;
        }
        if (LeanRight_19E)
        {
            if (!(0.3f < lean)) LeanRight_19E = false;
        }
        else if (0.6f < lean)
        {
            if (sounds is not null && Grounded_190) sounds.Lean_122148(lean);
            LeanLeft_19D = false;
            LeanRight_19E = true;
        }
    }

    // 2026-12-14
    private void Jump_155520(float seconds)
    {
        float cross = Owner.Cross;
        if (cross != 0f && (Grounded_190 || Grinding_228) && JumpCooldown_26C == 0f && JumpReleased_270 != 0f)
        {
            bool rail = Grinding_228;
            Vel_150.Y = Ps2Add(Vel_150.Y, Ps2Mul(Board_100.M22, 13f));
            Grounded_190 = false;
            State_194 = 0;
            Grinding_228 = false;
            Jumped_218 = true;
            JumpedFromRail_274 = rail;
            JumpCooldown_26C = 0.1f;
            JumpReleased_270 = 0f;
            RailCooldown_258 = 0.2f;
            if (JumpTells_161598())
            {
                Owner.TriggerSelf(0x6D); // 2026-12-04
                Other?.TriggerBy(0x6D, Owner); // 2026-12-04
            }
        }
        else if (cross == 0f) JumpReleased_270 = 1f;
        JumpCooldown_26C = Ps2Sub(JumpCooldown_26C, seconds);
        if (JumpCooldown_26C < 0f) JumpCooldown_26C = 0f;
    }

    // 2026-12-14
    private static bool JumpTells_161598() => true;

    // 2026-12-14
    private void TurnBoard(in Vector3 axis, int angle)
    {
        var turn = AxisAngle_18CEA8(axis, angle, true);
        var kept = Row3;
        Board_100 = Mul_18E5A0(Board_100, turn);
        float k0 = InvLength_11C030(Eps, Board_100.M11, Board_100.M12, Board_100.M13);
        Board_100.M11 = Ps2Mul(Board_100.M11, k0);
        Board_100.M12 = Ps2Mul(Board_100.M12, k0);
        Board_100.M13 = Ps2Mul(Board_100.M13, k0);
        float k1 = InvLength_11C030(Eps, Board_100.M21, Board_100.M22, Board_100.M23);
        Board_100.M21 = Ps2Mul(Board_100.M21, k1);
        Board_100.M22 = Ps2Mul(Board_100.M22, k1);
        Board_100.M23 = Ps2Mul(Board_100.M23, k1);
        float k2 = InvLength_11C030(Eps, Board_100.M31, Board_100.M32, Board_100.M33);
        Board_100.M31 = Ps2Mul(Board_100.M31, k2);
        Board_100.M32 = Ps2Mul(Board_100.M32, k2);
        Board_100.M33 = Ps2Mul(Board_100.M33, k2);
        SetRow3(kept);
    }

    // 2026-12-14
    private void Collide_155A08(float seconds)
    {
        var world = Owner.CollisionWorld;
        var start = Row3;
        Vector3 min = Xyz(start), max = min;
        CollisionWorld.GrowBox_1FF8F8(Ps2Add(Reach_EC, 0.2f), ref min, ref max);
        _cache.Refresh(world, min, max);
        var tris = _cache.Triangles;
        Span<byte> used = stackalloc byte[0x100]; // 2026-12-15
        int rails = FindRails_1581F0(tris, used); // 2026-12-15
        bool ended = false;
        if (Grinding_228)
        {
            var d = Ps2Sub(Xyz(RailEnd_240), Xyz(RailStart_230));
            d = Ps2Mul(d, InvLength_11C030(Eps, d.X, d.Y, d.Z));
            float t = Ps2Sub(Ps2Dot(d, Xyz(Row3)), Ps2Dot(d, Xyz(RailStart_230)));
            var onRail = Ps2Add(Xyz(RailStart_230), Ps2Mul(d, t));
            float most = Ps2Mul(seconds, 5f);
            var pull = new Vector3(Ps2Sub(onRail.X, Board_100.M41), Ps2Sub(Ps2Add(onRail.Y, 0.4f), Board_100.M42), Ps2Sub(onRail.Z, Board_100.M43));
            if (most < Ps2Sqrt(Ps2Dot(pull, pull)))
                pull = Ps2Mul(Ps2Mul(pull, InvLength_11C030(Eps, pull.X, pull.Y, pull.Z)), most);
            Board_100.M41 = Ps2Add(Board_100.M41, pull.X);
            Board_100.M42 = Ps2Add(Board_100.M42, pull.Y);
            Board_100.M43 = Ps2Add(Board_100.M43, pull.Z);
            float along = Ps2Dot(d, Xyz(Vel_150));
            var slide = Ps2Mul(Ps2Mul(d, along), seconds);
            Board_100.M41 = Ps2Add(Board_100.M41, slide.X);
            Board_100.M42 = Ps2Add(Board_100.M42, slide.Y);
            Board_100.M43 = Ps2Add(Board_100.M43, slide.Z);
            var e = Ps2Sub(Xyz(RailEnd_240), Xyz(RailStart_230));
            float slope = Ps2Mul(Ps2Mul(e.Y, InvLength_11C030(Eps, e.X, e.Y, e.Z)), 3.5f);
            if (1f < slope) slope = 1f;
            else if (slope < -1f) slope = -1f;
            var v = Xyz(Vel_150);
            float speed = Ps2Sqrt(Ps2Dot(v, v));
            float most2 = Ps2Mul(seconds, 12f);
            float change = Ps2Sub(Ps2Sub(25f, Ps2Mul(slope, 11f)), speed);
            if (most2 < change) change = most2;
            else if (change < -most2) change = -most2;
            float s = Ps2Add(speed, change);
            Vel_150 = new Vector4(Ps2Mul(d.X, s), Ps2Mul(d.Y, s), Ps2Mul(d.Z, s), 1f);
            if (Ps2Dot(d, Xyz(RailEnd_240)) < Ps2Dot(d, Xyz(Row3)))
            {
                State_194 = 6;
                ended = true;
                Grinding_228 = false;
                StateTimer_198 = 0f;
            }
            var right = Ps2Cross(d, new Vector3(0f, 1f, 0f));
            right = Ps2Mul(right, InvLength_11C030(Eps, right.X, right.Y, right.Z));
            var n = Ps2Cross(right, d);
            n = Ps2Mul(n, InvLength_11C030(Eps, n.X, n.Y, n.Z));
            NormalSum_170 = new Vector4(n, 1f);
            TargetUp_180 = new Vector4(n, 1f);
            var e2 = Ps2Sub(Xyz(RailEnd_240), Xyz(RailStart_230));
            e2 = Ps2Mul(e2, InvLength_11C030(Eps, e2.X, e2.Y, e2.Z));
            var c = Ps2Cross(Row2, e2);
            float most3 = Ps2Mul(seconds, 150f);
            float yaw = Ps2Sqrt(Ps2Dot(c, c));
            if (most3 < yaw) yaw = most3;
            else if (yaw < -most3) yaw = -most3;
            float side = 0f <= Ps2Dot(c, Row1) ? 12f : -12f;
            TurnBoard(Row1, FromValue_11BFA0(Ps2Mul(Ps2Mul(yaw, seconds), side), 0));
            if (Grinding_228)
            {
                Ground(seconds, tris, start);
                return;
            }
        }
        if (0f < RailCooldown_258)
        {
            RailCooldown_258 = Ps2Sub(RailCooldown_258, seconds);
            if (RailCooldown_258 < 0f) RailCooldown_258 = 0f;
        }
        else if (!(Ps2Dot(Xyz(Vel_150), Row2) < 0f))
        {
            bool caught = false;
            if (ended)
            {
                for (int i = 0; i < rails; i++)
                {
                    var a = _railStarts[i];
                    var b = _railEnds[i];
                    bool ahead = Ps2Dot(Xyz(a), Row2) < Ps2Dot(Xyz(b), Row2);
                    var first = ahead ? a : b;
                    var second = ahead ? b : a;
                    if (!Near(first, RailEnd_240)) continue;
                    CatchRail(first, second);
                    caught = true;
                    break;
                }
            }
            if (!caught && !Grinding_228) CatchNewRail(rails);
        }
        Ground(seconds, tris, start);
    }

    // 2026-12-14
    private void CatchRail(in Vector4 start, in Vector4 end)
    {
        RailStart_230 = start;
        RailEnd_240 = end;
        Grinding_228 = true;
        State_194 = 5;
        Flip_20C = FlipTarget_214;
        Spin_208 = SpinTarget_210;
    }

    // 2026-12-14
    private void CatchNewRail(int rails)
    {
        int best = -1;
        float bestReach = -1e10f;
        Vector4 first = default, second = default;
        var radii = new Vector4(Ps2Mul(RadiusX_E0, 1.2f), Ps2Mul(RadiusY_E4, 1.2f), Ps2Mul(RadiusZ_E8, 1.2f), 1f);
        for (int i = 0; i < rails; i++)
        {
            var a = _railStarts[i];
            var b = _railEnds[i];
            if (Near(a, RailStart_230) && Near(b, RailEnd_240)) continue;
            if (Near(a, RailEnd_240) && Near(b, RailStart_230)) continue;
            var low = new Vector4(Ps2Sub(b.X, 0f), Ps2Sub(b.Y, 0.1f), Ps2Sub(b.Z, 0f), 1f);
            if (!_builder.BuildTriangle_1FBB20(a, b, low, _railHull)) continue;
            if (!HullQueries.EllipsoidTouchesHull_1FD178(_railHull, Board_100, radii, Matrix4x4.Identity, out _, out _)) continue; // 2026-12-07
            float da = Ps2Dot(Xyz(a), Row2), db = Ps2Dot(Xyz(b), Row2);
            float reach = da < db ? db : da;
            if (!(bestReach < reach)) continue;
            bestReach = reach;
            best = i;
            if (da < db)
            {
                first = a;
                second = b;
            }
            else
            {
                first = b;
                second = a;
            }
        }
        if (best == -1) return;
        CatchRail(first, second);
    }

    private static bool Near(in Vector4 a, in Vector4 b) => Ps2DistanceSq(Xyz(a), Xyz(b)) < 0.01f; // 2026-12-14

    // 2026-12-14
    private void Ground(float seconds, List<CollisionWorld.Triangle> tris, Vector4 at)
    {
        var world = Owner.CollisionWorld;
        NormalSum_170 = new Vector4(0f, 0f, 0f, 1f);
        float grip = 0f, highest = -1f;
        int contacts = 0;
        float rx = RadiusX_E0, ry = RadiusY_E4, rz = RadiusZ_E8;
        var toUnit = Matrix4x4.Identity;
        toUnit.M11 = Ps2Div(1f, rx);
        toUnit.M22 = Ps2Div(1f, ry);
        toUnit.M33 = Ps2Div(1f, rz);
        GroundSurfaceIndex = -1;
        foreach (var tri in tris)
        {
            var surface = world.SurfaceAt(tri.Surface);
            bool solid = ((surface.Mask >> 20) & 1) != 0;
            var n = CollisionWorld.TriangleNormal_13E588(tri);
            var down = new Vector3(-n.X, -n.Y, -n.Z);
            var frame = Board_100;
            frame.M41 = at.X;
            frame.M42 = at.Y;
            frame.M43 = at.Z;
            frame.M44 = at.W;
            var local = CollisionWorld.TransformCollisionHit_281E50(CollisionWorld.TransformCollisionHit_281E50(tri, RigidInverse_18E808(frame)), toUnit); // 2026-12-08
            if (!CollisionWorld.SphereTouchesTriangle_27F980(1f, local, Vector3.Zero, out var pushed)) continue; // 2026-12-07
            if (solid)
            {
                var push = new Vector4(Ps2Mul(pushed.X, rx), Ps2Mul(pushed.Y, ry), Ps2Mul(pushed.Z, rz), 1f);
                contacts++;
                var moved = Rotate3_18E4B8(Board_100, push);
                at.X = Ps2Add(at.X, Ps2Mul(moved.X, 0.25f));
                at.Y = Ps2Add(at.Y, Ps2Mul(moved.Y, 0.25f));
                at.Z = Ps2Add(at.Z, Ps2Mul(moved.Z, 0.25f));
                NormalSum_170.X = Ps2Add(NormalSum_170.X, down.X);
                NormalSum_170.Y = Ps2Add(NormalSum_170.Y, down.Y);
                NormalSum_170.Z = Ps2Add(NormalSum_170.Z, down.Z);
                grip = Ps2Add(grip, surface.Grip);
                if (highest < down.Y)
                {
                    highest = down.Y;
                    GroundSurfaceIndex = tri.Surface;
                    GroundSurface = surface;
                }
            }
            Owner.SurfaceMessage_140958(surface);
        }
        if (!Grinding_228)
        {
            SetRow3(at);
            if (contacts != 0) GroundResponse_1572A0(Ps2Div(grip, CvtSW(contacts)), seconds, NormalSum_170);
        }
        PartnerSounds()?.Surface_1199D8(GroundSurfaceIndex, GroundSurface, Xyz(Vel_150));
    }

    // 2026-12-14
    private int FindRails_1581F0(List<CollisionWorld.Triangle> tris, Span<byte> used) // 2026-12-15
    {
        _railStarts.Clear();
        _railEnds.Clear();
        _candidates.Clear();
        _candidateBoxes.Clear();
        var world = Owner.CollisionWorld;
        var toBoard = RigidInverse_18E808(Board_100);
        var toUnit = Matrix4x4.Identity;
        toUnit.M11 = Ps2Div(1f, RadiusX_E0);
        toUnit.M22 = Ps2Div(1f, RadiusY_E4);
        toUnit.M33 = Ps2Div(1f, RadiusZ_E8);
        for (int i = 0; i < tris.Count; i++)
        {
            var tri = tris[i];
            bool solid = ((world.SurfaceAt(tri.Surface).Mask >> 20) & 1) != 0;
            var n = CollisionWorld.TriangleNormal_13E588(tri);
            var outward = new Vector3(-n.X, -n.Y, -n.Z);
            if (!solid || 0.5f < outward.Y || outward.Y < -0.5f) continue;
            float facing = MathF.Abs(Ps2Dot(Row2, outward));
            if (0.707f < facing || facing < -0.707f) continue;
            var local = CollisionWorld.TransformCollisionHit_281E50(CollisionWorld.TransformCollisionHit_281E50(tri, toBoard), toUnit); // 2026-12-08
            if (!CollisionWorld.SphereTouchesTriangle_27F980(1f, local, Vector3.Zero, out _)) continue; // 2026-12-07
            CollisionWorld.TriangleBounds_201400(out var min, out var max, tri.A, tri.B, tri.C);
            CollisionWorld.GrowBox_1FF8F8(0.01f, ref min, ref max);
            _candidateBoxes.Add(new MinMaxBox { Min = new Vector4(min, 1f), Max = new Vector4(max, 1f) });
            _candidates.Add(i);
        }
        Span<int> shared = stackalloc int[9];
        for (int a = 0; a < _candidates.Count; a++)
        {
            var ta = tris[_candidates[a]];
            var na = CollisionWorld.TriangleNormal_13E588(ta);
            for (int b = a + 1; b < _candidates.Count; b++)
            {
                if (!CollisionWorld.BoxesOverlap_1F8620(_candidateBoxes[a], _candidateBoxes[b])) continue;
                var tb = tris[_candidates[b]];
                var nb = CollisionWorld.TriangleNormal_13E588(tb);
                float facing = Ps2Dot(Xyz(na), Xyz(nb));
                if (!(-0.99f < facing) || !(facing < -0.5f)) continue;
                int count = 0;
                for (int j = 0; j < 9; j++)
                    if (Ps2DistanceSq(ta.Vertex(j % 3), tb.Vertex(j / 3)) < 0.01f) shared[count++] = j; // 2026-12-15
                if (count != 2) continue;
                _railStarts.Add(ta.Corner(shared[0] % 3)); // 2026-12-15
                _railEnds.Add(ta.Corner(shared[1] % 3)); // 2026-12-15
                if ((uint)_candidates[a] < (uint)used.Length) used[_candidates[a]] = 1; // 2026-12-15
                if ((uint)_candidates[b] < (uint)used.Length) used[_candidates[b]] = 1; // 2026-12-15
            }
        }
        return _railStarts.Count;
    }

    private void CollideInstances_157FC0(float seconds)
    {
        if (Owner.SkateBodies_157FC0 is not { } query) return;
        Vector3 min = new(Board_100.M41, Board_100.M42, Board_100.M43), max = min; // 2026-12-14
        CollisionWorld.GrowBox_1FF8F8(Ps2Add(Reach_EC, 0.1f), ref min, ref max); // 2026-12-08
        var bodies = query(min, max, Other?.Self); // 2026-12-08
        for (int i = 0; i < bodies.Count; i++) CollideHulls_157D28(bodies[i], seconds);
    }

    // 2026-12-14
    private void CollideHulls_157D28(CharacterBody target, float seconds)
    {
        var radii = new Vector4(RadiusX_E0, RadiusY_E4, RadiusZ_E8, 1f);
        var riderRadii = new Vector4(0.45f, 0.6f, 0.45f, 1f);
        Vector4 push = default, point = default, normal = default;
        for (int i = 0; i < target.Parts.Count; i++)
        {
            var (hull, m) = target.Parts[i];
            if (TouchesHull_157950(Board_100, radii, m, hull, ref push, ref point, ref normal))
            {
                var surface = Owner.CollisionWorld.SurfaceAt(Owner.HullSurfaceOf?.Invoke(target.Owner, i) ?? 0);
                if (((surface.Mask >> 20) & 1) != 0) TouchedHull_157B18(seconds, point, push, normal, target.Owner, true);
                Owner.SurfaceMessage_140958(surface);
            }
            if (Crouch_19C) continue;
            var rider = Board_100;
            rider.M41 = Ps2Add(rider.M41, Ps2Mul(Board_100.M21, 0.8f));
            rider.M42 = Ps2Add(rider.M42, Ps2Mul(Board_100.M22, 0.8f));
            rider.M43 = Ps2Add(rider.M43, Ps2Mul(Board_100.M23, 0.8f));
            if (TouchesHull_157950(rider, riderRadii, m, hull, ref push, ref point, ref normal))
                TouchedHull_157B18(seconds, point, push, normal, target.Owner, false);
        }
    }

    // 2026-12-14
    private bool TouchesHull_157950(in Matrix4x4 place, in Vector4 radii, in Matrix4x4 hullMatrix, ConvexHull hull, ref Vector4 push, ref Vector4 point, ref Vector4 normal)
    {
        Vector3 min = new(place.M41, place.M42, place.M43), max = min;
        CollisionWorld.GrowBox_1FF8F8(Ps2Add(Reach_EC, 0.1f), ref min, ref max);
        hull.GetHullBoundingBox_2001C0(hullMatrix, out var hullMin, out var hullMax);
        var box = new MinMaxBox { Min = new Vector4(min, place.M44), Max = new Vector4(max, place.M44) };
        if (!CollisionWorld.BoxesOverlap_1F8620(box, new MinMaxBox { Min = hullMin, Max = hullMax })) return false;
        if (!HullQueries.EllipsoidTouchesHull_1FD178(hull, place, radii, hullMatrix, out var moved, out var facing)) return false; // 2026-12-07
        push = moved;
        normal = facing;
        var local = Rotate3_18E4B8(RigidInverse_18E808(place), push);
        float k = InvLength_11C030(Eps, local);
        float x = Ps2Mul(local.X, k), y = Ps2Mul(local.Y, k), z = Ps2Mul(local.Z, k);
        float r = -radii.X;
        x = Ps2Mul(x, r);
        y = Ps2Mul(y, r);
        z = Ps2Mul(z, r);
        r = -radii.Y;
        x = Ps2Mul(x, r);
        y = Ps2Mul(y, r);
        z = Ps2Mul(z, r);
        r = -radii.Z;
        x = Ps2Mul(x, r);
        y = Ps2Mul(y, r);
        z = Ps2Mul(z, r);
        point = new Vector4(x, y, z, local.W);
        return true;
    }

    // 2026-12-14
    private void TouchedHull_157B18(float seconds, in Vector4 point, in Vector4 push, in Vector4 normal, object target, bool solid)
    {
        var at = Xyz(Transform_18E4F0(Board_100, point));
        var velocity = Xyz(Vel_150);
        bool responds = Owner.BodyHit_23D1E0?.Invoke(target, Owner.Self, at, velocity) ?? true;
        if (Owner.Self is { } self)
        {
            Owner.TouchFrom_137858(target, velocity, -velocity);
            if (((Owner.InstanceFlagsOf?.Invoke(self) ?? 0u) & 0x8000) != 0) Owner.BodyHit_23D1E0?.Invoke(self, target, at, -velocity);
        }
        if (((Owner.InstanceFlagsOf?.Invoke(target) ?? 0u) & 0x10) == 0) responds = false;
        if (!solid || !responds) return;
        Board_100.M41 = Ps2Add(Board_100.M41, push.X);
        Board_100.M42 = Ps2Add(Board_100.M42, push.Y);
        Board_100.M43 = Ps2Add(Board_100.M43, push.Z);
        GroundResponse_1572A0(1f, seconds, normal);
    }

    // 2026-12-14
    private void GroundResponse_1572A0(float friction, float seconds, in Vector4 normal)
    {
        var unit = Xyz(normal);
        unit = Ps2Mul(unit, InvLength_11C030(Eps, unit.X, unit.Y, unit.Z));
        TargetUp_180.X = Ps2Add(TargetUp_180.X, Ps2Mul(unit.X, 0.04f));
        TargetUp_180.Y = Ps2Add(TargetUp_180.Y, Ps2Mul(unit.Y, 0.04f));
        TargetUp_180.Z = Ps2Add(TargetUp_180.Z, Ps2Mul(unit.Z, 0.04f));
        float ku = InvLength_11C030(Eps, TargetUp_180);
        TargetUp_180 = new Vector4(Ps2Mul(TargetUp_180.X, ku), Ps2Mul(TargetUp_180.Y, ku), Ps2Mul(TargetUp_180.Z, ku), TargetUp_180.W);
        Contact_260 = true;
        float into = Ps2Dot(unit, Xyz(Vel_150));
        if (into < -2f)
        {
            var taken = Ps2Mul(Ps2Mul(unit, into), 0.5f);
            float impact = Ps2Sqrt(Ps2Dot(taken, taken));
            var flat = new Vector3(Vel_150.X, 0f, Vel_150.Z);
            flat = Ps2Mul(flat, InvLength_11C030(Eps, flat.X, flat.Y, flat.Z));
            float facing = Ps2Dot(unit, flat);
            if (3f < impact && facing < -0.5f)
            {
                Owner.TriggerSelf(0x6E); // 2026-12-04
                Other?.TriggerBy(0x6E, Owner); // 2026-12-04
                taken = Ps2Mul(Ps2Mul(unit, into), 1.3f);
            }
            Vel_150 = new Vector4(Ps2Sub(Xyz(Vel_150), taken), Vel_150.W);
        }
        float slide = Ps2Dot(Row0, Xyz(Vel_150));
        var dir = Xyz(Vel_150);
        dir = Ps2Mul(dir, InvLength_11C030(Eps, dir.X, dir.Y, dir.Z));
        float grip = Ps2Sub(4f, Ps2Mul(Ps2Dot(Row2, dir), 3.2f));
        if (grip < 1f) grip = 1f;
        else if (4f < grip) grip = 4f;
        float most = Ps2Mul(Ps2Mul(Ps2Div(Ps2Mul(seconds, Ps2Mul(friction, 45f)), grip), 1.414f), TargetUp_180.Y);
        if (most < slide) slide = most;
        else if (slide < -most) slide = -most;
        var rub = Ps2Mul(Row0, slide);
        float turn = Ps2Mul(slide, 0.1f);
        Vel_150 = new Vector4(Ps2Sub(Xyz(Vel_150), rub), Vel_150.W);
        float mostTurn = Ps2Mul(seconds, 10f);
        if (mostTurn < turn) turn = mostTurn;
        else if (turn < -mostTurn) turn = -mostTurn;
        TurnBoard(Row1, FromValue_11BFA0(turn, 0));
        if (0.2f < normal.Y) Grounded_190 = true;
    }

    // 2026-12-14
    private void LimitSpeed_157068(float seconds)
    {
        var v = Xyz(Vel_150);
        float speed = Ps2Sqrt(Ps2Dot(v, v));
        if (Crouch_19C)
        {
            if (CrouchSpeed_264 < speed) SetSpeed(CrouchSpeed_264);
        }
        else if (MaxSpeed_268 < speed) SetSpeed(MaxSpeed_268);
        if (!(speed < 5f)) return;
        if (!(0f < Ps2Dot(Xyz(Vel_150), Row2))) return;
        if (!(0.866f < TargetUp_180.Y)) return;
        SetSpeed(Ps2Add(speed, Ps2Mul(seconds, 10f)));
    }

    // 2026-12-14
    private void SetSpeed(float speed)
    {
        float k = InvLength_11C030(Eps, Vel_150);
        Vel_150 = new Vector4(Ps2Mul(Vel_150.X, k), Ps2Mul(Vel_150.Y, k), Ps2Mul(Vel_150.Z, k), Vel_150.W);
        Vel_150 = new Vector4(Ps2Mul(Vel_150.X, speed), Ps2Mul(Vel_150.Y, speed), Ps2Mul(Vel_150.Z, speed), Vel_150.W);
    }

    // 2026-12-14
    private void AlignUp_156DB0(in Vector4 target)
    {
        var from = Row1;
        from = Ps2Mul(from, InvLength_11C030(Eps, from.X, from.Y, from.Z));
        var to = Xyz(target);
        to = Ps2Mul(to, InvLength_11C030(Eps, to.X, to.Y, to.Z));
        var axis = Ps2Cross(from, to);
        if (!(1e-4f < Ps2Sqrt(Ps2Dot(axis, axis)))) return;
        float k = InvLength_11C030(Eps, axis.X, axis.Y, axis.Z);
        float cosine = Ps2Dot(from, to);
        axis = Ps2Mul(axis, k);
        TurnBoard(axis, Acos_18B738(cosine));
    }

    // 2026-12-14
    private void Suspension_158E48(float seconds)
    {
        if (Grounded_190 && !WasGrounded_191)
        {
            float fall = Ps2Sub(Vel_150.Y, PrevVel_160.Y);
            float kick = Ps2Mul(fall, -1.6f);
            if (kick < SquashVel_1A4) SquashVel_1A4 = kick;
            PartnerSounds()?.Land_119C70(fall);
        }
        float v = SquashVel_1A4;
        float x = Ps2Add(Squash_1A0, Ps2Mul(v, seconds));
        Squash_1A0 = x;
        SquashVel_1A4 = Ps2Add(v, Ps2Sub(Ps2Mul(x, -1.5f), Ps2Mul(v, 0.015f)));
        if (0.5f < x)
        {
            Squash_1A0 = 0.5f;
            SquashVel_1A4 = 0f;
        }
        else if (x < -0.5f)
        {
            Squash_1A0 = -0.5f;
            SquashVel_1A4 = 0f;
        }
    }

    // 2026-12-14
    private void FallTime_159278(out float time, out float below)
    {
        if (Grounded_190)
        {
            time = 0f;
            below = 0f;
            return;
        }
        var start = Row3;
        var end = new Vector4(Ps2Add(start.X, 0f), Ps2Add(start.Y, -10f), Ps2Add(start.Z, 0f), start.W);
        end = new Vector4(Ps2Add(end.X, Ps2Mul(Board_100.M31, 4f)), Ps2Add(end.Y, Ps2Mul(Board_100.M32, 4f)), Ps2Add(end.Z, Ps2Mul(Board_100.M33, 4f)), end.W);
        var ground = new CollisionWorld.CastOut { WantPoint = true };
        if (CollisionWorld.GetCollisionCheck_281ED8(Owner.CollisionWorld, start, end, 0x10, ref ground))
            below = Ps2Sqrt(Ps2DistanceSq(Xyz(start), Xyz(ground.Point)));
        else below = 10f;
        float g = Gravity_F0, vy = Vel_150.Y;
        time = Ps2Div(Ps2Sub(-vy, Ps2Sqrt(Ps2Add(Ps2Mul(vy, vy), Ps2Mul(Ps2Add(g, g), below)))), -g);
    }

    // 2026-12-14
    private void Tricks_159450(float seconds)
    {
        FallTime_159278(out float time, out float below);
        Height_D0 = below;
        if (State_194 == 0)
        {
            if (0.03f < AirTime_204 && 3f < below && !JumpedFromRail_274 && !Jumped_218)
            {
                if (FlipTime < time)
                {
                    State_194 = 2;
                    FlipTarget_214 = Ps2Add(Flip_20C, TwoPi);
                }
                else if (SpinTime < time)
                {
                    State_194 = 1;
                    SpinTarget_210 = Ps2Add(Spin_208, Pi);
                }
            }
            if (State_194 == 2)
            {
                Owner.TriggerSelf(0x61); // 2026-12-04
                Other?.TriggerSelf(0x61); // 2026-12-04
                LastPartnerEvent_220 = NoEvent;
                LastEvent_21C = NoEvent;
            }
            else if (State_194 == 1)
            {
                Owner.TriggerSelf(0x60); // 2026-12-04
                Other?.TriggerSelf(0x60); // 2026-12-04
                LastPartnerEvent_220 = NoEvent;
                LastEvent_21C = NoEvent;
            }
        }
        if (State_194 == 2)
        {
            float next = Ps2Add(Flip_20C, Ps2Mul(seconds, Ps2Add(Ps2Mul(Ps2Sub(FlipTarget_214, Flip_20C), 5.1f), 1.4f)));
            if (!(FlipTarget_214 < next)) Flip_20C = next;
            else if (time < FlipTime) State_194 = 3;
            else FlipTarget_214 = Ps2Add(FlipTarget_214, TwoPi);
        }
        else if (State_194 == 1)
        {
            float next = Ps2Add(Spin_208, Ps2Add(Ps2Mul(Ps2Mul(Ps2Sub(SpinTarget_210, Spin_208), 7.5f), seconds), seconds));
            if (!(SpinTarget_210 < next)) Spin_208 = next;
            else
            {
                Fakie_19F = !Fakie_19F;
                if (time < SpinTime) State_194 = 3;
                else SpinTarget_210 = Ps2Add(SpinTarget_210, Pi);
            }
        }
        SpinTarget_210 = Ps2Mul(CvtSW(Trunc(Ps2Add(Ps2Mul(SpinTarget_210, InvPi), 0.5f))), Pi);
        FlipTarget_214 = Ps2Mul(CvtSW(Trunc(Ps2Add(Ps2Mul(FlipTarget_214, InvTwoPi), 0.5f))), TwoPi);
    }

    // 2026-12-14
    private void SendEvents_158F88(float seconds)
    {
        int crash = NoEvent, cortex = NoEvent;
        switch (State_194)
        {
            case 0:
                crash = Crouch_19C ? LeanLeft_19D ? 0x5E : LeanRight_19E ? 0x5D : 0x5C : Pose();
                cortex = Pose();
                break;
            case 1:
            case 2:
                break;
            case 3:
                State_194 = 4;
                StateTimer_198 = 0f;
                Owner.TriggerSelf(0x5F); // 2026-12-04
                Other?.TriggerSelf(Pose()); // 2026-12-04
                LastPartnerEvent_220 = NoEvent;
                LastEvent_21C = NoEvent;
                break;
            case 4:
                StateTimer_198 = Ps2Add(StateTimer_198, seconds);
                if (0.5f < StateTimer_198) State_194 = 0;
                break;
            case 5:
                crash = cortex = Fakie_19F ? 0x63 : 0x62;
                break;
            case 6:
                StateTimer_198 = Ps2Add(StateTimer_198, seconds);
                if (0.2f < StateTimer_198) State_194 = 0;
                break;
        }
        LastEvent_21C = crash;
        Owner.TriggerSelf(crash); // 2026-12-04
        LastPartnerEvent_220 = cortex;
        Other?.TriggerSelf(cortex); // 2026-12-04
    }

    private int Pose() => LeanLeft_19D ? Fakie_19F ? 0x5A : 0x57 : LeanRight_19E ? Fakie_19F ? 0x5B : 0x58 : Fakie_19F ? 0x59 : 0x56;

    private float Signed(float x) => Owner.Rng.GetRandFloat__18C130(x); // Amedo

    // 2026-12-14
    private void LaySkidMarks_158850()
    {
        if (Grounded_190 && !Grinding_228)
        {
            var p = Row3;
            float flatSpeed = Ps2Sqrt(Ps2Add(Ps2Mul(Vel_150.X, Vel_150.X), Ps2Mul(Vel_150.Z, Vel_150.Z)));
            p.Y = Ps2Sub(p.Y, Ps2Mul(RadiusY_E4, 0.866f));
            if (0.1f < flatSpeed)
            {
                var flat = new Vector3(Vel_150.X, 0f, Vel_150.Z);
                flat = Ps2Mul(flat, InvLength_11C030(Eps, flat.X, flat.Y, flat.Z));
                var side = new Vector4(Ps2Cross(flat, new Vector3(0f, 1f, 0f)), 1f);
                var dir = Xyz(Vel_150);
                dir = Ps2Mul(dir, InvLength_11C030(Eps, dir.X, dir.Y, dir.Z));
                float along = Ps2Dot(dir, Row2);
                p.X = Ps2Sub(p.X, Ps2Mul(TargetUp_180.X, 0.5f));
                p.Z = Ps2Sub(p.Z, Ps2Mul(TargetUp_180.Z, 0.5f));
                var otherSide = new Vector4(-side.X, -side.Y, -side.Z, side.W);
                float offset = Ps2Add(Ps2Mul(Ps2Sqrt(Ps2Sub(1.001f, Ps2Mul(along, along))), 0.4f), 0.3f);
                var world = Owner.CollisionWorld;
                Marks1.Lay_15BDB0(p, side, _cache.Triangles, world, offset, Ps2Add(Signed(0.01f), 0.16f), Signed);
                Marks2.Lay_15BDB0(p, otherSide, _cache.Triangles, world, offset, Ps2Add(Signed(0.01f), 0.16f), Signed);
                return;
            }
        }
        Marks1.Idle_161C40();
        Marks2.Idle_161C40();
    }

    // 2026-12-14
    private bool Place_159AB8()
    {
        OtherMatrix_90 = Mul_18E5A0(RotXY_182AD0(FromValue_11BFA0(-Flip_20C, 0), 0), Board_100);
        OtherMatrix_90.M41 = Ps2Sub(OtherMatrix_90.M41, Ps2Mul(OtherMatrix_90.M21, Seat_F4));
        OtherMatrix_90.M42 = Ps2Sub(OtherMatrix_90.M42, Ps2Mul(OtherMatrix_90.M22, Seat_F4));
        OtherMatrix_90.M43 = Ps2Sub(OtherMatrix_90.M43, Ps2Mul(OtherMatrix_90.M23, Seat_F4));
        AgentMatrix_50 = OtherMatrix_90;
        float s = -Squash_1A0;
        if (s < -0.5f) s = -0.5f;
        if (0.5f < s) s = 0.5f;
        var squash = Matrix4x4.Identity;
        squash.M22 = Ps2Sub(1f, s);
        squash.M33 = Ps2Add(Ps2Mul(s, 0.4f), 1f);
        squash.M11 = squash.M33;
        OtherMatrix_90 = Mul_18E5A0(squash, OtherMatrix_90);
        OtherMatrix_90 = Mul_18E5A0(RotY_18BBC0(FromValue_11BFA0(Spin_208, 0)), OtherMatrix_90);
        AgentMatrix_50.M42 = Ps2Add(AgentMatrix_50.M42, Ps2Mul(Squash_1A0, 0.6f));
        float zx = Board_100.M31, zy = Board_100.M32, zz = Board_100.M33;
        const float ux = 0f, uy = 1f, uz = 0f;
        float xx = zz;
        float xy = Ps2Sub(Ps2Mul(uz, zx), Ps2Mul(ux, zz));
        float xz = Ps2Sub(Ps2Mul(ux, zy), Ps2Mul(uy, zx));
        zx = Ps2Sub(Ps2Mul(xy, uz), Ps2Mul(xz, uy));
        zy = Ps2Sub(Ps2Mul(xz, ux), Ps2Mul(xx, uz));
        zz = Ps2Sub(Ps2Mul(xx, uy), Ps2Mul(xy, ux));
        Frame = new Matrix4x4(xx, xy, xz, 0f, ux, uy, uz, 0f, zx, zy, zz, 0f, Board_100.M41, Board_100.M42, Board_100.M43, Board_100.M44);
        return true;
    }

    // 2026-12-04
    public override void RefuseUnloadedCrossing()
    {
        var kept = KeptPosition_C0; // 2026-12-10
        SetRow3(kept); // 2026-12-14
        Vel_150 = new Vector4(0f, 0f, 0f, 1f); // 2026-12-14
    }

    public override void Transfer(Matrix4x4 obj)
    {
        Board_100 = TransformThroughLink_1E99A8(Board_100, obj, true); // 2026-12-14
        Vel_150 = TransformVectorThroughLink_1E9A60(Vel_150, obj, false); // 2026-12-14
        PrevVel_160 = TransformVectorThroughLink_1E9A60(PrevVel_160, obj, false); // 2026-12-14
        NormalSum_170 = TransformVectorThroughLink_1E9A60(NormalSum_170, obj, false); // 2026-12-14
        TargetUp_180 = TransformVectorThroughLink_1E9A60(TargetUp_180, obj, false); // 2026-12-14
        RailStart_230 = TransformVectorThroughLink_1E9A60(RailStart_230, obj, true); // 2026-12-14
        RailEnd_240 = TransformVectorThroughLink_1E9A60(RailEnd_240, obj, true); // 2026-12-14
    }

    public override void Push_160168(Vector3 velocity, Matrix4x4? sourceNode) => Push_1615A8(velocity, sourceNode); // Amedo

    // 2026-12-14
    public void Push_1615A8(Vector3 v, Matrix4x4? frame)
    {
        var d = frame is { } m ? Rotate3_18E4B8(m, new Vector4(v, 1f)) : new Vector4(v, 1f);
        Vel_150 = new Vector4(Ps2Add(Vel_150.X, d.X), Ps2Add(Vel_150.Y, d.Y), Ps2Add(Vel_150.Z, d.Z), Vel_150.W);
    }

    public override void Destroy()
    {
        Marks2.Destroy_161B98(); // Amedo
        Marks1.Destroy_161B98();
        Owner.SkidMarks?.Invoke(Marks2.Ring, false);
        Owner.SkidMarks?.Invoke(Marks1.Ring, false);
        base.Destroy(); // 2026-12-14
    }
}
