using System.Numerics;
using CrashEngine.Core;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Layout;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-27
public sealed class PathSpline
{
    private static readonly float Sixth     = BitConverter.Int32BitsToSingle(0x3E2AAAA6);
    private static readonly float NegSixth  = BitConverter.Int32BitsToSingle(unchecked((int)0xBE2AAAA6));
    private static readonly float Half      = BitConverter.Int32BitsToSingle(0x3EFFFFF9);
    private static readonly float NegHalf   = BitConverter.Int32BitsToSingle(unchecked((int)0xBEFFFFF9));
    private static readonly float NegOne    = BitConverter.Int32BitsToSingle(unchecked((int)0xBF7FFFF9));
    private static readonly float TwoThirds = BitConverter.Int32BitsToSingle(0x3F2AAAA6);
    private static readonly float EndSixth  = BitConverter.Int32BitsToSingle(0x3E2AAAAB);
    private static readonly float LengthStep = BitConverter.Int32BitsToSingle(0x3C23D70A);
    private static readonly float Refine    = BitConverter.Int32BitsToSingle(0x3F7F7CEE);
    private static readonly float BrentTol  = BitConverter.Int32BitsToSingle(0x3851B717);
    private const float Far = 1e30f;
    private const float TinySq = 2.4999998e-09f;
    private static readonly Matrix4x4 Basis = new(NegSixth, Half, NegHalf, Sixth, Half, NegOne, Half, 0f, NegHalf, 0f, Half, 0f, Sixth, TwoThirds, Sixth, 0f); // 2026-12-07

    public Vector4[] Points { get; } // 2026-12-16
    public float[] Lengths { get; }
    public float[] Steps { get; }
    public int Count => Points.Length;
    public int Segments => Points.Length - 3;
    public float TotalLength => Lengths[Segments - 1];

    private Vector4 _target, _best; // 2026-12-16
    private float _bestDist, _bestU; // 2026-12-16
    private int _segment = -1; // 2026-12-16

    private PathSpline(Vector4[] points, float[] lengths, float[] steps) // 2026-12-16
    {
        Points  = points;
        Lengths = lengths;
        Steps   = steps;
    }

    public static PathSpline? From(PS2AnyPath path)
    {
        int n = path.ParameterList.Count;
        if (path.PointList.Count < 4 || n < path.PointList.Count - 3) return null;
        var flat = new float[n * 2];
        for (int i = 0; i < n; i++)
        {
            flat[2 * i]     = path.ParameterList[i].X;
            flat[2 * i + 1] = path.ParameterList[i].Y;
        }
        var points = path.PointList.Select(p => new Vector4(p.X, p.Y, p.Z, p.W)).ToArray(); // 2026-12-16
        return new PathSpline(points, flat[..n], flat[n..]);
    }

    // Amedo 2026-09-29
    public static PathSpline? From(Vector3[] points, float[] flat) => From(Array.ConvertAll(points, p => new Vector4(p, 1f)), flat); // Amedo 2026-12-16

    // Amedo 2026-12-16
    public static PathSpline? From(Vector4[] points, float[] flat)
    {
        int n = flat.Length / 2;
        if (points.Length < 4 || n < points.Length - 3) return null;
        return new PathSpline(points, flat[..n], flat[n..(2 * n)]);
    }

    // Amedo 2026-12-16
    private static Vector3 Xyz(in Vector4 v) => new(v.X, v.Y, v.Z);

    // 2026-12-16
    private static float DistanceSq(in Vector4 a, in Vector4 b) => Ps2DistanceSq(Xyz(a), Xyz(b));

    // 2026-12-07
    private static Vector4 Weights_189240(float t)
    {
        float squared = Ps2Mul(t, t);
        return Transform_18E4F0(Basis, new Vector4(Ps2Mul(squared, t), squared, t, 1f));
    }

