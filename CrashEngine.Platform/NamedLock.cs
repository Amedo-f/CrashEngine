using CrashEngine.Platform.Windows;

namespace CrashEngine.Platform;

// Amedo 2026-12-13
public static class NamedLock
{
    private static readonly List<Mutex> Held = [];

    public static bool IsHeld(string name)
    {
        if (!Mutex.TryOpenExisting(name, out var other)) return false;
        other.Dispose();
        return true;
    }

    public static bool Take(string name)
    {
        var mutex = new Mutex(false, name, out bool created);
        if (!created) { mutex.Dispose(); return false; }
        Held.Add(mutex);
        return true;
    }

    public static void ShowOtherInstance()
    {
        if (OperatingSystem.IsWindows()) WinWindows.ShowOtherInstance();
    }
}
