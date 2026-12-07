namespace CrashEngine.Runtime.AgentLab;

// 2026-12-03
public sealed partial class AgentLabAgent
{
    private static readonly float CountedNone = BitConverter.Int32BitsToSingle(0x358637BD);

    private float _countedValue174;

    // 2026-12-03
    private void SetCountedValue_11FA08(float value)
    {
        float old = _countedValue174;
        _countedValue174 = 1f < value ? 1f : value;
        if (old < CountedNone) World.CountedInstances_309D5C++;
    }

    // 2026-12-03
    private void ClearCountedValue_11FA60()
    {
        float old = _countedValue174;
        _countedValue174 = 0f;
        if (!(_countedValue174 < old)) return;
        World.CountedInstances_309D5C--;
        if (World.CountedInstances_309D5C < 0) World.CountedInstances_309D5C = 0;
    }
}