    // 2026-12-16
    private Vector4 Combine_188520(int seg, Vector4 w) =>
        new(Blend(Points[seg].X, Points[seg + 1].X, Points[seg + 2].X, Points[seg + 3].X, w),
            Blend(Points[seg].Y, Points[seg + 1].Y, Points[seg + 2].Y, Points[seg + 3].Y, w),
            Blend(Points[seg].Z, Points[seg + 1].Z, Points[seg + 2].Z, Points[seg + 3].Z, w), 1f);

    // 2026-12-07
    private static float Blend(float p0, float p1, float p2, float p3, Vector4 w) =>
        Ps2Add(Ps2Add(Ps2Add(Ps2Mul(p0, w.X), Ps2Mul(p1, w.Y)), Ps2Mul(p2, w.Z)), Ps2Mul(p3, w.W));

    // 2026-12-16
    public Vector4 PointAt(int seg, float t)
    {
        Vector4 a = Points[seg], b = Points[seg + 1], c = Points[seg + 2], d = Points[seg + 3];
        return TransformByRows_18E530(new Matrix4x4(a.X, a.Y, a.Z, a.W, b.X, b.Y, b.Z, b.W, c.X, c.Y, c.Z, c.W, d.X, d.Y, d.Z, d.W), Weights_189240(t));
    }

    // 2026-12-07
    public Vector3 TangentAt(int seg, float t)
    {
        float squared = Ps2Mul(t, t), half = Ps2Mul(squared, 0.5f), threeHalves = Ps2Add(squared, half);
        var d = Xyz(Combine_188520(seg, new Vector4(Ps2Sub(Ps2Sub(t, half), 0.5f), Ps2Sub(threeHalves, Ps2Add(t, t)), Ps2Add(Ps2Sub(t, threeHalves), 0.5f), half))); // 2026-12-16
        float lenSq = LengthSquared_18AE00(d);
        return Ps2Mul(d, TinySq < lenSq ? Ps2Div(1f, Ps2Sqrt(lenSq)) : 0f);
    }

    public float SegmentLength(int seg, float tEnd)
    {
        float length = 0f;
        if (!(0f <= tEnd)) return length;
        bool first = true;
        var prev = Vector4.Zero; // 2026-12-16
        for (float t = 0f; t <= tEnd; t = GameMath.Ps2Add(t, LengthStep))
        {
            var p = Combine_188520(seg, Weights_189240(t)); // 2026-12-16
            if (!first) length = Ps2Add(length, Ps2Sqrt(DistanceSq(p, prev))); // 2026-12-16
            first = false;
            prev  = p;
        }
        return length;
    }

    // 2026-12-07
    private float ShareAtDistance_189640(float distance, int seg, out Vector4 point) // 2026-12-16
    {
        float walked = 0f, share = 0f;
        bool started = false;
        Vector4 at; // 2026-12-16
        point = Vector4.Zero; // 2026-12-16
        while (true)
        {
            at = PointAt(seg, share);
            if (started)
            {
                walked = Ps2Add(walked, Ps2Sqrt(DistanceSq(at, point))); // 2026-12-16
                if (distance <= walked) break;
            }
            started = true;
            share = Ps2Add(share, LengthStep);
            point = at;
            if (!(share <= 1f)) break;
        }
        if (1f <= share)
        {
            share = 1f;
            point = at;
        }
        return share;
    }

    public Vector3 DirectionAt(float along)
    {
        int s = Locate(along, out float into);
        return TangentAt(s, ShareAtDistance_189640(into, s, out _)); // 2026-12-07
    }

    // Amedo 2026-09-29
    public Vector4 PositionAt_188CB0(float along) // 2026-12-16
    {
        int s = Locate(along, out float into);
        ShareAtDistance_189640(into, s, out var point); // 2026-12-07
        return point;
    }

