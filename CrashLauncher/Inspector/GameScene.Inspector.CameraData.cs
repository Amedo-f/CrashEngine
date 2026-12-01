using CrashEngine.Core;
using ImGuiNET;
using System.Numerics;
using PS2AnyCamera = Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Layout.PS2AnyCamera;
using TwinVec4 = Twinsanity.TwinsanityInterchange.Common.Vector4;
using PCV = CrashEngine.Runtime.Camera.PlayerCameraValues;

namespace CrashLauncher;

public sealed partial class GameScene : Scene
{
    private const uint ZoneEmpty = 0xCDCDCDCD; // Amedo 2026-11-30
    private const uint ZoneEmptyVector = 0x4CEB79A3;
    private static readonly Vector4 ZoneWarn = new(1f, 0.75f, 0.3f, 1f);
    private string _zoneInstanceAddBuf = "";

    private static bool IsEmpty(uint v) => v == ZoneEmpty;
    private static bool IsEmpty(float v) => BitConverter.SingleToUInt32Bits(v) is ZoneEmpty or ZoneEmptyVector;
    private static bool IsEmpty(TwinVec4 v) => IsEmpty(v.X) || IsEmpty(v.Y) || IsEmpty(v.Z);
    private static float Shown(float v) => IsEmpty(v) ? 0f : v;
    private static float ZoneDegrees(uint units) => IsEmpty(units) ? 0f : (int)units * 360f / 65536f;
    private static uint ZoneUnits(float degrees) => unchecked((uint)(int)MathF.Round(degrees * 65536f / 360f));

    private static void ZoneTip(string tip) { if (ImGui.IsItemHovered()) ImGui.SetTooltip(tip); }

    private static void ZoneLabel(string label, string tip)
    {
        ZoneLabelText(label, tip);
        ImGui.SetNextItemWidth(-1f);
    }

    private static void ZoneLabelText(string label, string tip)
    {
        ImGui.AlignTextToFramePadding();
        float start = ImGui.GetCursorPosX();
        ImGui.TextUnformatted(label);
        ZoneTip(tip);
        float need = start + ImGui.CalcTextSize(label).X + ImGui.GetStyle().ItemSpacing.X;
        ImGui.SameLine(MathF.Max(ImGui.GetFontSize() * 13f, need));
    }

    private const int LimitLow = 1, LimitHigh = 2, LimitCollapse = 4;
    private readonly HashSet<string> _zoneRangeOpen = new();

    private int ZoneLimitRow(string key, string tip, bool pull, bool same, bool empty, ref Vector2 v, string format, float speed)
    {
        bool range = !same || _zoneRangeOpen.Contains(key);
        ZoneLabelText(range ? (pull ? "No pull, full pull" : "Min, max") : "Held at", tip +
            (pull ? "\nLimits Follow Pull is on: the first value is used with no pull, the second with full pull." : ""));
        var style = ImGui.GetStyle();
        ImGui.SetNextItemWidth(-(ImGui.GetFrameHeight() + style.ItemInnerSpacing.X + ImGui.CalcTextSize("Range").X + style.ItemSpacing.X));
        string fmt = empty ? "empty" : format;
        int changed = 0;
        if (range)
        {
            var was = v;
            if (ImGui.DragFloat2("##" + key, ref v, speed, 0f, 0f, fmt))
                changed = (v.X != was.X ? LimitLow : 0) | (v.Y != was.Y ? LimitHigh : 0);
        }
        else
        {
            float one = v.X;
            if (ImGui.DragFloat("##" + key, ref one, speed, 0f, 0f, fmt))
            {
                v = new Vector2(one, one);
                changed = LimitLow | LimitHigh;
            }
        }
        ImGui.SameLine();
        bool r = range;
        if (ImGui.Checkbox("Range##" + key, ref r))
        {
            if (r) _zoneRangeOpen.Add(key);
            else
            {
                _zoneRangeOpen.Remove(key);
                if (!same) changed |= LimitCollapse;
            }
        }
        ZoneTip("Off: one value, the camera is held at it (min = max, like 553 of the 561 limits on the disc).\nOn: a min and a max, the camera can move between them. Turning it off sets max = min.");
        return changed;
    }

