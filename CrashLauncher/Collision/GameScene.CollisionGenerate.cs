using CrashEngine.Core;
using CrashEngine.Importer;
using System.Numerics;
using TwinConstants = Twinsanity.TwinsanityInterchange.Enumerations.Constants;
using PS2AnyCollisionData = Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.PS2AnyCollisionData;

namespace CrashLauncher;

public sealed partial class GameScene : Scene
{
    private List<Entity> CollectSelectedCollisionTiles(Func<Entity, bool> isTile)
    {
        static bool UnderLinkedScenery(Entity e)
        {
            for (var p = e; p is not null; p = p.Parent)
                if (p.Name == "LinkedScenery") return true;
            return false;
        }

        var tiles = new List<Entity>();
        void Collect(Entity e)
        {
            if (UnderLinkedScenery(e)) return;
            if (isTile(e)) tiles.Add(e);
            foreach (var c in e.Children) Collect(c);
        }
        foreach (var sel in _selectedSet) Collect(sel);
        return tiles.Distinct().ToList();
    }

    private void SpawnCollisionBoxesMatchingScenery()
    {
        var tiles = CollectSelectedCollisionTiles(IsStaticGeometryEntity);
        if (tiles.Count == 0) { _browser.Log("Collision Box (match bounds): no Scenery tile or Object instance selected."); return; }

        int made = 0;
        Entity? lastEntity = null;
        foreach (var tile in tiles)
        {
            if (!TryGetWorldAABB(tile, out var min, out var max)) continue;
            var size = max - min;
            if (size.X <= 0f || size.Y <= 0f || size.Z <= 0f) continue;

            var center = (min + max) * 0.5f;

            _cubeCount++;
            Entity entity = new Entity($"CollisionBox_{_cubeCount}");
            var marker = new CollisionBoxMarker();
            DirectCubeRenderer directCubeRenderer = entity.Add(new DirectCubeRenderer
            {
                Mesh = BuildCollisionBoxMesh(Engine.Instance.GL, marker.Corners),
                Color = CollisionDebugColor,
                OwnsMesh = true
            });
            directCubeRenderer.Mat.AlphaBlend = true;

            tile.AddChild(entity);

            var desiredWorld = Matrix4x4.CreateScale(size.X * 0.5f, size.Y * 0.5f, size.Z * 0.5f)
                              * Matrix4x4.CreateTranslation(center.X, min.Y, center.Z);
            var parentWorld = tile.Transform.World;
            if (Matrix4x4.Invert(parentWorld, out var parentInv) &&
                Matrix4x4.Decompose(desiredWorld * parentInv, out var scl, out var rot, out var pos))
            {
                entity.Transform.Scale    = scl;
                entity.Transform.Rotation = rot;
                entity.Transform.Position = pos;
            }
            else
            {
                entity.Transform.LocalMatrix = desiredWorld * (Matrix4x4.Invert(parentWorld, out var pinv2) ? pinv2 : Matrix4x4.Identity);
            }

            _cubes.Add(new CubeEntry(entity, $"Collision Box {_cubeCount} (matches {tile.Name})", directCubeRenderer));
            entity.Add(marker);
            made++;
            lastEntity = entity;
        }

        if (made > 0)
        {
            _browser.Log($"Collision Box (match bounds): created {made} box(es), nested under their object(s). " +
                         "Move/resize freely; Save Chunk to write it into the real collision data.");
            if (tiles.Count == 1 && lastEntity is not null) SelectClicked(lastEntity, additive: false);
        }
        else
        {
            _browser.Log("Collision Box (match bounds): selected object(s) had no measurable mesh bounds.");
        }
    }

    private void GenerateMeshCollision()
    {
        var chunkRoot = Roots.FirstOrDefault(r => r.Has<ChunkSource>());
        var rm2 = chunkRoot?.Get<ChunkSource>()?.Rm2;
        if (rm2 is null) { _browser.Log("Generate Mesh Collision: no loaded chunk."); return; }

        var coll = rm2.GetItem<PS2AnyCollisionData>((uint)TwinConstants.LEVEL_COLLISION_ITEM);
        if (coll is null) { _browser.Log("Generate Mesh Collision: this level has no collision data."); return; }

        var tiles = CollectSelectedCollisionTiles(e => e.Get<CrashEngine.Importer.MeshRenderer>() is not null);
        if (tiles.Count == 0)
        {
            _browser.Log("Generate Mesh Collision: select one or more Scenery tiles or Object " +
                          "instances first — this only ever looks at (and touches) what's " +
                          "selected, never anything else in the level.");
            return;
        }

        static Entity? OwningSceneryTile(Entity e)
        {
            for (var p = e; p is not null; p = p.Parent)
                if (p.Has<CrashEngine.Importer.SceneryTile>()) return p;
            return null;
        }
        var tileClaimedOldCollision = new HashSet<Entity>();

        if (_collisionTileMap is null || _collisionTileMap.Count != coll.Triangles.Count)
            BuildCollisionTileMap(chunkRoot!);

        int defaultSurfaceIndex = DefaultCollisionSurfaceIndex(chunkRoot!, rm2);

        float MergeQuantum = MathF.Max(MinCollisionMergeDistance, _genCollSimplify); // Amedo 2026-11-22
        bool simplify = MergeQuantum > MinCollisionMergeDistance; // Amedo 2026-11-22
        var skipWords = _genCollSkipNames.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries); // Amedo 2026-11-22
        int seeThroughCount = 0, namedCount = 0, sourceTriangles = 0, keptTriangles = 0, keptVertices = 0; // Amedo 2026-11-22

