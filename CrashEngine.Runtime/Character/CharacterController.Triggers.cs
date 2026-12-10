using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Character;

// Amedo 2026-09-28
public sealed partial class CharacterController
{
    private const int TriggerBoxPoints = 11;

    public ConvexHull TriggerHull { get; private set; } = ConvexHull.Box(new Vector3(-1f), new Vector3(1f));
    internal readonly List<AgentLab.LayoutTrigger> Triggers_110 = new(); // 2026-12-04

    // Amedo
    private void MakeBoxOfExitPoints_1395A0()
    {
        if (InstanceInt_2619D8?.Invoke(0) == 5) return;
        var toLocal = GameMath.RigidInverse_18E808(_getMatrix()); // 2026-12-10
        var box = default(MinMaxBox); // 2026-12-10
        CollisionWorld.ResetBox_1FF7B8(ref box); // 2026-12-10
        bool found = false;
        for (int exit = 0; exit < TriggerBoxPoints; exit++)
        {
            if (Limbs.ExitPoint_293B70?.Invoke(exit) is not { } updated) continue; // 2026-12-10
            var local = GameMath.Transform_18E4F0(toLocal, new Vector4(updated.M41, updated.M42, updated.M43, updated.M44)); // 2026-12-10
            CollisionWorld.GrowBoxByPoint_1FF678(ref box, local); // 2026-12-10
            found = true;
        }
        if (!found) return; // 2026-12-03
        InstanceBox_1F0168((new Vector3(box.Min.X, box.Min.Y, box.Min.Z), new Vector3(box.Max.X, box.Max.Y, box.Max.Z))); // 2026-12-10
        InstanceHullBounds_1EB158?.Invoke(); // 2026-12-03
    }

    private ConvexHull? _shapeBeforeVehicle; // Amedo 2026-09-29

    private void AltShape_1F0168((Vector3 Min, Vector3 Max)? box)
    {
        if (box is { } b)
        {
            _shapeBeforeVehicle ??= TriggerHull;
            TriggerHull = ConvexHull.Box(b.Min, b.Max);
        }
        else if (_shapeBeforeVehicle is { } saved)
        {
            TriggerHull = saved;
            _shapeBeforeVehicle = null;
        }
    }
}
