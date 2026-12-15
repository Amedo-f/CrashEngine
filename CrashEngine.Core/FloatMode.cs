using System.Runtime.CompilerServices;
using CrashEngine.Platform;

namespace CrashEngine.Core;

// Amedo 2026-12-14
public static class FloatMode
{
    [ThreadStatic] private static bool _asked, _on;

    public static bool On => _on;

    // Amedo 2026-12-14
    public static void UseEeMode()
    {
        if (_asked) return;
        _asked = true;
        if (FloatControl.FlushDenormals() is not { } undo) return;
        if (Works()) _on = true;
        else undo();
    }

    // Amedo 2026-12-14
    private static bool Works() =>
        !Below(Bits(0x80400000u), 0f) && Twice(Bits(0x00400000u)) == 0f &&
        BitConverter.SingleToUInt32Bits(Divide(1f, 3f)) == 0x3EAAAAABu && Divide(3f, 2f) == 1.5f;

    [MethodImpl(MethodImplOptions.NoInlining)] private static float Bits(uint u) => BitConverter.UInt32BitsToSingle(u);
    [MethodImpl(MethodImplOptions.NoInlining)] private static bool Below(float a, float b) => a < b;
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Twice(float a) => a * 2f;
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Divide(float a, float b) => a / b;
}
