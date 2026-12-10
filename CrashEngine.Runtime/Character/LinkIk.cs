using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Character;

// Amedo 2026-10-05
public sealed class LinkIk
{
    private const float RotEps = 5e-4f, ClampEps = 5e-5f, Tiny = 1e-10f, DirEps = 2.4999998e-09f;

    private static readonly float[] Lengths = { 0.37f, 0.3f, 0.9f, 0.256f, 0.29f };
    private static readonly float[] Angles = { -0.15707964f, -1.1780972f, 1.5707964f, 1.5707964f, 0.7853982f };
    private static readonly (float Min, float Max)[] Limits =
    {
        (-1.2566371f, -0.31415927f), (-2.5132742f, -0.62831855f), (0f, 2.3561945f), (1.2566371f, 1.8849558f), (0.15707964f, 1.4137167f),
    };

    private sealed class Joint
    {
        public Joint? Next, Parent;
        public float X, Y, Len;
        public float LocalCos, LocalSin, AbsCos, AbsSin;
        public bool Limited;
        public byte TurnScaled_38 = 0; // 2026-12-10
        public float TurnShare_3C = 0f; // 2026-12-10
        public float MinCos, MinSin, MaxCos, MaxSin;
    }

    private Joint? _head;
    private Vector3 _origin, _dir;
    private float _endX, _endY, _targetX, _targetY;

    public static LinkIk Create_14D680()
    {
        var ik = new LinkIk();
        Joint? tail = null;
        for (int i = 0; i < Lengths.Length; i++)
        {
            var j = new Joint { Parent = tail, Len = Lengths[i] };
            (j.LocalCos, j.LocalSin) = GameMath.CosSin_18B918(GameMath.FromValue_11BFA0(Angles[i], 0));
            Fk_18B408(j);
            if (tail is null) ik._head = j;
            else tail.Next = j;
            tail = j;
        }
        for (int i = 0; i < Limits.Length; i++) ik.SetLimits_181D20(i + 1, Limits[i].Min, Limits[i].Max);
        return ik;
    }

    public void Solve(Vector3 start, Vector3 target, Vector3[] points)
    {
        Setup_18B0F0(start, target);
        Output_18B290(DirEps, points, 2);
    }

    private void SetLimits_181D20(int index, float min, float max)
    {
        var j = _head!;
        for (int i = 1; i < index; i++) j = j.Next!;
        var (c, s) = GameMath.CosSin_18B918(GameMath.FromValue_11BFA0(min, 0));
        Normalize_18C548(ref s, ref c, RotEps);
        j.MinSin = s;
        j.MinCos = c;
        (c, s) = GameMath.CosSin_18B918(GameMath.FromValue_11BFA0(max, 0));
        Normalize_18C548(ref s, ref c, RotEps);
        j.MaxSin = s;
        j.MaxCos = c;
        j.Limited = true;
    }

    private void Setup_18B0F0(Vector3 start, Vector3 target)
    {
        _origin = start;
        var d = new Vector3(target.X - start.X, 0f, target.Z - start.Z);
        _dir = d * GameMath.InvLength_11C030(DirEps, new Vector4(d, 0f));
        var t = target - _origin;
        _targetX = t.X * _dir.X + t.Y * _dir.Y + t.Z * _dir.Z;
        _targetY = t.Y;
    }

    private int Output_18B290(float tol, Vector3[] points, int iterations)
    {
        int n = RunIkSolver_18B6E0(iterations, tol); // 2026-12-10
        int k = 0;
        for (var j = _head!; j.Next is { } next; j = next)
            points[k++] = _dir * next.X + new Vector3(0f, next.Y, 0f) + _origin;
        points[k] = _dir * _endX + new Vector3(0f, _endY, 0f) + _origin;
        return n;
    }

    private static float Inv(float l) => Tiny < l || l < -Tiny ? GameMath.Ps2Div(1f, l) : 0f; // Amedo 2026-11-21

