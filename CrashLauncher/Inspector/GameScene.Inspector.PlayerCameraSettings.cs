using CrashEngine.Core;
using ImGuiNET;
using PCV = CrashEngine.Runtime.Camera.PlayerCameraValues;

namespace CrashLauncher;

// Amedo 2026-11-29
public sealed partial class GameScene : Scene
{
    private enum PlayerCameraUnit { Number, Angle, AnglePerSecond }

    private sealed record PlayerCameraSetting(string Group, string Label, string Tip, PlayerCameraUnit Unit, string Source,
                                              Func<PCV, float?> Get, Action<PCV, float?> Set, float Game);

    private int _playerCameraVersion; // Amedo 2026-11-30
    private PlayerCameraUndoState? _playerCameraUndo;
    private PlayerCameraUndoState PlayerCameraUndo => _playerCameraUndo ??= new PlayerCameraUndoState(this);

    // Amedo 2026-11-30
    private sealed class PlayerCameraUndoState(GameScene scene)
    {
        public string Json
        {
            get => System.Text.Json.JsonSerializer.Serialize(scene.GetGameProject()?.PlayerCamera);
            set
            {
                if (scene.GetGameProject() is not { } proj) return;
                proj.PlayerCamera = System.Text.Json.JsonSerializer.Deserialize<PCV>(value);
                if (!scene.Simulating) proj.Save();
                scene._playerCameraVersion++;
                scene._playerCameraSettled = false;
            }
        }
    }

    private static float GameAngle(uint address) => PCV.GameConstants.I(address);
    private static float GameNumber(uint address) => PCV.GameConstants.F(address);
    private static int? Units(float? v) => v is { } f ? (int)f : null;

    private static readonly PlayerCameraSetting[] PlayerCameraSettings =
    [
        new("View", "Field of view", "How wide the player camera sees. Cutscenes keep the game's own.", PlayerCameraUnit.Angle,
            "0x30A450 (player uses only)", v => v.FieldOfView, (v, x) => v.FieldOfView = Units(x), GameAngle(PCV.FieldOfViewAddress)),
        new("Look-at point", "Low offset", "Height of the lower look-at point above Crash.", PlayerCameraUnit.Number,
            "0x30B7B4", v => v.LookAtLow, (v, x) => v.LookAtLow = x, GameNumber(PCV.LookAtLowAddress)),
        new("Look-at point", "High offset", "Height of the upper look-at point above Crash.", PlayerCameraUnit.Number,
            "0x30B7C4", v => v.LookAtHigh, (v, x) => v.LookAtHigh = x, GameNumber(PCV.LookAtHighAddress)),
        new("Distance", "Closest", "The distance at the Lowest pitch. While playing, the distance follows the pitch between Closest and Farthest.", PlayerCameraUnit.Number,
            "0x141F68 / 0x1422F0 / 0x142668 (D+0x468)", v => v.Closest, (v, x) => v.Closest = x, PCV.GameClosest),
        new("Distance", "Farthest", "The distance at the Highest pitch. While playing, the distance follows the pitch between Closest and Farthest.", PlayerCameraUnit.Number,
            "0x141F68 / 0x1422F0 / 0x142668 (D+0x46C)", v => v.Farthest, (v, x) => v.Farthest = x, PCV.GameFarthest),
        new("Pitch", "Rest pitch", "The up/down angle the camera eases back to. The obstacle check looks along it too.", PlayerCameraUnit.Angle,
            "0x30A658", v => v.RestPitch, (v, x) => v.RestPitch = Units(x), GameAngle(PCV.RestPitchAddress)),
        new("Pitch", "Lowest", "The lowest up/down angle.", PlayerCameraUnit.Angle,
            "0x30A1E8", v => v.PitchLowest, (v, x) => v.PitchLowest = Units(x), GameAngle(PCV.PitchLowestAddress)),
        new("Pitch", "Highest", "The highest up/down angle.", PlayerCameraUnit.Angle,
            "0x30A1F0", v => v.PitchHighest, (v, x) => v.PitchHighest = Units(x), GameAngle(PCV.PitchHighestAddress)),
        new("Pitch", "Stick speed", "How fast the right stick tilts the camera up/down.", PlayerCameraUnit.AnglePerSecond,
            "0x30A1D8", v => v.PitchStickSpeed, (v, x) => v.PitchStickSpeed = Units(x), GameAngle(PCV.PitchStickSpeedAddress)),
        new("Direction", "Stick speed", "How fast the right stick turns the camera around Crash.", PlayerCameraUnit.AnglePerSecond,
            "0x30A1E0", v => v.DirectionStickSpeed, (v, x) => v.DirectionStickSpeed = Units(x), GameAngle(PCV.DirectionStickSpeedAddress)),
        new("Follow", "Eye follow rate", "How quickly the camera moves to its spot (each frame: rate x frame time of the way left).", PlayerCameraUnit.Number,
            "0x272EE0 / 0x142668 (Y+0x390)", v => v.EyeFollowRate, (v, x) => v.EyeFollowRate = x, PCV.GameEyeFollowRate),
        new("Follow", "Turn follow rate", "How quickly the camera turns to face where it looks.", PlayerCameraUnit.Number,
            "0x272EE0 / 0x142668 (Y+0x394)", v => v.TurnFollowRate, (v, x) => v.TurnFollowRate = x, PCV.GameTurnFollowRate),
        new("Obstacles", "Dodge speed (pitch)", "How fast the camera tilts away from walls in its way.", PlayerCameraUnit.AnglePerSecond,
            "0x30A1C8", v => v.DodgeSpeedPitch, (v, x) => v.DodgeSpeedPitch = Units(x), GameAngle(PCV.DodgeSpeedPitchAddress)),
        new("Obstacles", "Dodge speed (direction)", "How fast the camera turns away from walls in its way.", PlayerCameraUnit.AnglePerSecond,
            "0x30A1D0", v => v.DodgeSpeedDirection, (v, x) => v.DodgeSpeedDirection = Units(x), GameAngle(PCV.DodgeSpeedDirectionAddress)),
    ];

