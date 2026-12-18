using System.Numerics;
using CrashEngine.Runtime.Physics;
using Twinsanity.TwinsanityInterchange.Common.AgentLab;
using CrashEngine.Core;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-27
public sealed partial class AgentLabAgent
{
    private const int WaterSurface = 12;

    private PhysicsController? _physics;
    private Vector3 _sphereCenter;
    private int _groundSurface = -1; // Amedo 2026-09-30
    private int _wetSurface = -1;
    private ref Vector3 _velocity => ref System.Runtime.CompilerServices.Unsafe.As<Vector4, Vector3>(ref _motion.Velocity_20); // 2026-12-15
    private ref Vector3 _prevVelocity => ref System.Runtime.CompilerServices.Unsafe.As<Vector4, Vector3>(ref _motion.StartVelocity_30); // 2026-12-15
    private byte _bump;

    public PhysicsController? Physics => _physics;
    public Vector3 SphereCenter => _sphereCenter;
    public float LogicalRadius => _logicalRadius;
    public int GroundSurface => _groundSurface;
    public Vector3 MotionVelocity => _velocity;

    private (Vector3 Min, Vector3 Max) CommittedBox => InChunk_A0 ? (Cell.BoxMin_40, Cell.BoxMax_50) : WorldBox(); // Amedo

    // Amedo
    private void SetPairType_246480(PhysicsController ctrl, int type)
    {
        ctrl.Owner_94 = this;
        if (type == 0)
        {
            if (ctrl.First_DC != 0xFFFF && ChunkA0 is { } c) c.ChunkRigidBodiesOf_1F1CF0().TakeFirst_252488(ctrl);
            ctrl.Flags &= ~PhysicsController.InPairList;
            ctrl.SetPairTypeBits(0);
            if (!(ctrl.TerrainType < 9)) return;
            ctrl.Body = null;
            if (_contactResponse is null) AgentFlags &= ~0x8000u;
            return;
        }
        var lists = ChunkA0?.ChunkRigidBodiesOf_1F1CF0();
        ctrl.SetPairTypeBits(type);
        if (!(ctrl.PairType < 9))
        {
            if (ctrl.Body is null) RigidTypes(ctrl, ctrl.PairType);
            if (ctrl.First_DC != 0xFFFF) lists?.TakeFirst_252488(ctrl);
            ctrl.Flags &= ~PhysicsController.InPairList;
            return;
        }
        if (!ctrl.Has(PhysicsController.InPairList))
        {
            lists?.PutFirst_252430(ctrl);
            ctrl.Flags |= PhysicsController.InPairList;
        }
        if (!(ctrl.TerrainType < 9)) return;
        if (ctrl.Body is null) return; // 2026-12-13
        ctrl.Body = null;
        if (_contactResponse is null) AgentFlags &= ~0x8000u;
    }

    // Amedo
    private void SetTerrainType_2467E0(PhysicsController ctrl, int type)
    {
        ctrl.Owner_94 = this;
        if (type == 0)
        {
            ctrl.Terrain = null;
            if (ctrl.Second_DE != 0xFF && ChunkA0 is { } c) c.ChunkRigidBodiesOf_1F1CF0().TakeSecond_252610(ctrl);
            ctrl.SetTerrainTypeBits(0);
            if (!(ctrl.PairType < 9)) return;
            ctrl.Body = null;
            if (_contactResponse is null) AgentFlags &= ~0x8000u;
            return;
        }
        ctrl.SetTerrainTypeBits(type);
        if (ctrl.Second_DE == 0xFF) ChunkA0?.ChunkRigidBodiesOf_1F1CF0().PutSecond_2525B8(ctrl);
        if (ctrl.Terrain is null && ctrl.TerrainType < 9) ctrl.Terrain = new TriangleCache();
        if (!(ctrl.TerrainType < 9))
        {
            if (ctrl.Body is null) RigidTypes(ctrl, ctrl.TerrainType);
            return;
        }
        if (!(ctrl.PairType < 9)) return;
        if (ctrl.Body is null) return; // 2026-12-13
        ctrl.Body = null;
        if (_contactResponse is null) AgentFlags &= ~0x8000u;
    }

    // Amedo
    internal void ReleaseRigidBody_23DED8()
    {
        if (_physics is not { } ctrl) return;
        if (ctrl.Lists_D8 is { } lists)
        {
            lists.TakeFirst_252488(ctrl);
            lists.TakeSecond_252610(ctrl);
        }
        if (_contactResponse is null) AgentFlags &= ~0x8000u; // 2026-12-04
        _physics = null;
    }

    // Amedo
    internal void CanChangeChunk_23D060(WorldChunk target)
    {
        if (_physics is { } ctrl) // 2026-12-03
        {
            var to = target.ChunkRigidBodiesOf_1F1CF0();
            var from = ctrl.Lists_D8;
            bool first = from?.TakeFirst_252488(ctrl) ?? false;
            bool second = from?.TakeSecond_252610(ctrl) ?? false;
            if (first) to.PutFirst_252430(ctrl);
            if (second) to.PutSecond_2525B8(ctrl);
        }
        ChangeChunk_23FEB8(target); // 2026-12-03
    }

    // 2026-12-03
    private void ChangeChunk_23FEB8(WorldChunk target)
    {
        if (_trails is null || World.Particles is not { } fx) return;
        foreach (var t in _trails)
            if (t.Handle >= 0) fx.SetEmitterChunk_1B97B0(t.Handle, target.DrawnNow);
    }

    internal bool RigidGate_242C58 => SteppedNow || _attachedTo is not null; // Amedo

    private void RigidTypes(PhysicsController ctrl, int type)
    {
        if (type < 9 || ctrl.Body is not null) return;
        bool sphere = type == 9;
        var body = new RigidBody { IsBox = !sphere };
        if (sphere) body.SetBoxInertia_289630(1f, 1.3f, 1.3f, 1.3f); // Amedo
        body.MoveTo_28CE88(PlaceMatrix_18AFA8()); // 2026-12-13, 2026-12-18
        float mass = _contactResponse is { Count: > 24 } response && 0f < BitConverter.UInt32BitsToSingle(response[24])
            ? BitConverter.UInt32BitsToSingle(response[24])
            : RootController().FloatVar(0); // Amedo
        if (sphere) body.SetBoxInertia_289630(mass, 1f, 1f, 1f);
        body.Bounce = 0.3f;
        body.Grip = 0.8f;
        body.Flags2 |= RigidBody.SyncTransform;
        body.CollisionMask = 0x52030;
        body.SurfaceEvent = SurfaceEvent_28B918; // Amedo 2026-09-30
        if (sphere)
        {
            body.IsEllipsoid = false;
            body.Radius = _logicalRadius;
        }
        else
        {
            body.BuildHulls = BuildHulls;
            body.BoxFloat = () => BoxBuoyancy_28F2A8(body, body.WaterLevel); // Amedo
            body.OwnerBox = () => TreeBox; // Amedo
        }
        ctrl.Flags &= ~(PhysicsController.VerticalGravity | PhysicsController.FullGravity);
        ctrl.Body = body;
        AgentFlags |= 0x8000; // Amedo
    }

    // Amedo
    private void BoxBuoyancy_28F2A8(RigidBody body, float water)
    {
        if (!_hasBox) return;
        var m = PlaceMatrix_18AFA8(); // 2026-12-18
        Span<Vector4> corners = stackalloc Vector4[8]; // 2026-12-14
        CollisionWorld.BoxCorners_1F9B78(new MinMaxBox { Min = new Vector4(_boxMin, 1f), Max = new Vector4(_boxMax, 1f) }, corners, m); // 2026-12-14
        foreach (var at in corners) // 2026-12-14
        {
            var corner = new Vector3(at.X, at.Y, at.Z); // 2026-12-14
            float depth = GameMath.Ps2Sub(water, corner.Y);
            if (!(0.1f < depth)) continue;
            var v = body.PointVelocityAt_289408(corner);
            body.ApplyForceAt(new Vector3(0f, GameMath.Ps2Sub(GameMath.Ps2Mul(GameMath.Ps2Mul(depth, body.Mass), body.Buoyancy), GameMath.Ps2Mul(v.Y, 0.3f)), 0f), corner);
        }
    }

