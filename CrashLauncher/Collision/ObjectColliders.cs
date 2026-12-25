using CrashEngine.Core;
using CrashEngine.Runtime.Physics;
using System.Numerics;
using TwinBoundingBoxBuilder = Twinsanity.TwinsanityInterchange.Common.TwinBoundingBoxBuilder;

namespace CrashLauncher;

// Amedo 2026-12-20
internal static class ObjectColliders
{
    public enum Kind { Box, Sphere, Capsule, Cylinder, Cone, Wedge, Convex }

    public const byte NoJoint = 0xFF;
    public const int MostPoints = 24, MostFaces = 64, MostEdges = 72, MostCorners = 24;
    public const float ThinBox = 0.1f;

    private const int RoundSides = 16;
    private const int DomeSides = 10;
    private static readonly float DomeOut = 2f / (1f + MathF.Cos(MathF.PI / DomeSides) * MathF.Cos(MathF.PI / 8f));
    private const float SamePoint = 1e-3f;

    public sealed class Part
    {
        public Kind Kind;
        public Vector3 Center;
        public Vector3 Size = Vector3.One;
        public Vector3 Rotation;
        public byte Joint = NoJoint;

        public Part Clone() => (Part)MemberwiseClone();
    }

    public static Part Fit(Kind kind, IReadOnlyList<Vector3> model, Vector3 bakedScale)
    {
        var part = new Part { Kind = kind };
        if (model.Count == 0) return part;
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (var p in model) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
        var size = (max - min) / bakedScale;
        var center = (min + max) * 0.5f / bakedScale;
        if (kind is Kind.Box or Kind.Wedge && size.Y < ThinBox * 0.5f)
        {
            center.Y = max.Y / bakedScale.Y - ThinBox * 0.5f;
            size.Y = ThinBox;
        }
        float radius = MathF.Max(size.X, size.Z) * 0.5f;
        part.Center = center;
        part.Size = kind switch
        {
            Kind.Sphere => new Vector3(MathF.Max(radius * 2f, size.Y)),
            Kind.Capsule or Kind.Cylinder or Kind.Cone => new Vector3(radius * 2f, MathF.Max(size.Y, kind == Kind.Capsule ? radius * 2f : 0f), radius * 2f),
            _ => size,
        };
        return part;
    }

    public static List<List<Vector3>> PointSets(Part part, IReadOnlyList<Vector3> model, Vector3 bakedScale)
    {
        if (part.Kind == Kind.Convex) return [WrapPoints(model)];
        var sets = new List<List<Vector3>>();
        var s = part.Size;
        switch (part.Kind)
        {
            case Kind.Box:
                sets.Add(Enumerable.Range(0, 8).Select(i => new Vector3((i & 1) - 0.5f, ((i >> 1) & 1) - 0.5f, ((i >> 2) & 1) - 0.5f) * s).ToList());
                break;
            case Kind.Wedge:
                sets.Add(new[] { -0.5f, 0.5f }.SelectMany(x => new[] { new Vector3(x, -0.5f, -0.5f), new Vector3(x, -0.5f, 0.5f), new Vector3(x, 0.5f, -0.5f) }).Select(p => p * s).ToList());
                break;
            case Kind.Cylinder:
                for (int half = 0; half < 2; half++)
                {
                    var set = new List<Vector3>();
                    Ring(set, RoundSides, -0.5f * s.Y, s.X * 0.5f, s.Z * 0.5f, half * RoundSides / 2, RoundSides / 2 + 1);
                    Ring(set, RoundSides, 0.5f * s.Y, s.X * 0.5f, s.Z * 0.5f, half * RoundSides / 2, RoundSides / 2 + 1);
                    sets.Add(set);
                }
                break;
            case Kind.Cone:
            {
                var set = new List<Vector3>();
                Ring(set, RoundSides, -0.5f * s.Y, s.X * 0.5f, s.Z * 0.5f, 0, RoundSides);
                set.Add(new Vector3(0f, 0.5f * s.Y, 0f));
                sets.Add(set);
                break;
            }
            case Kind.Sphere:
                sets.Add(Dome(0f, 0.5f * s.X, 0.5f * s.Y, 0.5f * s.Z, 1f));
                sets.Add(Dome(0f, 0.5f * s.X, 0.5f * s.Y, 0.5f * s.Z, -1f));
                break;
            case Kind.Capsule:
            {
                float r = s.X * 0.5f;
                float half = MathF.Max(s.Y * 0.5f - r, 0f);
                sets.Add(Dome(half, r, r, r, 1f));
                sets.Add(Dome(-half, r, r, r, -1f));
                if (half > SamePoint)
                {
                    var middle = new List<Vector3>();
                    Ring(middle, DomeSides, -half, DomeOut * r, DomeOut * r, 0, DomeSides);
                    Ring(middle, DomeSides, half, DomeOut * r, DomeOut * r, 0, DomeSides);
                    sets.Add(middle);
                }
                break;
            }
        }
        var turn = Quaternion.CreateFromYawPitchRoll(part.Rotation.Y * MathF.PI / 180f, part.Rotation.X * MathF.PI / 180f, part.Rotation.Z * MathF.PI / 180f);
        return sets.Select(set => set.Select(p => (Vector3.Transform(p, turn) + part.Center) * bakedScale).ToList()).ToList();
    }

