using System.Numerics;
using CrashEngine.Core;
using CrashEngine.Runtime.Character;
using CrashEngine.Runtime.Physics;
using PS2AnyOGI = Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyOGI;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-27
public sealed partial class AgentLabAgent
{
    private static readonly int[] ControllerTypes = [12, 14, 13, 15, 16, 17, 18, 19, 20];

    public int ControllerType { get; private set; } = -1;
    internal byte ClockNumber_153 = 0xFF; // 2026-12-14
    internal int PayGatePart_14; // 2026-12-18

    // 2026-12-14
    internal TimeClock ContextClock_197618() => World.ContextClock_197618(ClockNumber_153); // 2026-12-18
    private uint _controllerNode; // Amedo
    public uint ComponentMask => _controllerNode // Amedo
        | (HasMotionComponent ? 1u : 0u)
        | (ControllerType >= 0 ? 2u : 0u)
        | (Component5 is not null ? 0x20u : 0u)
        | (_hasLinkList ? 0x40u : 0u)
        | (ControlsNode_17B130 ? 0x800u : 0u); // Amedo 2026-12-12

    internal bool ControlsNode_17B130 { get; set; } // 2026-12-12
    public uint Motion10 { get; set; } = 3 | 0xFE000; // 2026-12-05
    public int LastHitType { get; private set; }
    public double LastHitTime { get; private set; } // 2026-12-09
    internal float CreatureGravity_18; // 2026-12-13

    private PS2AnyOGI? _hullOgi;
    private List<ConvexHull>? _localHulls;
    private CharacterBody? _collisionBody;

    // Amedo 2026-12-07
    private ConvexHull? _ownHull_4
    {
        get => Cell.Collision_10.Hull_4;
        set => Cell.Collision_10.Hull_4 = value;
    }

    // 2026-12-19: the controller factory (its parts' constructors: ours' fields)
    private bool GetNodeBasedOnInstanceType_12D5B0()
    {
        int type = GameObject is { } go ? (int)go.Type : -1;
        if (type < 0 || type >= ControllerTypes.Length) return false;
        ControllerType = ControllerTypes[type];
        ClockNumber_153 = type is 0 or 7 ? (byte)2 : (byte)1; // 2026-12-18
        _controllerNode = 1u << ControllerType; // Amedo
        return true;
    }

    private void InitController()
    {
        if (!GetNodeBasedOnInstanceType_12D5B0()) return; // 2026-12-19
        if (ControllerType == 19) // Amedo
        {
            GrapleInit_140EB0();
            if (!Rendered) ApplyRendered();
            return;
        }
        uint sf = Instance.Source.StateFlags;
        if ((sf & 1) != 0) Sleep_197508(); // 2026-12-06
        else Wake_1974C8(); // 2026-12-06
        if (Destroyed) return; // Amedo 2026-12-06
        AgentFlags = (sf & 0x10) != 0 ? AgentFlags | 0x4000 : AgentFlags & ~0x4000u; // Amedo 2026-09-29
        AgentFlags = (sf & 2) != 0 ? AgentFlags | 0x10 : AgentFlags & ~0x10u;
        AgentFlags = (sf & 4) != 0 ? AgentFlags | 0x400 : AgentFlags & ~0x400u;
        AgentFlags = (sf & 8) != 0 ? AgentFlags | 0x1000 : AgentFlags & ~0x1000u;
        ResetPart(); // 2026-12-05
        if (ControllerType == 18) PayGatePart_14 = ParamInt_2619D8(2) & 0xFFF; // 2026-12-18
        AgentFlags = (sf & 0x100) != 0 ? AgentFlags | 0x8 : AgentFlags & ~0x8u;
        Motion10 = (Motion10 & ~0x100u) | ((sf & 0x200) != 0 ? 0x100u : 0u);
        Motion10 = (Motion10 & ~0x200u) | ((sf & 0x8000) != 0 ? 0x200u : 0u);
        Motion10 = (Motion10 & ~0x400u) | ((sf & 0x10000) != 0 ? 0x400u : 0u);
        Motion10 = (Motion10 & ~0x1000u) | ((sf & 0x20000) != 0 ? 0x1000u : 0u);
        if (ControllerType == 13) CrateApplyState_140520(); // 2026-12-03
        if (ControllerType == 15) CreatureApplyState_13D688(); // Amedo
        if (!Rendered) ApplyRendered();
    }