    private List<ConvexHull>? BuildHulls() // Amedo 2026-09-27
    {
        var ogi = CollisionOgi_70; // 2026-12-06
        if (ogi is null || _physics?.Body is not { } body) return null;
        var hulls = new List<ConvexHull>();
        for (int i = 0; i < OgiHulls.Count(ogi); i++) // Amedo
        {
            var m = HullMatrix_1EB268(i, Matrix4x4.Identity); // Amedo 2026-12-07
            var centre = GameMath.Rotate3_18E4B8(m, new Vector4(body.ComOffset, 1f)); // 2026-12-13
            m.M41 = Ps2Sub(m.M41, centre.X); // 2026-12-13
            m.M42 = Ps2Sub(m.M42, centre.Y); // 2026-12-13
            m.M43 = Ps2Sub(m.M43, centre.Z); // 2026-12-13
            var hull = OgiHulls.Fresh(ogi, i); // Amedo
            hull.TransformHull_200248(m); // 2026-12-07
            hulls.Add(hull);
        }
        return hulls;
    }

    private Vector3 BoxExtent
    {
        get
        {
            if (!_hasBox) LoadBox();
            return _hasBox ? Ps2Sub(_boxMax, _boxMin) : Vector3.Zero; // 2026-12-13
        }
    }

    private List<uint>? _contactResponse;

    // Amedo
    private void SetMassAndSize_2462F8(PhysicsController ctrl, RigidBody body, float v)
    {
        float mass = _contactResponse is { Count: > 24 } r && 0f < BitConverter.UInt32BitsToSingle(r[24])
            ? BitConverter.UInt32BitsToSingle(r[24])
            : RootController().FloatVar(0); // Amedo
        int type = ctrl.TerrainType;
        if (type == 9) body.SetBoxInertia_289630(mass, v, v, v);
        else if (type is 10 or 11)
        {
            var extent = BoxExtent;
            body.SetBoxInertia_289630(mass, Ps2Mul(extent.X, v), Ps2Mul(extent.Y, v), Ps2Mul(extent.Z, v)); // 2026-12-13
        }
    }

    // Amedo
    private PhysicsController RigidBody_23DE78() => _physics ??= new PhysicsController();

    private bool _gravity88; // Amedo

    // Amedo
    private void SetRigidBodyGravity_253988(PhysicsController ctrl, float g)
    {
        ctrl.Gravity = g;
        if (g == 0f)
        {
            ClearRigidBodyGravity_253A08(ctrl);
            return;
        }
        ctrl.Flags |= PhysicsController.Gravitates;
        _gravity88 = true;
    }

    // Amedo
    private void ClearRigidBodyGravity_253A08(PhysicsController ctrl)
    {
        ctrl.Flags &= ~PhysicsController.Gravitates;
        _gravity88 = false;
    }

    // 2026-12-13
    private void SetLogicalRadius_2436A8(uint flags, float radius)
    {
        if ((flags & 1) != 0)
        {
            var (bmin, bmax) = CommittedBox;
            float m = Ps2Sub(bmax.X, bmin.X);
            float y = Ps2Sub(bmax.Y, bmin.Y);
            float z = Ps2Sub(bmax.Z, bmin.Z);
            if (m < y) m = y;
            if (m < z) m = z;
            radius = Ps2Mul(m, 0.5f);
        }
        if (!TakesPackets) return; // 2026-12-18
        _logicalRadius = radius;
        if (_physics?.Body is not { IsBox: false } sphere) return;
        sphere.IsEllipsoid = false;
        sphere.Radius = radius;
    }

    // 2026-12-13
    private void DeactivateRigidBody_253830(PhysicsController ctrl)
    {
        if ((ctrl.State & PhysicsController.StateDeactivated) != 0) return;
        ctrl.State |= PhysicsController.StateDeactivated;
        ctrl.Flags &= ~PhysicsController.InPairList;
        ctrl.First_DC = 0xFFFF;
        if (ctrl.Second_DE == 0xFF) return;
        ChunkA0?.ChunkRigidBodiesOf_1F1CF0().TakeSecond_252610(ctrl);
    }

    private void SetCollisions(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        uint f = Arg(5);
        var (bmin, bmax) = CommittedBox;
        var ext = new Vector3(Ps2Sub(bmax.X, bmin.X), Ps2Sub(bmax.Y, bmin.Y), Ps2Sub(bmax.Z, bmin.Z)); // 2026-12-13
        float ratio = F(13);
        if ((f & 0x400) != 0) _logicalRadius = F(6);
        if ((f & 0x08000000) != 0)
        {
            float m = ext.X;
            if (m < ext.Y) m = ext.Y;
            if (m < ext.Z) m = ext.Z;
            _logicalRadius = Ps2Mul(m, 0.5f); // 2026-12-13
        }
        else if ((f & 0x10000000) != 0)
        {
            float half = Ps2Mul(ext.Y, 0.5f); // 2026-12-13
            _logicalRadius = half;
            ratio = Ps2Mul(GameMath.Ps2Max(Ps2Mul(ext.Z, 0.5f), Ps2Mul(ext.X, 0.5f)), Ps2Div(1f, half)); // 2026-12-13
        }

        var ctrl = _physics;
        if ((f & 0x100) != 0)
        {
            if ((f & 0xF) == 0) { if (ctrl is not null) SetPairType_246480(ctrl, 0); } // Amedo
            else if (ctrl is null) // 2026-12-13
            {
                ctrl = new PhysicsController();
                SetPairType_246480(ctrl, (int)(f & 0xF)); // Amedo
            }
        }
        if ((f & 0x200) != 0)
        {
            if ((f & 0xF0) == 0)
            {
                if (ctrl is null) return;
                SetTerrainType_2467E0(ctrl, 0); // Amedo
            }
            else
            {
                ctrl ??= new PhysicsController();
                SetTerrainType_2467E0(ctrl, (int)((f >> 4) & 0xF)); // Amedo
            }
        }
        if (ctrl is null) return;
        _physics = ctrl;

        if ((f & 0x80000000) != 0) ctrl.State |= 0x800000;
        if ((f & 0x800) != 0) SetRigidBodyGravity_253988(ctrl, RootController().FloatValueOf(Arg(15))); // Amedo
        else ClearRigidBodyGravity_253A08(ctrl); // Amedo
        if ((f & 0x1000) != 0) ctrl.Flags |= PhysicsController.Bit55;
        else ctrl.Flags &= ~PhysicsController.Bit55;
        if ((f & 0x100000) != 0) ctrl.Flags |= PhysicsController.Airborne;
        ctrl.SetState(0x4, (f & 0x2000000) != 0);
        ctrl.SetState(0x8, (f & 0x4000000) != 0);
        ctrl.Ratio = ratio;
        ctrl.ParamBC = F(14);
        if ((f & 0x20000000) != 0) ctrl.State |= 0x200000;
        else if ((f & 0x40000000) != 0) ctrl.State |= 0x400000;
        if ((ctrl.Flags & (0xFFUL << 32)) == 0)
        {
            ReleaseRigidBody_23DED8(); // Amedo
            return;
        }
        if ((f & 0x2000) != 0) ctrl.SetDamping_253A88(F(7)); // 2026-12-13
        if ((f & 0x1000000) != 0) ctrl.SetBounce_253AB8(F(8)); // 2026-12-13
        else if (F(8) < 0f) ctrl.State |= 0x2000000;
        if ((f & 0x4000) != 0) ctrl.SetGrip_253AE8(F(9)); // 2026-12-13
        if ((f & 0x8000) != 0) ctrl.SetB4_253A48(F(10)); // 2026-12-13
        else if ((f & 0x400000) != 0) { ctrl.ParamB4 = F(10); ctrl.Flags |= PhysicsController.TiltPowerSet; }
        if ((f & 0x10000) != 0)
        {
            ctrl.SetB8(F(11));
            if (ctrl.Body is { } sized) SetMassAndSize_2462F8(ctrl, sized, F(11)); // Amedo
        }
        else if ((f & 0x200000) != 0) { ctrl.MaxTilt = F(11); ctrl.Flags |= PhysicsController.MaxTiltSet; } // Amedo
        if ((f & 0x800000) != 0) ctrl.SetSpinFriction_253B28(F(12)); // 2026-12-13
        if ((f & 0x80000) != 0) ctrl.Body?.SetCenterOfMass_28B6F0(new Vector3(F(1), F(2), F(3))); // Amedo
        if (ctrl.Body is null) ctrl.Flags = (ctrl.Flags & ~(3UL << 40)) | ((ulong)((f >> 17) & 3) << 40);
        ctrl.Flags &= ~PhysicsController.Bit57;
        ctrl.State |= PhysicsController.StateCounter;
    }

