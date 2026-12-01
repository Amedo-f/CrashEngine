using System.Text.Json.Serialization;

namespace CrashEngine.Runtime.Camera;

// Amedo 2026-11-29
public sealed class PlayerCameraValues
{
    public const float GameClosest = 2f;
    public const float GameFarthest = 13f;
    public const float GameEyeFollowRate = 6f;
    public const float GameTurnFollowRate = 1f;

    public const uint FieldOfViewAddress = 0x30A450;
    public const uint LookAtLowAddress = 0x30B7B4;
    public const uint LookAtHighAddress = 0x30B7C4;
    public const uint RestPitchAddress = 0x30A658;
    public const uint PitchLowestAddress = 0x30A1E8;
    public const uint PitchHighestAddress = 0x30A1F0;
    public const uint PitchStickSpeedAddress = 0x30A1D8;
    public const uint DirectionStickSpeedAddress = 0x30A1E0;
    public const uint DodgeSpeedPitchAddress = 0x30A1C8;
    public const uint DodgeSpeedDirectionAddress = 0x30A1D0;

    public int? FieldOfView { get; set; }
    public float? LookAtLow { get; set; }
    public float? LookAtHigh { get; set; }
    public float? Closest { get; set; }
    public float? Farthest { get; set; }
    public int? RestPitch { get; set; }
    public int? PitchLowest { get; set; }
    public int? PitchHighest { get; set; }
    public int? PitchStickSpeed { get; set; }
    public int? DirectionStickSpeed { get; set; }
    public float? EyeFollowRate { get; set; }
    public float? TurnFollowRate { get; set; }
    public int? DodgeSpeedPitch { get; set; }
    public int? DodgeSpeedDirection { get; set; }

    [JsonIgnore]
    public bool IsEmpty =>
        FieldOfView is null && LookAtLow is null && LookAtHigh is null && Closest is null && Farthest is null &&
        RestPitch is null && PitchLowest is null && PitchHighest is null && PitchStickSpeed is null &&
        DirectionStickSpeed is null && EyeFollowRate is null && TurnFollowRate is null && DodgeSpeedPitch is null && DodgeSpeedDirection is null;

    public PlayerCameraValues Clone() => (PlayerCameraValues)MemberwiseClone(); // Amedo 2026-11-30

    public static CamMemory GameConstants => _gameConstants ??= NewGameConstants(); // Amedo 2026-11-30
    private static CamMemory? _gameConstants;

    private static CamMemory NewGameConstants()
    {
        var m = new CamMemory();
        _ = new GameCamera(m);
        return m;
    }

    public void ApplyConstants(CamMemory m)
    {
        if (LookAtLow is { } low) m.F(LookAtLowAddress, low);
        if (LookAtHigh is { } high) m.F(LookAtHighAddress, high);
        if (RestPitch is { } rest) m.I(RestPitchAddress, rest);
        if (PitchLowest is { } lowest) m.I(PitchLowestAddress, lowest);
        if (PitchHighest is { } highest) m.I(PitchHighestAddress, highest);
        if (PitchStickSpeed is { } pitchStick) m.I(PitchStickSpeedAddress, pitchStick);
        if (DirectionStickSpeed is { } directionStick) m.I(DirectionStickSpeedAddress, directionStick);
        if (DodgeSpeedPitch is { } dodgePitch) m.I(DodgeSpeedPitchAddress, dodgePitch);
        if (DodgeSpeedDirection is { } dodgeDirection) m.I(DodgeSpeedDirectionAddress, dodgeDirection);
    }
}
