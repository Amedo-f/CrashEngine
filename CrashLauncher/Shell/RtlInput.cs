using System.Numerics;
using System.Text;
using ImGuiNET;
using Native = ImGuiNET.ImGui;

namespace CrashLauncher;

// Amedo 2026-12-23
internal static class RtlInput
{
    private static readonly unsafe ImGuiInputTextCallback OnFrame = Frame;

    private static uint _active;
    private static int _activeFrame;
    private static float _x;
    private static int _caret, _from, _to;
    private static bool _dragging;

    private static RtlLine _shown = null!;
    private static string _shownText = "";
    private static bool _wasActive, _hovered, _selectsAll, _rtl;

    public static bool Draw(string label, ref string text, uint maxLength, ImGuiInputTextFlags flags)
    {
        uint id = Native.GetID(label);
        var style = Native.GetStyle();
        var list = Native.GetWindowDrawList();
        var min = Native.GetCursorScreenPos();
        var max = min + new Vector2(Native.CalcItemWidth(), Native.GetFrameHeight());
        float left = min.X + style.FramePadding.X, right = max.X - style.FramePadding.X;
        uint colour = Native.GetColorU32(ImGuiCol.Text), selection = Native.GetColorU32(ImGuiCol.TextSelectedBg);

        _wasActive = _active == id && Native.GetFrameCount() - _activeFrame <= 1;
        if (!_wasActive) _dragging = false;
        _hovered = Native.IsMouseHoveringRect(min, max);
        _selectsAll = flags.HasFlag(ImGuiInputTextFlags.AutoSelectAll);
        _rtl = RtlText.RightToLeft(text);
        _shownText = text;
        _shown = RtlLine.Of(text, Native.GetFont(), Native.GetFontSize());
        if (!_wasActive) _x = Start(_shown, left, right);

        Native.PushStyleColor(ImGuiCol.Text, 0u);
        Native.PushStyleColor(ImGuiCol.TextSelectedBg, 0u);
        bool result = Native.InputText(label, ref text, maxLength * 2, flags | ImGuiInputTextFlags.CallbackAlways, OnFrame);
        Native.PopStyleColor(2);

        bool active = Native.IsItemActive();
        if (active) (_active, _activeFrame) = (id, Native.GetFrameCount());
        else if (_active == id) _active = 0;

        _rtl = RtlText.RightToLeft(text);
        var line = RtlLine.Of(text, Native.GetFont(), Native.GetFontSize());
        float x = Start(line, left, right);
        if (active)
        {
            float caret = x + line.CaretX(_caret);
            if (caret < left) x += left - caret;
            else if (caret > right) x -= caret - right;
            _x = x;
        }
        var at = new Vector2(x, min.Y + style.FramePadding.Y);
        float height = Native.GetFontSize();
        list.PushClipRect(min, max, true);
        if (active && _from != _to) line.Mark(list, at, height, Math.Min(_from, _to), Math.Max(_from, _to), selection);
        list.AddText(at, colour, line.Visual);
        if (active && (int)(Native.GetTime() * 2.0) % 2 == 0)
        {
            float caret = MathF.Floor(at.X + line.CaretX(_caret));
            list.AddLine(new Vector2(caret, at.Y), new Vector2(caret, at.Y + height), colour);
        }
        list.PopClipRect();

        int mark = label.IndexOf("##", StringComparison.Ordinal);
        string name = mark < 0 ? label : label[..mark];
        if (name.Length > 0) list.AddText(new Vector2(max.X + style.ItemInnerSpacing.X, at.Y), colour, RtlText.Visual(name));
        return result;
    }

    private static float Start(RtlLine line, float left, float right) => _rtl ? right - line.Width : left;

    private static unsafe int Frame(ImGuiInputTextCallbackData* data)
    {
        string text = Encoding.UTF8.GetString(data->Buf, data->BufTextLen);
        int Index(int bytes) => Encoding.UTF8.GetCharCount(data->Buf, bytes);
        int Bytes(int index) => Encoding.UTF8.GetByteCount(text.AsSpan(0, index));
        int caret = Index(data->CursorPos), from = Index(data->SelectionStart), to = Index(data->SelectionEnd);
        var before = (caret, from, to);

        if (text == _shownText)
        {
            Mouse(text, ref caret, ref from, ref to);
            if (_wasActive && !_dragging) Arrows(text.Length, ref caret, ref from, ref to);
        }

        if (before != (caret, from, to))
        {
            data->CursorPos = Bytes(caret);
            data->SelectionStart = Bytes(from);
            data->SelectionEnd = Bytes(to);
        }
        (_caret, _from, _to) = (caret, from, to);
        return 0;
    }

    private static void Mouse(string text, ref int caret, ref int from, ref int to)
    {
        float x = Native.GetMousePos().X - _x;
        if (Native.IsMouseClicked(ImGuiMouseButton.Left) && _hovered && (_wasActive || !_selectsAll))
        {
            int clicks = Native.GetMouseClickedCount(ImGuiMouseButton.Left);
            caret = _shown.CaretAt(x);
            _dragging = clicks == 1;
            if (clicks == 1) { from = Native.GetIO().KeyShift && _wasActive ? _from : caret; to = caret; }
            else if (clicks == 2)
            {
                from = to = caret;
                while (from > 0 && !char.IsWhiteSpace(text[from - 1])) from--;
                while (to < text.Length && !char.IsWhiteSpace(text[to])) to++;
                caret = to;
            }
            else (from, to, caret) = (0, text.Length, text.Length);
        }
        else if (_dragging && Native.IsMouseDown(ImGuiMouseButton.Left)) (from, to, caret) = (_from, _shown.CaretAt(x), _shown.CaretAt(x));
        if (!Native.IsMouseDown(ImGuiMouseButton.Left)) _dragging = false;
    }

    private static void Arrows(int length, ref int caret, ref int from, ref int to)
    {
        var io = Native.GetIO();
        bool left = Native.IsKeyPressed(ImGuiKey.LeftArrow);
        if (!_rtl || io.KeyCtrl || left == Native.IsKeyPressed(ImGuiKey.RightArrow)) return;
        int moved = Math.Clamp(_caret + (left ? 1 : -1), 0, length);
        if (io.KeyShift) (from, to, caret) = (_from, moved, moved);
        else if (_from != _to) from = to = caret = left ? Math.Max(_from, _to) : Math.Min(_from, _to);
        else from = to = caret = moved;
    }
}