    internal bool SteppedNow => _lastStep == World.NowTicks; // Amedo

    // Amedo 2026-12-10
    internal bool StepsIn(WorldChunk chunk) => ReferenceEquals(Chunk, chunk); // 2026-12-16

    // Amedo
    internal void ClockStopped_22FC58() => _wakeOnce = false;

    // Amedo 2026-09-30
    internal void GatedStep_22F758()
    {
        if (_wobble is { } w && ((WArg(w.Args, 27) >> 15) & 1) != 0) PreWobble();
        if (_physics?.Body is not null) PhysicsPrestep(); // Amedo
    }

    internal void PhysicsPrestep(bool clockRunning = true) // Amedo
    {
        float dt = StepDt;
        if (_physics is { } ctrl)
        {
            if ((ctrl.Flags & (PhysicsController.Damped | PhysicsController.Gravitates | PhysicsController.Launched)) != 0 && (AgentFlags & 0x40) == 0) // Amedo
                StepRigidBody_24B510(ctrl, clockRunning, dt); // Amedo
            var (bmin, bmax) = CommittedBox;
            _sphereCenter = (bmax - bmin) * 0.5f + bmin;
            bool had = (ctrl.Flags & (PhysicsController.TouchedAgent | PhysicsController.TouchedTerrain)) != 0;
            ctrl.State = (ctrl.State & ~PhysicsController.StateHadContact) | (had ? PhysicsController.StateHadContact : 0UL);
            ctrl.State &= ~(PhysicsController.StateFloor | PhysicsController.StateWall);
            ctrl.Flags &= ~(PhysicsController.TouchedAgent | PhysicsController.TouchedTerrain | PhysicsController.TouchedTerrainNow);
            if ((ctrl.Flags & (1UL << 54)) != 0) ReleaseRigidBodyAtRest_23D790(); // Amedo
        }
        if (OwnCharacter is null && _bump > 0) _bump--; // Amedo
    }

    // Amedo
    private void ReleaseRigidBodyAtRest_23D790()
    {
        if (_physics is not { } ctrl || !ctrl.Has(PhysicsController.TouchedTerrain)) return;
        if (GameMath.Ps2Dot(_velocity, _velocity) < 0.001f) ReleaseRigidBody_23DED8(); // 2026-12-18
    }

    // Amedo 2026-09-29
    private void ForceVolumeController_24F340(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        var vars = RootController(); // 2026-12-18
        var force = new Vector4(vars.FloatValueOf(Arg(0)), vars.FloatValueOf(Arg(1)), vars.FloatValueOf(Arg(2)), 1f); // 2026-12-18
        var (min, max) = CommittedBox; // Amedo
        if (World.TriggersIn_1ECFC0(min, max, Chunk).FirstOrDefault() is not { } t) return;
        t.Force = force;
        uint flags = Arg(9);
        if ((flags & 1) != 0) t.ForceOn = true;
        else if ((flags & 2) != 0) t.ForceOn = false;
        Trace($"force volume {t.Name} = {force} ({(t.ForceOn ? "on" : "off")})");
    }

    // Amedo
    private void StepRigidBody_24B510(PhysicsController ctrl, bool clockRunning, float dt)
    {
        _keep88 |= 0x10; // 2026-12-13
        if (ctrl.Body is { } body && (body.Flags & RigidBody.Asleep) == 0)
        {
            if (!clockRunning) return;
            if (_contactResponse is { } r && (WArg(r, 23) & 0x4000) != 0) ForceVolumes_247930();
            if (!ctrl.Has(PhysicsController.Gravitates)) return;
            body.Force = new Vector3(Ps2Add(body.Force.X, 0f), Ps2Add(body.Force.Y, Ps2Mul(-ctrl.Gravity, body.Mass)), Ps2Add(body.Force.Z, 0f)); // 2026-12-13
            return;
        }
        Integrate(ctrl, dt);
    }

    private void Integrate(PhysicsController ctrl, float dt)
    {
        if ((ctrl.Flags & (PhysicsController.VerticalGravity | PhysicsController.FullGravity | PhysicsController.Launched)) == 0) return;
        if ((ctrl.State & PhysicsController.StateCounter) != PhysicsController.StateCounter)
            ctrl.State = (ctrl.State & ~PhysicsController.StateCounter) | (((((ctrl.State >> 11) & 0xF) + 1) & 0xF) << 11);
        if (ctrl.Has(PhysicsController.Bit57) // Amedo 2026-09-30
            && ((ctrl.Flags & (PhysicsController.TouchedAgent | PhysicsController.TouchedTerrain)) != 0
                || Ps2Add(Ps2Add(Ps2Mul(_velocity.X, _velocity.X), Ps2Mul(_velocity.Y, _velocity.Y)), Ps2Mul(_velocity.Z, _velocity.Z)) < 0.001f) // 2026-12-13
            && (ctrl.State & PhysicsController.StateCounter) == PhysicsController.StateCounter)
        {
            ctrl.Flags &= ~(PhysicsController.Launched | PhysicsController.Bit57);
            return;
        }

        // 2026-12-13
        _prevVelocity = _velocity;
        if (!ctrl.Has(PhysicsController.Gravitates)) return;
        _velocity.Y = Ps2Sub(_velocity.Y, Ps2Mul(ctrl.Gravity, dt));
        if (ctrl.Has(PhysicsController.Damped))
        {
            float kept = Ps2Sub(1f, ctrl.Damping);
            _velocity = new Vector3(Ps2Mul(_velocity.X, kept), Ps2Mul(_velocity.Y, kept), Ps2Mul(_velocity.Z, kept));
        }
        if (ctrl.Has(PhysicsController.Gripped) && (ctrl.Flags & (PhysicsController.TouchedAgent | PhysicsController.TouchedTerrain)) != 0 && 0f < ctrl.GripNow)
        {
            if (1f < ctrl.GripNow) ctrl.GripNow = 1f;
            float kept = Ps2Sub(1f, ctrl.GripNow);
            _velocity = new Vector3(Ps2Mul(_velocity.X, kept), Ps2Mul(_velocity.Y, kept), Ps2Mul(_velocity.Z, kept));
        }
        ctrl.GripNow = 0f;

        Vector3 step;
        if ((ctrl.Flags & (PhysicsController.VerticalGravity | PhysicsController.FullGravity)) == PhysicsController.FullGravity || ctrl.Has(PhysicsController.Launched))
        {
            step = new Vector3(Ps2Mul(_velocity.X, dt), Ps2Mul(_velocity.Y, dt), Ps2Mul(_velocity.Z, dt));
            if ((ctrl.Flags & (0xFUL << 36)) != 0) step = HoldRigidBodyMove_2540E8(step);
        }
        else
        {
            step = new Vector3(0f, Ps2Mul(_velocity.Y, dt), 0f);
            if ((ctrl.Flags & (0xFUL << 36)) != 0)
            {
                float length = Ps2Sqrt(Ps2Mul(step.Y, step.Y));
                if (_logicalRadius < length) step = new Vector3(ctrl.GripNow, Ps2Mul(step.Y, Ps2Div(_logicalRadius, length)), ctrl.GripNow);
            }
        }
        MoveBy(step);
    }

    internal void TerrainPass(CollisionWorld? chunkWorld, float dt)
    {
        if (_physics is not { Terrain: { } cache } ctrl) return;
        var (min, max) = TreeBox; // 2026-12-15
        cache.Refresh(chunkWorld, min, max);
        if ((ctrl.Flags & PhysicsController.Inactive) != 0) return;
        var world = chunkWorld ?? cache.World; // Amedo 2026-12-12
        int type = ctrl.TerrainType;
        bool hit;
        if (type == 6) hit = SlideAgainstWorld_248E88(ctrl, cache, _sphereCenter, _logicalRadius); // 2026-12-10
        else if (type == 5) hit = SphereOnTerrain(ctrl, cache, world, dt, new Vector3(GameMath.Ps2Mul(_logicalRadius, ctrl.Ratio), _logicalRadius, GameMath.Ps2Mul(_logicalRadius, ctrl.Ratio))); // 2026-12-07
        else hit = SphereOnTerrain(ctrl, cache, world, dt);
        if (hit) ctrl.Flags |= PhysicsController.TouchedTerrainNow | PhysicsController.TouchedTerrain;
    }

