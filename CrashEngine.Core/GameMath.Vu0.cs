using System.Numerics;

namespace CrashEngine.Core;

// 2026-12-10
public static partial class GameMath
{
    private static readonly float Vu0HalfPi = BitConverter.UInt32BitsToSingle(0x3FC90FD8);
    private static readonly float Vu0MinusInverseTwoPi = BitConverter.UInt32BitsToSingle(0xBE22F987);
    private static readonly float Vu0Round = BitConverter.UInt32BitsToSingle(0x4B400000);
    private static readonly float Vu0SinA = BitConverter.UInt32BitsToSingle(0xC2255DE0);
    private static readonly float Vu0SinB = BitConverter.UInt32BitsToSingle(0xC2992661);
    private static readonly float Vu0SinC = BitConverter.UInt32BitsToSingle(0x42A33457);
    private static readonly float Vu0SinD = BitConverter.UInt32BitsToSingle(0x421ED7B7);
    private static readonly float Vu0TwoPi = BitConverter.UInt32BitsToSingle(0x40C90FDA);

    private static float VuMax(float a, float b) => Ps2Max(a, b); // Amedo 2026-12-13
    private static float VuAbs(float a) => BitConverter.UInt32BitsToSingle(BitConverter.SingleToUInt32Bits(a) & 0x7FFFFFFF);

