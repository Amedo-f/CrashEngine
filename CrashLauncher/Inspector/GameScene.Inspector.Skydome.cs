using CrashEngine.Core;
using CrashEngine.Importer;
using ImGuiNET;

namespace CrashLauncher;

public sealed partial class GameScene : Scene
{
    private void DrawInspectorSkydome(Entity e)
    {
        if (e.Get<CrashEngine.Importer.SkydomeMarker>() is { } skyMarker)
        {
            ImGui.Separator();
            if (ImGui.CollapsingHeader("Skydome##sky", ImGuiTreeNodeFlags.DefaultOpen))
            {
                float skyBrightness = skyMarker.Brightness;
                ImGui.SetNextItemWidth(-1f);
                if (ImGui.SliderFloat("Brightness##sky", ref skyBrightness, 0f, 3f))
                {
                    skyMarker.Brightness = skyBrightness;
                    var chunkRootForSky = Roots.FirstOrDefault(r => r.Has<ChunkSource>());
                    if (chunkRootForSky is not null) ApplySkydomeBrightness(chunkRootForSky, skyMarker);
                }

                DrawSkydomeUniquePicker();
            }
        }
    }

    private void SwapSkydome(string levelPath)
    {
        var basePath = levelPath.EndsWith(".rm2", StringComparison.OrdinalIgnoreCase)
            ? levelPath[..^4] : levelPath;
        var chunkRoot   = Roots.FirstOrDefault(r => r.Has<ChunkSource>());
        var chunkSource = chunkRoot?.Get<ChunkSource>();
        if (chunkSource?.Sm2 is null) { _browser.Log("Swap Skydome: current chunk has no scenery (sm2) data."); return; }

        try
        {
            using var pkg = PackageReader.Open(_extractedRoot);
            pkg.ShadowDir = SavedChunksDir;
            using var stream = pkg.OpenByPath($"{basePath}.sm2");
            if (stream is null) { _browser.Log($"Swap Skydome: '{basePath}.sm2' not found."); return; }

            var sourceSm2 = new Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2AnyTwinsanitySM2();
            using (var reader = new BinaryReader(stream))
                sourceSm2.Read(reader, (int)stream.Length);

            if (!MeshDecoder.TransplantSkydome(Engine.Instance.GL, chunkSource.Sm2, chunkSource.TexCache, sourceSm2, out string log))
            {
                _browser.Log($"Swap Skydome: {log}");
                return;
            }
            MeshDecoder.RebuildSkydomeDraws(Engine.Instance.GL, chunkSource.Sm2, chunkSource.TexCache);
            if (AllEntities(chunkRoot!).Select(x => x.Get<CrashEngine.Importer.SkydomeMarker>()).FirstOrDefault(m => m is not null) is { } sky)
            {
                sky.Brightness = sky.BakedBrightness = 1f;
                sky.BaseColors = null;
            }
            _browser.Log($"Swap Skydome: {log} Not undoable — Reload Level discards it. Save Chunk + Build ISO to keep it.");
        }
        catch (Exception ex) { _browser.Log($"Swap Skydome: {ex.Message}"); }
    }
}