    // 2026-12-10
    private bool SlideAgainstWorld_248E88(PhysicsController ctrl, TriangleCache cache, Vector3 sphere, float radius)
    {
        var start = sphere;
        var center = sphere;
        var before = _velocity;
        bool touched = false;
        foreach (var tri in cache.Triangles)
        {
            if (!CollisionWorld.SphereTouchesTriangle_27F980(radius, tri, center, out var pushed)) continue;
            touched = true;
            float slideX = GameMath.Ps2Mul(GameMath.Ps2Sub(center.X, pushed.X), ctrl.Grip);
            float slideY = GameMath.Ps2Mul(GameMath.Ps2Sub(center.Y, pushed.Y), ctrl.Grip);
            float slideZ = GameMath.Ps2Mul(GameMath.Ps2Sub(center.Z, pushed.Z), ctrl.Grip);
            center = new Vector3(GameMath.Ps2Sub(center.X, slideX), GameMath.Ps2Sub(center.Y, slideY), GameMath.Ps2Sub(center.Z, slideZ));
        }
        if (!touched) return false;
        center = new Vector3(GameMath.Ps2Sub(center.X, start.X), GameMath.Ps2Sub(center.Y, start.Y), GameMath.Ps2Sub(center.Z, start.Z));
        MoveBy(center);
        float acrossX = GameMath.Ps2Sub(before.X, _velocity.X);
        float acrossZ = GameMath.Ps2Sub(before.Z, _velocity.Z);
        Impact_23D6A8(GameMath.Ps2Mul(GameMath.Ps2Add(GameMath.Ps2Mul(acrossX, acrossX), GameMath.Ps2Mul(acrossZ, acrossZ)), 25f));
        return true;
    }

    private bool SphereOnTerrain(PhysicsController ctrl, TriangleCache cache, CollisionWorld? world, float dt, Vector3? ellipsoid = null)
    {
        var start = _sphereCenter;
        var cur = start;
        float r = _logicalRadius;
        float bestY = -10000f;
        int surface = 0xFFFF;
        bool solid = false, wet = false;
        var before = _velocity; // 2026-12-13
        foreach (var tri in cache.Triangles)
        {
            var n = CollisionWorld.TriangleNormal_13E588(tri); // 2026-12-07
            if (!ctrl.Has(PhysicsController.Airborne) && 0f > Ps2Dot(new Vector3(n.X, n.Y, n.Z), before)) continue; // 2026-12-13
            Vector3 pushed;
            if (ellipsoid is { } radii ? !CollisionWorld.EllipsoidTouchesTriangle_280258(radii.X, radii.Y, radii.Z, tri, Matrix4x4.CreateTranslation(cur), out pushed) // 2026-12-07
                                       : !CollisionWorld.SphereTouchesTriangle_27F980(r, tri, cur, out pushed)) continue;
            var s = world!.SurfaceAt(tri.Surface);
            if (((s.Mask >> 6) & 1) == 0)
            {
                TouchWater(world, tri, pushed);
                wet = true;
                continue;
            }
            solid = true;
            float backY = Ps2Sub(cur.Y, pushed.Y); // 2026-12-13
            cur = pushed;
            if (bestY < backY) { surface = s.Id; bestY = backY; }
            if (ctrl.Has(PhysicsController.Gripped))
            {
                float g = Ps2Mul(ctrl.Grip, s.Grip); // 2026-12-13
                if (ctrl.GripNow < g) ctrl.GripNow = g;
            }
        }

        if (solid)
        {
            _groundSurface = surface;
            if (surface != 0xFFFF && world!.SurfaceAt(surface) is { Event: true } hitSurface) // Amedo 2026-11-27
            {
                ctrl.State |= PhysicsController.StateSurfaceEvent;
                SurfaceContact_vt4C(hitSurface, this);
            }
            var move = Ps2Mul(Ps2Sub(cur, start), 0.99f); // 2026-12-13
            MoveBy(move); // 2026-12-13
            Landing(ctrl, move, dt);
        }
        else if (ctrl.Has(PhysicsController.Airborne)) ctrl.AirTime = Ps2Add(ctrl.AirTime, dt); // 2026-12-13
        if (!wet) _wetSurface = -1;
        return solid;
    }

    private Vector3 _waterPoint;
    private uint _splashTime150; // 2026-12-14

    public bool InWater => _wetSurface != -1;

    internal void LeftWater_134() => _wetSurface = -1; // Amedo 2026-12-14

    internal void TouchWater(CollisionWorld world, CollisionWorld.Triangle tri, Vector3 pos) // Amedo 2026-09-27
    {
        var s = world.SurfaceAt(tri.Surface);
        if (s.Id != WaterSurface) return;
        var plane = HullQueries.PlaneFrom3_18D0A0(tri.A, tri.B, tri.C); // 2026-12-07
        var n = new Vector3(plane.X, plane.Y, plane.Z);
        _waterPoint = pos;
        GameMath.ProjectOntoPlaneInPlace_18D490(plane, ref _waterPoint);
        if (_wetSurface != WaterSurface) WaterEnter_22EF18(s); // Amedo
        else WaterStay_22F220(s, n);
        _wetSurface = WaterSurface;
        if (_physics is { } ctrl && (ctrl.State & WaterHurtsState) != 0) // Amedo
            SurfaceContact_vt4C(new CollisionWorld.Surface(0u, 0f, WaterSurface, HitSource: _waterPoint, HitKind: 0u, HitAmount: 1), this);
    }

    private const ulong WaterHurtsState = 0x2000000; // Amedo

    // Amedo
    private Vector3 WaterVelocity => ControllerType == 12 && OwnCharacter is { } c ? c.Velocity : _physics?.Body is { } body ? body.Velocity : _velocity;

    // 2026-12-14
    private float SecondsSinceSplash() =>
        GameMath.Ps2Mul(GameMath.CvtSW((int)(ContextClock_197618().Time_04 - _splashTime150)), World.Clocks.SecondsPerClockUnit_3097E0);

