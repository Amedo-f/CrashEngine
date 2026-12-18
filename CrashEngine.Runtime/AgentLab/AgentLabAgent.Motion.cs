using System.Numerics;
using System.Runtime.CompilerServices;
using Twinsanity.TwinsanityInterchange.Common.AgentLab;
using CrashEngine.Core;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-26
public sealed partial class AgentLabAgent
{
    private const int PacketSelector = 0;
    private const int PacketKeyIndex = 1;
    private const int PacketMoveSpeed = 2;
    private const int PacketTurnSpeed = 3;
    private const int PacketRawPosX = 4;
    private const int PacketPitch = 7;
    private const int PacketAcDist18 = 18; // 2026-12-15
    private const int PacketDecDist = 19;
    private const int PacketAcDist = 20;
    private const int PacketSyncUnit = 21;
    private const int PacketJointIndex = 22; // 2026-12-15
    private const byte NoJoint = 0xFF; // 2026-12-15
    private const float FlatEpsilon = 1e-06f; // 2026-12-15
    private const float NoTimeInverse = 1e30f; // 2026-12-15
    private const float InstantTurnInverse = 10000f; // 2026-12-15

    private Matrix4x4 _initMatrix = Matrix4x4.Identity;

    private PacketMotion _motion = new PacketMotion().Construct_20E700(); // 2026-12-15
    private PacketMove? _moveLeg; // 2026-12-15
    private PacketTurn? _turnLeg; // 2026-12-15
    private PacketForces? _forces; // 2026-12-15
    private bool _accelerates_88; // 2026-12-15
    private byte _joint_27 = NoJoint; // 2026-12-15

    // 2026-12-15
    private bool _translationDone
    {
        get => _motion.Has(PacketMotion.TranslationDone);
        set => _motion.Set(PacketMotion.TranslationDone, value);
    }

    // 2026-12-15
    private bool _rotationDone
    {
        get => _motion.Has(PacketMotion.RotationDone);
        set => _motion.Set(PacketMotion.RotationDone, value);
    }

    // 2026-12-15
    private bool _motionUnused3
    {
        get => _motion.Has(PacketMotion.Unused3);
        set => _motion.Set(PacketMotion.Unused3, value);
    }

    private ref Vector3 _moveStart => ref Unsafe.As<Vector4, Vector3>(ref MakeMoveLeg().Start_0); // 2026-12-15
    private ref Vector3 _moveTarget => ref Unsafe.As<Vector4, Vector3>(ref MakeMoveLeg().Target_10); // 2026-12-15
    private ref Quaternion _rotTarget => ref Unsafe.As<Vector4, Quaternion>(ref MakeTurnLeg().Target_20); // 2026-12-15
    private ref float _moveRate => ref _motion.InverseDuration_4; // 2026-12-15
    private ref float _chaseSpeed => ref _motion.ChaseSpeed_10; // 2026-12-15
    private ref float _chaseCurrentSpeed => ref _motion.Speed_C; // 2026-12-15

    private PlaceTransform? _place; // Amedo 2026-12-07
    private Matrix4x4 _placeMatrix = Matrix4x4.Identity; // Amedo 2026-12-07

    // Amedo 2026-12-07
    internal PlaceTransform Place
    {
        get
        {
            if (_place is null)
            {
                var m = Entity.Transform.LocalMatrix ?? Matrix4x4.CreateTranslation(Entity.Transform.Position);
                MakePlace_25D828(new Vector4(m.Translation, 1f), PlaceTransform.AsVector(GameMath.MatrixToQuat_186900(m)));
            }
            return _place!;
        }
    }

    // 2026-12-07
    internal void MakePlace_25D828(Vector4 position, Vector4 rotation)
    {
        var place = new PlaceTransform().Construct_18AE40();
        place.Reset_199BE0();
        place.SyncPosition();
        place.MoveTo(position);
        place.SyncRotation();
        place.TurnTo(rotation);
        _place = place;
        ShowPlace(); // Amedo
    }

    // Amedo 2026-12-07
    internal static (Vector4 Position, Vector4 Rotation) InstanceRecordPlace_25D828(Entity e, CrashEngine.Importer.InstanceData data)
    {
        var s = data.Source;
        var m = e.Transform.LocalMatrix ?? Matrix4x4.CreateTranslation(e.Transform.Position);
        if (m == CrashEngine.Importer.ChunkImporter.InstanceMatrix(s))
        {
            var q = GameMath.Euler_186780(RawAngle(s.RotationX), RawAngle(s.RotationY), RawAngle(s.RotationZ)); // 2026-12-07
            return (new Vector4(s.Position.X, s.Position.Y, s.Position.Z, s.Position.W), PlaceTransform.AsVector(q)); // 2026-12-07
        }
        return (new Vector4(m.Translation, 1f), PlaceTransform.AsVector(GameMath.MatrixToQuat_186900(m)));
    }

    private static int RawAngle(Twinsanity.TwinsanityInterchange.Common.TwinIntegerRotation r) => (int)(r.Angle | (uint)r.Fract << 16); // 2026-12-07

    // Amedo 2026-12-07
    internal void ShowPlace()
    {
        _placeMatrix = _place!.Rebuilt();
        Entity.Transform.LocalMatrix = _placeMatrix;
    }

    // Amedo 2026-12-07
    internal void TakeEditorMatrix(Matrix4x4 m)
    {
        if (_place is null || m == _placeMatrix) return;
        GameMatrix = m;
    }

    // Amedo 2026-12-07
    private Matrix4x4 LocalMatrix
    {
        get
        {
            _ = Place;
            return _placeMatrix;
        }
    }

    // Amedo 2026-09-27
    public Matrix4x4 GameMatrix
    {
        get
        {
            _ = Place; // Amedo 2026-12-07
            return Entity.Transform.LocalMatrix ?? _placeMatrix; // Amedo 2026-12-07
        }
        set
        {
            Place.SetPlaceMatrix_18AF40(value); // 2026-12-07
            ShowPlace(); // Amedo 2026-12-07
            MarkMoved_197048(); // Amedo
        }
    }

    private void SetLocalPosition(Vector3 position) => SetLocalPosition(new Vector4(position, 1f)); // 2026-12-14

    // 2026-12-14
    private void SetLocalPosition(Vector4 position)
    {
        var place = Place;
        place.SyncPosition(); // 2026-12-07
        if (!place.MoveTo(position)) return; // 2026-12-07
        PlaceMoved(); // Amedo 2026-12-12
    }

    // Amedo 2026-12-12
    internal void PlaceMoved()
    {
        ShowPlace(); // Amedo 2026-12-07
        MarkMoved_197048(); // 2026-12-07
    }

    // 2026-12-18
    internal Matrix4x4 PlaceMatrix_18AFA8()
    {
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        return place.Matrix;
    }

    private Quaternion LocalRotation
    {
        get
        {
            var place = Place;
            place.SyncRotation(); // 2026-12-07
            return PlaceTransform.AsQuaternion(place.Rotation); // 2026-12-07
        }
    }

