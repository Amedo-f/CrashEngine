using CrashEngine.Core;
using CrashEngine.Importer;
using ImGuiNET;

namespace CrashLauncher;

public sealed partial class GameScene
{
    private static readonly string[] UiLanguages = { "English", "French", "German", "Italian", "Spanish" };
    private string _uiLanguage = "English";
    private readonly Dictionary<string, List<string>?> _uiArchiveListCache = new();

    private void DrawUiBootSequence()
    {
        ImGui.TextWrapped("Boot order:");
        ImGui.Separator();

        DrawUiBootPatch();
        ImGui.Separator();
        DrawUiLegalBlackout();
        ImGui.Separator();

        ImGui.Text("1. Legal / Copyright screen");
        DrawUiAssets(GetLegalPsmPaths(), UiAssetKind.TiledPicture); // Amedo 2026-09-24

        ImGui.Spacing();
        ImGui.Text("2. Vivendi Universal splash (video)");
        DrawUiVideoPlaceholder(@"FMV\VIVENDI.PSS");

        ImGui.Spacing();
        ImGui.Text("3. Traveller's Tales logo (video)");
        DrawUiVideoPlaceholder(@"FMV\TTIDENT.PSS");

        ImGui.Spacing();
        ImGui.Text("4. Loading screen");
        DrawUiAssets(new[] { @"Language\Loading\Loading1.psm" }, UiAssetKind.TiledPicture);
    }

    private void DrawUiVideoPlaceholder(string relativePath)
    {
        var full = GamePaths.OnDisk(_extractedRoot, relativePath);
        if (System.IO.File.Exists(full))
        {
            var info = new System.IO.FileInfo(full);
            ImGui.TextDisabled($"  {relativePath}  ({info.Length / 1024.0 / 1024.0:F1} MB)");
            if (ImGui.Button($"Play (external player)##bootplay_{relativePath}"))
                PlayFmvExternal(full);
        }
        else
        {
            ImGui.TextDisabled($"  {relativePath} — not found at this disc path.");
        }
    }

    private void DrawUiLanguageCombo(string id)
    {
        ImGui.SetNextItemWidth(160f);
        if (ImGui.BeginCombo(id, _uiLanguage))
        {
            foreach (var l in UiLanguages)
                if (ImGui.Selectable(l, l == _uiLanguage))
                    _uiLanguage = l;
            ImGui.EndCombo();
        }
    }

    private void DrawUiLegal()
    {
        DrawUiLanguageCombo("##uiLegalLang");
        ImGui.Separator();
        DrawUiAssets(GetLegalPsmPaths(), UiAssetKind.TiledPicture); // Amedo 2026-09-24
    }

    private void DrawUiLevelTitles()
    {
        DrawUiLanguageCombo("##uiLang");
        ImGui.Separator();

        var files = ListUiArchive(_uiLanguage, $@"Language\Titles\{_uiLanguage}\", extension: null);
        if (files is null) { ImGui.TextDisabled("(couldn't list files)"); return; }
        if (files.Count == 0) { ImGui.TextDisabled("(no title cards found for this language)"); return; }

        foreach (var path in files)
        {
            var name = System.IO.Path.GetFileNameWithoutExtension(path);
            if (ImGui.CollapsingHeader(name + "##uititle"))
                DrawUiAssets(new[] { path }, flip180: true);
        }
    }

    // Amedo 2026-09-24
    private List<string> GetLegalPsmPaths() =>
        ListUiArchive("__legal__", @"Language\Legal\", ".psm") ?? new List<string>();

    private List<string>? ListUiArchive(string cacheKey, string prefix, string? extension)
    {
        if (_uiArchiveListCache.TryGetValue(cacheKey, out var cached)) return cached;
        List<string>? list = null;
        try
        {
            using var pkg = PackageReader.Open(_extractedRoot);
            list = pkg.Records.Select(r => r.Path.TrimStart('\\'))
                .Where(p => p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                            (extension is null || p.EndsWith(extension, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex) { _browser.Log($"UI Browser: {ex.Message}"); }
        _uiArchiveListCache[cacheKey] = list;
        return list;
    }
}
