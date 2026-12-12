using CrashEngine.Core;
using CrashEngine.Importer;
using CrashEngine.Renderer;
using System.Numerics;
using TwinConstants = Twinsanity.TwinsanityInterchange.Enumerations.Constants;
using PS2AnyTwinsanityRM2 = Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2AnyTwinsanityRM2;
using PS2AnyParticleData = Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.PS2AnyParticleData;
using TwinParticleSystem = Twinsanity.TwinsanityInterchange.Common.Particles.TwinParticleSystem;
using TwinParticleEmitter = Twinsanity.TwinsanityInterchange.Common.Particles.TwinParticleEmitter;

namespace CrashLauncher;

// Amedo 2026-12-11
public sealed partial class GameScene
{
    private List<(string Name, string Level, int TexturePage, Vector4 Swatch)>? _fxGlobalCatalog; // Amedo 2026-09-26
    private bool _fxGlobalLoading;
    private int _fxGlobalLoadProgress;
    private int _fxGlobalLoadTotal;
    private readonly Dictionary<(string Level, string Name), Twinsanity.TwinsanityInterchange.Common.Particles.TwinParticleSystem?> _fxResolvedCache = new();

    private List<(string Name, string Level, int Count)>? _emitterGlobalCatalog;
    private bool _emitterGlobalLoading;

    private void LoadGlobalFxCatalog()
    {
        _fxGlobalLoading = true;
        Task.Run(() =>
        {
            var result = new List<(string, string, int, Vector4)>(); // Amedo 2026-09-26
            try
            {
                using var pkg = PackageReader.Open(_extractedRoot);

                using (var defStream = pkg.OpenByPath(@"Startup\Default.rm2"))
                {
                    if (defStream is not null)
                    {
                        try
                        {
                            var def = new Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2Default();
                            using var reader = new BinaryReader(defStream);
                            def.Read(reader, (int)defStream.Length);
                            foreach (var (name, texPage, swatch) in MeshDecoder.GetParticleSystemCatalog(def)) // Amedo 2026-09-26
                                result.Add((name, @"Startup\Default", texPage, swatch));
                        }
                        catch (Exception ex) { _browser.Log($"Effects: Startup\\Default.rm2 particle scan failed: {ex.Message}"); }
                    }
                }

                var levels = ReadLevelSelectPaths(pkg);

                _fxGlobalLoadTotal = levels.Count;
                for (int li = 0; li < levels.Count; li++)
                {
                    var levelPath = levels[li];
                    _fxGlobalLoadProgress = li + 1;
                    try
                    {
                        using var stream = pkg.OpenByPath($"{levelPath}.rm2");
                        if (stream is null) continue;
                        var rm2 = new Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2AnyTwinsanityRM2();
                        using var reader = new BinaryReader(stream);
                        rm2.Read(reader, (int)stream.Length);
                        foreach (var (name, texPage, swatch) in MeshDecoder.GetParticleSystemCatalog(rm2)) // Amedo 2026-09-26
                            result.Add((name, levelPath, texPage, swatch));
                    }
                    catch {  }
                }
            }
            catch (Exception ex) { _browser.Log($"Effects: failed to load global catalog: {ex.Message}"); }

            _fxGlobalCatalog = result.OrderBy(t => t.Item1, StringComparer.OrdinalIgnoreCase).ToList();
            _fxGlobalLoading = false;
            int sourceFileCount = result.Select(r => r.Item2).Distinct().Count();
            _browser.Log($"Effects: loaded {_fxGlobalCatalog.Count} particle system(s) across {sourceFileCount} source file(s).");
        });
    }

