using System.Numerics;
using CrashEngine.Importer;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Character;

// Amedo 2026-09-28
public sealed class CharacterBones : MeshDecoder.IJointControllers, ILookAgent, IProceduralAgent
{
    private readonly CharacterController _c;

    public int Kind { get; private set; } = -1;

    public CharacterBones(CharacterController c) => _c = c;

    public readonly CharacterLook Look = new(); // Amedo 2026-09-29

    public readonly ProceduralJoints Joints = new(); // Amedo 2026-12-14

    // 2026-12-14
    public void Transfer_15F500(in Matrix4x4 obj) => Joints.ChangeChunk(1UL << 0x12, obj); // Amedo 2026-12-14

    // 2026-12-14
    public void SpinEnd_15F860(in Matrix4x4 node)
    {
        for (int i = 0; i < Joints.Count_8; i++) Joints.Elements_C[i].Settle(this);
    }

    // 2026-12-14
    public void Warped_15F398() => Joints.Still();

    private bool _lookMade; // 2026-12-14

    public void Setup(int kind)
    {
        Kind = kind;
        _lookMade = kind != 4; // 2026-12-14
        Look.Construct_1473A0(this); // 2026-12-14
        Joints.Construct_15F238(this); // 2026-12-14
        Joints.SubstepsDangling = true; // Amedo 2026-09-30
    }

    // 2026-12-14
    public void SetNose_15F388(float scale) => Joints.SetSquash(scale);

    // 2026-12-14
    public void Squash_15F350(float scale) => Joints.Squash(scale);

    private bool HasLook => _c.Limbs.Anim is not null && _lookMade; // Amedo 2026-12-14

    private int _lookAdvance;

    private static int TicksOf(float dt) => (int)MathF.Round(dt * 9000f); // Amedo 2026-12-14

    // 2026-12-14
    public void LookFrame_130958(float dt)
    {
        if (!HasLook) return;
        _lookAdvance = TicksOf(dt);
        var point = _c.LookTarget?.Invoke();
        Look.SetLookPoint_15EE50(point ?? new Vector4(0f, 0f, 0f, 1f), point is not null); // 2026-12-14
        float lookX = 0f, lookY = 0f;
        bool follows = (_c.MotionFlagsHigh & 1) == 0;
        if (_c.MotionState == 7 || _c.MotionState == 0xB) follows = false;
        if (_c.Vehicle is { AllowsLook: false }) follows = false;
        if (follows)
        {
            lookX = _c.LookStickX;
            lookY = _c.LookStickY;
        }
        Look.FreeLookX_34 = lookX;
        Look.FreeLookY_38 = lookY;
        Look.Update_1476A8(_lookAdvance);
    }

    // 2026-12-14
    public void LookRelax_147B18(float dt)
    {
        _lookAdvance = TicksOf(dt);
        if (HasLook) Look.Death_147B18(_lookAdvance);
    }

    int ILookAgent.Kind() => Kind; // Amedo 2026-12-14
    bool ILookAgent.LookingNowhere() => _c.CutsceneMode; // Amedo 2026-12-14
    bool ILookAgent.HeadTrackingFollowed() => _c.Self is AgentLab.AgentLabAgent agent && agent.HeadTrackingFollowed_146E28(); // 2026-12-14
    bool ILookAgent.Crouching() => (_c.MotionFlagsHigh & 1) != 0; // Amedo 2026-12-14
    Matrix4x4 ILookAgent.HeadMatrix() => _c.Limbs.ExitMatrix(1, _c.GameMatrix) ?? _c.GameMatrix; // Amedo 2026-12-14
    Matrix4x4 ILookAgent.PlaceMatrix() => _c.GameMatrix; // Amedo 2026-12-14
    int ILookAgent.ContextAdvance() => _lookAdvance; // Amedo 2026-12-14

    // 2026-12-14
    public void Joints_14B6D0(float dt)
    {
        if (Joints.Agent_4 is null) return; // Amedo 2026-12-14
        Joints.Frame(TicksOf(dt)); // Amedo 2026-12-14
    }

    // Amedo
    public void HoldSprings() => Joints.HoldDangling();

    int IProceduralAgent.Kind() => Kind; // Amedo 2026-12-14
    bool IProceduralAgent.Animated() => _c.Limbs.Anim is not null; // Amedo 2026-12-14
    Matrix4x4 IProceduralAgent.PlaceMatrix() => _c.GameMatrix; // Amedo 2026-12-14
    Vector4 IProceduralAgent.PlacePosition() => _c.SyncedPoint(); // 2026-12-15
    Matrix4x4 IProceduralAgent.ExitMatrix(int exit) => _c.Limbs.ExitMatrix(exit, _c.GameMatrix) ?? _c.GameMatrix; // Amedo 2026-12-14
    CharacterLink? IProceduralAgent.Link() => _c.Link; // Amedo 2026-12-14
    ulong IProceduralAgent.MoveBits() => ((ulong)_c.MotionFlagsHigh << 32) | (uint)_c.MotionFlags; // Amedo 2026-12-14
    bool IProceduralAgent.FootHit(in Vector4 from, in Vector4 to, out Vector4 hit) => Segment(from, to, out hit); // Amedo 2026-12-14

