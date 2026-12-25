using CrashEngine.Core;
using ImGuiNET;
using System.Numerics;

namespace CrashLauncher;

// Amedo 2026-11-22
public sealed partial class GameScene
{
    private const float ToastHoldSeconds = 1.2f;
    private const float ToastFadeSeconds = 1.3f;
    private const float ToastRise = 24f;
    private const float ToastSize = 30f;

    private string? _toastText;
    private double _toastStart;

    private void ShowToast(string text)
    {
        _toastText = RtlText.Visual(text); // Amedo 2026-12-23
        _toastStart = ImGui.GetTime();
    }

    private void DrawToast()
    {
        if (_toastText is not { } text) return;
        float age = (float)(ImGui.GetTime() - _toastStart);
        if (age >= ToastHoldSeconds + ToastFadeSeconds) { _toastText = null; return; }
        float fade = age <= ToastHoldSeconds ? 0f : (age - ToastHoldSeconds) / ToastFadeSeconds;
        float alpha = 1f - fade * fade;
        float appear = MathF.Min(1f, age / 0.15f);

        var font = ImGui.GetFont();
        var size = font.CalcTextSizeA(ToastSize, float.MaxValue, 0f, text);
        float w = ViewW > 0 ? ViewW : Engine.Instance.Width;
        float h = ViewH > 0 ? ViewH : Engine.Instance.Height;
        var at = ViewOrigin + new Vector2((w - size.X) * 0.5f, h * 0.38f - size.Y * 0.5f - ToastRise * fade + (1f - appear) * 8f);
        var draw = ImGui.GetForegroundDrawList();
        draw.AddText(font, ToastSize, at + new Vector2(2f, 2f), ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.6f * alpha * appear)), text);
        draw.AddText(font, ToastSize, at, ImGui.GetColorU32(new Vector4(1f, 1f, 1f, alpha * appear)), text);
    }
}
