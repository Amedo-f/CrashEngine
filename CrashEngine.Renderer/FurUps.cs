using CrashEngine.Core;
using System.Numerics;
using Vertex = CrashEngine.Renderer.GpuMesh.Vertex;

namespace CrashEngine.Renderer;

// Amedo 2026-12-24
public sealed class FurUps
{
    private const float Grid = 10000f, SmallestSquared = 1e-12f, ClearlyOut = 0.35f, BarelyOut = 0.03f, Step = 0.2f;
    private const int MostSteps = 32;

    private Vertex[][]? _parts;
    private uint[][]? _indices, _ups;

    private FurUps(Vertex[][] parts, uint[][] indices) => (_parts, _indices) = (parts, indices);

    public static FurUps? For(IEnumerable<Vertex[]> parts, IEnumerable<uint[]> indices, bool furry)
    {
        if (!FurShells.Supported || !(furry || GpuMesh.KeepVertices)) return null;
        var ups = new FurUps(parts.ToArray(), indices.ToArray());
        if (!GpuMesh.KeepVertices) ups.Weld();
        return ups;
    }

    internal uint[] Of(int part)
    {
        if (_ups is null) Weld();
        return _ups![part];
    }

    private void Weld()
    {
        var parts = _parts!;
        var sides = new Dictionary<(int, int, int), List<Vector3>>(parts.Sum(static p => p.Length) / 4);
        for (int p = 0; p < parts.Length; p++)
        {
            var (verts, indices) = (parts[p], _indices![p]);
            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                ref readonly var a = ref verts[indices[i]];
                ref readonly var b = ref verts[indices[i + 1]];
                ref readonly var c = ref verts[indices[i + 2]];
                var face = Vector3.Cross(b.Position - a.Position, c.Position - a.Position);
                if (GameMath.LengthSquared(face) <= SmallestSquared) continue;
                face = GameMath.Normalize(face);
                if (GameMath.Dot(face, Outward(a) + Outward(b) + Outward(c)) < 0f) face = -face;
                AddSide(sides, a.Position, face);
                AddSide(sides, b.Position, face);
                AddSide(sides, c.Position, face);
            }
        }
        var ups = sides.ToDictionary(static s => s.Key, static s => OutOfAll(s.Value));
        _ups = Array.ConvertAll(parts, part => Array.ConvertAll(part, v =>
        {
            ups.TryGetValue(CornerOf(v.Position), out var up);
            return Pack(up == Vector3.Zero ? Outward(v) : up);
        }));
        _parts = null;
        _indices = null;
    }

    private static void AddSide(Dictionary<(int, int, int), List<Vector3>> sides, Vector3 at, Vector3 face)
    {
        var key = CornerOf(at);
        if (!sides.TryGetValue(key, out var list)) sides[key] = list = new List<Vector3>(6);
        list.Add(face);
    }

    private static Vector3 OutOfAll(List<Vector3> sides)
    {
        var up = Vector3.Zero;
        foreach (var side in sides) up += side;
        for (int i = 0; i < MostSteps; i++)
        {
            if (GameMath.LengthSquared(up) <= SmallestSquared) return Vector3.Zero;
            up = GameMath.Normalize(up);
            float least = Least(up, sides, out var side);
            if (least >= ClearlyOut) return up;
            up += side * Step;
        }
        up = GameMath.Normalize(up);
        return Least(up, sides, out _) >= BarelyOut ? up : Vector3.Zero;
    }

    private static float Least(Vector3 up, List<Vector3> sides, out Vector3 side)
    {
        float least = float.MaxValue;
        side = Vector3.Zero;
        foreach (var s in sides)
        {
            float outward = GameMath.Dot(up, s);
            if (outward < least) (least, side) = (outward, s);
        }
        return least;
    }

    private static (int, int, int) CornerOf(Vector3 p) =>
        ((int)MathF.Round(p.X * Grid), (int)MathF.Round(p.Y * Grid), (int)MathF.Round(p.Z * Grid));

    private static Vector3 Outward(in Vertex v)
    {
        var up = GameMath.LengthSquared(v.SmoothNormal) > SmallestSquared ? v.SmoothNormal : v.Normal;
        if (GameMath.LengthSquared(up) <= SmallestSquared) return Vector3.Zero;
        up = GameMath.Normalize(up);
        return GameMath.Dot(up, v.Normal) < 0f ? -up : up;
    }

    private static uint Pack(Vector3 n)
    {
        float size = MathF.Abs(n.X) + MathF.Abs(n.Y) + MathF.Abs(n.Z);
        if (size <= 0f) return 0;
        float x = n.X / size, y = n.Y / size;
        if (n.Z < 0f) (x, y) = ((1f - MathF.Abs(y)) * (x < 0f ? -1f : 1f), (1f - MathF.Abs(x)) * (y < 0f ? -1f : 1f));
        return (ushort)Snorm(x) | (uint)(ushort)Snorm(y) << 16;
    }

    private static short Snorm(float v) => (short)MathF.Round(Math.Clamp(v, -1f, 1f) * short.MaxValue);
}
