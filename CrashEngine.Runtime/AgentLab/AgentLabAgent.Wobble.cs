using System.Numerics;
using CrashEngine.Core;
using CrashEngine.Runtime.Physics;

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
        public uint Start_10C; // 2026-12-18: the context clock's time at the start (+0x10C)
        public Quaternion Rotation = Quaternion.Identity;
        public Vector3 Offset;
        public int Mode;
        public int Settle;
        public Vector3 RestPose;
        public Quaternion RestQuat = Quaternion.Identity;
        public float SettleDistance2 { get => RollRate_90; set => RollRate_90 = value; } // 2026-12-14
        public bool Sprung_108; // 2026-12-14
        public bool HasRestPose;
        public Vector3 SpringBox;
        public Vector3 LastPosition_40; // 2026-12-10
        public float RollRate_90 = 4f; // 2026-12-10
        public NavNode? Cover_D0; // 2026-12-14
        public NavRoute? CoverRoute_D8; // 2026-12-14
        public float CoverScore_DC; // 2026-12-14
    }

    private const uint SearchInBox = 1; // 2026-12-14
    private const int MostCoverLinks = 4; // 2026-12-14
    private const uint CoverKinds_309D64 = 0x252000; // 2026-12-14

    private bool _springRest_88; // Amedo
    private bool _searchEnded_88, _foundCover_88, _noCover_88; // 2026-12-14

    private WobbleState? _wobble;

    public bool Wobbling => _wobble is not null;

    private static uint WArg(List<uint> a, int i) => i < a.Count ? a[i] : 0u;
    private static float WFloat(List<uint> a, int i) => BitConverter.UInt32BitsToSingle(WArg(a, i));

    private float RandomSigned() => World.Rng.RandomSigned_18C0F0(); // Amedo

    // 2026-12-18
    private void FollowMotionBlock_23DB78(List<uint> args, TimeClock clock)
    {
        if (_wobble is null)
        {
            _wobble = ConstructTrajectory_237B88();
            StartFollowing_237BE0(_wobble, args, clock);
        }
        else if (!ReferenceEquals(_wobble.Args, args)) StartFollowing_237BE0(_wobble, args, clock);
    }

    // 2026-12-18
    private static WobbleState ConstructTrajectory_237B88() => new WobbleState();

    // 2026-12-18
    private void StartFollowing_237BE0(WobbleState w, List<uint> args, TimeClock clock)
    {
        if (w.Args is { } previous && args.Count > 28 && previous.Count > 28) // 2026-12-13
        {
            if (((previous[27] >> 13) & 1) != 0) args[27] |= 0x2000;
            args[28] |= previous[28];
        }
        uint a = WArg(args, 26);
        int mode = (int)((a >> 28) & 7);
        w.Args = args;
        w.Start_10C = clock.Time_04; // 2026-12-18: the clock handed in (0x237C50)
        w.Mode = mode;
        w.Settle = 0;
        if ((WArg(args, 12) & 0xFF) == 0xFF) // 2026-12-18
        {
            int entry = _attachedTo is { } holder ? holder.PathIndexOf_194C18(this) : -1;
            if (_attachedTo is null) { w.RestPose = SyncedPlacePosition(); w.RestQuat = LocalRotation; }
            else if (entry >= 0 && _attachedTo._attachments[entry].Relative is { } held) { w.RestPose = held.Translation; w.RestQuat = GameMath.MatrixToQuat_186900(held); }
            else { w.RestPose = SyncedPlacePosition(); w.RestQuat = LocalRotation; } // Amedo
            w.HasRestPose = true;
        }
        if (mode == 4) { StartCoverSearch_23FFA0(w); return; } // 2026-12-14
        if (mode == 1) w.Sprung_108 = true; // 2026-12-14
        if (mode == 1) StartSprings_2380C0(w); // Amedo
        if (mode is 1 or 2 or 3) // Amedo
        {
            StartContactRigid(args, mode);
            if (mode == 1) SpringsReady_2380C0(w); // Amedo
            UpdateContactRigid(w, clock); // 2026-12-18
            return;
        }
        for (int i = 0; i < 3; i++)
        {
            w.Amp[i] = WFloat(args, 3 + i);
            float phase = WFloat(args, 6 + i);
            if (((a >> (16 + i)) & 1) != 0) phase = World.Rng.RandomAround_18C210(0f, phase); // Amedo
            w.Phase[i] = GameMath.FromValue_11BFA0(phase, 0); // 2026-12-13
            w.PhaseOffset[i] = w.Phase[i]; // Amedo
        }
        w.SubMode = (int)(WArg(args, 27) & 7);
        if (mode == 0) w.RollRate_90 = GameMath.Ps2Div(1f, _logicalRadius); // 2026-12-10
        UpdateWobble(GameMath.Ps2Mul(StepTicks, AnimationPlayback.SecondsPerClockUnit), clock); // 2026-12-18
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
        if (!TakesPackets || _wobble is not { } w) return; // 2026-12-18
        var root = RootController();
        uint axes = WArg(a, 3);
        for (int i = 0; i < 3; i++)
            if (((axes >> i) & 1) != 0) w.PhaseOffset[i] = GameMath.Trunc(GameMath.Ps2Mul(root.FloatValueOf(WArg(a, i)), 182.04445f)); // 2026-12-18
    }

    // 2026-12-18
    private void AddWobblePhase_21C570(List<uint> a)
    {
        if (!TakesPackets || _wobble is not { } w) return;
        var root = RootController();
        uint axes = WArg(a, 3);
        for (int i = 0; i < 3; i++)
            if (((axes >> i) & 1) != 0)
                w.PhaseOffset[i] = GameMath.Trunc(GameMath.Ps2Mul(GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.CvtSW(w.PhaseOffset[i]), WobbleRadians), root.FloatValueOf(WArg(a, i))), 182.04445f));
    }

    // Amedo
    private void SetWobbleAmplitude_223AF8(List<uint> a)
    {
        if (!TakesPackets || _wobble is not { } w) return; // 2026-12-18
        var root = RootController();
        uint axes = WArg(a, 3);
        for (int i = 0; i < 3; i++)
            if (((axes >> i) & 1) != 0) w.Amp[i] = root.FloatValueOf(WArg(a, i));
    }

    internal void PreWobble()
    {
        float dt = GameMath.Ps2Mul(StepTicks, AnimationPlayback.SecondsPerClockUnit); // 2026-12-13
        if (_wobble is { Mode: 4 } cover) // 2026-12-14
        {
            if ((WArg(cover.Args, 0) & 0x1F) == SearchInBox && StepCoverSearch_239E70(cover) != 0) ReleaseTrajectory_23DD80(); // 2026-12-14
            return;
        }
        if (_wobble is { Mode: 1 or 2 or 3 } rigid) { UpdateContactRigid(rigid, ContextClock_197618()); return; } // 2026-12-18
        if (_wobble is not null) UpdateWobble(dt, ContextClock_197618()); // 2026-12-18
    }

    // Amedo
    private void HoldTrajectory_23B140()
    {
        if (_wobble is not { Mode: 0 } w || (WArg(w.Args, 12) & 0xFF) != 0xFF) return;
        if (((WArg(w.Args, 26) >> 12) & 1) == 0)
        {
            SetLocalPosition(w.RestPose); // 2026-12-18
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

    private void UpdateWobble(float dt, TimeClock clock)
    {
        if (_wobble is not { } w) return;
        var args = w.Args;
        uint a = WArg(args, 26), b = WArg(args, 27);
        Span<float> angle = stackalloc float[3];
        if (w.SubMode == 0)
            for (int i = 0; i < 3; i++)
                if (((b >> (3 + i)) & 1) != 0) angle[i] = StepCycle_235C88(w, i, dt); // 2026-12-13
        if (w.SubMode is 1 or 2 && WobbleSource_238748(w.SubMode)?._wobble is { } source) // Amedo
        {
            var followed = FollowOtherCycles_23A318(w, source); // 2026-12-13
            angle[0] = followed.X; angle[1] = followed.Y; angle[2] = followed.Z;
        }

        bool rest = (WArg(args, 12) & 0xFF) == 0xFF;
        int space = (int)(a & 7);
        if (((a >> 12) & 1) != 0)
        {
            if (rest && space is 1 or 2 or 7)
                for (int i = 0; i < 3; i++) w.Angles[i] = GameMath.Trunc(GameMath.Ps2Mul(angle[i], WobbleUnits)); // 2026-12-13
            else
                w.Rotation = GameMath.Euler_186780(GameMath.FromValue_11BFA0(angle[0], 0), // Amedo
                    GameMath.FromValue_11BFA0(angle[1], 0), GameMath.FromValue_11BFA0(angle[2], 0));
        }
        else // 2026-12-13
        {
            var values = new Vector4(angle[0], angle[1], angle[2], 1f);
            var move = new Vector3(values.X, values.Y, values.Z);
            if (rest)
                switch (space)
                {
                    case 1:
                        if (InformationPointer is { } information) // Amedo
                            move = MoveInSpace(Vector3.Zero, GameMath.QuatToMatrix_18E620(PlaceTransform.AsQuaternion(information.Rotation)), values);
                        break;
                    case 2:
                    {
                        var place = Place;
                        place.RotateAndTranslate_18AFA8();
                        move = MoveInSpace(Vector3.Zero, place.Matrix, values);
                        break;
                    }
                    case 7:
                        if (_storedSpace is { } stored) move = MoveInSpace(w.Offset, stored, values);
                        break;
                    case 4:
                        if (Alive(ref _slotAC) is { } tracked) // Amedo
                            move = MoveInSpace(w.RestPose, MatrixFacingFrom_22DB40(tracked), values);
                        break;
                }
            w.Offset = move;
        }

        float t = GameMath.Ps2Mul(GameMath.CvtSW((int)(clock.Time_04 - w.Start_10C)), World.Clocks.SecondsPerClockUnit_3097E0); // 2026-12-18: the context clock (0x238DB8)
        float duration = WFloat(args, 11);
        if (((a >> 13) & 1) != 0)
        {
            if (duration < t) { EndWobble(); return; }
            float fade = GameMath.Ps2Mul(WFloat(args, 10), t); // 2026-12-13
            for (int i = 0; i < 3; i++) w.Amp[i] = GameMath.Ps2Sub(WFloat(args, 3 + i), fade); // 2026-12-13
        }
        else if (((b >> 7) & 1) != 0)
        {
            float s = GameMath.Ps2Div(t, duration); // 2026-12-13
            float k = GameMath.Ps2Sub(GameMath.Ps2Mul(s, GameMath.Ps2Mul(s, 3f)), GameMath.Ps2Mul(GameMath.Ps2Mul(GameMath.Ps2Add(s, s), s), s)); // 2026-12-13
            for (int i = 0; i < 3; i++) w.Amp[i] = GameMath.Ps2Mul(WFloat(args, 3 + i), k); // 2026-12-13
        }
    }

    // 2026-12-13
    private static Vector3 MoveInSpace(Vector3 from, in Matrix4x4 space, Vector4 values)
    {
        var turned = GameMath.Rotate3_18E4B8(space, values);
        return new Vector3(GameMath.Ps2Add(from.X, turned.X), GameMath.Ps2Add(from.Y, turned.Y), GameMath.Ps2Add(from.Z, turned.Z));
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

    // 2026-12-13
    private float StepCycle_235C88(WobbleState w, int axis, float elapsed)
    {
        var args = w.Args;
        uint a = WArg(args, 26);
        int wave = (int)((a >> (3 + 3 * axis)) & 7);
        float freq = WFloat(args, axis);
        int step = wave == 5 ? GameMath.Trunc(GameMath.Ps2Mul(GameMath.Ps2Mul(GameMath.Ps2Mul(w.Amp[axis], elapsed), freq), WobbleUnits))
                             : GameMath.Trunc(GameMath.Ps2Mul(GameMath.Ps2Mul(elapsed, freq), WobbleUnits));
        w.Phase[axis] = (w.Phase[axis] + step) & 0xFFFF;
        return Wave(w, axis);
    }

    // 2026-12-13
    private Vector3 FollowOtherCycles_23A318(WobbleState w, WobbleState other)
    {
        uint b = WArg(w.Args, 27);
        var values = Vector3.Zero;
        for (int i = 0; i < 3; i++)
            if (((b >> (3 + i)) & 1) != 0)
            {
                w.Phase[i] = (other.Phase[i] + w.PhaseOffset[i]) & 0xFFFF;
                values[i] = Wave(w, i);
            }
        return values;
    }

    // 2026-12-13
    private float Wave(WobbleState w, int axis)
    {
        var args = w.Args;
        uint a = WArg(args, 26);
        int wave = (int)((a >> (3 + 3 * axis)) & 7);
        float freq = WFloat(args, axis);
        float v;
        switch (wave)
        {
            case 1: v = GameMath.Ps2Mul(w.Amp[axis], GameMath.Sin_18B8C0(w.Phase[axis])); break;
            case 2:
            case 3: v = (GameMath.Trunc(GameMath.Ps2Mul(freq, GameMath.Ps2Mul(GameMath.CvtSW(w.Phase[axis]), WobbleRadians))) & 1) != 0 ? -w.Amp[axis] : w.Amp[axis]; break;
            case 4: v = World.Rng.GetRandFloat__18C130(w.Amp[axis]); break; // Amedo
            case 5: v = GameMath.Ps2Mul(GameMath.CvtSW(w.Phase[axis]), WobbleRadians); break;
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
        if (place.MoveBy(new Vector4(w.Offset, 0f))) // 2026-12-13
        {
            ShowPlace(); // Amedo 2026-12-07
            MarkMoved_197048(); // 2026-12-07
        }
        if ((a & 0x0C008000) == 0) // 2026-12-13
        {
            if (((WArg(args, 27) >> 9) & 1) == 0 || Alive(ref _slotAC) is not { } tracked) return;
            var theirs = tracked.Place;
            theirs.SyncPosition();
            SteerTowards_22CD68(new Vector3(theirs.Position.X, theirs.Position.Y, theirs.Position.Z), 1f, 0f, 90f);
            return;
        }
        place.SyncPosition(); // 2026-12-10
        var position = new Vector3(place.Position.X, place.Position.Y, place.Position.Z); // 2026-12-10
        var moved = new Vector3(GameMath.Ps2Sub(position.X, w.LastPosition_40.X), GameMath.Ps2Sub(position.Y, w.LastPosition_40.Y), GameMath.Ps2Sub(position.Z, w.LastPosition_40.Z)); // 2026-12-10
        switch ((a >> 26) & 3) // 2026-12-10
        {
            case 1: RollAlongY_22E138(w.RollRate_90, ref moved); break; // 2026-12-10
            case 2: RollAlongX_22E2F8(w.RollRate_90, ref moved); break; // 2026-12-10
            case 3: SpinAlongMove_22E4B0(moved, ((WArg(args, 27) >> 6) & 1) != 0, WFloat(args, 9)); break; // 2026-12-10
            default: // 2026-12-13
            {
                int yaw = GameMath.Yaw_18C830(new Vector4(moved, 1f));
                place.SyncRotation();
                place.MarkTurned();
                GameMath.AnglesOfRotation_18D740(PlaceTransform.AsQuaternion(place.Rotation), out int pitch, out _, out int roll);
                place.Rotation = PlaceTransform.AsVector(GameMath.Euler_186780(pitch, yaw, roll));
                ShowPlace(); // Amedo 2026-12-13
                MarkMoved_197048();
                break;
            }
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

    // 2026-12-14
    private void StartCoverSearch_23FFA0(WobbleState trajectory)
    {
        trajectory.CoverScore_DC = 0f;
        if ((WArg(trajectory.Args, 0) & 0x1F) != SearchInBox) return;
        trajectory.Cover_D0 = null;
        trajectory.Settle = 0;
        ReleaseRoute_20EFC8();
        GatherCoverPositions_237F78(trajectory);
    }

    // 2026-12-14
    private void GatherCoverPositions_237F78(WobbleState trajectory)
    {
        float halfWidth = WFloat(trajectory.Args, 1), halfHeight = WFloat(trajectory.Args, 2);
        var here = SyncedPlacePosition();
        var box = new MinMaxBox
        {
            Min = new Vector4(GameMath.Ps2Add(-halfWidth, here.X), GameMath.Ps2Add(-halfHeight, here.Y), GameMath.Ps2Add(-halfWidth, here.Z), 1f),
            Max = new Vector4(GameMath.Ps2Add(halfWidth, here.X), GameMath.Ps2Add(halfHeight, here.Y), GameMath.Ps2Add(halfWidth, here.Z), 1f),
        };
        trajectory.CoverRoute_D8 ??= new NavRoute();
        trajectory.Settle = World.PathFinder.CollectInside_251FF0(box, trajectory.CoverRoute_D8);
    }

    // 2026-12-14
    private uint StepCoverSearch_239E70(WobbleState trajectory)
    {
        if (trajectory.Settle == 0)
        {
            trajectory.CoverRoute_D8 = null;
            return 1;
        }
        trajectory.Settle = (trajectory.Settle - 1) & 0xFFFF;
        if (World.PathFinder.PositionAt_253588(trajectory.CoverRoute_D8!, trajectory.Settle & 0xFF) is { } candidate && candidate.Paths.Count < MostCoverLinks)
        {
            var player = World.Player;
            var eye = Vector4.Zero;
            float playerHeight = 0f;
            if (player is not null)
            {
                var place = player.Place;
                place.SyncPosition();
                eye = place.Position;
                var tall = player.Cell.Collision_10.Box_30;
                playerHeight = GameMath.Ps2Sub(tall.Max.Y, tall.Min.Y);
            }
            var mine = Cell.Collision_10.Box_30;
            var spot = new Vector4(candidate.Position, 1f);
            float height = GameMath.Ps2Sub(mine.Max.Y, mine.Min.Y);
            float playerHalf = GameMath.Ps2Mul(playerHeight, 0.5f);
            spot.Y = GameMath.Ps2Add(spot.Y, height);
            eye.Y = GameMath.Ps2Add(eye.Y, playerHalf);
            var way = eye;
            way.X = GameMath.Ps2Sub(way.X, spot.X);
            way.Y = GameMath.Ps2Sub(way.Y, spot.Y);
            way.Z = GameMath.Ps2Sub(way.Z, spot.Z);
            float length = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(way.X, way.X), GameMath.Ps2Mul(way.Y, way.Y)), GameMath.Ps2Mul(way.Z, way.Z)));
            var query = World.StartQuery(0x80, 1, 0x10, true, null);
            query.SkipInQuery_1EFCC8(Cell);
            query.Skipped_1C = player?.Cell;
            float score = 0f;
            if (CollisionWorld.LineOfSight_280958(Chunk.Collision, Chunk.Cells_160, spot, ref way, 0x40, query, CoverKinds_309D64))
            {
                var here = SyncedPlacePosition();
                float x = GameMath.Ps2Sub(here.X, eye.X), y = GameMath.Ps2Sub(here.Y, eye.Y), z = GameMath.Ps2Sub(here.Z, eye.Z);
                float away = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(x, x), GameMath.Ps2Mul(y, y)), GameMath.Ps2Mul(z, z)));
                x = GameMath.Ps2Sub(spot.X, here.X);
                y = GameMath.Ps2Sub(spot.Y, here.Y);
                z = GameMath.Ps2Sub(spot.Z, here.Z);
                float near = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(x, x), GameMath.Ps2Mul(y, y)), GameMath.Ps2Mul(z, z));
                spot.X = GameMath.Ps2Sub(spot.X, eye.X);
                spot.Y = GameMath.Ps2Sub(spot.Y, eye.Y);
                spot.Z = GameMath.Ps2Sub(spot.Z, eye.Z);
                float nx = GameMath.Ps2Sub(here.X, spot.X), ny = GameMath.Ps2Sub(here.Y, spot.Y), nz = GameMath.Ps2Sub(here.Z, spot.Z);
                score = GameMath.Ps2Add(GameMath.Ps2Div(100f, near),
                    GameMath.Ps2Mul(GameMath.Ps2Sub(GameMath.Ps2Div(away, length), 1f), WFloat(trajectory.Args, 4)));
                float scale = GameMath.InvLength_11C030(2.4999998e-09f, nx, ny, nz);
                nx = GameMath.Ps2Mul(nx, scale);
                ny = GameMath.Ps2Mul(ny, scale);
                nz = GameMath.Ps2Mul(nz, scale);
                float facing = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(spot.X, nx), GameMath.Ps2Mul(spot.Y, ny)), GameMath.Ps2Mul(spot.Z, nz));
                score = GameMath.Ps2Add(score, GameMath.Ps2Div(WFloat(trajectory.Args, 3), facing));
            }
            if (trajectory.CoverScore_DC < score)
            {
                trajectory.CoverScore_DC = score;
                trajectory.Cover_D0 = candidate;
            }
        }
        if (trajectory.Settle != 0) return 0;
        trajectory.CoverRoute_D8 = null;
        if (trajectory.Cover_D0 is not { } cover)
        {
            _searchEnded_88 = true;
            _noCover_88 = true;
            return 0;
        }
        Store(cover.Position);
        _searchEnded_88 = true;
        _foundCover_88 = true;
        return 1;
    }
}
