using CrashEngine.Core;
using CrashEngine.Importer;
using CrashEngine.Renderer;
using TwinParticleEmitter = Twinsanity.TwinsanityInterchange.Common.Particles.TwinParticleEmitter;

namespace CrashLauncher;

public sealed partial class GameScene : Scene
{
    private MeshDecoder.ParticleTexturePage[]? _fxTexturePages;
    private DecalAssets? _fxDecals; // Amedo 2026-09-30
    private bool _fxTexturePagesLoading;

    // Amedo 2026-09-26
    private static void AddParticleEffect(ParticleEffectsRenderer? effects, Entity markerEnt, TwinParticleEmitter em, ChunkSource? src)
    {
        if (effects is null || src?.Rm2 is null) return;
        var name = ParticleNames.Clean(em.Name);
        if (string.IsNullOrWhiteSpace(name)) return;
        var sys = MeshDecoder.FindParticleSystem(src.Rm2, name)
                  ?? (src.GlobalRm2 is { } def ? MeshDecoder.FindParticleSystem(def, name) : null);
        if (sys is null) return;
        effects.AddEmitter(markerEnt, em, sys);
    }

    private void EnsureFxTexturePagesLoaded()
    {
        if (_fxTexturePages is not null || _fxTexturePagesLoading) return;
        _fxTexturePagesLoading = true;
        try
        {
            var chunkSrc = Roots.FirstOrDefault(r => r.Has<ChunkSource>())?.Get<ChunkSource>();
            var def = chunkSrc?.GlobalRm2;
            if (def is null)
            {
                using var pkg = PackageReader.Open(_extractedRoot);
                using var stream = pkg.OpenByPath(@"Startup\Default.rm2");
                if (stream is not null)
                {
                    var freshDef = new Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2Default();
                    using var reader = new BinaryReader(stream);
                    freshDef.Read(reader, (int)stream.Length);
                    def = freshDef;
                }
            }
            if (def is not null)
            {
                _fxTexturePages = MeshDecoder.GetParticleTexturePages(Engine.Instance.GL, def);
                _fxDecals = MeshDecoder.GetDecalAssets(Engine.Instance.GL, def); // Amedo 2026-09-30
            }
        }
        catch (Exception ex) { _browser.Log($"Effects: failed to load particle texture pages: {ex.Message}"); }
        finally { _fxTexturePagesLoading = false; }
    }
}
