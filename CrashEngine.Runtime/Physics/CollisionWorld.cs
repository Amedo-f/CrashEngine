using System.Numerics;
using Twinsanity.TwinsanityInterchange.Enumerations;
using Twinsanity.TwinsanityInterchange.Implementations.PS2;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2;

namespace CrashEngine.Runtime.Physics;

// Amedo 2026-09-27
public sealed partial class CollisionWorld
{
    private const float Far = 1e30f;

    private const float PlaneEpsilon = 5e-5f;
    private const float LengthEpsilon = 2.4999998e-09f;

    private readonly Vector3[] _verts;
    private readonly float[] _vertW;
    private readonly (int A, int B, int C, int Surface)[] _tris;
    private readonly (int Size, int Offset)[] _groups;
    private readonly (Vector3 Min, Vector3 Max, int First, int Second)[] _nodes;

    public int TriangleCount => _tris.Length;
    public int NodeCount => _nodes.Length;

    public struct Hit
    {
        public Vector3 Point;
        public float T;
        public int Triangle;
        public int Surface;
    }

    public readonly record struct Triangle(Vector3 A, Vector3 B, Vector3 C, float WB, float WC, float WA, int Surface)
    {
        public Vector3 Vertex(int i) => i switch { 0 => A, 1 => B, _ => C }; // Amedo 2026-12-15
        public Vector4 Corner(int i) => new(Vertex(i), i == 0 ? WA : i == 1 ? WB : WC); // 2026-12-15
    }

    public static CollisionWorld? FromLevel(PS2AnyTwinsanityRM2 rm2, PS2AnyTwinsanityRM2? globalRm2)
    {
        if (rm2.GetItem<PS2AnyCollisionData>((uint)Constants.LEVEL_COLLISION_ITEM) is not { } data) return null;
        return new CollisionWorld(data, LevelSurfaces(rm2, globalRm2)); // 2026-12-08
    }

    public CollisionWorld(PS2AnyCollisionData data, IReadOnlyList<Surface> surfaces)
    {
        _verts  = data.Vectors.Select(v => new Vector3(v.X, v.Y, v.Z)).ToArray();
        _vertW  = data.Vectors.Select(v => v.W).ToArray();
        _tris   = data.Triangles.Select(t => (t.Vector1Index, t.Vector2Index, t.Vector3Index, t.SurfaceIndex)).ToArray();
        _groups = data.Groups.Select(g => ((int)g.Size, (int)g.Offset)).ToArray();
        _nodes  = data.Triggers.Select(n => (new Vector3(n.V1.X, n.V1.Y, n.V1.Z), new Vector3(n.V2.X, n.V2.Y, n.V2.Z),
                                              n.MinTriggerIndex, n.MaxTriggerIndex)).ToArray();
        _table = SurfaceTable(surfaces); // 2026-12-08
    }

    public (Vector3 A, Vector3 B, Vector3 C) TriangleVerts(int index)
    {
        var t = _tris[index];
        return (_verts[t.A], _verts[t.B], _verts[t.C]);
    }

    public Triangle TriangleAt(int index)
    {
        var t = _tris[index];
        return new Triangle(_verts[t.A], _verts[t.B], _verts[t.C], _vertW[t.B], _vertW[t.C], _vertW[t.A], t.Surface);
    }

    // 2026-12-08
    public static Triangle MakeCollisionHit_281EB0(in Vector4 first, in Vector4 second, in Vector4 third) =>
        new(new Vector3(first.X, first.Y, first.Z), new Vector3(second.X, second.Y, second.Z), new Vector3(third.X, third.Y, third.Z),
            second.W, third.W, first.W, 0);

    // 2026-12-08
    public static Triangle TransformCollisionHit_281E50(in Triangle hit, in Matrix4x4 matrix)
    {
        var a = CrashEngine.Core.GameMath.Transform_18E4F0(matrix, new Vector4(hit.A, hit.WA));
        var b = CrashEngine.Core.GameMath.Transform_18E4F0(matrix, new Vector4(hit.B, hit.WB));
        var c = CrashEngine.Core.GameMath.Transform_18E4F0(matrix, new Vector4(hit.C, hit.WC));
        return new Triangle(new Vector3(a.X, a.Y, a.Z), new Vector3(b.X, b.Y, b.Z), new Vector3(c.X, c.Y, c.Z), b.W, c.W, a.W, hit.Surface);
    }

    public static bool Overlap(in Vector3 aMin, in Vector3 aMax, in Vector3 bMin, in Vector3 bMax) => // Amedo 2026-10-27
        !(bMax.X < aMin.X) && !(bMax.Y < aMin.Y) && !(bMax.Z < aMin.Z)
        && !(aMax.X < bMin.X) && !(aMax.Y < bMin.Y) && !(aMax.Z < bMin.Z);

    public static bool BoxInside(in Vector3 aMin, in Vector3 aMax, in Vector3 bMin, in Vector3 bMax) => // Amedo 2026-10-27
        !(aMin.X < bMin.X) && !(aMin.Y < bMin.Y) && !(aMin.Z < bMin.Z)
        && !(bMax.X < aMax.X) && !(bMax.Y < aMax.Y) && !(bMax.Z < aMax.Z);

    public static bool Plane(in Vector3 v1, in Vector3 v2, in Vector3 v3, out Vector3 normal, out float w)
    {
        var n = Vector3.Cross(v2 - v1, v3 - v1);
        float len = MathF.Sqrt(n.X * n.X + n.Y * n.Y + n.Z * n.Z);
        normal = len > 0f ? n * (1f / len) : Vector3.Zero;
        w = -(normal.X * v1.X + normal.Y * v1.Y + normal.Z * v1.Z);
        return PlaneEpsilon < len;
    }

    public bool SegmentCast(Vector3 start, Vector3 end, uint mask, out Hit hit) => CheckCollision_27F4E8(start, end, mask, false, out hit); // 2026-12-07
}
