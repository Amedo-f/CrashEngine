using CrashEngine.Core;
using System.Numerics;
using TwinVec4 = Twinsanity.TwinsanityInterchange.Common.Vector4;
using PS2AnyCollisionData = Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.PS2AnyCollisionData;
using TwinGroupInformation = Twinsanity.TwinsanityInterchange.Common.Collision.TwinGroupInformation;

namespace CrashLauncher;

public sealed partial class GameScene : Scene
{
    // Amedo 2026-11-22
    private (string Level, PS2AnyCollisionData? Data)? _discCollision;

    // Amedo 2026-11-22
    private PS2AnyCollisionData? DiscCollision()
    {
        if (_discCollision is { } cached && cached.Level == _rm2) return cached.Data;
        PS2AnyCollisionData? data = null;
        try
        {
            string path = _rm2.EndsWith(".rm2", StringComparison.OrdinalIgnoreCase) ? _rm2 : _rm2 + ".rm2";
            using var pkg = CrashEngine.Importer.PackageReader.Open(_extractedRoot);
            using var stream = pkg.OpenByPath(path);
            if (stream is not null)
            {
                var rm2 = new Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2AnyTwinsanityRM2();
                using var reader = new BinaryReader(stream);
                rm2.Read(reader, (int)stream.Length);
                data = rm2.GetItem<PS2AnyCollisionData>((uint)Twinsanity.TwinsanityInterchange.Enumerations.Constants.LEVEL_COLLISION_ITEM);
            }
        }
        catch (Exception ex) { _browser.Log($"Collision: the level's original collision tree could not be read from the disc ({ex.Message})."); }
        _discCollision = (_rm2, data);
        return data;
    }

    // Amedo 2026-11-22
    private bool RebuildLevelCollisionTree(PS2AnyCollisionData coll)
    {
        var rebuilt = DiscCollision() is { } disc ? BuildTriggerTreeKeepingOriginal(coll, disc) : null;
        coll.Triggers.Clear();
        coll.Triggers.AddRange(rebuilt ?? BuildTriggerTree(coll.Groups, coll.Triangles, coll.Vectors));
        return rebuilt is not null;
    }

