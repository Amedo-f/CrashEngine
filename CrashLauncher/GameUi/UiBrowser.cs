using ImGuiNET;
using System.Numerics;

namespace CrashLauncher;

public sealed partial class GameScene
{
    private static readonly string[] UiCategories = { "Start Menu", "Boot Sequence", "Legal / Copyright", "Loading Screens", "Level Titles", "Icons", "Decal", "Fonts", "FMV / Cutscenes", "Effects" };
    private string _uiCategory = "Loading Screens";

    private void DrawUiBrowser()
    {
        DrawUiZoomOverlay();
        if (!_showUiBrowser || _uiCategory != "Start Menu") ForgetUiMenu();
        if (!_showUiBrowser) return;

        ImGui.SetNextWindowSize(new Vector2(720f, 520f), ImGuiCond.FirstUseEver);
        if (!_windowChrome.Begin("UI Browser##uibrowser", ref _showUiBrowser)) { ForgetUiMenu(); return; }

        ImGui.BeginChild("##uiCatList", new Vector2(170f, -1f), ImGuiChildFlags.Border);
        foreach (var cat in UiCategories)
            if (ImGui.Selectable(cat, _uiCategory == cat))
                _uiCategory = cat;
        ImGui.EndChild();

        ImGui.SameLine();
        ImGui.BeginChild("##uiContent", Vector2.Zero, ImGuiChildFlags.Border);
        switch (_uiCategory)
        {
            case "Start Menu":
                DrawUiStartMenu();
                break;
            case "Boot Sequence":
                DrawUiBootSequence();
                break;
            case "Legal / Copyright":
                DrawUiLegal();
                break;
            case "Loading Screens":
                DrawUiAssets(new[]
                {
                    @"Language\Loading\Loading1.psm",
                    @"Language\Loading\Loading2.psm",
                    @"Language\Loading\Loading3.psm",
                }, UiAssetKind.TiledPicture);
                break;
            case "Level Titles":
                DrawUiLevelTitles();
                break;
            case "Icons":
                DrawUiAssets(new[] { @"Startup\Icons.psm" }, flipV: true);
                break;
            case "Decal":
                DrawUiAssets(new[] { @"Startup\Decal.ptc" }, UiAssetKind.Ptc, flipV: true);
                break;
            case "Fonts":
                DrawUiAssets(new[] { @"Startup\Fonts\Arial.psf", System.IO.File.Exists(System.IO.Path.Combine(_extractedRoot, CrashEngine.Runtime.PlaySettings.PalExe)) ? CrashEngine.Runtime.Screen.GameScreen.PalFontPath : CrashEngine.Runtime.Screen.GameScreen.FontPath }, UiAssetKind.Psf, flipV: true); // Amedo
                break;
            case "FMV / Cutscenes":
                DrawUiFmvList();
                break;
            case "Effects":
                DrawEffectsBrowser();
                break;
        }
        ImGui.EndChild();

        ImGui.End();
    }
}