    private bool ZoneAngleLimit(string key, string tip, bool pull, ref uint low, ref uint high)
    {
        var v = new Vector2(ZoneDegrees(low), ZoneDegrees(high));
        int changed = ZoneLimitRow(key, tip, pull, low == high, IsEmpty(low) || IsEmpty(high), ref v, "%.2f°", 0.5f);
        if ((changed & LimitLow) != 0) low = ZoneUnits(v.X);
        if ((changed & LimitHigh) != 0) high = ZoneUnits(v.Y);
        if ((changed & LimitCollapse) != 0) high = low;
        return changed != 0;
    }

    private bool ZoneFloatLimit(string key, string tip, bool pull, ref float low, ref float high)
    {
        var v = new Vector2(Shown(low), Shown(high));
        bool same = BitConverter.SingleToUInt32Bits(low) == BitConverter.SingleToUInt32Bits(high);
        int changed = ZoneLimitRow(key, tip, pull, same, IsEmpty(low) || IsEmpty(high), ref v, "%.3f", 0.05f);
        if ((changed & LimitLow) != 0) low = v.X;
        if ((changed & LimitHigh) != 0) high = v.Y;
        if ((changed & LimitCollapse) != 0) high = low;
        return changed != 0;
    }

    private static bool ZoneAngle(string label, string tip, ref uint value, string unit = "°")
    {
        ZoneLabel(label, tip);
        float v = ZoneDegrees(value);
        if (!ImGui.DragFloat("##" + label, ref v, 0.5f, 0f, 0f, IsEmpty(value) ? "empty" : "%.2f" + unit)) return false;
        value = ZoneUnits(v);
        return true;
    }

    private static bool ZoneNumber(string label, string tip, ref float value)
    {
        ZoneLabel(label, tip);
        float v = Shown(value);
        if (!ImGui.DragFloat("##" + label, ref v, 0.05f, 0f, 0f, IsEmpty(value) ? "empty" : "%.3f")) return false;
        value = v;
        return true;
    }

    private static bool ZoneVector(string label, string tip, ref TwinVec4 value)
    {
        ZoneLabel(label, tip);
        var v = new Vector3(Shown(value.X), Shown(value.Y), Shown(value.Z));
        var was = v;
        if (!ImGui.DragFloat3("##" + label, ref v, 0.05f, 0f, 0f, IsEmpty(value) ? "empty" : "%.3f")) return false;
        if (v.X != was.X) value.X = v.X;
        if (v.Y != was.Y) value.Y = v.Y;
        if (v.Z != was.Z) value.Z = v.Z;
        return true;
    }

    // Amedo 2026-11-30
    internal static void FillEmptyZoneValues(PS2AnyCamera c, int bit)
    {
        var game = PCV.GameConstants;
        uint Angle(uint a) => unchecked((uint)game.I(a));
        switch (bit)
        {
            case 2:
                if (IsEmpty(c.UnkInt3)) c.UnkInt3 = Angle(PCV.PitchLowestAddress);
                if (IsEmpty(c.UnkInt4)) c.UnkInt4 = Angle(PCV.PitchHighestAddress);
                break;
            case 3:
                if (IsEmpty(c.UnkFloat4)) c.UnkFloat4 = PCV.GameClosest;
                if (IsEmpty(c.UnkFloat5)) c.UnkFloat5 = PCV.GameFarthest;
                break;
            case 6:
                if (IsEmpty(c.UnkInt5)) c.UnkInt5 = 0;
                if (IsEmpty(c.UnkInt6)) c.UnkInt6 = 0;
                break;
            case 7:
                if (IsEmpty(c.UnkInt1)) c.UnkInt1 = Angle(PCV.FieldOfViewAddress);
                if (IsEmpty(c.UnkInt2)) c.UnkInt2 = Angle(PCV.FieldOfViewAddress);
                break;
            case 8:
                if (IsEmpty(c.UnkVector1)) c.UnkVector1 = new TwinVec4(0f, game.F(PCV.LookAtLowAddress), 0f, 0f);
                if (IsEmpty(c.UnkVector2)) c.UnkVector2 = new TwinVec4(0f, game.F(PCV.LookAtHighAddress), 0f, 0f);
                break;
            case 9:
                if (IsEmpty(c.UnkFloat2)) c.UnkFloat2 = 5f;
                if (IsEmpty(c.UnkFloat3)) c.UnkFloat3 = 0.5f;
                break;
            case 12:
                if (IsEmpty(c.UnkFloat6)) c.UnkFloat6 = PCV.GameEyeFollowRate;
                break;
            case 13:
                if (IsEmpty(c.UnkFloat7)) c.UnkFloat7 = 0f;
                break;
            case 15:
                if (IsEmpty(c.UnkInt7)) c.UnkInt7 = 0x8000;
                break;
            case 16 or 17 or 18:
                if (IsEmpty(c.UnkInt8))
                {
                    int opposite = (IsEmpty(c.UnkInt5) ? 0 : (int)c.UnkInt5) + 0x8000;
                    c.UnkInt8 = unchecked((uint)(((opposite + 0x8000) & 0xFFFF) - 0x8000));
                }
                if (bit == 17 && IsEmpty(c.UnkInt9)) c.UnkInt9 = IsEmpty(c.UnkInt3) ? 0 : c.UnkInt3;
                if (bit == 18 && IsEmpty(c.UnkFloat8)) c.UnkFloat8 = IsEmpty(c.UnkFloat4) ? PCV.GameClosest : c.UnkFloat4;
                break;
        }
    }

