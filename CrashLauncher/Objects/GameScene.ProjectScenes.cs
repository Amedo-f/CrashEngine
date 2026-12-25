using CrashEngine.Core;
using ImGuiNET;
using System.Numerics;

namespace CrashLauncher;

// Amedo 2026-11-12
public sealed partial class GameScene
{
    private sealed record SceneFile(string Rm2, string Folder, string Name, bool Edited, bool User);

    private const string LevelsRoot = @"Levels\";
    private const string SceneDragType = "CE_SCENE";

    private string _assetsScenesFolder = "";
    private string? _assetsSelectedScene;
    private string? _assetsSelectedFolder; // Amedo 2026-12-20
    private List<SceneFile>? _sceneFiles;

    private string? _renameScene;
    private string? _renameFolder;
    private string _renameBuffer = "";
    private bool _renameFocus;
    private string? _deleteScene;
    private string? _deleteFolder;
    private bool _deleteAsk;
    private string? _draggedScene;
    private string? _scenesError;
    private bool _projectScenesFocused;

    private List<SceneFile> SceneFiles()
    {
        SyncWithBrowser();
        if (_sceneFiles is not null) return _sceneFiles;
        var saved = SavedChunksDir;
        _sceneFiles = _browser.VisibleScenes()
            .Select(rm2 => new SceneFile(rm2, GamePaths.Folder(ShownPath(rm2)), GamePaths.FileNameWithoutExtension(rm2),
                File.Exists(GamePaths.OnDisk(saved, rm2)), _browser.IsUserScene(rm2))) // Amedo 2026-12-20
            .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return _sceneFiles;
    }

    private static string ShownPath(string rel) =>
        rel.StartsWith(LevelsRoot, StringComparison.OrdinalIgnoreCase) ? rel[LevelsRoot.Length..] : rel;

    // Amedo 2026-12-20
    private string RealFolder(string shown)
    {
        if (shown.Length == 0) return "Levels";
        if (SceneFiles().Any(s => s.Rm2.StartsWith(LevelsRoot + shown + "\\", StringComparison.OrdinalIgnoreCase))) return LevelsRoot + shown;
        if (SceneFiles().Any(s => s.Rm2.StartsWith(shown + "\\", StringComparison.OrdinalIgnoreCase))) return shown;
        return LevelsRoot + shown;
    }