    // 2026-12-10
    public static Vector4 EulerRotation_818(Vector4 anglesNow, Vector4 anglesNext, Vector4 moveNow, Vector4 moveNext, ref Vector4 move)
    {
        Vector4 v31 = anglesNow, v30 = anglesNext, v29 = moveNow, v28 = moveNext;
        Vector4 v1 = default, v2 = default, v3 = default, v4 = default, v5 = default, v6, v7 = default, v8 = default, v9 = default;
        Vector4 v10 = default, v11 = default, v12, v13, acc = default;
        acc = Ps2Add(v31, Vector4.Zero); // Amedo 2026-12-10
        acc = Ps2Sub(acc, Ps2Mul(v31, v30.W)); // Amedo 2026-12-10
        v2 = Ps2Madd(acc, v30, v30.W); // Amedo 2026-12-10
        acc = Ps2Add(v29, Vector4.Zero); // Amedo 2026-12-10
        v1.X = v2.Y;
        v30.X = Ps2Mul(v2.X, 0.5f); v30.Z = Ps2Mul(v2.Z, 0.5f);
        acc = Ps2Sub(acc, Ps2Mul(v29, v30.W)); // Amedo 2026-12-10
        v2 = Ps2Madd(acc, v28, v30.W); // Amedo 2026-12-10
        v28.X = Ps2Mul(v1.X, 0.5f);
        v30.Y = Ps2Add(0f, v30.X);
        v30.W = Ps2Mul(1f, v30.Z);
        v30.X = Ps2Sub(v30.X, Vu0HalfPi); v30.Z = Ps2Sub(v30.Z, Vu0HalfPi);
        v29 = new Vector4(VuAbs(v30.X), VuAbs(v30.Y), VuAbs(v30.Z), VuAbs(v30.W));
        v1 = new Vector4(1f);
        v30.X = Ps2Sub(v28.X, Vu0HalfPi);
        acc = Ps2Mul(v29, Vu0MinusInverseTwoPi); // Amedo 2026-12-10
        acc = Ps2Sub(acc, Ps2Mul(v1, Vu0Round)); // Amedo 2026-12-10
        acc = Ps2Madd(acc, v1, Vu0Round); // Amedo 2026-12-10
        acc = Ps2Sub(acc, Ps2Mul(v29, Vu0MinusInverseTwoPi)); // Amedo 2026-12-10
        v1 = Ps2Sub(acc, Ps2Mul(v1, 0.5f)); // Amedo 2026-12-10
        v30.Y = Ps2Add(0f, v28.X);
        v28 = new Vector4(VuAbs(v1.X), VuAbs(v1.Y), VuAbs(v1.Z), VuAbs(v1.W));
        v1.X = VuAbs(v30.X); v1.Y = VuAbs(v30.Y);
        v30.X = 1f; v30.Y = 1f;
        v28 = Ps2Sub(v28, new Vector4(0.25f)); // Amedo 2026-12-10
        acc.X = Ps2Mul(v1.X, Vu0MinusInverseTwoPi); acc.Y = Ps2Mul(v1.Y, Vu0MinusInverseTwoPi);
        acc.X = Ps2Sub(acc.X, Ps2Mul(v30.X, Vu0Round)); acc.Y = Ps2Sub(acc.Y, Ps2Mul(v30.Y, Vu0Round));
        acc.X = Ps2Add(acc.X, Ps2Mul(v30.X, Vu0Round)); acc.Y = Ps2Add(acc.Y, Ps2Mul(v30.Y, Vu0Round));
        acc.X = Ps2Sub(acc.X, Ps2Mul(v1.X, Vu0MinusInverseTwoPi)); acc.Y = Ps2Sub(acc.Y, Ps2Mul(v1.Y, Vu0MinusInverseTwoPi));
        v1.X = Ps2Sub(acc.X, Ps2Mul(v30.X, 0.5f)); v1.Y = Ps2Sub(acc.Y, Ps2Mul(v30.Y, 0.5f));
        v30 = Ps2Mul(v28, v28); // Amedo 2026-12-10
        v29.X = VuAbs(v1.X); v29.Y = VuAbs(v1.Y);
        v1 = Ps2Mul(v30, v30); // Amedo 2026-12-10
        v29.X = Ps2Sub(v29.X, 0.25f); v29.Y = Ps2Sub(v29.Y, 0.25f);
        v6 = Scale(v28, Vu0SinA);
        v12 = Scale(v28, Vu0SinB);
        v5 = Scale(v28, Vu0SinC);
        v31.X = Ps2Mul(v29.X, v29.X); v31.Y = Ps2Mul(v29.Y, v29.Y);
        v4 = Scale(v28, Vu0SinD);
        v12 = Ps2Mul(v12, v30); // Amedo 2026-12-10
        v7.X = Ps2Mul(v29.X, Vu0SinB); v7.Y = Ps2Mul(v29.Y, Vu0SinB);
        v3.X = Ps2Mul(v31.X, v31.X); v3.Y = Ps2Mul(v31.Y, v31.Y);
        v8.X = Ps2Mul(v29.X, Vu0SinA); v8.Y = Ps2Mul(v29.Y, Vu0SinA);
        v13 = Ps2Mul(v1, v1); // Amedo 2026-12-10
        v11.X = Ps2Mul(v7.X, v31.X); v11.Y = Ps2Mul(v7.Y, v31.Y);
        v10.X = Ps2Mul(v29.X, Vu0SinC); v10.Y = Ps2Mul(v29.Y, Vu0SinC);
        v7.X = Ps2Mul(v3.X, v3.X); v7.Y = Ps2Mul(v3.Y, v3.Y);
        v9.X = Ps2Mul(v29.X, Vu0SinD); v9.Y = Ps2Mul(v29.Y, Vu0SinD);
        acc = Ps2Mul(v6, v30); // Amedo 2026-12-10
        acc = Ps2Madd(acc, v12, v1); // Amedo 2026-12-10
        acc = Ps2Madd(acc, v5, v1); // Amedo 2026-12-10
        acc = Ps2Madd(acc, v28, Vu0TwoPi); // Amedo 2026-12-10
        v30 = Ps2Madd(acc, v4, v13); // Amedo 2026-12-10
        acc.X = Ps2Mul(v8.X, v31.X); acc.Y = Ps2Mul(v8.Y, v31.Y);
        acc.X = Ps2Add(acc.X, Ps2Mul(v11.X, v3.X)); acc.Y = Ps2Add(acc.Y, Ps2Mul(v11.Y, v3.Y));
        acc.X = Ps2Add(acc.X, Ps2Mul(v10.X, v3.X)); acc.Y = Ps2Add(acc.Y, Ps2Mul(v10.Y, v3.Y));
        acc.X = Ps2Add(acc.X, Ps2Mul(v29.X, Vu0TwoPi)); acc.Y = Ps2Add(acc.Y, Ps2Mul(v29.Y, Vu0TwoPi));
        v28.X = Ps2Add(acc.X, Ps2Mul(v9.X, v7.X)); v28.Y = Ps2Add(acc.Y, Ps2Mul(v9.Y, v7.Y));
        v4.X = Ps2Mul(v30.X, v30.Z); v4.Y = Ps2Mul(v30.Y, v30.Z);
        v29.X = Ps2Mul(v30.X, v30.W); v29.Y = Ps2Mul(v30.Y, v30.W);
        v1.X = Ps2Mul(v4.X, v28.Y); v1.Y = Ps2Mul(v4.Y, v28.Y);
        v5.X = Ps2Mul(v29.X, v28.X); v5.Y = Ps2Mul(v29.Y, v28.X);
        v30.X = Ps2Mul(v4.X, v28.X); v30.Y = Ps2Mul(v4.Y, v28.X);
        v29.X = Ps2Mul(v29.X, v28.Y); v29.Y = Ps2Mul(v29.Y, v28.Y);
        v28.Y = 0f; v28.Z = 0f; v28.W = 0f;
        v28.X = Ps2Add(v1.X, v5.Y);
        v4.Y = Ps2Sub(v1.Y, v5.X);
        v29.Y = Ps2Add(v29.Y, v30.X);
        v30.X = Ps2Sub(v29.X, v30.Y);
        v1.Y = Ps2Add(v28.Y, v28.X);
        v1.Z = Ps2Add(v28.Z, v4.Y);
        v1.W = Ps2Add(v28.W, v29.Y);
        v1.X = VuMax(v30.X, v30.X);
        v2.W = 1f;
        move = v2;
        return v1;
    }