    private void DrawInspectorCameraData(Entity e)
    {
        var camMarker = e.Get<CrashEngine.Importer.CameraMarker>();
        if (camMarker is null) return;
        ImGui.Separator();
        if (!ImGui.CollapsingHeader("Camera Data##cam", ImGuiTreeNodeFlags.DefaultOpen)) return;
        var c = camMarker.Source;
        var trigger = c.CamTrigger;
        ImGui.TextDisabled("While Crash is inside this box, the camera that follows Crash takes these values.\nPosition/Rotation/Scale: see Transform above.");

        uint header = c.CameraHeader;
        bool Bit(int i) => (header & (1u << i)) != 0;
        bool FlagBox(int i, string label, string tip)
        {
            bool v = Bit(i);
            bool changed = ImGui.Checkbox($"{label}##camflag{i}", ref v);
            ZoneTip(tip + $"\n(header bit {i})");
            if (changed)
            {
                header = v ? header | (1u << i) : header & ~(1u << i);
                c.CameraHeader = header;
                if (v) FillEmptyZoneValues(c, i);
            }
            return v;
        }
        void Indented(Action draw) { ImGui.Indent(); draw(); ImGui.Unindent(); }

        ImGui.SeparatorText("Switching");
        int priority = (int)(trigger.Header & 0xFF);
        ZoneLabel("Priority", "When zones overlap, the higher priority wins; on a tie the zone the camera is already in stays.");
        if (ImGui.DragInt("##zonePriority", ref priority, 1f, 0, 255)) trigger.Header = (trigger.Header & 0xFFFFFF00u) | (uint)Math.Clamp(priority, 0, 255);
        int group = c.UnkByte;
        ZoneLabel("Group", "0 = no group. This zone is refused while the camera is in a zone with a different non-zero group.");
        if (ImGui.DragInt("##zoneGroup", ref group, 1f, 0, 255)) c.UnkByte = (byte)Math.Clamp(group, 0, 255);
        float blend = c.UnkFloat1;
        if (ZoneNumber("Blend Time (s)", "Seconds to move from the previous camera to this zone's camera (not used when Cut is on).\nApplied when the camera enters the zone.", ref blend)) c.UnkFloat1 = blend;
        FlagBox(5, "Cut (No Blend)", "Switch to this zone's camera at once instead of over Blend Time.");

        ImGui.SeparatorText("Limits");
        bool pullLimits = Bit(10);
        string id = c.GetID().ToString();
        if (FlagBox(2, "Pitch", "Limit the camera's up/down angle."))
            Indented(() => { uint a = c.UnkInt3, b = c.UnkInt4; if (ZoneAngleLimit(id + "pitch", "The camera's up/down angle.", pullLimits, ref a, ref b)) { c.UnkInt3 = a; c.UnkInt4 = b; } });
        if (FlagBox(3, "Distance", "Limit how far the camera is from Crash."))
            Indented(() => { float a = c.UnkFloat4, b = c.UnkFloat5; if (ZoneFloatLimit(id + "dist", "How far the camera is from Crash.", pullLimits, ref a, ref b)) { c.UnkFloat4 = a; c.UnkFloat5 = b; } });
        if (FlagBox(6, "Angle Around Focus", "Limit the camera's angle around Crash."))
            Indented(() => { uint a = c.UnkInt5, b = c.UnkInt6; if (ZoneAngleLimit(id + "angle", "The camera's angle around Crash.", pullLimits, ref a, ref b)) { c.UnkInt5 = a; c.UnkInt6 = b; } });
        if (FlagBox(7, "Field of View", "Limit how wide the camera sees."))
            Indented(() => { uint a = c.UnkInt1, b = c.UnkInt2; if (ZoneAngleLimit(id + "fov", "How wide the camera sees.", pullLimits, ref a, ref b)) { c.UnkInt1 = a; c.UnkInt2 = b; } });

        ImGui.SeparatorText("Alternate side");
        ImGui.TextDisabled("Used when the camera's angle is nearer Alt Yaw than the Angle minimum.");
        bool altYaw = FlagBox(16, "Alt Yaw", "On the alternate side, the angle is held at Alt Yaw.");
        bool altPitch = FlagBox(17, "Alt Pitch", "On the alternate side, the up/down angle is held at Alt Pitch.");
        bool altDistance = FlagBox(18, "Alt Distance", "On the alternate side, the distance is held at Alt Distance.");
        if (altYaw || altPitch || altDistance)
            Indented(() =>
            {
                uint y = c.UnkInt8;
                if (ZoneAngle("Alt Yaw", "Also picks the alternate side for Alt Pitch and Alt Distance.", ref y)) c.UnkInt8 = y;
                if (altPitch) { uint p = c.UnkInt9; if (ZoneAngle("Alt Pitch", "The up/down angle on the alternate side.", ref p)) c.UnkInt9 = p; }
                if (altDistance) { float d = c.UnkFloat8; if (ZoneNumber("Alt Distance", "The distance on the alternate side.", ref d)) c.UnkFloat8 = d; }
            });

        ImGui.SeparatorText("Look-at point");
        bool offsets = FlagBox(8, "Local XYZ Offset From Focus", "Use these two look-at offsets above Crash instead of the normal (0, 1.5, 0) and (0, 3.5, 0).");
        bool bit28 = Bit(28);
        if (offsets || bit28)
            Indented(() =>
            {
                var a = c.UnkVector1;
                if (ZoneVector("Offset 1 (XYZ)", "The lower look-at offset.", ref a)) c.UnkVector1 = a;
                if (bit28) { float w = a.W; if (ZoneNumber("Offset 1 W", "Shown because header bit 28 is on.", ref w)) { a.W = w; c.UnkVector1 = a; } }
                var b = c.UnkVector2;
                if (ZoneVector("Offset 2 (XYZ)", "The upper look-at offset.", ref b)) c.UnkVector2 = b;
                if (bit28) { float w = b.W; if (ZoneNumber("Offset 2 W", "Shown because header bit 28 is on.", ref w)) { b.W = w; c.UnkVector2 = b; } }
            });
        bool pull = FlagBox(9, "Pull Toward Linked Instances", "Move the point the camera looks at toward the average position of this zone's linked instances.");
        bool follow = FlagBox(10, "Limits Follow Pull", "Each limit that is on becomes one value between its min and max by how far the pull went: none = min, Pull Max Distance = max.");
        if (pull || follow)
            Indented(() =>
            {
                if (trigger.Instances.Count == 0) ImGui.TextColored(ZoneWarn, "This zone has no linked instances, so there is nothing to pull toward.");
                float max = c.UnkFloat2, amount = c.UnkFloat3;
                if (ZoneNumber("Pull Max Distance", "The look-at point moves at most this far.", ref max)) c.UnkFloat2 = max;
                if (ZoneNumber("Pull Amount", "Part of the way toward the linked instances (1 = all the way).", ref amount)) c.UnkFloat3 = amount;
            });
        if (ImGui.TreeNode($"Linked Instances ({trigger.Instances.Count})##zoneInstances"))
        {
            ImGui.TextDisabled("Used by Pull (the game takes the first 32). Changes here show on the next Play.");
            DrawLinkedInstanceList(trigger.Instances, ref _zoneInstanceAddBuf, "zone");
            ImGui.TreePop();
        }

        ImGui.SeparatorText("Speeds");
        if (FlagBox(12, "Follow Rate", "Use this zone's rate for how quickly the camera moves to its spot."))
            Indented(() => { float v = c.UnkFloat6; if (ZoneNumber("Follow Rate (per s)", "Each frame the camera covers Follow Rate x frame time of the remaining way (at most all of it).", ref v)) c.UnkFloat6 = v; });
        if (FlagBox(13, "Movement Speed", "Use this zone's rate for the smoothing of the point the camera looks at."))
            Indented(() => { float v = c.UnkFloat7; if (ZoneNumber("Speed", "The look-at smoothing rate. Below 0 = no rate.", ref v)) c.UnkFloat7 = v; });
        if (FlagBox(15, "Yaw Speed", "Turn toward this zone's Angle limits at a fixed speed instead of arriving in Blend Time."))
            Indented(() => { uint v = c.UnkInt7; if (ZoneAngle("Yaw Speed", "Degrees per second.", ref v, "°/s")) c.UnkInt7 = v; });

        ImGui.SeparatorText("Control");
        FlagBox(11, "Lock Control", "The right stick does not move the camera in this zone.");
        FlagBox(19, "Lock Control And Look Up", "Label from earlier research.");
        FlagBox(20, "Lock Vertical Angle", "Label from earlier research.");
        FlagBox(21, "Unused Fixed Point? (uncertain)", "Label from earlier research, not confirmed.");

        ImGui.SeparatorText("Where the camera is"); // Amedo 2026-11-30
        DrawZoneSubCameras(c);
        if (c.MainCamera2 is not null)
            FlagBox(0, "Eye Follows Look-at Progress", "The eye camera takes the same place along its line or path as the look-at camera,\ninstead of working out its own place from the focus.");

        if (ImGui.TreeNode("Raw flags (no confirmed label)##camotherflags"))
        {
            int n = 0;
            foreach (int i in new[] { 1, 4, 14, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31 })
            {
                FlagBox(i, $"Flag {i}" + (i == 28 ? " (Offset W)" : ""), i == 14 ? "No reader found in the game." : "Read by the game; its meaning is not traced yet.");
                if (++n % 4 != 0) ImGui.SameLine();
            }
            ImGui.NewLine();
            ImGui.TextDisabled("Flags 32-47 (Unk Short):");
            ushort high = c.UnkShort;
            for (int i = 32; i < 48; i++)
            {
                bool v = ((high >> (i - 32)) & 1) != 0;
                if (ImGui.Checkbox($"Flag {i}##camflag{i}", ref v)) c.UnkShort = high = (ushort)(v ? high | (1 << (i - 32)) : high & ~(1 << (i - 32)));
                ZoneTip(i <= 34 ? "Read by the game; its meaning is not traced yet." : "No reader found in the game.");
                if ((i - 31) % 4 != 0) ImGui.SameLine();
            }
            ImGui.NewLine();
            ImGui.TreePop();
        }

        bool altSide = Bit(16) || Bit(17) || Bit(18);
        bool anyEmpty = (Bit(2) && (IsEmpty(c.UnkInt3) || IsEmpty(c.UnkInt4))) || (Bit(3) && (IsEmpty(c.UnkFloat4) || IsEmpty(c.UnkFloat5))) ||
                        (Bit(6) && (IsEmpty(c.UnkInt5) || IsEmpty(c.UnkInt6))) || (Bit(7) && (IsEmpty(c.UnkInt1) || IsEmpty(c.UnkInt2))) ||
                        (Bit(8) && (IsEmpty(c.UnkVector1) || IsEmpty(c.UnkVector2))) || (Bit(9) && trigger.Instances.Count > 0 && (IsEmpty(c.UnkFloat2) || IsEmpty(c.UnkFloat3))) ||
                        (Bit(12) && IsEmpty(c.UnkFloat6)) || (Bit(13) && IsEmpty(c.UnkFloat7)) || (Bit(15) && IsEmpty(c.UnkInt7)) ||
                        (altSide && IsEmpty(c.UnkInt8)) || (Bit(17) && IsEmpty(c.UnkInt9)) || (Bit(18) && IsEmpty(c.UnkFloat8));
        if (anyEmpty)
            ImGui.TextColored(ZoneWarn, "A setting that is on has an empty value (0xCDCDCDCD, left over from the original tool).\nThe game would use it as it is: set it before playing.");
        ImGui.TextDisabled($"CamHeader raw: 0x{c.CameraHeader:X8}    Trigger header: 0x{trigger.Header:X8}");
    }
}
