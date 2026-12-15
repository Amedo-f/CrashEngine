using System.Numerics;

namespace CrashEngine.Runtime.Physics;

// Amedo 2026-09-27
public sealed class TriangleCache
{
    public const uint TerrainMask = 0x50;
    public const int Limit = 0x400;

    private readonly List<int> _indices = new();

    public Vector3 Min { get; private set; }
    public Vector3 Max { get; private set; }
    public float Margin { get; set; } = 1f;
    public uint Mask { get; set; } // 2026-12-13
    public List<CollisionWorld.Triangle> Triangles { get; } = new();
    public CollisionWorld? World { get; private set; } // Amedo 2026-12-12

    public TriangleCache(uint mask = TerrainMask) => Mask = mask;

    // 2026-12-07
    public bool Refresh(CollisionWorld? world, Vector3 min, Vector3 max)
    {
        if (CollisionWorld.BoxInside(min, max, Min, Max)) return false;
        CollisionWorld.GrowBox_1FF8F8(Margin, ref min, ref max);
        Min = min;
        Max = max;
        Triangles.Clear();
        World = world; // Amedo 2026-12-12
        if (world is null) { _indices.Clear(); return true; } // 2026-12-12
        world.BoxQuery(Min, Max, Mask, _indices, Limit);
        foreach (int i in _indices) Triangles.Add(world.TriangleAt(i));
        return true;
    }
}
