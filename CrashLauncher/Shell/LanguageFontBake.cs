using System.Numerics;
using CrashEngine.Runtime.Region;
using CrashEngine.Runtime.Screen;

namespace CrashLauncher;

internal static class LanguageFontBake
{
    public static (int Styles, int Texts, int Files) Run(string crash6, string languageDirectory, string discLanguage, Action<string>? log)
    {
        var screen = GameScreen.Load(crash6, null, languageDirectory, discLanguage);
        if (screen.Font is not { } font) return (0, 0, 0);
        var texts = new List<string>();
        foreach (var file in new[] { screen.CodeTexts, screen.AgentLabTexts })
            for (int i = 0; i < (file?.Count ?? 0); i++) texts.Add(file![i]);
        if (screen.ReadCredits() is { } credits) texts.AddRange(credits.Split('\n').Select(l => l.TrimEnd('\r')));
        screen.Dispose();

        var cache = GameScreen.FontCacheDirectory(languageDirectory)!;
        if (Directory.Exists(cache))
            foreach (var old in Directory.GetFiles(cache, "*.bin")) File.Delete(old);

        var styles = TextStyles.Load(languageDirectory, log, RegionProfile.For(discLanguage));
        var quads = new List<GameFont.Quad>();
        int written = 0;
        var seen = new HashSet<string>();
        foreach (var style in styles.Objects.Values.Prepend(styles.Default))
        {
            if (!seen.Add(style.Key) || GameScreen.ResolveFont(languageDirectory, style.Font) is not { } path) continue;
            using var glyphs = TtfGlyphs.Load(path, style, log);
            if (glyphs is null) continue;
            foreach (var text in texts)
            {
                font.Layout(text, new Vector2(0.5f, 0.5f), Vector2.One, 0x22, quads, glyphs);
                quads.Clear();
            }
            if (glyphs.Version == 0) continue;
            glyphs.SaveCache(cache);
            written++;
        }
        return (seen.Count, texts.Count, written);
    }
}
