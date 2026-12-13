using System.Security.Cryptography;
using System.Text;
using CrashEngine.Platform;

namespace CrashEngine.Install;

// Amedo 2026-12-13
public static class ProjectLock
{
    public const string Hub = "CrashEngine.Hub";

    public static bool IsOpen(string folderOrTson) => NamedLock.IsHeld(Name(folderOrTson));

    public static bool Take(string folderOrTson) => NamedLock.Take(Name(folderOrTson));

    private static string Name(string folderOrTson)
    {
        string folder = folderOrTson.EndsWith(".tson", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(Path.GetFullPath(folderOrTson))! : Path.GetFullPath(folderOrTson);
        folder = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).ToUpperInvariant();
        return "CrashEngine.Project." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(folder)), 0, 16);
    }
}
