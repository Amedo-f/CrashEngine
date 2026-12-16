using System.Numerics;
using CrashEngine.Runtime.AgentLab;
using Twinsanity.TwinsanityInterchange.Common.CameraSubtypes;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Camera;

// Amedo 2026-09-29
public abstract class SubCamera
{
    public const uint KindPoint = 0x1C02, KindLine = 0x1C03, KindPath = 0x1C04, KindSpline = 0x1C06, KindPoint2 = 0x1C0B,
                      KindOrbit = 0x1C0C, KindLine2 = 0x1C0D, KindSpecial = 0x1C0E, KindZone = 0x1C0F, KindBoss = 0xA19; // Amedo
    public const uint KindSplineArm = 0x1C09; // 2026-12-16

    public uint Kind { get; }
    public float Lead { get; }

    protected SubCamera(uint kind, float lead)
    {
        Kind = kind;
        Lead = lead;
    }

    public abstract float Compute_14(GameCamera cam, uint target, uint x, uint output);
    public abstract void At_1C(GameCamera cam, float t, uint output);
    public virtual void Enter_24(GameCamera cam, uint eye, uint target) { }

    public static SubCamera Create(CameraSubBase sub)
    {
        uint kind = (uint)sub.GetCameraType();
        return sub switch
        {
            CameraPoint p  => new PointCamera(V(p.Point), p.UnkFloat2),
            CameraLine l   => new LineCamera(V(l.LineStart), V(l.LineEnd), l.UnkFloat2),
            CameraPath p   => PathCamera.From(p) is { } path ? path : new UnportedCamera(kind, "path without spline data"),
            CameraPoint2 p => new Point2Camera(V(p.Point), p.UnkFloat3, p.UnkByte, p.UnkFloat2),
            CameraSpline s => SplineCamera.From(s) is { } spline ? spline : new UnportedCamera(kind, "spline without points"), // Amedo 2026-09-29
            CameraLine2 l  => new Line2Camera(V(l.LineStart), V(l.LineEnd), l.UnkFloat3, l.UnkFloat4, l.UnkFloat2), // Amedo 2026-10-02
            BossCamera b   => new BossAreaCamera(b),
            CameraZone z   => new ZoneCamera(z),
            CameraSub1C0C  => new UnportedCamera(kind, "orbit camera from level data: 0x27D1D0 reads 4 bytes, the fields 0x10..0x40 are unset"), // Amedo
            _              => new UnportedCamera(kind, null),
        };
    }

    internal static Vector4 V(Twinsanity.TwinsanityInterchange.Common.Vector4 v) => new(v.X, v.Y, v.Z, v.W); // Amedo 2026-10-02

    // Amedo 2026-10-02
    internal static Matrix4x4 M(Twinsanity.TwinsanityInterchange.Common.Matrix4 m) =>
        new(m.Column1.X, m.Column1.Y, m.Column1.Z, m.Column1.W, m.Column2.X, m.Column2.Y, m.Column2.Z, m.Column2.W,
            m.Column3.X, m.Column3.Y, m.Column3.Z, m.Column3.W, m.Column4.X, m.Column4.Y, m.Column4.Z, m.Column4.W);

    public static Vector4 Lerp_18C948(float k, in Vector4 a, in Vector4 b)
    {
        if (k == 0f) return a;
        if (k == 1f) return b;
        return new Vector4(GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(b.X, a.X), k), a.X), GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(b.Y, a.Y), k), a.Y), GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(b.Z, a.Z), k), a.Z), b.W); // Amedo 2026-11-21
    }

    public static float Project_184260(in Vector4 a, in Vector4 b, in Vector4 p)
    {
        static float D(in Vector4 u, in Vector4 v) => GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(u.X, v.X), GameMath.Ps2Mul(u.Y, v.Y)), GameMath.Ps2Mul(u.Z, v.Z)); // Amedo 2026-11-21
        float n = GameMath.Ps2Sub(GameMath.Ps2Sub(D(b, p), D(a, p)), GameMath.Ps2Sub(D(b, a), D(a, a)));
        if (GameMath.Ps2Mul(n, n) == 0f) return 0f;
        float dx = GameMath.Ps2Sub(a.X, b.X), dy = GameMath.Ps2Sub(a.Y, b.Y), dz = GameMath.Ps2Sub(a.Z, b.Z);
        return GameMath.Ps2Div(n, GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(dx, dx), GameMath.Ps2Mul(dy, dy)), GameMath.Ps2Mul(dz, dz)));
    }

    protected static float Clamp01(float t) => 1f < t ? 1f : t < 0f ? 0f : t;
}

public sealed class PointCamera : SubCamera
{
    private readonly Vector4 _point;

    public PointCamera(Vector4 point, float lead) : base(KindPoint, lead) => _point = point;

    public override float Compute_14(GameCamera cam, uint target, uint x, uint output)
    {
        cam.M.V(output, _point);
        return 1f;
    }

    public override void At_1C(GameCamera cam, float t, uint output) => cam.M.V(output, _point);
}

public sealed class LineCamera : SubCamera
{
    private readonly Vector4 _a, _b;

    public LineCamera(Vector4 a, Vector4 b, float lead) : base(KindLine, lead)
    {
        _a = a;
        _b = b;
    }

    public override float Compute_14(GameCamera cam, uint target, uint x, uint output)
    {
        float t = Project_184260(_a, _b, cam.M.V(target));
        At_1C(cam, t, output);
        return t;
    }

    public override void At_1C(GameCamera cam, float t, uint output)
    {
        float dx = GameMath.Ps2Sub(_a.X, _b.X), dy = GameMath.Ps2Sub(_a.Y, _b.Y), dz = GameMath.Ps2Sub(_a.Z, _b.Z); // 2026-12-16
        float len = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(dx, dx), GameMath.Ps2Mul(dy, dy)), GameMath.Ps2Mul(dz, dz))); // 2026-12-16
        t = GameMath.Ps2Add(t, GameMath.Ps2Div(Lead, len)); // 2026-12-16
        cam.M.V(output, Lerp_18C948(Clamp01(t), _a, _b));
    }
}

