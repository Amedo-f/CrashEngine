using System.Numerics;
using CrashEngine.Core;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Physics;

// Amedo
public static class Ellipsoids
{
    private const float Tiny = 2.4999998e-09f;
    private static readonly int[] Next = [1, 2, 0];
    private static readonly float[] Scratch = new float[0x190 / 4];
    private static readonly float[] O = new float[16], T = new float[16], U = new float[16];

    private static float F(float[] e, int off) => e[off >> 2];
    private static void S(float[] e, int off, float v) => e[off >> 2] = v;

    public static bool Meet_2906D0(Matrix4x4 wa, Vector3 ea, Matrix4x4 wb, Vector3 eb, out Vector3 outA, out Vector3 outB)
    {
        // 2026-12-13
        var e = Scratch;
        outA = Vector3.Zero;
        outB = Vector3.Zero;
        var d = new Vector3(Ps2Sub(wb.M41, wa.M41), Ps2Sub(wb.M42, wa.M42), Ps2Sub(wb.M43, wa.M43));
        S(e, 0x90, d.X); S(e, 0x94, d.Y); S(e, 0x98, d.Z); S(e, 0x9C, 1f);
        S(e, 0x00, ea.X); S(e, 0x04, ea.Y); S(e, 0x08, ea.Z);
        S(e, 0x30, eb.X); S(e, 0x34, eb.Y); S(e, 0x38, eb.Z);
        var (a0, _, _) = SortThree_18C778(e, 0x00);
        var (b0, _, b2) = SortThree_18C778(e, 0x30);
        float dd = Ps2Add(Ps2Mul(F(e, 0x90), F(e, 0x90)), Ps2Mul(F(e, 0x94), F(e, 0x94)));
        dd = Ps2Add(dd, Ps2Mul(F(e, 0x98), F(e, 0x98)));
        float reach = Ps2Add(F(e, 0x00 + 4 * a0), F(e, 0x30 + 4 * b0));
        if (!(dd <= Ps2Mul(reach, reach))) return false;
        S(e, 0x78, 1f);
        for (int i = 0; i < 3; i++)
        {
            float r = F(e, 4 * i);
            S(e, 0x18 + 4 * i, Ps2Mul(r, r));
            float inv = Ps2Div(1f, F(e, 4 * i));
            float inv2 = Ps2Mul(inv, inv);
            S(e, 0x0C + 4 * i, inv);
            S(e, 0x24 + 4 * i, inv2);
            S(e, 0x78, Ps2Mul(F(e, 0x78), inv2));
        }
        S(e, 0x7C, 1f);
        for (int i = 0; i < 3; i++)
        {
            float r = F(e, 0x30 + 4 * i);
            S(e, 0x48 + 4 * i, Ps2Mul(r, r));
            float inv = Ps2Div(1f, F(e, 0x30 + 4 * i));
            S(e, 0x3C + 4 * i, inv);
            S(e, 0x54 + 4 * i, Ps2Mul(inv, inv));
            S(e, 0x7C, Ps2Mul(F(e, 0x7C), F(e, 0x48 + 4 * i)));
        }
        Products_291CA8(e);
        Matrices_291D40(e, wa, wb);
        var dir = new Vector3(F(e, 0x90), F(e, 0x94), F(e, 0x98));
        S(e, 0x90, 0f); S(e, 0x94, 0f); S(e, 0x98, 0f); S(e, 0x9C, 1f);
        for (int i = 0; i < 3; i++)
        {
            var row = Row(wa, i);
            float dot = Ps2Add(Ps2Mul(dir.X, row.X), Ps2Mul(dir.Y, row.Y));
            dot = Ps2Add(dot, Ps2Mul(dir.Z, row.Z));
            float k = Ps2Mul(F(e, 0x0C + 4 * i), dot);
            S(e, 0x90, Ps2Add(F(e, 0x90), Ps2Mul(row.X, k)));
            S(e, 0x94, Ps2Add(F(e, 0x94), Ps2Mul(row.Y, k)));
            S(e, 0x98, Ps2Add(F(e, 0x98), Ps2Mul(row.Z, k)));
        }
        float il = InverseLengthKeepingSquare_290FA8(e, 0x90, 0x80);
        S(e, 0x90, Ps2Mul(F(e, 0x90), il));
        S(e, 0x94, Ps2Mul(F(e, 0x94), il));
        S(e, 0x98, Ps2Mul(F(e, 0x98), il));
        bool degenerate = !(0f < il);
        if (degenerate)
        {
            S(e, 0x80, Ps2Mul(MathF.Min(F(e, 0x48 + 4 * b2), 1f), Tiny));
            S(e, 0x90, 0f); S(e, 0x94, 1f); S(e, 0x98, 0f);
        }
        return !Apart_290B50(e, ref outA, ref outB, wa, wb, degenerate);
    }