    // Amedo 2026-11-22
    internal static List<Twinsanity.TwinsanityInterchange.Common.Collision.TwinCollisionTrigger>? BuildTriggerTreeKeepingOriginal(
        PS2AnyCollisionData coll, PS2AnyCollisionData disc)
    {
        int g0 = disc.Groups.Count, n = coll.Groups.Count, a = disc.Triggers.Count;
        if (g0 == 0 || a != 2 * g0 - 1 || g0 > n || disc.Triangles.Count > coll.Triangles.Count) return null;
        for (int i = 0; i < g0; i++)
            if (disc.Groups[i].Offset != coll.Groups[i].Offset || disc.Groups[i].Size != coll.Groups[i].Size) return null;
        foreach (var t in disc.Triggers)
        {
            if (t.MinTriggerIndex >= a || t.MaxTriggerIndex >= a) return null;
            if (t.MinTriggerIndex < 0 && (-t.MinTriggerIndex - 1 >= g0 || t.MaxTriggerIndex != t.MinTriggerIndex)) return null;
        }

        var kept = new Twinsanity.TwinsanityInterchange.Common.Collision.TwinCollisionTrigger[a];
        (Vector3 Min, Vector3 Max) Keep(int idx)
        {
            var t = disc.Triggers[idx];
            var min = new Vector3(t.V1.X, t.V1.Y, t.V1.Z);
            var max = new Vector3(t.V2.X, t.V2.Y, t.V2.Z);
            (Vector3 Min, Vector3 Max) inner;
            if (t.MinTriggerIndex >= 0)
            {
                var l = Keep(t.MinTriggerIndex);
                var r = Keep(t.MaxTriggerIndex);
                inner = (Vector3.Min(l.Min, r.Min), Vector3.Max(l.Max, r.Max));
            }
            else inner = GroupBounds(coll, coll.Groups[-t.MinTriggerIndex - 1]);
            if (inner.Min.X <= inner.Max.X)
            {
                min = Vector3.Min(min, inner.Min);
                max = Vector3.Max(max, inner.Max);
            }
            kept[idx] = new Twinsanity.TwinsanityInterchange.Common.Collision.TwinCollisionTrigger
            {
                MinTriggerIndex = t.MinTriggerIndex, MaxTriggerIndex = t.MaxTriggerIndex,
                V1 = new Twinsanity.TwinsanityInterchange.Common.Vector3(min.X, min.Y, min.Z),
                V2 = new Twinsanity.TwinsanityInterchange.Common.Vector3(max.X, max.Y, max.Z),
            };
            return (min, max);
        }
        var keptBounds = Keep(0);
        if (n == g0) return kept.ToList();

        var added = BuildTriggerTree(coll.Groups.GetRange(g0, n - g0), coll.Triangles, coll.Vectors);
        var addedRoot = added[0];
        var result = new List<Twinsanity.TwinsanityInterchange.Common.Collision.TwinCollisionTrigger>(1 + a + added.Count);
        var top = Vector3.Min(keptBounds.Min, new Vector3(addedRoot.V1.X, addedRoot.V1.Y, addedRoot.V1.Z));
        var bottom = Vector3.Max(keptBounds.Max, new Vector3(addedRoot.V2.X, addedRoot.V2.Y, addedRoot.V2.Z));
        result.Add(new Twinsanity.TwinsanityInterchange.Common.Collision.TwinCollisionTrigger
        {
            MinTriggerIndex = 1, MaxTriggerIndex = 1 + a,
            V1 = new Twinsanity.TwinsanityInterchange.Common.Vector3(top.X, top.Y, top.Z),
            V2 = new Twinsanity.TwinsanityInterchange.Common.Vector3(bottom.X, bottom.Y, bottom.Z),
        });
        foreach (var t in kept)
        {
            if (t.MinTriggerIndex >= 0) { t.MinTriggerIndex += 1; t.MaxTriggerIndex += 1; }
            result.Add(t);
        }
        foreach (var t in added)
        {
            if (t.MinTriggerIndex >= 0) { t.MinTriggerIndex += 1 + a; t.MaxTriggerIndex += 1 + a; }
            else { t.MinTriggerIndex -= g0; t.MaxTriggerIndex -= g0; }
            result.Add(t);
        }
        return result;
    }

    // Amedo 2026-11-22
    private static (Vector3 Min, Vector3 Max) GroupBounds(PS2AnyCollisionData coll, TwinGroupInformation g)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (uint k = g.Offset; k < g.Offset + g.Size && k < coll.Triangles.Count; k++)
        {
            var tr = coll.Triangles[(int)k];
            foreach (var vi in new[] { tr.Vector1Index, tr.Vector2Index, tr.Vector3Index })
            {
                var v = coll.Vectors[vi];
                var p = new Vector3(v.X, v.Y, v.Z);
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
        }
        return (min, max);
    }