public sealed class PathCamera : SubCamera
{
    private readonly PathSpline _path;

    private PathCamera(PathSpline path, float lead) : base(KindPath, lead) => _path = path;

    public static PathCamera? From(CameraPath p)
    {
        var points = new Vector4[p.PathPoints.Count]; // 2026-12-16
        for (int i = 0; i < points.Length; i++) points[i] = new Vector4(p.PathPoints[i].X, p.PathPoints[i].Y, p.PathPoints[i].Z, p.PathPoints[i].W); // 2026-12-16
        var flat = new float[p.UnkData.Count * 2];
        for (int i = 0; i < p.UnkData.Count; i++)
        {
            flat[2 * i]     = BitConverter.UInt32BitsToSingle((uint)p.UnkData[i]);
            flat[2 * i + 1] = BitConverter.UInt32BitsToSingle((uint)(p.UnkData[i] >> 32));
        }
        return PathSpline.From(points, flat) is { } spline ? new PathCamera(spline, p.UnkFloat2) : null;
    }

    public override float Compute_14(GameCamera cam, uint target, uint x, uint output)
    {
        float t = _path.Closest(cam.M.V(target), out Vector4 _); // 2026-12-16
        At_1C(cam, t, output);
        return t;
    }

    public override void At_1C(GameCamera cam, float t, uint output)
    {
        t = GameMath.Ps2Add(t, GameMath.Ps2Div(Lead, _path.TotalLength)); // 2026-12-16
        cam.M.V(output, _path.PositionAt_188CB0(!(t <= 1f) ? 1f : t < 0f ? 0f : t)); // 2026-12-16
    }
}

public sealed class Point2Camera : SubCamera
{
    private static readonly float Eps = BitConverter.Int32BitsToSingle(0x312BCC76);
    private readonly Vector4 _point;
    private readonly float _k;
    private readonly int _mode;

    public Point2Camera(Vector4 point, float k, byte mode, float lead) : base(KindPoint2, lead)
    {
        _point = point;
        _k = k;
        _mode = mode;
    }

    public override float Compute_14(GameCamera cam, uint target, uint x, uint output)
    {
        var t = cam.M.V(target);
        if (_mode == 0) cam.M.V(output, Lerp_18C948(_k, t, _point));
        else if (_mode is 1 or 2)
        {
            var d = new Vector4(GameMath.Ps2Sub(_point.X, t.X), GameMath.Ps2Sub(_point.Y, t.Y), GameMath.Ps2Sub(_point.Z, t.Z), _point.W); // 2026-12-16
            float inv = GameMath.InvLength_11C030(Eps, d);
            var o = new Vector4(GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Mul(d.X, inv), _k), t.X), GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Mul(d.Y, inv), _k), t.Y), // 2026-12-16
                GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Mul(d.Z, inv), _k), t.Z), _point.W); // 2026-12-16
            if (_mode == 2 && 1f < Project_184260(t, _point, o)) o = _point;
            cam.M.V(output, o);
        }
        return 1f;
    }

    public override void At_1C(GameCamera cam, float t, uint output) => cam.M.V(output, _point);
}

// Amedo 2026-09-29
public sealed class SplineCamera : SubCamera
{
    private static readonly float Tol = BitConverter.Int32BitsToSingle(0x3851B717);
    private static readonly float Shrink = BitConverter.Int32BitsToSingle(0x3F7F7CEE);
    private static readonly float Far = BitConverter.Int32BitsToSingle(0x7149F2CA);
    private static readonly float LeadStep = BitConverter.Int32BitsToSingle(0x3AC80000);
    private static readonly float WeightStep = BitConverter.Int32BitsToSingle(0x3D200000);

    private readonly int _n;
    private readonly float _len, _invLen;
    private readonly Vector3[] _p;
    private readonly uint[] _w;
    private readonly float[] _lengths, _steps;
    private readonly uint _flags;

    private Vector4 _target, _best; // 2026-12-16
    private float _bestDist, _bestU;
    private int _seg = -1;

    private Vector3 _fd0, _fd1, _fd2, _fd3;
    private float _hitDist, _hitU;
    private int _hitSeg;

    private SplineCamera(int n, float len, Vector3[] p, uint[] w, float[] lengths, float[] steps, uint flags, float lead)
        : base(KindSpline, lead)
    {
        _n = n;
        _len = len;
        _invLen = GameMath.Ps2Div(1f, len); // 2026-12-09
        _p = p;
        _w = w;
        _lengths = lengths;
        _steps = steps;
        _flags = flags;
    }

    public static SplineCamera? From(CameraSpline s)
    {
        int n = s.UnkData.Count;
        if (n < 1 || s.PathPoints.Count != n + 1 || s.InterpolationPoints.Count != n + 1) return null;
        var p = new Vector3[2 * n + 2];
        var w = new uint[2 * n + 2];
        for (int i = 0; i <= n; i++)
        {
            var a = s.PathPoints[i];
            var b = s.InterpolationPoints[i];
            p[2 * i] = new Vector3(a.X, a.Y, a.Z);
            w[2 * i] = BitConverter.SingleToUInt32Bits(a.W);
            p[2 * i + 1] = new Vector3(b.X, b.Y, b.Z);
            w[2 * i + 1] = BitConverter.SingleToUInt32Bits(b.W);
        }
        var flat = new float[2 * n];
        for (int i = 0; i < n; i++)
        {
            flat[2 * i] = s.UnkData[i].X;
            flat[2 * i + 1] = s.UnkData[i].Y;
        }
        var lengths = new float[n];
        var steps = new float[n];
        Array.Copy(flat, 0, lengths, 0, n);
        Array.Copy(flat, n, steps, 0, n);
        return new SplineCamera(n, s.UnkFloat3, p, w, lengths, steps, s.UnkShort, s.UnkFloat2);
    }

