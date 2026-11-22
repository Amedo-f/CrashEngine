using CrashEngine.Assets.Modern;
using CrashEngine.Core;
using CrashEngine.Importer;
using System.Numerics;

namespace CrashLauncher;

// Amedo 2026-11-22
public sealed partial class GameScene
{
    private const double ModernSceneryUploadMs = 3.0;

    private ModernSceneryLoad? _modernLoad;

    private ModernSceneryLoad ModernLoad => _modernLoad ??= new ModernSceneryLoad(_browser.Log);

    private string ModernSceneryPath => ModernSceneryLinks.PathFor(ModernDir, GamePaths.FileNameWithoutExtension(_rm2));

    private void ImportModernScenery(string modelPath)
    {
        var chunkRoot = Roots.FirstOrDefault(r => r.Has<ChunkSource>());
        if (chunkRoot is null) { _browser.Log("Import Scenery (PC): no level currently loaded."); return; }
        var started = System.Diagnostics.Stopwatch.StartNew();
        Vector3? at = _camera is not null ? Vector3.Transform(_camera.Transform.Position, Matrix4x4Invert(chunkRoot.Transform.World)) : null;
        Directory.CreateDirectory(ModernDir);
        _browser.Log($"Import Scenery (PC): loading {Path.GetFileName(modelPath)} in the background, the editor stays usable meanwhile.");

        ModernLoad.Add(Engine.Instance.GL, Path.GetFileName(modelPath), () =>
        {
            string file = CopyIntoProject(modelPath);
            var data = ModernSceneryImporter.Import(modelPath, out string error) ?? throw new InvalidDataException(error);
            return (data, file, Path.GetFileNameWithoutExtension(file));
        }, (entity, _) =>
        {
            if (!Roots.Contains(chunkRoot)) return false;
            if (at is { } position) entity.Transform.Position = position;
            chunkRoot.AddChild(entity);
            WriteModernScenery(chunkRoot);
            SelectClicked(entity, false);
            return true;
        }, done: data =>
        {
            ShowToast("Import complete");
            _browser.Log($"Import Scenery (PC): {data.Models.Count} model(s) placed {data.Placements.Count:N0} time(s), {data.TriangleCount:N0} triangles in the models " +
                         $"({data.PlacedTriangleCount:N0} drawn), {data.Textures.Count} texture(s), {started.Elapsed.TotalSeconds:0.0} s. " +
                         "PC only: kept in the project's Modern folder, not in the level file, so Build ISO and the PS2 game don't change; Build to PC shows it." +
                         (data.Notes.Count > 0 ? " Notes: " + string.Join("; ", data.Notes.Take(8)) + (data.Notes.Count > 8 ? $"; and {data.Notes.Count - 8} more" : "") + "." : ""));
        });
    }

    private void AttachModernScenery(Entity chunkRoot)
    {
        CancelModernScenery();
        int count = ModernSceneryLinks.BeginAttach(ModernLoad, Engine.Instance.GL, chunkRoot, ModernDir, GamePaths.FileNameWithoutExtension(_rm2), _browser.Log);
        if (count > 0) _browser.Log($"Modern scenery: loading {count} in the background, it shows up when ready.");
    }

    private void UpdateModernScenery() => _modernLoad?.Step(ModernSceneryUploadMs);

    private void CancelModernScenery() => _modernLoad?.Cancel();

    private void WriteModernScenery(Entity chunkRoot) =>
        ModernSceneryLinks.Write(ModernSceneryPath, chunkRoot.Children.Where(e => e.Has<ModernSceneryRoot>()).Select(ModernSceneryLinks.LinkOf)
            .Concat(_modernLoad?.PendingLinks ?? []).ToList());
}
