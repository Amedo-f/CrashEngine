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
    private SceneryTree.Node? _treeNode;
    private long _lastStep; // Amedo
    private Vector3 _boxMin;
    private Vector3 _boxMax;
    private bool _hasBox;

    public uint Metric => _metric;
    public ushort ActivityExtra => _extra;
    public bool InTree => _treeNode is not null;
    public (Vector3 Min, Vector3 Max) TreeBox => WorldBox();
    public int Phase { get; internal set; }
    public int RegisterOrder { get; internal set; } // Amedo
    public bool LastGateRan { get; private set; } = true;

    private long _prevStep; // Amedo
    private float StepDt // Amedo
    {
        get
        {
            long now = World.NowTicks;
            long last = _lastStep == now ? _prevStep : _lastStep;
            return last == 0 ? 0f : (now - last) * TickTime;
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
    private void AttachCollision_1A11D0() => _collisionOgiKept = false;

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
        if (_ogiBox is null && OwnCharacter is null && CollisionOgi_70 is { } hullOgi && CrashEngine.Runtime.Physics.OgiHulls.Count(hullOgi) > 0) return HullBox_1EB158(hullOgi, m, keep); // Amedo 2026-12-06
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
            var world = HullMatrix_1EB268(ogi, i, m, keep); // Amedo 2026-12-06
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

    // Amedo 2026-11-09
    internal Matrix4x4 HullMatrix_1EB268(Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyOGI ogi, int hull, Matrix4x4 m, bool keep = true) // Amedo 2026-12-06
    {
        int joint = CrashEngine.Runtime.Physics.OgiHulls.Joint(ogi, hull);
        return joint == 0xFF ? m : CopyMatrixAtIndex_1EADE0(ogi, joint, hull, keep) * m;
    }

    // 2026-12-06
    private Matrix4x4 CopyMatrixAtIndex_1EADE0(Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyOGI ogi, int joint, int hull, bool keep)
    {
        var jw = Matrix4x4.Identity;
        if (!_modelReleased && (!_jointsPosed_19DE40 || JointsOf(ogi).TryGetValue(joint, out jw)))
        {
            if (!keep) return jw; // Amedo 2026-12-06
            if (_jointMatrices_74 is null || !ReferenceEquals(_jointMatricesOgi_7C, ogi)) MakeJointMatrices_1EACD8(ogi);
            _jointMatrices_74![hull] = jw;
            return jw;
        }
        return ReferenceEquals(_jointMatricesOgi_7C, ogi) && _jointMatrices_74 is { } kept ? kept[hull] : Matrix4x4.Identity;
    }

    // 2026-12-06
    private void MakeJointMatrices_1EACD8(Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyOGI ogi)
    {
        _jointMatricesOgi_7C = ogi;
        _jointMatrices_74 = new Matrix4x4[CrashEngine.Runtime.Physics.OgiHulls.Count(ogi)];
        Array.Fill(_jointMatrices_74, Matrix4x4.Identity);
    }

    private Matrix4x4[]? _jointMatrices_74; // 2026-12-06
    private object? _jointMatricesOgi_7C; // 2026-12-06
    private bool _jointsPosed_19DE40; // Amedo 2026-11-09

    private AgentCell? _cell; // Amedo
    internal AgentCell Cell => _cell ??= new AgentCell(this);
    internal bool InChunk_A0 { get; set; } // Amedo

    // Amedo
    internal void MarkMoved_197048() => World.MarkMoved_197048(Cell);

    // Amedo
    internal void CellBox_1EB158()
    {
        var (min, max) = WorldBox(keep: true); // Amedo 2026-12-06
        Cell.BoxMin_40 = min;
        Cell.BoxMax_50 = max;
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
        if (InChunk_A0) return; // 2026-12-06
        InChunk_A0 = true;
        if (!Asleep) SortIntoCells_1EB020();
    }

    // Amedo
    internal void SortIntoCells_1EB020()
    {
        var cell = Cell;
        if (!_hasBox) LoadBox();
        if (!cell.Pinned_2C) CellBox_1EB158();
        if (_treeNode is not null) return;
        if (Chunk.Tree?.Root is { } root) MoveToNode_1F0418(Chunk.Tree.Find(cell.BoxMin_40, cell.BoxMax_50) ?? root);
        AgentLabWorld.CellsSort_1EB020(cell, AgentLabWorld.CellsOf_160(Chunk));
    }

    // Amedo
    private void MoveToNode_1F0418(SceneryTree.Node node)
    {
        _treeNode?.Bodies.Remove(this);
        node.Bodies.Insert(0, this);
        _treeNode = node;
    }

    // Amedo
    internal void QueueDraw_1E9DA0(List<AgentLabAgent> front, List<AgentLabAgent> back)
    {
        if (!Rendered || Asleep || Ogi is null) return;
        if (_modelSolid) back.Add(this);
        else front.Add(this);
    }

    // Amedo
    internal void StepObjectCollision_1F0368()
    {
        if (_hullMatrix is null) Place.RotateAndTranslate_18AFA8(); // 2026-12-07
        if (!InChunk_A0) return;
        var cell = Cell;
        if (!cell.Pinned_2C) CellBox_1EB158();
        if (_treeNode is null && Chunk.Tree?.Root is not null) return;
        if (!cell.Pinned_2C) UpdateCollisionCell_1EAAC0();
    }

    private const float CellEps_1EAAC0 = 4.99999987e-05f; // Amedo

    // Amedo
    private void UpdateCollisionCell_1EAAC0()
    {
        var cell = Cell;
        var root = Chunk.Tree?.Root;
        if ((AgentFlags & 0x80000) != 0)
        {
            if (root is not null) MoveToNode_1F0418(root);
            return;
        }
        if (_treeNode is not null && SceneryTree.Contain(_treeNode, cell.BoxMin_40, cell.BoxMax_50, CellEps_1EAAC0) != 1)
        {
            if (Chunk.Tree!.Find(cell.BoxMin_40, cell.BoxMax_50) is { } node) MoveToNode_1F0418(node);
            return;
        }
        if (cell.Grid_20 is { } grid) AgentLabWorld.CellsSort_1EB020(cell, grid);
    }

    // Amedo 2026-09-28
    internal void LeaveTree()
    {
        _treeNode?.Bodies.Remove(this);
        _treeNode = null;
        AgentLabWorld.CellsLeave(Cell); // Amedo
    }

    private bool _modelSolid; // Amedo

    // Amedo
    private void SetSolid_1A1200(bool solid)
    {
        _modelSolid = solid;
        if (Ogi is not null) SetCollisionSolid_1EFF60(solid);
    }

    private void SetCollisionSolid_1EFF60(bool solid) => AgentFlags = solid ? AgentFlags | 0x80000u : AgentFlags & ~0x80000u; // Amedo

    internal void UpdateMetric(Vector3 viewer)
    {
        if (_modelSolid) // Amedo
        {
            _metric = 0;
            _seenFrame = World.Frame;
            if (Instance is { } solidInst) solidInst.RuntimeMetric = _metric; // 2026-12-03
            return;
        }
        float dSq = GameMath.DistanceSq(viewer, GamePosition);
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
        if (Anim is not { } anim || _destroyed) return;
        anim.LogicDriven = true;
        bool gate = World.GateActive && InTree;
        uint m = gate && AgentLabWorld.ThrottleFarAgents ? _metric : 0u; // Amedo 2026-11-20
        uint d = _animExtra == 0xFFFF || m <= _animExtra ? 0u : m - _animExtra;
        d = d <= AnimNear ? 0u : d - AnimNear;
        bool far = AnimFar <= d;
        bool compose = Rendered && (!gate || _seenFrame >= World.Frame - 1) && !far;
        if (far)
        {
            _animComposed = false;
            anim.SkipLogicStep();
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
            anim.SkipLogicStep();
            anim.MarkExitPoints_295690(); // Amedo
            return;
        }
        anim.AdvanceTo_294980(World.NowTicks);
        if (compose) anim.Compose_294B18();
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