    private static List<Vector3> Dome(float baseY, float rx, float ry, float rz, float up)
    {
        var set = new List<Vector3>();
        float c = MathF.Cos(MathF.PI / 4f);
        Ring(set, DomeSides, baseY, DomeOut * rx, DomeOut * rz, 0, DomeSides);
        Ring(set, DomeSides, baseY + up * DomeOut * ry * c, DomeOut * rx * c, DomeOut * rz * c, 0, DomeSides);
        set.Add(new Vector3(0f, baseY + up * ry, 0f));
        return set;
    }

    private static void Ring(List<Vector3> into, int sides, float y, float rx, float rz, int first, int count)
    {
        for (int i = first; i < first + count; i++)
        {
            float a = MathF.Tau * i / sides;
            into.Add(new Vector3(rx * MathF.Cos(a), y, rz * MathF.Sin(a)));
        }
    }

    private static List<Vector3> WrapPoints(IReadOnlyList<Vector3> model)
    {
        var found = new List<Vector3>();
        if (model.Count == 0) return found;
        var dirs = new List<(double X, double Y, double Z)>();
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                    if (Math.Abs(x) + Math.Abs(y) + Math.Abs(z) is 1 or 3)
                    {
                        double len = Math.Sqrt(x * x + y * y + z * z);
                        dirs.Add((x / len, y / len, z / len));
                    }
        var reach = dirs.Select(d => model.Max(p => d.X * p.X + d.Y * p.Y + d.Z * p.Z)).ToArray();
        double slack = 1e-5 * Math.Max(reach.Max(v => Math.Abs(v)), 1.0);
        for (int a = 0; a < dirs.Count; a++)
            for (int b = a + 1; b < dirs.Count; b++)
                for (int c = b + 1; c < dirs.Count; c++)
                {
                    var (p, q, r) = (dirs[a], dirs[b], dirs[c]);
                    double det = p.X * (q.Y * r.Z - q.Z * r.Y) - p.Y * (q.X * r.Z - q.Z * r.X) + p.Z * (q.X * r.Y - q.Y * r.X);
                    if (Math.Abs(det) < 1e-9) continue;
                    double x = (reach[a] * (q.Y * r.Z - q.Z * r.Y) - p.Y * (reach[b] * r.Z - q.Z * reach[c]) + p.Z * (reach[b] * r.Y - q.Y * reach[c])) / det;
                    double y = (p.X * (reach[b] * r.Z - q.Z * reach[c]) - reach[a] * (q.X * r.Z - q.Z * r.X) + p.Z * (q.X * reach[c] - reach[b] * r.X)) / det;
                    double z = (p.X * (q.Y * reach[c] - reach[b] * r.Y) - p.Y * (q.X * reach[c] - reach[b] * r.X) + reach[a] * (q.X * r.Y - q.Y * r.X)) / det;
                    bool inside = true;
                    for (int k = 0; k < dirs.Count && inside; k++)
                        inside = dirs[k].X * x + dirs[k].Y * y + dirs[k].Z * z <= reach[k] + slack;
                    if (inside) found.Add(new Vector3((float)x, (float)y, (float)z));
                }
        return found;
    }

