namespace CrashEngine.Runtime.AgentLab;

// 2026-12-07
public sealed class InstanceSearch
{
    public const uint Full = 1, AllWanted = 2;

    public InstanceCell?[] Results_0;
    public ushort Count_4;
    public ushort Most_6;
    public float Distance_8;
    public uint Bits_C;
    public uint WantedFlags_10;
    public uint UnwantedFlags_14;
    public InstanceCell? Skipped_18;
    public InstanceCell? Skipped_1C;
    public InstanceCell? Instance_20;

    public InstanceSearch(InstanceCell?[] results) => Results_0 = results;

    // Amedo 2026-12-07
    public InstanceSearch Start(int most, uint unwanted, uint wanted, bool allWanted)
    {
        Count_4 = 0;
        Most_6 = (ushort)most;
        Distance_8 = InstanceCell.NoHitDistance;
        Bits_C = allWanted ? AllWanted : 0u;
        WantedFlags_10 = wanted;
        UnwantedFlags_14 = unwanted;
        Skipped_18 = null;
        Skipped_1C = null;
        Instance_20 = null;
        return this;
    }

    // 2026-12-07
    public void SkipInQuery_1EFCC8(InstanceCell instance)
    {
        Skipped_18 = instance;
        Skipped_1C = instance.Collision_10.LeftOut_18;
    }

    // 2026-12-07
    public bool QueryTakes_1EA1E8(InstanceCell instance, uint kinds)
    {
        uint flags = instance.Flags_4;
        if ((flags & UnwantedFlags_14) != 0 || (instance.Components_D4 & kinds) == 0) return false;
        if ((Bits_C & AllWanted) != 0) return (flags & WantedFlags_10) == WantedFlags_10;
        return (flags & WantedFlags_10) != 0;
    }

    // 2026-12-07
    public bool QueryAdd_1EFCE8(InstanceCell instance)
    {
        ushort count = Count_4;
        if (!(count < Most_6))
        {
            Bits_C |= Full;
            return false;
        }
        Count_4 = (ushort)(count + 1);
        Results_0[count] = instance;
        return true;
    }

    // 2026-12-07
    public bool Skipped(InstanceCell instance) => ReferenceEquals(Skipped_18, instance) || ReferenceEquals(Skipped_1C, instance);

    // 2026-12-07
    public ushort QueryCellList_1EFE28(InstanceCell? first, uint kinds)
    {
        ushort before = Count_4;
        for (var instance = first; instance is not null; instance = instance.Next_14C)
            if (QueryTakes_1EA1E8(instance, kinds)) QueryAdd_1EFCE8(instance);
        return (ushort)(Count_4 - before);
    }
}
