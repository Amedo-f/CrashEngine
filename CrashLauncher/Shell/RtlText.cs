using System.Numerics;
using System.Text;
using CrashEngine.Runtime.Screen;
using ImGuiNET;

namespace CrashLauncher;

// Amedo 2026-10-01
public static class RtlText
{
    private const int CacheLimit = 2048; // Amedo 2026-12-23
    private static readonly Dictionary<string, string> Texts = new(), Labels = new(); // Amedo 2026-12-23
    private static readonly Dictionary<char, (char Isolated, char Final, char Initial, char Medial)> Forms = Build();

    private static Dictionary<char, (char, char, char, char)> Build()
    {
        var d = new Dictionary<char, (char, char, char, char)>();
        void Dual(char c, int first) => d[c] = ((char)first, (char)(first + 1), (char)(first + 2), (char)(first + 3));
        void Right(char c, int first) => d[c] = ((char)first, (char)(first + 1), '\0', '\0');
        d['ء'] = ('ﺀ', '\0', '\0', '\0');
        Right('آ', 0xFE81); Right('أ', 0xFE83); Right('ؤ', 0xFE85); Right('إ', 0xFE87);
        Dual('ئ', 0xFE89); Right('ا', 0xFE8D); Dual('ب', 0xFE8F); Right('ة', 0xFE93);
        Dual('ت', 0xFE95); Dual('ث', 0xFE99); Dual('ج', 0xFE9D); Dual('ح', 0xFEA1);
        Dual('خ', 0xFEA5); Right('د', 0xFEA9); Right('ذ', 0xFEAB); Right('ر', 0xFEAD);
        Right('ز', 0xFEAF); Dual('س', 0xFEB1); Dual('ش', 0xFEB5); Dual('ص', 0xFEB9);
        Dual('ض', 0xFEBD); Dual('ط', 0xFEC1); Dual('ظ', 0xFEC5); Dual('ع', 0xFEC9);
        Dual('غ', 0xFECD); Dual('ف', 0xFED1); Dual('ق', 0xFED5); Dual('ك', 0xFED9);
        Dual('ل', 0xFEDD); Dual('م', 0xFEE1); Dual('ن', 0xFEE5); Dual('ه', 0xFEE9);
        Right('و', 0xFEED); d['ى'] = ('ﻯ', 'ﻰ', 'ﯨ', 'ﯩ'); Dual('ي', 0xFEF1);
        Dual('پ', 0xFB56); Dual('چ', 0xFB7A); Right('ژ', 0xFB8A); Dual('ک', 0xFB8E);
        Dual('گ', 0xFB92); Dual('ی', 0xFBFC);
        return d;
    }

    private static bool Transparent(char c) => c is >= 'ً' and <= 'ٟ' or 'ٰ';

    private static bool JoinsForward(char c) => c == 'ـ' || (Forms.TryGetValue(c, out var f) && f.Initial != '\0');

    private static bool JoinsBack(char c) => c == 'ـ' || (Forms.TryGetValue(c, out var f) && f.Final != '\0');

    private static char LamAlef(char alef, bool final) => alef switch
    {
        'آ' => final ? 'ﻶ' : 'ﻵ',
        'أ' => final ? 'ﻸ' : 'ﻷ',
        'إ' => final ? 'ﻺ' : 'ﻹ',
        'ا' => final ? 'ﻼ' : 'ﻻ',
        _ => '\0',
    };

    // Amedo 2026-12-23
    private static char Mirror(char c) => c switch
    {
        '(' => ')', ')' => '(', '[' => ']', ']' => '[', '{' => '}', '}' => '{', '<' => '>', '>' => '<', '«' => '»', '»' => '«',
        _ => c,
    };

    public static bool HasRtl(string s)
    {
        if (!s.AsSpan().ContainsAnyInRange('\u0590', '\uFEFF')) return false; // Amedo 2026-12-23
        foreach (char c in s) if (Bidi.IsRtl(c)) return true;
        return false;
    }

    // Amedo 2026-12-23
    public static bool RightToLeft(string text)
    {
        if (IsPath(text) || NameEnd(text, 0) < text.Length) return false;
        foreach (char c in text)
        {
            if (Bidi.IsRtl(c)) return true;
            if (char.IsLetter(c)) return false;
        }
        return false;
    }

    // Amedo 2026-12-23
    public static string Visual(string logical)
    {
        if (!HasRtl(logical)) return logical;
        if (Texts.TryGetValue(logical, out var visual)) return visual;
        if (Texts.Count >= CacheLimit) Texts.Clear();
        return Texts[logical] = Visual(logical, null);
    }