    private int Ccd_182378(int iterations, float tol)
    {
        var head = _head!;
        float dx = _targetX - head.X, dy = _targetY - head.Y;
        float sum = 0f;
        var last = head;
        for (var j = head; j is not null; j = j.Next)
        {
            sum += j.Len;
            last = j;
        }
        int done = 0;
        if (dx * dx + dy * dy < sum * sum)
        {
            var j = last;
            while (0 < iterations)
            {
                float ex = last.Len * last.AbsCos + last.X, ey = last.Len * last.AbsSin + last.Y;
                _endX = ex;
                _endY = ey;
                float rx = _targetX - ex, ry = _targetY - ey;
                if (rx * rx + ry * ry <= tol * (_targetX * ex + _targetY * ey)) break;
                float ax = _targetX - j.X, ay = _targetY - j.Y;
                float bx = ex - j.X, by = ey - j.Y;
                float ia = Inv(MathF.Sqrt(ax * ax + ay * ay));
                ax *= ia;
                ay *= ia;
                float ib = Inv(MathF.Sqrt(bx * bx + by * by));
                bx *= ib;
                by *= ib;
                float s = bx * ay - by * ax, c = bx * ax + by * ay;
                float il = Inv(MathF.Sqrt(s * s + c * c));
                if (0f < il) Rotate_18B4A0(j, s * il, c * il);
                Normalize_18C548(ref j.LocalSin, ref j.LocalCos, RotEps);
                for (var k = j; k is not null; k = k.Next) Fk_18B408(k);
                if (j != head) j = j.Parent!;
                else
                {
                    done++;
                    j = last;
                }
                if (done >= iterations) break;
            }
        }
        else
        {
            float c = head.AbsCos, s = head.AbsSin;
            float rs = -dx * s + dy * c, rc = dx * c + dy * s;
            float il = Inv(MathF.Sqrt(rs * rs + rc * rc));
            if (0f < il) Rotate_18B4A0(head, rs * il, rc * il);
            for (var k = head.Next; k is not null; k = k.Next)
            {
                k.LocalCos = 1f;
                k.LocalSin = 0f;
            }
        }
        for (var k = head; k is not null; k = k.Next) Fk_18B408(k);
        _endX = last.Len * last.AbsCos + last.X;
        _endY = last.Len * last.AbsSin + last.Y;
        return done;
    }

