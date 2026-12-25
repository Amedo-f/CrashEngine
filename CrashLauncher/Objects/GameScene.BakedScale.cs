using CrashEngine.Core;
using CrashEngine.Importer;
using System.Numerics;
using System.Text.Json;

namespace CrashLauncher;

// Amedo 2026-12-20
public sealed partial class GameScene
{
    private sealed record BakedScaleEntry(ushort ObjectId, float X, float Y, float Z);

    private readonly Dictionary<string, Dictionary<ushort, Vector3>> _bakedScales = new(StringComparer.OrdinalIgnoreCase);

    private string BakedScalePath(ChunkSource src) =>
        Path.Combine(ModeDir("BakedScale"), string.Join("_", src.Rm2Path.Split(['\\', '/', ':'], StringSplitOptions.RemoveEmptyEntries)) + ".json");

    private Dictionary<ushort, Vector3> BakedScales(ChunkSource src)
    {
        if (_bakedScales.TryGetValue(src.Rm2Path, out var map)) return map;
        map = new Dictionary<ushort, Vector3>();
        string path = BakedScalePath(src);
        try
        {
            if (File.Exists(path))
                foreach (var entry in JsonSerializer.Deserialize<List<BakedScaleEntry>>(File.ReadAllText(path)) ?? new())
                    map[entry.ObjectId] = new Vector3(entry.X, entry.Y, entry.Z);
        }
        catch (Exception ex) { _browser.Log($"Scale: could not read {Path.GetFileName(path)} ({ex.Message}); sizes show from 1."); }
        _bakedScales[src.Rm2Path] = map;
        return map;
    }

    private Vector3 BakedScaleOf(Entity e) =>
        e.Get<InstanceData>() is { } data && SourceOf(e) is { } src && BakedScales(src).TryGetValue(data.ObjectId, out var baked) ? baked : Vector3.One;

    private void RecordBakedScale(ChunkSource src, ushort fromObjectId, ushort toObjectId, Vector3 scale)
    {
        var map = BakedScales(src);
        map[toObjectId] = (map.TryGetValue(fromObjectId, out var before) ? before : Vector3.One) * scale;
    }

    private void WriteBakedScales(Entity chunkRoot, ChunkSource src)
    {
        var map = BakedScales(src);
        var used = AllEntities(chunkRoot).Select(e => e.Get<InstanceData>()).OfType<InstanceData>().Select(d => d.ObjectId).ToHashSet();
        foreach (var id in map.Keys.Where(id => !used.Contains(id)).ToList()) map.Remove(id);
        string path = BakedScalePath(src);
        try
        {
            if (map.Count == 0) { if (File.Exists(path)) File.Delete(path); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(map.Select(kv => new BakedScaleEntry(kv.Key, kv.Value.X, kv.Value.Y, kv.Value.Z)).ToList()));
        }
        catch (Exception ex) { _browser.Log($"Scale: could not write {Path.GetFileName(path)} ({ex.Message})."); }
    }
}
