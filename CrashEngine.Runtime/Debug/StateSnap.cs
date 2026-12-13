using System.Globalization;
using System.Numerics;
using CrashEngine.Runtime.AgentLab;

namespace CrashEngine.Runtime.Debug;

// Amedo 2026-12-10
public static class StateSnap
{
    private sealed class Target
    {
        public string Behaviour = "";
        public Vector3 Near;
        public float Radius;
        public Matrix4x4 Place;
    }

    private static readonly Target? Wanted = Load(Environment.GetEnvironmentVariable("CRASHENGINE_STATE_SNAP"));
    private static string? _was;

    // Amedo 2026-12-10
    private static Target? Load(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        var target = new Target();
        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            float F(int i) => float.Parse(parts[i], CultureInfo.InvariantCulture);
            switch (parts[0])
            {
                case "behaviour":
                    target.Behaviour = parts[1];
                    break;
                case "near":
                    target.Near = new Vector3(F(1), F(2), F(3));
                    target.Radius = F(4);
                    break;
                case "matrix":
                    target.Place = new Matrix4x4(F(1), F(2), F(3), 0f, F(4), F(5), F(6), 0f, F(7), F(8), F(9), 0f, F(10), F(11), F(12), 1f);
                    break;
            }
        }

        return target.Behaviour.Length > 0 ? target : null;
    }

    // Amedo 2026-12-10
    public static void Step(AgentLabWorld world)
    {
        if (Wanted is not { } target || world.Player is not { } player) return;
        string? now = player.Behaviour?.Name;
        bool entered = now == target.Behaviour && _was != now;
        _was = now;
        if (!entered || Vector3.Distance(player.GamePosition, target.Near) > target.Radius) return;
        player.GameMatrix = target.Place;
        if (player.OwnCharacter?.Body5 is { } body)
        {
            body.Position = target.Place.Translation;
            body.Momentum = Vector3.Zero;
            body.AngularMomentum = Vector3.Zero;
            body.Flags |= CrashEngine.Runtime.Physics.RigidBody.MomentumDirty;
            Matrix4x4.Invert(body.World, out body.Inverse);
            body.UpdateDerived();
        }

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"[state-snap] {now} at {world.Now:0.000}s -> {target.Place.Translation}"));
    }
}
