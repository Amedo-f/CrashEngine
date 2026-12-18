using System.Numerics;
using CrashEngine.Importer;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-28
public sealed partial class AgentLabAgent
{
    // Amedo 2026-10-02
    internal sealed class LookAt_236570 : MeshDecoder.IJointControllers, MeshDecoder.IJointBasis
    {
        public const uint WholeBody = 0x3000000;
        private const ulong Limited = 0x1000000, YawLow = 0x2000000, YawHigh = 0x4000000, PitchLow = 0x8000000, PitchHigh = 0x10000000;
        private const ulong Returning = 0x20000000, Attached = 0x40000000;
        private static readonly float Eps = BitConverter.Int32BitsToSingle(0x312BCC76);

        private readonly AgentLabAgent _owner;
        public List<uint> Config = new();
        public float Pitch, Yaw, PitchSpeed, YawSpeed, PitchMax, PitchMin, YawMax;
        public int PitchUnits, YawUnits;
        public int RollUnits; // 2026-12-14
        private int _prevPitchUnits, _prevYawUnits, _unitsFrame = int.MinValue;
        public Matrix4x4 Basis = Matrix4x4.Identity;
        public Vector4 Toward = new(0f, 0f, -1f, 1f), Ahead = new(0f, 0f, -1f, 1f); // 2026-12-14
        public ulong A0 = 0xFFFFFF;
        public float Rate, Damping = 1f;
        public AgentLabAgent? Target, Default, Last;
        public uint Time; // 2026-12-14
        public float Weight, DefaultWeight;
        public ulong D0;
        private Quaternion _before;

        public LookAt_236570(AgentLabAgent owner) => _owner = owner;

        private uint Arg(int i) => i < Config.Count ? Config[i] : 0u;
        public bool Whole => (Arg(15) & WholeBody) != 0;
        public int Joint => (int)(A0 & 0xFF);
        public int Joint2 => (int)((A0 >> 8) & 0xFF);
        public int Ref => (int)((A0 >> 16) & 0xFF);
        public bool LooksAway => ((D0 >> 5) & 1) != 0;

        public void Setup_236B68(List<uint> config)
        {
            Config = config;
            _owner.World.Rng.RandomFromFloat_18C1C0(2f, 8f); // Amedo
            if (!Whole)
            {
                uint c = Arg(15);
                A0 = (A0 & ~0xFFFFFFUL) | (c & 0xFFFFFF);
                Rate = BitConverter.UInt32BitsToSingle(Arg(2));
                A0 &= ~Returning;
                PitchMax = GameMath.Ps2Mul(GameMath.CvtSW((int)Arg(4)), GameMath.UnitToRad); // 2026-12-18
                YawMax = GameMath.Ps2Mul(GameMath.CvtSW((int)Arg(5)), GameMath.UnitToRad); // 2026-12-18
                PitchMin = -GameMath.Ps2Mul(GameMath.CvtSW((int)Arg(3)), GameMath.UnitToRad); // 2026-12-18
                Damping = BitConverter.UInt32BitsToSingle(Arg(16));
            }
            D0 = (D0 & ~4UL) | 8;
            D0 = (D0 & ~0x10UL) | (_owner.HasCharacterController ? 0x10UL : 0UL);
            Enable_237530();
        }

        public void Enable_237530()
        {
            if (!Whole && (A0 & Attached) == 0)
            {
                if ((D0 & 0x10) == 0)
                {
                    _owner.AttachLookJoints(this, true);
                    A0 |= Attached;
                }
                A0 &= ~Returning;
            }
            D0 = (D0 & ~0x24UL) | 2;
        }

        public void Disable_23F640()
        {
            D0 |= 0x28;
            Return_2372E0(true);
        }

        public void Return_2372E0(bool thenDetach)
        {
            D0 = (D0 & ~4UL) | (thenDetach ? 4UL : 0UL);
            Target = null;
            if (!Whole) A0 = (A0 & ~0x80000000UL) | Returning;
        }

        public void Detach_23F5A8()
        {
            if ((A0 & Attached) == 0) return;
            _owner.AttachLookJoints(this, false);
            A0 &= ~Attached;
        }

        // Amedo
        public void HearNoise_237380(float loudness, AgentLabAgent source)
        {
            if (((Arg(15) >> 26) & 1) != 0 || (D0 & 4) != 0 || loudness < Weight) return;
            Target = source;
            Last = Target;
            Weight = loudness;
            Time = source.ContextClock_197618().Time_04; // 2026-12-14
            if ((Arg(15) & WholeBody) == 0) A0 &= ~Returning;
            ulong old = D0;
            D0 = (old & ~4UL) | 8;
            if ((old & 2) == 0 || (A0 & Attached) == 0) Enable_237530();
        }

