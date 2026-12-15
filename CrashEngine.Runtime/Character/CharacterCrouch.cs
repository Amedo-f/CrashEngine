using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Character;

// Amedo 2026-09-27
public sealed class CharacterCrouch
{
    private readonly CharacterController _c;

    public int Phase;
    public uint Flags;
    public float Cooldown;
    public int PhaseTime;
    public int Duration;
    public float Friction;
    public Vector3 Direction;
    public float SlideScale;

    // 2026-12-14
    public CharacterCrouch(CharacterController c)
    {
        _c = c;
        Reset_15EB20();
    }

    // 2026-12-14
    public void Reset_15EB20()
    {
        Flags = 0;
        Phase = 0;
        Flags |= 0x400u;
        Flags = (Flags & ~0x800u) | (!(MathF.Abs(_c.Param(41)) <= 5e-5f) ? 0x800u : 0u);
        SlideScale = 1f;
    }

    public bool JumpAllowed => (Flags & 0x400) != 0;
    public bool LowShape => (Flags & 0x800) != 0;
    public bool Sloped => (Flags & 0x200) != 0;

    // 2026-12-14
    private static int TicksOf(float seconds) => GameMath.Trunc(GameMath.Ps2Mul(seconds, GameMath.SecToTick));

    // 2026-12-14
    private static float SecondsOf(int ticks) => GameMath.Ps2Mul(GameMath.CvtSW(ticks), AnimationPlayback.SecondsPerClockUnit);

    // 2026-12-14
    public bool Update(float circle, float len, float turn, int now, int frameTicks)
    {
        bool on = 0f < circle;
        int next = -1;
        uint high = _c.MotionFlagsHigh;
        int state = _c.MotionState;
        if ((high & (1u << 12)) != 0)
        {
            if (_c.Fits(0))
            {
                next = 0;
                Cooldown = 0.2f;
                Flags |= 0x400;
            }
        }
        else if ((high & (1u << 1)) != 0)
        {
            next = 0;
            Cooldown = 0.2f;
        }
        else if (state != 3 && state is not (8 or 12))
        {
            if (!_c.Fits(0)) next = 3;
            else
            {
                next = 0;
                Cooldown = 0.2f;
            }
        }
        else if (!_c.IsGrounded && Phase is not (5 or 6))
        {
            if (_c.Fits(0))
            {
                next = 0;
                Cooldown = 0.2f;
            }
        }
        else
            switch (Phase)
            {
                case 0:
                    Start_1438B8(on, ref next);
                    break;
                case 1:
                    if (Ends(now)) next = 2;
                    break;
                case 2:
                    if (!on && _c.Fits(0, touchUp: true)) // Amedo 2026-10-06
                    {
                        _c.Trigger(0x31);
                        float seconds = _c.Param(42);
                        next = 4;
                        Cooldown = 0.2f;
                        Duration = TicksOf(seconds);
                    }
                    else if (0.6f < len && _c.Fits(4, push: true, touchUp: true)) // Amedo 2026-10-06
                    {
                        _c.Trigger(0x2F);
                        next = 3;
                    }
                    break;
                case 3:
                    if (!on && _c.Fits(0, touchUp: true)) // Amedo 2026-10-06
                    {
                        _c.Trigger(0x32);
                        float seconds = _c.Param(43);
                        next = 4;
                        Duration = TicksOf(seconds);
                    }
                    else if (len <= 0.6f)
                    {
                        _c.Trigger(0x30);
                        next = 2;
                    }
                    break;
                case 4:
                    if (on && Cooldown == 0f)
                    {
                        _c.Trigger(0x2E);
                        float seconds = _c.Param(41);
                        next = 1;
                        Duration = TicksOf(seconds);
                    }
                    else if (Ends(now))
                    {
                        if (!_c.Fits(0, push: true)) next = 3; // Amedo 2026-10-06
                        else
                        {
                            next = 0;
                            Cooldown = 0.2f;
                        }
                    }
                    break;
                case 5:
                    Slide_143AE8(turn, now, ref next);
                    break;
                case 6:
                    SlideEnd_143DC8(turn, now, on, ref next);
                    break;
            }
        if ((_c.MotionFlagsHigh & 1u) != 0)
        {
            if (0.6f < len)
            {
                _c.SetOverride(CharacterController.ForwardOverride, ref _c.Forward, _c.Param(40));
                _c.SetOverride(CharacterController.SideOverride, ref _c.Side, 0f);
                _c.SetTurn(GameMath.Scale_15DE90(turn, _c.IntParam(4)));
            }
            else
            {
                _c.SetOverride(CharacterController.ForwardOverride, ref _c.Forward, 0f);
                _c.SetOverride(CharacterController.SideOverride, ref _c.Side, 0f);
                _c.SetTurn(GameMath.FromValue_11BFA0(0f, 0));
            }
        }
        Cooldown = GameMath.Ps2Sub(Cooldown, SecondsOf(frameTicks));
        if (Cooldown < 0f) Cooldown = 0f;
        if (next != -1)
        {
            PhaseTime = now;
            Phase = next & 0xFF;
        }
        return Phase != 0;
    }