    private int Locate(float along, out float into)
    {
        int segs = Segments;
        float target = Ps2Mul(Lengths[segs - 1], along); // 2026-12-07
        int s;
        if (target <= Lengths[0]) s = 0;
        else if (segs < 2 || Lengths[segs - 2] <= target) s = segs - 1; // Amedo 2026-12-16
        else
        {
            int idx = segs >> 1, step = idx;
            for (int guard = 0; ; guard++)
            {
                step >>= 1;
                if (step == 0) step = 1;
                if (target <= Lengths[idx] && Lengths[idx - 1] < target) break;
                idx += target < Lengths[idx] ? -step : step;
                if (guard > 64 || idx < 1 || idx > segs - 2) { idx = Math.Clamp(idx, 1, segs - 2); break; }
            }
            s = idx;
        }
        float segLen = s == 0 ? Lengths[0] : Ps2Sub(Lengths[s], Lengths[s - 1]); // 2026-12-07
        into = Ps2Sub(segLen, Ps2Sub(Lengths[s], target)); // 2026-12-07
        return s;
    }

    public float Closest(Vector3 p, out Vector3 point)
    {
        float along = Closest(new Vector4(p, 1f), out var q); // Amedo 2026-12-16
        point = Xyz(q); // Amedo 2026-12-16
        return along;
    }

    // 2026-12-16
    public float Closest(Vector4 p, out Vector4 point)
    {
        float bestD = Far, bestT = 0f;
        var bestP = Vector4.Zero; // 2026-12-16
        int bestSeg = -1;

        int near = 0;
        float nearD = DistanceSq(Points[0], p); // 2026-12-16
        for (int i = 1; i < Count; i++)
        {
            float d = DistanceSq(Points[i], p); // 2026-12-16
            if (d < nearD) { nearD = d; near = i; }
        }
        int first = near - 3, n = 4;
        if (first < 0) { n = near + 1; first = 0; }
        if (Segments < first + n) n -= first + n - Segments;
        for (int k = 0; k < n; k++, first++)
            if (SegmentClosest(p, first, ref bestD, ref bestP, ref bestT)) bestSeg = first;

        point = bestP;
        if (bestSeg < 0) return 0f;
        float along = Ps2Add(bestSeg != 0 ? Lengths[bestSeg - 1] : 0f, SegmentLength(bestSeg, bestT)); // 2026-12-07
        return Ps2Div(along, Lengths[Segments - 1]); // 2026-12-07
    }

    private bool SegmentClosest(Vector4 p, int seg, ref float resD, ref Vector4 resP, ref float resT) // 2026-12-16
    {
        float step = Steps[seg];
        bool found = false;

        Span<Vector4> differences = stackalloc Vector4[4]; // 2026-12-16
        StartDifferences_188F08(step, seg, differences); // 2026-12-07
        var start = differences[0]; // 2026-12-07
        _target = p; // 2026-12-16
        _best = start; // 2026-12-16
        _segment = seg;
        _bestU = 0f; // 2026-12-16
        _bestDist = DistanceSq(p, start); // 2026-12-16
        var c1 = Points[seg + 1];
        var c2 = Points[seg + 2];
        var c3 = Points[seg + 3];
        var end = new Vector4(Ps2Mul(Ps2Add(Ps2Add(c1.X, Ps2Mul(c2.X, 4f)), c3.X), EndSixth), // 2026-12-07
                              Ps2Mul(Ps2Add(Ps2Add(c1.Y, Ps2Mul(c2.Y, 4f)), c3.Y), EndSixth), // 2026-12-07
                              Ps2Mul(Ps2Add(Ps2Add(c1.Z, Ps2Mul(c2.Z, 4f)), c3.Z), EndSixth), c1.W); // 2026-12-16
        float endD = DistanceSq(p, end); // 2026-12-16
        if (endD < _bestDist) // 2026-12-16
        {
            _bestDist = endD; // 2026-12-16
            _best = end; // 2026-12-16
            _bestU = 1f; // 2026-12-16
        }

        float t = 0f;
        do
        {
            var s = differences[0]; // 2026-12-07
            float d = DistanceSq(p, s); // 2026-12-16
            if (0f < t && d < Ps2Mul(_bestDist, Refine)) // 2026-12-16
            {
                float x = t, fx = d;
                var distance = new DistanceAt { Spline = this };
                GameMath.FindMinimum_18EC40(ref distance, 4, BrentTol, BrentTol, 0f, 1f, ref x, ref fx, true);
                var q = Combine_188520(seg, Weights_189240(x)); // 2026-12-16
                _bestU = x; // 2026-12-16
                _best = q; // 2026-12-16
                _bestDist = fx; // 2026-12-16
                if (fx < resD)
                {
                    resP  = q;
                    found = true;
                    resD  = fx;
                    resT  = x;
                }
                return found;
            }
            if (d < resD)
            {
                found = true;
                resD  = d;
                resP  = s;
                resT  = t;
            }
            DifferencesStep_18E190(differences); // 2026-12-07
            t = GameMath.Ps2Add(t, step);
        } while (t < 1f);
        return found;
    }

