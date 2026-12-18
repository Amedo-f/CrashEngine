using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CrashEngine.Platform.Windows;

// Amedo 2026-12-17
[SupportedOSPlatform("windows")]
public static class GpuPreference
{
    private const string PreferencesKey = @"Software\Microsoft\DirectX\UserGpuPreferences";
    private const string AdaptersKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
    private static readonly Regex Discrete = new(@"NVIDIA|Radeon\s*(\(TM\)\s*)?(RX|Pro)\b|Arc(\(TM\))?\s*A\d", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public enum Result { Unchanged, Requested, Failed }

    // Amedo 2026-12-17
    public static Result RequestHighPerformance()
    {
        try
        {
            if (Environment.ProcessPath is not { } exe) return Result.Unchanged;
            if (Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase)) return Result.Unchanged;
            using var key = Registry.CurrentUser.CreateSubKey(PreferencesKey);
            string old = key.GetValue(exe) as string ?? "";
            if (old.Contains("GpuPreference=", StringComparison.OrdinalIgnoreCase)) return Result.Unchanged;
            key.SetValue(exe, old + "GpuPreference=2;");
            return Result.Requested;
        }
        catch
        {
            return Result.Failed;
        }
    }

    // Amedo 2026-12-17
    public static string? DiscreteAdapter()
    {
        try
        {
            using var cls = Registry.LocalMachine.OpenSubKey(AdaptersKey);
            if (cls is null) return null;
            foreach (var name in cls.GetSubKeyNames())
            {
                if (name.Length != 4 || !char.IsDigit(name[0])) continue;
                using var adapter = cls.OpenSubKey(name);
                if (adapter?.GetValue("DriverDesc") is string desc && IsDiscrete(desc)) return desc;
            }
        }
        catch { }
        return null;
    }

    public static bool IsDiscrete(string renderer) => Discrete.IsMatch(renderer);
}