    // 2026-12-14
    private void WaterEnter_22EF18(CollisionWorld.Surface s)
    {
        var v = WaterVelocity;
        var at = new Vector3(GameMath.Ps2Add(GameMath.Ps2Mul(v.X, 0.12f), _waterPoint.X), _waterPoint.Y,
            GameMath.Ps2Add(GameMath.Ps2Mul(v.Z, 0.12f), _waterPoint.Z));
        if (0.5f < SecondsSinceSplash())
        {
            Trace($"water enter splash at {at}");
            SurfaceParticles_21A5B0(s, at);
            SurfaceSound_2248C8(s, at);
            _splashTime150 = ContextClock_197618().Time_04;
        }
        if (_physics?.Body is not { } body || !(v.Y < 0f)) return;
        float spin = GameMath.Ps2Sub(MathF.Abs(body.Spin.Y), 9f);
        if (!(0f < spin)) return;
        var position = body.Position;
        body.SetPosition_2914B0(new Vector3(position.X, GameMath.Ps2Add(GameMath.Ps2Sub(at.Y, position.Y), position.Y), position.Z));
        float across = GameMath.Ps2Div(GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(v.X, v.X), GameMath.Ps2Mul(v.Z, v.Z))), -v.Y);
        float bounce = GameMath.Ps2Add(GameMath.Ps2Mul(spin, 0.01f), 0.05f);
        if (across < (body.IsBox ? 3.5f : 2.5f)) bounce = 0f;
        else bounce = GameMath.Ps2Add(bounce, GameMath.Ps2Mul(across, 3f));
        if (0.87f < bounce) bounce = 0.87f;
        Trace($"rigid body skims the water (spin {body.Spin.Y:0.##}, bounce {bounce:0.###})");
        v.Y = GameMath.Ps2Mul(v.Y, -bounce);
        body.SetVelocity_2915D0(v);
    }

    // 2026-12-14
    private void WaterStay_22F220(CollisionWorld.Surface s, Vector3 normal)
    {
        var v = WaterVelocity;
        float speed = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(v.X, v.X), GameMath.Ps2Mul(v.Y, v.Y)), GameMath.Ps2Mul(v.Z, v.Z));
        float chance = GameMath.Ps2Add(GameMath.Ps2Mul(speed, 0.001f), 0.01f);
        if (0.5f < chance) chance = 0.5f;
        var at = new Vector3(GameMath.Ps2Add(GameMath.Ps2Mul(v.X, 0.14f), _waterPoint.X), _waterPoint.Y,
            GameMath.Ps2Add(GameMath.Ps2Mul(v.Z, 0.14f), _waterPoint.Z));
        ScatterDecal_2231B0(at, chance); // 2026-12-18
        if (ControllerType == 12) return;
        if (!(4f < speed) || !(0.5f < SecondsSinceSplash())) return;
        SurfaceSound_2248C8(s, at);
        _splashTime150 = ContextClock_197618().Time_04;
        float dot = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(v.X, normal.X), GameMath.Ps2Mul(v.Y, normal.Y)), GameMath.Ps2Mul(v.Z, normal.Z));
        if (36f < dot) SurfaceParticles_21A5B0(s, at);
    }

    // Amedo
    private void SurfaceParticles_21A5B0(CollisionWorld.Surface s, Vector3 at)
    {
        ushort pid = s.GetSurfaceParticle_281908(0); // 2026-12-08
        var dir = new Vector4(0.9f, 0f, 0f, 1f); // 2026-12-03
        for (int i = 0; i < 6; i++)
        {
            ScatterDecalBody(at); // 2026-12-18
            if (pid == 0xFFFF) continue; // 2026-12-03
            World.Particles?.Spawn(pid, 1, true, RootPoint(new Vector3(at.X + dir.X, at.Y + dir.Y - 0.2f, at.Z + dir.Z)), Chunk.DrawnNow); // 2026-12-03
            dir = GameMath.RotateAxis_18DE00(dir, new Vector4(0f, 1f, 0f, 1f), GameMath.FromValue_11BFA0(60f, 1), true); // 2026-12-03
        }
    }

    // Amedo
    private void SurfaceSound_2248C8(CollisionWorld.Surface s, Vector3 at)
    {
        float volume = -1f; // 2026-12-08
        ushort id = s.GetSurfaceSound_2819C8(0, ref volume); // 2026-12-08
        if (id != 0xFFFF) World.Sounds?.PlayAt(id, SoundPlaceAt(at), volume, -1f, $"{Entity.Name} water (0x2248C8)", SoundAlive); // 2026-12-11
    }

    // 2026-12-18
    private void ScatterDecal_2231B0(Vector3 at, float chance)
    {
        if (!(World.Rng.GetRandFloat_18C0B8() <= chance)) return;
        ScatterDecalBody(at);
    }

    // Amedo 2026-12-18: ScatterDecal's body (SpawnSurfaceImpactParticles 0x21A5B0 has it inline, without the chance)
    private void ScatterDecalBody(Vector3 at)
    {
        var j = World.Rng.JitterVector_23C848(Vector3.Zero, 0.4f, 0f, 1f, 1f); // Amedo
        float x = j.X, y = j.Y, z = j.Z;
        Ripple_1AE158(Matrix4x4.CreateTranslation(at + new Vector3(x, y, z)));
    }

    // Amedo 2026-10-05
    private void Impact_23D6A8(float f)
    {
        if (6.4e-11f < f) { if (_bump < 0xFC) _bump += 4; }
        else if (1.6e-11f < f) { if (_bump < 0xFD) _bump += 3; }
        else if (4e-12f < f) { if (_bump < 0xFE) _bump += 2; }
        else if (1e-12f < f && _bump < 0xFF) _bump += 1;
    }

    internal float Impact_229220 => TakesPackets ? GameMath.Ps2Mul(_bump, BitConverter.Int32BitsToSingle(0x3B808081)) : 0f; // 2026-12-17

    private void ClearImpact_2530D0() => _bump = 0; // Amedo

    internal void SetBump_154(byte value) => _bump = value; // Amedo

    // 2026-12-13
    private void GroundTrack(PhysicsController ctrl, float dt)
    {
        if ((ctrl.Flags & (PhysicsController.TouchedAgent | PhysicsController.TouchedTerrain)) == 0 && !(0.2f >= ctrl.AirTime))
        {
            float t = Ps2Mul(ctrl.Has(PhysicsController.TiltPowerSet) ? Ps2Mul(ctrl.ParamB4, 1.5f) : 21f, dt);
            var g = ctrl.GroundNormal;
            var relaxed = new Vector3(Ps2Add(g.X, Ps2Mul(-g.X, t)), Ps2Add(g.Y, Ps2Mul(Ps2Sub(1f, g.Y), t)), Ps2Add(g.Z, Ps2Mul(Ps2Sub(0f, g.Z), t)));
            ctrl.GroundNormal = Ps2Mul(relaxed, InverseLength(relaxed));
        }
        var n = ctrl.GroundNormal;
        var place = Place; // 2026-12-15
        place.RotateAndTranslate_18AFA8(); // 2026-12-15
        var m = place.Matrix; // 2026-12-15
        var forward = -Ps2Cross(n, new Vector3(m.M11, m.M12, m.M13));
        var side = Ps2Cross(n, forward);
        SetLocalRotation(MatrixToQuat_186900(new Matrix4x4(side.X, side.Y, side.Z, 1f,
                                                           n.X, n.Y, n.Z, 1f,
                                                           forward.X, forward.Y, forward.Z, 1f,
                                                           0f, 0f, 0f, 1f)));
        MoveBy(Ps2Mul(n, -0.07f));
    }

    private void Landing(PhysicsController ctrl, Vector3 push, float dt)
    {
        bool airborne = ctrl.Has(PhysicsController.Airborne);
        // 2026-12-13
        if (!airborne && Ps2Dot(_velocity, push) >= 0f) return;
        push = Ps2Mul(push, InverseLength(push));
        float along = Ps2Dot(_velocity, push);
        if (along != 0f) _velocity = Ps2Sub(_velocity, Ps2Mul(push, along));
        float bump = Ps2Mul(Ps2Sub(1f, Ps2Dot(push, _velocity)), Ps2Mul(Ps2Add(Ps2Mul(push.X, push.X), Ps2Mul(push.Z, push.Z)), 0.3f));
        Impact_23D6A8(bump);
        if (ctrl.Has(PhysicsController.Gripped) && ctrl.GripNow == 0f) ctrl.GripNow = 0.8f;
        if (0.7f < push.Y) ctrl.State |= PhysicsController.StateFloor;
        else if (MathF.Abs(push.Y) < 0.3f) ctrl.State |= PhysicsController.StateWall;
        if (ctrl.Has(PhysicsController.MaxTiltSet) && push.Y < ctrl.MaxTilt) _velocity.Y = 0f;

        var n = ctrl.GroundNormal;
        if (airborne)
        {
            float t = Ps2Mul(dt, ctrl.Has(PhysicsController.TiltPowerSet) ? ctrl.ParamB4 : 6f); // 2026-12-13
            if (1f < t) t = 1f;
            n = Ps2Add(n, Ps2Mul(Ps2Sub(push, n), t)); // 2026-12-13
        }
        else if ((ctrl.State & PhysicsController.StateSmoothNormal) != 0) n = Ps2Add(n, Ps2Mul(Ps2Sub(push, n), Ps2Mul(dt, 5f))); // 2026-12-13
        else n = push;
        ctrl.GroundNormal = Ps2Mul(n, InverseLength(n)); // 2026-12-13
        if (airborne && !(ctrl.Has(PhysicsController.MaxTiltSet) && ctrl.GroundNormal.Y < ctrl.MaxTilt)) ctrl.AirTime = 0f;
    }

    private void StartContactRigid(List<uint> r, int mode) // Amedo 2026-09-27
    {
        uint Arg(int i) => i < r.Count ? r[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        if (Tracing) Trace($"contact rigid mode {mode} mass {FloatVar(0)} [{string.Join(",", r.Select(x => x.ToString("X")))}]");
        ReleaseRigidBody_23DED8(); // Amedo
        var ctrl = new PhysicsController();
        _physics = ctrl;
        int type = mode == 2 ? 9 : 10;
        SetPairType_246480(ctrl, type); // Amedo
        var body = ctrl.Body!;
        if (mode == 2 || (Arg(23) & 8) == 0) SetTerrainType_2467E0(ctrl, type); // Amedo
        else
        {
            StopRigidBodyCollisions_253CA0(ctrl); // Amedo
            body.Flags2 |= RigidBody.NoTerrain;
        }
        if (mode == 1) ctrl.SetDamping_253A88(F(0)); // 2026-12-13
        float mass = RootController().FloatVar(0); // Amedo
        if (mode == 2) body.SetBoxInertia_289630(mass, 1f, 1f, 1f);
        else { var size = BoxExtent; body.SetBoxInertia_289630(mass, size.X, size.Y, size.Z); }
        if (F(0) != 0f) ctrl.SetDamping_253A88(F(0)); // 2026-12-13
        if (F(3) != 0f) SetRigidBodyGravity_253988(ctrl, F(3)); // Amedo
        if (F(2) != 0f)
        {
            ctrl.SetB8(F(2));
            SetMassAndSize_2462F8(ctrl, body, F(2)); // Amedo 2026-11-13
        }
        if (F(4) != 0f) ctrl.SetGrip_253AE8(F(4)); // 2026-12-13
        if (F(6) != 0f) ctrl.SetB4_253A48(F(6)); // 2026-12-13
        if (F(5) != 0f) ctrl.SetSpinFriction_253B28(F(5)); // 2026-12-13
        if (F(7) != 0f) ctrl.SetBounce_253AB8(F(7)); // 2026-12-13
        uint flags = Arg(23);
        if ((Arg(27) & 0x100) != 0) body.SetCenterOfMass_28B6F0(new Vector3(F(12), F(13), F(14))); // Amedo
        body.ContactScale = F(17); // 2026-12-13
        body.Substeps = (int)((flags >> 11) & 7);
        float buoyancy = (flags & 0x80000) != 0 ? F(9) : -1f;
        if (0f < buoyancy) body.Buoyancy = buoyancy;
        if ((flags & 0x10000) != 0) body.Flags |= 0x20;
        if ((flags & 0x20000) != 0) body.Flags |= 0x40;
        if ((flags & 0x3C0) != 0) // Amedo 2026-09-29
        {
            body.UpdateDerived();
            var c = body.Constraint_220; // 2026-12-13
            var place = Place; // 2026-12-13
            place.RotateAndTranslate_18AFA8(); // 2026-12-13
            var v = Rotate3_18E4B8(place.Matrix, new Vector4(F(19), F(20), F(21), F(22))); // 2026-12-13
            switch ((flags >> 6) & 0xF)
            {
                case 1: c.FixHere_291108(); break; // 2026-12-13
                case 2: c.KeepOnLine_291148(v); break; // 2026-12-13
                case 3: c.KeepOnPlaneThrough_2911E0(v); break; // 2026-12-13
            }
        }
        if ((flags & 7) == 7) body.Flags2 |= RigidBody.PositionOnly;
        else if ((flags & 7) != 0) // Amedo 2026-09-29
        {
            body.UpdateDerived();
            var c = body.Constraint_220; // 2026-12-13
            if ((flags & 1) != 0) c.SetLocalHinge_291068(new Vector4(1f, 0f, 0f, 1f)); // 2026-12-13
            if ((flags & 2) != 0) c.SetLocalHinge_291068(new Vector4(0f, 1f, 0f, 1f)); // 2026-12-13
            if ((flags & 4) != 0) c.SetLocalHinge_291068(new Vector4(0f, 0f, 1f, 1f)); // 2026-12-13
            if ((flags & 0x40000) != 0) c.SetRotationLimit_2910B8(F(25)); // 2026-12-13
        }
        if ((flags & 8) != 0) { StopRigidBodyCollisions_253CA0(ctrl); body.Flags2 |= RigidBody.NoTerrain; } // 2026-12-13
        if (mode != 1) _bump = 0; // 2026-12-13
    }

    // Amedo
    private void StopRigidBodyCollisions_253CA0(PhysicsController ctrl)
    {
        ctrl.Terrain = null;
        if (ctrl.Second_DE != 0xFF && ChunkA0 is { } c) c.ChunkRigidBodiesOf_1F1CF0().TakeSecond_252610(ctrl); // Amedo
        ctrl.Flags &= ~(0xFUL << 36);
    }

    private void UpdateContactRigid(WobbleState w, TimeClock clock) // Amedo 2026-09-27
    {
        if (_physics?.Body is not { } body) return;
        var r = w.Args;
        uint flags = r.Count > 23 ? r[23] : 0u;
        if (((flags >> 15) & 1) == 0 && (body.Flags & RigidBody.Asleep) == 0 && (w.Sprung_108 || body.Touching)) // 2026-12-14
        {
            var here = SyncedPlacePosition(); // 2026-12-14
            var player = World.Player is { } p ? p.SyncedPlacePosition() : here; // 2026-12-14
            var away = Ps2Sub(here, player); // 2026-12-13
            if (w.SettleDistance2 < Ps2Add(Ps2Add(Ps2Mul(away.X, away.X), Ps2Mul(away.Y, away.Y)), Ps2Mul(away.Z, away.Z)) && 1.5f < Ps2Mul(GameMath.CvtSW((int)(clock.Time_04 - w.Start_10C)), World.Clocks.SecondsPerClockUnit_3097E0)) // 2026-12-18: the context clock (0x2390D0)
            {
                var v = body.PrevVelocity;
                var s = body.Spin;
                if (Ps2Add(Ps2Add(Ps2Mul(v.X, v.X), Ps2Mul(v.Y, v.Y)), Ps2Mul(v.Z, v.Z)) < 0.4f && Ps2Add(Ps2Add(Ps2Mul(s.X, s.X), Ps2Mul(s.Y, s.Y)), Ps2Mul(s.Z, s.Z)) < 0.4f) // 2026-12-13
                {
                    if (48 < ++w.Settle)
                    {
                        if (((WArg(r, 26) >> 14) & 1) != 0)
                        {
                            if (_springRest_88) // 2026-12-14
                            {
                                if (_storedSpace is { } place) { SetLocalPosition(new Vector4(place.Translation, place.M44)); SetLocalRotation(_storedSpaceQuat); } // Amedo
                            }
                            else
                            {
                                if (w.HasRestPose) SetLocalPosition(w.RestPose); // Amedo
                                SetLocalRotation(w.RestQuat);
                            }
                        }
                        w.Settle = 0;
                        StopSound_23D4D8(); // 2026-12-03
                        _springRest_88 = false; // Amedo
                        body.Sleep_291280(); // 2026-12-13
                        return;
                    }
                }
                else w.Settle = 0;
            }
        }
        _prevVelocity = _velocity;
        _velocity = body.Velocity;
        if (r.Count > 18 && 0f < BitConverter.UInt32BitsToSingle(r[18])) TurnToFocus_239C00(body, BitConverter.UInt32BitsToSingle(r[18])); // Amedo
        if (w.Mode == 1) SpringCorners_2396DC(w, body); // Amedo
        else if (_launched) Projectile_23B3E0(w); // Amedo 2026-09-30
        int axis = (int)((flags >> 4) & 3);
        if (axis != 0) SlowBodyAlongAxis_2401B8(body, axis, WFloat(r, 1)); // 2026-12-13
    }

    // Amedo
    private void TurnToFocus_239C00(RigidBody body, float k)
    {
        Vector3 target;
        if (_hasFocusObject)
        {
            if (FocusObject is not { } focus) return;
            var place = focus.Place; // 2026-12-13
            place.SyncPosition();
            target = new Vector3(place.Position.X, place.Position.Y, place.Position.Z);
        }
        else if (_hasFocusPosition) target = _focusPosition;
        else return;
        // 2026-12-13
        var d = Ps2Sub(target, body.Position);
        var m = PlaceMatrix_18AFA8(); // 2026-12-18
        body.Torque = Ps2Add(body.Torque, Ps2Mul(Ps2Cross(d, new Vector3(m.M31, m.M32, m.M33)), k));
    }

    // 2026-12-13
    private void SlowBodyAlongAxis_2401B8(RigidBody body, int axis, float amount)
    {
        switch (axis)
        {
            case 0:
            case 1: SlowAlongX_2916E0(body, amount, amount); break;
            case 2: SlowAlongY_291778(body, amount, amount); break;
            case 3: SlowAlongZ_291810(body, amount, amount); break;
        }
    }

    // 2026-12-13
    private void SlowAlongX_2916E0(RigidBody body, float amount, float times)
    {
        float keep = SlowKeep(amount, times);
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        var m = place.Matrix;
        SlowAlong(body, new Vector3(m.M11, m.M12, m.M13), keep);
    }

    // 2026-12-13
    private void SlowAlongY_291778(RigidBody body, float amount, float times)
    {
        float keep = SlowKeep(amount, times);
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        var m = place.Matrix;
        SlowAlong(body, new Vector3(m.M21, m.M22, m.M23), keep);
    }

    // 2026-12-13
    private void SlowAlongZ_291810(RigidBody body, float amount, float times)
    {
        float keep = SlowKeep(amount, times);
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        var m = place.Matrix;
        SlowAlong(body, new Vector3(m.M31, m.M32, m.M33), keep);
    }

    // 2026-12-13
    private static float SlowKeep(float amount, float times)
    {
        float keep = Ps2Sub(1f, Ps2Mul(Ps2Mul(amount, times), 60f));
        return keep < 0f ? 0f : keep;
    }

    // 2026-12-13
    private static void SlowAlong(RigidBody body, in Vector3 axis, float keep)
    {
        GameMath.RemoveAlong_18DB80(ref body.Momentum, axis, keep, true);
        body.Flags |= RigidBody.MomentumDirty;
    }

    private RigidBody? SteppedBody => _physics?.Body ?? OwnCharacter?.Body5 ?? Pickup?.Body; // Amedo 2026-09-29, 2026-12-15

    internal bool BodyAwake => SteppedBody is { } b && (b.Flags & RigidBody.Asleep) == 0 && !_destroyed;
    internal RigidBody? PhysicsBody_290170 => SteppedBody; // Amedo

    internal RigidBody? Component5 => _destroyed ? null : SteppedBody; // Amedo 2026-09-30

    // Amedo
    private void SetBodyMaskFlags_10D2C8(uint fields)
    {
        if (Component5 is not { } body) return;
        static uint Field(uint mask, uint mode, uint bit) => (mode & 3) switch { 1 => mask | bit, 2 => mask & ~bit, _ => mask };
        uint m = body.CollisionMask;
        m = Field(m, fields, 0x2000);
        m = Field(m, fields >> 2, 0x8000);
        m = Field(m, fields >> 4, 0x10000);
        m = Field(m, fields >> 6, 0x1000);
        body.CollisionMask = m | 0x30;
    }

    // Amedo 2026-09-30
    internal void Touched_22FC98(float strength, object sender) // Amedo 2026-10-06
    {
        if (_contactResponse is { } args)
        {
            if (_wobble is null || !ReferenceEquals(_wobble.Args, args))
            {
                if (((WArg(args, 27) >> 14) & 1) != 0) FollowMotionBlock_23DB78(args, ContextClock_197618()); // 2026-12-18
            }
            else if (_physics?.Body is not null) Wake_291308();
            ContactReply_23B5A0(args, sender);
        }
        if (!(0f < strength) || _physics is null) return; // Amedo 2026-10-05
        var mine = SyncedPlacePosition(); // 2026-12-13
        var from = sender switch { AgentLabAgent a => a.SyncedPlacePosition(), DynamicSceneryInstance scenery => SyncedPosition(scenery.Place), _ => mine }; // 2026-12-13
        var d = Ps2Sub(mine, from); // 2026-12-13
        float s = Ps2Div(Ps2Mul(strength, 4f), Ps2Add(Ps2Add(Ps2Add(Ps2Mul(d.X, d.X), Ps2Mul(d.Y, d.Y)), Ps2Mul(d.Z, d.Z)), 4f)); // 2026-12-13
        d = Ps2Mul(d, GameMath.InverseLength(d)); // 2026-12-13
        Knock_24BC60(Ps2Mul(d, s), from); // 2026-12-13
    }

    // Amedo 2026-10-06
    private void ApplyImpulse_244FC8(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        uint w = Arg(0);
        int sel = (int)(w & 0xFF);
        var target = sel != 0xFF ? (sel >= 0xDF ? CodeObject(sel) : null) : (w & 0x400) != 0 ? Requester : this;
        if (target is null || target._destroyed) return;
        if ((w & 0x1000) != 0)
        {
            var impulse = TurnedByPlace(new Vector4(F(1), F(2), F(3), F(4))); // 2026-12-13
            target.ActivateResponse_23D648();
            if (target._physics is not null) target.Knock_24BC60(impulse, target.SyncedPlacePosition()); // 2026-12-13
            else target.Component5?.ApplyImpulse_289CC0(impulse, Vector3.Zero);
            Trace($"ApplyImpulse {impulse} -> {target.Entity.Name}");
        }
        else if ((w & 0x800) != 0 && target.Component5 is { } body)
        {
            body.AngularMomentum = Ps2Add(body.AngularMomentum, new Vector3(F(5), F(6), F(7))); // 2026-12-13
            body.Flags |= RigidBody.MomentumDirty;
        }
    }

    // Amedo 2026-10-06
    private void PushStandingOn_123668(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        if (OwnCharacter?.StandingOn is not AgentLabAgent target || target._destroyed || target._physics is null) return;
        target.ActivateResponse_23D648();
        var impulse = TurnedByPlace(new Vector4(F(1), F(2), F(3), F(4))); // 2026-12-13
        target.Knock_24BC60(impulse, target._sphereCenter);
        Trace($"push standing-on {target.Entity.Name} {impulse}");
    }

    // Amedo 2026-10-06
    private void ActivateResponse_23D648()
    {
        if (_contactResponse is not { } args || (_wobble is not null && ReferenceEquals(_wobble.Args, args))) return;
        FollowMotionBlock_23DB78(args, ContextClock_197618()); // 2026-12-18
    }

    // Amedo 2026-10-05
    // 2026-12-13
    private Vector3 ToPlaceSpace(Vector3 point)
    {
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        return Transform3(RigidInverse_18E808(place.Matrix), point);
    }

    private void Knock_24BC60(Vector3 impulse, Vector3 from)
    {
        if (_physics is not { } ctrl) return;
        switch (ctrl.PairType)
        {
            case >= 1 and <= 5:
            case 8:
                _velocity = Ps2Add(_velocity, impulse); // 2026-12-13
                break;
            case >= 9 and <= 11:
                if (ctrl.Body is { } body) body.ApplyImpulse_289CC0(impulse, ToPlaceSpace(from)); // 2026-12-13
                break;
        }
    }

    // Amedo 2026-10-05
    internal void LaunchPhysics_22ECB0(Vector3 v, float gravity)
    {
        float g = 0f <= gravity ? gravity : 30f;
        if (_physics is not { } ctrl)
        {
            ctrl = new PhysicsController();
            _physics = ctrl;
            SetRigidBodyGravity_253988(ctrl, g); // Amedo
            SetPairType_246480(ctrl, 1); // Amedo
            SetTerrainType_2467E0(ctrl, 1); // Amedo
            if (CollisionOgi_70 is { } hullOgi && OgiHulls.Of(hullOgi) is { Count: > 0 } launchHulls && launchHulls[0].Points is { Length: > 0 } pts) // Amedo 2026-12-06
            {
                var min = pts[0];
                var max = min;
                foreach (var p in pts)
                {
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
                var ext = max - min;
                float r = ext.X < ext.Y ? ext.Y : ext.X;
                _logicalRadius = r < ext.Z ? ext.Z : r;
            }
        }
        else SetRigidBodyGravity_253988(ctrl, g); // Amedo
        ctrl.Flags = (ctrl.Flags & ~PhysicsController.VerticalGravity) | PhysicsController.FullGravity;
        _prevVelocity = _velocity;
        _velocity = v;
    }

    // Amedo 2026-09-30
    private void ContactReply_23B5A0(List<uint> args, object sender) // Amedo 2026-10-06
    {
        uint flags = WArg(args, 27);
        uint senderFlags = sender switch { AgentLabAgent a => a.AgentFlags, DynamicSceneryInstance d => d.AgentFlags, _ => 0u }; // Amedo 2026-10-06
        if (((flags >> 13) & 1) != 0 && (senderFlags & 0x10) != 0) // Amedo
        {
            if (sender is AgentLabAgent toucher) { if (SticksToMotionBlock_2362B8(args, toucher)) StickToMotionBlock_236120(args, toucher); }
            else World.Unimplemented("physics", 0x236120, "dynamic scenery sticks to a motion block (0x236120)");
        }
        if (((flags >> 16) & 1) != 0 && sender is AgentLabAgent receiver) receiver.Deliver((ushort)(WArg(args, 30) & 0xFFFF), this); // Amedo 2026-10-06
    }

    // Amedo
    private void ActivatePhysics_2461C0()
    {
        if (_physics is not { } ctrl || (ctrl.State & PhysicsController.StateDeactivated) == 0) return;
        var lists = ChunkA0?.ChunkRigidBodiesOf_1F1CF0(); // Amedo
        ctrl.State &= ~PhysicsController.StateDeactivated;
        if (!(ctrl.PairType < 9))
        {
            if (ctrl.Body is null) RigidTypes(ctrl, ctrl.PairType); // Amedo
        }
        else
        {
            lists?.PutFirst_252430(ctrl); // Amedo
            ctrl.Flags |= PhysicsController.InPairList;
        }
        if (ctrl.Second_DE != 0xFF) lists?.PutSecond_2525B8(ctrl); // Amedo
    }

    // Amedo 2026-09-30
    internal void Wake_291308()
    {
        if (SteppedBody is not { } body || (body.Flags & RigidBody.Asleep) == 0) return;
        body.Flags &= ~RigidBody.Asleep;
        if ((AgentFlags & 0x8000) != 0 && TakesPackets && _wobble is { } w) RestartTrajectory_239B00(w); // 2026-12-18
        body.ClearForces_2913E8(); // 2026-12-13
    }

    // 2026-12-18
    private void RestartTrajectory_239B00(WobbleState w)
    {
        w.Settle = 0;
        w.Start_10C = ContextClock_197618().Time_04; // 2026-12-18: the context clock (0x239B24)
        w.RestPose = SyncedPlacePosition(); // 2026-12-18
        w.RestQuat = LocalRotation;
    }

    internal void BodySubsteps(CollisionWorld world, float dt) // Amedo 2026-09-27
    {
        var body = SteppedBody!;
        if (OwnCharacter is { } rider && ReferenceEquals(body, rider.Body5)) world = rider.CollisionWorld; // Amedo 2026-09-29
        if (body.OnLanded is null) BindBodyContacts_2919E8(body); // Amedo
        body.Flags2 &= ~(RigidBody.HardImpact | 0x30UL);
        body.Flags &= ~(RigidBody.TouchA | RigidBody.TouchB); // 2026-12-13
        body.ImpulseSum = 0f;
        float h = Ps2Div(dt, body.Substeps); // 2026-12-13
        body.Correction = Vector3.Zero;
        body.CorrectionSum = 0f;
        body.InstanceCorrection = Vector3.Zero; // Amedo 2026-09-29
        for (int i = 0; i < body.Substeps; i++)
        {
            body.Substep(h);
            InstanceContacts(body, world); // Amedo 2026-09-29
            if (body.TerrainContacts(world, (tri, pos) => TouchWater(world, tri, pos), out bool wet) && !wet) _wetSurface = -1;
            body.PrevVelocity = body.Velocity;
        }
    }

    internal void BodyFinish(float dt) // Amedo 2026-09-27
    {
        var body = SteppedBody!;
        body.Integrate(dt, !body.IsBox); // Amedo
        body.ClearForces_2913E8(); // 2026-12-13
        PlaceInstance_28CC38(body); // 2026-12-13
    }

    // 2026-12-13
    private void PlaceBody(in Matrix4x4 m, bool whole)
    {
        var place = Place;
        if (whole)
        {
            if (place.SetPlaceMatrix_18AF40(m) != 0) PlaceMoved();
            return;
        }
        place.SyncPosition();
        if (place.MoveTo(new Vector4(m.M41, m.M42, m.M43, m.M44))) PlaceMoved();
    }

    // 2026-12-13
    private void PlaceInstance_28CC38(RigidBody body)
    {
        if ((body.Flags2 & RigidBody.SyncTransform) != 0)
            PlaceBody(body.InstanceMatrix_28CC38(), (body.Flags2 & RigidBody.PositionOnly) == 0);
        if ((body.Flags2 & 0x30) != 0)
        {
            body.IdleFrames = 0;
            return;
        }
        body.IdleFrames++;
        if (body.IdleFrames > (body.IsBox ? 5 : 2)) StopSound_23D4D8();
    }

    private void RaycastFocusPosition(List<uint> a) // Amedo 2026-09-27
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        int code = (int)(Arg(9) & 0xFF);
        var frame = this;
        Vector3 origin;
        if (CodeObject(code) is { } obj) { origin = obj.SyncedPlacePosition(); frame = obj; } // 2026-12-18
        else if (!CodePosition(code, out origin)) origin = SyncedPlacePosition(); // 2026-12-18
        var dir = new Vector4(F(1), F(2), F(3), F(4)); // 2026-12-18
        if ((int)Arg(7) is 2 or 3) // 2026-12-18
        {
            var place = frame.Place;
            place.RotateAndTranslate_18AFA8(); // 2026-12-18
            var m = place.Matrix;
            float Along(float r0, float r1, float r2) => Ps2Add(Ps2Add(Ps2Mul(r0, F(1)), Ps2Mul(r1, F(2))), Ps2Mul(r2, F(3))); // 2026-12-18
            dir = new Vector4(Ps2Add(0f, Along(m.M11, m.M21, m.M31)), Ps2Add(0f, Along(m.M12, m.M22, m.M32)), Ps2Add(0f, Along(m.M13, m.M23, m.M33)), 1f); // 2026-12-18
        }
        if (frame.Chunk.Collision is null) return; // Amedo 2026-09-28
        var way = dir; // 2026-12-18
        if (!CollisionWorld.LineOfSight_280958(frame.Chunk.Collision, frame.Chunk.Cells_160, new Vector4(origin, 1f), ref way, 0x40, null, 0x15B010)) { Trace($"RaycastFocusPosition from {origin} dir {dir}: no hit"); return; } // 2026-12-18
        var target = new Vector3(Ps2Add(way.X, origin.X), Ps2Add(way.Y, origin.Y), Ps2Add(way.Z, origin.Z)); // 2026-12-18
        Trace($"RaycastFocusPosition from {origin} dir {dir} -> {target}");
        float back = F(5);
        if (back != 0f)
        {
            float len = Ps2Sqrt(Ps2Dot(target, target)); // 2026-12-18
            target = Ps2Mul(target, Ps2Div(Ps2Sub(len, back), len)); // 2026-12-18
        }
        FocusAt(target);
    }

    // 2026-12-07
    internal bool LineOfSight_141320(Vector3 from, ref Vector3 move, uint surfaceMask, InstanceSearch? hit, uint instanceMask)
    {
        var way = new Vector4(move, 1f);
        bool blocked = CollisionWorld.LineOfSight_280958(Chunk.Collision, Chunk.Cells_160, new Vector4(from, 1f), ref way, surfaceMask, hit, instanceMask);
        move = new Vector3(way.X, way.Y, way.Z);
        return blocked;
    }

    // Amedo 2026-12-07
    internal static AgentLabAgent? HitAgent(InstanceSearch hit) => hit.Instance_20 is AgentCell { Agent: var a } ? a : null;

    // Amedo 2026-10-05
    private float LedgeDrop_2405F0(int parameter)
    {
        var pos = SyncedPlacePosition(); // 2026-12-18
        var m = PlaceMatrix_18AFA8(); // 2026-12-18
        var start = Ps2Add(pos, Ps2Mul(new Vector3(m.M31, m.M32, m.M33), parameter == 1 ? -5f : 5f)); // 2026-12-18
        start.Y = Ps2Add(start.Y, 8f); // 2026-12-18
        var ray = new Vector3(0f, -16f, 0f);
        return LineOfSight_141320(start, ref ray, 0x40, World.StartQuery(0x40, 1, 0, true, null), 0x252000) ? MathF.Abs(Ps2Add(ray.Y, 8f)) : 10000f; // 2026-12-18
    }

    private Vector3 ClampToRadius(Vector3 move) =>
        _physics is null || (_physics.Flags & (0xFFUL << 32)) == 0 ? move : HoldRigidBodyMove_2540E8(move); // Amedo

    // Amedo
    private Vector3 HoldRigidBodyMove_2540E8(Vector3 move) => ClampLength_254080(move, _logicalRadius); // 2026-12-13

    private float TouchingTerrain(TwinBehaviourCondition c)
    {
        if (!TakesPackets || _physics is not { } ctrl) return 0f; // 2026-12-17
        if (ctrl.Body is { } body) return body.Touching ? 1f : 0f;
        if (c.Parameter != 0) return 0f;
        return (ctrl.Flags & (PhysicsController.TouchedTerrain | PhysicsController.TouchedAgent)) != 0 ? 1f : 0f;
    }

    // Amedo 2026-09-30
    private float OnGround_228F58()
    {
        if (!TakesPackets || _physics is not { } ctrl) return 0f; // 2026-12-17
        if (ctrl.Body is { } body) return (body.Flags & RigidBody.TouchA) != 0 ? 1f : 0f;
        return (ctrl.Flags & PhysicsController.TouchedTerrain) != 0 ? 1f : 0f;
    }
}