    private void DrawPlayerCameraSettings()
    {
        if (GetGameProject() is not { } proj) return;
        ImGui.SeparatorText("Settings");
        ImGui.TextDisabled("Every project starts with the game's values. PC and mobile; Build ISO (PS2) keeps the game's.");
        if (Simulating)
            ImGui.TextColored(new System.Numerics.Vector4(1f, 0.75f, 0.3f, 1f), "Playing: changes show now and go back on Stop. Save Chunk keeps them.");
        var values = proj.PlayerCamera ?? new PCV();
        bool changed = false, done = false;
        string group = "";
        foreach (var s in PlayerCameraSettings)
        {
            if (s.Group != group)
            {
                group = s.Group;
                ImGui.TextDisabled(group);
            }
            ImGui.PushID(s.Group + s.Label);
            float? own = s.Get(values);
            float raw = own ?? s.Game;
            float shown = s.Unit == PlayerCameraUnit.Number ? raw : PlayerCameraStart.Degrees((int)raw);
            ImGui.SetNextItemWidth(120f);
            string format = s.Unit switch { PlayerCameraUnit.Angle => "%.2f°", PlayerCameraUnit.AnglePerSecond => "%.1f°/s", _ => "%.3f" };
            if (ImGui.DragFloat(s.Label, ref shown, s.Unit == PlayerCameraUnit.Number ? 0.05f : 0.5f, 0f, 0f, format))
            {
                float next = s.Unit == PlayerCameraUnit.Number ? shown : MathF.Round(shown * 65536f / 360f);
                s.Set(values, BitConverter.SingleToUInt32Bits(next) == BitConverter.SingleToUInt32Bits(s.Game) ? null : next);
                changed = true;
            }
            if (ImGui.IsItemDeactivatedAfterEdit()) done = true;
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip($"{s.Tip}\nGame: {(s.Unit == PlayerCameraUnit.Number ? s.Game.ToString("0.###") : $"{PlayerCameraStart.Degrees((int)s.Game):0.##}°")}" +
                                 (_playerCameraAddresses ? $"\nFrom {s.Source}" : ""));
            if (own is not null)
            {
                ImGui.SameLine();
                if (ImGui.SmallButton("Reset")) { s.Set(values, null); changed = done = true; }
            }
            ImGui.PopID();
        }
        bool any = !values.IsEmpty;
        ImGui.BeginDisabled(!any);
        if (ImGui.Button("Reset All to Game##pcamresetall")) { values = new PCV(); changed = done = true; }
        ImGui.EndDisabled();
        if (changed)
        {
            proj.PlayerCamera = values.IsEmpty ? null : values;
            _playerCameraVersion++; // Amedo 2026-11-30
        }
        if (done && !Simulating)
        {
            proj.Save();
            _playerCameraSettled = false;
        }
    }
}
