using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Runtime.Character.Vehicles; // Amedo
using CrashEngine.Core;
using CrashEngine.Runtime.Game;

namespace CrashEngine.Runtime.Character;

// Amedo 2026-09-27
public sealed partial class CharacterController
{
    public const int GravityOn = 0x2;
    public const int Grounded  = 0x4;
    public const int Moving    = 0x10;
    public const int Falling   = 0x20;

    public const uint TurnOverride     = 1u << 16;
    public const uint ForwardOverride  = 1u << 17;
    public const uint SideOverride     = 1u << 18;
    public const uint VerticalOverride = 1u << 19;
    public const uint AccelOverride    = 1u << 20;

    private const float Far = 1e30f;
    private const float AngleToRadians = 9.58738e-5f;

    private CollisionWorld _world; // Amedo 2026-09-28

    // Amedo 2026-09-28
    public CollisionWorld CollisionWorld
    {
        get => _world;
        set => _world = value;
    }
    private readonly Func<Matrix4x4> _getMatrix;
    private readonly Action<Matrix4x4> _setMatrix;
    private readonly Action<int> _trigger;

    public CharacterCollision Collision = new(); // Amedo 2026-12-08
    public readonly TriangleCache Triangles2B0 = new(0x10); // Amedo
    public ConvexHull StandHull { get; private set; } // Amedo 2026-10-03
    public ConvexHull LowHull { get; private set; }

    // Amedo 2026-10-03
    public static (float Height, float Radius, float LowHeight, float LowRadius)? BoxSize_13C758(int kind) => kind switch
    {
        0 or 1 or 3 => (1.8f, 0.29f, 0.75f, 0.29f), // 2026-12-15
        2 => (2f, 0.29f, 0.75f, 0.29f),
        4 => (1f, 0.5f, 1f, 0.5f),
        5 => (9f, 1.6f, 5.5f, 1.6f),
        _ => null, // 2026-12-15
    };

    // 2026-12-14
    public static int TokenCharacter_13FEF0(int token) => token switch
    {
        0x232 => 0,
        0x233 => 1,
        0x235 => 2,
        0x234 => 3,
        _ => 6,
    };

    public void SetKindBoxes_13C758(int kind)
    {
        if (BoxSize_13C758(kind) is var (h, r, lh, lr)) // 2026-12-15
        {
            StandRadius_C0 = r;
            LowRadius_C0 = lr;
            StandHeight_C0 = h; // Amedo
            LowHeight_C0 = lh;
        }
        if (CharacterLimbs.ForKind_13C758(kind) is { } parts) Limbs.Parts = parts; // Amedo
        StandHull = Box(StandHeight_C0, StandRadius_C0); // 2026-12-15
        LowHull = Box(LowHeight_C0, LowRadius_C0); // 2026-12-15
    }

    public float StandHeight_C0 { get; private set; } = 1.8f; // Amedo
    public float LowHeight_C0 { get; private set; } = 0.75f;
    public float StandRadius_C0 { get; private set; } = 0.29f; // Amedo 2026-12-08
    public float LowRadius_C0 { get; private set; } = 0.29f;
    public CharacterLocomotion Locomotion;
    public CharacterJump Jump;
    public CharacterCrouch Crouch;
    public CharacterSpin Spin;
    public CharacterGun? Gun; // Amedo
    public CharacterClaw? Claw; // Amedo
    public Func<bool>? IsActivePlayer; // Amedo
    public Func<bool>? ControlsLocked; // Amedo 2026-12-14
    public Action? GunHolder; // Amedo
    public Func<uint>? Progression; // Amedo
    public readonly CharacterLimbs Limbs = new(); // Amedo 2026-09-27
    public readonly CharacterBones Bones; // Amedo 2026-09-28

    private readonly float[] _floats;
    private readonly IReadOnlyList<uint> _ints;
    public uint JumpRules { get; }

    public float Gravity;
    public float FallSpeed;

    public Vector3 Velocity;
    public ulong State70 = 2; // Amedo
    public Vector3 FallStart;
    public float BaseVertical;
    public Vector3 PrevCenter_280; // Amedo
    private bool _groundedAtFrame; // Amedo
    public CollisionWorld.Surface? LastSurface;
    public CollisionWorld.Triangle GroundTriangle;
    public Vector3 GroundNormal;
    public int Mode270;
    public float Timer274;
    public float CenterOffset;
    public float Offset27C;
    public Vector3 GroundPoint; // Amedo 2026-09-28
    public Func<int, uint, uint, bool, AgentLab.InstanceSearch>? StartQuery; // Amedo 2026-12-07
    public Func<AgentLab.InstanceCell?[]?>? ChunkCells; // Amedo 2026-12-07

    public int MotionWord = 3;
    public int MotionFlags = GravityOn;
    public uint MotionFlagsHigh;
    public int TurnRate;
    public float Forward, Side, Vertical, AccelScale;
    public float Efficiency; // 2026-12-05

    public Vector3 Move;
    public float MoveTurn, MoveZ, MoveX;
    public float Cross, Square, Circle, RightMinusLeft;
    public uint InputDisabled;

    public Func<object?, AgentLab.InstanceCell?>? CellOf; // Amedo 2026-12-08
    public Func<AgentLab.InstanceCell?[], int>? SolveLeftOut_139964; // Amedo 2026-12-08
    public Func<PlaceTransform>? PlaceOf; // Amedo 2026-12-12
    public Action? PlaceMoved; // Amedo 2026-12-12
    public Func<object, object, bool>? LinkedTo; // Amedo 2026-10-05
    public Action<object, int, uint>? Touch; // 2026-12-10
    public Func<object, uint>? StateFlagsOf;
    public Func<object, int>? MotionStateOf; // Amedo
    public Func<Vector3?>? StrafeTarget_124; // Amedo
    public object? StandingOn;
    public int StandingPart = -1;
    // Amedo 2026-09-29
    public object? SupportModel;
    public Vector3 SupportLocal;
    public Matrix4x4 SupportInverse = Matrix4x4.Identity;
    public float PlatformTurn;
    public Func<object, int, Matrix4x4>? PartMatrix;
    public Func<object, object?>? ModelOf;
    public Func<object, int, int>? HullSurfaceOf; // Amedo
    public Func<object, uint>? InstanceFlagsOf;

    public int Frames { get; private set; }
    public int LastHit;
    public Vector3 LastMove;
    public Vector3 LastPlatform; // Amedo 2026-10-01
    public bool Enabled { get; set; } = true;

    public CharacterController(CollisionWorld world, Func<Matrix4x4> getMatrix, Action<Matrix4x4> setMatrix, Action<int> trigger,
                               float[] floats, IReadOnlyList<uint> ints, uint jumpRules = 0x44)
    {
        _world     = world;
        _getMatrix = getMatrix;
        _setMatrix = setMatrix;
        _trigger   = trigger;
        _floats    = floats;
        _ints      = ints;
        JumpRules  = jumpRules;
        float F(int i, float fallback) => i < floats.Length ? floats[i] : fallback;
        Gravity   = F(1, 50f);
        FallSpeed = F(3, 15f);
        StandHull = Box(1.8f, 0.29f);
        LowHull   = Box(0.75f, 0.29f);
        NewComponents(); // Amedo 2026-09-29
        Bones  = new CharacterBones(this); // Amedo 2026-09-28
    }

