using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-27
public sealed partial class AgentLabAgent
{
    private const uint MetricFar = 0xFFFFFF;

    private uint _metric = MetricFar;
    private ushort _extra;
    private bool _wakeOnce;
    private long _lastStep; // Amedo

    // Amedo 2026-12-07
    private SceneryTree.Node? _treeNode
    {
        get => Cell.Collision_10.SceneryCell_C;
        set => Cell.Collision_10.SceneryCell_C = value;
    }
    private bool _hasBox;

    // Amedo 2026-12-07
    private Vector3 _boxMin
    {
        get => new(Cell.Collision_10.OwnBox_50.Min.X, Cell.Collision_10.OwnBox_50.Min.Y, Cell.Collision_10.OwnBox_50.Min.Z);
        set => Cell.Collision_10.OwnBox_50.Min = new Vector4(value, 1f);
    }

    // Amedo 2026-12-07
    private Vector3 _boxMax
    {
        get => new(Cell.Collision_10.OwnBox_50.Max.X, Cell.Collision_10.OwnBox_50.Max.Y, Cell.Collision_10.OwnBox_50.Max.Z);
        set => Cell.Collision_10.OwnBox_50.Max = new Vector4(value, 1f);
    }

    public uint Metric => _metric;
    public ushort ActivityExtra => _extra;
    public bool InTree => _treeNode is not null;
    public (Vector3 Min, Vector3 Max) TreeBox => (Cell.BoxMin_40, Cell.BoxMax_50); // 2026-12-15
    public int Phase { get; internal set; }
    public int RegisterOrder { get; internal set; } // Amedo
    public bool LastGateRan { get; private set; } = true;

    private long _prevStep; // Amedo
    private int StepTicks // Amedo 2026-12-13
    {
        get
        {
            long now = World.NowTicks;
            long last = _lastStep == now ? _prevStep : _lastStep;
            return last == 0 ? 0 : (int)(now - last);
        }
    }

    internal void SetLastStep_8(long now) => _prevStep = _lastStep = now; // Amedo 2026-12-13

    private float StepDt // Amedo
    {
        get
        {
            long now = World.NowTicks;
            long last = _lastStep == now ? _prevStep : _lastStep;
            return last == 0 ? 0f : GameMath.Ps2Mul(GameMath.CvtSW((int)(now - last)), AnimationPlayback.SecondsPerClockUnit); // 2026-12-15
        }
    }

    internal void MarkStepped() // Amedo 2026-10-01
    {
        long now = World.NowTicks; // Amedo
        if (_lastStep == now) return;
        _prevStep = _lastStep;
        _lastStep = now;
    }

    public float Travel { get; private set; }
    private Vector3? _travelFrom;

    internal void MeasureTravel()
    {
        var p = GamePosition;
        if (_travelFrom is { } from) Travel += GameMath.Distance(from, p);
        _travelFrom = p;
    }

    private void SetActivityRadius(uint r) => _extra = r == 0xFF ? (ushort)0xFFFF : (ushort)(r * r);

    private void LoadBox()
    {
        var ogi = Ogi;
        if (ogi?.BoundingBox is not { Length: >= 2 } bb) return;
        _boxMin = new Vector3(bb[0].X, bb[0].Y, bb[0].Z);
        _boxMax = new Vector3(bb[1].X, bb[1].Y, bb[1].Z);
        _hasBox = true;
    }

    private Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyOGI? Ogi => // Amedo 2026-09-27
        Anim?.ModelGroup?.Ogi ?? Anim?.CurrentGroup?.Ogi ?? (StartsWithoutModel_260DB8 ? null : // 2026-12-02
        Anim?.DefaultGroup?.Ogi ?? (GameObject is { } obj ? World.DefaultOgi(obj) : null)); // Amedo 2026-10-01

    private Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyOGI? _collisionOgi_70; // 2026-12-06
    private bool _collisionOgiKept; // 2026-12-06
    internal Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyOGI? CollisionOgi_70 => _collisionOgiKept ? _collisionOgi_70 : Ogi; // 2026-12-06

    // 2026-12-06
    private void AttachCollision_1A11D0()
    {
        _collisionOgiKept = false;
        SyncCollisionOgi(); // Amedo 2026-12-07
    }