    private static Vector3 Row(Matrix4x4 m, int i) => i switch
    {
        0 => new Vector3(m.M11, m.M12, m.M13),
        1 => new Vector3(m.M21, m.M22, m.M23),
        _ => new Vector3(m.M31, m.M32, m.M33),
    };

    private static (int Max, int Mid, int Min) SortThree_18C778(float[] e, int off)
    {
        int a = 0, c = 1, b = 2;
        if (F(e, off) < F(e, off + 4)) { a = 1; c = 0; }
        if (F(e, off + 4 * a) < F(e, off + 8))
        {
            b = a;
            a = 2;
            return (a, b, c);
        }
        if (F(e, off + 8) < F(e, off + 4 * c))
        {
            b = c;
            c = 2;
        }
        return (a, b, c);
    }

    private static float InverseLengthKeepingSquare_290FA8(float[] e, int v, int sq)
    {
        // 2026-12-13
        float x = Ps2Mul(F(e, v), F(e, v)), y = Ps2Mul(F(e, v + 4), F(e, v + 4)), z = Ps2Mul(F(e, v + 8), F(e, v + 8));
        float s = Ps2Add(Ps2Add(x, y), z);
        S(e, sq, s);
        return Tiny < s ? Ps2Div(1f, Ps2Sqrt(s)) : 0f;
    }

    private static void Products_291CA8(float[] e)
    {
        for (int i = 0; i < 3; i++)
        {
            int j = Next[i], k = Next[j];
            S(e, 0x60 + 4 * i, Ps2Mul(F(e, 0x0C + 4 * j), F(e, 0x0C + 4 * k))); // 2026-12-13
            S(e, 0x6C + 4 * i, Ps2Mul(F(e, 0x48 + 4 * j), F(e, 0x48 + 4 * k))); // 2026-12-13
        }
    }

    private static void OuterProduct_18CF98(float[] m, Vector3 a, Vector3 b)
    {
        for (int r = 0; r < 3; r++)
        {
            float k = r == 0 ? a.X : r == 1 ? a.Y : a.Z;
            m[r * 4] = Ps2Mul(b.X, k); m[r * 4 + 1] = Ps2Mul(b.Y, k); m[r * 4 + 2] = Ps2Mul(b.Z, k); m[r * 4 + 3] = 0f; // 2026-12-13
        }
        m[12] = 0f; m[13] = 0f; m[14] = 0f; m[15] = 1f;
    }

    private static void Scale_18CDA0(float[] m, float s)
    {
        for (int i = 0; i < 12; i++) if ((i & 3) != 3) m[i] = Ps2Mul(m[i], s); // 2026-12-13
    }

    private static void AddRotation_18CD00(float[] e, int dst, float[] m)
    {
        for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
                S(e, dst + 16 * r + 4 * c, Ps2Add(F(e, dst + 16 * r + 4 * c), m[r * 4 + c])); // 2026-12-13
    }

    private static void AddRotation_18CD00(float[] a, float[] m)
    {
        for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
                a[r * 4 + c] = Ps2Add(a[r * 4 + c], m[r * 4 + c]); // 2026-12-13
    }

    private static void Transpose3_18BD80(float[] m)
    {
        (m[1], m[4]) = (m[4], m[1]);
        (m[2], m[8]) = (m[8], m[2]);
        (m[6], m[9]) = (m[9], m[6]);
    }

