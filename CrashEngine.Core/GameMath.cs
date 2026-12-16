using System.Numerics;
using System.Runtime.CompilerServices;

namespace CrashEngine.Core;

// Amedo
public static partial class GameMath
{
    public const float UnitToRad = 9.58738e-5f;
    public const float RadToUnit = 10430.378f;
    public const float TickToSec = 1f / 9000f;
    public const float SecToTick = 9000f;
    public static readonly Vector4 DefaultBoxMin_3234D0 = new(0f, 0f, 0f, 1f); // 2026-12-07

    public static int Trunc(float f)
    {
        if (float.IsNaN(f)) return BitConverter.SingleToInt32Bits(f) < 0 ? int.MinValue : int.MaxValue; // 2026-12-16
        if (f >= 2147483648f) return int.MaxValue; // 2026-12-16
        if (f <= -2147483648f) return int.MinValue;
        return (int)f;
    }

    public static int Wrap16(int a) => ((a + 0x8000) & 0xFFFF) - 0x8000;

    // Amedo 2026-12-09
    public static float ZeroDenormal(float f) => (BitConverter.SingleToUInt32Bits(f) & 0x7F800000u) == 0 ? (float.IsNegative(f) ? -0f : 0f) : f;

    // Amedo 2026-12-06
    public static float CvtSW(int v)
    {
        uint m = v < 0 ? (uint)(-(long)v) : (uint)v;
        int bits = 32 - BitOperations.LeadingZeroCount(m);
        if (bits > 24) m = (m >> (bits - 24)) << (bits - 24);
        return v < 0 ? -(float)m : m;
    }

    // 2026-12-06
    public static void HalfAngleSinCos_18C488(ref float sine, ref float cosine)
    {
        if (sine < 0f)
        {
            sine = Ps2Sqrt(Ps2Mul(Ps2Sub(1f, cosine), 0.5f)); // 2026-12-06
            cosine = -Ps2Sqrt(Ps2Mul(Ps2Add(cosine, 1f), 0.5f)); // 2026-12-06
            return;
        }
        sine = Ps2Sqrt(Ps2Mul(Ps2Sub(1f, cosine), 0.5f)); // 2026-12-06
        cosine = Ps2Sqrt(Ps2Add(Ps2Mul(cosine, 0.5f), 0.5f)); // 2026-12-06
    }

    // 2026-12-06
    public static float HalfLifeShare_18C900(float halfLife, float seconds) => Exp_2C15F8(Ps2Div(Ps2Mul(seconds, -0.6931472f), halfLife));

    private static float Bits(uint u) => BitConverter.UInt32BitsToSingle(u);

    // 2026-12-06
    public static float Exp_2C15F8(float x) => Exp_2C1770(x);