    private List<string> SceneSubFolders(string folder)
    {
        var prefix = folder.Length == 0 ? "" : folder + "\\";
        var shownFolders = SceneFiles().Select(s => s.Folder)
            .Concat(_browser.SavedFolders().Where(f => !f.Equals("Levels", StringComparison.OrdinalIgnoreCase)).Select(ShownPath)); // Amedo 2026-12-20
        return shownFolders
            .Where(f => f.Length > prefix.Length && f.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(f => f[prefix.Length..].Split('\\')[0])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private void OpenSceneFromProject(string rm2)
    {
        if (!rm2.Equals(_rm2, StringComparison.OrdinalIgnoreCase)) _pendingOpenLevelPath = rm2;
    }

    private void ToggleNewGame()
    {
        var current = _rm2;
        LeaveScene(() =>
        {
            _browser.SetNewGame(!_browser.IsNewGame);
            _browser.OpenLevel(_browser.IsVisible(current) ? current : _browser.StartScene);
        });
    }

    private void DrawScenesBreadcrumb()
    {
        ImGui.SameLine(); ImGui.TextDisabled(">"); ImGui.SameLine();
        if (ImGui.SmallButton("Scenes")) GoToAssets(AssetsView.Scenes);
        SceneDropTarget(""); // Amedo 2026-12-20
        if (_assetsScenesFolder.Length > 0)
        {
            var segs = _assetsScenesFolder.Split('\\');
            var accum = "";
            for (int i = 0; i < segs.Length; i++)
            {
                accum = i == 0 ? segs[i] : accum + "\\" + segs[i];
                ImGui.SameLine(); ImGui.TextDisabled(">"); ImGui.SameLine();
                if (ImGui.SmallButton($"{segs[i]}##scrumb{i}"))
                {
                    _assetsScenesFolder = accum;
                    _assetsLevel = ""; _assetsCategory = ""; _assetsFilter = "";
                }
                SceneDropTarget(accum); // Amedo 2026-12-20
            }
        }
        if (_assetsLevel.Length > 0)
        {
            ImGui.SameLine(); ImGui.TextDisabled(">"); ImGui.SameLine();
            if (ImGui.SmallButton(GamePaths.FileName(_assetsLevel))) { _assetsCategory = ""; _assetsFilter = ""; } // Amedo 2026-11-14
        }
        if (_assetsCategory.Length > 0)
        {
            ImGui.SameLine(); ImGui.TextDisabled(">");
            ImGui.SameLine();
            ImGui.TextUnformatted(_assetsCategory);
        }
    }

    private void DrawScenesFolder()
    {
        DrawMoveBanner();
        if (_scenesError is { } err) // Amedo 2026-12-20
        {
            ImGui.TextColored(new Vector4(1f, 0.4f, 0.4f, 1f), err);
            ImGui.SameLine();
            if (ImGui.SmallButton("OK##sceneserr")) _scenesError = null;
        }

        const float cell = 84f;
        float avail = ImGui.GetContentRegionAvail().X;
        int columns = Math.Max(1, (int)(avail / (cell + 8f)));
        int col = 0;
        void Wrap() { if (++col < columns) ImGui.SameLine(); else col = 0; }

        bool searching = !string.IsNullOrWhiteSpace(_assetsFilter);
        if (!searching)
            foreach (var sub in SceneSubFolders(_assetsScenesFolder))
            {
                DrawSceneFolderTile(sub, cell);
                Wrap();
            }

        var scenes = searching
            ? SceneFiles().Where(s => s.Rm2.Contains(_assetsFilter, StringComparison.OrdinalIgnoreCase))
            : SceneFiles().Where(s => s.Folder.Equals(_assetsScenesFolder, StringComparison.OrdinalIgnoreCase));
        foreach (var scene in scenes)
        {
            DrawSceneTile(scene, cell);
            Wrap();
        }
        if (col != 0) ImGui.NewLine();

        if (ImGui.BeginPopupContextWindow("##scenesctx", ImGuiPopupFlags.MouseButtonRight | ImGuiPopupFlags.NoOpenOverItems))
        {
            if (ImGui.MenuItem("New Scene")) CreateSceneHere(_assetsScenesFolder); // Amedo 2026-12-20
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(LevelBrowserScene.NewSceneHelp);
            if (ImGui.MenuItem("New Folder")) CreateFolderHere(_assetsScenesFolder);
            ImGui.Separator();
            if (ImGui.MenuItem("Show in Explorer")) ShowInExplorer(RealFolder(_assetsScenesFolder));
            if (_browser.HasProject && ImGui.MenuItem("Add Scene (claim a level slot)...")) _browser.StartClaim();
            ImGui.EndPopup();
        }

        _projectScenesFocused = ImGui.IsWindowFocused(ImGuiFocusedFlags.RootAndChildWindows);
        HandleScenesKeys();
        DrawSceneDeletePopup();
    }

    private void DrawMoveBanner()
    {
        if (_browser.MovingScene is { } moving)
        {
            ImGui.TextColored(new Vector4(0.4f, 0.8f, 1f, 1f), $"Moving {GamePaths.FileNameWithoutExtension(moving)}: click a folder to move it inside, or a scene to replace it.");
            ImGui.SameLine();
            if (ImGui.SmallButton("Cancel Move")) _browser.CancelMove();
        }
        if (_browser.MoveError is { } error)
            ImGui.TextColored(new Vector4(1f, 0.4f, 0.4f, 1f), error);
    }

    private void DrawSceneFolderTile(string name, float cell)
    {
        var path = _assetsScenesFolder.Length == 0 ? name : _assetsScenesFolder + "\\" + name;
        bool moving = _browser.MovingScene is not null;
        bool selected = path.Equals(_assetsSelectedFolder, StringComparison.OrdinalIgnoreCase);
        ImGui.PushID("scnfld_" + name);
        ImGui.BeginGroup();
        var tilePos = ImGui.GetCursorScreenPos();
        if (DrawFolderTile("##btn", cell))
        {
            if (moving) _browser.MoveInto(RealFolder(path));
            else { _assetsSelectedFolder = path; _assetsSelectedScene = null; } // Amedo 2026-12-20
        }
        if (selected) ImGui.GetWindowDrawList().AddRect(tilePos, tilePos + new Vector2(cell, cell), ImGui.GetColorU32(ImGuiCol.HeaderActive), 4f, ImDrawFlags.None, 2f);
        if (ImGui.IsItemHovered())
        {
            if (moving) ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            else if (ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left)) EnterSceneFolder(path);
        }
        SceneDropTarget(path);
        if (!moving && ImGui.BeginPopupContextItem("##ctx"))
        {
            _assetsSelectedFolder = path; _assetsSelectedScene = null;
            bool originals = _browser.FolderHasOriginals(RealFolder(path));
            if (ImGui.MenuItem("Open")) EnterSceneFolder(path);
            if (ImGui.MenuItem("New Scene Inside")) CreateSceneHere(path);
            if (ImGui.MenuItem("New Folder Inside")) CreateFolderHere(path);
            ImGui.Separator();
            if (ImGui.MenuItem("Rename", "F2", false, !originals)) BeginRenameFolder(path);
            if (ImGui.MenuItem("Delete", "Del", false, !originals)) AskDeleteFolder(path);
            if (originals && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip("Holds original levels: other levels load them by their path, so it can't be renamed or deleted.");
            ImGui.Separator();
            if (ImGui.MenuItem("Show in Explorer")) ShowInExplorer(RealFolder(path));
            if (_browser.HasProject && ImGui.MenuItem("Add Scene (claim a level slot)...")) _browser.StartClaim();
            ImGui.EndPopup();
        }
        if (path.Equals(_renameFolder, StringComparison.OrdinalIgnoreCase)) DrawRenameBox(cell);
        else ImGui.TextWrapped(name);
        ImGui.EndGroup();
        ImGui.PopID();
    }

    private void DrawSceneTile(SceneFile scene, float cell)
    {
        bool open = scene.Rm2.Equals(_rm2, StringComparison.OrdinalIgnoreCase);
        bool moving = _browser.MovingScene is not null;
        ImGui.PushID("scn_" + scene.Rm2);
        ImGui.BeginGroup();
        if (DrawSceneIcon("##btn", cell, open, scene.Rm2.Equals(_assetsSelectedScene, StringComparison.OrdinalIgnoreCase)))
        {
            if (moving) _browser.MoveOnto(scene.Rm2);
            else { _assetsSelectedScene = scene.Rm2; _assetsSelectedFolder = null; } // Amedo 2026-12-20
        }
        if (ImGui.IsItemHovered())
        {
            if (moving) ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            else if (ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left)) OpenSceneFromProject(scene.Rm2);
            ImGui.SetTooltip(scene.Rm2 + (open ? "\nOpen now" : "\nDouble-click to open") + (scene.Edited ? "\nHas saved edits" : "") +
                             (scene.User ? "" : "\nOriginal level")); // Amedo 2026-12-20
        }
        if (!moving && scene.User && !open && ImGui.BeginDragDropSource()) // Amedo 2026-12-20
        {
            ImGui.SetDragDropPayload(SceneDragType, IntPtr.Zero, 0);
            _draggedScene = scene.Rm2;
            ImGui.TextUnformatted($"Move {scene.Name}");
            ImGui.EndDragDropSource();
        }
        if (!moving) DrawSceneMenu(scene, open);
        if (scene.Rm2.Equals(_renameScene, StringComparison.OrdinalIgnoreCase)) DrawRenameBox(cell);
        else ImGui.TextWrapped(scene.Edited && !scene.User ? scene.Name + " *" : scene.Name);
        ImGui.EndGroup();
        ImGui.PopID();
    }

    private void DrawSceneMenu(SceneFile scene, bool open)
    {
        if (!ImGui.BeginPopupContextItem("##ctx")) return;
        _assetsSelectedScene = scene.Rm2; _assetsSelectedFolder = null; // Amedo 2026-12-20
        if (ImGui.MenuItem("Open", "Enter", false, !open)) OpenSceneFromProject(scene.Rm2);
        if (ImGui.MenuItem("Browse Scenery"))
        {
            _assetsScenesFolder = scene.Folder;
            _assetsLevel = scene.Rm2[..^4];
            _assetsCategory = ""; _assetsFilter = "";
        }
        ImGui.Separator();
        if (ImGui.MenuItem("Duplicate", "Ctrl+D")) DuplicateScene(scene.Rm2); // Amedo 2026-12-20
        ImGui.BeginDisabled(open);
        if (scene.User)
        {
            if (ImGui.MenuItem("Rename", "F2")) BeginRenameScene(scene.Rm2);
            if (ImGui.MenuItem("Move...")) _browser.StartMove(scene.Rm2);
            if (ImGui.MenuItem("Delete", "Del")) AskDeleteScene(scene.Rm2);
        }
        else
        {
            if (ImGui.MenuItem("Revert to Original", null, false, scene.Edited)) _browser.DeleteSavedScene(scene.Rm2);
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip("An original level: other levels load it by its path, so it stays where it is.\nDuplicate it to make your own copy.");
        }
        if (_browser.IsClaimed(scene.Rm2) && ImGui.MenuItem("Unclaim (restore original)")) _browser.Unclaim(scene.Rm2);
        ImGui.EndDisabled();
        if (open) ImGui.TextDisabled("Open another scene to change this one's file.");
        ImGui.Separator();
        if (ImGui.MenuItem("Show in Explorer")) ShowInExplorer(GamePaths.Folder(scene.Rm2));
        ImGui.EndPopup();
    }

    // Amedo 2026-12-20
    private void EnterSceneFolder(string path)
    {
        _assetsScenesFolder = path;
        _assetsSelectedFolder = null;
        _assetsSelectedScene = null;
    }

    private void CreateSceneHere(string shownFolder)
    {
        if (_browser.CreateSceneIn(RealFolder(shownFolder), out var rm2, out var err) && rm2 is not null)
        {
            _sceneFiles = null;
            _assetsScenesFolder = shownFolder;
            BeginRenameScene(rm2);
        }
        else _scenesError = err;
    }

    private void CreateFolderHere(string shownFolder)
    {
        if (_browser.CreateFolderIn(RealFolder(shownFolder), out var err) is { } created)
        {
            _sceneFiles = null;
            _assetsScenesFolder = shownFolder;
            BeginRenameFolder(ShownPath(created));
        }
        else _scenesError = err;
    }

    private void BeginRenameScene(string rm2)
    {
        _assetsSelectedScene = rm2; _assetsSelectedFolder = null;
        _renameScene = rm2; _renameFolder = null;
        _renameBuffer = GamePaths.FileNameWithoutExtension(rm2);
        _renameFocus = true;
    }

    private void BeginRenameFolder(string shownPath)
    {
        _assetsSelectedFolder = shownPath; _assetsSelectedScene = null;
        _renameFolder = shownPath; _renameScene = null;
        _renameBuffer = shownPath.Split('\\')[^1];
        _renameFocus = true;
    }

    private void DrawRenameBox(float cell)
    {
        ImGui.SetNextItemWidth(cell);
        if (_renameFocus) { ImGui.SetKeyboardFocusHere(); _renameFocus = false; }
        bool enter = ImGui.InputText("##rename", ref _renameBuffer, 64, ImGuiInputTextFlags.EnterReturnsTrue | ImGuiInputTextFlags.AutoSelectAll);
        if (enter || ImGui.IsItemDeactivatedAfterEdit()) CommitRename();
        else if (ImGui.IsItemDeactivated()) { _renameScene = null; _renameFolder = null; }
    }

    private void CommitRename()
    {
        if (_renameScene is { } rm2)
        {
            if (_browser.RenameScene(rm2, _renameBuffer, out var newRm2, out var err)) _assetsSelectedScene = newRm2;
            else _scenesError = err;
        }
        else if (_renameFolder is { } shown)
        {
            if (_browser.RenameFolder(RealFolder(shown), _renameBuffer, out var newFolder, out var err) && newFolder is not null)
                _assetsSelectedFolder = ShownPath(newFolder);
            else _scenesError = err;
        }
        _renameScene = null; _renameFolder = null;
        _sceneFiles = null;
    }

    private void DuplicateScene(string rm2)
    {
        if (_browser.DuplicateScene(rm2, out var newRm2, out var err) && newRm2 is not null)
        {
            _sceneFiles = null;
            _assetsSelectedScene = newRm2; _assetsSelectedFolder = null;
        }
        else _scenesError = err;
    }

    private void AskDeleteScene(string rm2) { _deleteScene = rm2; _deleteFolder = null; _deleteAsk = true; }
    private void AskDeleteFolder(string shown) { _deleteFolder = shown; _deleteScene = null; _deleteAsk = true; }

    private void DrawSceneDeletePopup()
    {
        if (_deleteAsk) { ImGui.OpenPopup("Delete?##scenedelete"); _deleteAsk = false; }
        if (!ImGui.BeginPopup("Delete?##scenedelete")) return;
        var what = _deleteScene is { } s ? $"scene \"{GamePaths.FileNameWithoutExtension(s)}\"" : $"folder \"{_deleteFolder}\" and every scene in it";
        ImGui.TextUnformatted($"Delete the {what}?");
        ImGui.TextDisabled("Its files go to the project's Discarded folder, so nothing is lost for good.");
        if (ImGui.Button("Delete", new Vector2(90f, 0f)) || ImGui.IsKeyPressed(ImGuiKey.Enter))
        {
            if (_deleteScene is { } rm2) _browser.DeleteSavedScene(rm2);
            else if (_deleteFolder is { } shown && !_browser.DeleteFolder(RealFolder(shown), out var err)) _scenesError = err;
            _assetsSelectedScene = null; _assetsSelectedFolder = null;
            _sceneFiles = null;
            ImGui.CloseCurrentPopup();
        }
        ImGui.SameLine();
        if (ImGui.Button("Cancel", new Vector2(90f, 0f)) || ImGui.IsKeyPressed(ImGuiKey.Escape)) ImGui.CloseCurrentPopup();
        ImGui.EndPopup();
    }

    private unsafe void SceneDropTarget(string shownFolder)
    {
        if (!ImGui.BeginDragDropTarget()) return;
        if (ImGui.AcceptDragDropPayload(SceneDragType).NativePtr != null && _draggedScene is { } rm2)
        {
            if (_browser.MoveSceneInto(rm2, RealFolder(shownFolder), out var err)) _sceneFiles = null;
            else _scenesError = err;
            _draggedScene = null;
        }
        ImGui.EndDragDropTarget();
    }

    private void ShowInExplorer(string realFolder)
    {
        try { System.Diagnostics.Process.Start("explorer.exe", $"\"{_browser.FolderOnDisk(realFolder)}\""); }
        catch (Exception ex) { _scenesError = $"Couldn't open Explorer: {ex.Message}"; }
    }

    private void HandleScenesKeys()
    {
        if (!_projectScenesFocused || TextTyping || _renameScene is not null || _renameFolder is not null || ImGui.IsPopupOpen("", ImGuiPopupFlags.AnyPopupId)) return;
        bool ctrl = ImGui.GetIO().KeyCtrl;
        if (_assetsSelectedScene is { } rm2 && SceneFiles().FirstOrDefault(s => s.Rm2.Equals(rm2, StringComparison.OrdinalIgnoreCase)) is { } scene)
        {
            bool open = rm2.Equals(_rm2, StringComparison.OrdinalIgnoreCase);
            if (ImGui.IsKeyPressed(ImGuiKey.Enter) || ImGui.IsKeyPressed(ImGuiKey.KeypadEnter)) OpenSceneFromProject(rm2);
            else if (ctrl && ImGui.IsKeyPressed(ImGuiKey.D)) DuplicateScene(rm2);
            else if (scene.User && !open && ImGui.IsKeyPressed(ImGuiKey.F2)) BeginRenameScene(rm2);
            else if (scene.User && !open && ImGui.IsKeyPressed(ImGuiKey.Delete)) AskDeleteScene(rm2);
        }
        else if (_assetsSelectedFolder is { } shown)
        {
            bool originals = _browser.FolderHasOriginals(RealFolder(shown));
            if (ImGui.IsKeyPressed(ImGuiKey.Enter) || ImGui.IsKeyPressed(ImGuiKey.KeypadEnter)) EnterSceneFolder(shown);
            else if (!originals && ImGui.IsKeyPressed(ImGuiKey.F2)) BeginRenameFolder(shown);
            else if (!originals && ImGui.IsKeyPressed(ImGuiKey.Delete)) AskDeleteFolder(shown);
        }
        if (ImGui.IsKeyPressed(ImGuiKey.Backspace) && _assetsScenesFolder.Length > 0)
            EnterSceneFolder(_assetsScenesFolder.Contains('\\') ? _assetsScenesFolder[.._assetsScenesFolder.LastIndexOf('\\')] : "");
    }

    private static bool DrawSceneIcon(string id, float cell, bool open, bool selected)
    {
        var pos = ImGui.GetCursorScreenPos();
        bool clicked = ImGui.InvisibleButton(id, new Vector2(cell, cell));
        bool hovered = ImGui.IsItemHovered();
        var dl = ImGui.GetWindowDrawList();
        if (selected) dl.AddRectFilled(pos, pos + new Vector2(cell, cell), ImGui.GetColorU32(ImGuiCol.Header), 4f);
        float p = cell * 0.14f;
        var a = pos + new Vector2(p, p);
        var b = pos + new Vector2(cell - p, cell - p);
        float w = b.X - a.X, h = b.Y - a.Y;
        dl.AddRectFilled(a, b, ImGui.GetColorU32(hovered ? new Vector4(0.38f, 0.52f, 0.70f, 1f) : new Vector4(0.30f, 0.42f, 0.58f, 1f)), 5f);
        uint hill = ImGui.GetColorU32(new Vector4(0.86f, 0.90f, 0.95f, 1f));
        float ground = b.Y - h * 0.14f;
        dl.AddTriangleFilled(new Vector2(a.X + w * 0.08f, ground), new Vector2(a.X + w * 0.40f, a.Y + h * 0.38f), new Vector2(a.X + w * 0.72f, ground), hill);
        dl.AddTriangleFilled(new Vector2(a.X + w * 0.45f, ground), new Vector2(a.X + w * 0.68f, a.Y + h * 0.52f), new Vector2(a.X + w * 0.92f, ground), hill);
        dl.AddCircleFilled(new Vector2(a.X + w * 0.77f, a.Y + h * 0.26f), w * 0.09f, hill);
        if (open) dl.AddRect(a, b, ImGui.GetColorU32(new Vector4(1f, 0.6f, 0.15f, 1f)), 5f, ImDrawFlags.None, 2.5f);
        return clicked;
    }
}
