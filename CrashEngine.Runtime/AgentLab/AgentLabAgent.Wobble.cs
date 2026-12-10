using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-27
public sealed partial class AgentLabAgent
{
    private const float WobbleUnits = 10430.378f;
    private const float WobbleRadians = 9.58738e-5f;

    private sealed class WobbleState
    {
        public List<uint> Args = null!;
        public readonly float[] Amp = new float[3];
        public readonly int[] Phase = new int[3];
        public readonly int[] PhaseOffset = new int[3]; // Amedo
        public readonly int[] Angles = new int[3];
        public Matrix4x4? AttachedTurn; // Amedo
        public int SubMode;
        public double Start;
        public Quaternion Rotation = Quaternion.Identity;
        public Vector3 Offset;
        public int Mode;
        public int Settle;
        public Vector3 RestPose;
        public Quaternion RestQuat = Quaternion.Identity;
        public float SettleDistance2 = 4f; // Amedo
        public bool HasRestPose;
        public Vector3 SpringBox;
        public Vector3 LastPosition_40; // 2026-12-10
        public float RollRate_90 = 4f; // 2026-12-10
    }

    private bool _springRest_88; // Amedo

    private WobbleState? _wobble;

    public bool Wobbling => _wobble is not null;

    private static uint WArg(List<uint> a, int i) => i < a.Count ? a[i] : 0u;
    private static float WFloat(List<uint> a, int i) => BitConverter.UInt32BitsToSingle(WArg(a, i));

    private float RandomSigned() => World.Rng.RandomSigned_18C0F0(); // Amedo

    private void SetWobble(List<uint> args)
    {
        if (_wobble is { } current && ReferenceEquals(current.Args, args)) return;
        uint a = WArg(args, 26);
        int mode = (int)((a >> 28) & 7);
        if (mode == 4)
        {
            World.Unimplemented("command", 12, "wobble mode 4 (0x23FFA0)");
            return;
        }
        var w = _wobble ??= new WobbleState();
        w.Args = args;
        w.Start = World.Now;
        w.Mode = mode;
        w.Settle = 0;
        w.SettleDistance2 = 4f; // Amedo
        if ((WArg(args, 12) & 0xFF) == 0xFF) { w.RestPose = LocalMatrix.Translation; w.RestQuat = LocalRotation; w.HasRestPose = true; } // Amedo
        if (mode == 1) StartSprings_2380C0(w); // Amedo
        if (mode is 1 or 2 or 3) // Amedo
        {
            StartContactRigid(args, mode);
            if (mode == 1) SpringsReady_2380C0(w); // Amedo
            UpdateContactRigid(w);
            return;
        }
        for (int i = 0; i < 3; i++)
        {
            w.Amp[i] = WFloat(args, 3 + i);
            float phase = WFloat(args, 6 + i);
            if (((a >> (16 + i)) & 1) != 0) phase = World.Rng.RandomAround_18C210(0f, phase); // Amedo
            w.Phase[i] = (int)(phase * WobbleUnits);
            w.PhaseOffset[i] = w.Phase[i]; // Amedo
        }
        w.SubMode = (int)(WArg(args, 27) & 7);
        if (mode == 0) w.RollRate_90 = GameMath.Ps2Div(1f, _logicalRadius); // 2026-12-10
        UpdateWobble(StepDt);
    }

    private void ClearWobble() => _wobble = null;

    // Amedo
    private void LetGoOfTrajectory_240220()
    {
        if (_wobble is { Mode: >= 1 and <= 3 }) ReleaseRigidBody_23DED8(); // Amedo
    }

    // Amedo
    private void ReleaseTrajectory_23DD80()
    {
        if (_wobble is not null) LetGoOfTrajectory_240220();
        _wobble = null;
    }

    // Amedo
    private void ReleaseMotionBlock_23DDD0()
    {
        if (_contactResponse is not null)
        {
            if (_wobble is not null) LetGoOfTrajectory_240220();
            _wobble = null;
            _contactResponse = null;
            _springRest_88 = false; // Amedo 2026-11-13
        }
        AgentFlags &= ~0x8000u;
        StopSound_23D4D8(); // 2026-12-03
    }

    // Amedo
    private void AlterWobblePhase_21C320(List<uint> a)
    {
        if (_wobble is not { } w) return;
        var root = RootController();
        uint axes = WArg(a, 3);
        for (int i = 0; i < 3; i++)
            if (((axes >> i) & 1) != 0) w.PhaseOffset[i] = (int)(root.FloatValueOf(WArg(a, i)) * 182.04445f);
    }