    // 2026-12-09
    public override float Compute_14(GameCamera cam, uint target, uint x, uint output)
    {
        _hitSeg = -1;
        Closest_18A7E8(cam.M.V(target)); // 2026-12-16
        float t = NearestParameter_18EB70();
        At_1C(cam, t, output);
        float t2 = Clamp01(GameMath.Ps2Add(t, GameMath.Ps2Div(Lead_279728(t), _lengths[_n - 1])));
        Weight_279520(cam, t2, target, output);
        return t;
    }

    // 2026-12-09
    public override void At_1C(GameCamera cam, float t, uint output)
    {
        t = Clamp01(GameMath.Ps2Add(t, GameMath.Ps2Div(Lead_279728(t), _lengths[_n - 1])));
        int i = Segment_18E958(GameMath.Ps2Mul(t, GameMath.Ps2Mul(GameMath.CvtSW(_n), _len)), out float s);
        cam.M.V(output, new Vector4(Eval_18A018(s, i), 1f));
    }

    // 2026-12-09
    private float NearestParameter_18EB70() => GameMath.Ps2Div(GameMath.Ps2Add(_hitU, GameMath.CvtSW(_hitSeg)), GameMath.CvtSW(_n));

    // 2026-12-09
    internal int Count_0 => _n; // 2026-12-16
    internal float Step_8 => _len; // 2026-12-16
    internal float[] Lengths_14 => _lengths; // 2026-12-16

    // 2026-12-16
    internal float Nearest(Vector4 target)
    {
        _hitSeg = -1;
        Closest_18A7E8(target);
        return NearestParameter_18EB70();
    }

    internal int Segment_18E958(float d, out float s) // 2026-12-16
    {
        s = 0f;
        if (!(0f < d)) return 0;
        float l = _len;
        if (GameMath.Ps2Mul(l, GameMath.CvtSW(_n)) <= d)
        {
            s = l;
            return _n - 1;
        }
        if (_n <= 0) return 0;
        if (d < l)
        {
            s = d;
            return 0;
        }
        float prev, next = l;
        int k = 0, j = 2, idx;
        do
        {
            prev = next;
            idx = k + 1;
            if (_n <= idx) return 0;
            next = GameMath.Ps2Mul(l, GameMath.CvtSW(j));
            j = idx + 2;
            k = idx;
        } while (next <= d);
        s = GameMath.Ps2Sub(d, prev);
        return idx;
    }

    // 2026-12-09
    private static void Weights(float u, out float h00, out float h10, out float h01, out float h11)
    {
        float u2 = GameMath.Ps2Mul(u, u);
        float u3 = GameMath.Ps2Mul(u2, u);
        h11 = GameMath.Ps2Sub(u3, u2);
        float c = GameMath.Ps2Sub(GameMath.Ps2Add(u3, u3), GameMath.Ps2Mul(u2, 3f));
        h10 = GameMath.Ps2Add(GameMath.Ps2Sub(h11, u2), u);
        h01 = -c;
        h00 = GameMath.Ps2Add(c, 1f);
    }

    // 2026-12-09
    internal Vector3 Eval_18A018(float s, int i) // 2026-12-16
    {
        if (_len < s) s = _len;
        Weights(GameMath.Ps2Mul(s, _invLen), out float h00, out float h10, out float h01, out float h11);
        return Blend_18A228(2 * i, h00, h10, h01, h11);
    }

    // 2026-12-09
    private Vector3 Blend_18A228(int k, float h00, float h10, float h01, float h11)
    {
        var r = GameMath.Ps2Mul(_p[k], h00);
        r = GameMath.Ps2Add(r, GameMath.Ps2Mul(_p[k + 1], h10));
        r = GameMath.Ps2Add(r, GameMath.Ps2Mul(_p[k + 2], h01));
        return GameMath.Ps2Add(r, GameMath.Ps2Mul(_p[k + 3], h11));
    }

    // 2026-12-09
    private void Closest_18A7E8(Vector4 target) // 2026-12-16
    {
        _hitDist = Far;
        int best = 0;
        var at = new Vector3(target.X, target.Y, target.Z); // 2026-12-16
        float bestD = GameMath.Ps2DistanceSq(_p[0], at); // 2026-12-16
        for (int i = 2; i < _n * 2 + 2; i += 2)
        {
            float d = GameMath.Ps2DistanceSq(_p[i], at); // 2026-12-16
            if (d < bestD)
            {
                bestD = d;
                best = i;
            }
        }
        int start = best / 2 - 1, count = 2;
        if (start < 0)
        {
            count = best / 2 + 1;
            start = 0;
        }
        if (_n < start + count) count -= start + count - _n;
        for (int c = 0; c < count; c++, start++)
            if (SegmentClosest_18A350(target, start)) _hitSeg = start;
    }

