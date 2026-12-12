using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace CrashEngine.Core;

// Amedo 2026-12-10
public static partial class GameMath
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 Ps2Mul(Vector4 a, Vector4 b)
    {
        if (Avx2.IsSupported && ChopLanes(Avx.Multiply(Avx.ConvertToVector256Double(a.AsVector128()), Avx.ConvertToVector256Double(b.AsVector128())),
                                          Vector256<double>.Zero, out var lanes)) return lanes;
        return MulEach(a, b);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Vector4 MulEach(Vector4 a, Vector4 b) => new(Ps2Mul(a.X, b.X), Ps2Mul(a.Y, b.Y), Ps2Mul(a.Z, b.Z), Ps2Mul(a.W, b.W));

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Vector4 AddEach(Vector4 a, Vector4 b) => new(Ps2Add(a.X, b.X), Ps2Add(a.Y, b.Y), Ps2Add(a.Z, b.Z), Ps2Add(a.W, b.W));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 Ps2Mul(Vector4 a, float b) => Ps2Mul(a, new Vector4(b));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 Ps2Add(Vector4 a, Vector4 b)
    {
        if (Avx2.IsSupported)
        {
            var da = Avx.ConvertToVector256Double(a.AsVector128());
            var db = Avx.ConvertToVector256Double(b.AsVector128());
            var s = Avx.Add(da, db);
            var bv = Avx.Subtract(s, da);
            var e = Avx.Add(Avx.Subtract(da, Avx.Subtract(s, bv)), Avx.Subtract(db, bv));
            if (ChopLanes(s, e, out var lanes)) return lanes;
        }
        return AddEach(a, b);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 Ps2Sub(Vector4 a, Vector4 b) => Ps2Add(a, Vector128.Xor(b.AsVector128(), Vector128.Create(-0f)).AsVector4());

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 Ps2Madd(Vector4 acc, Vector4 a, float b) => Ps2Add(acc, Ps2Mul(a, b));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 Ps2Madd(Vector4 acc, Vector4 a, Vector4 b) => Ps2Add(acc, Ps2Mul(a, b));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool ChopLanes(Vector256<double> s, Vector256<double> e, out Vector4 result)
    {
        var db = s.AsInt64();
        var exp = Avx2.Subtract(Avx2.And(Avx2.ShiftRightLogical(db, 52), Vector256.Create(0x7FFL)), Vector256.Create(896L));
        var rare = Avx2.Or(Avx2.CompareGreaterThan(Vector256.Create(1L), exp), Avx2.CompareGreaterThan(exp, Vector256.Create(253L)));
        if (!Avx.TestZ(rare, rare))
        {
            result = default;
            return false;
        }
        var fb = Avx2.Or(Avx2.Or(Avx2.And(Avx2.ShiftRightLogical(db, 32), Vector256.Create(0x80000000L)), Avx2.ShiftLeftLogical(exp, 23)),
                         Avx2.And(Avx2.ShiftRightLogical(db, 29), Vector256.Create(0x7FFFFFL)));
        var lowZero = Avx2.CompareEqual(Avx2.And(db, Vector256.Create(0x1FFFFFFFL)), Vector256<long>.Zero);
        var eNonZero = Avx.CompareNotEqual(e, Vector256<double>.Zero).AsInt64();
        var signDiffers = Avx2.CompareGreaterThan(Vector256<long>.Zero, Avx2.Xor(e.AsInt64(), db));
        fb = Avx2.Add(fb, Avx2.And(Avx2.And(lowZero, eNonZero), signDiffers));
        result = Avx2.PermuteVar8x32(fb.AsInt32(), Vector256.Create(0, 2, 4, 6, 0, 2, 4, 6)).GetLower().AsSingle().AsVector4();
        return true;
    }
}