    // 2026-12-05
    private void ResetPart()
    {
        if (ControllerType == 17) GrabbableFlags_14 = 0; // 2026-12-09
        if (ControllerType is 17 or 20) return;
        ResetBasicPart_141838();
        if (ControllerType == 13) CratePartReset_140898();
        if (ControllerType == 15) // 2026-12-13
        {
            CreatureGravity_18 = 0f; // 2026-12-13
            _motion14 = 2;
        }
    }

    // 2026-12-05
    internal void ResetBasicPart_141838()
    {
        Motion10 = 3 | 0xFE000;
        Influence08 = 0f;
        LastHitType = 0;
        LastHitTime = 0.0; // 2026-12-09
    }

    public CharacterBody? Body()
    {
        var ogi = CollisionOgi_70; // 2026-12-06
        if (_ownHull_4 is null && (ogi is null || OgiHulls.Count(ogi) == 0)) return null; // Amedo
        if (_ownHull_4 is null && !ReferenceEquals(ogi, _hullOgi)) // Amedo
        {
            _hullOgi    = ogi;
            _localHulls = OgiHulls.Of(ogi!).ToList(); // Amedo
        }
        _collisionBody ??= new CharacterBody(this);
        _collisionBody.StateFlags = Instance.Source.StateFlags;
        _collisionBody.Collidable = (AgentFlags & 0x10) != 0; // Amedo 2026-09-28
        _collisionBody.Sphere = _collisionBody.Collidable && Component5 is { IsBox: false } sphere // Amedo 2026-09-30
            ? new Vector4(sphere.Position, sphere.Radius) : null;
        _collisionBody.Parts.Clear();
        var m = ObjectMatrix_197150; // 2026-12-04
        if (_ownHull_4 is { } own) // Amedo
        {
            _collisionBody.Parts.Add((own, m));
            return _collisionBody;
        }
        for (int i = 0; i < _localHulls!.Count; i++)
        {
            _collisionBody.Parts.Add((_localHulls[i], HullMatrix_1EB268(i, m))); // Amedo 2026-12-07
        }
        return _collisionBody;
    }

    // 2026-12-09
    private void SetCollisionBoxSize_221108(float sx, float sy, float sz)
    {
        var extent = new Vector4(GameMath.Ps2Mul(sx, 0.5f), GameMath.Ps2Mul(sy, 0.5f), GameMath.Ps2Mul(sz, 0.5f), 1f);
        Cell.Collision_10.SetCentredCollisionBox_1F0218(extent, makeHull: true, ownBoxToo: false);
        StepObjectCollision_1F0368(); // 2026-12-03
    }

    // Amedo 2026-09-29
    internal object? CollisionModel => CollisionOgi_70; // 2026-12-06

    private Matrix4x4 ObjectMatrix_197150 => Cell.UpdateObjectMatrix_197150(); // 2026-12-07

    // 2026-12-04
    internal void SetCollisionMatrix_1F02E8(Matrix4x4 m)
    {
        SyncCollisionOgi(); // Amedo 2026-12-07
        Cell.Collision_10.SetCollisionMatrix_1F02E8(m); // 2026-12-07
    }

    // 2026-12-04
    internal void FreeCollisionMatrix() => Cell.Collision_10.HullMatrix_1C = null; // 2026-12-07

