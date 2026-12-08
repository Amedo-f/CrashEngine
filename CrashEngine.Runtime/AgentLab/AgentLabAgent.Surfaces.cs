namespace CrashEngine.Runtime.AgentLab;

// Amedo
public sealed partial class AgentLabAgent
{
    // Amedo 2026-12-07
    private int HullCount_1F04B8()
    {
        SyncCollisionOgi();
        return Cell.Collision_10.GetHullCount_1F04B8();
    }

    // Amedo 2026-12-07
    internal ushort HullSurfaceIndex_1F07D8(int part)
    {
        SyncCollisionOgi();
        var collision = Cell.Collision_10;
        return collision.Surfaces_80 is null ? (ushort)0 : collision.HullSurfaceIndex_1F07D8((byte)part);
    }

    private void SetSurface_253058(uint w)
    {
        ushort surface = (ushort)(w & 0xFFFF);
        SyncCollisionOgi(); // Amedo 2026-12-07
        var collision = Cell.Collision_10; // Amedo 2026-12-07
        if ((w & 0x10000) != 0)
        {
            if (collision.Surfaces_80 is not null) collision.SetAllHullSurfaces_1F0638(surface); // Amedo 2026-12-07
            Trace($"surface {surface} on all {collision.GetHullCount_1F04B8()} hull(s)"); // Amedo 2026-12-07
            return;
        }
        int hull = (int)((w >> 17) & 0xFF);
        collision.SetHullOwnSurface_1F0730((byte)hull, surface); // Amedo 2026-12-07
        Trace($"own surface of hull {hull} = {surface} (model data)");
    }
}
