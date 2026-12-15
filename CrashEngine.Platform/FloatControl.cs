using System.Runtime.InteropServices;
using CrashEngine.Platform.Linux;
using CrashEngine.Platform.Windows;

namespace CrashEngine.Platform;

// Amedo 2026-12-14
public static class FloatControl
{
    // Amedo 2026-12-14
    public static Action? FlushDenormals()
    {
        var arch = RuntimeInformation.ProcessArchitecture;
        try
        {
            if (OperatingSystem.IsWindows() && arch == Architecture.X64) return WinFloatControl.FlushDenormals();
            if (OperatingSystem.IsAndroid() && arch == Architecture.Arm64) return LinuxFloatControl.FlushDenormalsBionicArm64();
            if (OperatingSystem.IsLinux() && arch == Architecture.X64) return LinuxFloatControl.FlushDenormalsGlibcX64();
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { }
        return null;
    }
}