    // 2026-12-09
    private bool SegmentClosest_18A350(Vector4 target4, int seg) // 2026-12-16
    {
        bool found = false;
        float h = _steps[seg];
        Differences_18A980(h, 2 * seg);
        var target = new Vector3(target4.X, target4.Y, target4.Z); // 2026-12-16
        _target = target4; // 2026-12-16
        _best = new Vector4(_fd0, BitConverter.UInt32BitsToSingle(_w[2 * seg])); // 2026-12-16
        _seg = seg;
        _bestU = 0f;
        _bestDist = GameMath.Ps2DistanceSq(target, _fd0);
        float dEnd = GameMath.Ps2DistanceSq(target, _p[2 * seg + 2]);
        if (dEnd < _bestDist)
        {
            _bestDist = dEnd;
            _best = new Vector4(_p[2 * seg + 2], BitConverter.UInt32BitsToSingle(_w[2 * seg + 2])); // 2026-12-16
            _bestU = 1f;
        }
        float u = 0f;
        do
        {
            float d = GameMath.Ps2DistanceSq(target, _fd0);
            float next = GameMath.Ps2Add(u, h);
            if (0f < u && d < GameMath.Ps2Mul(_bestDist, Shrink))
            {
                float x = u, fx = d;
                var distance = new DistanceAt { Camera = this };
                GameMath.FindMinimum_18EC40(ref distance, 4, Tol, Tol, 0f, 1f, ref x, ref fx, true);
                Weights(x, out float h00, out float h10, out float h01, out float h11); // 2026-12-16
                _best = new Vector4(Blend_18A228(2 * seg, h00, h10, h01, h11), 1f); // 2026-12-16
                _bestU = x;
                _bestDist = fx;
                if (fx < _hitDist)
                {
                    found = true;
                    _hitDist = _bestDist;
                    _hitU = _bestU;
                }
            }
            else if (d < _hitDist)
            {
                found = true;
                _hitDist = d;
                _hitU = u;
            }
            _fd0 = GameMath.Ps2Add(_fd0, _fd1);
            _fd1 = GameMath.Ps2Add(_fd1, _fd2);
            _fd2 = GameMath.Ps2Add(_fd2, _fd3);
            u = next;
        } while (u < 1f);
        return found;
    }

    // 2026-12-09
    private void Differences_18A980(float h, int k)
    {
        Vector3 p0 = _p[k], t0 = _p[k + 1], p1 = _p[k + 2], t1 = _p[k + 3];
        var sum = GameMath.Ps2Add(t0, t1);
        var d = GameMath.Ps2Sub(p0, p1);
        var a = GameMath.Ps2Add(GameMath.Ps2Add(d, d), sum);
        var b = GameMath.Ps2Sub(GameMath.Ps2Mul(d, -3f), GameMath.Ps2Add(t0, sum));
        float h2 = GameMath.Ps2Mul(h, h);
        float h3 = GameMath.Ps2Mul(h2, h);
        var ah3 = GameMath.Ps2Mul(a, h3);
        var bh2 = GameMath.Ps2Mul(b, h2);
        var ch = GameMath.Ps2Mul(t0, h);
        _fd0 = p0;
        _fd1 = GameMath.Ps2Add(GameMath.Ps2Add(ah3, bh2), ch);
        _fd3 = GameMath.Ps2Mul(ah3, 6f);
        _fd2 = GameMath.Ps2Add(_fd3, GameMath.Ps2Add(bh2, bh2));
    }

    // 2026-12-09
    private float Distance_18A6D8(float u)
    {
        Weights(u, out float h00, out float h10, out float h01, out float h11);
        return GameMath.Ps2DistanceSq(new Vector3(_target.X, _target.Y, _target.Z), Blend_18A228(2 * _seg, h00, h10, h01, h11)); // 2026-12-16
    }

    private struct DistanceAt : GameMath.IScalarFunction
    {
        public SplineCamera Camera;
        public readonly float At(float u) => Camera.Distance_18A6D8(u);
    }

    // 2026-12-09
    private int KeyIndex(float t)
    {
        float f = GameMath.Ps2Mul(t, GameMath.CvtSW(_n));
        int k = GameMath.Trunc(f);
        return f < GameMath.CvtSW(k) ? k - 1 : k;
    }

    // 2026-12-09
    private float Lead_279728(float t)
    {
        if ((_flags & 1) != 0) return Lead;
        int k = KeyIndex(t);
        if (!(k < _n)) return 0f;
        uint pj = 0, nj = 0;
        float prev = LeadOf_27D160(Find_27C9D8(2 * k, true, ref pj));
        float next = LeadOf_27D160(Find_27C9D8(2 * k, false, ref nj));
        return Interpolate(t, prev, pj, next, nj);
    }

    // 2026-12-09
    private void Weight_279520(GameCamera cam, float t, uint target, uint output)
    {
        int k = KeyIndex(t);
        if (!(k < _n)) return;
        uint pj = 0, nj = 0;
        float prev = WeightOf_27D108(Find_27C9D8(2 * k, true, ref pj));
        float next = WeightOf_27D108(Find_27C9D8(2 * k, false, ref nj));
        float kw = Interpolate(t, prev, pj, next, nj);
        cam.M.V(output, Lerp_18C948(kw, cam.M.V(output), cam.M.V(target)));
    }

    // 2026-12-09
    private float Interpolate(float t, float prev, uint pj, float next, uint nj)
    {
        float count = GameMath.CvtSW(_n * 2 + 2);
        float tn = GameMath.Ps2Div(Index(nj), count);
        float tp = GameMath.Ps2Div(Index(pj), count);
        float s = GameMath.Ps2Sub(t, tp);
        if (s < 0f) s = 0f;
        return GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(next, prev), GameMath.Ps2Div(s, GameMath.Ps2Sub(tn, tp))), prev);
    }

    // 2026-12-09
    private static float Index(uint j)
    {
        if ((int)j >= 0) return GameMath.CvtSW((int)j);
        float half = GameMath.CvtSW((int)((j >> 1) | (j & 1)));
        return GameMath.Ps2Add(half, half);
    }

    private uint Find_27C9D8(int i, bool backward, ref uint j)
    {
        uint w = 0;
        uint count = (uint)(_n * 2 + 2);
        uint idx = backward ? (uint)i : (uint)i + 2;
        uint step = backward ? unchecked((uint)-2) : 2u;
        while (idx < count)
        {
            w = _w[idx];
            if (((w >> 24) & 1) == 0)
            {
                j = idx;
                return w;
            }
            idx = unchecked(idx + step);
        }
        return w;
    }

    // 2026-12-09
    private static float LeadOf_27D160(uint w) => GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.CvtSW((int)((w >> 8) & 0xFFFF)), LeadStep), -50f);

    // 2026-12-09
    private static float WeightOf_27D108(uint w) => GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.CvtSW((int)(w & 0xFF)), WeightStep), -5f);
}

