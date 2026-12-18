using System.Numerics;
using CrashEngine.Runtime.AgentLab;
using CrashEngine.Core;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Character;

// Amedo
public sealed class CharacterClaw
{
    private const int HandExit = 8;
    private const int AimHand = 1, AimFacing = 2, AimPoint = 4, AimGrabYaw = 8, AimGrabPoint = 0x10; // 2026-12-14

    private readonly CharacterController _c;

    public ulong Word;
    public int StateStart, Duration, LastPress;
    private AgentLabAgent? _weapon;
    public int TargetYaw, StartYaw;
    public Vector4 Hand, End, From, Target;
    public readonly TargetLock Lock = new();

    public CharacterClaw(CharacterController c)
    {
        _c = c;
        Construct_146748();
    }

    public int State => (int)(Word & 0xF);
    public int Mode => (int)((Word >> 8) & 7);
    public AgentLabAgent? Weapon => _weapon is { Destroyed: true } ? _weapon = null : _weapon;
    private AgentLabAgent? Self => _c.Self as AgentLabAgent;

    private void Construct_146748()
    {
        _weapon = null;
        Lock.Construct_15D128();
        Reset_1467D0();
        Lock.Offset = new Vector4(0f, 0.9f, 0f, 1f);
        Lock.SetFlatShape_161CF8(10f, 1f, 7f);
        Lock.AddKind_161DE8(0x11, 1);
    }

    public void Reset_1467D0()
    {
        Word &= ~0xFFFFFFFFUL;
        Word = (Word & ~0xFUL & ~0xF0UL) | 0xE0UL;
        Word &= ~0x700UL;
        _weapon = null;
        StateStart = 0;
        Duration = 0;
        LastPress = 0;
        Lock.Reset_15D178();
    }

    // 2026-12-14
    private static int Seconds(float s) => Trunc(Ps2Mul(SecToTick, s));

    private void SetMode(int mode) => Word = (Word & ~0x700UL) | ((ulong)(mode & 7) << 8);

    // 2026-12-14
    private bool StateShare(out float share)
    {
        int elapsed = _c.Ticks - StateStart;
        float fraction = Ps2Div(Ps2Mul(elapsed, AnimationPlayback.SecondsPerClockUnit), Ps2Mul(Duration, AnimationPlayback.SecondsPerClockUnit));
        if (!(elapsed < Duration))
        {
            share = 1f;
            return true;
        }
        share = fraction < 0.01f ? 0.01f : fraction;
        return false;
    }

    private bool Elapsed => !(_c.Ticks - StateStart < Duration);

    private void WeaponSlot(int slot)
    {
        if (Weapon is not { } weapon) return;
        _ = weapon.GetGameNode_192118(19); // 2026-12-19: its graple node, whose agent gets the event (0x1451D0)
        weapon.TriggerEventSlot(slot);
    }

    private void Stand()
    {
        _c.SetOverride(CharacterController.ForwardOverride, ref _c.Forward, 0f);
        _c.SetOverride(CharacterController.SideOverride, ref _c.Side, 0f);
    }

    private void StandGrounded()
    {
        if (_c.IsGrounded) Stand();
    }

    // 2026-12-14
    private void HoldInPlace()
    {
        Stand();
        _c.SetOverride(CharacterController.VerticalOverride, ref _c.Vertical, 0f);
        _c.Gravity = 0f;
    }

    // 2026-12-14
    private void JumpOff(ref int next)
    {
        _c.TriggerSelf(0x40);
        Duration = Seconds(0.1f);
        next = 8;
    }