    internal void SetLocalRotation(Quaternion rotation)
    {
        var place = Place;
        place.SyncRotation(); // 2026-12-07
        if (!place.TurnTo(PlaceTransform.AsVector(rotation))) return; // 2026-12-07
        ShowPlace(); // Amedo 2026-12-07
        MarkMoved_197048(); // 2026-12-07
    }

    // Amedo 2026-12-12
    internal void TurnByPitch(int pitch)
    {
        if (pitch == 0) return;
        var place = Place;
        place.SyncRotation();
        place.MarkTurned();
        place.Rotation = PlaceTransform.AsVector(GameMath.Mul_18D558(PlaceTransform.AsQuaternion(place.Rotation), GameMath.RotationX_18D590(pitch)));
        ShowPlace();
        MarkMoved_197048();
    }

    // 2026-12-15
    private PacketMove MakeMoveLeg()
    {
        _moveLeg ??= new PacketMove().Construct_20E640();
        _moveLeg.Motion_50 = _motion;
        return _moveLeg;
    }

    // 2026-12-15
    private PacketTurn MakeTurnLeg()
    {
        _turnLeg ??= new PacketTurn().Construct_20F228();
        _turnLeg.Motion_0 = _motion;
        return _turnLeg;
    }

    // 2026-12-15
    private PacketForces MakeForces()
    {
        _forces ??= new PacketForces().Construct_20F0E8();
        _forces.Motion_50 = _motion;
        return _forces;
    }

    // Amedo
    private void MoveInstance_23C280(Vector3 position) => MoveInstance_23C280(new Vector4(position, 1f)); // 2026-12-14

    // 2026-12-14
    private void MoveInstance_23C280(Vector4 position)
    {
        if (!_springRest_88)
        {
            SetLocalPosition(position);
            return;
        }
        if (_storedPlace_F0 is not { } stored || ControlPacket is { Space: TwinBehaviourControlPacket.SpaceType.STORED_SPACE }) return; // 2026-12-15
        stored.SyncPosition(); // 2026-12-15
        stored.MoveTo(position); // 2026-12-15
    }

    // 2026-12-15
    private void TurnInstance_23C468(in Vector4 rotation)
    {
        if (!_springRest_88)
        {
            var place = Place;
            place.SyncRotation();
            if (!place.TurnTo(rotation)) return;
            PlaceMoved(); // 2026-12-15
            return;
        }
        if (_storedPlace_F0 is not { } stored || ControlPacket is { Space: TwinBehaviourControlPacket.SpaceType.STORED_SPACE }) return;
        stored.SyncRotation();
        stored.TurnTo(rotation);
    }

    // 2026-12-15
    private static float InverseOf(float duration, float noTime) => MathF.Abs(duration) > 5e-05f ? Ps2Div(1f, duration) : noTime;

    // 2026-12-15
    private static float AcceleratedDuration(float distance, float speed, float acceleration, float deceleration) =>
        Ps2Add(Ps2Add(acceleration, Ps2Sub(Ps2Sub(Ps2Div(distance, speed), Ps2Mul(acceleration, 0.5f)), Ps2Mul(deceleration, 0.5f))), deceleration);

    // 2026-12-15
    private static float SmoothCurve(float t) => Ps2Sub(Ps2Mul(t, Ps2Mul(t, 3f)), Ps2Mul(Ps2Mul(Ps2Add(t, t), t), t));

    // 2026-12-15
    private int PacketElapsedTicks => World.NowTicks - _packetStart;

    // 2026-12-15
    private static void AddTransformed(ref Vector4 target, in Vector4 offset, in Matrix4x4 m)
    {
        float x = Ps2Add(Ps2Add(Ps2Mul(m.M11, offset.X), Ps2Mul(m.M21, offset.Y)), Ps2Mul(m.M31, offset.Z));
        float y = Ps2Add(Ps2Add(Ps2Mul(m.M12, offset.X), Ps2Mul(m.M22, offset.Y)), Ps2Mul(m.M32, offset.Z));
        float z = Ps2Add(Ps2Add(Ps2Mul(m.M13, offset.X), Ps2Mul(m.M23, offset.Y)), Ps2Mul(m.M33, offset.Z));
        target.X = Ps2Add(target.X, x);
        target.Z = Ps2Add(target.Z, z);
        target.Y = Ps2Add(target.Y, y);
    }

    // 2026-12-15
    private static void FaceDirection(ref Vector4 target, in Vector4 direction)
    {
        if (FlatEpsilon < Ps2Add(Ps2Mul(direction.X, direction.X), Ps2Mul(direction.Z, direction.Z)))
        {
            target = PlaceTransform.AsVector(RotationY_18D620(Yaw_18C830(direction)));
            return;
        }
        target.Z = 0f;
        target.Y = 0f;
        target.X = 0f;
        target.W = 1f;
    }