// 2026-12-16
public struct CameraRotationKey
{
    public Quaternion Rotation_0;
    public float Time_10;
}

// 2026-12-16
public sealed class CameraRotationKeys
{
    public CameraRotationKey[] Keys_0 = [];
    public ushort Count_4;
    public byte Eases_C = 1;
    public CameraRotationKey Before_1, Before_2; // 2026-12-16

    // 2026-12-16
    public static void RotationAt_279B38(ref Quaternion result, CameraRotationKeys keys, float along)
    {
        if (1f <= along)
        {
            result = keys.Keys_0[0].Rotation_0;
            return;
        }
        int later = -1;
        for (int index = keys.Count_4 - 1; index > 0; index--)
            if (keys.Keys_0[index].Time_10 <= along && along <= keys.Keys_0[index - 1].Time_10)
            {
                later = index;
                break;
            }
        ref var from = ref (later < 0 ? ref keys.Before_1 : ref keys.Keys_0[later]); // 2026-12-16
        ref var to = ref (later < 0 ? ref keys.Before_2 : ref keys.Keys_0[later - 1]); // 2026-12-16
        float share = GameMath.Ps2Mul(GameMath.Ps2Sub(along, from.Time_10), GameMath.Ps2Div(1f, GameMath.Ps2Sub(to.Time_10, from.Time_10)));
        if (keys.Eases_C != 0)
        {
            float sharpness = 0.9f;
            share = EaseInOut_27D8F0(in sharpness, share);
        }
        result = GameMath.Slerp_187100(share, from.Rotation_0, to.Rotation_0);
    }

    // 2026-12-16
    public static float EaseInOut_27D8F0(in float sharpness, float share)
    {
        float edge = GameMath.Sin_18B8C0(GameMath.FromValue_11BFA0(GameMath.Ps2Mul(sharpness, 1.5707964f), 0));
        float scale = GameMath.Ps2Div(1f, edge);
        float angle = GameMath.Ps2Mul(GameMath.Ps2Mul(GameMath.Ps2Sub(share, 0.5f), sharpness), 3.1415927f);
        float sine = GameMath.Sin_18B8C0(GameMath.FromValue_11BFA0(angle, 0));
        return GameMath.Ps2Mul(GameMath.Ps2Add(GameMath.Ps2Mul(sine, scale), 1f), 0.5f);
    }
}

// 2026-12-16
public sealed class SplineArmCamera : SubCamera
{
    private readonly CameraRotationKeys _rotations;
    private readonly SplineCamera _spline;

    public SplineArmCamera(SplineCamera spline, CameraRotationKeys rotations, float lead) : base(KindSplineArm, lead)
    {
        _spline = spline;
        _rotations = rotations;
    }

    public override float Compute_14(GameCamera cam, uint target, uint x, uint output) => At_27CA40(cam, target, output);

    public override void At_1C(GameCamera cam, float t, uint output) => AtParameter_2799F0(cam, t, output);

    // 2026-12-16
    public float At_27CA40(GameCamera cam, uint target, uint output)
    {
        float along = _spline.Nearest(cam.M.V(target));
        AtParameter_2799F0(cam, along, output);
        return GameMath.Ps2Add(along, GameMath.Ps2Div(Lead, _spline.Lengths_14[_spline.Count_0 - 1]));
    }

    // 2026-12-16
    public void AtParameter_2799F0(GameCamera cam, float along, uint output)
    {
        float at = Clamp01(GameMath.Ps2Add(along, GameMath.Ps2Div(Lead, _spline.Lengths_14[_spline.Count_0 - 1])));
        int segment = _spline.Segment_18E958(GameMath.Ps2Mul(at, GameMath.Ps2Mul(GameMath.CvtSW(_spline.Count_0), _spline.Step_8)), out float into);
        var point = new Vector4(_spline.Eval_18A018(into, segment), 1f);
        var rotation = Quaternion.Identity;
        CameraRotationKeys.RotationAt_279B38(ref rotation, _rotations, at);
        var turned = GameMath.QuatToMatrix_18E620(rotation);
        turned.M41 = point.X;
        turned.M42 = point.Y;
        turned.M43 = point.Z;
        turned.M44 = point.W;
        cam.M.V(output, GameMath.Transform_18E4F0(turned, new Vector4(0f, 0f, 5f, 1f)));
    }
}

// 2026-12-16
public sealed class KeyedCamera : SubCamera
{
    private readonly SplineCamera _spline;
    private readonly CameraRotationKeys _keys;

    public byte Playing_24;
    public byte Done_25;
    public float Time_28;
    public float Rate_2C;

    public KeyedCamera(SplineCamera spline, CameraRotationKeys keys) : base(KindSpecial, 0f)
    {
        _spline = spline;
        _keys = keys;
    }

    public override float Compute_14(GameCamera cam, uint target, uint x, uint output) => 0f;

    public override void At_1C(GameCamera cam, float t, uint output) { }

    // 2026-12-16
    public uint Play_27D3A8(GameCamera cam, uint clock, ref Vector4 position, ref Quaternion rotation)
    {
        if (Playing_24 == 0)
        {
            Playing_24 = 1;
            Time_28 = 0f;
            Rate_2C = GameMath.Ps2Div(20f, _spline.Lengths_14[_spline.Count_0 - 1]);
        }
        if (!(Time_28 < 1f)) return 1;
        float seconds = GameMath.Ps2Mul(GameMath.CvtSW(cam.M.I(clock + 8)), cam.M.F(GameCamera.SecondsPerTick));
        Time_28 = GameMath.Ps2Add(Time_28, GameMath.Ps2Mul(Rate_2C, seconds));
        int segment = _spline.Segment_18E958(GameMath.Ps2Mul(Time_28, GameMath.Ps2Mul(GameMath.CvtSW(_spline.Count_0), _spline.Step_8)), out float into);
        position = new Vector4(_spline.Eval_18A018(into, segment), 1f);
        var turn = Quaternion.Identity;
        CameraRotationKeys.RotationAt_279B38(ref turn, _keys, Time_28);
        rotation = turn;
        return 0;
    }
}