    private static Vector4 Scale(Vector4 v, float s) => Ps2Mul(v, s); // Amedo 2026-12-10

    private static bool VuNegative(float a) => (BitConverter.SingleToUInt32Bits(a) >> 31) != 0;

    private static Vector4 VuMul(Vector4 a, float b) => new(Ps2Mul(a.X, b), Ps2Mul(a.Y, b), Ps2Mul(a.Z, b), Ps2Mul(a.W, b));
    private static Vector4 VuMadd(Vector4 acc, Vector4 a, float b) =>
        new(Ps2Add(acc.X, Ps2Mul(a.X, b)), Ps2Add(acc.Y, Ps2Mul(a.Y, b)), Ps2Add(acc.Z, Ps2Mul(a.Z, b)), Ps2Add(acc.W, Ps2Mul(a.W, b)));
    private static readonly float Vu0Root2 = BitConverter.UInt32BitsToSingle(0x3FB504F3);

    // 2026-12-10
    public static void JointRotation_548(Vector4 rotation, Vector4 parentScale, ref Vector4 row1, ref Vector4 row2, ref Vector4 row3)
    {
        Vector4 v31 = rotation, v29 = parentScale, v10 = default, v11 = default, v12, v13 = default, v14 = default, acc = default;
        acc = Ps2Mul(v31, v31); // Amedo 2026-12-10
        var v9 = VuMul(v31, Vu0Root2);
        float q1 = Ps2Div(1f, v29.X);
        v11 = Ps2Madd(acc, v31, v31); // Amedo 2026-12-10
        v13.X = Ps2Add(0f, 1f); v13.Y = Ps2Add(0f, 1f); v13.Z = Ps2Add(0f, 1f);
        acc.X = Ps2Mul(v9.Y, v9.Z); acc.Y = Ps2Mul(v9.Z, v9.X); acc.Z = Ps2Mul(v9.X, v9.Y);
        v31 = Ps2Madd(acc, v9, v9.W); // Amedo 2026-12-10
        v10 = Ps2Sub(acc, Ps2Mul(v9, v9.W)); // Amedo 2026-12-10
        float q2 = Ps2Div(1f, v29.Y);
        acc.X = Ps2Add(0f, 1f); acc.Y = Ps2Add(0f, 1f); acc.Z = Ps2Add(0f, 1f);
        acc.Y = Ps2Sub(acc.Y, Ps2Mul(v13.Y, v11.X)); acc.Z = Ps2Sub(acc.Z, Ps2Mul(v13.Z, v11.X));
        acc.X = Ps2Sub(acc.X, Ps2Mul(v13.X, v11.Y));
        v9.X = Ps2Add(0f, q1);
        v11.X = Ps2Sub(acc.X, Ps2Mul(v13.X, v11.Z));
        float v12y = v10.Z;
        v9.Y = 0f; v9.Z = 0f; v9.W = Ps2Sub(1f, 1f);
        v14.Y = Ps2Sub(acc.Y, Ps2Mul(v13.Y, v11.Z));
        float q3 = Ps2Div(1f, v29.Z);
        v29.Y = Ps2Add(0f, q2);
        v13.X = 0f; v13.Y = 0f; v13.W = Ps2Sub(1f, 1f);
        v14.X = v12y;
        v12 = new Vector4(0f, 0f, 0f, Ps2Sub(1f, 1f));
        v11.W = v31.X;
        v29.X = 0f; v29.Z = 0f; v29.W = Ps2Sub(1f, 1f);
        v11.Z = Ps2Sub(acc.Z, Ps2Mul(v13.Z, v11.Y));
        acc = VuMul(v9, v14.X);
        v13.Z = Ps2Add(0f, q3);
        v14.Z = v11.W;
        v10.Z = Ps2Add(0f, v10.Y);
        v11.W = 0f;
        acc = VuMadd(acc, v29, v14.Y);
        v11.Y = Ps2Add(0f, v10.X);
        v10.Y = v31.Z;
        acc = VuMadd(acc, v13, v14.Z);
        row2 = VuMadd(acc, v12, v11.W);
        v11.W = 0f;
        acc = VuMul(v9, v11.X);
        v11.X = v31.Y;
        acc = VuMadd(acc, v29, v10.Y);
        acc = VuMadd(acc, v13, v10.Z);
        row1 = VuMadd(acc, v12, v11.W);
        v11.W = 0f;
        acc = VuMul(v9, v11.X);
        acc = VuMadd(acc, v29, v11.Y);
        acc = VuMadd(acc, v13, v11.Z);
        row3 = VuMadd(acc, v12, v11.W);
    }