    // Amedo
    private void SetWobbleAmplitude_223AF8(List<uint> a)
    {
        if (_wobble is not { } w) return;
        var root = RootController();
        uint axes = WArg(a, 3);
        for (int i = 0; i < 3; i++)
            if (((axes >> i) & 1) != 0) w.Amp[i] = root.FloatValueOf(WArg(a, i));
    }

    internal void PreWobble()
    {
        float dt = StepDt; // Amedo
        if (_wobble is { Mode: 1 or 2 or 3 } rigid) { UpdateContactRigid(rigid); return; } // Amedo
        if (_wobble is not null) UpdateWobble(dt); // Amedo 2026-09-30
    }

    // Amedo
    private void HoldTrajectory_23B140()
    {
        if (_wobble is not { Mode: 0 } w || (WArg(w.Args, 12) & 0xFF) != 0xFF) return;
        if (((WArg(w.Args, 26) >> 12) & 1) == 0)
        {
            if (LocalMatrix.Translation != w.RestPose) SetLocalPosition(w.RestPose);
            return;
        }
        if (_attachedTo is not null) return; // Amedo
        if (LocalRotation != w.RestQuat) SetLocalRotation(w.RestQuat);
    }

    // Amedo
    private void SetTrajectoryRest50(Vector3 position)
    {
        if (_wobble is { } w) w.RestPose = position;
    }

    // Amedo
    private void SetTrajectoryRest60(Quaternion rotation)
    {
        if (_wobble is { } w) w.RestQuat = rotation;
    }

    private void UpdateWobble(float dt)
    {
        if (_wobble is not { } w) return;
        var args = w.Args;
        uint a = WArg(args, 26), b = WArg(args, 27);
        Span<float> angle = stackalloc float[3];
        if (w.SubMode == 0)
            for (int i = 0; i < 3; i++)
                if (((b >> (3 + i)) & 1) != 0) angle[i] = Oscillate(w, i, dt);
        if (w.SubMode is 1 or 2 && WobbleSource_238748(w.SubMode)?._wobble is { } source) // Amedo
            for (int i = 0; i < 3; i++)
                if (((b >> (3 + i)) & 1) != 0)
                {
                    w.Phase[i] = (source.Phase[i] + w.PhaseOffset[i]) & 0xFFFF;
                    angle[i] = Wave(w, i);
                }

        bool rest = (WArg(args, 12) & 0xFF) == 0xFF;
        int space = (int)(a & 7);
        if (((a >> 12) & 1) != 0)
        {
            if (rest && space is 1 or 2 or 7)
                for (int i = 0; i < 3; i++) w.Angles[i] = (int)(angle[i] * WobbleUnits);
            else
                w.Rotation = GameMath.Euler_186780(GameMath.FromValue_11BFA0(angle[0], 0), // Amedo
                    GameMath.FromValue_11BFA0(angle[1], 0), GameMath.FromValue_11BFA0(angle[2], 0));
        }
        else w.Offset = new Vector3(angle[0], angle[1], angle[2]);

        float t = (World.NowTicks - TicksOf(w.Start)) * TickTime; // Amedo
        float duration = WFloat(args, 11);
        if (((a >> 13) & 1) != 0)
        {
            if (duration < t) { EndWobble(); return; }
            float rate = WFloat(args, 10);
            for (int i = 0; i < 3; i++) w.Amp[i] = WFloat(args, 3 + i) - rate * t;
        }
        else if (((b >> 7) & 1) != 0)
        {
            float s = t / duration;
            float k = 3f * s * s - 2f * s * s * s;
            for (int i = 0; i < 3; i++) w.Amp[i] = WFloat(args, 3 + i) * k;
        }
    }

    // Amedo
    private AgentLabAgent? WobbleSource_238748(int subMode)
    {
        if (subMode == 2) return LinkAt(0);
        if (!_hasFocusObject || _focusObject is not { } focus) return null;
        if (!focus.Asleep && !focus.Destroyed) return focus; // 2026-12-04
        _focusObject = null;
        _hasFocusObject = _hasFocusPosition = false;
        return null;
    }