    // 2026-12-14
    private bool Ends(int now) => !(now < GameMath.Trunc(GameMath.Ps2Mul(GameMath.Ps2Add(SecondsOf(PhaseTime), SecondsOf(Duration)), GameMath.SecToTick)));

    // 2026-12-14
    private void Start_1438B8(bool on, ref int next)
    {
        if (!on || Cooldown != 0f || !_c.Fits(3, push: true)) return; // Amedo 2026-10-06
        bool slide = false;
        if ((_c.MotionFlagsHigh & (1u << 11)) != 0 && 1f < GameMath.LengthSquared_18AE00(_c.Velocity))
        {
            float steer = _c.Param(45);
            float rest = _c.Param(46);
            float end = _c.Param(47);
            Duration = TicksOf(GameMath.Ps2Sub(GameMath.Ps2Add(steer, rest), end));
            slide = Duration != 0;
        }
        if (slide)
        {
            next = 5;
            Friction = 1f;
            Flags &= ~(0x200u | 0x400u);
            SlideScale = 1f;
            Direction = GameMath.Ps2Mul(_c.Move, GameMath.InverseLength(_c.Move));
            _c.Trigger(0x33);
            return;
        }
        Duration = TicksOf(_c.Param(41));
        if (Duration == 0) return;
        _c.Trigger(0x2E);
        next = 1;
    }

    // 2026-12-14
    private void Slide_143AE8(float turn, int now, ref int next)
    {
        int early = TicksOf(_c.Param(45));
        int elapsed = now - PhaseTime;
        bool late = !(elapsed < early);
        Flags = (Flags & ~0x400u) | (late ? 0x400u : 0u);
        int rate;
        float speed;
        if (Friction < 0.2f)
        {
            _c.Trigger(0x36);
            rate = 0;
            speed = 0f;
            Duration = TicksOf(_c.Param(49));
            next = 6;
            Cooldown = 0f;
            Flags |= 0x400;
        }
        else
        {
            if (!(elapsed < Duration))
            {
                Duration = TicksOf(_c.Param(47));
                next = 6;
            }
            if (!late && !(MathF.Abs(Direction.X) <= 5e-5f && MathF.Abs(Direction.Y) <= 5e-5f && MathF.Abs(Direction.Z) <= 5e-5f))
            {
                float elapsedSeconds = SecondsOf(elapsed);
                float remain = GameMath.Ps2Sub(SecondsOf(early), elapsedSeconds);
                int angle = GameMath.SignedAngleAboutY_18DDD0(new Vector4(Direction, 1f), _c.PlaceForward());
                rate = GameMath.Trunc(GameMath.Ps2Div(GameMath.CvtSW(angle), remain));
                if (rate < 0) rate = -rate;
            }
            else rate = _c.IntParam(5);
            speed = _c.Param(44);
        }
        Drive(speed, GameMath.Scale_15DE90(turn, rate));
    }

    // 2026-12-14
    private void SlideEnd_143DC8(float turn, int now, bool on, ref int next)
    {
        int elapsed = now - PhaseTime;
        if (elapsed < Duration)
        {
            SlideScale = GameMath.Ps2Sub(1f, GameMath.Ps2Div(SecondsOf(elapsed), SecondsOf(Duration)));
            Drive(_c.Param(44), GameMath.Scale_15DE90(turn, _c.IntParam(5)));
            return;
        }
        Flags &= ~0x200u;
        int d = TicksOf(_c.Param(48));
        Duration = d;
        if ((!on || d == 0) && _c.Fits(0, touchUp: true)) // Amedo 2026-10-06
        {
            _c.Trigger(0x36);
            Duration = TicksOf(_c.Param(49));
            next = 4;
            Cooldown = 0.2f;
        }
        else
        {
            _c.Trigger(0x35);
            next = 1;
        }
        SlideScale = 0f;
        Drive(0f, GameMath.FromValue_11BFA0(SlideScale, 0));
    }

    // 2026-12-14
    private void Drive(float speed, int turnRate)
    {
        Friction = GameMath.Ps2Mul(Friction, _c.Efficiency);
        _c.SetOverride(CharacterController.ForwardOverride, ref _c.Forward, GameMath.Ps2Mul(speed, SlideScale));
        _c.SetOverride(CharacterController.SideOverride, ref _c.Side, 0f);
        _c.SetTurn(GameMath.Scale_15DE90(SlideScale, turnRate));
    }
}