        int madeCount = 0, emptyCount = 0, skippedCount = 0;
        var newSelection = new List<Entity>();

        foreach (var tile in tiles)
        {
            if (_genCollSkipSeeThrough && IsSeeThrough(tile)) { seeThroughCount++; continue; } // Amedo 2026-11-22
            if (skipWords.Any(w => tile.Name.Contains(w, StringComparison.OrdinalIgnoreCase))) { namedCount++; continue; } // Amedo 2026-11-22
            if (!Matrix4x4.Invert(tile.Transform.World, out var invTileWorld))
            {
                _browser.Log($"Generate Mesh Collision: \"{tile.Name}\" has a non-invertible transform — skipped.");
                skippedCount++;
                continue;
            }

            var owningTile = OwningSceneryTile(tile);
            var votes = new Dictionary<int, int>();
            var ownedTriIndices = new List<int>();
            if (_collisionTileMap is not null && owningTile is not null && tileClaimedOldCollision.Add(owningTile))
            {
                for (int i = 0; i < _collisionTileMap.Count && i < coll.Triangles.Count; i++)
                {
                    if (_collisionTileMap[i] != owningTile) continue;
                    var s = coll.Triangles[i].SurfaceIndex;
                    votes[s] = votes.TryGetValue(s, out var c) ? c + 1 : 1;
                    ownedTriIndices.Add(i);
                }
            }
            int surfaceIndex = _genCollSurfaceOverride >= 0
                ? _genCollSurfaceOverride
                : (votes.Count > 0 ? votes.OrderByDescending(kv => kv.Value).First().Key : defaultSurfaceIndex);

            var localVerts  = new List<Vector3>();
            var localTris   = new List<(int, int, int)>();
            var vertexByPos = new Dictionary<(long, long, long), int>();
            var vertexSums = new List<(Vector3 Sum, int Count)>(); // Amedo 2026-11-22
            bool overflowed = false;

            int GetOrAddVertex(Vector3 p)
            {
                var key = ((long)MathF.Round(p.X / MergeQuantum), (long)MathF.Round(p.Y / MergeQuantum), (long)MathF.Round(p.Z / MergeQuantum));
                if (vertexByPos.TryGetValue(key, out var existing))
                {
                    if (simplify) vertexSums[existing] = (vertexSums[existing].Sum + p, vertexSums[existing].Count + 1); // Amedo 2026-11-22
                    return existing;
                }
                int idx = localVerts.Count;
                localVerts.Add(p);
                if (simplify) vertexSums.Add((p, 1)); // Amedo 2026-11-22
                vertexByPos[key] = idx;
                return idx;
            }

            void CollectFromEntity(Entity e)
            {
                var mr = e.Get<CrashEngine.Importer.MeshRenderer>();
                if (mr?.Mesh is { RaycastPositions: { } pos, RaycastIndices: { } idx } && idx.Length >= 3)
                {
                    var localToTile = e.Transform.World * invTileWorld;
                    for (int t = 0; t + 2 < idx.Length; t += 3)
                    {
                        if (overflowed) break;
                        if (localVerts.Count >= MaxCollisionVertices - 1) { overflowed = true; break; } // Amedo 2026-11-22
                        var a = Vector3.Transform(pos[(int)idx[t]],     localToTile);
                        var b = Vector3.Transform(pos[(int)idx[t + 1]], localToTile);
                        var c = Vector3.Transform(pos[(int)idx[t + 2]], localToTile);
                        sourceTriangles++; // Amedo 2026-11-22
                        int ia = GetOrAddVertex(a), ib = GetOrAddVertex(b), ic = GetOrAddVertex(c);
                        if (ia == ib || ib == ic || ia == ic) continue;
                        localTris.Add((ia, ib, ic));
                    }
                }
            }
            CollectFromEntity(tile);

            if (overflowed)
            {
                _browser.Log($"Generate Mesh Collision: \"{tile.Name}\" aborted at {localVerts.Count:N0} unique " +
                              "vertices — needs more than the PS2 format's 18-bit collision index field can " +
                              "hold (262,143 max), even after merging duplicate vertex positions. Skipped.");
                skippedCount++;
                continue;
            }
            if (simplify) SimplifyCollisionMesh(localVerts, localTris, vertexSums); // Amedo 2026-11-22
            if (localTris.Count == 0) { emptyCount++; continue; }
            keptTriangles += localTris.Count; // Amedo 2026-11-22
            keptVertices += localVerts.Count; // Amedo 2026-11-22

            var markerEntity = new Entity($"{tile.Name}_collision");
            var marker = new GeneratedCollisionMarker { SurfaceIndex = surfaceIndex, DegenerateOnFirstSync = ownedTriIndices };
            marker.LocalVertices.AddRange(localVerts);
            marker.LocalTriangles.AddRange(localTris);

            var directCubeRenderer = markerEntity.Add(new DirectCubeRenderer
            {
                Mesh = BuildMeshFromTopology(Engine.Instance.GL, localVerts, localTris),
                Color = CollisionDebugColor,
                OwnsMesh = true,
            });
            directCubeRenderer.Mat.AlphaBlend = true;

            tile.AddChild(markerEntity);
            markerEntity.Add(marker);

            _cubeCount++;
            _cubes.Add(new CubeEntry(markerEntity, $"Generated Collision {_cubeCount} ({tile.Name})", directCubeRenderer));
            newSelection.Add(markerEntity);
            madeCount++;
        }