    // 2026-12-06
    public static float Exp_2C1770(float x)
    {
        uint bits = BitConverter.SingleToUInt32Bits(x);
        int xsb = (int)(bits >> 31);
        uint hx = bits & 0x7FFFFFFFu;
        int k;
        float hi = 0f, lo = 0f;
        if (0x42B17217u < hx)
        {
            if (0x7F800000u < hx) return Ps2Add(x, x);
            if (hx == 0x7F800000u) return xsb == 0 ? x : 0f;
            if (Bits(0x42B17180) < x) return Bits(0x7F800000);
            if (x < Bits(0xC2CFF1B5)) return 0f;
        }
        if (0x3EB17218u < hx)
        {
            if (!(0x3F851591u < hx))
            {
                hi = Ps2Sub(x, xsb == 0 ? Bits(0x3F317180) : Bits(0xBF317180));
                lo = xsb == 0 ? Bits(0x3717F7D1) : Bits(0xB717F7D1);
                k = 1 - xsb - xsb;
            }
            else
            {
                k = Trunc(Ps2Add(Ps2Mul(x, Bits(0x3FB8AA3B)), xsb == 0 ? 0.5f : -0.5f));
                float t = CvtSW(k);
                hi = Ps2Sub(x, Ps2Mul(t, Bits(0x3F317180)));
                lo = Ps2Mul(t, Bits(0x3717F7D1));
            }
            x = Ps2Sub(hi, lo);
        }
        else if (0x317FFFFFu < hx) k = 0;
        else if (1f < Ps2Add(x, Bits(0x7149F2CA))) return Ps2Add(x, 1f);
        else k = 0;
        float tt = Ps2Mul(x, x);
        float p = Ps2Mul(tt, Bits(0x3331BB4C));
        p = Ps2Mul(tt, Ps2Add(p, Bits(0xB5DDEA0E)));
        p = Ps2Mul(tt, Ps2Add(p, Bits(0x388AB355)));
        p = Ps2Mul(tt, Ps2Add(p, Bits(0xBB360B61)));
        p = Ps2Mul(tt, Ps2Add(p, Bits(0x3E2AAAAB)));
        float c = Ps2Sub(x, p);
        if (k == 0) return Ps2Sub(1f, Ps2Sub(Ps2Div(Ps2Mul(x, c), Ps2Sub(c, 2f)), x));
        float y = Ps2Sub(1f, Ps2Sub(Ps2Sub(lo, Ps2Div(Ps2Mul(x, c), Ps2Sub(2f, c))), hi));
        uint yb = BitConverter.SingleToUInt32Bits(y);
        if (!(k < -125)) return Bits(unchecked(yb + (uint)(k << 23)));
        return Ps2Mul(Bits(unchecked(yb + (uint)((k + 100) << 23))), Bits(0x0D800000));
    }

    // 2026-12-06
    public static float PositivePart_18C438(float value, float scale)
    {
        if (0f > value) return 0f;
        if (value > 0f) return value;
        return Ps2Mul(value, scale); // 2026-12-06
    }

    // 2026-12-14
    public static float OverlappingRangesSpan_18C628(float firstLow, float firstHigh, float secondLow, float secondHigh)
    {
        if (!(secondLow < firstHigh) || !(firstLow < secondHigh)) return 0f;
        return MathF.Abs(Ps2Sub(Ps2Min(secondLow, firstLow), Ps2Max(secondHigh, firstHigh)));
    }