        public void SetTarget_237620(float weight, AgentLabAgent? target, bool persistent)
        {
            D0 &= ~4UL;
            if (!Whole) A0 &= ~Returning;
            if (persistent)
            {
                Default = target;
                DefaultWeight = weight;
            }
            Target = target;
            Last = target;
            Weight = weight;
            Time = target?.ContextClock_197618().Time_04 ?? 0u; // Amedo 2026-12-14
            D0 |= 8;
            Enable_237530();
        }

        public void Update_236CB8()
        {
            var agent = _owner;
            _prevPitchUnits = PitchUnits;
            _prevYawUnits = YawUnits;
            _unitsFrame = agent.World.Frame;
            uint gate = Arg(17);
            if (gate < 0xFF && 0x640 - gate < (agent.Metric & 0xFFFFFF)) return;
            bool whole = Whole;
            bool proceed = (D0 & 2) != 0 && ((D0 & 0x10) != 0 || whole || (A0 & Attached) != 0);
            if (!proceed)
            {
                if (whole) return;
                if (Alive(ref Last) is not { } last || (last.AgentFlags & 0x400) == 0) return;
                return;
            }
            Weight = GameMath.Ps2Mul(Weight, 0.97f); // 2026-12-14
            var tgt = Alive(ref Target);
            var def = Alive(ref Default);
            if (def is not null && Weight < DefaultWeight)
            {
                if (!ReferenceEquals(Target, def)) Target = def;
                Weight = DefaultWeight;
                Time = def.ContextClock_197618().Time_04; // 2026-12-14
            }
            if (whole || (D0 & 0x10) != 0 || (A0 & Returning) == 0)
            {
                if (tgt is not null && 0.05f <= Weight && (tgt.AgentFlags & 0x400) != 0)
                {
                    ulong old = D0;
                    D0 |= 8;
                    if ((old & 0x10) != 0) return;
                    var pos = tgt.LookPoint_262DD8();
                    if (whole)
                    {
                        float t = BitConverter.UInt32BitsToSingle(Arg(2)); // 2026-12-14
                        var at = new Vector3(pos.X, pos.Y, pos.Z); // 2026-12-14
                        if (((Arg(15) >> 25) & 1) != 0) agent.SteerBodyTowards_22C330(at, t, true, 0f); // 2026-12-14
                        else agent.SteerTowards_22CD68(at, t, 0f, 90f); // 2026-12-14
                        return;
                    }
                    if ((A0 & Attached) != 0) TurnHead_236658((int)agent.ContextClock_197618().Advance_08, pos); // 2026-12-14
                    return;
                }
                if (def is not null)
                {
                    Target = def;
                    Last = def;
                    Weight = DefaultWeight;
                    Time = def.ContextClock_197618().Time_04; // 2026-12-14
                    D0 |= 8;
                    return;
                }
                if ((D0 & 8) == 0) return;
                Return_2372E0(false);
                D0 &= ~8UL;
                return;
            }
            if (!(MathF.Abs(Pitch) < 0.005f && MathF.Abs(Yaw) < 0.005f))
            {
                if ((A0 & Attached) != 0) TurnHead_236658((int)agent.ContextClock_197618().Advance_08, default); // 2026-12-14
                return;
            }
            Weight = 0f;
            Detach_23F5A8();
            D0 &= ~8UL;
            A0 &= ~Returning;
            if ((D0 & 4) != 0) D0 &= ~0xEUL;
        }

