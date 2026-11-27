namespace CrashLauncher;

public static partial class BuildIsoToPS2
{
    internal readonly record struct PatchEdit(int FileOffset, byte[] NewBytes);
    internal readonly record struct BootPatchDef(string ExeName, string Name, string Description, PatchEdit[] Edits, string AppliedLog)
    {
        public string[]? Supersedes { get; init; } // Amedo 2026-09-24
    }

    internal static readonly BootPatchDef[] BootPatches =
    {
        new(
            "SLES_525.68",
            "Skip intro videos",
            "Skips the Vivendi and Traveller's Tales videos at startup.",
            new[]
            {
                new PatchEdit(0x784DC, new byte[] { 0x01, 0x00, 0x02, 0x34 }),
                new PatchEdit(0x78504, new byte[] { 0x01, 0x00, 0x02, 0x34 }),
            },
            "intro videos skipped"),
        new(
            "SLES_525.68",
            "Skip Legal screen (known issue)",
            "Known issue: also removes a small image from in-game loading screens. Not recommended.",
            new[] { new PatchEdit(0x74B98, new byte[] { 0x00, 0x00, 0x00, 0x00 }) },
            "Legal screen skipped"),

        new(
            "SLUS_209.09",
            "Skip intro videos",
            "Skips the Vivendi and Traveller's Tales videos at startup.",
            new[]
            {
                new PatchEdit(0x783CC, new byte[] { 0x01, 0x00, 0x02, 0x34 }),
                new PatchEdit(0x783F4, new byte[] { 0x01, 0x00, 0x02, 0x34 }),
            },
            "intro videos skipped"),

        // Amedo 2026-09-24
        new(
            "SLUS_209.09",
            "Boot straight into the game",
            "Skips the title screen and main menu and starts in the level you build from. Also skips the intro videos.",
            new[]
            {
                new PatchEdit(0x783CC, new byte[] { 0x01, 0x00, 0x02, 0x34 }),
                new PatchEdit(0x783F4, new byte[] { 0x03, 0x5A, 0x0B, 0x0C }),
                new PatchEdit(0x1D780C, new byte[]
                {
                    0x2D, 0x90, 0xE0, 0x03,
                    0x00, 0x05, 0x24, 0x26,
                    0x31, 0x00, 0x05, 0x3C,
                    0xE2, 0x0F, 0x08, 0x0C,
                    0x00, 0xBB, 0xA5, 0x8C,
                    0x08, 0x00, 0x40, 0x02,
                    0x01, 0x00, 0x02, 0x24,
                }),
            },
            "the game now starts in the level you build from")
        { Supersedes = new[] { "Skip intro videos" } },

        // Amedo 2026-09-24
        new(
            "SLUS_209.09",
            "Hide memory card check screen",
            "Hides the memory card check screen and doesn't wait for it. The check still runs, but the in-game saving panel won't show.",
            new[]
            {
                new PatchEdit(0x74CCC, new byte[] { 0x00, 0x00, 0x00, 0x00 }),
                new PatchEdit(0x1A067C, new byte[] { 0x00, 0x00, 0x00, 0x00 }),
            },
            "memory card check screen hidden"),

        // Amedo
        new(
            "SLES_525.68",
            "Boot straight into the game",
            "Skips the title screen and main menu and starts in the level you build from. Also skips the intro videos.",
            new[]
            {
                new PatchEdit(0x784DC, new byte[] { 0x01, 0x00, 0x02, 0x34 }),
                new PatchEdit(0x78504, new byte[] { 0xE3, 0x5A, 0x0B, 0x0C }),
                new PatchEdit(0x1D7B8C, new byte[]
                {
                    0x2D, 0x90, 0xE0, 0x03,
                    0x10, 0x05, 0x24, 0x26,
                    0x31, 0x00, 0x05, 0x3C,
                    0xC6, 0x11, 0x08, 0x0C,
                    0x80, 0xBE, 0xA5, 0x8C,
                    0x08, 0x00, 0x40, 0x02,
                    0x01, 0x00, 0x02, 0x24,
                }),
            },
            "the game now starts in the level you build from")
        { Supersedes = new[] { "Skip intro videos" } },

        // Amedo
        new(
            "SLES_525.68",
            "Hide memory card check screen",
            "Hides the memory card check screen and doesn't wait for it. The check still runs, but the in-game saving panel won't show.",
            new[]
            {
                new PatchEdit(0x74CF4, new byte[] { 0x00, 0x00, 0x00, 0x00 }),
                new PatchEdit(0x1A0ED4, new byte[] { 0x00, 0x00, 0x00, 0x00 }),
            },
            "memory card check screen hidden"),
    };
}
