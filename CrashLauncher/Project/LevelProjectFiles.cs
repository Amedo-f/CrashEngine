using CrashEngine.Core;
using CrashEngine.Importer;

namespace CrashLauncher;

// Amedo 2026-11-22
internal sealed record LevelProjectFile(string Label, string Path, bool IsFolder);

// Amedo 2026-11-22
internal static class LevelProjectFiles
{
    private const string NewGameSuffix = "_NewGame";

    public static string ModeDir(string projectRoot, bool newGame, string name) => Path.Combine(projectRoot, newGame ? name + NewGameSuffix : name);

    public static List<LevelProjectFile> For(string projectRoot, bool newGame, string rm2Rel)
    {
        string saved = ModeDir(projectRoot, newGame, "SavedChunks");
        string relNoExt = rm2Rel.EndsWith(".rm2", StringComparison.OrdinalIgnoreCase) ? rm2Rel[..^4] : rm2Rel;
        string name = GamePaths.FileNameWithoutExtension(rm2Rel);
        string modern = ModeDir(projectRoot, newGame, "Modern");
        var files = new List<LevelProjectFile>();
        AddFile(files, "Saved scene", GamePaths.OnDisk(saved, relNoExt + ".rm2"));
        AddFile(files, "Saved scene", GamePaths.OnDisk(saved, relNoExt + ".sm2"));
        AddFolder(files, "Behaviour code (C#)", Path.Combine(ModeDir(projectRoot, newGame, "Code"), "Behaviours", name));
        AddFile(files, "Modern look links", Path.Combine(modern, name + ".json"));
        AddFile(files, "Modern scenery", ModernSceneryLinks.PathFor(modern, name));
        AddFile(files, "Lighting and sky", GamePaths.OnDisk(ModeDir(projectRoot, newGame, "WorldLighting"), relNoExt + ".json"));
        AddFile(files, "Collision shapes", GamePaths.OnDisk(ModeDir(projectRoot, newGame, "CollisionMarkers"), relNoExt + ".json"));
        string baselines = Path.Combine(saved, "_SoundGainBaselines");
        if (Directory.Exists(baselines))
        {
            string scope = rm2Rel.Replace('\\', '_').Replace('/', '_').Replace(':', '_') + "__";
            foreach (var f in Directory.GetFiles(baselines, scope + "*")) AddFile(files, "Sound volume baseline", f);
        }
        return files;
    }

    public static (string Folder, int Moved, int Failed) MoveToDiscarded(IReadOnlyList<LevelProjectFile> files, string projectRoot, string what,
        Action<string> log)
    {
        string folder = Path.Combine(projectRoot, "Discarded", $"{what}_{DateTime.Now:yyyyMMdd_HHmmss}");
        int moved = 0, failed = 0;
        foreach (var file in files)
        {
            string rel = Path.GetRelativePath(projectRoot, file.Path);
            string target = rel.StartsWith("..") || Path.IsPathRooted(rel) ? Path.Combine(folder, Path.GetFileName(file.Path)) : Path.Combine(folder, rel);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if (file.IsFolder) Directory.Move(file.Path, target);
                else File.Move(file.Path, target);
                RemoveEmptyFolders(Path.GetDirectoryName(file.Path), projectRoot);
                moved++;
            }
            catch (Exception ex)
            {
                failed++;
                log($"Could not move {rel} ({ex.Message}). Close any program using it and try again.");
            }
        }
        return (folder, moved, failed);
    }

    private static void RemoveEmptyFolders(string? dir, string projectRoot)
    {
        string root = Path.GetFullPath(projectRoot).TrimEnd(Path.DirectorySeparatorChar);
        for (dir = dir is null ? null : Path.GetFullPath(dir);
             dir is not null && dir.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
             && !string.Equals(Path.GetDirectoryName(dir), root, StringComparison.OrdinalIgnoreCase)
             && Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any();
             dir = Path.GetDirectoryName(dir))
            Directory.Delete(dir);
    }

    public static void AddFile(List<LevelProjectFile> files, string label, string path)
    {
        if (File.Exists(path)) files.Add(new(label, path, false));
    }

    public static void AddFolder(List<LevelProjectFile> files, string label, string path)
    {
        if (Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any()) files.Add(new(label, path, true));
    }
}
