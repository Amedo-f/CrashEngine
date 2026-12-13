using System.Numerics;
using CrashEngine.Core;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-12-11
public sealed partial class RuntimeSounds
{
    // Amedo 2026-12-11
    public readonly record struct SoundPlace(WorldChunk? Chunk_A0, Vector4 Position);

    public Func<bool>? HasListener_30A520 { get; set; } // Amedo 2026-12-11
    public Func<Matrix4x4>? ListenerMatrix_18AFA8 { get; set; } // Amedo 2026-12-11
    public Func<WorldChunk?>? ListenerChunk_A0 { get; set; } // Amedo 2026-12-11
    public Func<WorldChunk?>? ViewOwnerChunk_309840 { get; set; } // Amedo 2026-12-11
    public Func<int>? Frame_3097C8 { get; set; } // Amedo 2026-12-11

    private bool HasListener => HasListener_30A520?.Invoke() == true; // Amedo 2026-12-11
    private int Frame => Frame_3097C8?.Invoke() ?? 0; // Amedo 2026-12-11

    // Amedo 2026-12-11
    private Matrix4x4 ListenerView() => GameMath.RigidInverse_18E808(ListenerMatrix_18AFA8?.Invoke() ?? Matrix4x4.Identity);

    // Amedo 2026-12-11
    public static bool ChunkToListener_1DCEB0(WorldChunk? chunk, int frame, WorldChunk? home, in Matrix4x4 view, out Matrix4x4 toView)
    {
        toView = view;
        if (chunk is null || frame != chunk.DrawFrame) return false;
        if (!ReferenceEquals(chunk, home)) toView = GameMath.Mul_18E5A0(chunk.ToRoot, view);
        return true;
    }

    // Amedo 2026-12-11
    internal Matrix4x4 ListenerViewOrIdentity() => HasListener ? ListenerView() : Matrix4x4.Identity;

    // Amedo 2026-12-11
    internal WorldChunk? HomeChunk => ViewOwnerChunk_309840?.Invoke();

    // Amedo 2026-12-11
    internal int FrameNow => Frame;

    // Amedo 2026-12-11
    internal static Vector3 Heard(in Matrix4x4 toView, in Vector4 position)
    {
        var at = GameMath.Transform_18E4F0(toView, position);
        return new Vector3(at.X, at.Y, at.Z);
    }

    // Amedo 2026-12-11
    public static string? ListenerPlace_1DEC38(bool listener, WorldChunk? chunk, int frame, Func<bool> freeVoice, Func<Matrix4x4> camera,
        WorldChunk? cameraChunk, in Vector4 position, out Vector3 heard)
    {
        heard = default;
        if (!listener) return "no camera";
        if (chunk is null) return "no chunk";
        if ((uint)(frame - chunk.DrawFrame) >= 2) return "chunk not drawn";
        if (!freeVoice()) return "no free voice";
        var view = GameMath.RigidInverse_18E808(camera());
        if (!ReferenceEquals(chunk, cameraChunk)) view = GameMath.Mul_18E5A0(chunk.ToRoot, view);
        heard = Heard(view, position);
        return null;
    }

    // Amedo 2026-12-11
    private int PlaySoundAtPosition_1DEC38(PS2AnySound s, ushort id, int group, SoundPlace place, int key, float volume, float pitch, ref SoundVoice voice,
        string who, string kind, int use, bool repeat, bool log)
    {
        string? why = ListenerPlace_1DEC38(HasListener, place.Chunk_A0, Frame, () => Mixer.HasFreeVoice_1DF7A0(key),
            () => ListenerMatrix_18AFA8?.Invoke() ?? Matrix4x4.Identity, ListenerChunk_A0?.Invoke(), place.Position, out var at);
        if (why is null)
        {
            if (PlaySoundAt_1DF430(volume, pitch, ref voice, BasePitchOf(s), at, OutputMode_309AC8) != -1)
                return Begin(s, id, HardwarePitch_1E5D08(voice.Pitch_18), voice.Left_10, voice.Right_14, $"{kind}3D at {GameMath.Length(at):0.0}u", who,
                    repeat: repeat, category: group, key: key, use: use, signed15: true);
            why = $"inaudible at {GameMath.Length(at):0.0}u";
        }
        if (log)
        {
            Rejected++;
            Log?.Invoke($"[sound {Clock?.Invoke() ?? 0:0.00}s] {why}: 0x{id:X} by {who}");
        }
        return -1;
    }
}
