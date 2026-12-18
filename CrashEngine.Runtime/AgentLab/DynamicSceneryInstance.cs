using System.Numerics;
using CrashEngine.Core;
using CrashEngine.Importer;
using CrashEngine.Runtime.Character;
using CrashEngine.Runtime.Physics;
using Twinsanity.TwinsanityInterchange.Common.DynamicScenery;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-10-06
public sealed class DynamicSceneryInstance
{
    public const uint InstanceFlags_1FE5E8 = 0x4418;
    public const uint Components_1FE5E8 = 0x11;
    private const float FramesPerSecond = 25f, SecondsPerFrame = 0.04f;

    private readonly DynamicSceneryAnimator _animator;
    private readonly ConvexHull[] _hulls;
    private readonly int _frames;
    private float _time;
    private Matrix4x4 _matrix = Matrix4x4.Identity, _shownFrom = Matrix4x4.Identity;
    private Matrix4x4 _motionPrev, _motionCur;
    private float _motionDt = 0.016666668f;
    private bool _motionValid;

    public Entity Entity { get; }
    public WorldChunk Chunk { get; }
    public TwinDynamicSceneryModel Model { get; }
    public CharacterBody Body { get; }
    public uint AgentFlags = InstanceFlags_1FE5E8 | 0x40000; // Amedo
    public uint ComponentMask => Components_1FE5E8;
    public Matrix4x4 GameMatrix => _matrix;
    public PlaceTransform Place { get; } = new PlaceTransform().Construct_18AE40(); // Amedo 2026-12-07
    internal IReadOnlyList<ConvexHull> Hulls => _hulls; // Amedo 2026-12-07
    private SceneryCell? _cell; // Amedo
    internal SceneryCell Cell => _cell ??= new SceneryCell(this);
    public readonly SceneryMeshes Meshes_2C; // 2026-12-17

    public DynamicSceneryInstance(Entity entity, DynamicSceneryAnimator animator, TwinDynamicSceneryModel model, WorldChunk chunk)
    {
        Entity = entity;
        Chunk = chunk;
        Model = model;
        _animator = animator;
        _frames = animator.FrameCount;
        _hulls = model.BoundingBoxBuilders.Select(ConvexHull.From).ToArray();
        Meshes_2C = new SceneryMeshes(model.LodFlag != 0 ? 0 : 1, model.LodFlag != 0 ? 1 : 0); // 2026-12-17
        Meshes_2C.SetBox_1E9700(1f, Camera.SubCamera.V(model.BoundingBox[0]), Camera.SubCamera.V(model.BoundingBox[1]), 0); // 2026-12-17
        Body = new CharacterBody(this) { StateFlags = uint.MaxValue };
        Cell.Collision_10.Bits_20 |= InstanceHulls.StopsBodies; // 2026-12-14
        animator.LogicDriven = true;
        Update_1FDEB0(0f);
        _shownFrom = _matrix;
        Show(1f);
    }

    public void MotionGroup_192270(float dt, bool clockRunning)
    {
        if (!_motionValid || !clockRunning) // Amedo
        {
            _motionDt = 0.016666668f;
            _motionPrev = _motionCur = _matrix;
            _motionValid = true;
            return;
        }
        _motionPrev = _motionCur;
        _motionCur = _matrix;
        _motionDt = dt;
    }

    public Vector3 MotionVelocity_192438()
    {
        var (prev, cur, dt) = MotionFrames_192360();
        return GameMath.MovementVelocity_192438(prev, cur, dt); // 2026-12-13
    }

    public (Matrix4x4 Prev, Matrix4x4 Cur, float Dt) MotionFrames_192360()
    {
        if (!_motionValid) MotionGroup_192270(0f, true); // Amedo
        return (_motionPrev, _motionCur, _motionDt);
    }

    public void Update_1FDEB0(float dt)
    {
        _shownFrom = _matrix;
        if (_frames > 0)
        {
            _time = GameMath.Ps2Add(_time, dt); // 2026-12-13
            float framePos = GameMath.Ps2Mul(_time, FramesPerSecond); // 2026-12-13
            while (GameMath.CvtSW(_frames) <= framePos) // 2026-12-13
            {
                _time = GameMath.Ps2Sub(_time, GameMath.Ps2Mul(_frames, SecondsPerFrame)); // 2026-12-13
                framePos = GameMath.Ps2Mul(_time, FramesPerSecond); // 2026-12-13
            }
            float w = 1f;
            if (DynamicScenerySampler.ReadFrame_1FDEB0(_animator.Animation, _frames, framePos, out var pos, out var rot, out w)) // 2026-12-13
            {
                Place.SyncPosition(); // 2026-12-13
                Place.MoveTo(new Vector4(pos, 1f)); // 2026-12-13
                Place.SyncRotation(); // 2026-12-13
                Place.TurnTo(PlaceTransform.AsVector(rot)); // 2026-12-13
                _matrix = Place.Rebuilt(); // Amedo 2026-12-13
            }
            _animator.Frame = framePos;
            if (0.5f < w) AgentFlags |= 0x400; // Amedo
            else if (w < 0.5f) AgentFlags &= ~0x400u;
        }
        Body.Collidable = (AgentFlags & 0x10) != 0;
        Body.Parts.Clear();
        foreach (var hull in _hulls) Body.Parts.Add((hull, _matrix));
        if (_frames <= 0) Place.SetPlaceMatrix_18AF40(_matrix); // Amedo 2026-12-07
        if ((AgentFlags & 0x400) != 0) PlaceMeshes_201288(); // 2026-12-17
    }

    // 2026-12-17
    private void PlaceMeshes_201288()
    {
        Place.RotateAndTranslate_18AFA8();
        Meshes_2C.Matrices_C[0] = Place.Matrix;
    }

    // Amedo
    internal void ChunkAddInstance_1F1940()
    {
        AgentLabWorld.ChunkAddInstance_1F1940(Chunk, Cell); // 2026-12-14
    }

    // Amedo
    internal void StepObjectCollision_1F0368()
    {
        CollisionBox(); // Amedo 2026-12-07
        if (Cell.Collision_10.Cells_10 is { } grid) AgentLabWorld.CellsSort_1EB020(Cell, grid); // Amedo 2026-12-07
    }

    // 2026-12-07
    private void CollisionBox()
    {
        var collision = Cell.Collision_10;
        Place.RotateAndTranslate_18AFA8();
        collision.GetInstanceHullBounds_1EB158(Place.Matrix, ref collision.Box_30);
    }

    // Amedo
    public void Hold() => _shownFrom = _matrix;

    public void Show(float alpha)
    {
        Entity.Transform.LocalMatrix = alpha >= 1f ? _matrix : GameMath.BlendTransform(_shownFrom, _matrix, alpha); // Amedo 2026-11-30
    }

    public void Release()
    {
        Entity.Transform.LocalMatrix = null;
        _animator.LogicDriven = false;
        _animator.Apply();
    }
}