    // 2026-12-14
    public void Frame_146860(float circle, float cross)
    {
        if (Self is not { } self) return; // Amedo
        bool circlePressed = 0f < circle;
        bool crossPressed = 0f < cross;
        int next = -1;
        int now = _c.Ticks;
        if (Weapon is null) _weapon = self.GunWeapon_14A2C8(_weapon);
        if ((Word & 0xF0) != 0xE0)
        {
            Word = (Word & ~0xFUL) | ((Word >> 4) & 0xF);
            StateStart = now;
            Word = (Word & ~0xF0UL) | 0xE0UL;
        }
        switch (State)
        {
            case 0: case 1: case 11:
                Lock.Search_15D250(now, self, Weapon);
                break;
            case 2: case 3: case 4: case 5: case 9: case 10: case 13:
                Lock.Keep_161D28(now, self, Weapon);
                break;
            case 6: case 7: case 8: case 12:
                Lock.Drop_15D938();
                break;
        }
        switch (State)
        {
            case 0: Ready_144EB8(circlePressed, ref next); break;
            case 1: Reach_1450E0(ref next); break;
            case 2: Fly_145270(ref next); break;
            case 3: Retract_1455A8(ref next); break;
            case 4: Pull_145770(ref next); break;
            case 5:
                if (crossPressed) JumpOff(ref next);
                else if (circlePressed && (Word & 0x1000) == 0) next = 6;
                else HoldInPlace();
                break;
            case 6: LetGo_145BE8(crossPressed, ref next); break;
            case 7:
                if (Elapsed) next = 0;
                break;
            case 8:
                if (Elapsed)
                {
                    _c.Gravity = _c.Param(1);
                    next = 0;
                }
                break;
            case 9: Leap_145CC0(ref next); break;
            case 10: WindUp_145EA8(ref next); break;
            case 11: SwipeOut_146328(ref next); break;
            case 12: SwipeBack_146538(ref next); break;
            case 13:
                Stand();
                _c.Gravity = _c.Param(1);
                if (Elapsed) next = 0;
                break;
        }
        if (circlePressed && (Word & 0x1000) == 0) LastPress = now;
        Word = (Word & ~0x1000UL) | (circlePressed ? 0x1000UL : 0UL);
        Word = (Word & ~0x2000UL) | (0f < cross ? 0x2000UL : 0UL);
        if (next != -1) Word = (Word & ~0xF0UL) | ((ulong)(next & 0xF) << 4);
    }

    // 2026-12-14
    private void Ready_144EB8(bool circle, ref int next)
    {
        int kind = _c.MotionState;
        if (!circle || kind is 7 or 11 or 8 or 12 or 6 or 10)
        {
            SetMode(0);
            return;
        }
        int slot = 0x6F;
        var aimed = Lock.Target;
        if (aimed is { IsGrabbable: true })
        {
            next = 1;
            Duration = Seconds(0.12f);
            if (aimed.IsHookGrabbable_17AAB0)
            {
                SetMode(1);
                slot = 0x37;
            }
            else if (!aimed.IsHookGrabbable_17AAB0)
            {
                SetMode(2);
                slot = 0x37;
            }
        }
        else if (!(LastPress < StateStart))
        {
            SetMode(3);
            slot = 0x3C;
            Duration = Seconds(0.12f);
            next = 10;
        }
        else SetMode(0);
        _c.Trigger(slot);
    }

    // 2026-12-14
    private void Reach_1450E0(ref int next)
    {
        var aimed = Lock.Target;
        StandGrounded();
        _c.Gravity = _c.Param(1);
        if (aimed is null)
        {
            _c.Trigger(0x38);
            next = 0;
            return;
        }
        if (!Elapsed) return;
        WeaponSlot(0xB);
        next = 2;
        Duration = Seconds(0.1f);
        Vector4 none = default;
        int noAngle = 0;
        AimPoints_144680(AimHand, ref Hand, ref noAngle, ref none, ref noAngle, ref none);
        PlaceGraple_144B20(Hand, Hand);
    }

    // 2026-12-14
    private void Fly_145270(ref int next)
    {
        StandGrounded();
        _c.Gravity = 0f;
        _c.InputDisabled = 0;
        Vector4 none = default;
        int noAngle = 0;
        AimPoints_144680(AimHand | AimFacing | AimPoint, ref Hand, ref StartYaw, ref Target, ref noAngle, ref none);
        From = Hand;
        if (!StateShare(out float share))
        {
            End = Between(From, Target, share);
            PlaceGraple_144B20(End, Hand);
            return;
        }
        var motion = Self!.GetGameNode_192118(1) as AgentLabAgent ?? Self!; // 2026-12-19: its agent node, +0x128 its motion (0x145398); Amedo: itself without one
        End = Target;
        var pull = Target;
        float seconds = 1f;
        int grab = Mode;
        if (grab == 1 || grab == 2)
        {
            _c.Trigger(grab == 1 ? 0x39 : 0x3A);
            WeaponSlot(0xC);
            seconds = 0.28f;
            next = 4;
        }
        float inverse = Ps2Div(1f, seconds);
        pull.X = Ps2Mul(Ps2Sub(pull.X, From.X), inverse);
        pull.Y = Ps2Mul(Ps2Sub(pull.Y, From.Y), inverse);
        pull.Z = Ps2Mul(Ps2Sub(pull.Z, From.Z), inverse);
        motion.SetMotionVelocity(new Vector3(pull.X, pull.Y, pull.Z)); // 2026-12-19
        Duration = Seconds(seconds);
        PlaceGraple_144B20(End, Hand);
    }

