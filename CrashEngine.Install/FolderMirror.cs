namespace CrashEngine.Install;

// Amedo 2026-12-21
public static class FolderMirror
{
    public static int Copy(string from, string to)
    {
        if (!Directory.Exists(from)) throw new DirectoryNotFoundException($"Folder not found: {from}");
        Directory.CreateDirectory(to);
        var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int copied = 0;
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(from, file);
            keep.Add(rel);
            var source = new FileInfo(file);
            var target = new FileInfo(Path.Combine(to, rel));
            if (target.Exists && target.Length == source.Length && target.LastWriteTimeUtc == source.LastWriteTimeUtc) continue;
            Directory.CreateDirectory(target.DirectoryName!);
            File.Copy(source.FullName, target.FullName, overwrite: true);
            File.SetLastWriteTimeUtc(target.FullName, source.LastWriteTimeUtc);
            copied++;
        }
        foreach (var file in Directory.GetFiles(to, "*", SearchOption.AllDirectories))
            if (!keep.Contains(Path.GetRelativePath(to, file))) File.Delete(file);
        foreach (var dir in Directory.GetDirectories(to, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length))
            if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
        return copied;
    }

    public static void Remove(string folder)
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }
}
