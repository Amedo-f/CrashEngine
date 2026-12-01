using CrashEngine.Core;
using ImGuiNET;
using System.Numerics;
using NegativeLight = Twinsanity.TwinsanityInterchange.Common.Lights.NegativeLight;

namespace CrashLauncher;

public sealed partial class GameScene : Scene
{
    private void DrawInspectorPosition(Entity e)
    {
        var posMarker = e.Get<CrashEngine.Importer.PositionMarker>();
        if (posMarker is not null)
        {
            ImGui.Separator();
            if (ImGui.CollapsingHeader("Position Data##pos", ImGuiTreeNodeFlags.DefaultOpen))
            {
                ImGui.TextDisabled("XYZ: see Transform above.");
                ImGui.SetNextItemWidth(-1f);
                float w = posMarker.Source.Position.W;
                if (ImGui.DragFloat("W (unknown)##posData", ref w, 0.05f)) { var pp = posMarker.Source.Position; pp.W = w; posMarker.Source.Position = pp; } // Amedo
            }
        }
    }

    private void DrawInspectorAiPosition(Entity e)
    {
        var aiPosMarker = e.Get<CrashEngine.Importer.AiPositionMarker>();
        if (aiPosMarker is not null)
        {
            ImGui.Separator();
            if (ImGui.CollapsingHeader("AI Position Data##aipos", ImGuiTreeNodeFlags.DefaultOpen))
            {
                ImGui.TextDisabled("XYZ: see Transform above.");
                ImGui.SetNextItemWidth(-1f);
                float w = aiPosMarker.Source.Position.W;
                if (ImGui.DragFloat("Radius##aiPosData", ref w, 0.05f)) { var ap = aiPosMarker.Source.Position; ap.W = w; aiPosMarker.Source.Position = ap; } // Amedo
                if (ImGui.IsItemHovered()) ImGui.SetTooltip("Horizontal reach of this point. AgentLab's 'within AI position' check (conditions 20/21)\nuses it, from 0.8 below to 3.7 above the point."); // Amedo 2026-11-29
                ImGui.SetNextItemWidth(-1f);
                int unkShort = aiPosMarker.Source.UnkShort;
                if (ImGui.DragInt("Flags##aiPosData", ref unkShort, 1f, 0, ushort.MaxValue))
                    aiPosMarker.Source.UnkShort = (ushort)unkShort;
                if (ImGui.IsItemHovered()) ImGui.SetTooltip($"The point's flags (0x{aiPosMarker.Source.UnkShort:X4}). Route searches and AgentLab\nask for or skip points by these bits."); // Amedo 2026-11-29
            }
        }
    }

    private void DrawInspectorSceneryLight(Entity e)
    {
        // Amedo 2026-09-19
        var lightMarker = e.Get<CrashEngine.Importer.SceneryLightMarker>();
        if (lightMarker is not null && lightMarker.Source is not null)
        {
            ImGui.Separator();
            if (ImGui.CollapsingHeader((lightMarker.IsNegative ? "Negative Light Data##lightdata" : "Point Light Data##lightdata"), ImGuiTreeNodeFlags.DefaultOpen))
            {
                var lt = lightMarker.Source;
                ImGui.TextDisabled("Position: drag the gizmo above to move (saved on Save Chunk).");
                var col = new Vector3(lt.Color.X, lt.Color.Y, lt.Color.Z);
                ImGui.SetNextItemWidth(-1f);
                if (ImGui.ColorEdit3("Color##lmc", ref col)) { lt.Color.X = col.X; lt.Color.Y = col.Y; lt.Color.Z = col.Z; }
                float r = lt.Radius;
                ImGui.SetNextItemWidth(-1f);
                if (ImGui.DragFloat("Radius##lmr", ref r, 0.05f, 0f, float.MaxValue)) lt.Radius = r;
                if (lightMarker.IsNegative && lt is NegativeLight nlt)
                {
                    ImGui.SetNextItemWidth(-1f);
                    float nf1 = nlt.UnkFloat1;
                    if (ImGui.DragFloat("Inner Cone (cos)##lmn1", ref nf1, 0.05f)) nlt.UnkFloat1 = nf1;
                    if (ImGui.IsItemHovered()) ImGui.SetTooltip("Full light inside this cone: cosine of the angle from the light's direction\n(1 = only straight ahead)."); // Amedo 2026-11-29
                    ImGui.SetNextItemWidth(-1f);
                    float nf2 = nlt.UnkFloat2;
                    if (ImGui.DragFloat("Outer Cone (cos)##lmn2", ref nf2, 0.05f)) nlt.UnkFloat2 = nf2;
                    if (ImGui.IsItemHovered()) ImGui.SetTooltip("No light outside this cone (cosine). Between the two cones the light fades."); // Amedo 2026-11-29
                }
                ImGui.TextDisabled("Affects the real game only (editor preview is ambient+directional).");
            }
        }
    }
}