    // 2026-12-15
    private void StartPacketMotion_20C580()
    {
        var packet = ControlPacket!;
        _packetStart = World.NowTicks;
        _lastPacket = null;
        _syncUnit_50 = 0;
        _packetRunning = true;
        _packetEnd_54 = 0;
        var place = Place;
        place.SyncPosition();
        var position = place.Position;
        uint selector = SourceNone;
        var focusPosition = new Vector4(0f, 0f, 0f, 1f);
        Vector4? focus = null;
        AgentLabAgent? instance = null;
        Vector3? key = null;
        Vector3? step = null;
        PacketMove? translator = null;
        var motionKind = packet.Motion;
        _accelerates_88 = false;
        if (PacketInt(packet, PacketSelector) is { } sel) selector = sel;

        if (PacketFloat(packet, PacketDelay, out float delay))
        {
            _packetEnd_54 = _packetStart + Trunc(Ps2Mul(delay, AnimationPlayback.ClockUnitsPerSecond));
            if (PacketFloat(packet, PacketRandRange, out float range))
                _packetEnd_54 += Trunc(Ps2Mul(Ps2Mul(World.Rng.GetRandFloat_18C0B8(), range), AnimationPlayback.ClockUnitsPerSecond));
        }
        else if (PacketInt(packet, PacketSyncUnit) is { } sync)
        {
            _syncUnit_50 = sync;
            World.Unimplemented("motion target", (int)packet.Space, "SyncUnit"); // 2026-12-15
        }

        bool keyed = true;
        if (selector != SourceNone && _syncUnit_50 == 0)
        {
            keyed = false;
            if (selector != RefFocusObject) instance = Participant((int)selector);
            else if (FocusIsCamera) focus = FocusObjectPosition is { } camera ? new Vector4(camera, 1f) : null; // 2026-12-15
            else
            {
                instance = FocusObject;
                if (instance is null)
                {
                    EndPacket();
                    return;
                }
            }
        }

        if (keyed && PacketInt(packet, PacketKeyIndex) is { } keyIndex && keyIndex != SourceNone)
        {
            bool ends = false;
            switch ((int)keyIndex)
            {
                case RefPlayer:
                    instance = World.Player;
                    break;
                case 0xF5:
                    World.Unimplemented("motion target", (int)keyIndex, "head tracking target"); // 2026-12-15
                    ends = true;
                    break;
                case RefStored:
                    focus = null;
                    if (_hasStoredPosition)
                    {
                        focusPosition = new Vector4(_storedPosition, 1f);
                        focus = focusPosition;
                    }
                    break;
                case RefSlot11C:
                    instance = AwakeSlot11C();
                    ends = instance is null;
                    break;
                case RefSlot118:
                    instance = AwakeSlot118();
                    ends = instance is null;
                    break;
                case 0xF9:
                    PreviousRouteStep_20EEB0();
                    step = RouteNode(_routeIndex)?.Position;
                    break;
                case RefRouteNode:
                    step = RouteNode(_routeIndex)?.Position;
                    break;
                case RefFocusObject:
                    if (FocusIsCamera) focus = FocusObjectPosition is { } cam ? new Vector4(cam, 1f) : null; // 2026-12-15
                    else
                    {
                        instance = FocusObject;
                        ends = instance is null;
                    }
                    break;
                case RefFocusPosition:
                    focus = null;
                    if (_hasFocusPosition)
                    {
                        focusPosition = new Vector4(_focusPosition, 1f);
                        focus = focusPosition;
                    }
                    break;
                case RefNextKey:
                    NextKey();
                    key = Key(_keyCurrent);
                    break;
                case RefCurrentKey:
                    key = Key(_keyCurrent);
                    break;
                default:
                {
                    int count = _keys.Count;
                    _endReached = (int)keyIndex == count;
                    int index = (int)keyIndex < count ? (int)keyIndex : (int)keyIndex - count;
                    _keyCurrent = index & 0xFF;
                    key = Key(_keyCurrent);
                    break;
                }
            }

            if (ends)
            {
                EndPacket();
                return;
            }

            if (key is not null && motionKind is TwinBehaviourControlPacket.MotionType.LINEAR_INTERP or TwinBehaviourControlPacket.MotionType.SMOOTH_PATH)
            {
                int current = _keyCurrent;
                int count = _keys.Count;
                int next = current + 1;
                if (next >= count) next -= count;
                if (next < 0) next += count;
                if (Key(current) is { } from && Key(next) is { } to) _keyDirD0 = KeyDirection_20F020(from, to);
            }
        }

        if (packet.TracksDestination) _slotAC = instance;

        _joint_27 = PacketJoint(packet, out int joint) ? (byte)joint : NoJoint;
        if (_joint_27 != NoJoint) World.Unimplemented("motion", (int)motionKind, "JointIndex (the joint moves, not the instance)"); // 2026-12-15

        if (packet.Translates)
        {
            translator = MakeMoveLeg();
            translator.Start_0 = position;
            if (_joint_27 == NoJoint) SetTranslationTarget_209F98(translator, packet, key, step, instance, focus);
            _motion.Set(PacketMotion.TranslationDone, false);
            if (motionKind != TwinBehaviourControlPacket.MotionType.PROJECTILE && translator.Target_10.X == position.X
                && translator.Target_10.Y == position.Y && translator.Target_10.Z == position.Z)
                _motion.Set(PacketMotion.TranslationDone, true);
            else
            {
                switch (motionKind)
                {
                    case TwinBehaviourControlPacket.MotionType.CONSTANT_VEL:
                    case TwinBehaviourControlPacket.MotionType.ACCELERATED:
                    case TwinBehaviourControlPacket.MotionType.SMOOTH_PATH:
                    case TwinBehaviourControlPacket.MotionType.FACE_DEST_ONLY:
                        break;
                    case TwinBehaviourControlPacket.MotionType.PROJECTILE:
                        MakeForces();
                        StartProjectile(packet);
                        HoldMotion();
                        break;
                    case TwinBehaviourControlPacket.MotionType.SPRING:
                    {
                        var physics = MakeForces();
                        physics.SetKind(PacketForces.KindSpring);
                        float power = 0f, damping = 0f, deceleration = 0f;
                        PacketFloat(packet, PacketPower, out power);
                        PacketFloat(packet, PacketDamping, out damping);
                        PacketFloat(packet, PacketDecDist, out deceleration);
                        var pull = translator.Target_10;
                        pull.X = Ps2Mul(Ps2Sub(pull.X, position.X), power);
                        pull.Y = Ps2Mul(Ps2Sub(pull.Y, position.Y), power);
                        pull.Z = Ps2Mul(Ps2Sub(pull.Z, position.Z), power);
                        physics.Parameter0_40 = power;
                        physics.Parameter1_44 = damping;
                        physics.Velocity_20 = pull;
                        physics.Bits_58 = physics.Bits_58 & ~PacketForces.NegativeDeceleration | (deceleration >= 0f ? 0 : PacketForces.NegativeDeceleration);
                        break;
                    }
                    case TwinBehaviourControlPacket.MotionType.GROUND_CHASE:
                    case TwinBehaviourControlPacket.MotionType.AIR_CHASE:
                    case TwinBehaviourControlPacket.MotionType.UNKNOWN_11:
                    case TwinBehaviourControlPacket.MotionType.UNKNOWN_12:
                    case TwinBehaviourControlPacket.MotionType.UNKNOWN_13:
                    {
                        var physics = MakeForces();
                        PacketFloat(packet, PacketMoveSpeed, out float speed);
                        _motion.ChaseSpeed_10 = speed;
                        _motion.Speed_C = PacketHas(packet, PacketDamping) ? 0f : speed;
                        physics.Parameter1_44 = 0f;
                        physics.Parameter2_48 = 0f;
                        physics.Parameter0_40 = 1f;
                        physics.Parameter3_4C = 80f;
                        physics.SetKind(PacketForces.KindChase);
                        if (PacketFloat(packet, PacketHomePower, out float turnRate)) physics.Parameter0_40 = turnRate;
                        if (PacketFloat(packet, PacketBanking, out float lean)) physics.Parameter1_44 = lean;
                        if (PacketFloat(packet, PacketMaxBank, out float mostLean)) physics.Parameter3_4C = mostLean;
                        if (PacketFloat(packet, PacketDamping, out float drag)) physics.Parameter2_48 = drag;
                        _physics?.SetState(CrashEngine.Runtime.Physics.PhysicsController.StateSmoothNormal, motionKind == TwinBehaviourControlPacket.MotionType.UNKNOWN_13);
                        break;
                    }
                    default:
                    {
                        HoldMotion();
                        PacketFloat(packet, PacketMoveSpeed, out float speed);
                        bool bounce = PacketFloat(packet, PacketAcDist, out float acceleration);
                        bool decelerates = PacketFloat(packet, PacketDecDist, out float deceleration);
                        bool accelerates = decelerates || bounce;
                        var delta = new Vector4(Ps2Sub(translator.Target_10.X, position.X), Ps2Sub(translator.Target_10.Y, position.Y),
                                                Ps2Sub(translator.Target_10.Z, position.Z), 1f);
                        _motion.Speed_C = speed;
                        float distance = Ps2Sqrt(Ps2Add(Ps2Add(Ps2Mul(delta.X, delta.X), Ps2Mul(delta.Y, delta.Y)), Ps2Mul(delta.Z, delta.Z)));
                        if (accelerates)
                        {
                            _accelerates_88 = true;
                            translator.Distance_54 = distance;
                            _motion.Duration_0 = AcceleratedDuration(distance, speed, acceleration, deceleration);
                        }
                        else _motion.Duration_0 = Ps2Div(distance, speed);
                        _motion.InverseDuration_4 = InverseOf(_motion.Duration_0, NoTimeInverse);
                        float inverse = _motion.InverseDuration_4;
                        _motion.Velocity_20 = new Vector4(Ps2Mul(delta.X, inverse), Ps2Mul(delta.Y, inverse), Ps2Mul(delta.Z, inverse), 1f);
                        if (accelerates || packet.AccelerationFunction == TwinBehaviourControlPacket.AccelFunction.SMOOTH_CURVE)
                        {
                            _motion.StartVelocity_30 = _motion.Velocity_20;
                            _motion.Velocity_20 = new Vector4(0f, 0f, 0f, 1f);
                        }
                        break;
                    }
                }
            }
        }
        else
        {
            _motion.Set(PacketMotion.TranslationDone, true);
            if (packet.YawFaces)
            {
                translator = MakeMoveLeg();
                var current = Place;
                current.SyncPosition();
                translator.Start_0 = current.Position;
                SetTranslationTarget_209F98(translator, packet, key, step, instance, focus);
            }
        }

        var rotation = default(Vector4);
        if (!packet.Rotates) _motion.Set(PacketMotion.RotationDone, true);
        else
        {
            _motion.Set(PacketMotion.RotationDone, false);
            var rotator = MakeTurnLeg();
            if (_joint_27 != NoJoint) rotator.Start_10 = rotation;
            else
            {
                var current = Place;
                current.SyncRotation();
                rotation = current.Rotation;
                rotator.Start_10 = rotation;
            }

            if (packet.YawFaces)
            {
                bool angles = PacketAngles(packet, false, out var turn);
                FaceDirection(ref rotator.Target_20, translator!.Direction_20);
                if (angles) rotator.Target_20 = PlaceTransform.AsVector(Mul_18D558(PlaceTransform.AsQuaternion(rotator.Target_20), turn));
                if (PacketRawFloat(packet, PacketDamping, out float snap))
                    rotator.Target_20 = PlaceTransform.AsVector(SnapToYaw_1874B8(PlaceTransform.AsQuaternion(rotator.Target_20), snap));
            }
            else if (_joint_27 == NoJoint) SetRotationTarget_20BB10(rotator, packet, key, step, instance);

            if (!packet.Translates && motionKind == TwinBehaviourControlPacket.MotionType.LINEAR_INTERP)
            {
                float turnSpeed = 0f;
                if (PacketAngle(packet, PacketTurnSpeed, out int speedAngle)) turnSpeed = Ps2Mul(CvtSW(speedAngle), UnitToRad);
                bool bounce = PacketFloat(packet, PacketAcDist, out float acceleration);
                bool decelerates = PacketFloat(packet, PacketDecDist, out float deceleration);
                if (decelerates || bounce)
                {
                    translator ??= MakeMoveLeg();
                    _accelerates_88 = true;
                    _motion.TurnSpeed_40 = turnSpeed;
                    _motion.Speed_C = turnSpeed;
                    int between = AngleBetweenRotations_186F38(ref Unsafe.As<Vector4, Quaternion>(ref rotation), ref Unsafe.As<Vector4, Quaternion>(ref rotator.Target_20));
                    float radians = Ps2Mul(CvtSW(between), UnitToRad);
                    translator.Distance_54 = radians;
                    _motion.Duration_0 = AcceleratedDuration(radians, turnSpeed, acceleration, deceleration);
                    if (_motion.Duration_0 < 0f) _motion.Duration_0 = 0f;
                    _motion.InverseDuration_4 = InverseOf(_motion.Duration_0, InstantTurnInverse);
                }
                else
                {
                    _motion.TurnSpeed_40 = turnSpeed;
                    int between = AngleBetweenRotations_186F38(ref Unsafe.As<Vector4, Quaternion>(ref rotation), ref Unsafe.As<Vector4, Quaternion>(ref rotator.Target_20));
                    int duration = Divide_11C008(_motion.TurnSpeed_40, between);
                    _motion.Duration_0 = Ps2Mul(CvtSW(duration), UnitToRad);
                    _motion.InverseDuration_4 = InverseOf(_motion.Duration_0, NoTimeInverse);
                }
            }

            if (MathF.Abs(Ps2Sub(rotation.X, rotator.Target_20.X)) <= 5e-05f && MathF.Abs(Ps2Sub(rotation.Y, rotator.Target_20.Y)) <= 5e-05f
                && MathF.Abs(Ps2Sub(rotation.Z, rotator.Target_20.Z)) <= 5e-05f && MathF.Abs(Ps2Sub(rotation.W, rotator.Target_20.W)) <= 5e-05f)
                _motion.Set(PacketMotion.RotationDone, true);
        }

        if (_wobble is not null)
        {
            if (packet.Rotates) SetTrajectoryRest60(PlaceTransform.AsQuaternion(rotation));
            if (packet.Translates) SetTrajectoryRest50(new Vector3(position.X, position.Y, position.Z));
        }

        _sqrTolerance = 0f;
        PacketFloat(packet, PacketRandRange, out _sqrTolerance);
    }