    // 2026-12-10
    public static void JointRotationScaled_668(Vector4 rotation, Vector4 parentScale, Vector4 scale, ref Vector4 row1, ref Vector4 row2, ref Vector4 row3)
    {
        Vector4 v31 = rotation, v29 = parentScale, v30 = scale, v9 = default, v10 = default, v11 = default, v13 = default, acc = default;
        acc = Ps2Mul(v31, v31); // Amedo 2026-12-10
        var v12 = VuMul(v31, Vu0Root2);
        v9 = Ps2Madd(acc, v31, v31); // Amedo 2026-12-10
        float q1 = Ps2Div(1f, v29.X);
        v10.X = Ps2Add(0f, 1f); v10.Y = Ps2Add(0f, 1f); v10.Z = Ps2Add(0f, 1f);
        v31.Y = 0f; v31.Z = 0f; v31.W = Ps2Sub(1f, 1f);
        acc.X = Ps2Mul(v12.Y, v12.Z); acc.Y = Ps2Mul(v12.Z, v12.X); acc.Z = Ps2Mul(v12.X, v12.Y);
        v11 = Ps2Sub(acc, Ps2Mul(v12, v12.W)); // Amedo 2026-12-10
        v10.W = 0f;
        v13 = Ps2Madd(acc, v12, v12.W); // Amedo 2026-12-10
        v11.W = 0f;
        acc.X = Ps2Add(0f, 1f); acc.Y = Ps2Add(0f, 1f); acc.Z = Ps2Add(0f, 1f);
        v12.W = 0f;
        acc.Y = Ps2Sub(acc.Y, Ps2Mul(v10.Y, v9.X)); acc.Z = Ps2Sub(acc.Z, Ps2Mul(v10.Z, v9.X));
        float q2 = Ps2Div(1f, v29.Y);
        acc.X = Ps2Sub(acc.X, Ps2Mul(v10.X, v9.Y));
        v29.Y = v11.Z;
        v12.Y = Ps2Add(0f, v11.X);
        v30.W = v13.X;
        v11.Z = Ps2Add(0f, v11.Y);
        v12.X = v13.Y;
        v12.Z = Ps2Sub(acc.Z, Ps2Mul(v10.Z, v9.Y));
        v11.Y = v13.Z;
        v11.X = Ps2Sub(acc.X, Ps2Mul(v10.X, v9.Z));
        v10.X = v29.Y;
        v31.X = Ps2Add(0f, q1);
        v10.Z = v30.W;
        v10.Y = Ps2Sub(acc.Y, Ps2Mul(v10.Y, v9.Z));
        float q3 = Ps2Div(1f, v29.Z);
        v29 = VuMul(v12, v30.Z);
        v9 = VuMul(v11, v30.X);
        v30.X = 0f; v30.Z = 0f; v30.W = Ps2Sub(1f, 1f);
        v12 = VuMul(v10, v30.Y);
        v30.Y = Ps2Add(0f, q2);
        v10.X = 0f; v10.Y = 0f; v10.W = Ps2Sub(1f, 1f);
        v10.Z = Ps2Add(0f, q3);
        v11 = new Vector4(0f, 0f, 0f, Ps2Sub(1f, 1f));
        acc = VuMul(v31, v12.X);
        acc = VuMadd(acc, v30, v12.Y);
        acc = VuMadd(acc, v10, v12.Z);
        row2 = VuMadd(acc, v11, v12.W);
        acc = VuMul(v31, v9.X);
        acc = VuMadd(acc, v30, v9.Y);
        acc = VuMadd(acc, v10, v9.Z);
        row1 = VuMadd(acc, v11, v9.W);
        acc = VuMul(v31, v29.X);
        acc = VuMadd(acc, v30, v29.Y);
        acc = VuMadd(acc, v10, v29.Z);
        row3 = VuMadd(acc, v11, v29.W);
    }