    // Amedo 2026-12-23
    public static string Label(string label)
    {
        if (!HasRtl(label)) return label;
        if (Labels.TryGetValue(label, out var visual)) return visual;
        if (Labels.Count >= CacheLimit) Labels.Clear();
        int id = label.IndexOf("##", StringComparison.Ordinal);
        return Labels[label] = id < 0 ? Visual(label) : Visual(label[..id]) + label[id..];
    }

    private static bool IsPath(string text) => text.Contains('\\') || text.StartsWith('/'); // Amedo 2026-12-23

    // Amedo 2026-12-23
    private static int NameEnd(string text, int from)
    {
        int dot = text.LastIndexOf('.');
        if (dot <= from || text.Length - dot is < 2 or > 6 || !char.IsAsciiLetter(text[dot + 1])) return text.Length;
        for (int i = dot + 2; i < text.Length; i++) if (!char.IsAsciiLetterOrDigit(text[i])) return text.Length;
        return dot;
    }

    // Amedo 2026-12-23
    public static string Code(string line, IEnumerable<int> cuts, List<int> sources, List<bool> directions)
    {
        sources.Clear();
        directions.Clear();
        var visual = new StringBuilder(line.Length);
        int start = 0;
        foreach (int cut in cuts.Append(line.Length))
        {
            Append(line, start, cut, true, visual, sources, directions);
            start = Math.Max(start, cut);
        }
        return visual.ToString();
    }

    // Amedo 2026-12-23
    public static string Visual(string logical, List<int>? sources, List<bool>? directions = null)
    {
        sources?.Clear();
        directions?.Clear();
        var visual = new StringBuilder(logical.Length);
        void Plain(int from, int to)
        {
            for (int i = from; i < to; i++) { visual.Append(logical[i]); sources?.Add(i); directions?.Add(false); }
        }
        if (!HasRtl(logical)) { Plain(0, logical.Length); return logical; }
        int start = 0;
        bool path = IsPath(logical);
        for (int i = 0; i < logical.Length; i++)
        {
            if (logical[i] != '\n' && !(path && logical[i] is '\\' or '/')) continue;
            Append(logical, start, i, false, visual, sources, directions);
            Plain(i, i + 1);
            start = i + 1;
        }
        int end = NameEnd(logical, start);
        Append(logical, start, end, false, visual, sources, directions);
        Plain(end, logical.Length);
        return visual.ToString();
    }

    private static void Append(string logical, int start, int end, bool leftToRight, StringBuilder visual, List<int>? sources, List<bool>? directions)
    {
        if (end <= start) return;
        var shaped = new StringBuilder(end - start);
        var shapedSources = new List<int>(end - start);
        for (int i = start; i < end; i++)
        {
            char c = logical[i];
            if (!Forms.TryGetValue(c, out var forms))
            {
                shaped.Append(c);
                shapedSources.Add(i);
                continue;
            }
            int p = i - 1;
            while (p >= start && Transparent(logical[p])) p--;
            int n = i + 1;
            while (n < end && Transparent(logical[n])) n++;
            bool back = p >= start && JoinsForward(logical[p]) && JoinsBack(c);
            if (c == 'ل' && n < end && LamAlef(logical[n], back) is var ligature && ligature != '\0')
            {
                shaped.Append(ligature);
                shapedSources.Add(i);
                for (int k = i + 1; k < n; k++) { shaped.Append(logical[k]); shapedSources.Add(k); }
                i = n;
                continue;
            }
            bool forward = n < end && JoinsForward(c) && JoinsBack(logical[n]);
            char form = back && forward && forms.Medial != '\0' ? forms.Medial
                : back && forms.Final != '\0' ? forms.Final
                : forward && forms.Initial != '\0' ? forms.Initial
                : forms.Isolated;
            shaped.Append(form);
            shapedSources.Add(i);
        }

        var text = shaped.ToString();
        var levels = Levels(text, leftToRight);
        var order = Order(text, levels);
        foreach (int k in order)
        {
            bool rtl = levels[k] == 1;
            visual.Append(rtl ? Mirror(text[k]) : text[k]);
            sources?.Add(shapedSources[k]);
            directions?.Add(rtl);
        }
    }