    // 2026-12-15
    private void SetTranslationTarget_209F98(PacketMove translator, TwinBehaviourControlPacket packet, Vector3? key, Vector3? step,
                                             AgentLabAgent? instance, Vector4? position)
    {
        bool offsets = RawPos(packet, out var offset);
        ref var target = ref translator.Target_10;
        switch (packet.Space)
        {
            case TwinBehaviourControlPacket.SpaceType.WORLD_SPACE:
                if (key is not null || step is not null || instance is not null || position is not null)
                {
                    if (key is { } k) target = new Vector4(k, 1f);
                    else if (step is { } s) target = new Vector4(s, 1f);
                    else if (instance is not null)
                    {
                        var theirs = instance.Place;
                        theirs.SyncPosition();
                        target = theirs.Position;
                    }
                    else target = position!.Value;
                    if (offsets)
                    {
                        target.X = Ps2Add(target.X, offset.X);
                        target.Y = Ps2Add(target.Y, offset.Y);
                        target.Z = Ps2Add(target.Z, offset.Z);
                    }
                }
                else if (offsets) target = offset;
                else
                {
                    target = DefaultBoxMin_3234D0;
                    target.W = 1f;
                }
                break;
            case TwinBehaviourControlPacket.SpaceType.INITIAL_SPACE:
                target = new Vector4(_initMatrix.Translation, _initMatrix.M44); // 2026-12-15
                if (offsets) AddTransformed(ref target, offset, QuatToMatrix_18E620(RotationOf(_initMatrix))); // 2026-12-15
                break;
            case TwinBehaviourControlPacket.SpaceType.CURRENT_SPACE:
            {
                var own = Place;
                own.SyncPosition();
                target = own.Position;
                if (offsets)
                {
                    own.RotateAndTranslate_18AFA8();
                    AddTransformed(ref target, offset, own.Matrix);
                }
                break;
            }
            case TwinBehaviourControlPacket.SpaceType.TARGET_SPACE:
                if (key is null && step is null && instance is not null)
                {
                    var theirs = instance.Place;
                    theirs.SyncPosition();
                    target = theirs.Position;
                    if (offsets)
                    {
                        theirs.RotateAndTranslate_18AFA8();
                        AddTransformed(ref target, offset, theirs.Matrix);
                    }
                }
                break;
            case TwinBehaviourControlPacket.SpaceType.PARENT_SPACE:
            {
                if (instance is null) // 2026-12-15
                {
                    World.Unimplemented("motion target", (int)packet.Space, "PARENT_SPACE without an instance"); // 2026-12-15
                    break; // 2026-12-15
                }
                var theirs = instance.Place;
                theirs.SyncPosition();
                target = theirs.Position;
                if (offsets) AddTransformed(ref target, offset, MatrixFacingFrom_22DB40(instance));
                break;
            }
            case TwinBehaviourControlPacket.SpaceType.INITIAL_POS:
            {
                if (_physics?.RideObject_80 is not { } ride) break;
                if (ride is not AgentLabAgent body) // 2026-12-15
                {
                    World.Unimplemented("motion target", (int)packet.Space, "INITIAL_POS on scenery"); // 2026-12-15
                    break; // 2026-12-15
                }
                var box = body.Cell.Collision_10.OwnBox_50;
                float halfX = Ps2Mul(Ps2Sub(box.Max.X, box.Min.X), 0.5f);
                float halfZ = Ps2Mul(Ps2Sub(box.Max.Z, box.Min.Z), 0.5f);
                offset.Y = 0f;
                offset.X = Ps2Add(Ps2Mul(offset.X, halfX), Ps2Add(halfX, box.Min.X));
                offset.Z = Ps2Add(Ps2Mul(offset.Z, halfZ), Ps2Add(halfZ, box.Min.Z));
                var theirs = body.Place;
                theirs.SyncPosition();
                target = theirs.Position;
                var own = Place;
                own.SyncPosition();
                target.Y = own.Position.Y;
                theirs.SyncRotation();
                AddTransformed(ref target, offset, QuatToMatrix_18E620(PlaceTransform.AsQuaternion(theirs.Rotation)));
                break;
            }
            case TwinBehaviourControlPacket.SpaceType.CURRENT_POS:
            {
                if (CurrentPath is not { } path) break;
                var own = Place;
                own.SyncPosition();
                float along = Clamp_18C2A0(path.Closest(new Vector3(own.Position.X, own.Position.Y, own.Position.Z), out var closest), 0f, 1f); // 2026-12-15
                target = new Vector4(closest, target.W); // 2026-12-15
                var direction = path.DirectionAt(along); // 2026-12-15
                var matrix = Along_185A40(direction);
                _pathAlong = along;
                _pathDirection = direction;
                if (offsets) AddTransformed(ref target, offset, matrix);
                break;
            }
            case TwinBehaviourControlPacket.SpaceType.STORED_SPACE:
            {
                var own = Place;
                own.SyncPosition();
                target = own.Position;
                if (offsets)
                {
                    own.RotateAndTranslate_18AFA8();
                    AddTransformed(ref target, offset, own.Matrix);
                }
                break;
            }
        }

        target.W = 1f;
        translator.Direction_20 = new Vector4(Ps2Sub(target.X, translator.Start_0.X), Ps2Sub(target.Y, translator.Start_0.Y),
                                              Ps2Sub(target.Z, translator.Start_0.Z), 1f);
    }