    // 2026-12-14
    private void Retract_1455A8(ref int next)
    {
        _c.Gravity = _c.Param(1);
        Vector4 hand = default, none = default;
        int noAngle = 0;
        AimPoints_144680(AimHand, ref hand, ref noAngle, ref none, ref noAngle, ref none);
        if (StateShare(out float share))
        {
            WeaponSlot(0xE);
            next = 0;
            return;
        }
        PlaceGraple_144B20(Between(End, hand, share), hand);
    }

    // 2026-12-14
    private void Pull_145770(ref int next)
    {
        var self = Self!;
        HoldInPlace();
        Vector4 none = default;
        int noAngle = 0;
        AimPoints_144680(AimPoint | AimGrabYaw, ref none, ref noAngle, ref Target, ref TargetYaw, ref none);
        TargetYaw = NearestTo(TargetYaw, StartYaw);
        End = Target;
        if (StateShare(out float share))
        {
            int grab = Mode;
            if (grab == 1)
            {
                _c.Trigger(0x3E);
                WeaponSlot(0xE);
                next = 5;
            }
            else if (grab == 2)
            {
                Duration = Seconds(0.5f);
                next = 9;
            }
        }
        var place = self.Place;
        place.SyncRotation();
        AnglesOfRotation_18D740(PlaceTransform.AsQuaternion(place.Rotation), out int x, out _, out int z);
        int y = AngleBetween(StartYaw, TargetYaw, share);
        Hand = Between(From, Target, share);
        self.SetLocalRotation(Euler_186780(x, y, z));
        PlaceGraple_144B20(End, Hand);
    }

    // 2026-12-14
    private void LetGo_145BE8(bool cross, ref int next)
    {
        if (cross)
        {
            JumpOff(ref next);
            return;
        }
        _c.Gravity = _c.Param(1);
        _c.TriggerSelf(0x3F);
        Duration = Seconds(0.2f);
        next = 7;
    }

    // 2026-12-14
    private void Leap_145CC0(ref int next)
    {
        if (_c.Ticks != StateStart)
        {
            if (Elapsed)
            {
                next = 0;
                Lock.Drop_15D938();
            }
            return;
        }
        float gravity = _c.Param(1);
        WeaponSlot(0xD);
        Vector4 way = default, none = default;
        int noAngle = 0;
        AimPoints_144680(AimGrabPoint, ref none, ref noAngle, ref none, ref noAngle, ref way);
        way.X = Ps2Sub(way.X, Target.X);
        way.Y = Ps2Sub(way.Y, Target.Y);
        way.Z = Ps2Sub(way.Z, Target.Z);
        Span<float> times = stackalloc float[2];
        float time = SolveQuadratic_18C2E8(Ps2Mul(gravity, -0.5f), 10f, -way.Y, times) switch
        {
            1 => times[0],
            2 => Ps2Max(times[1], times[0]),
            _ => 0.01f,
        };
        float ahead = Ps2Mul(Ps2Div(Ps2Sqrt(Ps2Add(Ps2Mul(way.X, way.X), Ps2Mul(way.Z, way.Z))), time), 1.1f);
        _c.Launch(new Vector3(0f, 10f, ahead), true, gravity, 0x3D);
    }