// Amedo 2026-10-02
public sealed class Line2Camera : SubCamera
{
    private readonly Vector4 _a, _b;
    private readonly float _near, _far;

    public Line2Camera(Vector4 a, Vector4 b, float near, float far, float lead) : base(KindLine2, lead)
    {
        _a = a;
        _b = b;
        _near = near;
        _far = far;
    }

    public override float Compute_14(GameCamera cam, uint target, uint x, uint output)
    {
        var p = cam.M.V(x + 0x40);
        float dx = GameMath.Ps2Sub(p.X, _a.X), dz = GameMath.Ps2Sub(p.Z, _a.Z); // 2026-12-16
        float d = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(dx, dx), GameMath.Ps2Mul(dz, dz))); // 2026-12-16
        float t = 0f;
        if (_far < d) t = 1f;
        else if (!(d < _near)) t = GameMath.Ps2Add(GameMath.Ps2Div(GameMath.Ps2Sub(d, _near), GameMath.Ps2Sub(_far, _near)), _near); // 2026-12-16
        At_1C(cam, t, output);
        return t;
    }

    public override void At_1C(GameCamera cam, float t, uint output) => cam.M.V(output, Lerp_18C948(t, _a, _b));
}

// Amedo 2026-10-02
public sealed class BossAreaCamera : SubCamera
{
    private static readonly float Eps = BitConverter.Int32BitsToSingle(0x312BCC76);
    private static readonly float TurnEps = BitConverter.Int32BitsToSingle(0x3851B717);
    private readonly Matrix4x4 _toLocal, _toWorld;
    private readonly float _top, _distance, _height;
    private readonly bool _scaled, _sphere;
    private readonly float _pull, _heightCenter, _heightEdge, _turn;
    private Vector4 _prev;

    public BossAreaCamera(BossCamera b) : base(KindBoss, GameMath.ZeroDenormal(b.UnkFloat2)) // Amedo 2026-12-09
    {
        _toLocal = M(b.UnkMatrix1);
        _toWorld = M(b.UnkMatrix2);
        _top = GameMath.ZeroDenormal(b.UnkVector.X); // Amedo 2026-12-09
        _distance = GameMath.ZeroDenormal(b.UnkVector.Y); // Amedo 2026-12-09
        _height = GameMath.ZeroDenormal(b.UnkVector.Z); // Amedo 2026-12-09
        _scaled = b.UnkByte1 != 0;
        _pull = GameMath.ZeroDenormal(b.UnkFloat3); // Amedo 2026-12-09
        _heightCenter = GameMath.ZeroDenormal(b.UnkFloat4); // Amedo 2026-12-09
        _heightEdge = GameMath.ZeroDenormal(b.UnkFloat5); // Amedo 2026-12-09
        _turn = GameMath.ZeroDenormal(b.UnkFloat6); // Amedo 2026-12-09
        _sphere = b.UnkByte2 != 0;
    }

    public override float Compute_14(GameCamera cam, uint target, uint x, uint output)
    {
        var local = GameMath.Transform_18E4F0(_toLocal, cam.M.V(x + 0x40));
        if (!(0f < local.Y) || !(local.Y < _top))
        {
            cam.M.V(output, cam.M.V(target));
            return 0f;
        }
        float y = GameMath.Ps2Add(local.Y, _scaled ? Height_27C700(local) : _height); // 2026-12-16
        var dir = new Vector4(local.X, 0f, local.Z, local.W);
        float inv = GameMath.InvLength_11C030(Eps, dir);
        dir = new Vector4(GameMath.Ps2Mul(dir.X, inv), GameMath.Ps2Mul(dir.Y, inv), GameMath.Ps2Mul(dir.Z, inv), dir.W); // 2026-12-16
        float dist = _scaled ? Distance_27C6A0(local) : _distance;
        var o = Turn_2792A0(new Vector4(GameMath.Ps2Mul(dir.X, dist), y, GameMath.Ps2Mul(dir.Z, dist), 1f), dist); // 2026-12-16
        cam.M.V(output, GameMath.Transform_18E4F0(_toWorld, o));
        return 0f;
    }

    public override void At_1C(GameCamera cam, float t, uint output) { }

    public override void Enter_24(GameCamera cam, uint eye, uint target) => _prev = GameMath.Transform_18E4F0(_toLocal, cam.M.V(eye));