    // 2026-12-15
    private void SetRotationTarget_20BB10(PacketTurn rotator, TwinBehaviourControlPacket packet, Vector3? key, Vector3? step, AgentLabAgent? instance)
    {
        bool turns = PacketAngles(packet, true, out var turn);
        ref var target = ref rotator.Target_20;
        switch (packet.Space)
        {
            case TwinBehaviourControlPacket.SpaceType.WORLD_SPACE:
                if (key is not null || step is not null) target = TurnedBy(PlaceTransform.AsVector(_keyDirD0), turns, turn);
                else if (instance is not null) target = TurnedBy(PlaceTransform.AsVector(instance.LocalRotation), turns, turn);
                else target = turns ? PlaceTransform.AsVector(turn) : new Vector4(0f, 0f, 0f, 1f);
                break;
            case TwinBehaviourControlPacket.SpaceType.INITIAL_SPACE:
                target = TurnedBy(PlaceTransform.AsVector(RotationOf(_initMatrix)), turns, turn); // 2026-12-15
                break;
            case TwinBehaviourControlPacket.SpaceType.CURRENT_SPACE:
                target = TurnedBy(PlaceTransform.AsVector(LocalRotation), turns, turn);
                break;
            case TwinBehaviourControlPacket.SpaceType.TARGET_SPACE:
                if (key is not null) target = TurnedBy(PlaceTransform.AsVector(_keyDirD0), turns, turn);
                else if (instance is not null) target = TurnedBy(PlaceTransform.AsVector(instance.LocalRotation), turns, turn);
                else target = turns ? PlaceTransform.AsVector(turn) : new Vector4(0f, 0f, 0f, 1f);
                break;
            case TwinBehaviourControlPacket.SpaceType.INITIAL_POS:
                if (_physics is not { } body) break;
                if (body.RideObject_80 is AgentLabAgent rider) target = TurnedBy(PlaceTransform.AsVector(rider.LocalRotation), turns, turn);
                else if (body.RideObject_80 is { } ride) target = TurnedBy(PlaceTransform.AsVector(RotationOf(SupportMatrix(ride))), turns, turn); // 2026-12-15
                else target = PlaceTransform.AsVector(LocalRotation);
                break;
            case TwinBehaviourControlPacket.SpaceType.STORED_SPACE:
                if (_storedPlace_F0 is { } stored)
                {
                    stored.SyncRotation();
                    target = TurnedBy(stored.Rotation, turns, turn);
                }
                else target = turns ? PlaceTransform.AsVector(turn) : new Vector4(0f, 0f, 0f, 1f);
                break;
        }
        if (PacketRawFloat(packet, PacketDamping, out float snap)) target = PlaceTransform.AsVector(SnapToYaw_1874B8(PlaceTransform.AsQuaternion(target), snap));
    }

    // 2026-12-15
    private static Vector4 TurnedBy(Vector4 from, bool turns, Quaternion turn) =>
        turns ? PlaceTransform.AsVector(Mul_18D558(PlaceTransform.AsQuaternion(from), turn)) : from;

    // Amedo
    private Quaternion _keyDirD0 = Quaternion.Identity;

    // 2026-12-14
    private static Quaternion KeyDirection_20F020(Vector3 from, Vector3 to)
    {
        var d = GameMath.Ps2Sub(to, from);
        if (d.X == 0f && d.Z == 0f) return Quaternion.Identity;
        return GameMath.RotationY_18D620(GameMath.Yaw_18C830(new Vector4(d, 1f)));
    }

