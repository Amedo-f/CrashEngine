using Twinsanity.TwinsanityInterchange.Common.AgentLab;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-26
public sealed partial class AgentLabAgent
{
    private const int PacketDelay = 10;
    private const int PacketRandRange = 15;
    private const int PacketTimeBase_30A598 = 0; // 2026-12-15

    private bool _packetApplied;
    private bool _packetRunning;
    private int _packetStart; // 2026-12-15
    private int _packetEnd_54; // 2026-12-15
    private uint _syncUnit_50; // 2026-12-15
    private TwinBehaviourControlPacket? _lastPacket; // 2026-12-15

    private void ApplyPacket(TwinBehaviourControlPacket packet)
    {
        ControlPacket  = packet;
        _packetApplied = true;
    }

    private void EndPacket()
    {
        ControlPacket  = null;
        _packetApplied = false;
        _packetRunning = false;
        _lastPacket    = null; // 2026-12-15
    }

    // 2026-12-18
    private void EndPacket_20C268()
    {
        _packetRunning = false;
        var ended = ControlPacket;
        ControlPacket = null;
        if (!TakesPackets || ended is null) return;
        if (ended.Motion == TwinBehaviourControlPacket.MotionType.NO_MOTION) return;
        if (_otherChannel is { ControlPacket: { } playing } && playing.Motion != TwinBehaviourControlPacket.MotionType.NO_MOTION) return;
        _motion.Set(PacketMotion.TranslationDone | PacketMotion.RotationDone, true);
    }

    // 2026-12-15
    private void EndRunningPacket()
    {
        _lastPacket = ControlPacket;
        ControlPacket = null;
        _packetRunning = false;
    }

    // 2026-12-15
    private void PacketEnded_23D8B0(bool fromRunner = true)
    {
        if (fromRunner && _otherChannel is { Receivers: not null, ControlPacket: not null }) return; // 2026-12-18
        _moveLeg = null;
        _turnLeg = null;
        _forces = null;
    }

    private void StartPacket()
    {
        HoldTrajectory_23B140(); // 2026-12-15
        StartPacketMotion_20C580(); // 2026-12-15
        if (Tracing && ControlPacket is { } packet) Trace($"packet start: motion {packet.Motion}, end {(_packetEnd_54 <= 0 ? "none" : $"{(_packetEnd_54 - World.NowTicks) / 9000.0:0.00}s")}" + // 2026-12-15
              $", move {(_translationDone ? "-" : $"{_moveLeg?.Start_0} -> {_moveLeg?.Target_10}")} turn {(_rotationDone ? "-" : $"{_turnLeg?.Start_10} -> {_turnLeg?.Target_20}")} rate {_motion.InverseDuration_4:0.###}/s"); // 2026-12-15
    }

    // 2026-12-15
    private void CheckPacketEnd_20E328()
    {
        var packet = ControlPacket!;
        if (packet.Stalls) return;
        bool over = false;
        if (PacketTimeBase_30A598 < _packetEnd_54) over = !(World.NowTicks < _packetEnd_54);
        if (over)
        {
            EndRunningPacket();
            return;
        }
        if (_syncUnit_50 == 0) return;
        World.Unimplemented("motion target", (int)packet.Space, "SyncUnit end"); // 2026-12-15
    }

    private TwinBehaviourControlPacket? PacketFinished()
    {
        if (ControlPacket is not null || _lastPacket is not { } packet) return null; // 2026-12-15
        _lastPacket = null; // 2026-12-15
        Trace("packet finished");
        return packet;
    }

    private bool PacketFloat(TwinBehaviourControlPacket packet, int field, out float value)
    {
        value = 0f;
        if (field >= packet.Bytes.Count) return false;
        byte b = packet.Bytes[field];
        if (b == 0xFF) return false;
        if ((b & 0x80) != 0) { value = RootController().FloatVar(b & 0x7F); return true; } // Amedo
        if (b >= packet.Floats.Count) return false;
        value = BitConverter.UInt32BitsToSingle(packet.Floats[b]);
        return true;
    }

    public float[]? FloatParams { get; set; } // Amedo 2026-09-27
}