    // 2026-12-06
    public static int NextPowerOfTwo_2C6A00(int value)
    {
        int power = 1;
        if (1 < value)
        {
            power = 2;
            while (power < value) power <<= 1;
        }
        return power;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)] // Amedo 2026-12-07
    public static float Ps2Add(float a, float b)
    {
        double s = (double)a + b;
        if ((BitConverter.DoubleToInt64Bits(s) & 0x1FFFFFFF) != 0) return Chop(s, 0.0); // Amedo 2026-12-07
        double bv = s - a;
        double e = (a - (s - bv)) + (b - bv);
        return Chop(s, e);
    }

    public static float Ps2Sub(float a, float b) => Ps2Add(a, -b);

    [MethodImpl(MethodImplOptions.AggressiveInlining)] // Amedo 2026-12-07
    public static float Ps2Mul(float a, float b) => Chop((double)a * b, 0.0);

    // Amedo 2026-12-06
    public static float Ps2Mul(int a, float b) => Ps2Mul(CvtSW(a), b);

    // Amedo 2026-11-21
    public static float Ps2Div(float a, float b)
    {
        if (b == 0f) return a == 0f ? 0f : (a < 0f) != float.IsNegative(b) ? -float.MaxValue : float.MaxValue; // Amedo 2026-11-21
        double q = (double)a / b;
        return Chop(q, (BitConverter.DoubleToInt64Bits(q) & 0x1FFFFFFF) == 0 ? Math.FusedMultiplyAdd(-q, b, a) / b : 0.0); // Amedo 2026-12-07
    }

    // Amedo 2026-12-13
    public static float Ps2Max(float a, float b)
    {
        int x = BitConverter.SingleToInt32Bits(a), y = BitConverter.SingleToInt32Bits(b);
        return BitConverter.Int32BitsToSingle(x < 0 && y < 0 ? Math.Min(x, y) : Math.Max(x, y));
    }

    // Amedo 2026-12-13
    public static float Ps2Min(float a, float b)
    {
        int x = BitConverter.SingleToInt32Bits(a), y = BitConverter.SingleToInt32Bits(b);
        return BitConverter.Int32BitsToSingle(x < 0 && y < 0 ? Math.Max(x, y) : Math.Min(x, y));
    }

    // 2026-12-03
    public static int EeDiv(int a, int b) => b == 0 ? (a < 0 ? 1 : -1) : b == -1 ? unchecked(-a) : a / b;

    // 2026-12-03
    public static int EeRem(int a, int b) => b == 0 ? a : b == -1 ? 0 : a % b;

    public static float Ps2Sqrt(float a)
    {
        a = MathF.Abs(a); // Amedo 2026-11-21
        if (!(0f < a)) return 0f;
        float f = (float)Math.Sqrt(a);
        return BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(f) - ((double)f * f > a ? 1 : 0)); // Amedo 2026-12-07
    }

    public static Vector3 Ps2Add(Vector3 a, Vector3 b) => new(Ps2Add(a.X, b.X), Ps2Add(a.Y, b.Y), Ps2Add(a.Z, b.Z));
    public static Vector3 Ps2Sub(Vector3 a, Vector3 b) => new(Ps2Sub(a.X, b.X), Ps2Sub(a.Y, b.Y), Ps2Sub(a.Z, b.Z)); // 2026-12-03
    public static Vector3 Ps2Mul(Vector3 a, float s) => new(Ps2Mul(a.X, s), Ps2Mul(a.Y, s), Ps2Mul(a.Z, s)); // 2026-12-03

    public static float Ps2Distance(Vector3 a, Vector3 b) => Ps2Sqrt(Ps2DistanceSq(a, b)); // 2026-12-07

    // 2026-12-07
    public static float Ps2DistanceSq(Vector3 a, Vector3 b)
    {
        float dx = Ps2Sub(a.X, b.X), dy = Ps2Sub(a.Y, b.Y), dz = Ps2Sub(a.Z, b.Z);
        return Ps2Add(Ps2Add(Ps2Mul(dx, dx), Ps2Mul(dy, dy)), Ps2Mul(dz, dz));
    }

    // Amedo 2026-11-21
    public static float Ps2Rsqrt(float a, float b) => Ps2Div(a, Ps2Sqrt(b));

    // Amedo 2026-12-07
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Chop(double s, double e)
    {
        long db = BitConverter.DoubleToInt64Bits(s);
        int exp = (int)((db >> 52) & 0x7FF) - 896;
        if ((uint)(exp - 1) >= 253u) return ChopRare(s, e);
        int fb = (int)((db >> 32) & 0x80000000L) | (exp << 23) | (int)((db >> 29) & 0x7FFFFF);
        return BitConverter.Int32BitsToSingle(fb - ((db & 0x1FFFFFFF) == 0 && e != 0.0 && (BitConverter.DoubleToInt64Bits(e) ^ db) < 0 ? 1 : 0));
    }

    [MethodImpl(MethodImplOptions.NoInlining)] // Amedo 2026-12-07
    private static float ChopRare(double s, double e)
    {
        float f = (float)s;
        if (f == 0f) return f;
        if (float.IsInfinity(f)) return f > 0f ? float.MaxValue : -float.MaxValue; // Amedo 2026-11-21
        if (MathF.Abs(f) < 1.17549435E-38f) return f < 0f ? -0f : 0f; // Amedo 2026-11-21
        double over = ((double)f - s) - e;
        if (f > 0f ? over > 0.0 : over < 0.0) f = f > 0f ? MathF.BitDecrement(f) : MathF.BitIncrement(f);
        return f;
    }

    // Amedo
    public static (float Sin, float Cos) SinCosVu0_2E4C30(float rad) => (CosVu0(Ps2Sub(rad, 1.570796f)), CosVu0(rad)); // Amedo 2026-11-21

    // Amedo 2026-11-21
    private static float CosVu0(float v)
    {
        v = MathF.Abs(v);
        float acc = Ps2Mul(v, -0.159155f);
        acc = Ps2Sub(acc, 12582912f);
        acc = Ps2Add(acc, 12582912f);
        acc = Ps2Sub(acc, Ps2Mul(v, -0.159155f));
        float t = Ps2Sub(MathF.Abs(Ps2Sub(acc, 0.5f)), 0.25f);
        float t2 = Ps2Mul(t, t);
        float a5 = Ps2Mul(t, -76.57496f), a4 = Ps2Mul(t, -41.341675f), a1 = Ps2Mul(t, 81.602226f);
        float t4 = Ps2Mul(t2, t2);
        a5 = Ps2Mul(a5, t2);
        acc = Ps2Mul(a4, t2);
        float a3 = Ps2Mul(t, 39.710659f);
        float t8 = Ps2Mul(t4, t4);
        acc = Ps2Add(acc, Ps2Mul(a5, t4));
        acc = Ps2Add(acc, Ps2Mul(a1, t4));
        acc = Ps2Add(acc, Ps2Mul(t, 6.283185f));
        return Ps2Add(acc, Ps2Mul(a3, t8));
    }

    public static (float Sin, float Cos) SinCos(float rad) => SinCosVu0_2E4C30(rad); // Amedo

    // Amedo
    public static (float Cos, float Sin) CosSin_18B918(int angle)
    {
        var (s, c) = SinCos(Ps2Mul(CvtSW(angle), UnitToRad)); // Amedo 2026-12-06
        return (c, s);
    }

    // 2026-12-06
    public static float Tan_18B968(int angle)
    {
        var (s, c) = SinCos(Ps2Mul(CvtSW(angle), UnitToRad));
        if (c == 0f) return 0f < s ? 1e30f : -1e30f;
        return Ps2Div(s, c);
    }

    // Amedo
    public static float Sin_18B8C0(int angle) => CosSin_18B918(angle).Sin;

    // Amedo
    public static float Cos_18B8E8(int angle) => CosSin_18B918(angle).Cos;

    public static int FromValue_11BFA0(float value, int mode) => Trunc(Ps2Mul(value, mode switch // 2026-12-06
    {
        1 => 182.04445f,
        2 => 65536f,
        _ => RadToUnit,
    }));

    // Amedo 2026-10-02
    public static int Acos_18B738(float x)
    {
        float ax = MathF.Abs(x), rest = Ps2Sub(1f, ax); // Amedo 2026-11-21
        if (rest < 0f) rest = 0f;
        float a = Ps2Mul(Ps2Add(Ps2Mul(Ps2Sub(Ps2Mul(Ps2Add(Ps2Mul(ax, -0.0187293f), 0.074261f), ax), 0.2121144f), ax), 1.5707288f), Ps2Sqrt(rest));
        if (x < 0f) a = Ps2Sub(3.1415927f, a);
        return Trunc(Ps2Mul(a, RadToUnit));
    }

    // Amedo
    public static int Asin16_18B7F8(float x)
    {
        float a = MathF.Abs(x);
        float t = Ps2Sub(1f, a); // Amedo 2026-11-21
        if (t < 0f) t = 0f;
        float r = Ps2Sub(1.5707964f, Ps2Mul(Ps2Sqrt(t), Ps2Add(Ps2Mul(Ps2Sub(Ps2Mul(Ps2Add(Ps2Mul(a, -0.0187293f), 0.074261f), a), 0.2121144f), a), 1.5707288f)));
        if (x < 0f) r = -r;
        return Trunc(Ps2Mul(r, RadToUnit));
    }

    // Amedo
    public static int Atan2_182918(float y, float x)
    {
        // Amedo 2026-11-21
        float r = Ps2Sqrt(Ps2Add(Ps2Mul(x, x), Ps2Mul(y, y)));
        float s = Ps2Add(r, x);
        if (!(0f < s)) return 0x8000;
        float t = Ps2Div(y, s);
        float t2 = Ps2Mul(t, t);
        float p;
        if (t2 < 1f) p = Ps2Mul(Ps2Add(Ps2Mul(Ps2Sub(Ps2Mul(Ps2Add(Ps2Mul(Ps2Sub(Ps2Mul(t2, 0.0208351f), 0.085133f), t2), 0.180141f), t2), 0.3302995f), t2), 0.999866f), t);
        else
        {
            float u = Ps2Div(1f, t);
            float u2 = Ps2Mul(u, u);
            p = Ps2Mul(Ps2Add(Ps2Mul(Ps2Sub(Ps2Mul(Ps2Add(Ps2Mul(Ps2Sub(Ps2Mul(u2, 0.0208351f), 0.085133f), u2), 0.180141f), u2), 0.3302995f), u2), 0.999866f), u);
            p = 0f < t ? Ps2Sub(1.5707964f, p) : Ps2Sub(-1.5707964f, p);
        }
        int half = Trunc(Ps2Mul(p, RadToUnit));
        float h = Ps2Mul(half, UnitToRad);
        return Trunc(Ps2Mul(Ps2Add(h, h), RadToUnit));
    }

    public static int AddRadiansToAngle_15DE60(int angle, float radians) => angle + Trunc(Ps2Mul(radians, RadToUnit)); // 2026-12-15
    public static int Scale_15DE90(float k, int units) => Trunc(Ps2Mul(units, k)); // 2026-12-06
    public static int Divide_11C008(float k, int units) => Trunc(Ps2Div(CvtSW(units), k)); // 2026-12-06

    public static float LengthSq3(Vector4 v) => v.X * v.X + v.Y * v.Y + v.Z * v.Z;

    // Amedo
    public static float InvLength_11C030(float eps, float x, float y, float z)
    {
        float l = Ps2Add(Ps2Add(Ps2Mul(x, x), Ps2Mul(y, y)), Ps2Mul(z, z)); // Amedo 2026-11-21
        return eps < l ? Ps2Div(1f, Ps2Sqrt(l)) : 0f;
    }

    public static float InvLength_11C030(float eps, Vector4 v) => InvLength_11C030(eps, v.X, v.Y, v.Z); // Amedo

    public static float InverseLength(Vector3 v) => InvLength_11C030(2.4999998e-09f, v.X, v.Y, v.Z);

    public static float Dot(Vector3 a, Vector3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

    // 2026-12-07
    public static float Ps2Dot(in Vector3 a, in Vector3 b) => Ps2Add(Ps2Add(Ps2Mul(a.X, b.X), Ps2Mul(a.Y, b.Y)), Ps2Mul(a.Z, b.Z));

    // 2026-12-13
    public static void RemoveAlong_18DB80(ref Vector3 v, in Vector3 axis, float keep, bool unit)
    {
        float along = Ps2Dot(v, axis);
        if (along == 0f) return;
        var cut = Ps2Mul(axis, Ps2Sub(1f, keep));
        if (!unit)
        {
            float square = Ps2Dot(axis, axis);
            along = Ps2Mul(along, 2.4999998e-09f < square ? Ps2Div(1f, square) : 0f);
        }
        v = Ps2Sub(v, Ps2Mul(cut, along));
    }

    // 2026-12-07
    public static Vector3 Ps2Cross(in Vector3 a, in Vector3 b) =>
        new(Ps2Sub(Ps2Mul(a.Y, b.Z), Ps2Mul(a.Z, b.Y)), Ps2Sub(Ps2Mul(a.Z, b.X), Ps2Mul(a.X, b.Z)), Ps2Sub(Ps2Mul(a.X, b.Y), Ps2Mul(a.Y, b.X)));

    public static float DistanceSq(Vector3 a, Vector3 b)
    {
        float x = a.X - b.X, y = a.Y - b.Y, z = a.Z - b.Z;
        return x * x + y * y + z * z;
    }

    public static float LengthSquared(Vector3 v) => v.X * v.X + v.Y * v.Y + v.Z * v.Z;

    // 2026-12-07
    public static float LengthSquared_18AE00(Vector3 v) => Ps2Add(Ps2Add(Ps2Mul(v.X, v.X), Ps2Mul(v.Y, v.Y)), Ps2Mul(v.Z, v.Z));

    public static float Length(Vector3 v) => MathF.Sqrt(LengthSquared(v));

    public static float Distance(Vector3 a, Vector3 b) => MathF.Sqrt(DistanceSq(a, b));

    public static Vector3 Normalize(Vector3 v)
    {
        float length = Length(v);
        return new Vector3(v.X / length, v.Y / length, v.Z / length);
    }

    public static float LengthSquared(Vector2 v) => v.X * v.X + v.Y * v.Y;

    public static float Length(Vector2 v) => MathF.Sqrt(LengthSquared(v));

    public static float DistanceSq(Vector2 a, Vector2 b)
    {
        float x = a.X - b.X, y = a.Y - b.Y;
        return x * x + y * y;
    }

    public static float Distance(Vector2 a, Vector2 b) => MathF.Sqrt(DistanceSq(a, b));

    public static Vector2 Normalize(Vector2 v)
    {
        float length = Length(v);
        return new Vector2(v.X / length, v.Y / length);
    }

    public static float LengthSquared(Vector4 v) => v.LengthSquared();

    public static float Length(Vector4 v) => v.Length();

    public static float LengthSquared(Quaternion q) => q.LengthSquared();

    public static float Length(Quaternion q) => q.Length();

    // Amedo
    public static int SolveQuadratic_18C2E8(float a, float b, float c, Span<float> roots)
    {
        float disc = Ps2Sub(Ps2Mul(b, b), Ps2Mul(a, Ps2Mul(c, 4f))); // 2026-12-06
        if (disc < 0f)
        {
            roots[0] = 0f;
            roots[1] = 0f;
            return 0;
        }
        float sign = b < 0f ? -1f : 1f;
        float q = Ps2Mul(Ps2Add(b, Ps2Mul(sign, Ps2Sqrt(disc))), -0.5f); // 2026-12-06
        int n = 0;
        if (a != 0f) roots[n++] = Ps2Div(q, a); // 2026-12-06
        if (q != 0f) roots[n++] = Ps2Div(c, q); // 2026-12-06
        return n;
    }

    public interface IScalarFunction
    {
        float At(float x);
    }

    public static int FindMinimum_18EC40<TF>(ref TF f, int iterations, float tolAbs, float tolRel, float a, float b, ref float x, ref float fx, bool haveFx)
        where TF : struct, IScalarFunction
    {
        float v = x, w = x;
        if (!haveFx) fx = f.At(x);
        float fv = fx, fw = fx;
        float d = 0f, eStep = 0f;
        if (iterations <= 0) return -1;
        for (int iter = 1; ; )
        {
            float xm = Ps2Mul(Ps2Add(a, b), 0.5f); // 2026-12-06
            float tol1 = Ps2Mul(tolRel, MathF.Abs(x)); // 2026-12-06
            if (tol1 < tolAbs) tol1 = tolAbs;
            float half = Ps2Mul(tol1, 0.5f); // 2026-12-06
            if (MathF.Abs(Ps2Sub(x, xm)) < Ps2Sub(tol1, Ps2Mul(Ps2Sub(b, a), 0.5f))) return 0; // 2026-12-06
            float p = 0f, q = 0f, etemp = 0f;
            if (half < MathF.Abs(eStep))
            {
                float r = Ps2Mul(Ps2Sub(x, w), Ps2Sub(fx, fv)); // 2026-12-06
                float qq = Ps2Mul(Ps2Sub(x, v), Ps2Sub(fx, fw)); // 2026-12-06
                float pw = Ps2Mul(Ps2Sub(x, w), r); // 2026-12-06
                float diff = Ps2Sub(qq, r); // 2026-12-06
                float pv = Ps2Mul(Ps2Sub(x, v), qq); // 2026-12-06
                q = Ps2Add(diff, diff); // 2026-12-06
                p = Ps2Sub(pv, pw); // 2026-12-06
                if (0f < q) p = -p;
                q = MathF.Abs(q);
                etemp = eStep;
                eStep = d;
            }
            bool parabolic = false;
            if (MathF.Abs(p) < MathF.Abs(Ps2Mul(Ps2Mul(q, etemp), 0.5f)) && Ps2Mul(q, Ps2Sub(a, x)) < p && p < Ps2Mul(q, Ps2Sub(b, x))) // 2026-12-06
            {
                d = Ps2Div(p, q); // 2026-12-06
                float u0 = Ps2Add(x, d); // 2026-12-06
                parabolic = true;
                if (Ps2Sub(u0, a) < tol1 || Ps2Sub(b, u0) < tol1) d = xm <= x ? -half : half; // 2026-12-06
            }
            if (!parabolic)
            {
                eStep = x < xm ? Ps2Sub(b, x) : Ps2Sub(a, x); // 2026-12-06
                d = Ps2Mul(eStep, 0.381966f); // 2026-12-06
            }
            float u = half <= MathF.Abs(d) ? Ps2Add(x, d) : d < 0f ? Ps2Sub(x, half) : Ps2Add(x, half); // 2026-12-06
            float fu = f.At(u);
            if (fu <= fx)
            {
                if (u < x) b = x;
                else a = x;
                v = w; fv = fw;
                w = x; fw = fx;
                x = u; fx = fu;
            }
            else
            {
                if (u < x) a = u;
                else b = u;
                if (fu <= fw || w == x)
                {
                    v = w; fv = fw;
                    w = u; fw = fu;
                }
                else if (fu <= fv || v == x || v == w)
                {
                    v = u;
                    fv = fw;
                }
            }
            if (iterations < ++iter) return -1;
        }
    }

    // Amedo
    public static void FrustumPlanes(Matrix4x4 m, Span<Vector4> planes)
    {
        planes[0] = new Vector4(m.M14 + m.M11, m.M24 + m.M21, m.M34 + m.M31, m.M44 + m.M41);
        planes[1] = new Vector4(m.M14 - m.M11, m.M24 - m.M21, m.M34 - m.M31, m.M44 - m.M41);
        planes[2] = new Vector4(m.M14 + m.M12, m.M24 + m.M22, m.M34 + m.M32, m.M44 + m.M42);
        planes[3] = new Vector4(m.M14 - m.M12, m.M24 - m.M22, m.M34 - m.M32, m.M44 - m.M42);
        planes[4] = new Vector4(m.M14 + m.M13, m.M24 + m.M23, m.M34 + m.M33, m.M44 + m.M43);
        planes[5] = new Vector4(m.M14 - m.M13, m.M24 - m.M23, m.M34 - m.M33, m.M44 - m.M43);
        for (int i = 0; i < 6; i++)
        {
            float len = new Vector3(planes[i].X, planes[i].Y, planes[i].Z).Length();
            if (len > 0f) planes[i] /= len;
        }
    }
}