    // Amedo
    private bool PacketAngles(TwinBehaviourControlPacket packet, bool variables, out Quaternion euler)
    {
        var holder = variables ? RootController() : null;
        bool missing = false;
        Span<int> angle = stackalloc int[3];
        for (int i = 0; i < 3; i++)
        {
            int field = PacketPitch + i;
            byte b = field < packet.Bytes.Count ? packet.Bytes[field] : (byte)0xFF;
            if (b == 0xFF)
            {
                missing = true;
                angle[i] = GameMath.FromValue_11BFA0(0f, 0);
            }
            else if (holder is not null && (b & 0x80) != 0) angle[i] = holder.AngleVariable_261778(b & 0x7F);
            else angle[i] = GameMath.FromValue_11BFA0(b < packet.Floats.Count ? BitConverter.UInt32BitsToSingle(packet.Floats[b]) : 0f, 0);
        }
        euler = GameMath.Euler_186780(angle[0], angle[1], angle[2]);
        return missing;
    }

    // 2026-12-15
    private bool PacketAngle(TwinBehaviourControlPacket packet, int field, out int angle)
    {
        angle = 0;
        if (field >= packet.Bytes.Count) return false;
        byte b = packet.Bytes[field];
        if (b == 0xFF) return false;
        if ((b & 0x80) != 0) angle = RootController().AngleVariable_261778(b & 0x7F);
        else angle = GameMath.FromValue_11BFA0(b < packet.Floats.Count ? BitConverter.UInt32BitsToSingle(packet.Floats[b]) : 0f, 0);
        return true;
    }

    // 2026-12-15
    private bool PacketJoint(TwinBehaviourControlPacket packet, out int joint)
    {
        joint = NoJoint;
        if (PacketJointIndex >= packet.Bytes.Count) return false;
        byte b = packet.Bytes[PacketJointIndex];
        if (b == 0xFF) return false;
        if ((b & 0x80) != 0) joint = RootController().Var(b & 0x7F);
        else joint = b < packet.Floats.Count ? (int)packet.Floats[b] : 0;
        return true;
    }

    // 2026-12-15
    private static bool PacketRawFloat(TwinBehaviourControlPacket packet, int field, out float value)
    {
        value = 0f;
        if (field >= packet.Bytes.Count) return false;
        byte b = packet.Bytes[field];
        if (b == 0xFF) return false;
        value = b < packet.Floats.Count ? BitConverter.UInt32BitsToSingle(packet.Floats[b]) : 0f;
        return true;
    }

    // 2026-12-15
    private float AcceleratedFraction_232FD8(TwinBehaviourControlPacket packet, float seconds)
    {
        float duration = _motion.Duration_0;
        bool accelerates = PacketFloat(packet, PacketAcDist, out float speedingTime);
        bool decelerates = PacketFloat(packet, PacketDecDist, out float slowingTime);
        float speeding = Clamp_18C2A0(speedingTime, 0f, duration);
        float slowing = Clamp_18C2A0(slowingTime, 0f, duration);
        float slowFrom = Ps2Sub(duration, slowing);
        float speed = _motion.Speed_C;
        float covered;
        if (accelerates && seconds < speeding) covered = Ps2Mul(Ps2Mul(Ps2Mul(Ps2Div(speed, speeding), seconds), seconds), 0.5f);
        else if (decelerates && slowFrom < seconds)
        {
            float speedUp = 0f;
            if (accelerates) speedUp = Ps2Mul(Ps2Mul(Ps2Mul(Ps2Div(speed, speeding), speeding), speeding), 0.5f);
            float left = Ps2Sub(slowing, Ps2Sub(seconds, slowFrom));
            float full = Ps2Mul(speed, Ps2Sub(Ps2Sub(duration, speeding), slowing));
            covered = Ps2Add(speedUp, full);
            covered = Ps2Add(covered, Ps2Mul(Ps2Mul(Ps2Mul(Ps2Div(speed, slowing), slowing), slowing), 0.5f));
            covered = Ps2Sub(covered, Ps2Mul(Ps2Mul(Ps2Mul(Ps2Div(speed, slowing), left), left), 0.5f));
        }
        else if (accelerates) covered = Ps2Add(Ps2Mul(Ps2Mul(Ps2Mul(Ps2Div(speed, speeding), speeding), speeding), 0.5f), Ps2Mul(speed, Ps2Sub(seconds, speeding)));
        else covered = Ps2Mul(speed, seconds);
        float distance = _moveLeg!.Distance_54;
        return MathF.Abs(distance) <= 5e-05f ? 1000000f : Ps2Div(covered, distance);
    }

    private static uint? PacketInt(TwinBehaviourControlPacket packet, int field)
    {
        if (field >= packet.Bytes.Count) return null;
        byte b = packet.Bytes[field];
        return b != 0xFF && b < packet.Floats.Count ? packet.Floats[b] : null;
    }

    // 2026-12-15
    private bool RawPos(TwinBehaviourControlPacket packet, out Vector4 raw)
    {
        bool x = PacketFloat(packet, PacketRawPosX, out float rx);
        bool y = PacketFloat(packet, PacketRawPosX + 1, out float ry);
        bool z = PacketFloat(packet, PacketRawPosX + 2, out float rz);
        raw = new Vector4(rx, ry, rz, 1f);
        return !x || !y || !z;
    }

    private static bool PacketHas(TwinBehaviourControlPacket packet, int field) =>
        field < packet.Bytes.Count && packet.Bytes[field] != 0xFF;

    // 2026-12-15
    private void FollowTarget_20A9A0(PacketMove translator, TwinBehaviourControlPacket packet)
    {
        var place = Place;
        place.SyncPosition();
        var own = place.Position;
        var tracked = _slotAC;
        Vector4 toward;
        if (packet.Space == TwinBehaviourControlPacket.SpaceType.CURRENT_POS)
        {
            toward = new Vector4(_pathDirection, 1f); // 2026-12-15
            SetTranslationTarget_209F98(translator, packet, null, null, null, null);
        }
        else
        {
            if (tracked is null) return;
            var theirs = tracked.Place;
            theirs.SyncPosition();
            toward = theirs.Position;
            SetTranslationTarget_209F98(translator, packet, null, null, tracked, null);
        }

        if (!PacketRawFloat(packet, PacketAcDist18, out float chance)) return;
        if (World.Rng.GetRandFloat_18C0B8() < chance && PacketRawFloat(packet, PacketDecDist, out float amount))
        {
            toward.X = Ps2Sub(toward.X, own.X);
            toward.Y = Ps2Sub(toward.Y, own.Y);
            toward.Z = Ps2Sub(toward.Z, own.Z);
            float inverse = InvLength_11C030(2.4999998e-09f, toward);
            toward.X = Ps2Mul(toward.X, inverse);
            toward.Y = Ps2Mul(toward.Y, inverse);
            toward.Z = Ps2Mul(toward.Z, inverse);
            var side = toward;
            side.Z = Ps2Sub(Ps2Mul(0f, toward.Y), Ps2Mul(1f, toward.X));
            side.Y = Ps2Sub(Ps2Mul(0f, toward.X), Ps2Mul(0f, toward.Z));
            side.X = Ps2Sub(Ps2Mul(1f, toward.Z), Ps2Mul(0f, toward.Y));
            float scale = RandomSpread(amount);
            side.X = Ps2Mul(side.X, scale);
            side.Y = Ps2Mul(side.Y, scale);
            side.Z = Ps2Mul(side.Z, scale);
            translator.Wander_40 = side;
        }

        translator.Target_10.X = Ps2Add(translator.Target_10.X, translator.Wander_40.X);
        translator.Target_10.Y = Ps2Add(translator.Target_10.Y, translator.Wander_40.Y);
        translator.Target_10.Z = Ps2Add(translator.Target_10.Z, translator.Wander_40.Z);
    }

