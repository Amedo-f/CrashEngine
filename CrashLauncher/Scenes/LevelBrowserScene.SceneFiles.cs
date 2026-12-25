using CrashEngine.Core;
using CrashEngine.Importer;
using Twinsanity.TwinsanityInterchange.Implementations.PS2;

namespace CrashLauncher;

public sealed partial class LevelBrowserScene
{
    private bool TryCreateBlankScene(string rawName, string templatePath, bool blank, out string? rm2Rel, out string? error)
    {
        var name = SanitizeSceneName(rawName);
        if (name.Length == 0) { rm2Rel = null; error = "Enter a name (letters/digits/underscore)."; return false; }
        _ = blank;
        var dest = GamePaths.Combine("Levels", name); // Amedo 2026-12-20
        if (SceneExists(dest)) { rm2Rel = null; error = $"A scene named \"{name}\" already exists."; return false; }
        return WriteSceneFromScratch(templatePath, dest, out rm2Rel, out error);
    }

    // Amedo 2026-12-20
    public bool IsUserScene(string path)
    {
        var rm2 = path.EndsWith(".rm2", StringComparison.OrdinalIgnoreCase) ? path : path + ".rm2";
        return !_archiveScenes.Contains(rm2.Replace('/', '\\').TrimStart('\\'));
    }

    private IEnumerable<string> AllScenes() => _groups.Values.SelectMany(list => list.Select(c => c.Rm2));

    private bool SceneExists(string basePath) =>
        AllScenes().Any(s => s.Equals(basePath + ".rm2", StringComparison.OrdinalIgnoreCase)) ||
        File.Exists(GamePaths.OnDisk(SavedChunksDir, basePath + ".rm2"));

    private string UniqueName(string folder, string baseName, Func<string, bool> taken)
    {
        for (int i = 0; ; i++)
        {
            var name = i == 0 ? baseName : baseName + i;
            if (!taken(GamePaths.Combine(folder, name))) return name;
        }
    }