    // Amedo 2026-09-29
    internal Matrix4x4 PartMatrix_1F0538(int part)
    {
        var m = ObjectMatrix_197150; // 2026-12-04
        if (_ownHull_4 is not null) return m; // Amedo
        if (CollisionOgi_70 is { } ogi && part >= 0 && part < OgiHulls.Count(ogi)) return HullMatrix_1EB268(part, m); // Amedo 2026-12-07
        return m;
    }

    // Amedo 2026-12-10
    internal uint PartBits_10
    {
        get => OwnCharacter is { } c ? (uint)c.MotionWord : Motion10;
        set
        {
            if (OwnCharacter is { } c) c.MotionWord = (int)value;
            else Motion10 = value;
        }
    }

    // 2026-12-10
    public void Attacked_13E0A0(int kind, AgentLabAgent? sender)
    {
        if (ControllerType < 0) return; // Amedo
        if (World.AkuTouchBreak) kind = GoldenTouch_116F38(kind, sender); // Amedo 2026-10-04
        if ((AgentFlags & 0x8) != 0 && (PartBits_10 & 0x400) == 0)
        {
            int scriptEvent = AttackScriptEvent(kind);
            bool hit = HitBy_1417A0(kind);
            Trace($"message type {kind} -> slot {scriptEvent}{(hit ? "" : " (not affected)")}"); // Amedo
            if (hit)
            {
                RecordAttack_2628E0(kind);
                TriggerEventSlot(scriptEvent, sender);
            }
        }
        uint bits = PartBits_10;
        if ((bits & 0x100) == 0) return;
        if ((bits & 0x400) != 0)
        {
            HitBack_13E258(sender);
            return;
        }
        RecordAttack_2628E0(kind);
        if (sender?.OwnCharacter is { MotionState: 3 } && kind == 3) HitBack_13E258(sender);
    }

    // 2026-12-10
    private static int AttackScriptEvent(int kind) => kind switch
    {
        4 => 5,
        5 => 4,
        6 or 10 => 6,
        7 or 9 or 11 => 7,
        8 or 12 => 8,
        13 or 14 => 10,
        _ => 3,
    };

    // 2026-12-10
    private bool HitBy_1417A0(int kind)
    {
        uint bits = PartBits_10;
        return kind switch
        {
            3 => ((bits >> 13) & 1) != 0,
            4 => ((bits >> 19) & 1) != 0,
            5 => ((bits >> 15) & 1) != 0,
            6 => ((bits >> 16) & 1) != 0,
            7 or 9 => ((bits >> 18) & 1) != 0,
            8 => ((bits >> 17) & 1) != 0,
            _ => true,
        };
    }

    // 2026-12-10
    private void RecordAttack_2628E0(int kind)
    {
        LastHitType = kind & 0xFF;
        LastHitTime = World.Now; // Amedo 2026-10-01
    }

    // 2026-12-10
    private void HitBack_13E258(AgentLabAgent? target)
    {
        if (target is null) return;
        Trace(ReferenceEquals(target, World.Player) ? "harms the player (0x13E258)" : $"harms {target.Entity.Name} (0x13E258)"); // Amedo
        target.ReceiveDamage(0x400, 1, 0f, this, true, SyncedPlacePosition()); // 2026-12-18
    }

    // Amedo 2026-10-04
    private int GoldenTouch_116F38(int type, AgentLabAgent? sender)
    {
        if (sender is null || !ReferenceEquals(sender, World.Player) || World.PlayerCharacter is not { } c) return type;
        if (!c.Invincible || c.HitPoints < 3 || Instance.Source.ObjectId is 0x0001 or 0x0166) return type;
        return type < 4 ? 6 : type;
    }

    // Amedo 2026-09-28
    private void SetHitPoints_11F8C0(int value) // 2026-12-09
    {
        if (OwnCharacter is not { } c) // Amedo 2026-09-29
        {
            if (ControllerType == 15) CreatureHitPoints = value & 0xFF; // 2026-12-09
            return;
        }
        c.HitPoints = value;
        if (0 < value) c.State70 &= ~CharacterController.DeadFlag;
    }
}