    // Amedo 2026-12-23
    private static int[] Levels(string text, bool leftToRight)
    {
        int paragraph = 0;
        if (!leftToRight)
            foreach (char c in text)
            {
                if (Bidi.IsRtl(c)) { paragraph = 1; break; }
                if (char.IsLetter(c)) break;
            }
        int latin = paragraph == 1 ? 2 : 0;
        var levels = new int[text.Length];
        var right = new bool[text.Length];
        var afterArabic = new bool[text.Length];
        bool afterRtl = paragraph == 1, arabic = false;
        for (int k = 0; k < text.Length; k++)
        {
            char c = text[k];
            if (Bidi.IsRtl(c)) (levels[k], right[k], afterRtl, arabic) = (1, true, true, true);
            else if (char.IsDigit(c)) (levels[k], right[k]) = (afterRtl ? 2 : latin, afterRtl);
            else if (char.IsLetter(c)) (levels[k], afterRtl, arabic) = (latin, false, false);
            else levels[k] = -1;
            afterArabic[k] = arabic;
        }
        for (int k = 1; k < text.Length - 1; k++)
            if ((text[k] is '.' or ',' or ':' or '/' || text[k] == '-' && !afterArabic[k]) && char.IsDigit(text[k - 1]) && char.IsDigit(text[k + 1]))
                (levels[k], right[k]) = (levels[k - 1], right[k - 1]);
        foreach (var (open, close) in BracketPairs(text))
        {
            bool along = false, against = false;
            for (int k = open + 1; k < close; k++)
                if (levels[k] >= 0) { if (right[k] == (paragraph == 1)) along = true; else against = true; }
            if (!along && !against) continue;
            int strong = open - 1;
            while (strong >= 0 && levels[strong] < 0) strong--;
            bool before = strong < 0 ? paragraph == 1 : right[strong];
            bool rtl = along ? paragraph == 1 : before;
            (levels[open], right[open]) = (levels[close], right[close]) = (rtl ? 1 : latin, rtl);
        }
        for (int k = 0; k < text.Length; k++)
        {
            if (levels[k] >= 0) continue;
            int next = k;
            while (next < text.Length && levels[next] < 0) next++;
            bool before = k == 0 ? paragraph == 1 : right[k - 1];
            bool after = next == text.Length ? paragraph == 1 : right[next];
            int level = before != after ? paragraph : before ? 1 : latin;
            for (; k < next; k++) (levels[k], right[k]) = (level, level == 1);
            k = next - 1;
        }
        return levels;
    }

    // Amedo 2026-12-23
    private static IEnumerable<(int Open, int Close)> BracketPairs(string text)
    {
        var pairs = new List<(int Open, int Close)>();
        var open = new Stack<int>();
        for (int k = 0; k < text.Length; k++)
        {
            if (text[k] is '(' or '[' or '{') open.Push(k);
            else if (text[k] is ')' or ']' or '}' && open.Any(o => text[o] == Mirror(text[k])))
            {
                while (text[open.Peek()] != Mirror(text[k])) open.Pop();
                pairs.Add((open.Pop(), k));
            }
        }
        return pairs.OrderBy(p => p.Open);
    }

    // Amedo 2026-12-23
    private static int[] Order(string text, int[] levels)
    {
        var order = new int[text.Length];
        for (int k = 0; k < order.Length; k++) order[k] = k;
        for (int level = 2; level >= 1; level--)
            for (int k = 0; k < order.Length; k++)
            {
                if (levels[order[k]] < level) continue;
                int end = k + 1;
                while (end < order.Length && levels[order[end]] >= level) end++;
                Array.Reverse(order, k, end - k);
                k = end;
            }
        for (int k = 0; k < order.Length; k++)
        {
            if (levels[order[k]] != 1 || !Transparent(text[order[k]])) continue;
            int end = k + 1;
            while (end < order.Length && levels[order[end]] == 1 && Transparent(text[order[end]])) end++;
            if (end < order.Length && levels[order[end]] == 1) end++;
            Array.Reverse(order, k, end - k);
            k = end - 1;
        }
        return order;
    }
}

// Amedo 2026-10-01
public static class RtlTextBox
{
    private sealed class State
    {
        public int Caret;
        public string Start = "";
    }

    private static uint _active;
    private static int _activeFrame;
    private static readonly Dictionary<uint, State> States = new();

    public static bool Active => _active != 0 && ImGui.GetFrameCount() - _activeFrame <= 1;