    // 2026-12-10
    private static void SinCosTimes_183ED0(ref float sine, ref float cosine, uint times)
    {
        switch (times)
        {
            case 0:
                sine = 0f;
                cosine = 1f;
                break;
            case 2:
                float twice = GameMath.Ps2Add(cosine, cosine);
                sine = GameMath.Ps2Mul(sine, twice);
                cosine = GameMath.Ps2Sub(GameMath.Ps2Mul(cosine, twice), 1f);
                break;
            case 3:
                float s3 = sine;
                sine = GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Mul(s3, -4f), GameMath.Ps2Mul(s3, s3)), GameMath.Ps2Mul(s3, 3f));
                float c3 = cosine;
                cosine = GameMath.Ps2Sub(GameMath.Ps2Mul(GameMath.Ps2Mul(c3, 4f), GameMath.Ps2Mul(c3, c3)), GameMath.Ps2Mul(c3, 3f));
                break;
            case 4:
                float s4 = sine, c4 = cosine;
                float fourSineCosine = GameMath.Ps2Mul(GameMath.Ps2Mul(c4, 4f), s4);
                float cosineSquared = GameMath.Ps2Mul(c4, c4);
                float newCosine = GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(GameMath.Ps2Mul(cosineSquared, cosineSquared), cosineSquared), 8f), 1f);
                sine = GameMath.Ps2Sub(fourSineCosine, GameMath.Ps2Mul(GameMath.Ps2Add(fourSineCosine, fourSineCosine), GameMath.Ps2Mul(s4, s4)));
                cosine = newCosine;
                Normalize_18C548(ref sine, ref cosine, 2.4999998e-09f);
                break;
        }
    }

    // 2026-12-10
    private static void ScaleIkTurn_184020(ref float sine, ref float cosine, int terms, float share)
    {
        int count = terms << 1;
        float shareSquared = GameMath.Ps2Mul(share, share);
        int angle = GameMath.Atan2_182918(sine, cosine);
        float multipleSine = sine, multipleCosine = cosine;
        int shareOfHalfTurn = GameMath.FromValue_11BFA0(GameMath.Ps2Mul(share, 3.1415927f), 0);
        var (_, shareSine) = GameMath.CosSin_18B918(shareOfHalfTurn);
        float scale = GameMath.Ps2Mul(shareSine, 0.63661975f);
        sine = 0f;
        cosine = GameMath.Ps2Div(0.5f, share);
        float sign = 1f;
        for (int term = 1; term <= count; term++)
        {
            SinCosTimes_183ED0(ref multipleSine, ref multipleCosine, (uint)term);
            float inverse = GameMath.Ps2Div(1f, GameMath.Ps2Sub(GameMath.CvtSW(term * term), shareSquared));
            sine = GameMath.Ps2Add(sine, GameMath.Ps2Mul(sign, GameMath.Ps2Mul(GameMath.Ps2Mul(GameMath.CvtSW(term), multipleSine), inverse)));
            cosine = GameMath.Ps2Add(cosine, GameMath.Ps2Mul(sign, GameMath.Ps2Mul(GameMath.Ps2Mul(share, multipleCosine), inverse)));
            sign = -sign;
        }
        sine = GameMath.Ps2Mul(sine, scale);
        cosine = GameMath.Ps2Mul(cosine, scale);
        Normalize_18C548(ref sine, ref cosine, 2.4999998e-09f);
        int scaled = GameMath.Trunc(GameMath.Ps2Mul(GameMath.CvtSW(angle), share));
        var (scaledCosine, scaledSine) = GameMath.CosSin_18B918(scaled);
        sine = scaledSine;
        cosine = scaledCosine;
    }

    // 2026-12-10
    private int RunIkSolver_18B6E0(int iterations, float tol) => Ccd_182378(iterations, tol);

    private static void Rotate_18B4A0(Joint j, float s, float c)
    {
        if (j.TurnScaled_38 != 0) // 2026-12-10
        {
            float scaledSine = s, scaledCosine = c; // 2026-12-10
            ScaleIkTurn_184020(ref scaledSine, ref scaledCosine, 2, j.TurnShare_3C); // 2026-12-10
        }
        Rotate_18C670(ref j.LocalSin, ref j.LocalCos, s, c, RotEps);
        Clamp_181EF0(j, ref j.LocalSin, ref j.LocalCos, ClampEps);
    }

    private static void Fk_18B408(Joint j)
    {
        j.AbsCos = j.LocalCos;
        j.AbsSin = j.LocalSin;
        if (j.Parent is not { } p) return;
        Rotate_18C670(ref j.AbsSin, ref j.AbsCos, p.AbsSin, p.AbsCos, RotEps);
        j.X = p.Len * p.AbsCos + p.X;
        j.Y = p.Len * p.AbsSin + p.Y;
    }

    private static void Rotate_18C670(ref float sin, ref float cos, float s, float c, float eps)
    {
        float nc = GameMath.Ps2Sub(GameMath.Ps2Mul(cos, c), GameMath.Ps2Mul(sin, s)), ns = GameMath.Ps2Add(GameMath.Ps2Mul(cos, s), GameMath.Ps2Mul(sin, c)); // Amedo 2026-11-21
        cos = nc;
        sin = ns;
        Normalize_18C548(ref sin, ref cos, eps);
    }

    private static void Normalize_18C548(ref float sin, ref float cos, float eps)
    {
        float l2 = GameMath.Ps2Add(GameMath.Ps2Mul(sin, sin), GameMath.Ps2Mul(cos, cos)), e = GameMath.Ps2Sub(l2, 1f); // Amedo 2026-11-21
        if (GameMath.Ps2Mul(e, e) <= eps) return;
        float inv = Inv(GameMath.Ps2Sqrt(l2));
        sin = GameMath.Ps2Mul(sin, inv);
        cos = GameMath.Ps2Mul(cos, inv);
    }

    private static void Clamp_181EF0(Joint j, ref float sin, ref float cos, float eps)
    {
        if (!j.Limited) return;
        float s = sin, c = cos;
        if (-eps <= c * j.MaxSin - s * j.MaxCos && c * j.MinSin - s * j.MinCos <= eps) return;
        float k = j.MinCos * j.MaxCos + j.MinSin * j.MaxSin + 1f;
        k = eps < k || k < -eps ? 1f / k : 0f;
        k = MathF.Sqrt(k) * 0.70710677f;
        float bs, bc;
        if (0f < k)
        {
            bs = (j.MinSin + j.MaxSin) * k;
            bc = (j.MinCos + j.MaxCos) * k;
            if (j.MinCos * j.MaxSin - j.MinSin * j.MaxCos < -eps)
            {
                bs = -bs;
                bc = -bc;
            }
        }
        else
        {
            bs = j.MinCos;
            bc = -j.MinSin;
        }
        float anti = c * -bs - s * -bc;
        if (-eps <= anti && anti <= eps)
        {
            sin = bs;
            cos = bc;
            return;
        }
        if (-eps <= c * j.MinSin - s * j.MinCos && anti <= eps)
        {
            sin = j.MinSin;
            cos = j.MinCos;
            return;
        }
        if (-eps <= anti && c * j.MaxSin - s * j.MaxCos <= eps)
        {
            sin = j.MaxSin;
            cos = j.MaxCos;
            return;
        }
        sin = bs;
        cos = bc;
    }
}
