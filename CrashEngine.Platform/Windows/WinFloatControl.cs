using System.Runtime.InteropServices;

namespace CrashEngine.Platform.Windows;

// Amedo 2026-12-14
public static class WinFloatControl
{
    [DllImport("ucrtbase.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int _controlfp_s(out uint current, uint newControl, uint mask);

    private const uint DenormalFlush = 0x01000000, DenormalMask = 0x03000000; // _DN_FLUSH, _MCW_DN

    // Amedo 2026-12-14
    public static Action? FlushDenormals()
    {
        if (_controlfp_s(out uint old, 0, 0) != 0) return null;
        if (_controlfp_s(out _, DenormalFlush, DenormalMask) != 0) return null;
        return () => _controlfp_s(out _, old, DenormalMask);
    }
}
