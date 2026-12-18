using ImGuiNET;
using CrashEngine.Platform.Windows;

namespace CrashEngine.Core;

// Amedo 2026-12-17
public sealed partial class Engine
{
    public static bool PreferHighPerformanceGpu { get; set; }
    public static bool AdaptiveVSync { get; set; } = true;
    public static string GpuRenderer { get; private set; } = "";
    public static string? StrongerGpu { get; private set; }

    private static bool _gpuRequested;
    private double _gpuToast;
    private bool? _tearControl;

    // Amedo 2026-12-17
    private static void RequestStrongGpu()
    {
        if (!PreferHighPerformanceGpu || !OperatingSystem.IsWindows()) return;
        var result = GpuPreference.RequestHighPerformance();
        _gpuRequested = result == GpuPreference.Result.Requested;
        Console.WriteLine($"[Engine] high-performance GPU preference: {result}");
    }

    // Amedo 2026-12-17
    private void CheckGpu(string renderer)
    {
        GpuRenderer = renderer.Split('/')[0];
        if (!PreferHighPerformanceGpu || !OperatingSystem.IsWindows() || GpuPreference.IsDiscrete(renderer)) return;
        StrongerGpu = GpuPreference.DiscreteAdapter();
        if (StrongerGpu is null) return;
        Console.WriteLine($"[Engine] drawing on {GpuRenderer}, the stronger {StrongerGpu} is idle");
        _gpuToast = 10.0;
    }

    // Amedo 2026-12-17
    public static string? StrongerGpuNote => StrongerGpu is null ? null : $"Drawing on {GpuRenderer}: {StrongerGpu} is not in use. " +
        (_gpuRequested ? "Restart to use it." : "Windows Settings > Display > Graphics: set this program to High performance.");

    // Amedo 2026-12-17
    private void SetVSync(bool on)
    {
        _win.VSync = on;
        _adaptivePending = on && AdaptiveVSync && Desktop is not null;
    }

    private bool _adaptivePending;

    // Amedo 2026-12-17
    private void ApplyAdaptiveVSync()
    {
        if (!_adaptivePending) return;
        _adaptivePending = false;
        try
        {
            var glfw = Silk.NET.GLFW.GlfwProvider.GLFW.Value;
            _tearControl ??= glfw.ExtensionSupported("WGL_EXT_swap_control_tear") || glfw.ExtensionSupported("GLX_EXT_swap_control_tear");
            if (_tearControl == true) glfw.SwapInterval(-1);
        }
        catch
        {
            _tearControl = false;
        }
    }

    // Amedo 2026-12-17
    private void DrawGpuToast(double dt)
    {
        if (_gpuToast <= 0 || StrongerGpuNote is not { } text) return;
        _gpuToast -= dt;
        var size = ImGui.CalcTextSize(text);
        var pos = new System.Numerics.Vector2((ImGui.GetIO().DisplaySize.X - size.X) * 0.5f, 84f);
        var draw = ImGui.GetForegroundDrawList();
        draw.AddRectFilled(pos - new System.Numerics.Vector2(10f, 6f), pos + size + new System.Numerics.Vector2(10f, 6f), 0xC0000000, 6f);
        draw.AddText(pos, 0xFF40C0FF, text);
    }
}