    private float Height_27C700(Vector4 v)
    {
        float l = GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(new Vector3(v.X, v.Y, v.Z))); // 2026-12-16
        return GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(_heightCenter, _heightEdge), GameMath.Ps2Div(GameMath.Ps2Sub(_distance, l), _distance)), _heightEdge); // 2026-12-16
    }

    private float Distance_27C6A0(Vector4 v)
    {
        float l = GameMath.Ps2Sqrt(_sphere ? GameMath.LengthSquared_18AE00(new Vector3(v.X, v.Y, v.Z)) // 2026-12-16
            : GameMath.Ps2Add(GameMath.Ps2Mul(v.X, v.X), GameMath.Ps2Mul(v.Z, v.Z))); // 2026-12-16
        return GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(_distance, l), _pull), l); // 2026-12-16
    }

    private Vector4 Turn_2792A0(Vector4 o, float dist)
    {
        if (_turn < -TurnEps || TurnEps < _turn)
        {
            float lo = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(o.X, o.X), GameMath.Ps2Mul(o.Z, o.Z))); // 2026-12-16
            float lp = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(_prev.X, _prev.X), GameMath.Ps2Mul(_prev.Z, _prev.Z))); // 2026-12-16
            float dot = GameMath.Ps2Add(GameMath.Ps2Mul(o.X, _prev.X), GameMath.Ps2Mul(o.Z, _prev.Z)); // 2026-12-16
            float limit = GameMath.Ps2Div(_turn, dist); // 2026-12-16
            int angle = GameMath.Acos_18B738(GameMath.Ps2Div(dot, GameMath.Ps2Mul(lo, lp))); // 2026-12-16
            if (GameMath.Trunc(GameMath.Ps2Mul(limit, GameMath.RadToUnit)) < angle) // 2026-12-16
            {
                float r = GameMath.Ps2Div(_turn, dist); // 2026-12-16
                var a = RotY_18BEC0(GameMath.RotY_18BBC0(GameMath.FromValue_11BFA0(r, 0)), _prev);
                var b = RotY_18BEC0(GameMath.RotY_18BBC0(GameMath.FromValue_11BFA0(-r, 0)), _prev);
                o = Distance(o, a) < Distance(o, b) ? a : b;
            }
        }
        _prev = o;
        return o;
    }

    private static float Distance(Vector4 a, Vector4 b)
    {
        float dx = GameMath.Ps2Sub(a.X, b.X), dy = GameMath.Ps2Sub(a.Y, b.Y), dz = GameMath.Ps2Sub(a.Z, b.Z); // 2026-12-16
        return GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(dx, dx), GameMath.Ps2Mul(dy, dy)), GameMath.Ps2Mul(dz, dz))); // 2026-12-16
    }

    private static Vector4 RotY_18BEC0(Matrix4x4 m, Vector4 p) =>
        new(GameMath.Ps2Add(GameMath.Ps2Mul(p.X, m.M11), GameMath.Ps2Mul(p.Z, m.M31)), p.Y, GameMath.Ps2Add(GameMath.Ps2Mul(p.X, m.M13), GameMath.Ps2Mul(p.Z, m.M33)), p.W); // Amedo 2026-11-21
}

// Amedo 2026-10-02
public sealed class ZoneCamera : SubCamera
{
    private static readonly float Far = BitConverter.Int32BitsToSingle(0x7149F2CA);
    private static readonly float SegEps = BitConverter.Int32BitsToSingle(0x2EDBE6FF);

    private readonly record struct Rect(in Vector4 U, in Vector4 V, in Vector4 O, float LenU, float LenV)
    {
        public static Rect From(Twinsanity.TwinsanityInterchange.Common.Vector4[] d) =>
            new(SubCamera.V(d[1]), SubCamera.V(d[2]), SubCamera.V(d[3]), d[4].X, d[4].Y);
    }

    private readonly Rect _place, _probe;

    public ZoneCamera(CameraZone z) : base(KindZone, 0f)
    {
        _place = Rect.From(z.UnkData1);
        _probe = Rect.From(z.UnkData2);
    }

    public override float Compute_14(GameCamera cam, uint target, uint x, uint output)
    {
        float u = 0f, v = 0f;
        Project_189800(_probe, cam.M.V(x + 0x40), ref u, ref v);
        cam.M.V(output, Place_189EC8(_place, u, v));
        return u;
    }

    public override void At_1C(GameCamera cam, float t, uint output) { }

    private static Vector4 Place_189EC8(Rect r, float u, float v)
    {
        static float S(float a, float k, float len) => GameMath.Ps2Mul(GameMath.Ps2Mul(a, k), len); // 2026-12-16
        float ax = S(r.U.X, u, r.LenU), ay = S(r.U.Y, u, r.LenU), az = S(r.U.Z, u, r.LenU);
        float bx = S(r.V.X, v, r.LenV), by = S(r.V.Y, v, r.LenV), bz = S(r.V.Z, v, r.LenV);
        return new Vector4(GameMath.Ps2Add(GameMath.Ps2Add(ax, bx), r.O.X), GameMath.Ps2Add(GameMath.Ps2Add(ay, by), r.O.Y), GameMath.Ps2Add(GameMath.Ps2Add(az, bz), r.O.Z), 1f); // 2026-12-16
    }