    private bool StartsWithoutModel_260DB8 => GameObject is { OGISlots.Count: > 0 } o && o.OGISlots[0] == 0xFFFF; // 2026-12-02

    private bool _modelReleased; // 2026-12-04

    // 2026-12-04
    internal void ModelNodeStep_1A1180()
    {
        if (Anim is not { } anim) return;
        if (!_collisionOgiKept) _collisionOgi_70 = Ogi; // 2026-12-06
        _collisionOgiKept = true; // 2026-12-06
        anim.Stop();
        _modelReleased = true;
        _jointsPosed_19DE40 = false; // 2026-12-06
        _hullBoxTick = int.MinValue; // Amedo 2026-12-06
    }

    // 2026-12-03
    internal void SetAgentModel_260DB8()
    {
        if (Anim is not { } anim) return;
        var model = StartsWithoutModel_260DB8 ? null : anim.DefaultGroup?.Ogi ?? (GameObject is { } obj ? World.DefaultOgi(obj) : null);
        if (model is not null) AttachCollision_1A11D0(); // 2026-12-06
        bool released = _modelReleased; // 2026-12-04
        _modelReleased = false;
        if (!released && (Ogi?.GetID() ?? uint.MaxValue) == (model?.GetID() ?? uint.MaxValue)) return; // 2026-12-04
        if (!released) anim.Stop(); // 2026-12-04
        _jointsPosed_19DE40 = false; // 2026-12-06
        _hullBoxTick = int.MinValue; // Amedo 2026-12-06
        if (StartsWithoutModel_260DB8) anim.HideDefault();
        if (!Rendered) ApplyRendered();
    }

