using CrashEngine.Core;
using CrashEngine.Importer;
using CrashEngine.Renderer;

namespace CrashLauncher;

// Amedo 2026-12-23
public sealed partial class GameScene : Scene
{
    private static ModernMaps? SkinOf(Material mat) => mat.OwnMaps is null && mat.Albedo?.Modern is { } maps && HdMaps.OfSkin(maps) ? maps : null;

    private bool ImportWithLayout(Material mat, string path)
    {
        string file = Path.GetFileName(path);
        try
        {
            var layouts = HdMaps.LayoutsOf(path, out int damaged);
            if (damaged > 0) { _browser.Log($"Import Texture: the layout that {file} carries is damaged, so nothing was changed."); return true; }
            if (layouts.Count == 0) return false;
            if (Texture2D.LoadRgba(path, out int w, out int h) is not { } rgba) { _browser.Log($"Import Texture: {file} is not a picture this can read."); return true; }
            if (w > MapMaxSide || h > MapMaxSide) { _browser.Log($"Import Texture: {w}x{h} is too big, the limit is {MapMaxSide} on a side."); return true; }
            if (HdMaps.PlanSkin(path, layouts, rgba, w, h) is not { } plan) { _browser.Log("Import Texture: open a project first."); return true; }

            var made = layouts.Select(l => l.Key).ToHashSet();
            if (!MeshDecoder.LoadedParts(Roots).Parts.Any(p => HdMaps.GameKey(p.Mesh, made) is not null))
            {
                _browser.Log($"Import Texture: {file} carries the layout of a model that is not in this level, so nothing was changed.");
                return true;
            }
            if (!DiscardSkinFiles(plan.Name, plan.Replaced, "Texture", "Import Texture")) return true;
            HdMaps.WriteSkin(Engine.Instance.GL, plan);
            var done = MeshDecoder.Relayout(Engine.Instance.GL, Roots, plan.Keys);

            string where = done.Done == 0 ? "" : SkinOf(mat) is { Files: { } worn } && Path.GetFileName(worn) == plan.Name ? "" : " It was made for another part of the level, so it was put there.";
            _browser.Log($"Imported {file} ({w}x{h}) with its own layout for {done.Done} mesh(es).{where} It is saved in the project (PC only).{ReloadToSee(done.Later)}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _browser.Log($"Import Texture failed: {ex.Message}"); }
        return true;
    }

    private void ResetSkin(ModernMaps maps)
    {
        string name = Path.GetFileName(maps.Files)!;
        try
        {
            var keys = HdMaps.SkinFiles().Where(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)).Select(f => f.Key).ToHashSet();
            foreach (var (mesh, mat) in MeshDecoder.LoadedParts(Roots).Parts)
                if (ReferenceEquals(SkinOf(mat), maps) && HdMaps.GameKey(mesh) is { } key) keys.Add(key);
            if (!DiscardSkinFiles(name, HdMaps.FilesOfSkin(name), "Texture", "Reset Texture")) return;
            var done = MeshDecoder.Relayout(Engine.Instance.GL, Roots, keys);
            _browser.Log($"Removed {name} and its layout from {done.Done} mesh(es).{ReloadToSee(done.Later)}");
            foreach (var picture in done.GamePictures) ResetGamePicture(picture);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _browser.Log($"Reset Texture failed: {ex.Message}"); }
    }

    private bool DiscardSkinFiles(string name, List<string> files, string what, string action)
    {
        if (files.Count == 0) return true;
        var (folder, moved, failed) = LevelProjectFiles.MoveToDiscarded(files.ConvertAll(f => new LevelProjectFile(what, f, false)), ProjectRoot(), what, m => _browser.Log($"{action}: {m}"));
        HdMaps.SkinChanged(Engine.Instance.GL, name, files);
        if (moved > 0) _browser.Log($"{action}: {moved} older file(s) were moved to {Path.GetRelativePath(ProjectRoot(), folder)}.");
        return failed == 0;
    }

    private static string ReloadToSee(int later) => later == 0 ? "" : $" {later} mesh(es) were edited after loading: reload the level to see it there.";
}