    // Amedo 2026-11-22
    internal static List<Twinsanity.TwinsanityInterchange.Common.Collision.TwinCollisionTrigger> BuildTriggerTree(
        List<Twinsanity.TwinsanityInterchange.Common.Collision.TwinGroupInformation> groups,
        List<Twinsanity.TwinsanityInterchange.Common.Collision.TwinCollisionTriangle> tris,
        List<TwinVec4> verts)
    {
        var result = new List<Twinsanity.TwinsanityInterchange.Common.Collision.TwinCollisionTrigger>();
        int n = groups.Count;
        if (n == 0) return result;

        var lo = new Vector3[n];
        var hi = new Vector3[n];
        var centre = new Vector3[n];
        for (int gi = 0; gi < n; gi++)
        {
            var g = groups[gi];
            var a = new Vector3(float.MaxValue);
            var b = new Vector3(float.MinValue);
            for (uint k = g.Offset; k < g.Offset + g.Size; k++)
            {
                var tr = tris[(int)k];
                foreach (var vi in new[] { tr.Vector1Index, tr.Vector2Index, tr.Vector3Index })
                {
                    var v = verts[vi];
                    var p = new Vector3(v.X, v.Y, v.Z);
                    a = Vector3.Min(a, p);
                    b = Vector3.Max(b, p);
                }
            }
            lo[gi] = a;
            hi[gi] = b;
            centre[gi] = g.Size > 0 ? (a + b) * 0.5f : Vector3.Zero;
        }

        var flat = new Twinsanity.TwinsanityInterchange.Common.Collision.TwinCollisionTrigger[2 * n - 1];
        var order = new int[n];
        for (int i = 0; i < n; i++) order[i] = i;
        var key = new float[n];
        int nextId = 0;

        int Build(int start, int count, out Vector3 min, out Vector3 max)
        {
            int id = nextId++;
            var trig = new Twinsanity.TwinsanityInterchange.Common.Collision.TwinCollisionTrigger();
            flat[id] = trig;
            if (count == 1)
            {
                int g = order[start];
                trig.MinTriggerIndex = -(g + 1);
                trig.MaxTriggerIndex = -(g + 1);
                min = lo[g];
                max = hi[g];
            }
            else
            {
                SortByLongestAxis(order, start, count, centre, key);
                int half = count / 2;
                trig.MinTriggerIndex = Build(start, half, out var lMin, out var lMax);
                trig.MaxTriggerIndex = Build(start + half, count - half, out var rMin, out var rMax);
                min = Vector3.Min(lMin, rMin);
                max = Vector3.Max(lMax, rMax);
            }
            trig.V1 = new Twinsanity.TwinsanityInterchange.Common.Vector3(min.X, min.Y, min.Z);
            trig.V2 = new Twinsanity.TwinsanityInterchange.Common.Vector3(max.X, max.Y, max.Z);
            return id;
        }
        Build(0, n, out _, out _);

        result.AddRange(flat);
        return result;
    }

    // Amedo 2026-11-22
    internal const int MaxTrianglesPerGroup = 22;

    // Amedo 2026-11-22
    internal static List<TwinGroupInformation> SplitIntoGroups(PS2AnyCollisionData coll, int start, int count)
    {
        var groups = new List<TwinGroupInformation>();
        if (count <= 0) return groups;
        var tris = coll.Triangles.GetRange(start, count).ToArray();
        var centre = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            var t = tris[i];
            var a = coll.Vectors[t.Vector1Index];
            var b = coll.Vectors[t.Vector2Index];
            var c = coll.Vectors[t.Vector3Index];
            centre[i] = new Vector3(a.X + b.X + c.X, a.Y + b.Y + c.Y, a.Z + b.Z + c.Z) / 3f;
        }
        var order = new int[count];
        for (int i = 0; i < count; i++) order[i] = i;
        var key = new float[count];

        void Split(int s, int n)
        {
            if (n <= MaxTrianglesPerGroup)
            {
                groups.Add(new TwinGroupInformation { Offset = (uint)(start + s), Size = (uint)n });
                return;
            }
            SortByLongestAxis(order, s, n, centre, key);
            int half = n / 2;
            Split(s, half);
            Split(s + half, n - half);
        }
        Split(0, count);

        for (int i = 0; i < count; i++) coll.Triangles[start + i] = tris[order[i]];
        return groups;
    }

    // Amedo 2026-11-22
    private static void SortByLongestAxis(int[] order, int start, int count, Vector3[] centre, float[] key)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (int i = start; i < start + count; i++)
        {
            min = Vector3.Min(min, centre[order[i]]);
            max = Vector3.Max(max, centre[order[i]]);
        }
        var size = max - min;
        int axis = size.X >= size.Y && size.X >= size.Z ? 0 : size.Y >= size.Z ? 1 : 2;
        for (int i = start; i < start + count; i++)
        {
            var c = centre[order[i]];
            key[i] = axis == 0 ? c.X : axis == 1 ? c.Y : c.Z;
        }
        Array.Sort(key, order, start, count);
    }
}
