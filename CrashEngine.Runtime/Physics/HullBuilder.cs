using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Physics;

// Amedo
public sealed class HullBuilder
{
    private const float PointTolerance = 1e-4f;
    private const float AxisTolerance = 0.001f;
    private const float SideTolerance = 0.001f;
    private const float Eps = 2.4999998e-09f;

    private readonly Vector4[] _points = new Vector4[64];
    private readonly byte[] _faceCounts = new byte[64];
    private readonly byte[,] _faceVerts = new byte[64, 0x18];
    private readonly (byte A, byte B)[] _edges = new (byte, byte)[256];
    private readonly Vector4[] _dirs = new Vector4[72];
    private readonly Vector4[] _planes = new Vector4[64];
    private readonly Vector4[] _normals = new Vector4[64];
    private int _pointCount, _faceCount, _edgeCount, _dirCount, _normalCount;
    private bool _building;

    public bool Building => _building;

    public void Begin_1FFF00()
    {
        _pointCount = 0;
        _building = true;
        _edgeCount = 0;
        _faceCount = 0;
        _dirCount = 0;
        _normalCount = 0;
    }

    public void EndPoints_1FFF20() => _building = false;

    public byte AddPoint_1FFF80(Vector4 p)
    {
        for (int i = 0; i < _pointCount; i++)
        {
            if (Distance(_points[i], p) < PointTolerance) return (byte)i; // 2026-12-07
        }
        _points[_pointCount++] = p;
        return (byte)(_pointCount - 1);
    }

    public void AddQuad_1FB450(in Vector4 a, in Vector4 b, in Vector4 c, in Vector4 d)
    {
        byte ia = AddPoint_1FFF80(a), ib = AddPoint_1FFF80(b), ic = AddPoint_1FFF80(c), id = AddPoint_1FFF80(d);
        AddQuadFace_200078(ia, ib, ic, id); // 2026-12-14
    }

    // Amedo
    public void AddTriangle_1FB1F8(in Vector4 a, in Vector4 b, in Vector4 c)
    {
        byte ia = AddPoint_1FFF80(a), ib = AddPoint_1FFF80(b), ic = AddPoint_1FFF80(c);
        AddTriangleFace_200040(ia, ib, ic); // 2026-12-14
    }

    // 2026-12-14
    public void AddTriangleFace_200040(byte first, byte second, byte third) => AddFace_2000B8([first, second, third]);

    // 2026-12-14
    public void AddQuadFace_200078(byte first, byte second, byte third, byte fourth) => AddFace_2000B8([first, second, third, fourth]);

    // Amedo
    public bool BuildTriangle_1FBB20(in Vector4 a, in Vector4 b, in Vector4 c, ConvexHull hull)
    {
        Begin_1FFF00();
        AddPoint_1FFF80(a);
        AddPoint_1FFF80(b);
        AddPoint_1FFF80(c);
        AddTriangle_1FB1F8(a, b, c);
        AddTriangle_1FB1F8(a, c, b);
        EndPoints_1FFF20();
        if (!CollectEdges_1FA7D0() || !CollectEdgeDirections_1FA938() || !CollectPlanesAndNormals_1FABF0()) return false;
        PackInto_1FAFB0(hull);
        return true;
    }

    public void AddFace_2000B8(ReadOnlySpan<byte> idx)
    {
        int n = idx.Length;
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
                if (idx[i] == idx[j]) return;
        _faceCounts[_faceCount] = (byte)n;
        for (int k = 0; k < n; k++) _faceVerts[_faceCount, k] = idx[k];
        _faceCount++;
    }

    public bool Finish_1FFF28(out ConvexHull hull)
    {
        hull = null!;
        if (!CollectEdges_1FA7D0() || !CollectEdgeDirections_1FA938() || !CollectPlanesAndNormals_1FABF0()) return false;
        hull = Pack_1FAFB0();
        return true;
    }

    private bool CollectEdges_1FA7D0()
    {
        _edgeCount = 0;
        for (int f = 0; f < _faceCount; f++)
        {
            int n = _faceCounts[f];
            for (int k = 0; k < n; k++)
            {
                byte a = _faceVerts[f, k], b = _faceVerts[f, (k + 1) % n];
                int e = 0;
                for (; e < _edgeCount; e++)
                {
                    var (ea, eb) = _edges[e];
                    if ((ea == a && eb == b) || (ea == b && eb == a)) break;
                }
                if (e == _edgeCount) _edges[_edgeCount++] = (a, b);
            }
        }
        return true;
    }

    private bool CollectEdgeDirections_1FA938()
    {
        _dirCount = 0;
        for (int f = 0; f < _faceCount; f++)
        {
            int n = _faceCounts[f];
            for (int k = 0; k < n; k++)
            {
                var pa = _points[_faceVerts[f, k]];
                var pb = _points[_faceVerts[f, (k + 1) % n]];
                var d = new Vector4(GameMath.Ps2Sub(pa.X, pb.X), GameMath.Ps2Sub(pa.Y, pb.Y), GameMath.Ps2Sub(pa.Z, pb.Z), 1f); // 2026-12-07
                AddUnique(_dirs, ref _dirCount, Unit(d));
            }
        }
        return true;
    }