    // Amedo 2026-09-29
    [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(Locomotion), nameof(Crouch), nameof(Jump), nameof(Spin))]
    private void NewComponents()
    {
        Locomotion = new CharacterLocomotion(this);
        Crouch = new CharacterCrouch(this);
        Jump   = new CharacterJump(this);
        if (Bones is null || HasJump) Jump.Reset_149810(); // 2026-12-15
        Spin   = new CharacterSpin(this);
    }

    // Amedo 2026-09-29
    public Action? SetVideoModel_29E988; // Amedo

    private void CreateComponents_134F18(bool made = false)
    {
        LinkTicks = 0; // Amedo 2026-10-05
        Link = null;
        State70 &= ~0xC000UL;
        SetVideoModel_29E988?.Invoke(); // Amedo
        if (made && InstanceInt_2619D8?.Invoke(0) is { } kind && kind != 4) Bones.Setup(kind); // 2026-12-04
        NewComponents();
        KindSetUp_134F18(); // Amedo
    }

    // Amedo
    public int Kind => Bones.Kind; // 2026-12-15
    public bool HasCrouch => Kind is 0 or 1 or 2;
    public bool HasJump => Kind is >= 0 and <= 5 and not 4;
    public bool HasSpin => Kind is 0 or 2 or 3 or 5;
    public bool HasAir => Kind is >= 0 and <= 5 and not 4;

    // Amedo
    internal void KindSetUp_134F18()
    {
        Gun = Kind is 1 or 5 ? new CharacterGun(this) : null;
        Claw = Kind == 3 ? new CharacterClaw(this) : null;
    }

    public float Param(int i) => i < _floats.Length ? _floats[i] : 0f;
    public int IntParam(int i) => i < _ints.Count ? (int)_ints[i] : 0;

    // Amedo
    internal bool Controlled_13FD18() => InstanceInt_2619D8?.Invoke(0) == 4 || AutomaticInput; // Amedo 2026-11-19
    public void SetParam(int i, float value) { if (i < _floats.Length) _floats[i] = value; }

    public bool Carrying => (MotionFlagsHigh & ((1u << 21) | (1u << 22))) != 0;

    public Func<int>? Clock; // Amedo
    private int _ownTicks; // Amedo
    public int Ticks => Clock?.Invoke() ?? _ownTicks; // Amedo

    public Vector3 ForwardAxis
    {
        get
        {
            var m = _getMatrix();
            return new Vector3(m.M31, m.M32, m.M33);
        }
    }

    public static readonly ConvexHull SpinHull = BoxRange(0.99f, 0.05f, 0.9f); // Amedo 2026-09-27
    public static readonly ConvexHull CarrySpinHull = BoxRange(1.5f, 0.5f, 1.4f);

    // Amedo 2026-09-27
    public static ConvexHull BoxRange(float r, float y0, float y1) => new()
    {
        Points =
        [
            new(-r, y0, -r), new(r, y0, -r), new(r, y0, r), new(-r, y0, r),
            new(-r, y1, -r), new(r, y1, -r), new(r, y1, r), new(-r, y1, r),
        ],
        Faces =
        [
            new(0f, -1f, 0f, y0), new(0f, 0f, -1f, -r), new(1f, 0f, 0f, -r),
            new(0f, 0f, 1f, -r), new(-1f, 0f, 0f, -r), new(0f, 1f, 0f, -y1),
        ],
        EdgeDirs = [new(-1f, 0f, 0f), new(0f, 0f, -1f), new(0f, -1f, 0f)],
        Normals  = [new(0f, -1f, 0f), new(0f, 0f, -1f), new(1f, 0f, 0f)],
    };

    public static ConvexHull Box(float height, float radius) => new()
    {
        Points =
        [
            new(-radius, 0f, -radius), new(radius, 0f, -radius), new(radius, 0f, radius), new(-radius, 0f, radius),
            new(-radius, height, -radius), new(radius, height, -radius), new(radius, height, radius), new(-radius, height, radius),
        ],
        Faces =
        [
            new(0f, -1f, 0f, 0f), new(0f, 0f, -1f, -radius), new(1f, 0f, 0f, -radius),
            new(0f, 0f, 1f, -radius), new(-1f, 0f, 0f, -radius), new(0f, 1f, 0f, -height),
        ],
        EdgeDirs = [new(-1f, 0f, 0f), new(0f, 0f, -1f), new(0f, -1f, 0f)],
        Normals  = [new(0f, -1f, 0f), new(0f, 0f, -1f), new(1f, 0f, 0f)],
    };

    public int MotionState
    {
        get => MotionWord & 0xFF;
        set => MotionWord = (MotionWord & ~0xFF) | (value & 0xFF);
    }

    public bool IsGrounded => (MotionFlags & Grounded) != 0;
    public bool InAirState => MotionState is 7 or 11;
    public bool OnEdge => (MotionFlagsHigh & (1u << 23)) != 0; // Amedo 2026-09-27

    // Amedo 2026-09-27
    public int HitPoints
    {
        get => (MotionFlags >> 6) & 0xFF;
        set => MotionFlags = (MotionFlags & ~0x3FC0) | ((value & 0xFF) << 6);
    }

    // Amedo
    public AgentLab.WorldChunk? HomeChunk_90 { get; set; }

    public int Phase => Locomotion.Phase;

    private Vector3 Position => _getMatrix().Translation;

    // Amedo 2026-12-12: place->SyncPosition() then place->position; without a place (bare tests) the matrix's translation
    private Vector3 SyncedPosition()
    {
        var p = SyncedPoint();
        return new Vector3(p.X, p.Y, p.Z);
    }

    // Amedo 2026-12-14
    internal Vector4 SyncedPoint() // 2026-12-15
    {
        if (PlaceOf?.Invoke() is not { } place)
        {
            var m = _getMatrix();
            return new Vector4(m.M41, m.M42, m.M43, m.M44);
        }
        place.SyncPosition();
        return place.Position;
    }

    // Amedo 2026-12-13
    internal Matrix4x4 PlaceMatrix()
    {
        if (PlaceOf?.Invoke() is not { } place) return _getMatrix();
        place.RotateAndTranslate_18AFA8();
        return place.Matrix;
    }

    // Amedo 2026-12-14
    internal Vector4 PlaceForward()
    {
        var m = PlaceMatrix();
        return new Vector4(m.M31, m.M32, m.M33, m.M34);
    }

    public Matrix4x4 GameMatrix => _getMatrix(); // Amedo 2026-09-28

    private void SetPosition(Vector3 p)
    {
        var m = _getMatrix();
        m.Translation = p;
        _setMatrix(m);
    }

    public void Step(float dt)
    {
        if (!Enabled || dt <= 0f) return;
        Frames++;
        int frameTicks = (int)MathF.Round(dt * 9000f);
        _ownTicks += frameTicks; // Amedo
        dt = GameMath.Ps2Mul(GameMath.CvtSW(frameTicks), AnimationPlayback.SecondsPerClockUnit); // 2026-12-14
        ApplyInput(dt); // Amedo 2026-09-29
        if ((State70 & 0xF) == 2 && Kind != 4 && StandHull is not null) LiftOntoGround_136890(2f, 20f); // 2026-12-14
        if (0 < CrushCounter_CC) CrushCounter_CC--; // Amedo
        RefreshCache_136A78(); // Amedo
        _groundedAtFrame = IsGrounded; // Amedo
        if (Kind == 5) HullHits?.Invoke(); // Amedo
        if (Frames == 1) PrevCenter_280 = Center_13F8C8(); // Amedo 2026-12-14
        if (Dead) // Amedo
        {
            DeadFrame_137B40(dt, frameTicks);
            return;
        }
        if ((State70 & 0x8000UL) != 0) // Amedo
        {
            MakeBoxOfExitPoints_1395A0(); // Amedo
            CheckTriggers_131320?.Invoke();
            InvincibilityTimer();
            return;
        }
        if (MotionPaused?.Invoke() == true) // Amedo
        {
            Bones.Joints_14B6D0(dt);
            InvincibilityTimer();
            CheckTriggers_131320?.Invoke();
            return;
        }
        MotionFlagsHigh &= ~TurnOverride;
        ClawFrame_137CC0(); // Amedo
        GunFrame_137D40();
        if (Vehicle is null) WalkIntent(frameTicks); // Amedo 2026-09-29
        else MotionFlagsHigh &= ~((1u << 10) | (1u << 11) | (1u << 12));
        if (Vehicle is { } vehicle) // Amedo 2026-09-29
        {
            Gravity = Param(1);
            MotionFlagsHigh &= ~((1u << 0) | (1u << 1) | (1u << 2) | (1u << 6) | (1u << 7) | (1u << 8) | (1u << 9));
            vehicle.Step(dt);
        }
        else
        {
            JumpIntent(frameTicks);
            CrouchIntent(frameTicks);
            SpinIntent();
            Integrate(dt);
        }
        Bones.Joints_14B6D0(dt); // Amedo
        Bones.LookFrame_130958(dt); // Amedo
        SlamAttack_130B80(); // Amedo 2026-10-06
        SpinAttack_130D40(); // 2026-12-10
        Pickups_130EE8(); // 2026-12-10
        Splash_1310D0(); // Amedo
        InvincibilityTimer(); // Amedo 2026-09-28
        if (Vehicle is null) // Amedo 2026-09-29
        {
            FallAndLand();
            LinkStep_12EA78(frameTicks); // Amedo 2026-10-05
        }
        GroundPoint_134DB8(); // Amedo 2026-09-28
        MoveTurn = MoveZ = MoveX = 0f;
        Limbs.Accumulated = Vector3.Zero; // Amedo 2026-09-27
        MotionFlagsHigh &= ~(ForwardOverride | SideOverride | VerticalOverride | AccelOverride);
        var v = Velocity; // Amedo
        if (3600f < GameMath.LengthSquared_18AE00(v)) Velocity = GameMath.Ps2Mul(GameMath.Ps2Mul(v, GameMath.InverseLength(v)), 60f); // 2026-12-14
        CheckTriggers_131320?.Invoke(); // Amedo
    }

    public Action? CheckTriggers_131320; // Amedo

    // Amedo
    private void DeadFrame_137B40(float dt, int frameTicks)
    {
        if (Vehicle is { } riding) riding.Step(dt);
        else if ((LastDamage.Kind & 0x2000000) == 0) Integrate(dt);
        Bones.Joints_14B6D0(dt);
        Bones.LookRelax_147B18(dt);
        InvincibilityTimer();
        if (Vehicle is null)
        {
            FallAndLand();
            LinkStep_12EA78(frameTicks);
        }
        MoveTurn = MoveZ = MoveX = 0f;
        Limbs.Accumulated = Vector3.Zero;
        MotionFlagsHigh &= ~(ForwardOverride | SideOverride | VerticalOverride | AccelOverride | TurnOverride);
        CheckTriggers_131320?.Invoke();
    }

    // Amedo
    private void RefreshCache_136A78()
    {
        if (_world is null) return;
        var p = GameMatrix.Translation;
        float side = 2f, up = 3f, down = 1f;
        if (Kind == 5)
        {
            side = 12f;
            up = 13f;
            down = 3f;
        }
        Triangles2B0.Refresh(_world, new Vector3(GameMath.Ps2Sub(p.X, side), GameMath.Ps2Sub(p.Y, down), GameMath.Ps2Sub(p.Z, side)),
                             new Vector3(GameMath.Ps2Add(p.X, side), GameMath.Ps2Add(p.Y, up), GameMath.Ps2Add(p.Z, side))); // 2026-12-14
    }

    public Func<Vector3, float, float, bool>? ParticleHit; // Amedo

    // 2026-12-08
    internal void SplashPoint_13F4C0(out Vector3 position, out float radius)
    {
        const float Above = 1f, Radius = 0.9f;
        position = Center_13F8C8();
        position.Y = GameMath.Ps2Add(position.Y, Above);
        radius = Radius;
    }

    // Amedo
    private void Splash_1310D0()
    {
        Vector3 position;
        float radius;
        if (Vehicle is { } vehicle) vehicle.SplashSphere_160278(out position, out radius);
        else SplashPoint_13F4C0(out position, out radius);
        if (ParticleHit?.Invoke(position, radius, 1f) != true) return;
        Damage(SyncedPoint(), 8, 1, Self); // 2026-12-14
    }

    // Amedo 2026-09-28
    private void GroundPoint_134DB8()
    {
        var p = Center_13F8C8(); // 2026-12-14
        p.Y = GameMath.Ps2Add(p.Y, 0.25f); // 2026-12-14
        var ray = new Vector4(0f, -8f, 0f, 1f); // 2026-12-07
        bool hit = CollisionWorld.LineOfSight_280958(_world, ChunkCells?.Invoke(), new Vector4(p, 1f), ref ray, 0x10, StartQuery?.Invoke(0x40, 1, 0x10, true), 0x15B010); // 2026-12-07
        GroundPoint = new Vector3(GameMath.Ps2Add(p.X, ray.X), GameMath.Ps2Add(GameMath.Ps2Add(p.Y, ray.Y), 0.02f), GameMath.Ps2Add(p.Z, ray.Z)); // 2026-12-14
        State70 = (State70 & ~0x1000UL) | (hit ? 0x1000UL : 0UL);
    }

    public bool SetOverride(uint bit, ref float field, float value)
    {
        if ((MotionFlagsHigh & bit) != 0) return false;
        MotionFlagsHigh |= bit;
        field = value;
        return true;
    }

    public bool SetTurn(int value)
    {
        if ((MotionFlagsHigh & TurnOverride) != 0) return false;
        MotionFlagsHigh |= TurnOverride;
        TurnRate = value;
        return true;
    }

    private void SetHigh(int bit, bool on) => MotionFlagsHigh = (MotionFlagsHigh & ~(1u << bit)) | (on ? 1u << bit : 0u);

    // Amedo
    private void ClawFrame_137CC0()
    {
        if (Claw is not { } claw)
        {
            SetHigh(4, false);
            return;
        }
        claw.Frame_146860(Circle, Cross);
        SetHigh(4, claw.State is not (0 or 3 or 13));
    }

    // Amedo
    private void GunFrame_137D40()
    {
        if (Gun is not { } gun)
        {
            SetHigh(5, false);
            return;
        }
        bool blocked = HasJump && Jump.Phase is >= 12 and <= 14;
        float trigger = blocked ? 0f : Square;
        bool strafe = HasAir && Locomotion.RightMinusLeftHeld;
        gun.Frame_14A190(trigger, blocked || strafe ? 0f : 1f);
        SetHigh(5, gun.State != 0);
    }

    // 2026-12-14
    private void WalkIntent(int frameTicks)
    {
        if (!HasAir) // Amedo
        {
            MotionFlagsHigh &= ~((1u << 10) | (1u << 11) | (1u << 12));
            return;
        }
        Locomotion.Update(Ticks, frameTicks);
        MotionFlagsHigh = (MotionFlagsHigh & ~((1u << 10) | (1u << 11) | (1u << 12)))
                        | (Locomotion.Phase == 4 ? 1u << 10 : 0u) | (Locomotion.Phase == 5 ? 1u << 11 : 0u)
                        | (Locomotion.RightMinusLeftHeld ? 1u << 12 : 0u);
    }

    private void JumpIntent(int frameTicks)
    {
        if (!HasJump) // Amedo
        {
            Gravity = Param(1);
            SetHigh(1, false);
            SetHigh(2, false);
            SetHigh(8, false);
            SetHigh(7, false);
            return;
        }
        int state = MotionState;
        Jump.Update(Cross, Circle, Ticks, frameTicks, !HasCrouch || Crouch.JumpAllowed); // Amedo 2026-10-30
        int p = Jump.Phase;
        int s = p is 6 or 7 ? (state == 3 ? 7 : state) : (state == 7 ? 3 : state);
        if ((Jump.Flags & 0x1000000) != 0) { if (s == 7) s = 11; }
        else if (s == 11) s = 7;
        SetHigh(1, p != 0);
        SetHigh(2, p is 3 or 6 or 7 or 0x11);
        SetHigh(3, p is 4 or 0x12);
        SetHigh(8, p is 10 or 11);
        MotionState = s;
        SetHigh(7, p is 8 or 9);
    }

    private void CrouchIntent(int frameTicks)
    {
        if (!HasCrouch || Carrying) // Amedo
        {
            SetHigh(0, false);
            SetHigh(9, false);
            return;
        }
        int state = MotionState;
        float len = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(MoveZ, MoveZ), GameMath.Ps2Mul(MoveX, MoveX))); // 2026-12-14
        Crouch.Update(Circle, len, MoveTurn, Ticks, frameTicks);
        int phase = Crouch.Phase;
        int s = phase is 5 or 6 ? (state == 3 ? 8 : state) : (state == 8 ? 3 : state);
        if (Crouch.Sloped) { if (s == 8) s = 12; }
        else if (s == 12) s = 8;
        SetHigh(0, phase != 0);
        MotionState = s;
        SetHigh(9, phase == 3);
    }

    private void SpinIntent()
    {
        if (!HasSpin) // Amedo
        {
            SetHigh(6, false);
            return;
        }
        int state = MotionState;
        Spin.Update(Gun is not null ? Circle : Square, GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(MoveZ, MoveZ), GameMath.Ps2Mul(MoveX, MoveX))), Ticks); // 2026-12-14
        int p = Spin.Phase;
        MotionState = p is 1 or 2 ? (state == 3 ? 6 : state) : (state == 6 ? 3 : state);
    }

    public bool Fits(int shape, bool push = false, bool touchUp = false) => FitsAt_138180(shape, Position, push, touchUp); // Amedo 2026-10-06

    private const int FitStanding = 0, FitCrouching = 3, FitCrawling = 4, FitKneeDrop = 7;
    private const int MostFitTouched = 16;
    private readonly object?[] _fitTouched = new object?[MostFitTouched]; // Amedo 2026-12-08

    // 2026-12-08
    public bool FitsAt_138180(int kind, Vector3 point, bool push = false, bool touchUp = false)
    {
        bool crouched = kind is FitCrouching or FitCrawling or FitKneeDrop;
        var at = new Vector3(point.X, GameMath.Ps2Add(point.Y, CenterOffset), point.Z);
        _leftOut[0] = CellOf?.Invoke(Self);
        _leftOut[1] = CellOf?.Invoke(StandingOn);
        int leftOut = 2;
        if (Link is { } link)
        {
            _leftOut[2] = CellOf?.Invoke((IsLinkFollower ? link.Leader_15FE50() : link.Follower_15FE98())?.Self);
            leftOut = 3;
        }
        int touchedCount = 0;
        var away = Vector3.Zero;
        bool overlaps = Collision.HullOverlaps_280C60(_world, ChunkCells?.Invoke(), crouched ? LowHull : StandHull, at, 0x15B010u, _leftOut.AsSpan(0, leftOut),
                                                      _fitTouched, MostFitTouched, ref touchedCount, push, ref away); // 2026-12-08
        if (push && overlaps)
            Limbs.Accumulated = new Vector3(GameMath.Ps2Add(Limbs.Accumulated.X, away.X), GameMath.Ps2Add(Limbs.Accumulated.Y, away.Y),
                                            GameMath.Ps2Add(Limbs.Accumulated.Z, away.Z));
        if (touchUp && kind == FitStanding)
            for (int index = 0; index < touchedCount; index++) SendTouch_1320A8(_fitTouched[index]!, 1f); // Amedo 2026-12-08
        return !overlaps;
    }

    public void SetAirMode(int mode)
    {
        if (Mode270 == 0)
        {
            if (mode == 1)
            {
                ChangeHeight_1354C8(-Offset27C);
                Offset27C = 0f;
                Timer274 = 0f;
            }
        }
        else if (Mode270 == 1 && mode == 0) Offset27C = CenterOffset;
        Mode270 = mode;
    }

    // 2026-12-08
    internal void ChangeHeight_1354C8(float change)
    {
        const float Still = 5e-05f;
        float height = GameMath.Ps2Add(CenterOffset, change);
        float drop = GameMath.Ps2Sub(CenterOffset, height);
        if (PlaceOf?.Invoke() is { } place) // Amedo 2026-12-14
        {
            if (place.MoveBy(new Vector4(0f, drop, 0f, 0f))) PlaceMoved?.Invoke(); // 2026-12-14
        }
        else if (!(MathF.Abs(drop) <= Still))
        {
            var position = Position;
            SetPosition(new Vector3(GameMath.Ps2Add(position.X, 0f), GameMath.Ps2Add(position.Y, drop), GameMath.Ps2Add(position.Z, 0f)));
        }
        CenterOffset = height;
    }

    private void Integrate(float dt)
    {
        var m = PlaceMatrix(); // 2026-12-13
        var right = new Vector3(m.M11, m.M12, m.M13);
        var forward = new Vector3(m.M31, m.M32, m.M33);
        int turn = (MotionFlagsHigh & TurnOverride) != 0 ? GameMath.Trunc(GameMath.Ps2Mul(TurnRate, dt)) : 0; // 2026-12-13
        bool slow = true;
        var fwd = Vector3.Zero;
        var side = Vector3.Zero;
        if ((MotionFlagsHigh & ForwardOverride) != 0)
        {
            fwd = GameMath.Ps2Mul(forward, Forward); // 2026-12-13
            slow &= MathF.Abs(Forward) <= 1f;
        }
        if ((MotionFlagsHigh & SideOverride) != 0)
        {
            side = GameMath.Ps2Mul(right, Side); // 2026-12-13
            slow &= MathF.Abs(Side) <= 1f;
        }
        Accelerate(GameMath.Ps2Add(fwd, side), dt); // 2026-12-13
        if ((MotionFlagsHigh & VerticalOverride) != 0) MeasureVelocity_12E3B8(_groundedAtFrame, Vertical, dt); // Amedo
        PrevCenter_280 = Center_13F8C8(); // 2026-12-13
        ApplyGravity(dt);
        var disp = GameMath.Ps2Mul(Velocity, dt); // 2026-12-13
        int mode = ShapeClass();
        if ((MotionFlagsHigh & LeaderBit) != 0) // 2026-12-14
        {
            turn = GameMath.Trunc(GameMath.Ps2Mul(turn, 0.65f)); // 2026-12-13
            MoveBy_12FD98(dt, GameMath.Ps2Mul(turn, AngleToRadians), disp, mode); // 2026-12-13
        }
        else if (IsLinkFollower && Link is { } link) FollowerPlace_1302F8(link, dt); // Amedo 2026-10-05
        else
        {
            float turnOut = MoveBy_12FD98(dt, GameMath.Ps2Mul(turn, AngleToRadians), disp, mode); // 2026-12-13
            if ((MotionFlagsHigh & (1u << 4)) == 0) Rotate(turnOut); // Amedo 2026-10-05
        }
        MotionFlags = (MotionFlags & ~Moving) | (slow ? 0 : Moving);
    }

    // Amedo
    private void MeasureVelocity_12E3B8(bool groundedIn, float vertical, float dt)
    {
        if (groundedIn)
        {
            var d = GameMath.Ps2Sub(Center_13F8C8(), PrevCenter_280); // 2026-12-13
            float inv = GameMath.Ps2Div(1f, dt); // 2026-12-13
            Velocity.X = GameMath.Ps2Mul(d.X, inv); // 2026-12-13
            Velocity.Z = GameMath.Ps2Mul(d.Z, inv); // 2026-12-13
            if (StandingOn is { } support && (State70 & 0xF00) == 0x300) MotionVelocityOf?.Invoke(support); // 2026-12-14
            BaseVertical = 0f;
        }
        Velocity.Y = GameMath.Ps2Add(BaseVertical, vertical); // 2026-12-13
    }

    private int ShapeClass() => MotionState switch
    {
        7 or 11 => 10,
        8 or 12 => 11,
        6 or 10 => 12,
        9 => 13,
        13 or 14 => 14,
        _ => 0,
    };

    private void Rotate(float radians)
    {
        int angle = GameMath.FromValue_11BFA0(radians, 0); // 2026-12-13
        if (angle == 0) return;
        if (PlaceOf?.Invoke() is { } place) // Amedo 2026-12-13
        {
            place.SyncRotation(); // 2026-12-13
            place.MarkTurned(); // 2026-12-13
            place.Rotation = PlaceTransform.AsVector(GameMath.Mul_18D558(GameMath.RotationY_18D620(angle), PlaceTransform.AsQuaternion(place.Rotation))); // 2026-12-13
            PlaceMoved?.Invoke(); // 2026-12-13
            return;
        }
        var m = _getMatrix();
        var pos = m.Translation;
        m.Translation = Vector3.Zero;
        var q = Quaternion.CreateFromRotationMatrix(m);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle * AngleToRadians);
        m = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(turn * q));
        m.Translation = pos;
        _setMatrix(m);
    }

    private CollisionWorld.Surface? CurrentSurface()
    {
        switch (State70 & 0xF00)
        {
            case 0x100: return _world.SurfaceAt(GroundTriangle.Surface);
            case 0x200:
            case 0x300: // Amedo
                if (StandingOn is not { } support)
                {
                    State70 &= ~0xF00UL;
                    return null;
                }
                return _world.SurfaceAt(ReferenceEquals(ModelOf?.Invoke(support), SupportModel) ? HullSurfaceOf?.Invoke(support, StandingPart) ?? 0 : 0);
        }
        return IsGrounded ? _world.SurfaceAt(0) : null;
    }

    private void Accelerate(Vector3 target, float dt)
    {
        if (CurrentSurface() is { } surface)
        {
            SetSurface_13F658(surface); // Amedo
            CollisionWorld.AccelerateOnSurface_27E2E8(surface, dt, ref Velocity, target, GroundNormal); // 2026-12-07
            Velocity.Y = -0.01f;
            return;
        }
        // 2026-12-13
        float a = LastSurface is { } last ? GameMath.Ps2Add(GameMath.Ps2Mul(last.Grip, 40f), 10f) : 10f;
        float speed = GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(Velocity));
        if (30f < speed)
        {
            float cap = GameMath.Ps2Div(1500f, speed);
            if (cap < a) a = cap;
        }
        if (!HasAir) a = 0f; // Amedo
        else if (Locomotion.Phase == 9) a = Far;
        else if ((MotionFlagsHigh & AccelOverride) != 0) a = GameMath.Ps2Mul(a, AccelScale);
        float maxDelta = GameMath.Ps2Mul(dt, a);
        var d = new Vector3(GameMath.Ps2Sub(target.X, Velocity.X), 0f, GameMath.Ps2Sub(target.Z, Velocity.Z));
        if (GameMath.Ps2Mul(maxDelta, maxDelta) < GameMath.Ps2Add(GameMath.Ps2Mul(d.X, d.X), GameMath.Ps2Mul(d.Z, d.Z)))
            d = GameMath.Ps2Mul(GameMath.Ps2Mul(d, GameMath.InverseLength(d)), maxDelta);
        Velocity.X = GameMath.Ps2Add(Velocity.X, d.X);
        Velocity.Z = GameMath.Ps2Add(Velocity.Z, d.Z);
    }

    private void ApplyGravity(float dt)
    {
        if ((MotionFlags & Grounded) != 0 || (MotionFlags & GravityOn) == 0) return;
        Velocity.Y = GameMath.Ps2Add(Velocity.Y, GameMath.Ps2Mul(-1f, GameMath.Ps2Mul(Gravity, dt))); // 2026-12-13
    }

    // 2026-12-08
    private float MoveBy_12FD98(float seconds, float turn, in Vector3 move, int mode)
    {
        const float RiseStart = 0.1f, Rising = 0.01f, RiseAsked = 1e-05f, RiseShare = 0.9f, RiseSlowing = 150f;
        const float LeastMove = 0.01f, Dropping = -0.05f, FullShare = 0.707f, ShareScale = 1.4144272f;
        const float SlideFloor = 3.5f, LeastSlope = 0.001f, SlideSlope = -4f;
        bool wasOnGround = IsGrounded;
        bool rising = MotionState is not (13 or 14) && Mode270 == 1 && RiseStart < Timer274;
        MakeBoxOfExitPoints_1395A0(); // Amedo
        var before = Position;
        var step = move;
        if (1f < GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(step)))
            step = GameMath.Ps2Mul(step, GameMath.InvLength_11C030(2.4999998e-09f, step.X, step.Y, step.Z));
        float turnOut = Carrying // Amedo 2026-10-05
            ? SolveLinked_13A500(seconds, step, turn, mode, 2)
            : Solve_139708(Mode270 == 1 ? LowestPoint() : 0f, seconds, step, turn, mode);
        var moved = GameMath.Ps2Sub(Position, before);
        if (rising && Rising < Velocity.Y && RiseAsked < step.Y && GameMath.Ps2Div(moved.Y, step.Y) < RiseShare)
            Velocity.Y = GameMath.Ps2Sub(Velocity.Y, GameMath.Ps2Mul(seconds, RiseSlowing));
        if (IsGrounded && !wasOnGround)
        {
            if (Mode270 == 1) Offset27C = CenterOffset;
            Mode270 = 0;
        }
        if (Mode270 == 0 && Offset27C != 0f) // Amedo 2026-09-27
        {
            float height = GameMath.Ps2Add(LowestPoint(), CenterOffset);
            float excess = GameMath.Ps2Sub(Offset27C, height);
            if (0f < excess)
            {
                ChangeHeight_1354C8(-excess);
                Offset27C = height;
            }
            if (CenterOffset < 0f)
            {
                ChangeHeight_1354C8(-CenterOffset);
                Offset27C = 0f;
            }
        }
        Timer274 = GameMath.Ps2Add(Timer274, seconds);
        float asked = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(step.X, step.X), GameMath.Ps2Mul(step.Z, step.Z)));
        float made = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(moved.X, moved.X), GameMath.Ps2Mul(moved.Z, moved.Z)));
        float share = 1f;
        if (!(asked < LeastMove) && !(moved.Y < Dropping))
        {
            float ratio = GameMath.Ps2Div(made, asked);
            if (ratio < FullShare) share = GameMath.Ps2Mul(ratio, ShareScale);
        }
        Efficiency = share;
        if (Crouch is null) return turnOut;
        float slope = 0f;
        if (Crouch.Phase is 5 or 6 && 0f < Circle)
        {
            if (LastSurface is { } floor) slope = GameMath.Ps2Div(SlideFloor, floor.Accel);
            float across = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(moved.X, moved.X), GameMath.Ps2Mul(moved.Z, moved.Z)));
            if (LeastSlope < across)
            {
                float down = GameMath.Ps2Div(moved.Y, across);
                if (down < 0f) slope = GameMath.Ps2Add(slope, GameMath.Ps2Mul(down, SlideSlope));
            }
        }
        if (1f < slope) slope = 1f;
        Crouch.Duration += GameMath.Trunc(GameMath.Ps2Mul(GameMath.Ps2Mul(slope, seconds), GameMath.SecToTick));
        return turnOut;
    }

    // 2026-12-08
    private void PlaceAt_1353B8(in Vector3 position)
    {
        var at = new Vector3(position.X, GameMath.Ps2Sub(position.Y, CenterOffset), position.Z);
        if (PlaceOf?.Invoke() is { } place) // Amedo 2026-12-12
        {
            place.SyncPosition(); // 2026-12-12
            if (!place.MoveTo(new Vector4(at, 1f))) return; // 2026-12-12
            PlaceMoved?.Invoke(); // 2026-12-12
            return;
        }
        if (at != Position) SetPosition(at);
    }

    // 2026-12-08
    private void MoveInstanceBy(in Vector3 move)
    {
        const float Still = 5e-05f;
        if (MathF.Abs(move.X) <= Still && MathF.Abs(move.Y) <= Still && MathF.Abs(move.Z) <= Still) return;
        SetPosition(GameMath.Ps2Add(Position, move));
    }

    // 2026-12-08
    private void CapPush(ref Vector3 push, ref float pushSquared)
    {
        float radius = (MotionFlagsHigh & 1u) != 1 ? StandRadius_C0 : LowRadius_C0;
        float radiusSquared = GameMath.Ps2Mul(radius, radius);
        if (!(radiusSquared < pushSquared)) return;
        float inverse = GameMath.InvLength_11C030(2.4999998e-09f, push.X, push.Y, push.Z);
        pushSquared = radiusSquared;
        push = new Vector3(GameMath.Ps2Mul(GameMath.Ps2Mul(push.X, inverse), radius), GameMath.Ps2Mul(GameMath.Ps2Mul(push.Y, inverse), radius),
                           GameMath.Ps2Mul(GameMath.Ps2Mul(push.Z, inverse), radius));
    }

    // 2026-12-08
    private static void RemoveMotionAgainst(ref Vector3 motion, ref Vector3 away)
    {
        float inverse = GameMath.InvLength_11C030(2.4999998e-09f, away.X, away.Y, away.Z);
        away = GameMath.Ps2Mul(away, inverse);
        float along = GameMath.Ps2Dot(motion, away);
        if (!(along < 0f)) return;
        motion = GameMath.Ps2Sub(motion, GameMath.Ps2Mul(away, along));
    }

    // 2026-12-08
    private float Solve_139708(float lift, float seconds, in Vector3 move, float turn, int mode)
    {
        const float MostLift = 0.1f, RideMoving = 0.0001f, PushScale = 1.001f, Pushed = 1f, Crushing = 0.25f, Rising = 0.1f, Bounced = 0.0001f;
        const float BounceRestitution = 0.5f, Pushing = 0.2f, Stuck = 0.2f;
        Collision.BeginContacts_287FC0();
        bool onGround = IsGrounded;
        var from = Position;
        from.Y = GameMath.Ps2Add(from.Y, CenterOffset);
        var motion = Limbs.Push(StandHull, _getMatrix(), from, move, seconds, this);
        float turnOut;
        if (Platform_1357C0(out var rideMove, out float rideTurnNow))
        {
            motion = GameMath.Ps2Add(motion, rideMove);
            turnOut = GameMath.Ps2Add(turn, rideTurnNow);
        }
        else
        {
            rideMove = new Vector3(GameMath.DefaultBoxMin_3234D0.X, GameMath.DefaultBoxMin_3234D0.Y, GameMath.DefaultBoxMin_3234D0.Z);
            turnOut = turn;
        }
        LastPlatform = rideMove; // Amedo 2026-10-01
        var hull = (Crouch.LowShape && (MotionFlagsHigh & 1u) != 0) || InAirState ? LowHull : StandHull;
        Collision.GatherTriangleContacts_284120(_world, from, ref motion, hull);
        GatherInstances(Collision, from, motion, MotionState is 13 or 14 ? 0x5A010u : 0x5B010u, SolveLeftOut_139964?.Invoke(_leftOut) ?? 0, hull);
        if (StateFlagsOf is { } flagsOf) Collision.ClassFilter(mode, flagsOf, MotionStateOf); // Amedo 2026-09-27
        if (StandingOn is { } support && (State70 & 0xF00) == 0x300 && RideMoving < GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(rideMove)))
            Collision.MarkInstanceContact_287E90(support, StandingPart, ContactKind.Ridden);
        if (MostLift < lift) lift = MostLift;
        if (lift < -MostLift) lift = -MostLift;
        if (!onGround)
        {
            var lifted = new Vector3(GameMath.Ps2Add(from.X, 0f), GameMath.Ps2Add(from.Y, lift), GameMath.Ps2Add(from.Z, 0f));
            if (!Collision.PointInsideSolidContact_283D08(0f, lifted, ContactKind.SphereBit))
            {
                from.Y = GameMath.Ps2Add(from.Y, lift);
                CenterOffset = GameMath.Ps2Add(CenterOffset, lift);
            }
        }
        Collision.Depenetrate_2849C8(GameMath.Ps2Add(from, rideMove), out var push, true, false, true, BodyOf, out float pushed);
        push = GameMath.Ps2Mul(push, PushScale);
        float pushSquared = GameMath.LengthSquared_18AE00(push);
        if (Pushed < pushed && Crushing < GameMath.Ps2Sub(pushed, pushSquared) && CrushedAgents_136478()) Crushed_1367D0();
        CapPush(ref push, ref pushSquared);
        Vector3 start;
        if (pushSquared == 0f) start = from;
        else
        {
            var away = push;
            RemoveMotionAgainst(ref motion, ref away);
            var pushNormal = Vector3.Zero;
            Collision.MoveCharacter_2866F0(1f, from, push, out start, ref pushNormal, false);
        }
        var position = GameMath.Ps2Add(from, rideMove);
        bool crouching = (MotionFlagsHigh & 1u) == 1;
        Collision.PushOutOfSpheres_284DF0(crouching ? LowHeight_C0 : StandHeight_C0, crouching ? LowRadius_C0 : StandRadius_C0, position, move,
                                          out var spheresPush);
        motion = GameMath.Ps2Add(motion, spheresPush);
        var normal = Vector3.Zero;
        int ground = Collision.MoveCharacter_2866F0(1f, start, motion, out var end, ref normal, onGround);
        LastHit = ground; // Amedo
        LastMove = motion; // Amedo
        PlaceAt_1353B8(end);
        AfterSlide_138790(ground, move, normal, end); // 2026-12-08
        var step = GameMath.Ps2Sub(end, from);
        if (Rising < motion.Y && step.Y < GameMath.Ps2Mul(motion.Y, 0.5f)) Velocity.Y = GameMath.Ps2Mul(Velocity.Y, 0.5f);
        if (Collision.StepUp_286F40(end, motion, ref step, onGround)) MoveInstanceBy(step);
        if (Locomotion.Phase == 9)
        {
            var bounce = GameMath.Ps2Sub(step, motion);
            if (Bounced < GameMath.LengthSquared_18AE00(bounce))
            {
                bounce = GameMath.Ps2Mul(bounce, GameMath.InvLength_11C030(2.4999998e-09f, bounce.X, bounce.Y, bounce.Z));
                Locomotion.BouncePush_160548(BounceRestitution, bounce);
            }
        }
        DispatchTouches_135960(); // 2026-12-10
        if (CollisionActive && !CutsceneMode) // 2026-12-08
        {
            SurfaceHazards();
            NonSolidContacts();
        }
        Push_134810(seconds); // Amedo 2026-09-30
        bool noGround = false;
        if (IsGrounded && (MotionFlagsHigh & 1u) == 0 && MotionState is not (7 or 11) && MotionState is not (6 or 10))
        {
            var m = _getMatrix();
            noGround = !Collision.GroundAhead_287780(new Vector3(m.M41, m.M42, m.M43), new Vector3(m.M31, m.M32, m.M33));
        }
        SetHigh(23, noGround);
        if (Pushing < pushSquared)
        {
            var now = Position;
            var went = new Vector3(GameMath.Ps2Sub(now.X, from.X), GameMath.Ps2Sub(GameMath.Ps2Add(now.Y, CenterOffset), from.Y), GameMath.Ps2Sub(now.Z, from.Z));
            if (GameMath.LengthSquared_18AE00(went) < GameMath.Ps2Mul(pushSquared, Stuck) && CrushedAgents_136478()) Crushed_1367D0();
        }
        if (Kind == 3) ClingToWall_135E20(); // Amedo
        return turnOut;
    }

    // 2026-12-08
    private void LiftOntoGround_136890(float height, float reach)
    {
        var position = Position;
        position.Y = GameMath.Ps2Add(position.Y, CenterOffset);
        _leftOut[0] = CellOf?.Invoke(Self);
        var from = new Vector3(position.X, GameMath.Ps2Add(position.Y, height), position.Z);
        var found = Vector3.Zero;
        if (!Collision.CastHullDown_280EA0(GameMath.Ps2Add(height, reach), _world, ChunkCells?.Invoke(), StandHull, from, 0x15B010u, ref found,
                                           _leftOut.AsSpan(0, 1)))
        {
            MotionFlags &= ~Grounded;
            return;
        }
        CenterOffset = 0f;
        if (found != Position) SetPosition(found);
        MotionFlags |= Grounded;
    }

    // Amedo
    public int CrushCounter_CC;

    // Amedo
    private bool CrushedAgents_136478()
    {
        bool crushed = true;
        var solid = Collision.Solid_20; // Amedo 2026-12-08
        for (int index = 0; index < solid.Count_1200; index++) // Amedo 2026-12-08
        {
            var r = solid.Contacts_0[index]; // Amedo 2026-12-08
            if ((r.Kind_10 & ContactKind.Hull) == 0 || (r.Kind_10 & (ContactKind.PushedOut | ContactKind.PushRefused)) == 0 || r.Instance_8 is not { } owner) continue; // 2026-12-08
            if (((ComponentMaskOf?.Invoke(owner) ?? 0u) & 0x1FF000u) == 0) continue;
            if (((StateFlagsOf?.Invoke(owner) ?? 0u) & 0x800) != 0) continue;
            crushed = false;
            Touch?.Invoke(owner, 8, TouchClass_131ED0(owner)); // 2026-12-10
        }
        return crushed;
    }

    // Amedo
    private void Crushed_1367D0()
    {
        CrushCounter_CC += (MotionFlagsHigh & ((1u << 21) | (1u << 22))) != 0 ? 2 : 4;
        if (CrushCounter_CC < 8 || Invincible) return;
        var m = PlaceMatrix(); // 2026-12-14
        Damage(new Vector4(m.M41, m.M42, m.M43, m.M44), 0xC00, 100, Self); // 2026-12-14
    }

    // 2026-12-08
    private void CheckLinkedCrush_136678(float moved, in Vector3 from)
    {
        const float Moving = 0.2f, Short = 0.2f, Far = 0.4f;
        if (!(Moving < moved)) return;
        var position = SyncedPosition(); // 2026-12-12
        var went = new Vector3(GameMath.Ps2Sub(position.X, from.X), GameMath.Ps2Sub(GameMath.Ps2Add(position.Y, CenterOffset), from.Y),
                               GameMath.Ps2Sub(position.Z, from.Z));
        if (!(GameMath.LengthSquared_18AE00(went) < GameMath.Ps2Mul(moved, Short)) && !(Far < moved)) return;
        if (CrushedAgents_136478() && Link?.Follower_15FE98() is { } follower) follower.Crushed_1367D0(); // Amedo
    }

    private readonly AgentLab.InstanceCell?[] _leftOut = new AgentLab.InstanceCell?[2 + 0x1F]; // Amedo 2026-12-08

    // Amedo 2026-12-08
    internal void GatherInstances(CharacterCollision set, in Vector3 position, in Vector3 motion, uint mask, int leftOut, ConvexHull hull) =>
        set.GatherInstanceContacts_2846E8(ChunkCells?.Invoke(), position, motion, mask, _leftOut.AsSpan(0, leftOut), hull);

    // Amedo 2026-12-08
    internal void GatherInstancesBesidesSelf(CharacterCollision set, in Vector3 position, in Vector3 motion, uint mask, ConvexHull hull)
    {
        _leftOut[0] = CellOf?.Invoke(Self);
        GatherInstances(set, position, motion, mask, 1, hull);
    }

    // 2026-12-08
    private void ClingToWall_135E20()
    {
        const float Reach = 0.4f, Facing = 0.707f, Upright = 0.01f, Above = 0.1f, GroundBelow = 2f, SlideSpeed = -15f;
        if ((MotionFlags & Grounded) != 0) return;
        var place = _getMatrix();
        var ahead = GameMath.Ps2Mul(new Vector3(place.M31, place.M32, place.M33), Reach);
        var probe = GameMath.Ps2Add(place.Translation, ahead);
        var solid = Collision.Solid_20; // Amedo
        for (int index = 0; index < solid.Count_1200; index++) // Amedo
        {
            var contact = solid.Contacts_0[index]; // Amedo
            if ((contact.Kind_10 & ContactKind.Triangle) == 0) continue;
            var triangle = solid.Triangles_A00[index]; // Amedo
            if (((_world.SurfaceMask(triangle.Surface) >> 11) & 1) == 0) continue; // Amedo
            int outside = -1;
            if (!CharacterCollision.PointInsidePlanes_2879A8(0f, contact.Space_0, probe, ref outside)) continue;
            var normal = CollisionWorld.TriangleNormal_13E588(triangle);
            var wall = new Vector3(normal.X, normal.Y, normal.Z);
            place = _getMatrix();
            float facing = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(wall.X, place.M31), GameMath.Ps2Mul(wall.Y, place.M32)), GameMath.Ps2Mul(wall.Z, place.M33));
            if (!(Facing < facing)) continue;
            wall = GameMath.Ps2Mul(wall, GameMath.InvLength_11C030(2.4999998e-09f, wall.X, wall.Y, wall.Z));
            if (!(MathF.Abs(wall.Y) < Upright)) continue;
            place = _getMatrix();
            var top = new Vector4(place.M41, place.M42, place.M43, place.M44);
            var bottom = top;
            top.Y = GameMath.Ps2Add(top.Y, Above);
            bottom.Y = GameMath.Ps2Sub(bottom.Y, GroundBelow);
            var nothing = new CollisionWorld.CastOut();
            if (CollisionWorld.GetCollisionCheck_281ED8(_world, top, bottom, 0x10, ref nothing)) continue;
            Gravity = Param(1);
            MotionFlagsHigh &= ~((1u << 1) | (1u << 2) | (1u << 7) | (1u << 8));
            Velocity = GameMath.Ps2Mul(wall, SlideSpeed);
            EnterVehicle_13B938(Vehicle.Kind7, null, 0);
            if (Vehicle is WallCling cling) cling.WallNormal = wall;
        }
    }

    public Action? HullHits; // Amedo

    // Amedo
    internal void SweepRay_14E590(Vector3 dir, float push)
    {
        var from = Center_13F8C8(); // 2026-12-14
        from.Y = GameMath.Ps2Add(from.Y, 0.965345f); // 2026-12-14
        var to = GameMath.Ps2Add(from, dir); // 2026-12-14
        var ground = new CollisionWorld.CastOut { WantPoint = true }; // 2026-12-07
        if (CollisionWorld.GetCollisionCheck_281ED8(_world, new Vector4(from, 1f), new Vector4(to, 1f), 0x10, ref ground)) // 2026-12-07
            SweepPush_14E590(new Vector3(ground.Point.X, ground.Point.Y, ground.Point.Z), to, dir, push); // 2026-12-07
        if (StartQuery?.Invoke(0x14, 1, 0x10, false) is not { } query) return; // 2026-12-07
        var cast = new CollisionWorld.CastOut { WantPoint = true }; // 2026-12-07
        if (!CollisionWorld.SegmentHitsInstances_281F18(ChunkCells?.Invoke(), new Vector4(from, 1f), new Vector4(to, 1f), query, 0x5A010, ref cast)) return; // 2026-12-07
        if (query.Instance_20 is not { } cell || cell.Owner is not { } owner) return; // 2026-12-07
        TouchSide_13FDE0(owner); // 2026-12-10
        if (((ComponentMaskOf?.Invoke(owner) ?? 0u) & 0x1FF000) != 0 && ((StateFlagsOf?.Invoke(owner) ?? 0u) & 0x1000) == 0) return;
        SweepPush_14E590(new Vector3(cast.Point.X, cast.Point.Y, cast.Point.Z), to, dir, push); // 2026-12-07
    }

    // Amedo
    private void SweepPush_14E590(in Vector3 hit, in Vector3 end, in Vector3 dir, float push)
    {
        float d = GameMath.Ps2Distance(hit, end); // 2026-12-14
        float k = d < 0.3f ? GameMath.Ps2Mul(push, 0.3f) : GameMath.Ps2Mul(push, d); // 2026-12-14
        Limbs.Accumulated = GameMath.Ps2Add(Limbs.Accumulated, GameMath.Ps2Mul(dir, k)); // 2026-12-14
    }

    // Amedo 2026-09-27
    internal bool SolidForClass(object owner)
    {
        int c = ShapeClass();
        return c == 0 || StateFlagsOf is null || (StateFlagsOf(owner) & (1u << c)) != 0;
    }

    // 2026-12-10
    public float LowestPoint()
    {
        const float Reach = 0.45f;
        if (Limbs.ExitPoint_293B70 is not { } exitPoint) return 0f; // Amedo
        float low = float.PositiveInfinity;
        if (exitPoint(7) is { } left) low = GameMath.Ps2Add(GameMath.Ps2Mul(left.M32, Reach), left.M42);
        if (exitPoint(6) is { } right)
        {
            float height = GameMath.Ps2Add(GameMath.Ps2Mul(right.M32, Reach), right.M42);
            if (height < low) low = height;
        }
        if (exitPoint(5) is { } trail && trail.M42 < low) low = trail.M42;
        if (exitPoint(0) is { } hand && hand.M42 < low) low = hand.M42;
        if (float.IsPositiveInfinity(low)) return 0f; // Amedo
        low = GameMath.Ps2Sub(low, _getMatrix().M42);
        return GameMath.Ps2Sub(low, CenterOffset);
    }

    // 2026-12-08
    private bool Platform_1357C0(out Vector3 plat, out float platTurn)
    {
        plat = Vector3.Zero; // Amedo
        platTurn = 0f; // Amedo
        if ((State70 & 0xF00) != 0x300)
        {
            PlatformTurn = 0f;
            return false;
        }
        if (StandingOn is not { } support || PartMatrix is null || !ReferenceEquals(ModelOf?.Invoke(support), SupportModel)) return false; // Amedo
        var matrix = PartMatrix(support, StandingPart);
        var point = GameMath.Transform_18E4F0(matrix, new Vector4(SupportLocal, 1f));
        var position = SyncedPosition(); // 2026-12-12
        position.Y = GameMath.Ps2Add(position.Y, CenterOffset);
        plat = new Vector3(GameMath.Ps2Sub(point.X, position.X), GameMath.Ps2Sub(point.Y, position.Y), GameMath.Ps2Sub(point.Z, position.Z));
        var turned = GameMath.Mul_18E5A0(SupportInverse, matrix);
        platTurn = GameMath.Ps2Mul(GameMath.CvtSW(-GameMath.Asin16_18B7F8(turned.M13)), AngleToRadians);
        PlatformTurn = platTurn;
        return true;
    }

    // 2026-12-08
    private static bool Rigid(in Matrix4x4 m)
    {
        const float Unit = 0.1f;
        return !(Unit < MathF.Abs(GameMath.Ps2Sub(GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(new Vector3(m.M11, m.M12, m.M13))), 1f))) &&
               !(Unit < MathF.Abs(GameMath.Ps2Sub(GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(new Vector3(m.M21, m.M22, m.M23))), 1f))) &&
               !(Unit < MathF.Abs(GameMath.Ps2Sub(GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(new Vector3(m.M31, m.M32, m.M33))), 1f)));
    }

    // 2026-12-08
    private void AfterSlide_138790(int hit, in Vector3 disp, in Vector3 normal, in Vector3 newPos)
    {
        if (hit == -1)
        {
            MotionFlags &= ~Grounded;
            if (!IsGrounded)
            {
                State70 &= ~0xF00ul;
                StandingOn = null; // Amedo 2026-09-27
                StandingPart = -1;
                SupportModel = null; // 2026-12-04
            }
            return;
        }
        if (hit >= 0 && hit < Collision.Solid_20.Count_1200) // Amedo 2026-12-08
        {
            var rec = Collision.Solid_20.Contacts_0[hit]; // Amedo 2026-12-08
            if ((rec.Kind_10 & ContactKind.Hull) != 0) // 2026-12-08
            {
                StandingOn = rec.Instance_8; // 2026-12-08
                StandingPart = rec.HullIndex_C; // 2026-12-08
                SupportModel = rec.Instance_8 is { } owner ? ModelOf?.Invoke(owner) : null; // Amedo 2026-12-08
                State70 = (State70 & ~0xF00ul) | 0x200;
                if (rec.Instance_8 is { } body && InstanceFlagsOf is { } flagsOf && (flagsOf(body) & 0x4000) != 0 && PartMatrix is { } partOf) // 2026-12-08
                {
                    SupportInverse = partOf(body, rec.HullIndex_C); // 2026-12-08
                    if (Rigid(SupportInverse)) // 2026-12-08
                    {
                        State70 = (State70 & ~0xF00ul) | 0x300;
                        SupportInverse = GameMath.RigidInverse_18E808(SupportInverse); // 2026-12-08
                        var local = GameMath.Transform_18E4F0(SupportInverse, new Vector4(newPos, 1f)); // 2026-12-08
                        SupportLocal = new Vector3(local.X, local.Y, local.Z); // 2026-12-08
                    }
                }
            }
            else
            {
                State70 = (State70 & ~0xF00ul) | 0x100;
                GroundTriangle = Collision.Solid_20.Triangles_A00[hit]; // Amedo 2026-12-08
                StandingOn = null; // Amedo 2026-09-27
                StandingPart = -1;
                SupportModel = null; // 2026-12-04
            }
        }
        GroundNormal = normal;
        if (disp.Y < 0.001f) MotionFlags |= Grounded;
        else MotionFlags &= ~Grounded;
        if (IsGrounded) return;
        State70 &= ~0xF00ul; // 2026-12-04
        StandingOn = null;
        StandingPart = -1;
        SupportModel = null;
    }

    private void FallAndLand()
    {
        if ((MotionFlags & Falling) != 0)
        {
            LandingCheck();
            return;
        }
        if ((MotionFlags & 1) != 0)
        {
            SnapToGround_13D428(); // Amedo
            return;
        }
        float down = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(Velocity.X, 0f), GameMath.Ps2Mul(Velocity.Y, -1f)), GameMath.Ps2Mul(Velocity.Z, 0f)); // 2026-12-14
        if (FallSpeed < down) StartFall(true);
    }

    public Func<bool>? SnapInstanceToGround; // Amedo

    // Amedo
    public void SnapToGround_13D428()
    {
        if (SnapInstanceToGround is not { } snap) return;
        MotionFlags = (MotionFlags & ~Grounded) | (snap() ? Grounded : 0);
    }

    // Amedo 2026-09-27
    public void Launch(Vector3 velocity, bool relative, float gravity, int slot, Matrix4x4? sourceNode = null) // Amedo
    {
        var m = PlaceMatrix(); // 2026-12-14
        var v = velocity;
        if (relative) // 2026-12-14
        {
            var turned = GameMath.Rotate3_18E4B8(m, new Vector4(velocity, 0f));
            v = new Vector3(turned.X, turned.Y, turned.Z);
        }
        var up = new Vector3(m.M21, m.M22, m.M23);
        float vertical = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(v.X, up.X), GameMath.Ps2Mul(v.Y, up.Y)), GameMath.Ps2Mul(v.Z, up.Z)); // 2026-12-14
        if (HasJump) Jump.RequestLaunch(slot, vertical, gravity); // 2026-12-14
        if (HasAir) // 2026-12-14
        {
            var h = GameMath.Ps2Sub(v, GameMath.Ps2Mul(up, vertical));
            if (MathF.Abs(h.X) <= 0.005f && MathF.Abs(h.Y) <= 0.005f && MathF.Abs(h.Z) <= 0.005f)
                Velocity = new Vector3(GameMath.DefaultBoxMin_3234D0.X, GameMath.DefaultBoxMin_3234D0.Y, GameMath.DefaultBoxMin_3234D0.Z);
            else Locomotion.ForceVector(h, h, 0); // Amedo 2026-09-28
        }
        Vehicle?.Push_160168(velocity, relative ? sourceNode ?? m : null); // Amedo
    }

    // Amedo 2026-09-29
    public void Transfer_13BEA0(Matrix4x4 obj)
    {
        var ground = GameMath.TransformVectorThroughLink_1E9A60(new Vector4(GroundPoint, 1f), obj, true); // 2026-12-10
        GroundPoint = new Vector3(ground.X, ground.Y, ground.Z); // 2026-12-10
        var fall = GameMath.TransformVectorThroughLink_1E9A60(new Vector4(FallStart, 1f), obj, true); // 2026-12-10
        FallStart = new Vector3(fall.X, fall.Y, fall.Z); // 2026-12-10
        Override1A0 = GameMath.TransformVector3ThroughLink_1E9A60(Override1A0, 0f, obj, false); // 2026-12-14
        Limbs.Anim?.MoveExitPointsThroughLink_295778(obj); // 2026-12-10
        PrevCenter_280 = Vector3.Transform(PrevCenter_280, obj); // Amedo 2026-11-14
        if (Link is { IsLeader: false } own) // Amedo 2026-10-05
        {
            own.Target1F0 = GameMath.TransformVector3ThroughLink_1E9A60(own.Target1F0, 1f, obj, true); // 2026-12-14
            own.Vec200 = GameMath.TransformVectorThroughLink_1E9A60(own.Vec200, obj, false); // 2026-12-14
        }
        else if (Link is { } lead) lead.Partner1B0 = GameMath.TransformThroughLink_1E99A8(lead.Partner1B0, obj, true); // 2026-12-14
        Vehicle?.Transfer(obj); // Amedo 2026-09-29
        Bones.Transfer_15F500(obj);
        Velocity = GameMath.TransformVector3ThroughLink_1E9A60(Velocity, 0f, obj, false); // 2026-12-14
    }

    // Amedo
    public void ResetFall_13F820()
    {
        MotionFlags &= ~Falling;
        MotionFlagsHigh |= 1u << 24;
        FallStart = new Vector3(0f, -100000f, 0f);
    }

    // Amedo 2026-09-29
    public void Warped_13FAE0()
    {
        MotionFlags &= ~Falling;
        MotionFlagsHigh |= 1u << 24;
        FallStart = new Vector3(0f, -100000f, 0f);
        Bones.Warped_15F398();
    }

    public void StartFall(bool trigger)
    {
        FallStart = Position;
        if (trigger) TriggerSelf(0x21); // 2026-12-04
        MotionFlagsHigh = (MotionFlagsHigh & ~(1u << 14)) | (1u << 13);
        MotionFlags |= Falling;
    }

    private void LandingCheck()
    {
        bool allowed = (State70 & 0x2000) == 0;
        float h = GameMath.Ps2Sub(FallStart.Y, SyncedPosition().Y); // 2026-12-14
        if (allowed)
        {
            if ((MotionFlagsHigh & (1u << 13)) != 0)
            {
                if (10f <= h)
                {
                    TriggerSelf(0x22); // 2026-12-04
                    MotionFlagsHigh = (MotionFlagsHigh | (1u << 14)) & ~(1u << 13);
                    if (Kind != 4) Bones.Look.DeathTimer = 3f; // Amedo
                }
            }
            else if ((MotionFlagsHigh & (1u << 24)) == 0 && 20f <= h) TriggerSelf(0xB); // 2026-12-04
        }
        if (IsGrounded) Land(true);
    }

    private void Land(bool trigger)
    {
        if (MotionState is 13 or 14) MotionWord &= ~0x400;
        if (MotionState is not (6 or 10) && trigger)
        {
            int slot = InAirState ? 0x2A
                : (MotionFlagsHigh & (1u << 14)) != 0 ? 0x29
                : (MotionFlags & Moving) != 0 ? 0x28 : 0x27;
            if (slot == 0x29 && Kind != 4) Bones.Look.DeathTimer = 2f; // Amedo
            TriggerSelf(slot); // 2026-12-04
        }
        MotionFlagsHigh &= ~(1u << 24);
        MotionFlags &= ~Falling;
        State70 &= ~0x2000ul;
    }

    public CharacterPad? Pad;
    public Vector3 CameraRight = Vector3.UnitX, CameraUp = Vector3.UnitY, CameraForward = Vector3.UnitZ;
    public float LookStickX, LookStickY; // Amedo 2026-09-29

    public bool AutomaticInput; // Amedo 2026-09-28
    public Func<Vector3>? AutoDisplacement; // Amedo 2026-09-29
    public Func<Vector4?>? LookTarget; // Amedo 2026-12-14
    public Func<bool>? MotionPaused;

    // 2026-12-14
    public static readonly ButtonBindings Controls_165060 = CharacterControls_165060();

    // 2026-12-14
    private static ButtonBindings ControlsHandler_165138(int axes, int actions)
    {
        var b = new ButtonBindings(axes, actions);
        b.SetDigitalBind_2B3B00(0, 5);
        b.SetDigitalBind_2B3B00(1, 7);
        b.SetDigitalBind_2B3B00(2, 6);
        b.SetDigitalBind_2B3B00(3, 16);
        b.SetDigitalBind_2B3B00(3, 17);
        b.SetDigitalBind_2B3B00(4, 19);
        b.SetDigitalBind_2B3B00(4, 20);
        b.SetDigitalBind_2B3B00(5, 17);
        b.SetDigitalBind_2B3B00(6, 22);
        return b;
    }

    // 2026-12-14
    private static ButtonBindings CharacterControls_165060()
    {
        var b = ControlsHandler_165138(2, 7);
        b.AddAxis_2B3B58(0.3f, 0, 0);
        b.AddAxis_2B3B58(0.3f, 0, 4);
        b.AddAxis_2B3B58(0.3f, 1, 1);
        b.AddAxis_2B3B58(0.3f, 1, 5);
        return b;
    }

    public void ApplyInput(float dt = 0f)
    {
        if (AutomaticInput) // Amedo 2026-09-28
        {
            AutoInput_163168(0f < dt && AutoDisplacement is { } displacement ? displacement() * (1f / dt) : Vector3.Zero); // Amedo 2026-09-29
            return;
        }
        if (Pad is not { } pad) return;
        if (Binding is { } binding) // Amedo 2026-09-29
        {
            VehicleInput_1623E8(pad, binding);
            ReadButtons_163300(pad); // 2026-12-14
            return;
        }
        if (ControlsLocked?.Invoke() == true) return; // 2026-12-14
        float x = Controls_165060.AxisValue_2B32C0(pad, 0), y = Controls_165060.AxisValue_2B32C0(pad, 1); // 2026-12-14
        if (MathF.Abs(x) <= 5e-5f && MathF.Abs(y) <= 5e-5f) Move = Vector3.Zero;
        else
        {
            var m = PlaceMatrix(); // 2026-12-14
            var stick = new Vector3(x, 0f, y); // 2026-12-14
            float len = GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(stick)); // 2026-12-14
            var camera = new Matrix4x4(CameraRight.X, CameraRight.Y, CameraRight.Z, 0f, CameraUp.X, CameraUp.Y, CameraUp.Z, 0f,
                                       CameraForward.X, CameraForward.Y, CameraForward.Z, 0f, 0f, 0f, 0f, 1f); // 2026-12-14
            var r = GameMath.Rotate3_18E4B8(camera, new Vector4(stick, 1f)); // 2026-12-14
            float inv = GameMath.Ps2Div(1f, len); // 2026-12-14
            var t = new Vector3(GameMath.Ps2Mul(r.X, inv), GameMath.Ps2Mul(r.Y, inv), GameMath.Ps2Mul(r.Z, inv)); // 2026-12-14
            var n1 = new Vector3(m.M21, m.M22, m.M23);
            var dir = GameMath.Ps2Mul(GameMath.Ps2Cross(GameMath.Ps2Cross(n1, t), n1), len); // 2026-12-14
            MoveFromDirection_162E38(dir, len); // 2026-12-14
        }
        ReadButtons_163300(pad); // 2026-12-14
    }

    // 2026-12-14
    private void ReadButtons_163300(CharacterPad pad)
    {
        if (ControlsLocked?.Invoke() == true) return;
        float cross = Controls_165060.Pressure_2B3128(pad, 0), circle = Controls_165060.Pressure_2B3128(pad, 2);
        float square = Controls_165060.Pressure_2B3128(pad, 1), left = Controls_165060.Pressure_2B3128(pad, 3);
        float turn = GameMath.Ps2Sub(Controls_165060.Pressure_2B3128(pad, 4), left);
        Cross = (InputDisabled & 0x8) == 0 ? cross : 0f;
        Square = (InputDisabled & 0x10) == 0 ? square : 0f;
        Circle = (InputDisabled & 0x20) == 0 ? circle : 0f;
        RightMinusLeft = (InputDisabled & 0x40) == 0 ? turn : 0f;
    }

    // Amedo 2026-09-29
    private void AutoInput_163168(Vector3 v)
    {
        if (MathF.Abs(v.X) <= 5e-5f && MathF.Abs(v.Y) <= 5e-5f && MathF.Abs(v.Z) <= 5e-5f)
        {
            Move = Vector3.Zero;
            return;
        }
        float share = GameMath.Ps2Div(1f, MaxSpeed_13FDA8()); // 2026-12-14
        var s = new Vector3(GameMath.Ps2Mul(v.X, share), GameMath.Ps2Mul(v.Y, share), GameMath.Ps2Mul(v.Z, share)); // 2026-12-14
        float len = GameMath.Ps2Sqrt(GameMath.Ps2Dot(s, s)); // 2026-12-14
        float inv = GameMath.InvLength_11C030(2.4999998e-09f, s.X, s.Y, s.Z); // 2026-12-14
        MoveFromDirection_162E38(new Vector3(GameMath.Ps2Mul(s.X, inv), GameMath.Ps2Mul(s.Y, inv), GameMath.Ps2Mul(s.Z, inv)), len); // 2026-12-14
    }

    // Amedo 2026-09-29
    private float MaxSpeed_13FDA8()
    {
        if (Vehicle is not null || !HasAir) return 1f; // Amedo 2026-11-19
        return Locomotion.Speed_1602E0(); // Amedo 2026-11-19
    }

    // 2026-12-14
    private void MoveFromDirection_162E38(Vector3 dir, float len)
    {
        var m = PlaceMatrix();
        var delta = TurnToward_162A60(dir, new Vector3(m.M21, m.M22, m.M23), new Vector3(m.M31, m.M32, m.M33));
        GameMath.RotateByQuat_186D98(ref delta, new Vector4(0f, 0f, len, 1f), false);
        var turned = GameMath.Mul_18D558(GameMath.MatrixToQuat_186900(m), delta);
        var moved = GameMath.RotateByQuat_186D98(ref turned, new Vector4(0f, 0f, len, 1f), false);
        var vec = new Vector3(moved.X, moved.Y, moved.Z);
        GiveTurn_162CD0(ref delta, vec);
        Move = vec;
    }

    // 2026-12-14
    private static Quaternion TurnToward_162A60(Vector3 dir, Vector3 up, Vector3 fwd)
    {
        var d = GameMath.Ps2Mul(dir, GameMath.InverseLength(dir));
        var desired = FrameQuaternion(GameMath.Ps2Cross(up, d), up, d);
        var f = GameMath.Ps2Mul(fwd, GameMath.InverseLength(fwd));
        var current = FrameQuaternion(GameMath.Ps2Cross(up, f), up, f);
        float inv = GameMath.QuatInvLength_11C0B8(current, 0f, 1e-10f);
        float neg = -inv;
        var inverse = new Quaternion(GameMath.Ps2Mul(current.X, neg), GameMath.Ps2Mul(current.Y, neg), GameMath.Ps2Mul(current.Z, neg), GameMath.Ps2Mul(current.W, inv));
        return GameMath.Mul_18D558(desired, inverse);
    }

    // 2026-12-14
    private void GiveTurn_162CD0(ref Quaternion delta, Vector3 vec)
    {
        float len = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(vec.X, vec.X), GameMath.Ps2Mul(vec.Y, vec.Y)), GameMath.Ps2Mul(vec.Z, vec.Z)));
        float z = vec.Z, x = vec.X;
        int angle = GameMath.AxisAngle_186B50(ref delta, out var axis);
        int signed = ((angle - 0x8000) & 0xFFFF) - 0x8000;
        float turn = GameMath.Ps2Mul(GameMath.Ps2Mul(GameMath.CvtSW(signed), AngleToRadians), axis.Y < 0f ? -0.31830987f : 0.31830987f);
        if (1f < len)
        {
            z = GameMath.Ps2Div(vec.Z, len);
            x = GameMath.Ps2Div(vec.X, len);
        }
        MoveTurn = (InputDisabled & 1) == 0 ? turn : 0f;
        MoveZ = (InputDisabled & 2) == 0 ? z : 0f;
        MoveX = (InputDisabled & 4) == 0 ? x : 0f;
    }

    private static Quaternion FrameQuaternion(in Vector3 right, in Vector3 up, in Vector3 forward) =>
        GameMath.MatrixToQuat_186900(new Matrix4x4(right.X, right.Y, right.Z, 0f, up.X, up.Y, up.Z, 0f, // Amedo
                                                         forward.X, forward.Y, forward.Z, 0f, 0f, 0f, 0f, 1f));

    public void Trigger(int slot) => _trigger(slot);

    // 2026-12-04
    public void TriggerSelf(int slot) => TriggerBy(slot, this);

    // 2026-12-04
    public void TriggerBy(int slot, CharacterController by)
    {
        if (TriggerFrom is { } from) from(slot, ReferenceEquals(by, this) ? this : by.Self);
        else _trigger(slot);
    }
}
