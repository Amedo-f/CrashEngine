using CrashEngine.Core;
using CrashEngine.Importer;
using CrashEngine.Runtime.Physics;
using System.Numerics;
using System.Text.Json;
using Twinsanity.TwinsanityInterchange.Implementations.Base;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code;
using TwinConstants = Twinsanity.TwinsanityInterchange.Enumerations.Constants;

namespace CrashLauncher;

// Amedo 2026-12-20
public sealed partial class GameScene
{
    private sealed record ColliderPartRecord(string Kind, float[] Center, float[] Size, float[] Rotation, byte Joint);
    private sealed record ObjectCollisionRecord(ushort ObjectId, List<ColliderPartRecord> Parts);

    private readonly Dictionary<string, Dictionary<ushort, List<ObjectColliders.Part>>> _objectColliders = new(StringComparer.OrdinalIgnoreCase);

    private string ObjectCollisionPath(ChunkSource src) =>
        Path.Combine(ModeDir("ObjectCollision"), string.Join("_", src.Rm2Path.Split(['\\', '/', ':'], StringSplitOptions.RemoveEmptyEntries)) + ".json");

    private Dictionary<ushort, List<ObjectColliders.Part>> ObjectCollisionParts(ChunkSource src)
    {
        if (_objectColliders.TryGetValue(src.Rm2Path, out var map)) return map;
        map = new Dictionary<ushort, List<ObjectColliders.Part>>();
        string path = ObjectCollisionPath(src);
        try
        {
            if (File.Exists(path))
                foreach (var entry in JsonSerializer.Deserialize<List<ObjectCollisionRecord>>(File.ReadAllText(path)) ?? new())
                    map[entry.ObjectId] = entry.Parts.Select(p => new ObjectColliders.Part
                    {
                        Kind = Enum.TryParse<ObjectColliders.Kind>(p.Kind, out var k) ? k : ObjectColliders.Kind.Box,
                        Center = new Vector3(p.Center[0], p.Center[1], p.Center[2]),
                        Size = new Vector3(p.Size[0], p.Size[1], p.Size[2]),
                        Rotation = new Vector3(p.Rotation[0], p.Rotation[1], p.Rotation[2]),
                        Joint = p.Joint,
                    }).ToList();
        }
        catch (Exception ex) { _browser.Log($"Object Collision: could not read {Path.GetFileName(path)} ({ex.Message}); its parts show as the game's."); }
        _objectColliders[src.Rm2Path] = map;
        return map;
    }

