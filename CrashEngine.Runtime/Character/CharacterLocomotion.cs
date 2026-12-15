using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Character;

// Amedo 2026-09-27
public sealed class CharacterLocomotion
{
    private readonly CharacterController _c;

    public int Phase;
    public int Pending;
    public bool RightMinusLeftHeld;
    public int PhaseTime;
    public int StandTime;
    public float AirSpeed;
    public int AirTurnRate;
    public Vector3 Move;
    public Vector3 Facing;
    public float Speed;
    public int Turn;

    // 2026-12-14
    public CharacterLocomotion(CharacterController c)
    {
        _c = c;
        Reset_160600();
    }

    // 2026-12-14
    public void Stand_160470()
    {
        Pending = 2;
        Phase = 2;
        _c.MotionState = 3;
    }

    // 2026-12-14
    public void Reset_160600()
    {
        Pending = 0;
        RightMinusLeftHeld = false;
        ForcedVector = false;
        ForcedTimed = false;
        Phase = 1;
        Speed = 0f;
        LastStrafe = 0f;
        AirSpeed = 0f;
        var none = GameMath.DefaultBoxMin_3234D0;
        Move = new Vector3(none.X, none.Y, none.Z);
        Facing = new Vector3(none.X, none.Y, none.Z);
        Turn = 0;
        AirTurnRate = 0;
        ForcedCurrent = new Vector3(none.X, none.Y, none.Z);
    }

    public bool Update(int ticks, int frameTicks)
    {
        if ((_c.State70 & 0x4000) != 0) return Frame_14FE88(0f, 0f, ticks, frameTicks, Vector3.Zero); // 2026-12-14
        float rl = Strafes_1606D0() && _c.Crouch.Phase == 0 ? _c.RightMinusLeft : 0f; // 2026-12-14
        return Frame_14FE88(rl, _c.MoveTurn, ticks, frameTicks, new Vector3(_c.MoveZ, 0f, _c.MoveX)); // 2026-12-14
    }