    private static void Project_189800(Rect r, Vector4 p, ref float u, ref float v)
    {
        float dx = GameMath.Ps2Sub(p.X, r.O.X), dy = GameMath.Ps2Sub(p.Y, r.O.Y), dz = GameMath.Ps2Sub(p.Z, r.O.Z); // 2026-12-16
        float pu = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(r.U.X, dx), GameMath.Ps2Mul(r.U.Y, dy)), GameMath.Ps2Mul(r.U.Z, dz)); // 2026-12-16
        float pv = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(r.V.X, dx), GameMath.Ps2Mul(r.V.Y, dy)), GameMath.Ps2Mul(r.V.Z, dz)); // 2026-12-16
        if (0f <= pu && pu <= r.LenU && 0f <= pv && pv <= r.LenV)
        {
            u = GameMath.Ps2Div(pu, r.LenU); // 2026-12-16
            v = GameMath.Ps2Div(pv, r.LenV); // 2026-12-16
            return;
        }
        static float A(float k, float len, float o) => GameMath.Ps2Add(GameMath.Ps2Mul(k, len), o); // 2026-12-16
        var c0 = r.O;
        var c1 = new Vector4(A(r.U.X, r.LenU, r.O.X), A(r.U.Y, r.LenU, r.O.Y), A(r.U.Z, r.LenU, r.O.Z), 1f); // 2026-12-16
        var c2 = new Vector4(A(r.V.X, r.LenV, c1.X), A(r.V.Y, r.LenV, c1.Y), A(r.V.Z, r.LenV, c1.Z), 1f); // 2026-12-16
        var c3 = new Vector4(A(r.V.X, r.LenV, r.O.X), A(r.V.Y, r.LenV, r.O.Y), A(r.V.Z, r.LenV, r.O.Z), 1f); // 2026-12-16
        float best = Far;
        if (Edge(c0, c1, p, ref best, out float t)) { u = t; v = 0f; }
        if (Edge(c1, c2, p, ref best, out t)) { v = t; u = 1f; }
        if (Edge(c3, c2, p, ref best, out t)) { u = t; v = 1f; }
        if (Edge(c0, c3, p, ref best, out t)) { v = t; u = 0f; }
    }

    private static bool Edge(in Vector4 a, in Vector4 b, in Vector4 p, ref float best, out float t)
    {
        t = 0f;
        float d = Closest_184668(a, b, p, out var c);
        if (!(d < best)) return false;
        best = d;
        t = Project_184260(a, b, c);
        t = t < 0f ? 0f : 1f < t ? 1f : t;
        return true;
    }

    private static float Closest_184668(in Vector4 a, in Vector4 b, in Vector4 p, out Vector4 c)
    {
        // Amedo 2026-11-21
        static float D(in Vector4 u, in Vector4 v) => GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(u.X, v.X), GameMath.Ps2Mul(u.Y, v.Y)), GameMath.Ps2Mul(u.Z, v.Z));
        static float Sq(float x, float y, float z) => GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(x, x), GameMath.Ps2Mul(y, y)), GameMath.Ps2Mul(z, z));
        float n = GameMath.Ps2Sub(GameMath.Ps2Sub(D(b, p), D(a, p)), GameMath.Ps2Sub(D(b, a), D(a, a)));
        if (!(0f < n))
        {
            c = a;
            return Sq(GameMath.Ps2Sub(p.X, a.X), GameMath.Ps2Sub(p.Y, a.Y), GameMath.Ps2Sub(p.Z, a.Z));
        }
        float lx = GameMath.Ps2Sub(a.X, b.X), ly = GameMath.Ps2Sub(a.Y, b.Y), lz = GameMath.Ps2Sub(a.Z, b.Z);
        float l = Sq(lx, ly, lz);
        if (!(n < l))
        {
            c = b;
            return Sq(GameMath.Ps2Sub(p.X, b.X), GameMath.Ps2Sub(p.Y, b.Y), GameMath.Ps2Sub(p.Z, b.Z));
        }
        float inv = SegEps < l || l < -SegEps ? GameMath.Ps2Div(1f, l) : 0f;
        float k = GameMath.Ps2Mul(-inv, n);
        c = new Vector4(GameMath.Ps2Add(GameMath.Ps2Mul(lx, k), a.X), GameMath.Ps2Add(GameMath.Ps2Mul(ly, k), a.Y), GameMath.Ps2Add(GameMath.Ps2Mul(lz, k), a.Z), a.W);
        return MathF.Abs(GameMath.Ps2Add(GameMath.Ps2Mul(k, n), Sq(GameMath.Ps2Sub(p.X, a.X), GameMath.Ps2Sub(p.Y, a.Y), GameMath.Ps2Sub(p.Z, a.Z))));
    }

    private static float DistanceSq(Vector4 p, Vector4 q)
    {
        float dx = p.X - q.X, dy = p.Y - q.Y, dz = p.Z - q.Z;
        return dx * dx + dy * dy + dz * dz;
    }
}

// Amedo
public sealed class OrbitCamera : SubCamera
{
    public const uint BaseTable = 0x304D38, Table = 0x304B38;
    private static readonly float Eps = BitConverter.Int32BitsToSingle(0x312BCC76);
    private readonly uint _obj;

    public OrbitCamera(uint obj) : base(KindOrbit, 0f) => _obj = obj;

    public override float Compute_14(GameCamera cam, uint target, uint x, uint output)
    {
        var m = cam.M;
        var c = m.V(_obj + 0x30);
        var t = m.V(x + 0x40);
        var d = new Vector4(GameMath.Ps2Sub(t.X, c.X), GameMath.Ps2Sub(c.Y, c.Y), GameMath.Ps2Sub(t.Z, c.Z), 1f); // 2026-12-16
        float dist = GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(new Vector3(d.X, d.Y, d.Z))); // 2026-12-16
        float min = m.F(_obj + 0x14);
        float radius = GameMath.Ps2Add(m.F(_obj + 0x10), dist < min ? min : dist); // 2026-12-16
        float inv = GameMath.InvLength_11C030(Eps, d);
        static float P(float a, float inv, float r, float c) => GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Mul(a, inv), r), c); // 2026-12-16
        var eye = new Vector4(P(d.X, inv, radius, c.X), P(d.Y, inv, radius, c.Y), P(d.Z, inv, radius, c.Z), 1f); // 2026-12-16
        float near = m.F(_obj + 0x24), far = m.F(_obj + 0x20);
        float height;
        if (dist < near) height = m.F(_obj + 0x18);
        else if (far < dist) height = m.F(_obj + 0x1C);
        else height = GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(m.F(_obj + 0x1C), m.F(_obj + 0x18)), // 2026-12-16
            GameMath.Ps2Div(GameMath.Ps2Sub(dist, near), GameMath.Ps2Sub(far, near))), m.F(_obj + 0x18));
        eye.Y = GameMath.Ps2Add(t.Y, height); // 2026-12-16
        m.V(output, eye);
        return 0f;
    }

    public override void At_1C(GameCamera cam, float t, uint output) { }
}

public sealed class UnportedCamera : SubCamera
{
    private readonly string _compute, _at;

    public UnportedCamera(uint kind, string? why) : base(kind, 0f)
    {
        string what = why is null ? "" : $" ({why})";
        _compute = $"sub-camera 0x{kind:X} vt+0x14{what}";
        _at = $"sub-camera 0x{kind:X} vt+0x1C{what}";
    }

    public override float Compute_14(GameCamera cam, uint target, uint x, uint output)
    {
        cam.Missing(_compute);
        return 0f;
    }

    public override void At_1C(GameCamera cam, float t, uint output) => cam.Missing(_at);
}