    public static bool Draw(string label, ref string text, Vector2 size, out bool committed)
    {
        committed = false;
        uint id = ImGui.GetID(label);
        if (!States.TryGetValue(id, out var state)) States[id] = state = new State { Caret = text.Length };
        var style = ImGui.GetStyle();
        var min = ImGui.GetCursorScreenPos();
        if (size.X <= 0f) size.X = MathF.Max(ImGui.GetContentRegionAvail().X, 40f);
        var max = min + size;
        ImGui.InvisibleButton(label, size);
        bool hovered = ImGui.IsItemHovered();
        bool clicked = ImGui.IsItemClicked(ImGuiMouseButton.Left);
        bool changed = false;
        bool active = _active == id;
        if (clicked && !active)
        {
            _active = id;
            active = true;
            state.Start = text;
        }
        else if (active && (ImGui.IsMouseClicked(ImGuiMouseButton.Left) && !hovered || ImGui.IsKeyPressed(ImGuiKey.Escape)))
        {
            _active = 0;
            active = false;
            committed = text != state.Start;
        }

        var list = ImGui.GetWindowDrawList();
        list.AddRectFilled(min, max, ImGui.GetColorU32(active ? ImGuiCol.FrameBgActive : hovered ? ImGuiCol.FrameBgHovered : ImGuiCol.FrameBg), style.FrameRounding);
        float lineHeight = ImGui.GetTextLineHeight();
        var lines = text.Split('\n');

        if (active)
        {
            _activeFrame = ImGui.GetFrameCount();
            ImGui.SetNextFrameWantCaptureKeyboard(true);
            var io = ImGui.GetIO();
            bool ctrl = io.KeyCtrl;
            for (int i = 0; i < io.InputQueueCharacters.Size; i++)
            {
                char c = (char)io.InputQueueCharacters[i];
                if (c < 32 || ctrl) continue;
                text = text.Insert(state.Caret, c.ToString());
                state.Caret++;
                changed = true;
            }
            LineBounds(text, state.Caret, out int lineStart, out int lineEnd);
            bool rtlLine = RtlText.HasRtl(text[lineStart..lineEnd]);
            if (ImGui.IsKeyPressed(ImGuiKey.Backspace) && state.Caret > 0) { text = text.Remove(state.Caret - 1, 1); state.Caret--; changed = true; }
            if (ImGui.IsKeyPressed(ImGuiKey.Delete) && state.Caret < text.Length) { text = text.Remove(state.Caret, 1); changed = true; }
            if (ImGui.IsKeyPressed(ImGuiKey.Enter) || ImGui.IsKeyPressed(ImGuiKey.KeypadEnter)) { text = text.Insert(state.Caret, "\n"); state.Caret++; changed = true; }
            if (ImGui.IsKeyPressed(ImGuiKey.LeftArrow)) state.Caret = Math.Clamp(state.Caret + (rtlLine ? 1 : -1), 0, text.Length);
            if (ImGui.IsKeyPressed(ImGuiKey.RightArrow)) state.Caret = Math.Clamp(state.Caret + (rtlLine ? -1 : 1), 0, text.Length);
            if (ImGui.IsKeyPressed(ImGuiKey.Home)) state.Caret = lineStart;
            if (ImGui.IsKeyPressed(ImGuiKey.End)) state.Caret = lineEnd;
            if (ctrl && ImGui.IsKeyPressed(ImGuiKey.V) && ImGui.GetClipboardText() is { Length: > 0 } paste)
            {
                paste = paste.Replace("\r\n", "\n").Replace('\r', '\n');
                text = text.Insert(state.Caret, paste);
                state.Caret += paste.Length;
                changed = true;
            }
            if (ctrl && ImGui.IsKeyPressed(ImGuiKey.C)) ImGui.SetClipboardText(text);
            if (ctrl && ImGui.IsKeyPressed(ImGuiKey.X)) { ImGui.SetClipboardText(text); text = ""; state.Caret = 0; changed = true; }
            if (changed) lines = text.Split('\n');
        }
        state.Caret = Math.Clamp(state.Caret, 0, text.Length);

        list.PushClipRect(min, max, true);
        float y = min.Y + style.FramePadding.Y;
        int offset = 0;
        uint colour = ImGui.GetColorU32(ImGuiCol.Text);
        foreach (var line in lines)
        {
            var row = RtlLine.Of(line, ImGui.GetFont(), ImGui.GetFontSize()); // Amedo 2026-12-23
            float x = RtlText.HasRtl(line) ? max.X - style.FramePadding.X - row.Width : min.X + style.FramePadding.X;
            list.AddText(new Vector2(x, y), colour, row.Visual);

            if (active && ImGui.IsMouseClicked(ImGuiMouseButton.Left) && hovered && ImGui.GetMousePos().Y >= y && ImGui.GetMousePos().Y < y + lineHeight)
                state.Caret = offset + row.CaretAt(ImGui.GetMousePos().X - x);
            if (active && state.Caret >= offset && state.Caret <= offset + line.Length)
            {
                float cx = x + row.CaretX(state.Caret - offset);
                if ((int)(ImGui.GetTime() * 2.0) % 2 == 0) list.AddLine(new Vector2(cx, y), new Vector2(cx, y + lineHeight), colour, 1.5f);
            }
            offset += line.Length + 1;
            y += lineHeight;
        }
        list.PopClipRect();
        return changed;
    }

    private static void LineBounds(string text, int caret, out int start, out int end)
    {
        start = caret > 0 ? text.LastIndexOf('\n', caret - 1) + 1 : 0;
        end = text.IndexOf('\n', caret);
        if (end < 0) end = text.Length;
    }
}