    // 2026-12-14
    public bool Frame_14FE88(float strafe, float turn, int time, int advance, Vector3 stick)
    {
        float size = GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(stick));
        int next = 0;
        Move = _c.Move;
        var none = GameMath.DefaultBoxMin_3234D0;
        Facing = new Vector3(none.X, none.Y, none.Z);
        if (Pending != 0)
        {
            Phase = Pending;
            PhaseTime = time;
            Pending = 0;
        }
        switch (Phase)
        {
            case 1:
                next = NextState_14F070(size, strafe, time);
                break;
            case 2:
            case 3:
                Speed = _c.Controlled_13FD18() ? GameMath.Ps2Mul(size, Speed_1602E0()) : 0f;
                AskTurn_14F3C0(turn, advance, _c.IntParam(0));
                AskMove_14F6B8(true);
                next = NextState_14F070(size, strafe, time);
                break;
            case 4:
                Stride(size, turn, time, advance, 6, 1);
                next = NextState_14F070(size, strafe, time);
                break;
            case 5:
                Stride(size, turn, time, advance, 7, 2);
                next = NextState_14F070(size, strafe, time);
                break;
            case 6:
                Strafe_14F808(strafe, time, advance, ref next);
                break;
            case 7:
                if (_c.HasJump)
                {
                    bool straight = (_c.MotionFlagsHigh & ((1u << 3) | (1u << 7))) != 0;
                    float air = AirSpeed;
                    if (!straight) air = GameMath.Ps2Mul(air, size);
                    Speed = _c.Controlled_13FD18() ? GameMath.Ps2Mul(size, Speed_1602E0()) : air;
                    AskTurn_14F3C0(turn, advance, AirTurnRate);
                    AskMove_14F6B8(straight);
                }
                next = NextState_14F070(size, strafe, time);
                break;
            case 8:
            {
                int rate = GameMath.FromValue_11BFA0(8f, 0);
                float slam = GameMath.Ps2Mul(size, 4f);
                Speed = _c.Controlled_13FD18() ? GameMath.Ps2Mul(size, Speed_1602E0()) : slam;
                AskTurn_14F3C0(turn, advance, rate);
                AskMove_14F6B8(false);
                next = NextState_14F070(size, strafe, time);
                break;
            }
            case 9:
                Pushed_14FBA0(size, strafe, time, ref next);
                break;
        }
        RightMinusLeftHeld = !(MathF.Abs(strafe) <= 5e-5f);
        if (next != 0) Pending = next & 0xF;
        return Phase is 4 or 5;
    }

    // 2026-12-14
    private void Stride(float size, float turn, int time, int advance, int speedProperty, int turnProperty)
    {
        float own = _c.Param(speedProperty);
        Speed = _c.Controlled_13FD18() ? GameMath.Ps2Mul(size, Speed_1602E0()) : own;
        AskTurn_14F3C0(turn, advance, _c.IntParam(turnProperty));
        AskMove_14F6B8(!(time - StandTime < (int)GameMath.SecToTick));
    }

    // 2026-12-14
    private int NextState_14F070(float stick, float strafe, int time)
    {
        if (_c.MotionState == 9) return Phase == 8 ? 0 : 8;
        if (!_c.IsGrounded)
        {
            if (Phase == 7)
            {
                if ((_c.JumpRules & 0x20) != 0) AirTurnRate |= _c.Jump.AirTurnRate;
                return 0;
            }
            if (Phase != 9 && _c.HasJump)
            {
                AirSpeed = _c.Jump.AirSpeed;
                AirTurnRate = _c.Jump.AirTurnRate;
            }
            return 7;
        }
        if ((_c.MotionFlagsHigh & 1u) != 0) return Phase == 1 ? 0 : 1;
        if (!RightMinusLeftHeld && !(MathF.Abs(strafe) <= 5e-5f) && Strafes_1606D0())
        {
            if (Phase == 6) return 0;
            _c.Trigger(strafe < 0f ? 0x10 : 0x11);
            return 6;
        }
        float run = _c.Param(7);
        float walk = _c.Controlled_13FD18() ? 1e-4f : 0.3f;
        if (0.96f < stick && 0f < run)
        {
            _c.Trigger(0xF);
            return 5;
        }
        if (walk < stick)
        {
            _c.Trigger(0xE);
            return 4;
        }
        int angle = 0;
        if (!(GameMath.Ps2Add(GameMath.Ps2Mul(Move.X, Move.X), GameMath.Ps2Mul(Move.Z, Move.Z)) < 5e-5f))
            angle = GameMath.SignedAngleAboutY_18DDD0(new Vector4(Move, 1f), _c.PlaceForward());
        int off = angle < 0 ? -angle : angle;
        StandTime = time;
        if (GameMath.FromValue_11BFA0(5f, 1) < off)
        {
            _c.Trigger(0xD);
            return 3;
        }
        if (Phase == 2) return 0;
        _c.Trigger(0xC);
        return 2;
    }

    // 2026-12-14
    private bool Strafes_1606D0() => !(MathF.Abs(_c.Param(8)) <= 5e-5f);

    public float LastStrafe; // Amedo

    // 2026-12-14
    private void Strafe_14F808(float strafe, int time, int advance, ref int next)
    {
        bool held = !(MathF.Abs(strafe) <= 5e-5f);
        var m = _c.PlaceMatrix();
        var target = _c.StrafeTarget_124?.Invoke();
        int elapsed = time - PhaseTime;
        if (held) LastStrafe = strafe;
        if (target is { } t)
        {
            var d = new Vector3(GameMath.Ps2Sub(t.X, m.M41), 0f, GameMath.Ps2Sub(t.Z, m.M43));
            float inv = GameMath.InverseLength(d);
            Facing = GameMath.Ps2Mul(d, inv);
        }
        else Facing = new Vector3(m.M31, m.M32, m.M33);
        var up = new Vector3(m.M21, m.M22, m.M23);
        Move = GameMath.Ps2Mul(GameMath.Ps2Cross(Facing, up), -LastStrafe);
        float strafeSpeed = _c.Param(8);
        Speed = _c.Controlled_13FD18() ? Speed_1602E0() : strafeSpeed;
        int rate = GameMath.FromValue_11BFA0(_c.InstanceInt_2619D8?.Invoke(0) == 5 ? 180f : 0f, 1);
        AskTurn_14F3C0(LastStrafe, advance, rate);
        AskMove_14F6B8(false);
        if ((!held && StrafeOver(elapsed)) || (_c.InstanceInt_2619D8?.Invoke(0) == 5 && StrafeOver(elapsed)))
        {
            int state = 0;
            if (Phase != 2)
            {
                _c.Trigger(0xC);
                state = 2;
            }
            next = state;
        }
    }

    // 2026-12-14
    private bool StrafeOver(int elapsed) =>
        !(elapsed < GameMath.Trunc(GameMath.Ps2Mul(_c.InstanceInt_2619D8?.Invoke(0) == 5 ? 0.25f : 0f, GameMath.SecToTick)));

    // Amedo 2026-10-05
    internal float Speed_1602E0() => 0f < _c.Param(7) ? _c.Param(7) : _c.Param(6); // Amedo 2026-11-19

    public bool ForcedTimed;
    public int ForcedDuration;
    public float ForcedFrom, ForcedTo;

    // 2026-12-14
    public void PushAtSpeed_1604B0(float from, float to, int duration)
    {
        Pending = 9;
        ForcedVector = false; // Amedo 2026-09-28
        ForcedTimed = duration != 0;
        ForcedFrom = from;
        ForcedTo = to;
        ForcedDuration = duration;
    }

    // Amedo 2026-09-28
    public bool ForcedVector;
    public Vector3 ForcedFromVector, ForcedToVector, ForcedCurrent;

    // 2026-12-08
    public void BouncePush_160548(float restitution, in Vector3 normal)
    {
        float along = GameMath.Ps2Dot(normal, ForcedCurrent);
        float scale = GameMath.Ps2Add(restitution, 1f);
        float x = GameMath.Ps2Mul(GameMath.Ps2Mul(normal.X, scale), -along);
        float y = GameMath.Ps2Mul(GameMath.Ps2Mul(normal.Y, scale), -along);
        float z = GameMath.Ps2Mul(GameMath.Ps2Mul(normal.Z, scale), -along);
        ForcedCurrent = new Vector3(GameMath.Ps2Add(ForcedCurrent.X, x), GameMath.Ps2Add(ForcedCurrent.Y, y), GameMath.Ps2Add(ForcedCurrent.Z, z));
    }

    // Amedo 2026-09-28
    public void ForceVector(Vector3 from, Vector3 to, int duration)
    {
        Pending = 9;
        ForcedVector = true;
        ForcedTimed = duration != 0;
        ForcedFromVector = from;
        ForcedToVector = to;
        ForcedDuration = duration;
    }

    // 2026-12-14
    private void Pushed_14FBA0(float stick, float strafe, int time, ref int next)
    {
        var m = _c.PlaceMatrix();
        int elapsed = time - PhaseTime;
        bool over;
        if (ForcedTimed && elapsed < ForcedDuration)
        {
            float perTick = AnimationPlayback.SecondsPerClockUnit;
            float share = GameMath.Ps2Div(GameMath.Ps2Mul(GameMath.CvtSW(elapsed), perTick), GameMath.Ps2Mul(GameMath.CvtSW(ForcedDuration), perTick));
            share = GameMath.Ps2Mul(share, share);
            if (ForcedVector)
                ForcedCurrent = GameMath.Ps2Add(ForcedFromVector, GameMath.Ps2Mul(GameMath.Ps2Sub(ForcedToVector, ForcedFromVector), share));
            else Speed = GameMath.Ps2Add(GameMath.Ps2Mul(ForcedTo, share), GameMath.Ps2Mul(ForcedFrom, GameMath.Ps2Sub(1f, share)));
            over = false;
        }
        else
        {
            if (ForcedVector) ForcedCurrent = ForcedToVector;
            else Speed = ForcedTo;
            over = ForcedTimed || ((_c.MotionFlagsHigh & (1u << 15)) == 0 && (0.3f < stick || _c.IsGrounded));
        }
        if (over) next = NextState_14F070(stick, strafe, time);
        int angle = 0;
        if (ForcedVector)
        {
            angle = GameMath.SignedAngleAboutY_18DDD0(new Vector4(ForcedCurrent, 1f), new Vector4(m.M31, m.M32, m.M33, m.M34));
            Turn = 0;
            Speed = GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(ForcedCurrent));
        }
        if (!_c.IsGrounded) AirSpeed = Speed;
        AskAlong(angle);
    }

    // 2026-12-14
    private void AskTurn_14F3C0(float turn, int advance, int rate)
    {
        float seconds = GameMath.Ps2Mul(GameMath.CvtSW(advance), AnimationPlayback.SecondsPerClockUnit);
        if (MathF.Abs(Facing.X) <= 5e-5f && MathF.Abs(Facing.Y) <= 5e-5f && MathF.Abs(Facing.Z) <= 5e-5f)
        {
            int near = GameMath.FromValue_11BFA0(45f, 1);
            int far = GameMath.FromValue_11BFA0(135f, 1);
            int wanted = GameMath.FromValue_11BFA0(GameMath.Ps2Mul(turn, 180f), 1);
            int most = GameMath.Trunc(GameMath.Ps2Mul(GameMath.CvtSW(rate), seconds));
            int least = GameMath.Trunc(GameMath.Ps2Mul(GameMath.CvtSW(rate), -seconds));
            if (-near < wanted && wanted < near)
            {
                float share = GameMath.Ps2Div(GameMath.CvtSW(wanted), GameMath.CvtSW(near));
                float squared = GameMath.Ps2Mul(share, share);
                float scale = GameMath.Ps2Add(GameMath.Ps2Mul(squared, 0.5f), GameMath.Ps2Mul(GameMath.Ps2Sub(1f, squared), 0.05f));
                wanted = GameMath.Trunc(GameMath.Ps2Mul(GameMath.CvtSW(wanted), scale));
            }
            else if (-far < wanted && wanted < far)
            {
                float share = MathF.Abs(GameMath.Ps2Div(GameMath.CvtSW(wanted - near), GameMath.CvtSW(far - near)));
                float scale = GameMath.Ps2Add(share, GameMath.Ps2Mul(GameMath.Ps2Sub(1f, share), 0.5f));
                wanted = GameMath.Trunc(GameMath.Ps2Mul(GameMath.CvtSW(wanted), scale));
            }
            Turn = most < wanted ? most : wanted < least ? least : wanted;
        }
        else Turn = GameMath.SignedAngleAboutY_18DDD0(_c.PlaceForward(), new Vector4(Facing, 1f));
        Turn = GameMath.Trunc(GameMath.Ps2Div(GameMath.CvtSW(Turn), seconds));
    }

    // 2026-12-14
    private void AskMove_14F6B8(bool straight)
    {
        if (straight)
        {
            _c.SetOverride(CharacterController.ForwardOverride, ref _c.Forward, Speed);
            _c.SetOverride(CharacterController.SideOverride, ref _c.Side, 0f);
            _c.SetTurn(Turn);
            return;
        }
        int angle = 0;
        if (!(GameMath.Ps2Add(GameMath.Ps2Mul(Move.X, Move.X), GameMath.Ps2Mul(Move.Z, Move.Z)) < 5e-5f))
            angle = GameMath.SignedAngleAboutY_18DDD0(new Vector4(Move, 1f), _c.PlaceForward());
        AskAlong(angle);
    }

    // 2026-12-14
    private void AskAlong(int angle)
    {
        var (cos, sin) = GameMath.CosSin_18B918(angle);
        _c.SetOverride(CharacterController.ForwardOverride, ref _c.Forward, GameMath.Ps2Mul(Speed, cos));
        _c.SetOverride(CharacterController.SideOverride, ref _c.Side, GameMath.Ps2Mul(Speed, -sin));
        _c.SetTurn(Turn);
    }
}