    private static void Matrices_291D40(float[] e, Matrix4x4 wa, Matrix4x4 wb)
    {
        // 2026-12-13
        S(e, 0x140, 0f);
        S(e, 0xF0, 0f);
        for (int i = 0; i < 16; i++) { S(e, 0x100 + 4 * i, 0f); S(e, 0x150 + 4 * i, 0f); }
        S(e, 0x13C, 1f);
        S(e, 0x18C, 1f);
        for (int i = 0; i < 3; i++)
        {
            var ai = Row(wa, i);
            for (int j = 0; j < 3; j++)
            {
                var bj = Row(wb, j);
                float dot = Ps2Add(Ps2Mul(ai.X, bj.X), Ps2Mul(ai.Y, bj.Y));
                dot = Ps2Add(dot, Ps2Mul(ai.Z, bj.Z));
                S(e, 0xB0 + 16 * i + 4 * j, dot);
            }
        }
        for (int i = 0; i < 3; i++)
        {
            var ai = Row(wa, i);
            for (int j = 0; j < 3; j++)
            {
                OuterProduct_18CF98(O, ai, ai);
                float pij = F(e, 0xB0 + 16 * i + 4 * j);
                float k = Ps2Mul(F(e, 0x48 + 4 * j), F(e, 0x24 + 4 * i));
                float f12 = Ps2Mul(k, Ps2Mul(pij, pij));
                S(e, 0xF0, Ps2Add(F(e, 0xF0), f12));
                Array.Copy(O, T, 16);
                Scale_18CDA0(T, f12);
                AddRotation_18CD00(e, 0x100, T);
                float q = Ps2Mul(F(e, 0x60 + 4 * i), pij);
                f12 = Ps2Mul(F(e, 0x6C + 4 * j), Ps2Mul(q, q));
                S(e, 0x140, Ps2Add(F(e, 0x140), f12));
                Array.Copy(O, T, 16);
                Scale_18CDA0(T, f12);
                AddRotation_18CD00(e, 0x150, T);
                for (int kk = 0; kk < i; kk++)
                {
                    var ak = Row(wa, kk);
                    float pkj = F(e, 0xB0 + 16 * kk + 4 * j);
                    OuterProduct_18CF98(O, ai, ak);
                    Array.Copy(O, U, 16);
                    Transpose3_18BD80(U);
                    AddRotation_18CD00(O, U);
                    f12 = Ps2Mul(F(e, 0x30 + 4 * j), F(e, 0x0C + 4 * i));
                    f12 = Ps2Mul(f12, F(e, 0x0C + 4 * kk));
                    f12 = Ps2Mul(f12, pij);
                    f12 = Ps2Mul(f12, pkj);
                    Array.Copy(O, U, 16);
                    Scale_18CDA0(U, f12);
                    AddRotation_18CD00(e, 0x100, U);
                    f12 = Ps2Mul(F(e, 0x6C + 4 * j), F(e, 0x60 + 4 * i));
                    f12 = Ps2Mul(f12, F(e, 0x60 + 4 * kk));
                    f12 = Ps2Mul(f12, pij);
                    f12 = Ps2Mul(f12, pkj);
                    Array.Copy(O, U, 16);
                    Scale_18CDA0(U, f12);
                    AddRotation_18CD00(e, 0x150, U);
                }
            }
        }
        float shift = -F(e, 0xF0);
        var diagonal = new Matrix4x4 { M11 = F(e, 0x100), M22 = F(e, 0x114), M33 = F(e, 0x128) }; // 2026-12-10
        GameMath.AddToDiagonal_18CD58(ref diagonal, false, shift); // 2026-12-10
        S(e, 0x100, diagonal.M11); // 2026-12-10
        S(e, 0x114, diagonal.M22); // 2026-12-10
        S(e, 0x128, diagonal.M33); // 2026-12-10
    }

    private static Vector3 TransformAt(float[] e, int m, Vector3 v)
    {
        var mat = new Matrix4x4(F(e, m), F(e, m + 4), F(e, m + 8), F(e, m + 0xC),
                                F(e, m + 0x10), F(e, m + 0x14), F(e, m + 0x18), F(e, m + 0x1C),
                                F(e, m + 0x20), F(e, m + 0x24), F(e, m + 0x28), F(e, m + 0x2C),
                                F(e, m + 0x30), F(e, m + 0x34), F(e, m + 0x38), F(e, m + 0x3C));
        var r = GameMath.Transform_18E4F0(mat, new Vector4(v, 1f));
        return new Vector3(r.X, r.Y, r.Z);
    }

