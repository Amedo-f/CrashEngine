global using ImGui = CrashLauncher.EditorGui; // Amedo 2026-12-23
using System.Numerics;
using ImGuiNET;
using Native = ImGuiNET.ImGui;

namespace CrashLauncher;

// Amedo 2026-12-23
public static partial class EditorGui
{
    private static readonly Stack<float> WrapPositions = new();

    private static string L(string label) => RtlText.Label(label);

    // ---------------------------------------------------------------- text

    public static void PushTextWrapPos(float x = 0f) { WrapPositions.Push(x); Native.PushTextWrapPos(x); }
    public static void PopTextWrapPos() { WrapPositions.Pop(); Native.PopTextWrapPos(); }

    public static void Text(string text) { if (RtlText.HasRtl(text)) Ordered(text); else Native.Text(text); }
    public static void TextUnformatted(string text) { if (RtlText.HasRtl(text)) Ordered(text); else Native.TextUnformatted(text); }

    public static void TextColored(Vector4 colour, string text)
    {
        if (!RtlText.HasRtl(text)) { Native.TextColored(colour, text); return; }
        Native.PushStyleColor(ImGuiCol.Text, colour);
        Ordered(text);
        Native.PopStyleColor();
    }

    public static void TextDisabled(string text)
    {
        if (!RtlText.HasRtl(text)) { Native.TextDisabled(text); return; }
        Native.PushStyleColor(ImGuiCol.Text, Native.GetStyle().Colors[(int)ImGuiCol.TextDisabled]);
        Ordered(text);
        Native.PopStyleColor();
    }

    public static void TextWrapped(string text)
    {
        if (!RtlText.HasRtl(text)) { Native.TextWrapped(text); return; }
        bool wrapped = WrapPositions.TryPeek(out float x) && x >= 0f;
        if (!wrapped) PushTextWrapPos();
        Ordered(text);
        if (!wrapped) PopTextWrapPos();
    }