    private float Oscillate(WobbleState w, int axis, float dt)
    {
        var args = w.Args;
        uint a = WArg(args, 26);
        int wave = (int)((a >> (3 + 3 * axis)) & 7);
        float freq = WFloat(args, axis);
        int step = wave == 5 ? (int)(w.Amp[axis] * dt * freq * WobbleUnits) : (int)(dt * freq * WobbleUnits);
        w.Phase[axis] = (w.Phase[axis] + step) & 0xFFFF;
        return Wave(w, axis);
    }

    // Amedo
    private float Wave(WobbleState w, int axis)
    {
        var args = w.Args;
        uint a = WArg(args, 26);
        int wave = (int)((a >> (3 + 3 * axis)) & 7);
        float freq = WFloat(args, axis);
        float v;
        switch (wave)
        {
            case 1: v = w.Amp[axis] * GameMath.SinCos(w.Phase[axis] * WobbleRadians).Sin; break; // Amedo
            case 2:
            case 3: v = ((int)(freq * (w.Phase[axis] * WobbleRadians)) & 1) != 0 ? -w.Amp[axis] : w.Amp[axis]; break;
            case 4: v = World.Rng.GetRandFloat__18C130(w.Amp[axis]); break; // Amedo
            case 5: v = w.Phase[axis] * WobbleRadians; break;
            default: return 0f;
        }
        return ((a >> (20 + 2 * axis)) & 3) switch
        {
            2 => MathF.Abs(v),
            1 => -MathF.Abs(v),
            _ => v,
        };
    }

    private void EndWobble() => _wobble = null;

    // 2026-12-07
    private static uint TurnAboutAxes(PlaceTransform place, int[] angles)
    {
        uint turned = place.TurnPlaceAboutX_19A788(angles[0]) != 0 ? 1u : 0u;
        turned |= place.TurnPlaceAboutY_19A840(angles[1]) != 0 ? 1u : 0u;
        turned |= place.TurnPlaceAboutZ_19A8F8(angles[2]) != 0 ? 1u : 0u;
        return turned;
    }

    // Amedo
    private void TrajectoryFrame_23A6D8()
    {
        if (_wobble is not { Mode: 0 } w) return;
        var args = w.Args;
        uint a = WArg(args, 26);
        if ((WArg(args, 12) & 0xFF) != 0xFF) return;
        int space = (int)(a & 7);
        var place = Place; // 2026-12-07
        if (((a >> 12) & 1) != 0)
        {
            if (space == 1 && _attachedTo is not null) // Amedo
            {
                w.AttachedTurn = GameMath.QuatToMatrix_18E620(GameMath.Euler_186780(w.Angles[0], w.Angles[1], w.Angles[2]));
                return;
            }
            w.AttachedTurn = null;
            uint turned;
            switch (space) // 2026-12-07
            {
                case 1:
                    place.SyncRotation();
                    if (InformationPointer is { } information && place.TurnTo(information.Rotation)) MarkMoved_197048();
                    turned = TurnAboutAxes(place, w.Angles);
                    break;
                case 2:
                    turned = TurnAboutAxes(place, w.Angles);
                    break;
                case 7 when _storedSpace is { } stored:
                    place.SyncRotation();
                    if (place.TurnTo(PlaceTransform.AsVector(RotationOf(stored)))) MarkMoved_197048(); // Amedo
                    turned = TurnAboutAxes(place, w.Angles);
                    break;
                default:
                    turned = place.TurnPlace_19A5B8(PlaceTransform.AsVector(w.Rotation));
                    break;
            }
            ShowPlace(); // Amedo 2026-12-07
            if (turned != 0) MarkMoved_197048(); // 2026-12-07
            return;
        }
        var rotation = LocalRotation;
        var offset = space switch
        {
            1 => Vector3.Transform(w.Offset, RotationOf(_initMatrix)), // Amedo
            2 => Vector3.Transform(w.Offset, rotation),
            7 when _storedSpace is { } stored => Vector3.TransformNormal(w.Offset, stored),
            _ => w.Offset,
        };
        if (place.MoveBy(new Vector4(offset, 0f))) // 2026-12-10
        {
            ShowPlace(); // Amedo 2026-12-07
            MarkMoved_197048(); // 2026-12-07
        }
        if ((a & 0x0C008000) == 0) return; // 2026-12-10
        place.SyncPosition(); // 2026-12-10
        var position = new Vector3(place.Position.X, place.Position.Y, place.Position.Z); // 2026-12-10
        var moved = new Vector3(GameMath.Ps2Sub(position.X, w.LastPosition_40.X), GameMath.Ps2Sub(position.Y, w.LastPosition_40.Y), GameMath.Ps2Sub(position.Z, w.LastPosition_40.Z)); // 2026-12-10
        switch ((a >> 26) & 3) // 2026-12-10
        {
            case 1: RollAlongY_22E138(w.RollRate_90, ref moved); break; // 2026-12-10
            case 2: RollAlongX_22E2F8(w.RollRate_90, ref moved); break; // 2026-12-10
            case 3: SpinAlongMove_22E4B0(moved, ((WArg(args, 27) >> 6) & 1) != 0, WFloat(args, 9)); break; // 2026-12-10
            default: World.Unimplemented("command", 12, "position wobble faces its move (0x23A6D8)"); break; // 2026-12-10
        }
        w.LastPosition_40 = position; // 2026-12-10
    }

