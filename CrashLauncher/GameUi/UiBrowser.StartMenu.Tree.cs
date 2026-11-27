using CrashEngine.Runtime.Screen.Oleg;
using ImGuiNET;
using OlegUi = CrashEngine.Runtime.Screen.Oleg.Oleg;

namespace CrashLauncher;

public sealed partial class GameScene
{
    private const string UiMenuOtherFolder = "Other";

    private static readonly (string Folder, Type?[] Screens)[] UiMenuFolders =
    {
        ("Front End", [null, typeof(MainMenuPage), typeof(OptionsPage), typeof(ScreenPositionPage)]),
        ("Pause", [typeof(PausePage), typeof(DisableAutosavePage), typeof(QuitPage)]),
        ("Extras", [typeof(ExtrasPage)]),
        ("Game Over", [typeof(GameOverPage)]),
        ("Level Select", [typeof(LevelsPage)]),
    };

    private List<(string Label, List<int> Roots)>? _menuTree;
    private List<int>[] _menuChildren = [];

    private void BuildUiMenuTree()
    {
        _menuChildren = new List<int>[_menuScreens.Count];
        for (int index = 0; index < _menuScreens.Count; index++)
        {
            _menuChildren[index] = new List<int>();
            for (int i = index + 1; i < _menuScreens.Count && _menuScreens[i].Depth > _menuScreens[index].Depth; i++)
                if (_menuScreens[i].Depth == _menuScreens[index].Depth + 1) _menuChildren[index].Add(i);
        }
        var roots = Enumerable.Range(0, _menuScreens.Count).Where(i => _menuScreens[i].Depth == 0).ToList();
        _menuTree = UiMenuFolders.Select(f => f.Folder).Append(UiMenuOtherFolder)
            .Select(folder => (folder + "##uimenufolder", roots.Where(i => UiMenuFolderOf(_menuScreens[i]) == folder).OrderBy(i => UiMenuFolderRank(_menuScreens[i])).ToList()))
            .Where(f => f.Item2.Count > 0).ToList();
    }

    private void DrawUiMenuScreenTree(OlegUi oleg)
    {
        if (_menuTree is null || _menuChildren.Length != _menuScreens.Count) BuildUiMenuTree();
        foreach (var (label, roots) in _menuTree!)
        {
            if (!ImGui.TreeNodeEx(label, ImGuiTreeNodeFlags.DefaultOpen | ImGuiTreeNodeFlags.SpanAvailWidth)) continue;
            foreach (int root in roots) DrawUiMenuScreenNode(oleg, root);
            ImGui.TreePop();
        }
    }

    private void DrawUiMenuScreenNode(OlegUi oleg, int index)
    {
        var screen = _menuScreens[index];
        var children = _menuChildren[index];
        var flags = ImGuiTreeNodeFlags.SpanAvailWidth | ImGuiTreeNodeFlags.OpenOnArrow | ImGuiTreeNodeFlags.DefaultOpen;
        if (children.Count == 0) flags |= ImGuiTreeNodeFlags.Leaf | ImGuiTreeNodeFlags.NoTreePushOnOpen;
        if (_menuShownKey == screen.Key) flags |= ImGuiTreeNodeFlags.Selected;
        bool open = ImGui.TreeNodeEx(screen.Label, flags);
        if (ImGui.IsItemClicked() && !ImGui.IsItemToggledOpen()) ShowUiMenuScreen(oleg, screen);
        if (!open || children.Count == 0) return;
        foreach (int child in children) DrawUiMenuScreenNode(oleg, child);
        ImGui.TreePop();
    }

    private static string UiMenuFolderOf(UiMenuScreen screen)
    {
        var type = screen.Page?.GetType();
        foreach (var (folder, screens) in UiMenuFolders)
            if (screens.Contains(type)) return folder;
        return UiMenuOtherFolder;
    }

    private static int UiMenuFolderRank(UiMenuScreen screen)
    {
        var type = screen.Page?.GetType();
        foreach (var (_, screens) in UiMenuFolders)
            if (Array.IndexOf(screens, type) is >= 0 and var rank) return rank;
        return int.MaxValue;
    }
}
