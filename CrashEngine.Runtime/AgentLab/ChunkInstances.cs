namespace CrashEngine.Runtime.AgentLab;

// Amedo
public interface IInstanceNodes
{
    void AddNodes_198730(InstanceCell instance);
    void RemoveNodes_198888(InstanceCell instance);
    bool FreeOne_1986A8();
}

// 2026-12-14
public readonly record struct InstanceFilter(uint Components_0, uint FlagsAll_4, uint FlagsNone_8)
{
    // 2026-12-14
    public bool Passes(InstanceCell instance)
    {
        uint flags = instance.Flags_4;
        if ((flags & FlagsAll_4) != FlagsAll_4) return false;
        if ((flags & FlagsNone_8) != 0) return false;
        return (instance.Components_D4 & Components_0) != 0;
    }
}

// 2026-12-14
public sealed class ChunkInstances
{
    public InstanceCell? Sleeping_0;
    public IInstanceNodes? Nodes; // Amedo

    // 2026-12-14
    public int WakeInstance_198A70(InstanceCell instance)
    {
        if ((instance.Flags_4 & 1) != 0) InstanceCell.ListRemove_199938(instance, ref Sleeping_0, true);
        Nodes?.AddNodes_198730(instance);
        return 1;
    }

    // 2026-12-14
    public int SleepInstance_198AD0(InstanceCell instance)
    {
        if ((instance.Flags_4 & 1) != 1) InstanceCell.InstanceListPushFront_1999B0(instance, ref Sleeping_0, true);
        Nodes?.RemoveNodes_198888(instance);
        return 1;
    }

    // 2026-12-14
    public int AddInstance_198B30(InstanceCell instance)
    {
        if ((instance.Flags_4 & 1) != 0) InstanceCell.InstanceListPushFront_1999B0(instance, ref Sleeping_0, true);
        Nodes?.AddNodes_198730(instance);
        return 1;
    }

    // 2026-12-14
    public int RemoveInstance_198B90(InstanceCell instance)
    {
        if ((instance.Flags_4 & 1) != 0) InstanceCell.ListRemove_199938(instance, ref Sleeping_0, true);
        Nodes?.RemoveNodes_198888(instance);
        return 1;
    }

    // 2026-12-14
    public void MakeGlobal_198D78(int way, InstanceCell instance)
    {
        InstanceCell.ListRemove_199938(instance, ref Sleeping_0, true);
        instance.MakeGlobal_198EA0(way);
    }

    // 2026-12-14
    public void MakeGlobalWhere_198DC8(int way, in InstanceFilter filter)
    {
        var instance = Sleeping_0;
        while (Nodes?.FreeOne_1986A8() == true) { }
        while (instance is not null)
        {
            var next = instance.Next_144;
            if (filter.Passes(instance)) MakeGlobal_198D78(way, instance);
            instance = next;
        }
    }
}