    // 2026-12-10
    public static Matrix4x4 MultiplyByParent_790(Matrix4x4 matrix, Matrix4x4 parent)
    {
        var v5 = new Vector4(parent.M11, parent.M12, parent.M13, parent.M14);
        var v6 = new Vector4(parent.M21, parent.M22, parent.M23, parent.M24);
        var v7 = new Vector4(parent.M31, parent.M32, parent.M33, parent.M34);
        var v8 = new Vector4(parent.M41, parent.M42, parent.M43, parent.M44);
        var v1 = new Vector4(matrix.M11, matrix.M12, matrix.M13, matrix.M14);
        var v2 = new Vector4(matrix.M21, matrix.M22, matrix.M23, matrix.M24);
        var v3 = new Vector4(matrix.M31, matrix.M32, matrix.M33, matrix.M34);
        var v4 = new Vector4(matrix.M41, matrix.M42, matrix.M43, matrix.M44);
        static Vector4 Row(Vector4 r, Vector4 a, Vector4 b, Vector4 c, Vector4 d) => VuMadd(VuMadd(VuMadd(VuMul(a, r.X), b, r.Y), c, r.Z), d, r.W);
        v3 = Row(v3, v5, v6, v7, v8);
        v2 = Row(v2, v5, v6, v7, v8);
        v1 = Row(v1, v5, v6, v7, v8);
        var t = VuMadd(VuMadd(VuMul(v5, v4.X), v6, v4.Y), v7, v4.Z);
        var last = Ps2Madd(t, v8, 1f); // Amedo 2026-12-10
        v4 = new Vector4(last.X, last.Y, last.Z, 1f);
        return new Matrix4x4(v1.X, v1.Y, v1.Z, v1.W, v2.X, v2.Y, v2.Z, v2.W, v3.X, v3.Y, v3.Z, v3.W, v4.X, v4.Y, v4.Z, v4.W);
    }

    // 2026-12-10
    public static Vector4 TurnRotation_A70(Vector4 rotation, Vector4 by)
    {
        Vector4 v1 = rotation, v31 = by;
        var v2 = Ps2Mul(v31, v1); // Amedo 2026-12-10
        float ax = Ps2Mul(v31.Y, v1.Z), ay = Ps2Mul(v31.Z, v1.X), az = Ps2Mul(v31.X, v1.Y);
        ax = Ps2Add(ax, Ps2Mul(v31.X, v1.W)); ay = Ps2Add(ay, Ps2Mul(v31.Y, v1.W)); az = Ps2Add(az, Ps2Mul(v31.Z, v1.W));
        ax = Ps2Add(ax, Ps2Mul(v1.X, v31.W)); ay = Ps2Add(ay, Ps2Mul(v1.Y, v31.W)); az = Ps2Add(az, Ps2Mul(v1.Z, v31.W));
        float aw = Ps2Sub(v2.W, v2.Z);
        aw = Ps2Sub(aw, Ps2Mul(1f, v2.Y));
        return new Vector4(Ps2Sub(ax, Ps2Mul(v1.Y, v31.Z)), Ps2Sub(ay, Ps2Mul(v1.Z, v31.X)), Ps2Sub(az, Ps2Mul(v1.X, v31.Y)),
                           Ps2Sub(aw, Ps2Mul(1f, v2.X)));
    }