    private static float Value_2904E0(float[] e, float t)
    {
        // 2026-12-13
        float u = Ps2Sub(1f, t);
        float ut = Ps2Mul(u, t), t2 = Ps2Mul(t, t), u2 = Ps2Mul(u, u);
        float u3 = Ps2Mul(u2, u);
        float det = Ps2Mul(t2, F(e, 0x7C));
        var dir = new Vector3(F(e, 0x90), F(e, 0x94), F(e, 0x98));
        det = Ps2Mul(det, F(e, 0x78));
        float c1 = Ps2Mul(ut, F(e, 0x140));
        float c2 = Ps2Mul(u2, F(e, 0xF0));
        var a = Ps2Mul(dir, u2);
        det = Ps2Add(det, c1);
        det = Ps2Add(det, c2);
        det = Ps2Mul(det, t);
        det = Ps2Add(det, u3);
        var s = Ps2Mul(TransformAt(e, 0x150, dir), t2);
        a = Ps2Add(a, s);
        s = TransformAt(e, 0x100, dir);
        float k = Ps2Div(u, det);
        s = Ps2Mul(s, ut);
        a = Ps2Sub(a, s);
        a = Ps2Mul(a, k);
        S(e, 0xA0, a.X); S(e, 0xA4, a.Y); S(e, 0xA8, a.Z); S(e, 0xAC, 1f);
        float dot = Ps2Add(Ps2Mul(a.X, dir.X), Ps2Mul(a.Y, dir.Y));
        dot = Ps2Add(dot, Ps2Mul(a.Z, dir.Z));
        return Ps2Mul(dot, t);
    }

    private static float NegValue_291C88(float[] e, float t) => -Value_2904E0(e, t);

    private struct NegValue : GameMath.IScalarFunction
    {
        public float[] E;
        public readonly float At(float t) => NegValue_291C88(E, t);
    }

    private static bool Apart_290B50(float[] e, ref Vector3 outA, ref Vector3 outB, Matrix4x4 wa, Matrix4x4 wb, bool degenerate)
    {
        // 2026-12-13
        float best = -1f, t = 0f, step = 0.07692308f, bestT = 0f;
        t = Ps2Add(t, step);
        for (int n = 0; ; )
        {
            float v = Value_2904E0(e, t);
            if (best < v)
            {
                best = v;
                bestT = t;
                if (1f < Ps2Mul(best, F(e, 0x80))) return true;
            }
            else
            {
                t = Ps2Sub(t, step);
                step = Ps2Mul(step, -0.5f);
            }
            if (12 <= ++n) break;
            t = Ps2Add(t, step);
        }
        float fx = -best;
        float x = bestT;
        var target = new NegValue { E = e };
        GameMath.FindMinimum_18EC40(ref target, 16, 5e-05f, 5e-05f, 0f, 1f, ref x, ref fx, false);
        best = -fx;
        float level = Ps2Mul(best, F(e, 0x80));
        if (!(level <= 1f)) return true;
        level = Ps2Sub(level, Ps2Mul(level, 5e-05f));
        if (degenerate)
        {
            float k = Ps2Rsqrt(1f, best);
            var dir = new Vector3(Ps2Mul(F(e, 0x90), k), Ps2Mul(F(e, 0x94), k), Ps2Mul(F(e, 0x98), k));
            outA = Vector3.Zero;
            for (int i = 0; i < 3; i++)
            {
                var row = Row(wa, i);
                float dot = Ps2Add(Ps2Mul(dir.X, row.X), Ps2Mul(dir.Y, row.Y));
                dot = Ps2Add(dot, Ps2Mul(dir.Z, row.Z));
                float c = Ps2Mul(F(e, 4 * i), dot);
                outA = Ps2Add(outA, Ps2Mul(row, c));
            }
        }
        else
        {
            float k = Ps2Rsqrt(1f, level);
            var d = new Vector3(Ps2Sub(wb.M41, wa.M41), Ps2Sub(wb.M42, wa.M42), Ps2Sub(wb.M43, wa.M43));
            outA = Ps2Mul(d, k);
        }
        var a0 = new Vector3(F(e, 0xA0), F(e, 0xA4), F(e, 0xA8));
        outB = Vector3.Zero;
        for (int i = 0; i < 3; i++)
        {
            var row = Row(wa, i);
            float dot = Ps2Add(Ps2Mul(a0.X, row.X), Ps2Mul(a0.Y, row.Y));
            dot = Ps2Add(dot, Ps2Mul(a0.Z, row.Z));
            float c = Ps2Mul(F(e, 4 * i), dot);
            outB = Ps2Add(outB, Ps2Mul(row, c));
        }
        float kb = Ps2Rsqrt(1f, best);
        outB = Ps2Mul(outB, kb);
        return false;
    }
}