    public static bool TryBuild(IReadOnlyList<Vector3> input, out ConvexHull hull, out string error)
    {
        hull = null!;
        var pts = new List<Vector3>();
        foreach (var p in input)
            if (!pts.Any(q => GameMath.Length(q - p) < SamePoint)) pts.Add(p);
        if (pts.Count < 3) { error = "it needs 3 points or more (the shape is too small)"; return false; }

        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (var p in pts) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
        float extent = MathF.Max(GameMath.Length(max - min), 1e-3f);
        float onPlane = MathF.Max(1e-4f, 1e-5f * extent);

        var faces = new List<(Vector3 Normal, float D, List<int> Corners)>();
        for (int i = 0; i < pts.Count; i++)
            for (int j = i + 1; j < pts.Count; j++)
                for (int k = j + 1; k < pts.Count; k++)
                {
                    var n = Vector3.Cross(pts[j] - pts[i], pts[k] - pts[i]);
                    float len = GameMath.Length(n);
                    if (len < 1e-7f * extent * extent) continue;
                    n /= len;
                    float d = -GameMath.Dot(n, pts[i]);
                    bool front = false, behind = false;
                    foreach (var p in pts)
                    {
                        float side = GameMath.Dot(n, p) + d;
                        if (side > onPlane) front = true;
                        if (side < -onPlane) behind = true;
                        if (front && behind) break;
                    }
                    if (front && behind) continue;
                    if (front) { n = -n; d = -d; }
                    if (faces.Any(f => GameMath.Dot(f.Normal, n) > 1f - 1e-5f && MathF.Abs(f.D - d) < onPlane)) continue;
                    var on = Enumerable.Range(0, pts.Count).Where(a => MathF.Abs(GameMath.Dot(n, pts[a]) + d) <= onPlane).ToList();
                    faces.Add((n, d, Outline(pts, on, n, onPlane)));
                }
        faces.RemoveAll(f => f.Corners.Count < 3);

        var used = faces.SelectMany(f => f.Corners).Distinct().ToList();
        int edges = faces.Sum(f => f.Corners.Count) / 2;
        if (used.Count > MostPoints || faces.Count > MostFaces || edges > MostEdges || faces.Any(f => f.Corners.Count > MostCorners))
        {
            error = $"too detailed for the game: {used.Count} points, {faces.Count} faces, {edges} edges (the most is {MostPoints}, {MostFaces}, {MostEdges})";
            return false;
        }

        var builder = new HullBuilder();
        builder.Begin_1FFF00();
        var index = new Dictionary<int, byte>();
        foreach (var a in used) index[a] = builder.AddPoint_1FFF80(new Vector4(pts[a], 1f));
        builder.EndPoints_1FFF20();
        foreach (var f in faces) builder.AddFace_2000B8(f.Corners.Select(a => index[a]).ToArray());
        if (!builder.Finish_1FFF28(out hull)) { error = "the game's hull builder refused it (a face with points on both sides)"; return false; }
        error = "";
        return true;
    }

    private static List<int> Outline(List<Vector3> pts, List<int> on, Vector3 normal, float onLine)
    {
        var c = Vector3.Zero;
        foreach (var a in on) c += pts[a];
        c /= on.Count;
        var u = GameMath.Normalize(pts[on.OrderByDescending(a => GameMath.Length(pts[a] - c)).First()] - c);
        var v = Vector3.Cross(normal, u);
        var flat = on.Select(a => (Index: a, P: new Vector2(GameMath.Dot(pts[a] - c, u), GameMath.Dot(pts[a] - c, v))))
                     .OrderBy(q => q.P.X).ThenBy(q => q.P.Y).ToList();
        static float Turn(Vector2 o, Vector2 a, Vector2 b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
        var hullIdx = new List<(int Index, Vector2 P)>();
        foreach (var pass in new[] { flat, Enumerable.Reverse(flat).ToList() })
        {
            int start = hullIdx.Count;
            foreach (var q in pass)
            {
                while (hullIdx.Count >= start + 2 && Turn(hullIdx[^2].P, hullIdx[^1].P, q.P) <= onLine * onLine) hullIdx.RemoveAt(hullIdx.Count - 1);
                hullIdx.Add(q);
            }
            hullIdx.RemoveAt(hullIdx.Count - 1);
        }
        return hullIdx.Select(q => q.Index).ToList();
    }

    public static bool TryRebuild(TwinBoundingBoxBuilder from, out TwinBoundingBoxBuilder rebuilt)
    {
        rebuilt = from;
        var builder = new HullBuilder();
        builder.Begin_1FFF00();
        var index = from.BoundingBoxPoints.Select(p => builder.AddPoint_1FFF80(new Vector4(p.X, p.Y, p.Z, 1f))).ToArray();
        builder.EndPoints_1FFF20();
        foreach (byte start in from.UnkBytes1)
        {
            if (start >= from.UnkBytes2.Count) return false;
            int n = from.UnkBytes2[start];
            if (start + n >= from.UnkBytes2.Count) return false;
            builder.AddFace_2000B8(Enumerable.Range(start + 1, n).Select(k => index[from.UnkBytes2[k]]).ToArray());
        }
        if (!builder.Finish_1FFF28(out var hull)) return false;
        rebuilt = hull.ToBuilder();
        return true;
    }
}