    bool IProceduralAgent.FootNormal(out Vector4 normal) => FootNormal_1383D8(out normal); // 2026-12-15

    // 2026-12-15
    internal bool FootNormal_1383D8(out Vector4 normal)
    {
        normal = GameMath.DefaultBoxMin_3234D0;
        normal.W = 1f;
        float count = 0f;
        for (int i = 0; i < 4; i++)
        {
            var at = _c.PlaceMatrix();
            var m = _c.PlaceMatrix();
            float side = (i & 1) != 0 ? 0.3f : -0.3f;
            var beside = new Vector3(GameMath.Ps2Add(at.M41, GameMath.Ps2Mul(m.M11, side)), GameMath.Ps2Add(at.M42, GameMath.Ps2Mul(m.M12, side)), GameMath.Ps2Add(at.M43, GameMath.Ps2Mul(m.M13, side)));
            m = _c.PlaceMatrix();
            float ahead = i / 2 != 0 ? 0.3f : -0.3f;
            var start = new Vector3(GameMath.Ps2Add(beside.X, GameMath.Ps2Mul(m.M31, ahead)), GameMath.Ps2Add(beside.Y, GameMath.Ps2Mul(m.M32, ahead)), GameMath.Ps2Add(beside.Z, GameMath.Ps2Mul(m.M33, ahead)));
            m = _c.PlaceMatrix();
            var end = new Vector3(GameMath.Ps2Add(start.X, GameMath.Ps2Mul(m.M21, -0.3f)), GameMath.Ps2Add(start.Y, GameMath.Ps2Mul(m.M22, -0.3f)), GameMath.Ps2Add(start.Z, GameMath.Ps2Mul(m.M23, -0.3f)));
            if (!Physics.CollisionWorld.TriangleListRayCast_2928E8(_c.Triangles2B0, start, end, out _, out _, out var tri)) continue;
            var n = Physics.HullQueries.PlaneFrom3_18D0A0(tri.A, tri.B, tri.C);
            if (0f < n.Y)
            {
                n.Y = -n.Y;
                n.X = -n.X;
                n.Z = -n.Z;
            }
            count = GameMath.Ps2Add(count, 1f);
            normal.X = GameMath.Ps2Add(normal.X, n.X);
            normal.Y = GameMath.Ps2Add(normal.Y, n.Y);
            normal.Z = GameMath.Ps2Add(normal.Z, n.Z);
        }
        if (count == 0f) return false;
        float k = GameMath.Ps2Div(1f, count);
        normal.X = -GameMath.Ps2Mul(normal.X, k);
        normal.Z = -GameMath.Ps2Mul(normal.Z, k);
        normal.Y = -GameMath.Ps2Mul(normal.Y, k);
        return true;
    }

    private bool Segment(in Vector4 from, in Vector4 to, out Vector4 hit)
    {
        var query = _c.StartQuery?.Invoke(0x20, 1, 0, true) ?? new Runtime.AgentLab.InstanceSearch([]); // 2026-12-07
        var cast = new Physics.CollisionWorld.CastOut { WantPoint = true }; // 2026-12-07
        bool found = Physics.CollisionWorld.SegmentHitsTrianglesOrInstances_281090(_c.ChunkCells?.Invoke(), _c.Triangles2B0, from, to, query, 0x5A010, ref cast); // 2026-12-07
        hit = cast.Point; // 2026-12-14
        return found;
    }

    public bool Rotate(int reactId, ref Quaternion rot, bool hasRotation) // 2026-12-15
    {
        if (Look.Rotate_148148(reactId, ref rot, hasRotation)) return true; // 2026-12-15
        return Joints.PoseRotation_14B860(reactId, ref rot, hasRotation); // 2026-12-15
    }

    public int ShownAngle(int reactId, int i) => Joints.ShownAngle(reactId, i); // Amedo 2026-09-30

    public bool Transform(int reactId, ref Matrix4x4 model)
    {
        if (Look.Transform_148148(reactId, ref model)) return true; // Amedo
        if (_c.Link is not null && _c.ArmBone_14C7D8(reactId, ref model)) return true; // Amedo 2026-10-05
        return Joints.PoseMatrix_14B860(reactId, ref model); // 2026-12-14
    }
}
