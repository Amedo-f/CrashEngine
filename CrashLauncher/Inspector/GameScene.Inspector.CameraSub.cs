using CrashEngine.Core;
using ImGuiNET;
using Twinsanity.TwinsanityInterchange.Common.CameraSubtypes;
using PS2AnyCamera = Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Layout.PS2AnyCamera;
using TwinVec4 = Twinsanity.TwinsanityInterchange.Common.Vector4;

namespace CrashLauncher;

// Amedo 2026-11-30
public sealed partial class GameScene : Scene
{
    private void DrawZoneSubCameras(PS2AnyCamera c)
    {
        DrawZoneSubCamera("Look-at camera (item 1)", "Where the camera looks: the zone's look-at point comes from this.", c.MainCamera1, "sub1");
        DrawZoneSubCamera("Eye camera (item 2)", "Where the camera sits: the zone's eye position comes from this.", c.MainCamera2, "sub2");
    }

    private void DrawZoneSubCamera(string title, string tip, CameraSubBase? sub, string id)
    {
        ImGui.PushID(id);
        ZoneLabelText(title, tip);
        ImGui.TextDisabled(sub switch
        {
            null => "None",
            CameraPoint => "Point",
            CameraLine => "Line",
            CameraLine2 => "Line 2",
            CameraPoint2 => "Point 2",
            CameraPath => "Path",
            CameraSpline => "Spline",
            BossCamera => "Boss",
            CameraZone => "Zone",
            _ => sub.GetType().Name,
        });
        ImGui.Indent();
        switch (sub)
        {
            case null:
                ImGui.TextDisabled("None: the zone only changes the follow camera's limits.");
                break;
            case CameraPoint p:
            {
                var v = p.Point;
                if (ZoneVector("Point", "The camera is at this point.", ref v)) p.Point = v;
                break;
            }
            case CameraLine l:
            {
                var a = l.LineStart; var b = l.LineEnd; float lead = l.UnkFloat2;
                ImGui.TextDisabled("Follows the focus along the line from Start to End.");
                if (ZoneVector("Start", "One end of the line.", ref a)) l.LineStart = a;
                if (ZoneVector("End", "The other end of the line.", ref b)) l.LineEnd = b;
                if (ZoneNumber("Lead", "How far ahead along the line the camera stays.", ref lead)) l.UnkFloat2 = lead;
                break;
            }
            case CameraLine2 l:
            {
                var a = l.LineStart; var b = l.LineEnd; float near = l.UnkFloat3, far = l.UnkFloat4;
                ImGui.TextDisabled("Its place on the line comes from how far the focus is from Start (across), between Near and Far.");
                if (ZoneVector("Start", "One end of the line.", ref a)) l.LineStart = a;
                if (ZoneVector("End", "The other end of the line.", ref b)) l.LineEnd = b;
                if (ZoneNumber("Near", "At this distance or nearer the camera is at Start.", ref near)) l.UnkFloat3 = near;
                if (ZoneNumber("Far", "Beyond this distance the camera is at End.", ref far)) l.UnkFloat4 = far;
                break;
            }
            case CameraPoint2 p:
            {
                var v = p.Point; int mode = p.UnkByte; float k = p.UnkFloat3;
                if (ZoneVector("Point", "The point the camera goes toward.", ref v)) p.Point = v;
                ZoneLabel("Mode", "0: between the focus and Point by Amount. 1: Distance units from the focus toward Point. 2: like 1, but not past Point.");
                if (ImGui.Combo("##point2mode", ref mode, "0  Blend\0" + "1  Distance\0" + "2  Distance, stop at Point\0\0")) p.UnkByte = (byte)mode;
                if (ZoneNumber(mode == 0 ? "Amount" : "Distance", mode == 0 ? "0 = at the focus, 1 = at Point." : "Units from the focus toward Point.", ref k)) p.UnkFloat3 = k;
                break;
            }
            case CameraPath p:
            {
                float lead = p.UnkFloat2;
                ImGui.TextDisabled("Follows the focus along the path.");
                if (ZoneNumber("Lead", "How far ahead along the path the camera stays.", ref lead)) p.UnkFloat2 = lead;
                if (ImGui.TreeNode($"Points ({p.PathPoints.Count})##pathpoints"))
                {
                    for (int i = 0; i < p.PathPoints.Count; i++)
                    {
                        var v = p.PathPoints[i];
                        if (ZoneVector($"Point {i}", "A point of the path.", ref v)) p.PathPoints[i] = v;
                    }
                    ImGui.TreePop();
                }
                break;
            }
            case CameraSpline s:
                ImGui.TextDisabled($"A curve through {s.PathPoints.Count} points (read only here).");
                break;
            case BossCamera b:
            {
                var u = b.UnkVector;
                float top = u.X, distance = u.Y, height = u.Z, pull = b.UnkFloat3, heightCenter = b.UnkFloat4, heightEdge = b.UnkFloat5, turn = b.UnkFloat6;
                bool scaled = b.UnkByte1 != 0, sphere = b.UnkByte2 != 0;
                ImGui.TextDisabled("Arena camera: sits on the line from the arena's centre out through the focus.\nThe arena's place comes from its two matrices (read only here).");
                if (ZoneNumber("Top", "Works while the focus is above the arena's floor (0) and below this height (arena space).\nOutside that, this camera gives no place of its own.", ref top)) { u.X = top; b.UnkVector = u; }
                if (ZoneNumber("Distance", "How far from the arena's centre the camera sits.", ref distance)) { u.Y = distance; b.UnkVector = u; }
                if (ImGui.Checkbox("Scaled##bossscaled", ref scaled)) b.UnkByte1 = (byte)(scaled ? 1 : 0);
                ZoneTip("Distance and height change with how far the focus is from the arena's centre.");
                if (!scaled)
                {
                    if (ZoneNumber("Height", "How high above the focus the camera sits.", ref height)) { u.Z = height; b.UnkVector = u; }
                }
                else
                {
                    if (ZoneNumber("Pull", "0 = the camera stays at the focus's distance from the centre, 1 = at Distance.", ref pull)) b.UnkFloat3 = pull;
                    if (ZoneNumber("Height (centre)", "Height above the focus when the focus is at the arena's centre.", ref heightCenter)) b.UnkFloat4 = heightCenter;
                    if (ZoneNumber("Height (edge)", "Height above the focus when the focus is Distance away from the centre.", ref heightEdge)) b.UnkFloat5 = heightEdge;
                    if (ImGui.Checkbox("Sphere##bosssphere", ref sphere)) b.UnkByte2 = (byte)(sphere ? 1 : 0);
                    ZoneTip("Measure the focus's distance from the centre in 3D instead of across.");
                }
                if (ZoneNumber("Turn", "The most the camera moves around the arena each frame, in distance units (0 = no limit).", ref turn)) b.UnkFloat6 = turn;
                break;
            }
            default:
                ImGui.TextDisabled("Read only here.");
                break;
        }
        if (sub is not null && ImGui.TreeNode("Raw##subraw"))
        {
            int unkInt = unchecked((int)sub.UnkInt);
            ZoneLabel("UnkInt", "No confirmed meaning yet.");
            if (ImGui.DragInt("##subUnkInt", ref unkInt)) sub.UnkInt = unchecked((uint)unkInt);
            float f1 = sub.UnkFloat1;
            if (ZoneNumber("UnkFloat1", "No confirmed meaning yet.", ref f1)) sub.UnkFloat1 = f1;
            if (sub is not (CameraLine or CameraPath))
            {
                float f2 = sub.UnkFloat2;
                if (ZoneNumber("UnkFloat2", "Not used by this kind of camera.", ref f2)) sub.UnkFloat2 = f2;
            }
            ImGui.TreePop();
        }
        ImGui.Unindent();
        ImGui.PopID();
    }
}
