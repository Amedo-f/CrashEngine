using System.Runtime.InteropServices;

namespace CrashEngine.Platform.Linux;

// Amedo 2026-12-14
public static unsafe class LinuxFloatControl
{
    [DllImport("libc", EntryPoint = "fegetenv")] private static extern int BionicGet(out ulong env);
    [DllImport("libc", EntryPoint = "fesetenv")] private static extern int BionicSet(in ulong env);
    [DllImport("libc.so.6", EntryPoint = "fegetenv")] private static extern int GlibcGet(byte* env);
    [DllImport("libc.so.6", EntryPoint = "fesetenv")] private static extern int GlibcSet(byte* env);

    private const ulong Arm64FlushToZero = 1ul << 24; // FPCR.FZ: bionic's arm64 fenv_t = { FPCR, FPSR }
    private const uint X64DenormalsAreZero = 0x8040;  // MXCSR DAZ + FTZ: glibc's x86-64 fenv_t, at + 28
    private const int GlibcEnvSize = 32;

    // Amedo 2026-12-14
    public static Action? FlushDenormalsBionicArm64()
    {
        if (BionicGet(out ulong old) != 0) return null;
        if (BionicSet(old | Arm64FlushToZero) != 0) return null;
        return () => BionicSet(old);
    }

    // Amedo 2026-12-14
    public static Action? FlushDenormalsGlibcX64()
    {
        var old = new byte[GlibcEnvSize];
        byte* env = stackalloc byte[GlibcEnvSize];
        if (GlibcGet(env) != 0) return null;
        new ReadOnlySpan<byte>(env, GlibcEnvSize).CopyTo(old);
        *(uint*)(env + 28) |= X64DenormalsAreZero;
        if (GlibcSet(env) != 0) return null;
        return () => { fixed (byte* keep = old) GlibcSet(keep); };
    }
}
