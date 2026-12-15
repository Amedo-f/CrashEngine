using CrashEngine.Core;
using CrashEngine.Runtime.Character;

namespace CrashEngine.Runtime.Game;

// Amedo
public sealed class ButtonBindings
{
    public const uint CountMask = 0xF, HasModifier = 0x10, NeedsModifier = 0x20;

    // Amedo
    public sealed class Digital
    {
        public readonly byte[] Buttons_00 = new byte[4];
        public uint Word_04;

        public int Count => (int)(Word_04 & CountMask);
        public int Modifier => (int)((Word_04 >> 6) & 0xFF);
    }

    // Amedo
    public sealed class Analog
    {
        public readonly byte[] Buttons_00 = new byte[4]; // 2026-12-14
        public uint Word_04;
        public float DeadZone_08, Scale_0C; // 2026-12-14

        public int Count => (int)(Word_04 & CountMask); // 2026-12-14
        public int Modifier => (int)((Word_04 >> 6) & 0xFF); // 2026-12-14
    }

    public readonly Digital[] Digital_04;
    public readonly Analog[] Analog_08;

    // Amedo
    public ButtonBindings(int analog, int digital)
    {
        Digital_04 = new Digital[digital];
        for (int i = 0; i < digital; i++) Digital_04[i] = new Digital();
        Analog_08 = new Analog[analog];
        for (int i = 0; i < analog; i++) Analog_08[i] = new Analog();
        Clear_2B3A78();
    }

    // Amedo
    public void Clear_2B3A78()
    {
        foreach (var d in Digital_04) d.Word_04 &= ~CountMask;
        foreach (var a in Analog_08) a.Word_04 &= ~CountMask;
    }

    // Amedo
    public void SetDigitalBind_2B3B00(int index, int button)
    {
        var d = Digital_04[index];
        int n = d.Count;
        d.Word_04 = (d.Word_04 & ~HasModifier & ~CountMask) | (((uint)n + 1) & CountMask);
        d.Buttons_00[n] = (byte)button;
    }

    // 2026-12-14
    public void AddAxis_2B3B58(float deadZone, int axis, int padAxis)
    {
        var a = Analog_08[axis];
        int n = a.Count;
        a.Word_04 = (a.Word_04 & ~HasModifier & ~CountMask) | (((uint)n + 1) & CountMask);
        a.Buttons_00[n] = (byte)padAxis;
        a.DeadZone_08 = deadZone;
        a.Scale_0C = GameMath.Ps2Div(1f, GameMath.Ps2Sub(1f, deadZone));
    }

    // Amedo
    public bool Has_2B2FE8(CharacterPad pad, int index, bool edge)
    {
        var d = Digital_04[index];
        bool found = false;
        for (int i = 0; i < d.Count; i++)
            if (pad.GetButtonState_2B3548(d.Buttons_00[i], edge))
            {
                found = true;
                break;
            }
        uint word = d.Word_04;
        if ((word & HasModifier) == 0) return found;
        bool held = AnyHeld(Digital_04[d.Modifier], pad.Buttons_00); // 2026-12-14
        if (!found) return false;
        return (word & NeedsModifier) != 0 ? held : !held;
    }

    // 2026-12-14
    public float Pressure_2B3128(CharacterPad pad, int action)
    {
        var d = Digital_04[action];
        float value = 0f;
        for (int i = 0; i < d.Count; i++)
        {
            float pressure = pad.GetButtonPressure_2B19D0(d.Buttons_00[i]);
            if (!(MathF.Abs(pressure) <= 5e-5f) && MathF.Abs(value) <= 5e-5f) value = pressure;
        }
        return WithModifier(d.Word_04, pad, value);
    }

    // 2026-12-14
    public float AxisValue_2B32C0(CharacterPad pad, int axis)
    {
        var a = Analog_08[axis];
        float deadZone = a.DeadZone_08, scale = a.Scale_0C, value = 0f;
        for (int i = 0; i < a.Count; i++)
        {
            float raw = pad.GetPadAxis_2B1F50(a.Buttons_00[i]);
            float past = 0f;
            if (raw < 0f)
            {
                if (raw < -deadZone) past = GameMath.Ps2Mul(GameMath.Ps2Add(raw, deadZone), scale);
            }
            else if (deadZone < raw) past = GameMath.Ps2Mul(GameMath.Ps2Sub(raw, deadZone), scale);
            if (!(MathF.Abs(past) <= 5e-5f) && MathF.Abs(value) <= 5e-5f) value = past;
        }
        return WithModifier(a.Word_04, pad, value);
    }

    // 2026-12-14
    private float WithModifier(uint word, CharacterPad pad, float value)
    {
        if ((word & HasModifier) == 0) return value;
        bool held = AnyHeld(Digital_04[(int)((word >> 6) & 0xFF)], pad.Buttons_00);
        if ((word & NeedsModifier) != 0) return held ? value : 0f;
        return held ? 0f : value;
    }

    // 2026-12-14
    private static bool AnyHeld(Digital d, uint buttons)
    {
        for (int i = 0; i < d.Count; i++)
            if ((buttons & (1u << d.Buttons_00[i])) != 0) return true;
        return false;
    }
}