    // 2026-12-14
    private void WindUp_145EA8(ref int next)
    {
        var aimed = Lock.Target;
        Stand();
        _c.Gravity = _c.Param(1);
        Vector4 none = default;
        int noAngle = 0;
        AimPoints_144680(AimHand, ref Hand, ref noAngle, ref none, ref noAngle, ref none);
        PlaceGraple_144B20(Hand, Hand);
        if (StateShare(out float share))
        {
            WeaponSlot(0xF);
            next = 11;
            Duration = Seconds(0.18f);
        }
        if (aimed is null) return;
        var self = Self!;
        var place = self.Place;
        place.RotateAndTranslate_18AFA8();
        var way = Target;
        AimPoints_144680(AimHand | AimPoint, ref Hand, ref noAngle, ref Target, ref noAngle, ref none);
        place.SyncRotation();
        AnglesOfRotation_18D740(PlaceTransform.AsQuaternion(place.Rotation), out int x, out int y, out int z);
        way.X = Ps2Sub(way.X, place.Matrix.M41);
        way.Y = Ps2Sub(way.Y, place.Matrix.M42);
        way.Z = Ps2Sub(way.Z, place.Matrix.M43);
        int facing = y;
        y = AngleBetween(facing, NearestTo(Yaw_18C830(way), facing), share);
        self.SetLocalRotation(Euler_186780(x, y, z));
    }

    // 2026-12-14
    private void SwipeOut_146328(ref int next)
    {
        Stand();
        _c.Gravity = _c.Param(1);
        if (StateShare(out float share))
        {
            WeaponSlot(0x10);
            next = 12;
            Duration = Seconds(0.08f);
        }
        Vector4 none = default;
        int noAngle = 0;
        AimPoints_144680(AimHand | AimPoint, ref Hand, ref noAngle, ref Target, ref noAngle, ref none);
        End = Between(Hand, Target, share);
        PlaceGraple_144B20(End, Hand);
    }

    // 2026-12-14
    private void SwipeBack_146538(ref int next)
    {
        Stand();
        _c.Gravity = _c.Param(1);
        if (StateShare(out float share))
        {
            WeaponSlot(0x11);
            next = 13;
            Duration = Seconds(0.1f);
        }
        Vector4 none = default;
        int noAngle = 0;
        AimPoints_144680(AimHand | AimPoint, ref Hand, ref noAngle, ref Target, ref noAngle, ref none);
        End = Between(Target, Hand, share);
        PlaceGraple_144B20(End, Hand);
    }

    // 2026-12-14
    private static Vector4 Between(in Vector4 from, in Vector4 to, float share) =>
        new(Ps2Add(from.X, Ps2Mul(Ps2Sub(to.X, from.X), share)), Ps2Add(from.Y, Ps2Mul(Ps2Sub(to.Y, from.Y), share)),
            Ps2Add(from.Z, Ps2Mul(Ps2Sub(to.Z, from.Z), share)), 1f);

    // 2026-12-14
    private static int AngleBetween(int from, int to, float share) =>
        Trunc(Ps2Mul(Ps2Add(Ps2Mul(Ps2Mul(to, UnitToRad), share), Ps2Mul(Ps2Mul(from, UnitToRad), Ps2Sub(1f, share))), RadToUnit));

    // 2026-12-14
    private static int NearestTo(int angle, int other)
    {
        int difference = unchecked(angle - other);
        if (0x8000 < difference) return unchecked(angle - 0x10000);
        if (difference < -0x8000) return unchecked(angle + 0x10000);
        return angle;
    }

    // 2026-12-14
    private static bool IsNone(in Vector4 point) => MathF.Abs(point.X) <= 5e-05f && MathF.Abs(point.Y) <= 5e-05f && MathF.Abs(point.Z) <= 5e-05f;

    // 2026-12-14
    private static Vector4 GrabPointOf(AgentLabAgent? target, PlaceTransform place)
    {
        Vector4 grab;
        if (target is null)
        {
            grab = DefaultBoxMin_3234D0;
            grab.W = 1f;
            return grab;
        }
        if (target.GetGameNode_192118(17) is not null && target.GrabbableLandingPoint_1724E8(place.Matrix) is { } landing) // 2026-12-19: the grabbable node (0x144848)
        {
            grab = landing;
            grab.W = 1f;
            return grab;
        }
        var offset = Rotate3_18E4B8(place.Matrix, new Vector4(0f, -4.8f, 14.4f, 1f));
        var targetPlace = target.Place;
        targetPlace.SyncPosition();
        grab = targetPlace.Position;
        grab.X = Ps2Add(grab.X, offset.X);
        grab.Y = Ps2Add(grab.Y, offset.Y);
        grab.Z = Ps2Add(grab.Z, offset.Z);
        return grab;
    }

