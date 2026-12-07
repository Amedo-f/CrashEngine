using System.Numerics;

namespace CrashEngine.Core;

// Amedo
public sealed class GameRandom
{
    public static GameRandom Shared { get; } = new();

    private const float TwoPowMinus31 = 4.656612873e-10f;
    private const float TwoPowMinus30 = 9.313225746e-10f;
    private const float TwoPow30 = 1073741824f;

    public uint State = 1;
    public int RandomSeed_30A458 = 1; // 2026-12-06

    public int GetRand_2C8230()
    {
        State = State * 1103515245u + 12345u;
        return (int)(State & 0x7FFFFFFFu);
    }

    public int RandomInt_18BFF8() => GetRand_2C8230();

    public int GetRandom_18C018(int n) => n < 2 ? 0 : GetRand_2C8230() % n;

    public int GetRandRange_18C060(int lo, int n) => lo + (n < 2 ? 0 : GetRand_2C8230() % n);

    public float GetRandFloat_18C0B8() => GameMath.CvtSW(GetRand_2C8230()) * TwoPowMinus31;

    public float RandomSigned_18C0F0() => (GameMath.CvtSW(GetRand_2C8230()) - TwoPow30) * TwoPowMinus30;

    public float GetRandFloat__18C130(float x) => RandomSigned_18C0F0() * x;

    public float RandomBelowFloat_18C180(float x) => GetRandFloat_18C0B8() * x;

    public float RandomFromFloat_18C1C0(float a, float b) => a + GetRandFloat_18C0B8() * b;

    public float RandomAround_18C210(float a, float b) => a + RandomSigned_18C0F0() * b;

    public Vector3 JitterVector_23C848(Vector3 v, float scale, float y, float x, float z)
    {
        float dx = RandomSigned_18C0F0() * (scale * x);
        float dy = RandomSigned_18C0F0() * (scale * y);
        float dz = RandomSigned_18C0F0() * (scale * z);
        return new Vector3(v.X + dx, v.Y + dy, v.Z + dz);
    }

    // 2026-12-06
    public int RandomNext_2C67E8() => ParkMiller(ref RandomSeed_30A458);

    // 2026-12-06
    public static int RandomNext_2C67E8(ref int seed)
    {
        if (seed == 0) seed = 1;
        return ParkMiller(ref seed);
    }

    // 2026-12-06
    private static int ParkMiller(ref int seed)
    {
        int next = seed ^ 0x075BD924;
        int high = next / 0x1F31D;
        next = (next - high * 0x1F31D) * 0x41A7 - high * 0xB14;
        if (next < 0) next += 0x7FFFFFFF;
        seed = next ^ 0x075BD924;
        return seed;
    }
}