    private bool FolderExists(string folder) =>
        Directory.Exists(GamePaths.OnDisk(SavedChunksDir, folder)) ||
        AllScenes().Any(s => s.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase));

    public IEnumerable<string> SavedFolders()
    {
        var root = SavedChunksDir;
        if (!Directory.Exists(root)) return Enumerable.Empty<string>();
        return Directory.GetDirectories(root, "*", SearchOption.AllDirectories)
            .Select(d => GamePaths.FromDisk(Path.GetRelativePath(root, d)));
    }

    public bool FolderHasOriginals(string folder) =>
        _archiveScenes.Any(s => s.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase));

    public string FolderOnDisk(string folder)
    {
        var dir = GamePaths.OnDisk(SavedChunksDir, folder);
        Directory.CreateDirectory(dir);
        return dir;
    }

    public bool CreateSceneIn(string folder, out string? rm2Rel, out string? error)
    {
        var name = UniqueName(folder, "NewScene", p => SceneExists(p) || FolderExists(p));
        if (!WriteSceneFromScratch(CrashDonorLevelPath, GamePaths.Combine(folder, name), out rm2Rel, out error)) return false;
        ScanLevels();
        return true;
    }

    public string? CreateFolderIn(string folder, out string? error)
    {
        var name = UniqueName(folder, "NewFolder", p => SceneExists(p) || FolderExists(p));
        var path = GamePaths.Combine(folder, name);
        try { Directory.CreateDirectory(GamePaths.OnDisk(SavedChunksDir, path)); }
        catch (Exception ex) { error = $"Couldn't make the folder: {ex.Message}"; return null; }
        Revision++;
        error = null;
        return path;
    }

    public bool RenameScene(string rm2, string rawName, out string? newRm2, out string? error)
    {
        newRm2 = null;
        var name = SanitizeSceneName(rawName);
        if (name.Length == 0) { error = "Enter a name (letters/digits/underscore)."; return false; }
        var dest = GamePaths.Combine(GamePaths.Folder(rm2), name);
        if (dest.Equals(rm2[..^4], StringComparison.OrdinalIgnoreCase)) { newRm2 = rm2; error = null; return true; }
        if (SceneExists(dest)) { error = $"A scene named \"{name}\" is already in this folder."; return false; }
        if (!MoveSavedScene(rm2, dest, out error)) return false;
        newRm2 = dest + ".rm2";
        return true;
    }

    public bool DuplicateScene(string rm2, out string? newRm2, out string? error)
    {
        var folder = GamePaths.Folder(rm2);
        var name = UniqueName(folder, GamePaths.FileNameWithoutExtension(rm2) + "Copy", p => SceneExists(p) || FolderExists(p));
        var dest = GamePaths.Combine(folder, name);
        newRm2 = dest + ".rm2";
        return MoveSavedScene(rm2, dest, out error, keepSource: true);
    }

    public bool MoveSceneInto(string rm2, string folder, out string? error)
    {
        var dest = GamePaths.Combine(folder, GamePaths.FileNameWithoutExtension(rm2));
        if (dest.Equals(rm2[..^4], StringComparison.OrdinalIgnoreCase)) { error = null; return true; }
        if (SceneExists(dest)) { error = $"\"{GamePaths.FileNameWithoutExtension(rm2)}\" is already in that folder."; return false; }
        return MoveSavedScene(rm2, dest, out error);
    }

    public bool RenameFolder(string folder, string rawName, out string? newFolder, out string? error)
    {
        newFolder = null;
        var name = SanitizeSceneName(rawName);
        if (name.Length == 0) { error = "Enter a name (letters/digits/underscore)."; return false; }
        if (FolderHasOriginals(folder)) { error = "This folder holds original levels; other levels load them by their path."; return false; }
        var dest = GamePaths.Combine(GamePaths.Folder(folder), name);
        if (dest.Equals(folder, StringComparison.OrdinalIgnoreCase)) { newFolder = folder; error = null; return true; }
        if (SceneExists(dest) || FolderExists(dest)) { error = $"\"{name}\" already exists here."; return false; }
        try
        {
            foreach (var root in new[] { SavedChunksDir, CollisionMarkersDir })
            {
                var from = GamePaths.OnDisk(root, folder);
                if (!Directory.Exists(from)) continue;
                var to = GamePaths.OnDisk(root, dest);
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                Directory.Move(from, to);
            }
            var newDir = GamePaths.OnDisk(SavedChunksDir, dest);
            if (Directory.Exists(newDir))
                foreach (var sm2Path in Directory.GetFiles(newDir, "*.sm2", SearchOption.AllDirectories))
                    RenameScenery(sm2Path, GamePaths.FromDisk(Path.GetRelativePath(SavedChunksDir, sm2Path))[..^4]);
        }
        catch (Exception ex) { error = $"Rename failed: {ex.Message}"; ScanLevels(); return false; }
        Log($"Renamed folder {folder} -> {dest}");
        ScanLevels();
        newFolder = dest;
        error = null;
        return true;
    }

    public bool DeleteFolder(string folder, out string? error)
    {
        if (FolderHasOriginals(folder)) { error = "This folder holds original levels; they can't be deleted."; return false; }
        foreach (var rm2 in AllScenes().Where(s => s.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase)).ToList())
            DeleteSavedScene(rm2);
        try
        {
            foreach (var root in new[] { SavedChunksDir, CollisionMarkersDir })
            {
                var dir = GamePaths.OnDisk(root, folder);
                if (Directory.Exists(dir) && Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Length == 0)
                    Directory.Delete(dir, true);
            }
        }
        catch (Exception ex) { error = $"Delete failed: {ex.Message}"; ScanLevels(); return false; }
        Log($"Deleted folder {folder}");
        ScanLevels();
        error = null;
        return true;
    }

    private static void RenameScenery(string sm2Path, string basePath)
    {
        var sm2 = new PS2AnyTwinsanitySM2();
        using (var fs = File.OpenRead(sm2Path))
        using (var reader = new BinaryReader(fs))
            sm2.Read(reader, (int)fs.Length);
        if (sm2.GetItem<Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.SM2.PS2AnyScenery>(
                (uint)Twinsanity.TwinsanityInterchange.Enumerations.Constants.SCENERY_SECENERY_ITEM) is not { } scenery) return;
        scenery.Name = basePath.ToLowerInvariant();
        WriteChunkAtomic(sm2Path, sm2.Write);
    }

    // Amedo 2026-12-20
    private bool WriteSceneFromScratch(string donorPath, string destBasePath, out string? rm2Rel, out string? error)
    {
        rm2Rel = null;
        var savedChunksDir = SavedChunksDir;
        try
        {
            PS2AnyTwinsanityRM2 donor;
            using (var pkg = PackageReader.Open(PristineArchiveSource))
            {
                pkg.ShadowDir = savedChunksDir;
                using var stream = pkg.OpenByPath($"{donorPath}.rm2");
                if (stream is null) { error = $"Level to take Crash from not found: {donorPath}.rm2"; return false; }
                donor = new PS2AnyTwinsanityRM2();
                using var reader = new BinaryReader(stream);
                donor.Read(reader, (int)stream.Length);
            }
            var notes = new List<string>();
            var (rm2, sm2) = SceneFromScratch.Build(donor, destBasePath, notes);

            Directory.CreateDirectory(GamePaths.OnDisk(savedChunksDir, GamePaths.Folder(destBasePath)));
            WriteChunkAtomic(GamePaths.OnDisk(savedChunksDir, destBasePath + ".rm2"), w => { BlankSceneTemplate.PrepSkinsForWrite(rm2); rm2.Write(w); });
            WriteChunkAtomic(GamePaths.OnDisk(savedChunksDir, destBasePath + ".sm2"), sm2.Write);

            rm2Rel = destBasePath + ".rm2";
            Log($"Wrote a new scene built from scratch (Crash, music and ambience from {donorPath}) -> {rm2Rel}");
            foreach (var note in notes) Log($"New Scene: {note}");
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            error = $"Failed to write scene: {ex.Message}";
            return false;
        }
    }

    private bool TryClaimLevelSlot(string targetBasePath, string templatePath, out string? error)
    {
        if (_projectPath is null) { error = "No project loaded -- can't record a New Game claim without one."; return false; }
        if (!WriteBlankScene(templatePath, targetBasePath, blank: false, out _, out error)) return false;

        var project = ReadProject(); // Amedo 2026-11-12
        if (project is null) { error = "Scene written, but couldn't load this project's .tson to record the claim."; return false; }
        if (!project.ClaimedLevels.Contains(targetBasePath, StringComparer.OrdinalIgnoreCase))
            project.ClaimedLevels.Add(targetBasePath);
        SaveProject(project);
        error = null;
        return true;
    }

    private bool TryUnclaimLevelSlot(string basePath, out string? error)
    {
        if (ReadProject() is not { } project) { error = "No project loaded."; return false; } // Amedo 2026-11-12
        if (!File.Exists(BackupBdPath))
        { error = "No backup archive found -- New Game's own Build ISO never actually ran yet, so there's nothing baked-in to restore from (try plain \"Delete\" instead)."; return false; }

        var savedChunksDir = SavedChunksDir;
        var rm2Path = GamePaths.OnDisk(savedChunksDir, basePath + ".rm2");
        var sm2Path = GamePaths.OnDisk(savedChunksDir, basePath + ".sm2");

        try
        {
            using var pkg = PackageReader.Open(BackupBdPath);
            Directory.CreateDirectory(Path.GetDirectoryName(rm2Path)!);

            using (var rm2Stream = pkg.OpenByPath(basePath + ".rm2"))
            {
                if (rm2Stream is null) { error = $"'{basePath}.rm2' not found even in the backup archive (unexpected)."; return false; }
                using var fs = File.Create(rm2Path);
                rm2Stream.CopyTo(fs);
            }
            using (var sm2Stream = pkg.OpenByPath(basePath + ".sm2"))
            {
                if (sm2Stream is not null)
                {
                    using var fs = File.Create(sm2Path);
                    sm2Stream.CopyTo(fs);
                }
            }
        }
        catch (Exception ex)
        {
            error = $"Could not restore original content from backup: {ex.Message}";
            return false;
        }

        project.ClaimedLevels.RemoveAll(p => p.Equals(basePath, StringComparison.OrdinalIgnoreCase));
        SaveProject(project);
        error = null;
        return true;
    }

    // Amedo 2026-11-12
    public void SetNewGame(bool on)
    {
        if (ReadProject() is not { } project) return;
        project.IsNewGame = on;
        SaveProject(project);
        if (on)
        {
            ScanLevels(); // Amedo 2026-09-22
            Log("New Game mode: ON — Build ISO will now exclude every original level not claimed via \"Add Scene...\".");
            if (project.ExcludedCutscenes.Count == 0)
            {
                var fmvRoot = Path.Combine(_extractedRoot, "FMV");
                if (Directory.Exists(fmvRoot))
                {
                    foreach (var f in Directory.EnumerateFiles(fmvRoot, "*.pss", SearchOption.AllDirectories))
                    {
                        var rel = Path.GetRelativePath(fmvRoot, f);
                        if (BuildIsoToPS2.IsStoryCutscene(Path.GetFileName(f)))
                            project.ExcludedCutscenes.Add(rel);
                    }
                    SaveProject(project);
                    Log($"New Game mode: pre-selected {project.ExcludedCutscenes.Count} story cutscene(s) to exclude — adjust per-file under UI Browser → FMV / Cutscenes.");
                }
            }
        }
        else
        {
            if (TryRestoreOriginalArchive(out var restoreErr))
            {
                Log("New Game mode: OFF — live archive restored from backup, every original level is back.");
                ScanLevels();
            }
            else
            {
                Log($"New Game mode: OFF, but the live archive restore FAILED — {restoreErr} " +
                     "(the browser may still only show what's currently in the live archive until this is fixed and you reopen the project).");
            }
        }
    }

    private bool WriteBlankScene(string templatePath, string destBasePath, bool blank, out string? rm2Rel, out string? error)
    {
        rm2Rel = null;
        var savedChunksDir = SavedChunksDir;

        try
        {
            PS2AnyTwinsanityRM2 rm2;
            PS2AnyTwinsanitySM2 sm2;
            var sceneName = Path.GetFileName(destBasePath);

            _ = blank;
            {
                using var pkg = PackageReader.Open(PristineArchiveSource);
                pkg.ShadowDir = savedChunksDir;

                PS2AnyTwinsanityRM2 sourceRm2;
                using (var stream = pkg.OpenByPath($"{templatePath}.rm2"))
                {
                    if (stream is null) { error = $"Template level not found: {templatePath}.rm2"; return false; }
                    sourceRm2 = new PS2AnyTwinsanityRM2();
                    using var reader = new BinaryReader(stream);
                    sourceRm2.Read(reader, (int)stream.Length);
                }
                PS2AnyTwinsanitySM2 sourceSm2;
                using (var stream = pkg.OpenByPath($"{templatePath}.sm2"))
                {
                    if (stream is null) { error = $"Template level not found: {templatePath}.sm2"; return false; }
                    sourceSm2 = new PS2AnyTwinsanitySM2();
                    using var reader = new BinaryReader(stream);
                    sourceSm2.Read(reader, (int)stream.Length);
                }
                (rm2, sm2) = BlankSceneTemplate.CreateCleanTemplate(sourceRm2, sourceSm2, sceneName);
            }


            var destDir = GamePaths.OnDisk(savedChunksDir, GamePaths.Folder(destBasePath));
            Directory.CreateDirectory(destDir);

            var rm2Path = GamePaths.OnDisk(savedChunksDir, destBasePath + ".rm2");
            var sm2Path = GamePaths.OnDisk(savedChunksDir, destBasePath + ".sm2");
            WriteChunkAtomic(rm2Path, rm2.Write);
            WriteChunkAtomic(sm2Path, sm2.Write);

            rm2Rel = destBasePath + ".rm2";
            Log(blank
                ? $"Wrote a genuinely empty scene (no template) -> {rm2Rel}"
                : $"Wrote blank scene (template: {templatePath}) -> {rm2Rel}");
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            error = $"Failed to write scene: {ex.Message}";
            return false;
        }
    }

    private static void WriteChunkAtomic(string path, Action<BinaryWriter> writeAction)
    {
        var tmp = path + ".tmp";
        using (var fs = File.Create(tmp))
        using (var writer = new BinaryWriter(fs))
            writeAction(writer);
        File.Move(tmp, path, overwrite: true);
    }

    public void DeleteSavedScene(string rm2Rel)
    {
        string projectRoot = Path.GetDirectoryName(_scriptOut) ?? _extractedRoot; // Amedo 2026-11-22
        var files = LevelProjectFiles.For(projectRoot, _project is { IsNewGame: true }, rm2Rel);
        if (files.Count == 0) { Log($"{rm2Rel} has no saved copy — nothing to delete."); ScanLevels(); return; }
        var (folder, moved, failed) = LevelProjectFiles.MoveToDiscarded(files, projectRoot, GamePaths.FileNameWithoutExtension(rm2Rel), m => Log($"Delete: {m}"));
        Log($"Deleted {rm2Rel}: {moved} file(s) ({string.Join(", ", files.Select(f => f.Label).Distinct())}) moved to {Path.GetRelativePath(projectRoot, folder)}" +
            (failed > 0 ? $"; {failed} could not be moved, so a new scene with this name may still pick them up." : "; a new scene with this name starts clean."));
        ScanLevels();
    }

    private bool MoveSavedScene(string sourceRm2Rel, string newRelNoExt, out string? error, bool keepSource = false) // Amedo 2026-12-20
    {
        if (newRelNoExt.Length == 0) { error = "Enter a destination path."; return false; }

        var savedChunksDir = SavedChunksDir;
        var srcRm2 = GamePaths.OnDisk(savedChunksDir, sourceRm2Rel);
        var srcSm2 = Path.ChangeExtension(srcRm2, ".sm2");

        var destRm2 = GamePaths.OnDisk(savedChunksDir, newRelNoExt + ".rm2");
        var destSm2 = GamePaths.OnDisk(savedChunksDir, newRelNoExt + ".sm2");
        if (Path.GetFullPath(destRm2).Equals(Path.GetFullPath(srcRm2), StringComparison.OrdinalIgnoreCase))
        { error = "Source and destination are the same path."; return false; }

        try
        {
            bool hadDirectCopy = File.Exists(srcRm2);

            byte[] rm2Bytes;
            if (hadDirectCopy)
            {
                rm2Bytes = File.ReadAllBytes(srcRm2);
            }
            else
            {
                using var pkg = PackageReader.Open(PristineArchiveSource);
                pkg.ShadowDir = savedChunksDir;
                using var rm2Stream = pkg.OpenByPath(sourceRm2Rel);
                if (rm2Stream is null) { error = $"{sourceRm2Rel} not found (neither saved nor in the archive)."; return false; }
                using var ms = new MemoryStream();
                rm2Stream.CopyTo(ms);
                rm2Bytes = ms.ToArray();
            }

            Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2AnyTwinsanitySM2? sm2 = null;
            if (hadDirectCopy)
            {
                if (File.Exists(srcSm2))
                {
                    sm2 = new Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2AnyTwinsanitySM2();
                    using var fs = File.OpenRead(srcSm2);
                    using var reader = new BinaryReader(fs);
                    sm2.Read(reader, (int)fs.Length);
                }
            }
            else
            {
                using var pkg = PackageReader.Open(PristineArchiveSource);
                pkg.ShadowDir = savedChunksDir;
                var sourceSm2Rel = Path.ChangeExtension(sourceRm2Rel, ".sm2");
                using var sm2Stream = pkg.OpenByPath(sourceSm2Rel);
                if (sm2Stream is not null)
                {
                    sm2 = new Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2AnyTwinsanitySM2();
                    using var reader = new BinaryReader(sm2Stream);
                    sm2.Read(reader, (int)sm2Stream.Length);
                }
            }

            if (sm2 is not null)
            {
                var scenery = sm2.GetItem<Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.SM2.PS2AnyScenery>(
                    (uint)Twinsanity.TwinsanityInterchange.Enumerations.Constants.SCENERY_SECENERY_ITEM);
                if (scenery is not null) scenery.Name = newRelNoExt.Replace('\\', '/').ToLowerInvariant().Replace('/', '\\');
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destRm2)!);
            WriteChunkAtomic(destRm2, w => w.Write(rm2Bytes));
            if (sm2 is not null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(destSm2)!);
                WriteChunkAtomic(destSm2, sm2.Write);
            }

            if (keepSource) // Amedo 2026-12-20
            {
                var srcMarkers = GamePaths.OnDisk(CollisionMarkersDir, sourceRm2Rel[..^4] + ".json");
                if (File.Exists(srcMarkers))
                {
                    var destMarkers = GamePaths.OnDisk(CollisionMarkersDir, newRelNoExt + ".json");
                    Directory.CreateDirectory(Path.GetDirectoryName(destMarkers)!);
                    File.Copy(srcMarkers, destMarkers, overwrite: true);
                }
            }
            else if (hadDirectCopy)
            {
                File.Delete(srcRm2);
                if (File.Exists(srcSm2)) File.Delete(srcSm2);

                var srcMarkers = GamePaths.OnDisk(CollisionMarkersDir,
                    (sourceRm2Rel.EndsWith(".rm2", StringComparison.OrdinalIgnoreCase) ? sourceRm2Rel[..^4] : sourceRm2Rel) + ".json");
                if (File.Exists(srcMarkers))
                {
                    var destMarkers = GamePaths.OnDisk(CollisionMarkersDir, newRelNoExt + ".json");
                    Directory.CreateDirectory(Path.GetDirectoryName(destMarkers)!);
                    File.Copy(srcMarkers, destMarkers, overwrite: true);
                    File.Delete(srcMarkers);
                    var oldMarkersDir = Path.GetDirectoryName(srcMarkers);
                    if (oldMarkersDir is not null && Directory.Exists(oldMarkersDir) && Directory.GetFiles(oldMarkersDir).Length == 0
                        && Directory.GetDirectories(oldMarkersDir).Length == 0)
                        Directory.Delete(oldMarkersDir);
                }

                var srcDir = Path.GetDirectoryName(srcRm2);
                if (srcDir is not null && Directory.Exists(srcDir) && Directory.GetFiles(srcDir).Length == 0
                    && Directory.GetDirectories(srcDir).Length == 0)
                    Directory.Delete(srcDir);
            }
        }
        catch (Exception ex)
        {
            error = $"Move failed: {ex.Message}";
            return false;
        }

        Log(keepSource ? $"Duplicated {sourceRm2Rel} -> {newRelNoExt}.rm2/.sm2" : $"Moved {sourceRm2Rel} -> {newRelNoExt}.rm2/.sm2"); // Amedo 2026-12-20
        error = null;
        ScanLevels();
        return true;
    }

    private bool RenameSavedScene(string sourceRm2Rel, string rawNewName, out string? error)
    {
        var newName = SanitizeSceneName(rawNewName);
        if (newName.Length == 0) { error = "Enter a name (letters/digits/underscore)."; return false; }

        var dir = GamePaths.Folder(sourceRm2Rel);
        var destRel = GamePaths.Combine(dir, newName);
        return MoveSavedScene(sourceRm2Rel, destRel, out error);
    }

    private static string SanitizeSceneName(string raw)
    {
        var trimmed = raw.Trim();
        var chars = trimmed.Where(char.IsLetterOrDigit).ToArray();
        return new string(chars);
    }

    // Amedo 2026-09-22
    private string SavedChunksDir =>
        Path.Combine(Path.GetDirectoryName(_scriptOut) ?? _extractedRoot,
            _project is { IsNewGame: true } ? "SavedChunks_NewGame" : "SavedChunks");

    private string CollisionMarkersDir =>
        Path.Combine(Path.GetDirectoryName(_scriptOut) ?? _extractedRoot,
            _project is { IsNewGame: true } ? "CollisionMarkers_NewGame" : "CollisionMarkers");

    private string BackupBdPath => DiscBackup.BdPath(_scriptOut, _extractedRoot);
    private string BackupBhPath => Path.ChangeExtension(BackupBdPath, ".BH");

    private string PristineArchiveSource => DiscBackup.PristineSource(_scriptOut, _extractedRoot);

    private bool TryRestoreOriginalArchive(out string? error)
    {
        if (!File.Exists(BackupBdPath) || !File.Exists(BackupBhPath))
        { error = null; return true; }
        var liveBdPath = Path.Combine(_extractedRoot, "Crash6", "Crash.BD");
        var liveBhPath = Path.Combine(_extractedRoot, "Crash6", "Crash.BH");
        try
        {
            File.Copy(BackupBdPath, liveBdPath, overwrite: true);
            File.Copy(BackupBhPath, liveBhPath, overwrite: true);
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            error = $"Could not restore the original archive (is it open in PCSX2 or being built right now?): {ex.Message}";
            return false;
        }
    }
}