        if (seeThroughCount > 0 || namedCount > 0) // Amedo 2026-11-22
            _browser.Log($"Generate Mesh Collision: skipped {seeThroughCount} see-through part(s) and {namedCount} part(s) named like \"{_genCollSkipNames}\".");
        if (keptTriangles > 0) // Amedo 2026-11-22
            _browser.Log($"Generate Mesh Collision: {keptTriangles:N0} collision triangle(s) from {sourceTriangles:N0} model triangle(s)" +
                         (simplify ? $" (simplified, vertices merged within {MergeQuantum:0.###})." : "."));
        WarnIfLargeGeneratedCollision(keptTriangles, "just generated"); // Amedo 2026-11-22
        if (coll.Vectors.Count + keptVertices > MaxCollisionVertices) // Amedo 2026-11-22
            _browser.Log($"Collision warning: the level has {coll.Vectors.Count:N0} collision vertices and this adds {keptVertices:N0}, over the {MaxCollisionVertices:N0} " +
                         "the game's format can number. Save Chunk will leave out the shapes that do not fit. Raise Simplify or generate fewer parts.");

        if (madeCount == 0)
        {
            _browser.Log(emptyCount > 0
                ? $"Generate Mesh Collision: no mesh geometry found on the {tiles.Count} selected tile(s) — nothing generated."
                : "Generate Mesh Collision: nothing generated.");
            return;
        }

        _browser.Log($"Generate Mesh Collision: created {madeCount} live collision shape(s), nested under " +
                      "their object(s) — move/reposition freely, Save Chunk bakes them into the real " +
                      "collision data (and degenerates whatever old collision they replace at that point, " +
                      "not now)." +
                      (emptyCount > 0 ? $" {emptyCount} selected tile(s) had no mesh geometry, skipped." : "") +
                      (skippedCount > 0 ? $" {skippedCount} skipped (see log above)." : ""));

        if (newSelection.Count > 0)
        {
            _selectedSet.Clear();
            foreach (var e in newSelection) _selectedSet.Add(e);
            _selected = newSelection[0];
            _revealSelectionInTree = true;
        }
    }

    // Amedo 2026-11-22
    private const float MinCollisionMergeDistance = 0.02f;
    private const int LargeGeneratedCollisionTriangles = 300_000;

    // Amedo 2026-11-22
    private static bool IsSeeThrough(Entity e) =>
        e.Get<CrashEngine.Importer.MeshRenderer>()?.Material is { SourceShader: null } m && (m.AlphaBlend || m.AlphaTest > 0f);

    // Amedo 2026-11-22
    private void WarnIfLargeGeneratedCollision(int triangles, string where)
    {
        if (triangles <= LargeGeneratedCollisionTriangles) return;
        _browser.Log($"Collision warning: {triangles:N0} generated collision triangles {where}. This much collision makes the level slow to load " +
                     "and heavy in memory, and the camera slower where it is dense. Generate it for the ground, paths and rocks only, " +
                     "skip see-through parts and names like clouds, and raise Simplify.");
    }

    // Amedo 2026-11-22
    private static void SimplifyCollisionMesh(List<Vector3> verts, List<(int A, int B, int C)> tris, List<(Vector3 Sum, int Count)> sums)
    {
        for (int i = 0; i < verts.Count; i++) verts[i] = sums[i].Sum / sums[i].Count;
        var seen = new HashSet<(int, int, int)>();
        var kept = new List<(int A, int B, int C)>(tris.Count);
        foreach (var (a, b, c) in tris)
        {
            if (Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]).LengthSquared() < 1e-8f) continue;
            var key = a < b && a < c ? (a, b, c) : b < c ? (b, c, a) : (c, a, b);
            if (seen.Add(key)) kept.Add((a, b, c));
        }
        var remap = new int[verts.Count];
        Array.Fill(remap, -1);
        var used = new List<Vector3>();
        int Map(int v)
        {
            if (remap[v] < 0) { remap[v] = used.Count; used.Add(verts[v]); }
            return remap[v];
        }
        tris.Clear();
        foreach (var (a, b, c) in kept) tris.Add((Map(a), Map(b), Map(c)));
        verts.Clear();
        verts.AddRange(used);
    }
}