    // 2026-12-07
    private void StartDifferences_188F08(float step, int seg, Span<Vector4> differences) // 2026-12-16
    {
        float squared = Ps2Mul(step, step), cubed = Ps2Mul(squared, step);
        Vector4 p0 = Points[seg], p1 = Points[seg + 1], p2 = Points[seg + 2], p3 = Points[seg + 3]; // 2026-12-16
        var x = BSplineDifferences(p0.X, p1.X, p2.X, p3.X, step, squared, cubed);
        var y = BSplineDifferences(p0.Y, p1.Y, p2.Y, p3.Y, step, squared, cubed);
        var z = BSplineDifferences(p0.Z, p1.Z, p2.Z, p3.Z, step, squared, cubed);
        differences[0] = new Vector4(x.X, y.X, z.X, p1.W); // 2026-12-16
        differences[1] = new Vector4(x.Y, y.Y, z.Y, 1f); // 2026-12-16
        differences[2] = new Vector4(x.Z, y.Z, z.Z, 1f); // 2026-12-16
        differences[3] = new Vector4(x.W, y.W, z.W, p2.W); // 2026-12-16
    }

    // 2026-12-07
    private static Vector4 BSplineDifferences(float p0, float p1, float p2, float p3, float step, float squared, float cubed)
    {
        float three0 = Ps2Mul(p0, 3f), three1 = Ps2Mul(p1, 3f), three2 = Ps2Mul(p2, 3f);
        float cubic = Ps2Mul(Ps2Mul(Ps2Add(Ps2Sub(Ps2Sub(three1, three2), p0), p3), EndSixth), cubed);
        float quadratic = Ps2Mul(Ps2Mul(Ps2Add(Ps2Sub(Ps2Sub(three0, three1), three1), three2), EndSixth), squared);
        float linear = Ps2Mul(Ps2Mul(Ps2Sub(three2, three0), EndSixth), step);
        float sixCubic = Ps2Mul(cubic, 6f);
        return new Vector4(Ps2Mul(Ps2Add(Ps2Add(Ps2Add(three1, p1), p0), p2), EndSixth), Ps2Add(Ps2Add(cubic, quadratic), linear),
                           Ps2Add(sixCubic, Ps2Add(quadratic, quadratic)), sixCubic);
    }

    // 2026-12-07
    private static void DifferencesStep_18E190(Span<Vector4> differences) // 2026-12-16
    {
        for (int row = 0; row < 3; row++)
        {
            Vector4 a = differences[row], b = differences[row + 1]; // 2026-12-16
            differences[row] = new Vector4(Ps2Add(a.X, b.X), Ps2Add(a.Y, b.Y), Ps2Add(a.Z, b.Z), a.W); // 2026-12-16
        }
    }

    private float Eval(float u) => DistanceSq(_target, Combine_188520(_segment, Weights_189240(u))); // 2026-12-16

    private struct DistanceAt : GameMath.IScalarFunction
    {
        public PathSpline Spline;
        public readonly float At(float u) => Spline.Eval(u);
    }
}