        // 2026-12-14
        internal void TurnHead_236658(int advance, in Vector4 pos)
        {
            A0 &= ~0x1F000000UL;
            float seconds = GameMath.Ps2Mul(GameMath.CvtSW(advance), AnimationPlayback.SecondsPerClockUnit);
            if ((A0 & Returning) != 0)
            {
                float pull = GameMath.Ps2Mul(Rate, 1000f);
                float drag = GameMath.Ps2Mul(Rate, GameMath.Ps2Mul(Damping, 250f));
                float pitchTurn = GameMath.Ps2Sub(GameMath.Ps2Mul(-Pitch, pull), GameMath.Ps2Mul(PitchSpeed, drag));
                float yawTurn = GameMath.Ps2Sub(GameMath.Ps2Mul(-Yaw, pull), GameMath.Ps2Mul(YawSpeed, drag));
                PitchSpeed = GameMath.Ps2Add(PitchSpeed, GameMath.Ps2Mul(pitchTurn, seconds));
                YawSpeed = GameMath.Ps2Add(YawSpeed, GameMath.Ps2Mul(yawTurn, seconds));
            }
            else
            {
                Toward = pos;
                Toward.X = GameMath.Ps2Sub(Toward.X, Basis.M41);
                float pull = GameMath.Ps2Mul(Rate, 2000f);
                float drag = GameMath.Ps2Mul(Rate, GameMath.Ps2Mul(Damping, 166f));
                Toward.Y = GameMath.Ps2Sub(Toward.Y, Basis.M42);
                Toward.Z = GameMath.Ps2Sub(Toward.Z, Basis.M43);
                float inv = GameMath.InvLength_11C030(Eps, Toward);
                Toward.X = GameMath.Ps2Mul(Toward.X, inv);
                Toward.Y = GameMath.Ps2Mul(Toward.Y, inv);
                Toward.Z = GameMath.Ps2Mul(Toward.Z, inv);
                float up = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(Basis.M21, Toward.X), GameMath.Ps2Mul(Basis.M22, Toward.Y)), GameMath.Ps2Mul(Basis.M23, Toward.Z));
                float side = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(Basis.M11, Toward.X), GameMath.Ps2Mul(Basis.M12, Toward.Y)), GameMath.Ps2Mul(Basis.M13, Toward.Z));
                float pitchTurn = GameMath.Ps2Sub(GameMath.Ps2Mul(up, -pull), GameMath.Ps2Mul(PitchSpeed, drag));
                float yawTurn = GameMath.Ps2Sub(GameMath.Ps2Mul(side, pull), GameMath.Ps2Mul(YawSpeed, drag));
                PitchSpeed = GameMath.Ps2Add(PitchSpeed, GameMath.Ps2Mul(pitchTurn, seconds));
                YawSpeed = GameMath.Ps2Add(YawSpeed, GameMath.Ps2Mul(yawTurn, seconds));
            }
            Pitch = GameMath.Ps2Add(Pitch, GameMath.Ps2Mul(PitchSpeed, seconds));
            Yaw = GameMath.Ps2Add(Yaw, GameMath.Ps2Mul(YawSpeed, seconds));
            if (Pitch < PitchMin)
            {
                Pitch = PitchMin;
                A0 |= PitchLow | Limited;
            }
            else if (PitchMax < Pitch)
            {
                Pitch = PitchMax;
                A0 |= PitchHigh | Limited;
            }
            if (Yaw < -YawMax)
            {
                Yaw = -YawMax;
                A0 |= YawLow | Limited;
            }
            else if (YawMax < Yaw)
            {
                Yaw = YawMax;
                A0 |= YawHigh | Limited;
            }
            RollUnits = 0;
            PitchUnits = GameMath.Trunc(GameMath.Ps2Mul(Pitch, GameMath.RadToUnit));
            YawUnits = GameMath.Trunc(GameMath.Ps2Mul(Yaw, GameMath.RadToUnit));
        }

        private bool Mine(int reactId) => (A0 & Attached) != 0 && (reactId == Joint || (Joint2 != 0xFF && reactId == Joint2));

        public bool Rotate(int reactId, ref Quaternion rot, bool hasRotation) // 2026-12-15
        {
            if (!Mine(reactId)) return false; // 2026-12-15
            _before = rot;
            int pitch = PitchUnits, yaw = YawUnits;
            if (!AnimatedObject.InLogicCompose && _unitsFrame == _owner.World.Frame && SimulationClock.Active)
            {
                float a = SimulationClock.Alpha;
                pitch = (int)MathF.Round(_prevPitchUnits + (PitchUnits - _prevPitchUnits) * a);
                yaw = (int)MathF.Round(_prevYawUnits + (YawUnits - _prevYawUnits) * a);
            }
            var q = GameMath.EulerXY_1862A8(pitch, yaw);
            rot = hasRotation ? GameMath.Mul_18D558(q, rot) : q; // 2026-12-14
            if (AnimatedObject.InLogicCompose && Ref != 0xFF) Basis = _owner.ExitAnchor_293B70(Ref); // Amedo
            return true; // 2026-12-15
        }

        public bool Transform(int reactId, ref Matrix4x4 model) => false;

        public bool WantsPreWorld(int reactId, out Quaternion rotBefore)
        {
            rotBefore = _before;
            return AnimatedObject.InLogicCompose && Ref == 0xFF && Mine(reactId);
        }

        // 2026-12-15
        public void PreWorld(int reactId, in Matrix4x4 world)
        {
            var place = _owner.Place;
            place.RotateAndTranslate_18AFA8();
            Basis = GameMath.Mul_18E5A0(place.Matrix, world);
        }
    }

    private LookAt_236570? _lookAt;

    // Amedo 2026-10-02
    public string? LookAtDescription => _lookAt is not { } l ? null : FormattableString.Invariant(
        $"{(l.Whole ? "body" : (l.D0 & 0x10) != 0 ? "char" : "joint")} j{l.Joint}/{l.Ref} d0 0x{l.D0:X} a0 0x{l.A0 >> 24:X} p {l.Pitch * 57.29578f:0.0} y {l.Yaw * 57.29578f:0.0} w {l.Weight:0.00} tgt {l.Target?.Entity.Name.Split("_act_").Last() ?? "-"} def {l.Default?.Entity.Name.Split("_act_").Last() ?? "-"}") +
        (OwnCharacter is { } oc ? FormattableString.Invariant($" | B {(oc.Bones.Look.LooksAtPoint_30 ? "target" : "-")} a {oc.Bones.Look.Pitch_50 * 57.29578f:0.0} b {oc.Bones.Look.Yaw_54 * 57.29578f:0.0} exits {Ogi?.ExitPoints.Count}") : "");

    internal bool HasCharacterController => OwnCharacter is not null || IsCharacterObject;

    // Amedo 2026-10-02
    internal void AttachLookJoints(LookAt_236570 look, bool attach)
    {
        if (Anim is not { } anim) return;
        if (attach) { if (anim.Controllers is null) anim.Controllers = look; }
        else if (ReferenceEquals(anim.Controllers, look)) anim.Controllers = null;
    }

    private void SetupLookAt_23DC08(List<uint> a)
    {
        DeleteLookAt_23DAE0();
        _lookAt = new LookAt_236570(this);
        _lookAt.Setup_236B68(a);
    }

    private void DeleteLookAt_23DAE0()
    {
        _lookAt?.Detach_23F5A8();
        _lookAt = null;
    }

    private void SetLookTarget_21C930(uint arg0, uint arg1)
    {
        if (_lookAt is null) return;
        AgentLabAgent? target = null;
        if ((arg0 & 0xFF) == 0xFF)
        {
            if ((arg0 & 0x400) != 0) target = FocusObject;
            else if ((arg0 & 0x100) != 0) target = World.Player;
            else if ((arg0 & 0x200) != 0) target = AwakeSlot11C();
        }
        else target = Participant((int)(arg0 & 0xFF));
        if (target is null) return;
        _lookAt.SetTarget_237620(BitConverter.UInt32BitsToSingle(arg1), target, ((arg0 >> 11) & 1) != 0);
        Trace($"look at {target.Entity.Name} (weight {_lookAt.Weight:0.##}, rate {BitConverter.UInt32BitsToSingle(_lookAt.Config.Count > 2 ? _lookAt.Config[2] : 0):0.###})");
    }

    private void UpdateLookAt() => _lookAt?.Update_236CB8();

    // Amedo 2026-10-02
    internal Vector4 LookPoint_262DD8()
    {
        if (HasCharacterController && JointPosition_22DA00(1, out var head)) return new Vector4(head, 1f); // Amedo 2026-12-14
        var (min, max) = CommittedBox; // 2026-12-14
        return new Vector4(GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(max.X, min.X), 0.5f), min.X),
                           GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(max.Y, min.Y), 0.5f), min.Y),
                           GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(max.Z, min.Z), 0.5f), min.Z),
                           InChunk_A0 ? Cell.Collision_10.Box_30.Max.W : 1f); // 2026-12-14
    }

    internal Vector4? CharacterLookTarget_130958()
    {
        if (_lookAt is not { } look || look.LooksAway) return null; // 2026-12-14
        if (Alive(ref look.Target) is not { } t) return null;
        if (t.HasCharacterController && t.ExitPoint_293B70(1) is { } head) return new Vector4(head.M41, head.M42, head.M43, head.M44); // 2026-12-14
        var (min, max) = t.CommittedBox; // 2026-12-14
        return new Vector4(GameMath.Ps2Mul(GameMath.Ps2Add(min.X, max.X), 0.5f), GameMath.Ps2Mul(GameMath.Ps2Add(min.Y, max.Y), 0.5f), GameMath.Ps2Mul(GameMath.Ps2Add(min.Z, max.Z), 0.5f),
                           t.InChunk_A0 ? t.Cell.Collision_10.Box_30.Min.W : 1f); // 2026-12-14
    }

    // 2026-12-14
    internal bool HeadTrackingFollowed_146E28() => _lookAt is { } look && !look.LooksAway && (look.D0 & 2) != 0;
}
