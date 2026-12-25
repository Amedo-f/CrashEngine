using System.Numerics;
using ImGuiNET;

namespace CrashLauncher;

// Amedo 2026-12-21
public sealed partial class GameScene
{
    private static string ViewsMergedFile => Path.Combine(AppContext.BaseDirectory, "editor_views_merged.txt");

    private bool? _viewsMerged;
    private bool _mergedShowsGame;

    private bool ViewsMerged => _viewsMerged ??= File.Exists(ViewsMergedFile);

    private bool MergedAway(ViewWindow window) => ViewsMerged && window == ViewWindow.Game;

    private ViewWindow ShownIn(ViewWindow window) =>
        ViewsMerged && window == ViewWindow.Scene && _mergedShowsGame ? ViewWindow.Game : window;

    private void SetViewsMerged(bool merged)
    {
        if (merged == ViewsMerged) return;
        _viewsMerged = merged;
        if (merged) SetMergedShowsGame(_liveView == ViewWindow.Game);
        else FocusView(_mergedShowsGame ? ViewWindow.Game : ViewWindow.Scene);
        try
        {
            if (merged) File.WriteAllText(ViewsMergedFile, "merged");
            else File.Delete(ViewsMergedFile);
        }
        catch (Exception e) { _browser.Log($"Merged views setting couldn't be saved: {e.Message}"); }
    }

    private void SetMergedShowsGame(bool game)
    {
        _mergedShowsGame = game;
        _viewTab = game ? ViewTab.Game : ViewTab.Scene;
        FocusView(game ? ViewWindow.Game : ViewWindow.Scene);
    }

    private void DrawViewMergeMenu(ViewWindow window)
    {
        if (window is not (ViewWindow.Scene or ViewWindow.Game) || !ImGui.BeginPopupContextItem("##viewmerge")) return;
        if (!ViewsMerged)
        {
            if (ImGui.MenuItem("Merge Scene and Game")) SetViewsMerged(true);
        }
        else
        {
            if (ImGui.MenuItem("Game Camera", "F7", _mergedShowsGame)) SetMergedShowsGame(!_mergedShowsGame);
            if (ImGui.MenuItem("Split Scene and Game")) SetViewsMerged(false);
        }
        ImGui.EndPopup();
    }

    private void DrawMergedViewToolbar(Vector2 origin, float width)
    {
        var dl = ImGui.GetWindowDrawList();
        dl.AddRectFilled(origin, origin + new Vector2(width, WorkspaceTabHeight), ImGui.GetColorU32(ImGuiCol.TabActive));
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(ImGui.GetStyle().FramePadding.X, 2f));
        ImGui.SetCursorScreenPos(new Vector2(origin.X + 6f, origin.Y + (WorkspaceTabHeight - ImGui.GetFrameHeight()) * 0.5f));
        bool game = _mergedShowsGame;
        if (ToolbarToggle("Game Camera##mergedgame", ref game,
                "On: this view shows the game camera, as the Game view does. Off: the editor camera, as Scene.\n" +
                "F7 switches too. Right-click the tab to split Scene and Game again."))
            SetMergedShowsGame(game);
        float used = ImGui.GetItemRectMax().X + 6f - origin.X;
        ImGui.PopStyleVar();
        if (_mergedShowsGame) DrawGameViewToolbar(origin + new Vector2(used, 0f), width - used);
        else ImGui.SetCursorScreenPos(new Vector2(origin.X, origin.Y + WorkspaceTabHeight));
    }
}