    private bool CollectPlanesAndNormals_1FABF0()
    {
        _normalCount = 0;
        for (int f = 0; f < _faceCount; f++)
        {
            var plane = GameMath.PlaneFromTriangle_185DC0(_points[_faceVerts[f, 0]], _points[_faceVerts[f, 1]], _points[_faceVerts[f, 2]]);
            bool above = false, below = false;
            for (int i = 0; i < _pointCount; i++)
            {
                var p = _points[i];
                float s = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(plane.X, p.X), GameMath.Ps2Mul(plane.Y, p.Y)), GameMath.Ps2Mul(plane.Z, p.Z)), plane.W); // 2026-12-07
                if (SideTolerance < s) above = true;
                if (s < -SideTolerance) below = true;
            }
            if (above)
            {
                if (below) return false;
                plane = new Vector4(-plane.X, -plane.Y, -plane.Z, -plane.W);
                int n = _faceCounts[f];
                for (int j = 0; j < n >> 1; j++)
                    (_faceVerts[f, j], _faceVerts[f, n - 1 - j]) = (_faceVerts[f, n - 1 - j], _faceVerts[f, j]);
            }
            _planes[f] = plane;
            AddUnique(_normals, ref _normalCount, Unit(new Vector4(plane.X, plane.Y, plane.Z, 1f))); // 2026-12-07
        }
        return true;
    }

    private static void AddUnique(Vector4[] list, ref int count, Vector4 u)
    {
        for (int j = 0; j < count; j++)
        {
            var q = list[j];
            if (Distance(q, u) < AxisTolerance) return; // 2026-12-07
            if (Distance(q, new Vector4(-u.X, -u.Y, -u.Z, u.W)) < AxisTolerance) return;
        }
        list[count++] = u;
    }

    // 2026-12-07
    private static float Distance(in Vector4 q, in Vector4 p)
    {
        float dx = GameMath.Ps2Sub(q.X, p.X), dy = GameMath.Ps2Sub(q.Y, p.Y), dz = GameMath.Ps2Sub(q.Z, p.Z);
        return GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(dx, dx), GameMath.Ps2Mul(dy, dy)), GameMath.Ps2Mul(dz, dz)));
    }

    // 2026-12-07
    private static Vector4 Unit(in Vector4 v)
    {
        float inverse = GameMath.InvLength_11C030(Eps, v);
        return new Vector4(GameMath.Ps2Mul(v.X, inverse), GameMath.Ps2Mul(v.Y, inverse), GameMath.Ps2Mul(v.Z, inverse), v.W);
    }

    // 2026-12-07
    public bool BuildPyramid_1FBD40(ReadOnlySpan<Vector4> points, ConvexHull hull)
    {
        Begin_1FFF00();
        for (int index = 0; index < 5; index++) AddPoint_1FFF80(points[index]);
        AddTriangle_1FB1F8(points[0], points[2], points[1]);
        AddTriangle_1FB1F8(points[0], points[1], points[4]);
        AddTriangle_1FB1F8(points[0], points[4], points[3]);
        AddTriangle_1FB1F8(points[0], points[3], points[2]);
        AddQuad_1FB450(points[1], points[2], points[3], points[4]);
        EndPoints_1FFF20();
        if (!CollectEdges_1FA7D0() || !CollectEdgeDirections_1FA938() || !CollectPlanesAndNormals_1FABF0()) return false;
        PackInto_1FAFB0(hull);
        return true;
    }

    private ConvexHull Pack_1FAFB0()
    {
        var hull = new ConvexHull();
        PackInto_1FAFB0(hull);
        return hull;
    }

    // Amedo
    private void PackInto_1FAFB0(ConvexHull hull)
    {
        if (hull.Points.Length != _pointCount) hull.Points = new Vector3[_pointCount];
        if (hull.Faces.Length != _faceCount) hull.Faces = new Vector4[_faceCount];
        if (hull.EdgeDirs.Length != _dirCount) hull.EdgeDirs = new Vector3[_dirCount];
        if (hull.Normals.Length != _normalCount) hull.Normals = new Vector3[_normalCount];
        if (hull.Edges.Length != _edgeCount) hull.Edges = new (byte, byte)[_edgeCount];
        if (hull.FaceStart.Length != _faceCount) hull.FaceStart = new byte[_faceCount];
        for (int i = 0; i < _pointCount; i++) hull.Points[i] = new Vector3(_points[i].X, _points[i].Y, _points[i].Z);
        for (int i = 0; i < _faceCount; i++) hull.Faces[i] = _planes[i];
        for (int i = 0; i < _dirCount; i++) hull.EdgeDirs[i] = new Vector3(_dirs[i].X, _dirs[i].Y, _dirs[i].Z);
        for (int i = 0; i < _normalCount; i++) hull.Normals[i] = new Vector3(_normals[i].X, _normals[i].Y, _normals[i].Z);
        int total = 0;
        for (int f = 0; f < _faceCount; f++) total += 1 + _faceCounts[f];
        if (hull.FaceVerts.Length != total) hull.FaceVerts = new byte[total];
        byte o = 0; // 2026-12-12
        for (int f = 0; f < _faceCount; f++)
        {
            hull.FaceStart[f] = o;
            int n = _faceCounts[f];
            hull.FaceVerts[o++] = (byte)n;
            for (int k = 0; k < n; k++) hull.FaceVerts[o++] = _faceVerts[f, k];
        }
        for (int i = 0; i < _edgeCount; i++) hull.Edges[i] = _edges[i];
    }
}