    private void LoadGlobalEmitterCatalog()
    {
        _emitterGlobalLoading = true;
        Task.Run(() =>
        {
            var result = new List<(string Name, string Level, int Count)>();
            try
            {
                using var pkg = PackageReader.Open(_extractedRoot);

                var levels = ReadLevelSelectPaths(pkg);

                foreach (var levelPath in levels)
                {
                    try
                    {
                        using var stream = pkg.OpenByPath($"{levelPath}.rm2");
                        if (stream is null) continue;
                        var rm2 = new PS2AnyTwinsanityRM2();
                        using var reader = new BinaryReader(stream);
                        rm2.Read(reader, (int)stream.Length);
                        var data = rm2.GetItem<PS2AnyParticleData>((uint)TwinConstants.LEVEL_PARTICLES_ITEM);
                        if (data is null) continue;
                        foreach (var grp in data.ParticleEmitters
                                     .Select(em => ParticleNames.Clean(em.Name)) // Amedo 2026-09-26
                                     .Where(n => !string.IsNullOrWhiteSpace(n))
                                     .GroupBy(n => n, StringComparer.OrdinalIgnoreCase))
                            result.Add((grp.Key, levelPath, grp.Count()));
                    }
                    catch {  }
                }
            }
            catch (Exception ex) { _browser.Log($"Ambient Emitters: failed to load global catalog: {ex.Message}"); }

            _emitterGlobalCatalog = result.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).ToList();
            _emitterGlobalLoading = false;
            _browser.Log($"Ambient Emitters: loaded {_emitterGlobalCatalog.Count} placed effect group(s) across every level.");
        });
    }

    private static List<string> ReadLevelSelectPaths(PackageReader pkg)
    {
        var levels = new List<string>();
        using var lvlStream = pkg.OpenByPath(@"Startup\LevelSelect.txt");
        if (lvlStream is null) return levels;
        using var sr = new StreamReader(lvlStream);
        foreach (var line in sr.ReadToEnd().Split('\n'))
        {
            var quoted = System.Text.RegularExpressions.Regex.Matches(line, "\"([^\"]*)\"");
            if (quoted.Count > 0)
            {
                var p = quoted[^1].Groups[1].Value;
                if (!string.IsNullOrWhiteSpace(p)) levels.Add(p);
            }
        }
        return levels;
    }

    private static string GetFxFamilyKey(string name)
    {
        if (name.Length >= 2 && char.IsUpper(name[^1]) && char.IsDigit(name[^2]))
            return name[..^1];
        return name;
    }

    private void ImportParticleFamilyIntoCurrentLevel(string familyKey, string sourceLevel, List<string> memberNames)
    {
        var chunkRoot   = Roots.FirstOrDefault(r => r.Has<ChunkSource>());
        var chunkSource = chunkRoot?.Get<ChunkSource>();
        if (chunkSource?.Rm2 is null) { _browser.Log("Import Effect: no level currently loaded."); return; }

        try
        {
            PS2AnyTwinsanityRM2 sourceRm2;
            using (var pkg = PackageReader.Open(_extractedRoot))
            {
                if (string.Equals(sourceLevel, @"Startup\Default", StringComparison.OrdinalIgnoreCase))
                {
                    using var stream = pkg.OpenByPath(@"Startup\Default.rm2")
                        ?? throw new FileNotFoundException("Startup\\Default.rm2 not found in the package.");
                    var def = new Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2Default();
                    using var reader = new BinaryReader(stream);
                    def.Read(reader, (int)stream.Length);
                    sourceRm2 = def;
                }
                else
                {
                    using var stream = pkg.OpenByPath($"{sourceLevel}.rm2")
                        ?? throw new FileNotFoundException($"'{sourceLevel}.rm2' not found in the package.");
                    var rm2 = new PS2AnyTwinsanityRM2();
                    using var reader = new BinaryReader(stream);
                    rm2.Read(reader, (int)stream.Length);
                    sourceRm2 = rm2;
                }
            }

            var destData = GetOrAddParticleData(chunkSource.Rm2);

            int added = 0, alreadyPresent = 0, missing = 0;
            foreach (var memberName in memberNames)
            {
                var srcSys = MeshDecoder.FindParticleSystem(sourceRm2, memberName);
                if (srcSys is null) { missing++; continue; }

                bool exists = destData.ParticleSystems.Any(s =>
                    string.Equals(ParticleNames.Clean(s.Name), memberName, StringComparison.OrdinalIgnoreCase)); // Amedo 2026-09-26
                if (exists) { alreadyPresent++; continue; }

                destData.ParticleSystems.Add(CloneParticleSystem(srcSys));
                added++;
            }

            _browser.Log($"Import Effect: '{familyKey}*' from '{sourceLevel}' — {added} added, " +
                          $"{alreadyPresent} already present, {missing} not found. Not undoable — Reload " +
                          "Level discards it. Save Chunk writes it into this level's own Rm2 (normal path, " +
                          "no dirty flag needed). This only makes the DEFINITION resolvable by name — it " +
                          "doesn't make anything in this level actually trigger it.");
        }
        catch (Exception ex) { _browser.Log($"Import Effect failed: {ex.Message}"); }
    }

    private static PS2AnyParticleData GetOrAddParticleData(PS2AnyTwinsanityRM2 rm2)
    {
        if (rm2.GetItem<PS2AnyParticleData>((uint)TwinConstants.LEVEL_PARTICLES_ITEM) is { } data) return data;
        data = new PS2AnyParticleData();
        data.SetID((uint)TwinConstants.LEVEL_PARTICLES_ITEM);
        rm2.AddItem(data);
        return data;
    }

    private static TwinParticleSystem CloneParticleSystem(TwinParticleSystem src)
    {
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms)) src.Write(w);
        var bytes = ms.ToArray();
        var clone = new TwinParticleSystem(src.Version);
        using var rs = new MemoryStream(bytes);
        using var r = new BinaryReader(rs);
        clone.Read(r, bytes.Length);
        return clone;
    }

    private static TwinParticleEmitter CloneEmitter(TwinParticleEmitter src)
    {
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms)) src.Write(w);
        var bytes = ms.ToArray();
        var clone = new TwinParticleEmitter(src.Version);
        using var rs = new MemoryStream(bytes);
        using var r = new BinaryReader(rs);
        clone.Read(r, bytes.Length);
        return clone;
    }

    private void ImportEmitterIntoCurrentLevel(string name, string sourceLevel)
    {
        var chunkRoot   = Roots.FirstOrDefault(r => r.Has<ChunkSource>());
        var chunkSource = chunkRoot?.Get<ChunkSource>();
        if (chunkSource?.Rm2 is null) { _browser.Log("Add Ambient Effect: no level currently loaded."); return; }

        try
        {
            using var pkg = PackageReader.Open(_extractedRoot);
            using var stream = pkg.OpenByPath($"{sourceLevel}.rm2")
                ?? throw new FileNotFoundException($"'{sourceLevel}.rm2' not found in the package.");
            var sourceRm2 = new PS2AnyTwinsanityRM2();
            using (var reader = new BinaryReader(stream))
                sourceRm2.Read(reader, (int)stream.Length);

            var srcData = sourceRm2.GetItem<PS2AnyParticleData>((uint)TwinConstants.LEVEL_PARTICLES_ITEM);
            var srcEmitter = srcData?.ParticleEmitters.FirstOrDefault(em =>
                string.Equals(ParticleNames.Clean(em.Name), name, StringComparison.OrdinalIgnoreCase)); // Amedo 2026-09-26
            if (srcEmitter is null) { _browser.Log($"Add Ambient Effect: '{name}' not found in '{sourceLevel}'."); return; }

            var destData = GetOrAddParticleData(chunkSource.Rm2);

            bool templateExists = destData.ParticleSystems.Any(s =>
                string.Equals(ParticleNames.Clean(s.Name), name, StringComparison.OrdinalIgnoreCase)); // Amedo 2026-09-26
            bool templateAdded = false;
            if (!templateExists)
            {
                var srcSys = MeshDecoder.FindParticleSystem(sourceRm2, name);
                if (srcSys is not null)
                {
                    destData.ParticleSystems.Add(CloneParticleSystem(srcSys));
                    templateAdded = true;
                }
            }

            var newEmitter = CloneEmitter(srcEmitter);
            var spawnPos = _camera?.Transform.Position ?? Vector3.Zero;
            if (Matrix4x4.Invert(chunkRoot!.Transform.World, out var toGame)) spawnPos = Vector3.Transform(spawnPos, toGame); // Amedo 2026-09-26
            newEmitter.Position.X = spawnPos.X;
            newEmitter.Position.Y = spawnPos.Y;
            newEmitter.Position.Z = spawnPos.Z;
            destData.ParticleEmitters.Add(newEmitter);

            if (_particleEmittersRoot is not null)
            {
                var e = new Entity($"ParticleEmitter_{name}");
                e.Transform.Position = spawnPos;
                e.Transform.Scale    = new Vector3(0.4f, 0.4f, 0.4f);
                var rdr = e.Add(new DirectCubeRenderer { Mesh = _cubeMesh, Color = new Vector4(0.6f, 0.85f, 1f, 0.7f) });
                rdr.Mat.AlphaBlend = true;
                e.Add(new CrashEngine.Importer.ParticleEmitterMarker { Source = newEmitter });
                _particleEmittersRoot.AddChild(e);
                AddParticleEffect(_particleEffects, e, newEmitter, chunkSource); // Amedo 2026-09-26
                _particleEmittersRoot.Active = true;
                _showParticleEmitters = true;
            }

            _browser.Log($"Add Ambient Effect: placed '{name}' from '{sourceLevel}' at the camera position" +
                          (templateAdded ? " (+ its particle system template)" : "") +
                          ". Not undoable — Reload Level discards it. Drag it with the normal gizmo, then " +
                          "Save Chunk to keep it (\"Show Particle Emitters\" in the Scene panel to see it).");
        }
        catch (Exception ex) { _browser.Log($"Add Ambient Effect failed: {ex.Message}"); }
    }

    private Twinsanity.TwinsanityInterchange.Common.Particles.TwinParticleSystem? ResolveGlobalParticleSystem(
        string level, string name, ChunkSource? currentChunkSrc)
    {
        var key = (level, name);
        if (_fxResolvedCache.TryGetValue(key, out var cached)) return cached;

        Twinsanity.TwinsanityInterchange.Common.Particles.TwinParticleSystem? found = null;
        try
        {
            if (level == @"Startup\Default")
            {
                if (currentChunkSrc?.GlobalRm2 is not null)
                    found = MeshDecoder.FindParticleSystem(currentChunkSrc.GlobalRm2, name);
                else
                {
                    using var pkg = PackageReader.Open(_extractedRoot);
                    using var stream = pkg.OpenByPath(@"Startup\Default.rm2");
                    if (stream is not null)
                    {
                        var def = new Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2Default();
                        using var reader = new BinaryReader(stream);
                        def.Read(reader, (int)stream.Length);
                        found = MeshDecoder.FindParticleSystem(def, name);
                    }
                }
            }
            else if (currentChunkSrc is not null &&
                     string.Equals(System.IO.Path.ChangeExtension(currentChunkSrc.Rm2Path, null), level, StringComparison.OrdinalIgnoreCase))
            {
                found = MeshDecoder.FindParticleSystem(currentChunkSrc.Rm2, name);
            }
            else
            {
                using var pkg = PackageReader.Open(_extractedRoot);
                using var stream = pkg.OpenByPath($"{level}.rm2");
                if (stream is not null)
                {
                    var rm2 = new Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2AnyTwinsanityRM2();
                    using var reader = new BinaryReader(stream);
                    rm2.Read(reader, (int)stream.Length);
                    found = MeshDecoder.FindParticleSystem(rm2, name);
                }
            }
        }
        catch (Exception ex) { _browser.Log($"Effects: failed to resolve '{name}' from '{level}': {ex.Message}"); }

        _fxResolvedCache[key] = found;
        return found;
    }
}