    // Amedo
    internal void MotionStop_20E910() => _motion.Stop_20E910(); // 2026-12-15

    // Amedo
    private void StopNodeMotion_23DF48()
    {
        MotionStop_20E910();
        _physics?.Body?.Stop_291398();
    }

    // 2026-12-15
    private void UpdateMotion() => PacketFrame_20DAC8();

    // 2026-12-15
    private void PacketFrame_20DAC8()
    {
        var packet = ControlPacket!;
        var place = Place;
        place.SyncPosition();
        var start = place.Position;
        var motionKind = packet.Motion;
        float elapsed = StepDt;
        HoldTrajectory_23B140();
        var motion = _motion;
        if (motionKind != TwinBehaviourControlPacket.MotionType.NO_MOTION)
        {
            if (packet.TracksDestination || packet.Space is TwinBehaviourControlPacket.SpaceType.INITIAL_POS or TwinBehaviourControlPacket.SpaceType.CURRENT_POS)
                FollowTarget_20A9A0(_moveLeg ?? MakeMoveLeg(), packet); // 2026-12-15

            if (motionKind == TwinBehaviourControlPacket.MotionType.LINEAR_INTERP) StepInterpolation_2326A0();
            else
            {
                if (packet.Rotates && !motion.Has(PacketMotion.RotationDone) && StepRotation_232D70() != 0)
                {
                    motion.Set(PacketMotion.RotationDone, true);
                    SetTrajectoryRest60(PlaceTransform.AsQuaternion(_turnLeg!.Target_20));
                }
                if (packet.Translates && !motion.Has(PacketMotion.TranslationDone) && StepTranslation_2308C0() != 0)
                {
                    motion.Set(PacketMotion.TranslationDone | PacketMotion.RotationDone, true);
                    SetTrajectoryRest50(new Vector3(_moveLeg!.Target_10.X, _moveLeg.Target_10.Y, _moveLeg.Target_10.Z));
                }
            }

            if (packet.OrientsPredicts)
            {
                var direction = motion.Velocity_20;
                float inverse = InvLength_11C030(2.4999998e-09f, direction);
                direction.X = Ps2Mul(direction.X, inverse);
                direction.Z = Ps2Mul(direction.Z, inverse);
                direction.Y = Ps2Mul(direction.Y, inverse);
                if (FlatEpsilon < Ps2Add(Ps2Mul(direction.X, direction.X), Ps2Mul(direction.Z, direction.Z)))
                {
                    var look = LookAlong_185920(new Vector3(direction.X, direction.Y, direction.Z), Vector3.UnitY);
                    var current = Place;
                    if (!TrailsMeasureTurn)
                    {
                        current.SyncRotation();
                        if (current.TurnTo(PlaceTransform.AsVector(MatrixToQuat_186900(look)))) PlaceMoved();
                    }
                    else
                    {
                        current.SyncRotation();
                        var previous = current.Rotation;
                        current.SyncRotation();
                        if (current.TurnTo(PlaceTransform.AsVector(MatrixToQuat_186900(look)))) PlaceMoved();
                        current.SyncRotation();
                        motion.Turn_50.X = Ps2Mul(Ps2Sub(current.Rotation.X, previous.X), elapsed);
                        motion.Turn_50.Y = Ps2Mul(Ps2Sub(current.Rotation.Y, previous.Y), elapsed);
                        motion.Turn_50.Z = Ps2Mul(Ps2Sub(current.Rotation.Z, previous.Z), elapsed);
                        motion.Turn_50.W = Ps2Mul(Ps2Sub(current.Rotation.W, previous.W), elapsed);
                    }
                }
            }
            else if (packet.Axes != TwinBehaviourControlPacket.NaturalAxes.NO_NATURAL)
            {
                var current = Place;
                current.SyncPosition();
                var moved = new Vector3(Ps2Sub(current.Position.X, start.X), Ps2Sub(current.Position.Y, start.Y), Ps2Sub(current.Position.Z, start.Z));
                if (packet.Axes == TwinBehaviourControlPacket.NaturalAxes.X_NATURAL) RollAlongX_22E2F8(_logicalRadius, ref moved);
                else if (packet.Axes == TwinBehaviourControlPacket.NaturalAxes.Y_NATURAL) RollAlongY_22E138(_logicalRadius, ref moved);
            }

            if (motion.Has(PacketMotion.TranslationDone) && motion.Has(PacketMotion.RotationDone))
            {
                EndRunningPacket();
                motion.Set(PacketMotion.TranslationDone | PacketMotion.RotationDone, false);
            }
        }

        if (ControlPacket is not null) CheckPacketEnd_20E328();
    }

    // 2026-12-15
    private bool TrailsMeasureTurn => _trails is not null && _trailsMeasureTurn; // 2026-12-18

    // 2026-12-15
    private uint StepTranslation_2308C0()
    {
        float elapsed = StepDt;
        var packet = ControlPacket!;
        switch (packet.Motion)
        {
            case TwinBehaviourControlPacket.MotionType.SPRING:
                return StepSpring_232260(elapsed);
            case TwinBehaviourControlPacket.MotionType.PROJECTILE:
                HoldMotion(); // 2026-12-15
                UpdateProjectile(elapsed); // 2026-12-15
                if (_translationDone) // 2026-12-15
                {
                    _rotationDone = true; // 2026-12-15
                    return 1; // 2026-12-15
                }
                _keep88 |= 0x10; // 2026-12-15
                return 0; // 2026-12-15
            case TwinBehaviourControlPacket.MotionType.GROUND_CHASE:
            case TwinBehaviourControlPacket.MotionType.UNKNOWN_11:
                return StepGroundChase_2309D0(elapsed);
            case TwinBehaviourControlPacket.MotionType.AIR_CHASE:
            case TwinBehaviourControlPacket.MotionType.UNKNOWN_12:
                if (_physics?.Body is { } ridden) return StepRiddenAirChase_2310B0(ridden, elapsed);
                return StepAirChase_230DF0(elapsed);
            case TwinBehaviourControlPacket.MotionType.UNKNOWN_13:
                return StepClimbingChase_231538(elapsed);
            default:
                return 1;
        }
    }

