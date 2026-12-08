namespace CrashEngine.Runtime.Physics;

// 2026-12-07
public sealed class GameOgi
{
    public MinMaxBox Bounds_20;
    public ConvexHull[] Hulls_84 = [];
    public sbyte[] HullJoints_88 = [];

    public int HullCount_48 => Hulls_84.Length;
}
