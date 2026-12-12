using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// 2026-12-06
public sealed class TimeClock
{
    public bool Running_00, Restarts_00;
    public uint Time_04, Advance_08;

    // 2026-12-06
    public void Reset_1915D8()
    {
        Advance_08 = 0;
        Running_00 = false;
        Restarts_00 = true;
        Time_04 = 0;
    }

    // 2026-12-06
    public bool Advance_1915F0(uint units)
    {
        if (!Running_00)
        {
            Advance_08 = 0;
            return false;
        }
        if (Restarts_00)
        {
            Time_04 = units;
            Advance_08 = 0;
            Restarts_00 = false;
        }
        else
        {
            Advance_08 = units;
            Time_04 += units;
        }
        return true;
    }
}

// 2026-12-06
public sealed class GameClocks
{
    public const int Count = 8, ObjectClock = 1;
    private const float FixedFrameSeconds_3097C4 = 0f;

    public readonly TimeClock Global_323530 = new();
    public readonly TimeClock[] Clocks_08 = new TimeClock[Count];
    public readonly float[] Speeds_2E6F88 = new float[Count];
    public int FrameTime_04 { get; private set; }
    public float ClockUnitsPerSecond_3097DC { get; }
    public float SecondsPerClockUnit_3097E0 { get; }

    // 2026-12-06
    public GameClocks()
    {
        for (int i = 0; i < Count; i++)
        {
            Clocks_08[i] = new TimeClock();
            Clocks_08[i].Reset_1915D8();
        }
        ClockUnitsPerSecond_3097DC = 9000f;
        SecondsPerClockUnit_3097E0 = GameMath.Ps2Div(1f, ClockUnitsPerSecond_3097DC);
        ResetGlobalClock_191770();
        ResetClockSpeeds_1917A8();
        TimeClocksStart_1917E0();
    }

    // 2026-12-06
    public bool AdvanceBy_191648(float speed, int frameTime, TimeClock clock)
    {
        float seconds = FixedFrameSeconds_3097C4;
        if (seconds <= 0f) seconds = GameMath.Ps2Mul(frameTime, SecondsPerClockUnit_3097E0);
        return clock.Advance_1915F0((uint)GameMath.Trunc(GameMath.Ps2Mul(GameMath.Ps2Mul(seconds, speed), ClockUnitsPerSecond_3097DC)));
    }

    // 2026-12-06
    public void TimeClocksStart_1917E0()
    {
        for (int i = 0; i < Count; i++) Clocks_08[i].Running_00 = true;
    }

    // 2026-12-06
    public void TimeClocksStop_1918A8()
    {
        for (int i = 0; i < Count; i++) Clocks_08[i].Running_00 = false;
    }

    // 2026-12-06
    public void AdvanceClocks_191838()
    {
        int frameTime = FrameTime_04;
        for (int i = 0; i < Count; i++) AdvanceBy_191648(Speeds_2E6F88[i], frameTime, Clocks_08[i]);
    }

    // 2026-12-06
    public void ResetGlobalClock_191770()
    {
        Global_323530.Reset_1915D8();
        Global_323530.Running_00 = true;
    }

    // 2026-12-06
    public bool AdvanceGlobalClock_191808() => AdvanceBy_191648(1f, FrameTime_04, Global_323530);

    // 2026-12-06
    public void ResetClockSpeeds_1917A8()
    {
        for (int i = 0; i < Count; i++) Speeds_2E6F88[i] = 1f;
    }

    // Amedo 2026-12-11
    public const long NtscFieldFifths = 48048, PalFieldFifths = 57600, FifthsPerUnit = 64 * 5;
    private const int StampShift_6C = 6;
    private long _timerFifths;
    private int _stamp_00;

    // Amedo 2026-12-11
    public static long FieldFifths(long ticks) => ticks switch
    {
        150 => NtscFieldFifths,
        180 => PalFieldFifths,
        _ => ticks * FifthsPerUnit,
    };

    // Amedo 2026-12-11
    public void PassTimer(long fifths) => _timerFifths += fifths;

    // Amedo 2026-12-11
    private int GameTimeStamp_191B68() => (int)((_timerFifths / 5) >> StampShift_6C);

    // 2026-12-11
    private void GameTimeSetStamp_1918F0(int stamp)
    {
        if (stamp >= _stamp_00) FrameTime_04 = stamp - _stamp_00;
        _stamp_00 = stamp;
    }

    // 2026-12-11
    public void GameTimeTick_191B10()
    {
        GameTimeSetStamp_1918F0(GameTimeStamp_191B68());
        AdvanceGlobalClock_191808();
        AdvanceClocks_191838();
    }
}