    // 2026-12-15
    private uint StepRotation_232D70()
    {
        if (_accelerates_88) return StepAcceleratedRotation_232ED8();
        float t = Ps2Mul(Ps2Mul(CvtSW(PacketElapsedTicks), AnimationPlayback.SecondsPerClockUnit), _motion.InverseDuration_4);
        byte joint = _joint_27;
        if (!(1f > t) || !(t >= -1f))
        {
            if (joint == NoJoint) TurnInstance_23C468(_turnLeg!.Target_20);
            _motion.Set(PacketMotion.RotationDone, true);
            return 1;
        }
        var packet = ControlPacket!;
        if (packet.AccelerationFunction == TwinBehaviourControlPacket.AccelFunction.SMOOTH_CURVE) t = SmoothCurve(t);
        var rotator = _turnLeg!;
        var rotation = PlaceTransform.AsVector(Slerp_187100(t, PlaceTransform.AsQuaternion(rotator.Start_10), PlaceTransform.AsQuaternion(rotator.Target_20)));
        if (joint == NoJoint) TurnInstance_23C468(rotation);
        return 0;
    }

    // 2026-12-15
    private uint StepAcceleratedRotation_232ED8()
    {
        float seconds = Ps2Mul(CvtSW(PacketElapsedTicks), AnimationPlayback.SecondsPerClockUnit);
        float t = Ps2Mul(seconds, _motion.InverseDuration_4);
        if (!(1f > t) || !(t >= -1f))
        {
            TurnInstance_23C468(_turnLeg!.Target_20);
            _motion.Set(PacketMotion.RotationDone, true);
            return 1;
        }
        float along = AcceleratedFraction_232FD8(ControlPacket!, seconds);
        var rotator = _turnLeg!;
        var rotation = PlaceTransform.AsVector(Slerp_187100(along, PlaceTransform.AsQuaternion(rotator.Start_10), PlaceTransform.AsQuaternion(rotator.Target_20)));
        TurnInstance_23C468(rotation);
        return 0;
    }

    // 2026-12-15
    private uint FinishInterpolation(TwinBehaviourControlPacket packet, byte joint)
    {
        if (packet.Translates)
        {
            if (joint == NoJoint) MoveInstance_23C280(_moveLeg!.Target_10);
            _motion.Set(PacketMotion.TranslationDone, true);
            SetTrajectoryRest50(new Vector3(_moveLeg!.Target_10.X, _moveLeg.Target_10.Y, _moveLeg.Target_10.Z));
        }
        _motion.Set(PacketMotion.RotationDone, true);
        if (!packet.Rotates) return 1;
        if (joint == NoJoint) TurnInstance_23C468(_turnLeg!.Target_20);
        SetTrajectoryRest60(PlaceTransform.AsQuaternion(_turnLeg!.Target_20));
        return 1;
    }

    // 2026-12-15
    private uint InterpolateAlong(TwinBehaviourControlPacket packet, byte joint, float along)
    {
        if (packet.Translates)
        {
            var translator = _moveLeg!;
            var point = new Vector4(Ps2Add(translator.Start_0.X, Ps2Mul(Ps2Sub(translator.Target_10.X, translator.Start_0.X), along)),
                                    Ps2Add(translator.Start_0.Y, Ps2Mul(Ps2Sub(translator.Target_10.Y, translator.Start_0.Y), along)),
                                    Ps2Add(translator.Start_0.Z, Ps2Mul(Ps2Sub(translator.Target_10.Z, translator.Start_0.Z), along)), 1f);
            SmoothVelocity_20E828(along);
            float tolerance = _sqrTolerance;
            if (tolerance != 0f)
            {
                float x = Ps2Sub(point.X, translator.Target_10.X);
                float y = Ps2Sub(point.Y, translator.Target_10.Y);
                float z = Ps2Sub(point.Z, translator.Target_10.Z);
                if (Ps2Add(Ps2Add(Ps2Mul(x, x), Ps2Mul(y, y)), Ps2Mul(z, z)) < tolerance)
                {
                    _motion.Set(PacketMotion.TranslationDone, true);
                    _motion.Set(PacketMotion.RotationDone, true);
                    return 1;
                }
            }
            if (joint == NoJoint)
            {
                _keep88 |= 0x10;
                MoveInstance_23C280(point);
            }
        }
        if (packet.Rotates)
        {
            var rotator = _turnLeg!;
            var rotation = PlaceTransform.AsVector(Slerp_187100(along, PlaceTransform.AsQuaternion(rotator.Start_10), PlaceTransform.AsQuaternion(rotator.Target_20)));
            if (joint == NoJoint) TurnInstance_23C468(rotation);
        }
        return 0;
    }

    // 2026-12-15
    private uint StepInterpolation_2326A0()
    {
        HoldMotion();
        if (_accelerates_88) return StepAcceleratedInterpolation_232A30();
        var packet = ControlPacket!;
        byte joint = _joint_27;
        float t = Ps2Mul(Ps2Mul(CvtSW(PacketElapsedTicks), AnimationPlayback.SecondsPerClockUnit), _motion.InverseDuration_4);
        if (!(1f > t) || !(t > -1f)) return FinishInterpolation(packet, joint);
        if (packet.AccelerationFunction == TwinBehaviourControlPacket.AccelFunction.SMOOTH_CURVE) t = SmoothCurve(t);
        return InterpolateAlong(packet, joint, t);
    }

    // 2026-12-15
    private uint StepAcceleratedInterpolation_232A30()
    {
        var packet = ControlPacket!;
        byte joint = _joint_27;
        float seconds = Ps2Mul(CvtSW(PacketElapsedTicks), AnimationPlayback.SecondsPerClockUnit);
        float t = Ps2Mul(seconds, _motion.InverseDuration_4);
        if (!(1f > t) || !(t > -1f))
        {
            if (packet.Translates)
            {
                if (joint == NoJoint) MoveInstance_23C280(_moveLeg!.Target_10);
                _motion.Set(PacketMotion.TranslationDone, true);
                SetTrajectoryRest50(new Vector3(_moveLeg!.Target_10.X, _moveLeg.Target_10.Y, _moveLeg.Target_10.Z));
            }
            _motion.Set(PacketMotion.RotationDone, true);
            if (!packet.Rotates) return 1;
            if (joint == NoJoint) TurnInstance_23C468(_turnLeg!.Target_20);
            SetTrajectoryRest60(PlaceTransform.AsQuaternion(_turnLeg!.Target_20));
            return 1;
        }
        float along = AcceleratedFraction_232FD8(packet, seconds);
        return InterpolateAlong(packet, joint, along);
    }

    // 2026-12-15
    private void SmoothVelocity_20E828(float s)
    {
        var translator = _moveLeg!;
        ref var velocity = ref _motion.Velocity_20;
        velocity = translator.Target_10;
        velocity.X = Ps2Sub(velocity.X, translator.Start_0.X);
        velocity.Y = Ps2Sub(velocity.Y, translator.Start_0.Y);
        velocity.Z = Ps2Sub(velocity.Z, translator.Start_0.Z);
        float inverse = InvLength_11C030(2.4999998e-09f, velocity);
        velocity.X = Ps2Mul(velocity.X, inverse);
        float speed = Ps2Mul(Ps2Sub(s, Ps2Mul(s, s)), 6f);
        velocity.Y = Ps2Mul(velocity.Y, inverse);
        velocity.Z = Ps2Mul(velocity.Z, inverse);
        velocity.X = Ps2Mul(velocity.X, speed);
        velocity.Y = Ps2Mul(velocity.Y, speed);
        velocity.Z = Ps2Mul(velocity.Z, speed);
    }
}
