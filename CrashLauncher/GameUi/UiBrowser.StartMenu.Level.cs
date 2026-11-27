using System.Reflection;
using ImGuiNET;
using Twinsanity.TwinsanityInterchange.Implementations.Base;
using Twinsanity.TwinsanityInterchange.Implementations.PS2;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.AgentLab;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Layout;
using Twinsanity.TwinsanityInterchange.Interfaces;
using OlegUi = CrashEngine.Runtime.Screen.Oleg.Oleg;
using TwinConstants = Twinsanity.TwinsanityInterchange.Enumerations.Constants;

namespace CrashLauncher;

public sealed partial class GameScene
{
    private const int SetGlobalProgressionCommand = 534, ProgressLevelShift = 16;
    private const uint ProgressLevelMask = 0x1Fu << ProgressLevelShift;

    private static readonly string[] UiMenuLevelPictures =
        typeof(OlegUi).GetField("LevelPictures_2E6CC8", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as string[] ?? Array.Empty<string>();

    private (PS2AnyTwinsanityRM2? Rm2, SortedSet<int> Levels) _menuSceneLevels;
    private int? _menuLevel;
    private PS2AnyTwinsanityRM2? _menuLevelScene;

    private SortedSet<int> UiMenuSceneLevels()
    {
        var rm2 = CodeSource?.Rm2;
        if (ReferenceEquals(_menuSceneLevels.Rm2, rm2) && _menuSceneLevels.Levels is not null) return _menuSceneLevels.Levels;
        var levels = new SortedSet<int>();
        if (rm2 is not null) ScanProgressionLevels(rm2, CodeSource?.GlobalRm2, levels);
        _menuSceneLevels = (rm2, levels);
        return levels;
    }

    private static void ScanProgressionLevels(PS2AnyTwinsanityRM2 rm2, PS2AnyTwinsanityRM2? globalRm2, SortedSet<int> levels)
    {
        BaseTwinSection? Code(PS2AnyTwinsanityRM2? r, int section) =>
            r?.GetItem<BaseTwinSection>((uint)TwinConstants.LEVEL_CODE_SECTION)?.GetItem<BaseTwinSection>((uint)section);
        T? Find<T>(int section, uint id) where T : class
        {
            foreach (var source in new[] { Code(rm2, section), Code(globalRm2, section) })
                if (source?.ContainsItem(id) == true && source.GetItem<ITwinItem>(id) is T item) return item;
            return null;
        }
        for (int layout = TwinConstants.LEVEL_LAYOUT_1_SECTION; layout <= TwinConstants.LEVEL_LAYOUT_8_SECTION; layout++)
        {
            var instances = rm2.GetItem<BaseTwinSection>((uint)layout)?.GetItem<BaseTwinSection>((uint)TwinConstants.LAYOUT_INSTANCES_SECTION);
            if (instances is null) continue;
            for (int i = 0; i < instances.GetItemsAmount(); i++)
            {
                if (instances.GetItem(i) is not PS2AnyInstance instance ||
                    Find<PS2AnyObject>(TwinConstants.CODE_GAME_OBJECTS_SECTION, instance.ObjectId) is not { } obj) continue;
                foreach (uint id in obj.RefBehaviours)
                {
                    if (Find<PS2BehaviourGraph>(TwinConstants.CODE_BEHAVIOURS_SECTION, id) is not { } graph) continue;
                    foreach (var state in graph.ScriptStates)
                        foreach (var body in state.Bodies.OfType<PS2BehaviourStateBody>())
                            foreach (var command in body.Commands.OfType<PS2BehaviourCommand>())
                                if (command.CommandIndex == SetGlobalProgressionCommand && ProgressionLevel(command, instance) is { } level)
                                    levels.Add(level);
                }
            }
        }
    }

    private static int? ProgressionLevel(PS2BehaviourCommand command, PS2AnyInstance instance)
    {
        if (command.Arguments.Count < 2) return null;
        uint value = command.Arguments[0], packed = command.Arguments[1];
        int level;
        if (value != 0xFFFFFFFFu) level = (int)value;
        else if ((packed & 6) != 0) return null;
        else if ((packed & 1) == 0) level = (int)packed >> 3;
        else if ((int)(packed >> 3) < instance.ParamList3.Count) level = (int)instance.ParamList3[(int)(packed >> 3)];
        else return null;
        return level >= 0 && level < UiMenuLevelPictures.Length ? level : null;
    }

    private int UiMenuShownLevel()
    {
        var levels = UiMenuSceneLevels();
        return _menuLevel ?? (levels.Count > 0 ? levels.Max : 0);
    }

    private static void SetUiMenuProgressLevel(OlegUi oleg, int level) =>
        oleg.Progress_390.Word_04 = (oleg.Progress_390.Word_04 & ~ProgressLevelMask) | ((uint)level << ProgressLevelShift);

    private void DrawUiMenuLevelPicker(OlegUi oleg)
    {
        var levels = UiMenuSceneLevels();
        int shown = UiMenuShownLevel();
        string Label(int level) => $"{level}: {UiMenuLevelPictures[level]}{(levels.Contains(level) ? "  (this scene)" : "")}";
        ImGui.SetNextItemWidth(-1f);
        if (!ImGui.BeginCombo("##uimenulevel", "Level picture  " + Label(shown))) return;
        for (int level = 0; level < UiMenuLevelPictures.Length; level++)
        {
            if (!ImGui.Selectable(Label(level), level == shown)) continue;
            _menuLevel = levels.Count > 0 && level == levels.Max ? null : level;
            SetUiMenuProgressLevel(oleg, level);
            SettleUiMenu(oleg);
        }
        ImGui.EndCombo();
    }
}
