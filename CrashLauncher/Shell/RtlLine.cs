using System.Numerics;
using ImGuiNET;

namespace CrashLauncher;

// Amedo 2026-12-23
public sealed class RtlLine
{
    private const int CacheLimit = 1024;
    private static readonly Dictionary<(string Text, nint Font, float Size, bool Code), RtlLine> Cache = new();

    private readonly int[] _sources;
    private readonly float[] _x;
    private readonly float[] _left, _right;
    private readonly bool[] _rtl;

    public string Visual { get; }

    public float Width => _x[^1];

    public static unsafe RtlLine Of(string text, ImFontPtr font, float size, Func<string, IEnumerable<int>>? codeCuts = null, float tab = 0f)
    {
        var key = (text, (nint)font.NativePtr, size, codeCuts is not null);
        if (Cache.TryGetValue(key, out var line)) return line;
        if (Cache.Count >= CacheLimit) Cache.Clear();
        return Cache[key] = new RtlLine(text, font, size / font.FontSize, codeCuts, tab);
    }

    private RtlLine(string text, ImFontPtr font, float scale, Func<string, IEnumerable<int>>? codeCuts, float tab)
    {
        var sources = new List<int>(text.Length);
        var directions = new List<bool>(text.Length);
        Visual = codeCuts is null ? RtlText.Visual(text, sources, directions) : RtlText.Code(text, codeCuts(text), sources, directions);
        _sources = sources.ToArray();
        _x = new float[Visual.Length + 1];
        _left = new float[text.Length];
        _right = new float[text.Length];
        _rtl = new bool[text.Length];
        var drawn = new bool[text.Length];
        for (int k = 0; k < Visual.Length; k++)
        {
            char c = Visual[k];
            float x = _x[k];
            _x[k + 1] = c == '\t' && tab > 0f ? (MathF.Floor(x / tab) + 1f) * tab : c == '\r' ? x : x + font.GetCharAdvance(c) * scale;
            int s = _sources[k];
            (_left[s], _right[s], _rtl[s], drawn[s]) = (x, _x[k + 1], directions[k], true);
        }
        for (int s = 1; s < text.Length; s++)
        {
            if (drawn[s]) continue;
            int joined = s - 1;
            while (joined > 0 && _right[joined] <= _left[joined]) joined--;
            float middle = (_left[joined] + _right[joined]) * 0.5f;
            (_left[s], _right[s], _rtl[s]) = (_left[joined], middle, true);
            _left[joined] = middle;
        }
    }

    public int Source(int visual) => _sources[visual];

    public float X(int visual) => _x[visual];

    public float CaretX(int caret)
    {
        if (_left.Length == 0) return 0f;
        if (caret <= 0) return _rtl[0] ? _right[0] : _left[0];
        int before = Math.Min(caret, _left.Length) - 1;
        return _rtl[before] ? _left[before] : _right[before];
    }

    public int CaretAt(float x)
    {
        int best = 0;
        float bestDistance = float.MaxValue;
        for (int caret = 0; caret <= _left.Length; caret++)
        {
            float d = MathF.Abs(CaretX(caret) - x);
            if (d >= bestDistance) continue;
            bestDistance = d;
            best = caret;
        }
        return best;
    }

    public void Mark(ImDrawListPtr list, Vector2 at, float height, int from, int to, uint colour)
    {
        for (int k = 0; k < _sources.Length; k++)
        {
            if (_sources[k] < from || _sources[k] >= to) continue;
            int end = k + 1;
            while (end < _sources.Length && _sources[end] >= from && _sources[end] < to) end++;
            list.AddRectFilled(at + new Vector2(_x[k], 0f), at + new Vector2(_x[end], height), colour);
            k = end;
        }
    }
}