    // 2026-12-14
    private void AimPoints_144680(int wants, ref Vector4 hand, ref int facing, ref Vector4 point, ref int grabYaw, ref Vector4 grabPoint)
    {
        var self = Self!;
        var place = self.Place;
        place.RotateAndTranslate_18AFA8();
        _ = self.GetGameNode_192118(3); // 2026-12-19: the animation node, its exit table read inline (0x1446DC)
        var handMatrix = self.ExitAnchor_293B70(HandExit);
        Vector4 handPoint = default;
        if ((wants & (AimHand | AimFacing)) != 0) handPoint = new Vector4(handMatrix.M41, handMatrix.M42, handMatrix.M43, handMatrix.M44);
        bool aimed = false;
        Vector4 aim = default;
        if ((wants & (AimFacing | AimPoint | AimGrabYaw)) != 0)
        {
            aimed = Lock.Target is not null;
            if (aimed) aim = new Vector4(Lock.TargetMatrix.M41, Lock.TargetMatrix.M42, Lock.TargetMatrix.M43, Lock.TargetMatrix.M44);
            else
            {
                aim = new Vector4(handMatrix.M31, handMatrix.M32, handMatrix.M33, handMatrix.M34);
                float scale = Ps2Div(5f, Ps2Sqrt(LengthSquared_18AE00(new Vector3(aim.X, aim.Y, aim.Z))));
                aim.X = Ps2Add(Ps2Mul(aim.X, scale), handMatrix.M41);
                aim.Y = Ps2Add(Ps2Mul(aim.Y, scale), handMatrix.M42);
                aim.Z = Ps2Add(Ps2Mul(aim.Z, scale), handMatrix.M43);
            }
        }
        if ((wants & AimFacing) != 0) facing = Yaw_18C830(new Vector4(place.Matrix.M31, place.Matrix.M32, place.Matrix.M33, place.Matrix.M34));
        Vector4 grab = default;
        if ((wants & (AimGrabYaw | AimGrabPoint)) != 0) grab = GrabPointOf(Lock.Target, place);
        if ((wants & AimHand) != 0) hand = handPoint;
        if ((wants & AimPoint) != 0) point = aim;
        if ((wants & AimGrabYaw) != 0)
        {
            if (Mode != 1)
            {
                var way = IsNone(grab) ? aim : grab;
                way.X = Ps2Sub(way.X, Hand.X);
                way.Y = Ps2Sub(way.Y, Hand.Y);
                way.Z = Ps2Sub(way.Z, Hand.Z);
                grabYaw = Yaw_18C830(way);
            }
            else if (aimed)
            {
                var back = new Vector4(-Lock.TargetMatrix.M31, -Lock.TargetMatrix.M32, -Lock.TargetMatrix.M33, Lock.TargetMatrix.M34);
                grabYaw = Yaw_18C830(back);
            }
        }
        if ((wants & AimGrabPoint) != 0 && !IsNone(grab)) grabPoint = grab;
    }

    // 2026-12-14
    private void PlaceGraple_144B20(Vector4 clawPoint, Vector4 handPoint)
    {
        if (Weapon is not { } graple) return;
        var self = Self!;
        _ = self.GetGameNode_192118(3); // 2026-12-19: the animation node, its exit table read inline (0x144B68)
        var clawHand = self.ExitAnchor_293B70(HandExit);
        _ = graple.GetGameNode_192118(19); // 2026-12-19: the graple's node (0x144BAC; ours: the graple agent itself)
        graple.SetGrapleEnds_140FA8(handPoint, clawPoint);
        int state = State;
        if (state is >= 4 and <= 6 && !_c.Carrying)
        {
            var place = self.Place;
            place.SyncPosition();
            var position = place.Position;
            position.X = Ps2Add(Ps2Sub(position.X, clawHand.M41), handPoint.X);
            position.Y = Ps2Add(Ps2Sub(position.Y, clawHand.M42), handPoint.Y);
            position.Z = Ps2Add(Ps2Sub(position.Z, clawHand.M43), handPoint.Z);
            self.MovePlace(position);
            return;
        }
        graple.SetLocalRotation(MatrixToQuat_186900(clawHand));
    }
}