    private (Vector3 Min, Vector3 Max) WorldBox(bool keep = false) // Amedo 2026-12-06
    {
        var m = ObjectMatrix_197150; // 2026-12-04
        if (_ownHull_4 is not null) // 2026-12-09
        {
            var box = default(CrashEngine.Runtime.Physics.MinMaxBox);
            Cell.Collision_10.GetInstanceHullBounds_1EB158(m, ref box);
            return (new Vector3(box.Min.X, box.Min.Y, box.Min.Z), new Vector3(box.Max.X, box.Max.Y, box.Max.Z));
        }
        if (OwnCharacter is null && CollisionOgi_70 is { } hullOgi && CrashEngine.Runtime.Physics.OgiHulls.Count(hullOgi) > 0) return HullBox_1EB158(hullOgi, m, keep); // Amedo 2026-12-06
        if (!_hasBox) return (m.Translation, m.Translation);
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? _boxMin.X : _boxMax.X,
                                     (i & 2) == 0 ? _boxMin.Y : _boxMax.Y,
                                     (i & 4) == 0 ? _boxMin.Z : _boxMax.Z);
            var p = Vector3.Transform(corner, m);
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
        return (min, max);
    }

    // Amedo 2026-10-06
    private int _hullBoxTick = int.MinValue;
    private Matrix4x4 _hullBoxMatrix;
    private object? _hullBoxOgi;
    private (Vector3 Min, Vector3 Max) _hullBox;

    // Amedo 2026-10-06
    private (Vector3 Min, Vector3 Max) HullBox_1EB158(Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyOGI ogi, Matrix4x4 m, bool keep)
    {
        if (!keep && _hullBoxTick == World.NowTicks && ReferenceEquals(_hullBoxOgi, ogi) && _hullBoxMatrix == m) return _hullBox; // Amedo 2026-12-06
        if (!ReferenceEquals(ogi, _hullOgi))
        {
            _hullOgi    = ogi;
            _localHulls = CrashEngine.Runtime.Physics.OgiHulls.Of(ogi).ToList(); // Amedo
        }
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (int i = 0; i < _localHulls!.Count; i++)
        {
            var world = HullMatrix_1EB268(i, m); // Amedo 2026-12-07
            var (hmin, hmax) = _localHulls[i].Bounds(world);
            min = Vector3.Min(min, hmin);
            max = Vector3.Max(max, hmax);
        }
        _hullBoxTick   = World.NowTicks;
        _hullBoxOgi    = ogi;
        _hullBoxMatrix = m;
        _hullBox       = (min, max);
        return _hullBox;
    }

    // Amedo 2026-12-07
    internal Matrix4x4 HullMatrix_1EB268(int hull, in Matrix4x4 m)
    {
        SyncCollisionOgi();
        var placed = default(Matrix4x4);
        Cell.Collision_10.GetHullAndMatrix_1EB268(m, hull, out _, ref placed);
        return placed;
    }

    // Amedo 2026-12-07
    internal bool ModelJointTransform(uint joint, ref Matrix4x4 transform)
    {
        if (_modelReleased || CollisionOgi_70 is not { } ogi) return false;
        if (!_jointsPosed_19DE40)
        {
            transform = Matrix4x4.Identity;
            return true;
        }
        if (!JointsOf(ogi).TryGetValue((int)joint, out var joined)) return false;
        transform = joined;
        return true;
    }

    // Amedo 2026-12-07
    internal void SyncCollisionOgi()
    {
        var ogi = CollisionOgi_70 is { } o ? CrashEngine.Runtime.Physics.OgiHulls.Game(o) : null;
        var collision = Cell.Collision_10;
        if (!ReferenceEquals(ogi, collision.Ogi_70)) collision.SetCollisionOgi_1EAC70(ogi);
    }

    private bool _jointsPosed_19DE40; // Amedo 2026-11-09

    private AgentCell? _cell; // Amedo
    internal AgentCell Cell => _cell ??= new AgentCell(this);
    internal bool InChunk_A0 { get; set; } // Amedo

    // Amedo
    internal void MarkMoved_197048() => World.MarkMoved_197048(Cell);

    // Amedo
    internal void CellBox_1EB158()
    {
        if (OwnCharacter is null) SyncCollisionOgi(); // Amedo 2026-12-10
        var collision = Cell.Collision_10; // 2026-12-07
        collision.GetInstanceHullBounds_1EB158(ObjectMatrix_197150, ref collision.Box_30); // 2026-12-07
    }

    // 2026-12-10
    internal (Vector3 Min, Vector3 Max) CollisionBoxThrough_1F2C10(Matrix4x4? link)
    {
        if (link is not { } matrix) return (Cell.BoxMin_40, Cell.BoxMax_50);
        Place.RotateAndTranslate_18AFA8();
        var placed = GameMath.Mul_18E5A0(ObjectMatrix_197150, matrix);
        var box = default(CrashEngine.Runtime.Physics.MinMaxBox);
        Cell.Collision_10.GetInstanceHullBounds_1EB158(placed, ref box);
        return (new Vector3(box.Min.X, box.Min.Y, box.Min.Z), new Vector3(box.Max.X, box.Max.Y, box.Max.Z));
    }

    // Amedo
    internal bool CellBoxStale()
    {
        var (min, max) = WorldBox();
        return min != Cell.BoxMin_40 || max != Cell.BoxMax_50;
    }

    // Amedo
    internal void ChunkAddInstance_1F1940()
    {
        if (!_hasBox) LoadBox(); // Amedo
        AgentLabWorld.ChunkAddInstance_1F1940(Chunk, Cell); // 2026-12-14
    }

    // Amedo 2026-12-14
    internal void CellBoxFromPlace()
    {
        if (!_hasBox) LoadBox();
        CellBox_1EB158();
    }

    internal bool NodesListed = true; // Amedo 2026-12-14
    internal bool AttachmentsListed; // 2026-12-17

    // Amedo
    internal void QueueDraw_1E9DA0(List<AgentLabAgent> front, List<AgentLabAgent> back)
    {
        if (!Rendered || Asleep || Ogi is null) return;
        if (_modelSolid) back.Add(this);
        else front.Add(this);
    }

    // 2026-12-18
    internal void QueueDrawCulled_1E9F90(List<AgentLabAgent> front, List<AgentLabAgent> back, int seen)
    {
        if (!Rendered || Asleep || Ogi is null) return;
        if (_modelSolid) back.Add(this);
        else if (seen == ChunkView.InView) front.Add(this);
        else if (seen == ChunkView.PartlyInView) back.Add(this);
    }

    // 2026-12-10
    internal Vector4 KeptPosition_C0 = new(0f, 0f, 0f, 1f);

    // 2026-12-10
    internal void StepQueued_197818()
    {
        bool stepped = !Asleep && StepObjectCollision_1F0368() is null;
        var place = Place;
        if (stepped)
        {
            place.SyncPosition();
            bool moved = false;
            if (!(KeptPosition_C0.X == place.Position.X && KeptPosition_C0.Y == place.Position.Y && place.Position.Z == KeptPosition_C0.Z))
            {
                place.MarkMoved();
                place.Position = KeptPosition_C0;
                moved = true;
            }
            if (moved)
            {
                ShowPlace(); // Amedo 2026-12-10
                MarkMoved_197048();
            }
            StepObjectCollision_1F0368();
        }
        else
        {
            place.SyncPosition();
            KeptPosition_C0 = place.Position;
        }
        Cell.Queued_4 = false;
    }

    // 2026-12-10
    internal WorldChunk? StepObjectCollision_1F0368()
    {
        var collision = Cell.Collision_10;
        SyncCollisionOgi(); // Amedo 2026-12-07
        if (collision.JointMatricesOgi_7C != collision.Ogi_70 && collision.Ogi_70 is not null) collision.MakeJointMatrices_1EACD8();
        if (collision.HullMatrix_1C is null)
        {
            Place.RotateAndTranslate_18AFA8();
            CellBox_1EB158();
        }
        if (_treeNode is null) return UpdateInstanceChunk_1979A8();
        if (collision.HullMatrix_1C is not null) return InChunk_A0 ? Chunk : null;
        return UpdateCollisionCell_1EAAC0();
    }

    // 2026-12-10
    internal WorldChunk? UpdateInstanceChunk_1979A8()
    {
        if (!InChunk_A0) return null;
        if ((AgentFlags & 0x20000) == 0) return Chunk;
        return World.ChunkUpdateInstanceChunk_1ED690 is { } update ? update(this) : Chunk; // Amedo 2026-12-10
    }

    private const float CellEps_1EAAC0 = 4.99999987e-05f; // Amedo

    // 2026-12-10
    private WorldChunk? UpdateCollisionCell_1EAAC0()
    {
        var cell = Cell;
        var tree = _treeNode!.Chunk_30?.Tree; // 2026-12-14
        if ((AgentFlags & 0x80000) != 0)
        {
            if (tree?.Root is { } root) return AgentLabWorld.MoveToCell_1F0418(cell, root); // 2026-12-14
            return Chunk; // Amedo
        }
        if (SceneryTree.CellHoldsBox_1F9D20(CellEps_1EAAC0, _treeNode!, cell.BoxMin_40, cell.BoxMax_50) != 1) // 2026-12-14
        {
            if (tree?.Find(cell.BoxMin_40, cell.BoxMax_50) is { } node) return AgentLabWorld.MoveToCell_1F0418(cell, node); // 2026-12-14
            return UpdateInstanceChunk_1979A8();
        }
        if (cell.Collision_10.Cells_10 is { } grid) AgentLabWorld.CellsSort_1EB020(cell, grid); // Amedo 2026-12-07
        return UpdateInstanceChunk_1979A8();
    }

    // Amedo 2026-09-28
    internal void LeaveTree()
    {
        if (Cell.Chunk_A0 is { } chunk) AgentLabWorld.ChunkRemoveInstance_1ED0A8(chunk, Cell); // 2026-12-14
        else AgentLabWorld.LeaveCells(Cell); // Amedo 2026-12-14
    }

    private bool _modelSolid; // Amedo

    // Amedo
    private void SetSolid_1A1200(bool solid)
    {
        _modelSolid = solid;
        if (Ogi is not null) Cell.Collision_10.SetCollisionSolid_1EFF60(solid); // 2026-12-09
    }

    internal void UpdateMetric(Vector3 viewer)
    {
        if (_modelSolid) // Amedo
        {
            _metric = 0;
            _seenFrame = World.Frame;
            if (Instance is { } solidInst) solidInst.RuntimeMetric = _metric; // 2026-12-03
            return;
        }
        var at = Place.Matrix; // 2026-12-18
        float dx = GameMath.Ps2Sub(viewer.X, at.M41), dy = GameMath.Ps2Sub(viewer.Y, at.M42), dz = GameMath.Ps2Sub(viewer.Z, at.M43); // 2026-12-18
        float dSq = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(dx, dx), GameMath.Ps2Mul(dy, dy)), GameMath.Ps2Mul(dz, dz)); // 2026-12-18
        int value = dSq >= 2147483520f ? int.MaxValue : (int)dSq;
        _metric = (uint)value & MetricFar;
        _seenFrame = World.Frame; // Amedo 2026-10-01
        if (Instance is { } inst) inst.RuntimeMetric = _metric; // 2026-12-03
    }

    // 2026-12-03
    internal void MarkDrawn_1E9DA0(bool inView) => SetDrawn_200(_modelSolid || inView);

    // 2026-12-03
    internal void SetDrawn_200(bool drawn)
    {
        AgentFlags = drawn ? AgentFlags | 0x200u : AgentFlags & ~0x200u;
        if (Instance is { } inst) inst.RuntimeDrawn = drawn;
    }

    private int _seenFrame = int.MinValue; // Amedo 2026-10-01
    private ushort _animExtra; // Amedo 2026-10-01
    public ushort AnimExtra => _animExtra;
    private bool _animComposed;
    private const uint AnimNear = 625, AnimFar = 9375;
    private const float AnimSkipScale = 0.00031996588f;

    // Amedo 2026-10-01
    internal void AnimGroup_19DE40()
    {
        if (!_destroyed) _jointsPosed_19DE40 = true; // Amedo 2026-11-09
        if (!_destroyed) SyncCollisionOgi(); // Amedo 2026-12-07
        if (Anim is not { } anim || _destroyed) return;
        anim.LogicDriven = true;
        bool gate = World.GateActive && InTree;
        uint m = gate && AgentLabWorld.ThrottleFarAgents ? _metric : 0u; // Amedo 2026-11-20
        uint d = _animExtra == 0xFFFF || m <= _animExtra ? 0u : m - _animExtra;
        d = d <= AnimNear ? 0u : d - AnimNear;
        if ((RenderFlags18 & 0x3000000) != 0) // 2026-12-10
        {
            RenderFlags18 &= ~0x1000000u;
            anim.AdvanceTo_294980(World.NowTicks);
            World.Compose(anim); // Amedo 2026-12-11
            anim.MarkExitPoints_295690();
            _animComposed = true;
            MarkMoved_197048();
            return;
        }
        bool far = AnimFar <= d;
        bool compose = Rendered && (AgentFlags & 0x200) != 0 && (!gate || _seenFrame >= World.Frame - 1) && !far; // 2026-12-10
        if (far)
        {
            _animComposed = false;
            anim.SkipLogicStep(false); // 2026-12-10
            return;
        }
        bool full = !_animComposed || d == 0;
        if (!full)
        {
            uint mask = (1u << (GameMath.Trunc(AnimSkipScale * d) + 1)) - 1u;
            full = (((uint)World.Frame + (uint)Phase) & mask) == 0;
        }
        if (!full)
        {
            anim.SkipLogicStep(compose); // 2026-12-10
            anim.MarkExitPoints_295690(); // Amedo
            return;
        }
        anim.AdvanceTo_294980(World.NowTicks);
        if (compose) World.Compose(anim); // Amedo 2026-12-11
        anim.MarkExitPoints_295690(); // Amedo
        _animComposed |= compose;
        if (compose) MarkMoved_197048(); // Amedo
    }

    internal bool ShouldRun(int frame)
    {
        bool always = _wakeOnce || (_keep88 & 0x40) != 0; // Amedo
        _wakeOnce = false;

        uint stale = 0;
        if (_extra != 0xFFFF && _extra < _metric)
        {
            uint over = _metric - _extra;
            stale = over > AgentLabWorld.GateNear ? over - AgentLabWorld.GateNear : 0;
        }

        bool run;
        if (always || !AgentLabWorld.ThrottleFarAgents) run = true; // Amedo 2026-09-30
        else if (stale >= AgentLabWorld.GateSleep) run = false;
        else if (stale == 0) run = true;
        else
        {
            int k = (int)(stale * AgentLabWorld.GateScale) + 1;
            uint mask = (1u << k) - 1;
            run = (((uint)frame + (uint)Phase) & mask) == 0;
        }
        LastGateRan = run;
        return run;
    }
}