    // 2026-12-10
    private void RollAlongY_22E138(float rate, ref Vector3 moved)
    {
        float length = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(moved.X, moved.X), GameMath.Ps2Mul(moved.Y, moved.Y)), GameMath.Ps2Mul(moved.Z, moved.Z)));
        if (!(0.001f < length)) return;
        float inverse = GameMath.Ps2Div(1f, length);
        float turn = GameMath.Ps2Mul(length, rate);
        moved = new Vector3(GameMath.Ps2Mul(moved.X, inverse), GameMath.Ps2Mul(moved.Y, inverse), GameMath.Ps2Mul(moved.Z, inverse));
        int angle = GameMath.FromValue_11BFA0(turn, 0);
        var axis = new Vector3(GameMath.Ps2Sub(GameMath.Ps2Mul(1f, moved.Z), GameMath.Ps2Mul(0f, moved.Y)),
                               GameMath.Ps2Sub(GameMath.Ps2Mul(0f, moved.X), GameMath.Ps2Mul(0f, moved.Z)),
                               GameMath.Ps2Sub(GameMath.Ps2Mul(0f, moved.Y), GameMath.Ps2Mul(1f, moved.X)));
        var rotation = GameMath.AxisAngle_18D798(axis, angle);
        if (Place.TurnPlace_19A5B8(PlaceTransform.AsVector(rotation)) != 0) MarkMoved_197048();
    }

    // 2026-12-10
    private void RollAlongX_22E2F8(float rate, ref Vector3 moved)
    {
        float length = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(moved.X, moved.X), GameMath.Ps2Mul(moved.Y, moved.Y)), GameMath.Ps2Mul(moved.Z, moved.Z)));
        float inverse = GameMath.Ps2Div(1f, length);
        float turn = GameMath.Ps2Mul(length, rate);
        moved = new Vector3(GameMath.Ps2Mul(moved.X, inverse), GameMath.Ps2Mul(moved.Y, inverse), GameMath.Ps2Mul(moved.Z, inverse));
        int angle = GameMath.FromValue_11BFA0(turn, 0);
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        var forward = new Vector3(place.Matrix.M31, place.Matrix.M32, place.Matrix.M33);
        float axisY = GameMath.Ps2Sub(GameMath.Ps2Mul(moved.Z, forward.X), GameMath.Ps2Mul(moved.X, forward.Z));
        if (axisY < 0f) angle = -angle;
        if (place.TurnPlaceAboutZ_19A8F8(angle) != 0) MarkMoved_197048();
    }

    // 2026-12-10
    private void SpinAlongMove_22E4B0(Vector3 moved, bool bySize, float degreesPerUnit)
    {
        int angle = GameMath.FromValue_11BFA0(degreesPerUnit, 1);
        int axis;
        float amount;
        if (moved.X != 0f) { axis = 0; amount = moved.X; }
        else if (moved.Y != 0f) { axis = 1; amount = moved.Y; }
        else if (moved.Z != 0f) { axis = 2; amount = moved.Z; }
        else return;
        if (bySize) amount = MathF.Abs(amount);
        int turn = GameMath.Trunc(GameMath.Ps2Mul(GameMath.CvtSW(angle), amount));
        var place = Place;
        uint turned = axis == 0 ? place.TurnPlaceAboutX_19A788(turn) : axis == 1 ? place.TurnPlaceAboutY_19A840(turn) : place.TurnPlaceAboutZ_19A8F8(turn);
        if (turned != 0) MarkMoved_197048();
    }
}