    private void WriteObjectCollision(Entity chunkRoot, ChunkSource src)
    {
        var map = ObjectCollisionParts(src);
        var used = AllEntities(chunkRoot).Select(e => e.Get<InstanceData>()).OfType<InstanceData>().Select(d => d.ObjectId).ToHashSet();
        foreach (var id in map.Keys.Where(id => !used.Contains(id)).ToList()) map.Remove(id);
        string path = ObjectCollisionPath(src);
        try
        {
            if (map.Count == 0) { if (File.Exists(path)) File.Delete(path); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            static float[] A(Vector3 v) => [v.X, v.Y, v.Z];
            File.WriteAllText(path, JsonSerializer.Serialize(map.Select(kv => new ObjectCollisionRecord(kv.Key,
                kv.Value.Select(p => new ColliderPartRecord(p.Kind.ToString(), A(p.Center), A(p.Size), A(p.Rotation), p.Joint)).ToList())).ToList()));
        }
        catch (Exception ex) { _browser.Log($"Object Collision: could not write {Path.GetFileName(path)} ({ex.Message})."); }
    }

    private static List<PS2AnyOGI> ObjectOgis(ChunkSource src, ushort objectId)
    {
        var list = new List<PS2AnyOGI>();
        if (src.MeshTables is null) return list;
        foreach (var ogiId in MeshDecoder.GetObjectOgiSlots(src.MeshTables, objectId) ?? new List<ushort>())
            if (ogiId != 0xFFFF && MeshDecoder.GetRawOgi(src.MeshTables, ogiId) is { } ogi && !list.Contains(ogi)) list.Add(ogi);
        return list;
    }

    private static List<Vector3> InstanceModelPoints(Entity e)
    {
        var points = new List<Vector3>();
        if (!Matrix4x4.Invert(e.Transform.World, out var toLocal)) return points;
        void Collect(Entity x)
        {
            if (x.Get<CrashEngine.Importer.MeshRenderer>()?.Mesh is { RaycastPositions: { } pos })
            {
                var m = x.Transform.World * toLocal;
                foreach (var p in pos) points.Add(Vector3.Transform(p, m));
            }
            foreach (var c in x.Children) if (!c.Has<InstanceData>()) Collect(c);
        }
        Collect(e);
        return points;
    }

    private static bool IsGlobalOgi(ChunkSource src, PS2AnyOGI ogi) =>
        src.GlobalRm2?.GetItem<BaseTwinSection>((uint)TwinConstants.LEVEL_CODE_SECTION)?.GetItem<BaseTwinSection>((uint)TwinConstants.CODE_OGIS_SECTION) is { } sec &&
        sec.ContainsItem(ogi.GetID()) && ReferenceEquals(sec.GetItem<PS2AnyOGI>(ogi.GetID()), ogi);

    private bool ApplyObjectCollision(ChunkSource src, ushort objectId, IReadOnlyList<Vector3> model, out string error)
    {
        error = "";
        if (!ObjectCollisionParts(src).TryGetValue(objectId, out var parts)) return true;
        var baked = BakedScales(src).TryGetValue(objectId, out var b) ? b : Vector3.One;
        var hulls = new List<(Twinsanity.TwinsanityInterchange.Common.TwinBoundingBoxBuilder Hull, byte Joint)>();
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i].Kind == ObjectColliders.Kind.Convex && model.Count == 0) { error = $"part {i + 1}: the model's points are not loaded"; return false; }
            foreach (var set in ObjectColliders.PointSets(parts[i], model, baked))
            {
                if (!ObjectColliders.TryBuild(set, out var hull, out var why)) { error = $"part {i + 1} ({parts[i].Kind}): {why}"; return false; }
                hulls.Add((hull.ToBuilder(), parts[i].Joint));
            }
        }
        foreach (var ogi in ObjectOgis(src, objectId))
        {
            ogi.Collisions.Clear();
            ogi.CollisionJointIndices.Clear();
            foreach (var (hull, joint) in hulls)
            {
                ogi.Collisions.Add(hull);
                ogi.CollisionJointIndices.Add(joint);
            }
            OgiHulls.Forget(ogi);
            if (IsGlobalOgi(src, ogi)) src.GlobalRm2Dirty = true;
        }
        return true;
    }

    private void SetObjectCollision(ChunkSource src, ushort objectId, List<ObjectColliders.Part> parts, IReadOnlyList<Vector3> model)
    {
        var map = ObjectCollisionParts(src);
        map.TryGetValue(objectId, out var before);
        map[objectId] = parts;
        if (ApplyObjectCollision(src, objectId, model, out var error)) return;
        if (before is null) map.Remove(objectId); else map[objectId] = before;
        _browser.Log($"Object Collision: not changed, {error}.");
    }

    private static bool TooManyHullPoints(PS2AnyOGI ogi) => ogi.Collisions.Any(h => h.BoundingBoxPoints.Count > ObjectColliders.MostPoints);

    private void RefreshObjectCollision(Entity chunkRoot, ChunkSource src)
    {
        var map = ObjectCollisionParts(src);
        foreach (var e in AllEntities(chunkRoot))
        {
            if (e.Get<InstanceData>() is not { } data || !map.ContainsKey(data.ObjectId)) continue;
            if (!ObjectOgis(src, data.ObjectId).Any(TooManyHullPoints)) continue;
            if (ApplyObjectCollision(src, data.ObjectId, InstanceModelPoints(e), out var error))
                _browser.Log($"Object Collision of {e.Name}: built again within the game's {ObjectColliders.MostPoints} points a part.");
            else _browser.Log($"Object Collision of {e.Name}: {error}.");
        }
    }

    private void CarryObjectCollision(ChunkSource src, ushort fromObjectId, ushort toObjectId, Entity e)
    {
        var map = ObjectCollisionParts(src);
        if (map.TryGetValue(fromObjectId, out var parts))
        {
            map[toObjectId] = parts.Select(p => p.Clone()).ToList();
            if (!ApplyObjectCollision(src, toObjectId, InstanceModelPoints(e), out var error))
                _browser.Log($"Object Collision of {e.Name} after the scale: {error}.");
            return;
        }
        foreach (var ogi in ObjectOgis(src, toObjectId))
        {
            for (int i = 0; i < ogi.Collisions.Count; i++)
                if (ObjectColliders.TryRebuild(ogi.Collisions[i], out var rebuilt)) ogi.Collisions[i] = rebuilt;
                else _browser.Log($"Object Collision of {e.Name}: part {i + 1} of the game's could not be built again after the scale, its faces keep their old planes.");
            OgiHulls.Forget(ogi);
        }
    }
}