    private static void Ordered(string text)
    {
        if (!WrapPositions.TryPeek(out float wrap) || wrap < 0f) { Native.TextUnformatted(RtlText.Visual(text)); return; }
        float start = Native.GetCursorPosX();
        float width = MathF.Max(wrap == 0f ? Native.GetContentRegionAvail().X : wrap - start, 1f);
        Native.BeginGroup();
        Native.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(Native.GetStyle().ItemSpacing.X, 0f));
        foreach (var paragraph in text.Split('\n'))
        {
            bool rtl = RtlText.RightToLeft(paragraph);
            string line = "";
            foreach (var word in paragraph.Split(' '))
            {
                string longer = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && Native.CalcTextSize(RtlText.Visual(longer)).X > width) { Row(line, rtl, start, width); line = word; }
                else line = longer;
            }
            Row(line, rtl, start, width);
        }
        Native.PopStyleVar();
        Native.EndGroup();
    }

    private static void Row(string line, bool rtl, float start, float width)
    {
        string visual = RtlText.Visual(line);
        if (rtl) Native.SetCursorPosX(start + MathF.Max(0f, width - Native.CalcTextSize(visual).X));
        Native.TextUnformatted(visual);
    }

    public static void BulletText(string text) => Native.BulletText(RtlText.HasRtl(text) ? RtlText.Visual(text).Replace("%", "%%") : text);
    public static void SeparatorText(string label) => Native.SeparatorText(L(label));
    public static void SetTooltip(string text) => Native.SetTooltip(RtlText.HasRtl(text) ? RtlText.Visual(text).Replace("%", "%%") : text);
    public static Vector2 CalcTextSize(string text) => Native.CalcTextSize(RtlText.Visual(text));

    // ---------------------------------------------------------------- typed text

    public static bool InputText(string label, ref string text, uint maxLength, ImGuiInputTextFlags flags = ImGuiInputTextFlags.None) =>
        RtlText.HasRtl(text) ? RtlInput.Draw(label, ref text, maxLength, flags) : Native.InputText(label, ref text, maxLength, flags);

    public static bool InputTextWithHint(string label, string hint, ref string text, uint maxLength, ImGuiInputTextFlags flags = ImGuiInputTextFlags.None) =>
        RtlText.HasRtl(text) ? RtlInput.Draw(label, ref text, maxLength, flags) : Native.InputTextWithHint(L(label), L(hint), ref text, maxLength, flags);

    // ---------------------------------------------------------------- windows, menus, trees

    public static bool Begin(string name, ImGuiWindowFlags flags = ImGuiWindowFlags.None) => Native.Begin(L(name), flags);
    public static bool Begin(string name, ref bool open, ImGuiWindowFlags flags = ImGuiWindowFlags.None) => Native.Begin(L(name), ref open, flags);
    public static bool BeginPopup(string id, ImGuiWindowFlags flags = ImGuiWindowFlags.None) => Native.BeginPopup(L(id), flags);
    public static bool BeginPopupModal(string name, ImGuiWindowFlags flags = ImGuiWindowFlags.None) => Native.BeginPopupModal(L(name), flags);
    public static bool BeginPopupModal(string name, ref bool open, ImGuiWindowFlags flags = ImGuiWindowFlags.None) => Native.BeginPopupModal(L(name), ref open, flags);
    public static void OpenPopup(string id, ImGuiPopupFlags flags = ImGuiPopupFlags.None) => Native.OpenPopup(L(id), flags);
    public static bool IsPopupOpen(string id, ImGuiPopupFlags flags = ImGuiPopupFlags.None) => Native.IsPopupOpen(L(id), flags);
    public static bool BeginMenu(string label, bool enabled = true) => Native.BeginMenu(L(label), enabled);
    public static bool MenuItem(string label) => Native.MenuItem(L(label));
    public static bool MenuItem(string label, bool enabled) => Native.MenuItem(L(label), enabled);
    public static bool MenuItem(string label, string? shortcut, bool selected = false, bool enabled = true) => Native.MenuItem(L(label), shortcut, selected, enabled);
    public static bool MenuItem(string label, string? shortcut, ref bool selected, bool enabled = true) => Native.MenuItem(L(label), shortcut, ref selected, enabled);
    public static bool TreeNode(string label) => Native.TreeNode(L(label));
    public static bool TreeNodeEx(string label, ImGuiTreeNodeFlags flags = ImGuiTreeNodeFlags.None) => Native.TreeNodeEx(L(label), flags);
    public static bool CollapsingHeader(string label, ImGuiTreeNodeFlags flags = ImGuiTreeNodeFlags.None) => Native.CollapsingHeader(L(label), flags);
    public static bool CollapsingHeader(string label, ref bool visible, ImGuiTreeNodeFlags flags = ImGuiTreeNodeFlags.None) => Native.CollapsingHeader(L(label), ref visible, flags);
    public static void TableSetupColumn(string label, ImGuiTableColumnFlags flags = ImGuiTableColumnFlags.None, float width = 0f, uint id = 0) => Native.TableSetupColumn(L(label), flags, width, id);

    // ---------------------------------------------------------------- buttons, lists, values

    public static bool Button(string label, Vector2 size = default) => Native.Button(L(label), size);
    public static bool SmallButton(string label) => Native.SmallButton(L(label));
    public static bool Checkbox(string label, ref bool value) => Native.Checkbox(L(label), ref value);
    public static bool RadioButton(string label, bool active) => Native.RadioButton(L(label), active);
    public static bool RadioButton(string label, ref int value, int button) => Native.RadioButton(L(label), ref value, button);
    public static bool Selectable(string label, bool selected = false, ImGuiSelectableFlags flags = ImGuiSelectableFlags.None, Vector2 size = default) => Native.Selectable(L(label), selected, flags, size);
    public static bool Selectable(string label, ref bool selected, ImGuiSelectableFlags flags = ImGuiSelectableFlags.None, Vector2 size = default) => Native.Selectable(L(label), ref selected, flags, size);
    public static void ProgressBar(float fraction, Vector2 size, string overlay) => Native.ProgressBar(fraction, size, L(overlay));
    public static bool BeginCombo(string label, string preview, ImGuiComboFlags flags = ImGuiComboFlags.None) => Native.BeginCombo(L(label), L(preview), flags);

    public static bool Combo(string label, ref int current, string[] items, int count)
    {
        if (Array.Exists(items, i => i is not null && RtlText.HasRtl(i))) items = Array.ConvertAll(items, L);
        return Native.Combo(L(label), ref current, items, count);
    }

    public static bool Combo(string label, ref int current, string itemsSeparatedByZeros) =>
        Native.Combo(L(label), ref current, RtlText.HasRtl(itemsSeparatedByZeros) ? string.Join('\0', itemsSeparatedByZeros.Split('\0').Select(L)) : itemsSeparatedByZeros);

    public static bool DragFloat(string label, ref float v, float speed = 1f, float min = 0f, float max = 0f, string format = "%.3f", ImGuiSliderFlags flags = ImGuiSliderFlags.None) => Native.DragFloat(L(label), ref v, speed, min, max, format, flags);
    public static bool DragFloat2(string label, ref Vector2 v, float speed = 1f, float min = 0f, float max = 0f, string format = "%.3f", ImGuiSliderFlags flags = ImGuiSliderFlags.None) => Native.DragFloat2(L(label), ref v, speed, min, max, format, flags);
    public static bool DragFloat3(string label, ref Vector3 v, float speed = 1f, float min = 0f, float max = 0f, string format = "%.3f", ImGuiSliderFlags flags = ImGuiSliderFlags.None) => Native.DragFloat3(L(label), ref v, speed, min, max, format, flags);
    public static bool DragFloatRange2(string label, ref float low, ref float high, float speed, float min, float max, string format, string formatMax) => Native.DragFloatRange2(L(label), ref low, ref high, speed, min, max, format, formatMax);
    public static bool DragInt(string label, ref int v, float speed = 1f, int min = 0, int max = 0, string format = "%d", ImGuiSliderFlags flags = ImGuiSliderFlags.None) => Native.DragInt(L(label), ref v, speed, min, max, format, flags);
    public static bool SliderFloat(string label, ref float v, float min, float max, string format = "%.3f", ImGuiSliderFlags flags = ImGuiSliderFlags.None) => Native.SliderFloat(L(label), ref v, min, max, format, flags);
    public static bool SliderFloat2(string label, ref Vector2 v, float min, float max, string format = "%.3f", ImGuiSliderFlags flags = ImGuiSliderFlags.None) => Native.SliderFloat2(L(label), ref v, min, max, format, flags);
    public static bool SliderInt(string label, ref int v, int min, int max, string format = "%d", ImGuiSliderFlags flags = ImGuiSliderFlags.None) => Native.SliderInt(L(label), ref v, min, max, format, flags);
    public static bool InputFloat(string label, ref float v, float step = 0f, float stepFast = 0f, string format = "%.3f", ImGuiInputTextFlags flags = ImGuiInputTextFlags.None) => Native.InputFloat(L(label), ref v, step, stepFast, format, flags);
    public static bool InputInt(string label, ref int v, int step = 1, int stepFast = 100, ImGuiInputTextFlags flags = ImGuiInputTextFlags.None) => Native.InputInt(L(label), ref v, step, stepFast, flags);
    public static bool ColorEdit3(string label, ref Vector3 colour, ImGuiColorEditFlags flags = ImGuiColorEditFlags.None) => Native.ColorEdit3(L(label), ref colour, flags);
    public static bool ColorEdit4(string label, ref Vector4 colour, ImGuiColorEditFlags flags = ImGuiColorEditFlags.None) => Native.ColorEdit4(L(label), ref colour, flags);
    public static bool ColorButton(string label, Vector4 colour, ImGuiColorEditFlags flags = ImGuiColorEditFlags.None, Vector2 size = default) => Native.ColorButton(L(label), colour, flags, size);
}