    private static readonly float Vu0Nearly = BitConverter.UInt32BitsToSingle(0x3F7FBE77);
    private static readonly float Vu0HalfPiNear = BitConverter.UInt32BitsToSingle(0x3FC90FDB);
    private static readonly float Vu0MinusHalfPiNear = BitConverter.UInt32BitsToSingle(0xBFC90FDB);

    // 2026-12-10
    public static Vector4 SlerpRotations_1C0(Vector4 to, Vector4 from, Vector4 shares)
    {
        Vector4 v31 = from, v29 = shares, v10 = to;
        float d = Ps2Mul(v31.X, to.X), dy = Ps2Mul(v31.Y, to.Y), dz = Ps2Mul(v31.Z, to.Z), dw = Ps2Mul(v31.W, to.W);
        d = Ps2Add(d, dy);
        d = Ps2Add(d, dz);
        d = Ps2Add(d, dw);
        if (VuNegative(d))
        {
            d = Ps2Mul(d, -1f);
            v10 = Ps2Mul(v10, -1f); // Amedo 2026-12-10
        }
        float w11x, w11z;
        if (!VuNegative(Ps2Sub(d, Vu0Nearly)))
        {
            w11x = v29.X;
            v29.Z = Ps2Add(0f, 1f);
            w11z = Ps2Sub(v29.Z, v29.X);
        }
        else
        {
            float v9z = Ps2Add(0f, 1f);
            float t = Ps2Mul(d, Vu0HalfPiNear);
            t = Ps2Sub(t, Vu0HalfPiNear);
            float a12 = VuAbs(t);
            float acc = Ps2Mul(a12, Vu0MinusInverseTwoPi);
            acc = Ps2Sub(acc, Ps2Mul(1f, Vu0Round));
            acc = Ps2Add(acc, Ps2Mul(1f, Vu0Round));
            acc = Ps2Sub(acc, Ps2Mul(a12, Vu0MinusInverseTwoPi));
            float x = Ps2Sub(acc, Ps2Mul(1f, 0.5f));
            x = VuAbs(x);
            x = Ps2Sub(x, 0.25f);
            float x2 = Ps2Mul(x, x);
            float b16 = Ps2Mul(x, Vu0SinB);
            float b18 = Ps2Mul(x, Vu0SinA);
            float b12 = Ps2Mul(x, Vu0SinC);
            float x4 = Ps2Mul(x2, x2);
            b16 = Ps2Mul(b16, x2);
            acc = Ps2Mul(b18, x2);
            float b15 = Ps2Mul(x, Vu0SinD);
            float x8 = Ps2Mul(x4, x4);
            acc = Ps2Add(acc, Ps2Mul(b16, x4));
            acc = Ps2Add(acc, Ps2Mul(b12, x4));
            acc = Ps2Add(acc, Ps2Mul(x, Vu0TwoPi));
            float s = Ps2Add(acc, Ps2Mul(b15, x8));
            float u = Ps2Mul(d, Vu0MinusHalfPiNear);
            float v = Ps2Mul(s, Vu0MinusHalfPiNear);
            u = Ps2Sub(u, Vu0MinusHalfPiNear);
            v = Ps2Sub(v, Vu0MinusHalfPiNear);
            u = Ps2Add(u, u);
            float theta = Ps2Sub(u, v);
            v29.Z = Ps2Sub(v9z, v29.X);
            float t11 = Ps2Sub(theta, Vu0HalfPi);
            float ax = Ps2Mul(v29.X, theta), az = Ps2Mul(v29.Z, theta);
            float a29 = VuAbs(t11);
            float bx = Ps2Sub(ax, Vu0HalfPi), bz = Ps2Sub(az, Vu0HalfPi);
            acc = Ps2Mul(a29, Vu0MinusInverseTwoPi);
            acc = Ps2Sub(acc, Ps2Mul(1f, Vu0Round));
            acc = Ps2Add(acc, Ps2Mul(1f, Vu0Round));
            acc = Ps2Sub(acc, Ps2Mul(a29, Vu0MinusInverseTwoPi));
            float y = Ps2Sub(acc, Ps2Mul(1f, 0.5f));
            bx = VuAbs(bx); bz = VuAbs(bz);
            y = VuAbs(y);
            float cx = Ps2Mul(bx, Vu0MinusInverseTwoPi), cz = Ps2Mul(bz, Vu0MinusInverseTwoPi);
            cx = Ps2Sub(cx, Ps2Mul(1f, Vu0Round)); cz = Ps2Sub(cz, Ps2Mul(1f, Vu0Round));
            cx = Ps2Add(cx, Ps2Mul(1f, Vu0Round)); cz = Ps2Add(cz, Ps2Mul(1f, Vu0Round));
            y = Ps2Sub(y, 0.25f);
            cx = Ps2Sub(cx, Ps2Mul(bx, Vu0MinusInverseTwoPi)); cz = Ps2Sub(cz, Ps2Mul(bz, Vu0MinusInverseTwoPi));
            float ex = Ps2Sub(cx, Ps2Mul(1f, 0.5f)), ez = Ps2Sub(cz, Ps2Mul(1f, 0.5f));
            float y2 = Ps2Mul(y, y);
            ex = VuAbs(ex); ez = VuAbs(ez);
            float y4 = Ps2Mul(y2, y2);
            ex = Ps2Sub(ex, 0.25f); ez = Ps2Sub(ez, 0.25f);
            float c18 = Ps2Mul(y, Vu0SinB);
            float c16 = Ps2Mul(y, Vu0SinA);
            float c15 = Ps2Mul(y, Vu0SinC);
            float e2x = Ps2Mul(ex, ex), e2z = Ps2Mul(ez, ez);
            c18 = Ps2Mul(c18, y2);
            float c14 = Ps2Mul(y, Vu0SinD);
            acc = Ps2Mul(c16, y2);
            float e4x = Ps2Mul(e2x, e2x), e4z = Ps2Mul(e2z, e2z);
            acc = Ps2Add(acc, Ps2Mul(c18, y4));
            float f18x = Ps2Mul(ex, Vu0SinB), f18z = Ps2Mul(ez, Vu0SinB);
            float f16x = Ps2Mul(ex, Vu0SinA), f16z = Ps2Mul(ez, Vu0SinA);
            float y8 = Ps2Mul(y4, y4);
            acc = Ps2Add(acc, Ps2Mul(c15, y4));
            float f19x = Ps2Mul(f18x, e2x), f19z = Ps2Mul(f18z, e2z);
            f18x = Ps2Mul(ex, Vu0SinC); f18z = Ps2Mul(ez, Vu0SinC);
            float f15x = Ps2Mul(ex, Vu0SinD), f15z = Ps2Mul(ez, Vu0SinD);
            acc = Ps2Add(acc, Ps2Mul(y, Vu0TwoPi));
            float sinTheta = Ps2Add(acc, Ps2Mul(c14, y8));
            float e8x = Ps2Mul(e4x, e4x), e8z = Ps2Mul(e4z, e4z);
            float gx = Ps2Mul(f16x, e2x), gz = Ps2Mul(f16z, e2z);
            gx = Ps2Add(gx, Ps2Mul(f19x, e4x)); gz = Ps2Add(gz, Ps2Mul(f19z, e4z));
            float q = Ps2Div(1f, sinTheta);
            gx = Ps2Add(gx, Ps2Mul(f18x, e4x)); gz = Ps2Add(gz, Ps2Mul(f18z, e4z));
            gx = Ps2Add(gx, Ps2Mul(ex, Vu0TwoPi)); gz = Ps2Add(gz, Ps2Mul(ez, Vu0TwoPi));
            float sx = Ps2Add(gx, Ps2Mul(f15x, e8x)), sz = Ps2Add(gz, Ps2Mul(f15z, e8z));
            w11x = Ps2Mul(sx, q);
            w11z = Ps2Mul(sz, q);
        }
        return Ps2Madd(Ps2Mul(v31, w11z), v10, w11x); // Amedo 2026-12-10
    }
}
