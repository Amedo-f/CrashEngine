using CrashEngine.Core;
using ImGuiNET;

namespace CrashLauncher;

public sealed partial class GameScene : Scene
{
    private string _trigInstanceAddBuf = "";

    private static readonly (int HeaderBit, string Label, string Tip)[] TriggerMessageEvents = // Amedo 2026-11-29
    [
        (11, "First enter", "Sent the first time something enters. After that, entering sends Every enter or While inside instead, until the trigger is reset."),
        (8, "Every enter", "Sent each time something enters."),
        (9, "While inside", "Sent at every check while something is inside, and on entering when no enter message is sent."),
        (10, "Exit", "Sent when something leaves."),
    ];

    private void DrawInspectorTrigger(Entity e)
    {
        var trigMarker = e.Get<CrashEngine.Importer.TriggerMarker>();
        if (trigMarker is not null)
        {
            ImGui.Separator();
            if (ImGui.CollapsingHeader("Trigger Settings##trig", ImGuiTreeNodeFlags.DefaultOpen))
            {
                ImGui.TextDisabled("Position/Rotation/Scale: see Transform above.");

                var twinTrig = trigMarker.Source.Trigger;
                ImGui.TextDisabled($"Header 0x{twinTrig.Header:X}");
                if ((twinTrig.Header & 0xFF) == 0)
                    ImGui.TextColored(new System.Numerics.Vector4(1f, 0.75f, 0.3f, 1f), "Reverb box (header low byte 0): the game makes this a sound box, not a trigger.\nInside it, sounds use the chunk's box reverb. Activators and messages are not used.");
                else if ((twinTrig.Header & 0xF00) == 0)
                    ImGui.TextColored(new System.Numerics.Vector4(1f, 0.75f, 0.3f, 1f), "Sends no messages: none of the four message events is on.");

                if (ImGui.TreeNode("Activated By##trigActivator"))
                {
                    foreach (var flag in Enum.GetValues<Twinsanity.TwinsanityInterchange.Enumerations.Enums.TriggerActivatorObjects>())
                    {
                        bool on = twinTrig.ObjectActivatorMask.HasFlag(flag);
                        if (ImGui.Checkbox($"{flag}##trigActivator_{flag}", ref on))
                        {
                            twinTrig.ObjectActivatorMask = on
                                ? twinTrig.ObjectActivatorMask | flag
                                : twinTrig.ObjectActivatorMask & ~flag;
                        }
                    }
                    ImGui.TreePop();
                }

                bool characterChecked = (CrashEngine.Runtime.AgentLab.LayoutTrigger.BaseFlags_1F5898(twinTrig.Header, (uint)twinTrig.ObjectActivatorMask)
                                         & CrashEngine.Runtime.AgentLab.LayoutTrigger.CharacterFlag) != 0; // Amedo 2026-11-29
                ImGui.BeginDisabled(characterChecked);
                ImGui.SetNextItemWidth(120f);
                float trigUnkFloat = twinTrig.UnkFloat;
                if (ImGui.DragFloat("Check Interval (s)##trigUnkFloat", ref trigUnkFloat, 0.05f)) twinTrig.UnkFloat = trigUnkFloat;
                ImGui.EndDisabled();
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    ImGui.SetTooltip(characterChecked
                        ? "Not used here: the character checks this trigger itself every frame\n(activated by PlayableCharacter only, or nothing, and no Exit message)."
                        : "How often the trigger looks for activators inside it, in seconds.");

                if (ImGui.TreeNode($"Linked Instances ({twinTrig.Instances.Count})##trigInstances"))
                {
                    DrawLinkedInstanceList(twinTrig.Instances, ref _trigInstanceAddBuf, "trig");
                    ImGui.TreePop();
                }

                if (ImGui.TreeNode("AgentLab Messages (sent on trigger)##trigMessages"))
                {
                    ImGui.TextDisabled("Every message also goes to the activator itself.");
                    for (int i = 0; i < trigMarker.Source.TriggerMessages.Length; i++)
                    {
                        var (bit, label, tip) = TriggerMessageEvents[i]; // Amedo 2026-11-29
                        bool send = ((twinTrig.Header >> bit) & 1) != 0;
                        if (ImGui.Checkbox($"##trigSend{i}", ref send))
                            twinTrig.Header = send ? twinTrig.Header | (1u << bit) : twinTrig.Header & ~(1u << bit);
                        if (ImGui.IsItemHovered()) ImGui.SetTooltip($"Send on {label} (header bit {bit}).\n{tip}");
                        ImGui.SameLine();
                        ImGui.SetNextItemWidth(120f);
                        int msg = trigMarker.Source.TriggerMessages[i];
                        if (ImGui.DragInt($"Message {i}: {label}##trigMsg{i}", ref msg, 1f, 0, ushort.MaxValue))
                            trigMarker.Source.TriggerMessages[i] = (ushort)Math.Clamp(msg, 0, ushort.MaxValue);
                        if (send) DrawTriggerMessageTargets(trigMarker, trigMarker.Source.TriggerMessages[i]); // Amedo 2026-11-29
                        else ImGui.TextDisabled("   -> not sent: its event is off");
                    }
                    ImGui.TreePop();
                }
            }
        }
    }

    // Amedo 2026-11-30
    private static void DrawLinkedInstanceList(List<ushort> instances, ref string addBuf, string id, int max = int.MaxValue)
    {
        int removeIdx = -1;
        for (int i = 0; i < instances.Count; i++)
        {
            ImGui.TextDisabled($"0x{instances[i]:X4}");
            ImGui.SameLine();
            if (ImGui.SmallButton($"Remove##{id}InstRemove{i}")) removeIdx = i;
        }
        if (removeIdx >= 0) instances.RemoveAt(removeIdx);
        if (instances.Count >= max) return;
        ImGui.SetNextItemWidth(120f);
        ImGui.InputText($"Instance id (hex)##{id}InstAdd", ref addBuf, 8);
        ImGui.SameLine();
        if (ImGui.SmallButton($"Add##{id}InstAddBtn") &&
            ushort.TryParse(addBuf, System.Globalization.NumberStyles.HexNumber, null, out var newInstId))
        {
            instances.Add(newInstId);
            addBuf = "";
        }
    }
}
