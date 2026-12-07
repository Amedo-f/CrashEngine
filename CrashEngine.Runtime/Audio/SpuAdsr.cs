namespace CrashEngine.Runtime.Audio;

// Amedo 2026-12-03
internal struct SpuAdsr
{
    public const int Stopped = 0, Attack = 1, Decay = 2, Sustain = 3, Release = 4;

    public int Adsr1, Adsr2;
    public int Phase;
    public int Level;
    private int _counter;

    public static (int Adsr1, int Adsr2) FromCommand39(int word) => (((word & 0xFF) << 8) | 0xFF, (word >> 8) | 0x1FC0);

    public void KeyOn(int adsr1, int adsr2)
    {
        Adsr1 = adsr1;
        Adsr2 = adsr2;
        Phase = Attack;
        Level = 0;
        _counter = 0;
    }

    public bool Step()
    {
        bool decr, exp;
        int shift, step, target;
        switch (Phase)
        {
            case Attack:
                decr = false;
                exp = (Adsr1 & 0x8000) != 0;
                shift = (Adsr1 >> 10) & 0x1F;
                step = 7 - ((Adsr1 >> 8) & 3);
                target = 0x7FFF;
                break;
            case Decay:
                decr = true;
                exp = true;
                shift = (Adsr1 >> 4) & 0xF;
                step = -8;
                target = ((Adsr1 & 0xF) + 1) << 11;
                break;
            case Sustain:
                decr = (Adsr2 & 0x4000) != 0;
                exp = (Adsr2 & 0x8000) != 0;
                shift = (Adsr2 >> 8) & 0x1F;
                step = 7 - ((Adsr2 >> 6) & 3);
                if (decr) step = ~step;
                target = 0;
                break;
            case Release:
                decr = true;
                exp = (Adsr2 & 0x20) != 0;
                shift = Adsr2 & 0x1F;
                step = -8;
                target = 0;
                break;
            default:
                return false;
        }
        int counterInc = 0x8000 >> Math.Max(0, shift - 11);
        int levelInc = step << Math.Max(0, 11 - shift);
        if (exp)
        {
            if (!decr && Level > 0x6000) counterInc >>= 2;
            if (decr) levelInc = (short)((levelInc * Level) >> 15);
        }
        _counter += Math.Max(1, counterInc);
        if (_counter >= 0x8000)
        {
            _counter = 0;
            Level = Math.Clamp(Level + levelInc, 0, 0x7FFF);
        }
        if (Phase == Sustain) return Level != 0;
        if ((!decr && Level >= target) || (decr && Level <= target)) Phase++;
        return Phase <= Release;
    }
}
