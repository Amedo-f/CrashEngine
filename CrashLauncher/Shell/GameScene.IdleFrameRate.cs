using System.Diagnostics;
using CrashEngine.Core;
using ImGuiNET;

namespace CrashLauncher;

// Amedo 2026-11-29
public sealed partial class GameScene
{
    private const double IdleAfterSeconds = 1.0;
    private long _lastActivity = Stopwatch.GetTimestamp();

    private void TickIdleFrameRate(bool touched)
    {
        var io = ImGui.GetIO();
        bool active = touched || Simulating || io.MouseDelta.X != 0f || io.MouseDelta.Y != 0f || io.InputQueueCharacters.Size > 0;
        long now = Stopwatch.GetTimestamp();
        if (active) _lastActivity = now;
        int idleFps = GraphicsSettings.Current.EditorIdleFps;
        bool idle = (now - _lastActivity) / (double)Stopwatch.Frequency >= IdleAfterSeconds;
        Engine.TemporaryFrameCap = idleFps > 0 && idle ? idleFps : 0;
    }

    private static void DrawIdleFrameRateMenu()
    {
        if (!ImGui.BeginMenu("Frame Rate When Idle")) return;
        var s = GraphicsSettings.Current;
        foreach (int fps in GraphicsSettings.EditorIdleFpsChoices)
        {
            string label = fps == 0 ? "Full (always)" : $"{fps} fps after 1 s without input";
            if (ImGui.MenuItem(label, null, s.EditorIdleFps == fps)) GraphicsSettings.Set(s with { EditorIdleFps = fps });
        }
        ImGui.EndMenu();
    }
}
