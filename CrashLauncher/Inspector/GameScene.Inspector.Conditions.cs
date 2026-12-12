using CrashEngine.Core;
using CrashEngine.Importer;
using ImGuiNET;
using System.Numerics;

namespace CrashLauncher;

public sealed partial class GameScene : Scene
{
    private void DrawInspectorConditions(Entity e, InstanceData inst)
    {
        ImGui.Separator();
        if (ImGui.CollapsingHeader("Linked From##cond")) // Amedo 2026-11-29
        {
            uint selfInstId = inst.Source.GetID();
            var condSources = ConditionSourcesShown(selfInstId, e); // Amedo 2026-11-29
            if (condSources.Count == 0)
            {
                ImGui.TextColored(new Vector4(1f, 0.85f, 0.2f, 1f),
                    "Nothing in this layout links to this object."); // Amedo 2026-11-29
            }
            else
            {
                for (int ci = 0; ci < condSources.Count; ci++)
                {
                    var (srcEnt, kind, srcId) = condSources[ci];
                    ImGui.PushID(ci);
                    if (ImGui.Selectable($"[{kind}] {srcEnt.Name}  (0x{srcId:X4})", false,
                            ImGuiSelectableFlags.AllowOverlap))
                    { _selected = srcEnt; _revealSelectionInTree = true; }
                    ImGui.SameLine();
                    if (ImGui.SmallButton("Remove##condrm"))
                    {
                        if (kind == "Instance") srcEnt.Get<InstanceData>()?.Source.Instances.Remove((ushort)selfInstId);
                        else srcEnt.Get<CrashEngine.Importer.TriggerMarker>()?.Source.Trigger.Instances.Remove((ushort)selfInstId);
                    }
                    ImGui.PopID();
                }
            }
            if (ImGui.Button("+ Add Link From...##addcond")) // Amedo 2026-11-29
            {
                _conditionPickerTargetEntity = e;
                _conditionPickerFilter = "";
                _windowChrome.Show("##condpicker", ref _showConditionPicker); // Amedo 2026-12-11
            }
        }
    }
}
