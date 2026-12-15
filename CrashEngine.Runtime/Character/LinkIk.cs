using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Character;

// 2026-12-14
public class IkLink
{
    public IkLink? Next_0, Previous_4;
    public float X_8, Y_C, Length_10, Cosine_14, Sine_18, PlaneCosine_1C, PlaneSine_20;
    public byte Limited_24;
    public float LowCosine_28, LowSine_2C, HighCosine_30, HighSine_34;
    public byte TurnScaled_38;
    public float TurnShare_3C;
}

// 2026-12-14
public sealed class IkSolver : IkLink
{
    public float EndX_44, EndY_48;
    public int LinkCount_4C;
    public float TargetX_50, TargetY_54;
}

// 2026-12-14
public sealed class LinkIk
{
    private const float TurnTolerance = 0.0005f, LimitTolerance = 5e-05f, InverseEpsilon = 1e-10f, LengthEpsilon = 2.4999998e-09f;
    private const float SquareRootOfHalf = 0.70710677f;
    private const int ArmChainLinks = 5, ArmChainSteps = 2;

    private static readonly float[] ArmLengths = { 0.37f, 0.3f, 0.9f, 0.256f, 0.29f };
    private static readonly float[] ArmAngles = { -0.15707964f, -1.1780972f, 1.5707964f, 1.5707964f, 0.7853982f };
    private static readonly float[] ArmLimits =
    {
        -1.2566371f, -0.31415927f, -2.5132742f, -0.62831855f, 0f, 2.3561945f, 1.2566371f, 1.8849558f, 0.15707964f, 1.4137167f,
    };

    public Vector4 Start_0, End_10, Direction_20;
    public readonly IkSolver Solver_30 = new();
    private readonly Vector4[] _points = new Vector4[ArmChainLinks];

    // 2026-12-14
    public static LinkIk Create_14D680()
    {
        var made = new LinkIk();
        ConstructIkSolver_18B5A0(made.Solver_30);
        made.SetIkLinks_18B0D0(ArmChainLinks, ArmLengths, ArmAngles);
        for (int i = 0; i < ArmChainLinks; i++) made.SetLimits_181D20(i + 1, ArmLimits[2 * i], ArmLimits[2 * i + 1]);
        return made;
    }

    // 2026-12-14
    public int Solve(Vector3 start, Vector3 end, Vector3[] points)
    {
        int result = Solve(new Vector4(start, 1f), new Vector4(end, 1f), _points);
        for (int i = 0; i < points.Length; i++) points[i] = new Vector3(_points[i].X, _points[i].Y, _points[i].Z);
        return result;
    }

    // 2026-12-14
    public int Solve(in Vector4 start, in Vector4 end, Vector4[] points)
    {
        Setup_18B0F0(start, end);
        return Output_18B290(points, ArmChainSteps, LengthEpsilon);
    }

    // 2026-12-14
    public void SetIkLinks_18B0D0(int count, float[] lengths, float[]? angles)
    {
        if (angles is not null) AddIkLinks_182150(Solver_30, count, lengths, angles);
    }

    // 2026-12-14
    public void Setup_18B0F0(in Vector4 start, in Vector4 end)
    {
        Start_0 = start;
        End_10 = end;
        var direction = end;
        direction.X = GameMath.Ps2Sub(direction.X, start.X);
        direction.Y = 0f;
        direction.Z = GameMath.Ps2Sub(direction.Z, start.Z);
        float inverse = GameMath.InvLength_11C030(LengthEpsilon, direction.X, direction.Y, direction.Z);
        direction.X = GameMath.Ps2Mul(direction.X, inverse);
        direction.Y = GameMath.Ps2Mul(direction.Y, inverse);
        direction.Z = GameMath.Ps2Mul(direction.Z, inverse);
        Direction_20 = direction;
        IkPlanePoint_18B220(out Solver_30.TargetX_50, out Solver_30.TargetY_54, end);
    }

    // 2026-12-14
    public void IkPlanePoint_18B220(out float along, out float height, in Vector4 point)
    {
        float x = GameMath.Ps2Sub(point.X, Start_0.X);
        float y = GameMath.Ps2Sub(point.Y, Start_0.Y);
        float z = GameMath.Ps2Sub(point.Z, Start_0.Z);
        along = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(x, Direction_20.X), GameMath.Ps2Mul(y, Direction_20.Y)), GameMath.Ps2Mul(z, Direction_20.Z));
        height = y;
    }

    // 2026-12-14
    public int Output_18B290(Vector4[] points, int steps, float tolerance)
    {
        int result = RunIkSolver_18B6E0(Solver_30, steps, tolerance);
        int joints = 0;
        for (var link = Solver_30.Next_0!; link.Next_0 is { } next; link = next)
        {
            points[joints] = PlanePointInWorld(next.X_8, next.Y_C);
            joints++;
        }
        points[joints] = PlanePointInWorld(Solver_30.EndX_44, Solver_30.EndY_48);
        return result;
    }

    // 2026-12-14
    private Vector4 PlanePointInWorld(float x, float y)
    {
        var point = Direction_20;
        point.X = GameMath.Ps2Mul(point.X, x);
        point.Y = GameMath.Ps2Mul(point.Y, x);
        point.Z = GameMath.Ps2Mul(point.Z, x);
        point.Y = GameMath.Ps2Add(point.Y, y);
        point.X = GameMath.Ps2Add(point.X, Start_0.X);
        point.Y = GameMath.Ps2Add(point.Y, Start_0.Y);
        point.Z = GameMath.Ps2Add(point.Z, Start_0.Z);
        return point;
    }

    // 2026-12-14
    public void SetLimits_181D20(int linkNumber, float? low, float? high)
    {
        var limited = Solver_30.Next_0!;
        for (int skipped = 1; skipped < linkNumber; skipped++) limited = limited.Next_0!;
        float sine, cosine;
        if (low is { } lowRadians)
        {
            LimitSinCos(lowRadians, out sine, out cosine);
            SetIkLowLimit_18B568(limited, sine, cosine);
        }
        else SetIkLowLimit_18B568(limited, 0f, 1f);
        if (high is { } highRadians)
        {
            LimitSinCos(highRadians, out sine, out cosine);
            SetIkHighLimit_18B580(limited, sine, cosine);
        }
        else SetIkHighLimit_18B580(limited, 0f, 1f);
    }

    // 2026-12-14
    private static void LimitSinCos(float radians, out float sine, out float cosine)
    {
        (cosine, sine) = GameMath.CosSin_18B918(GameMath.FromValue_11BFA0(radians, 0));
        float off = GameMath.Ps2Sub(GameMath.Ps2Add(GameMath.Ps2Mul(cosine, cosine), GameMath.Ps2Mul(sine, sine)), 1f);
        if (!(GameMath.Ps2Mul(off, off) <= TurnTolerance)) Normalize_18C548(ref sine, ref cosine, TurnTolerance);
    }

    // 2026-12-14
    public static void SetIkLowLimit_18B568(IkLink link, float sine, float cosine)
    {
        link.LowSine_2C = sine;
        link.Limited_24 = 1;
        link.LowCosine_28 = cosine;
    }

    // 2026-12-14
    public static void SetIkHighLimit_18B580(IkLink link, float sine, float cosine)
    {
        link.HighSine_34 = sine;
        link.Limited_24 = 1;
        link.HighCosine_30 = cosine;
    }

    // 2026-12-14
    public static IkSolver ConstructIkSolver_18B5A0(IkSolver solver)
    {
        IkLink root = solver;
        root.Next_0 = null;
        root.Previous_4 = null;
        root.X_8 = 0f;
        root.Y_C = 0f;
        root.Length_10 = 0f;
        root.Sine_18 = 0f;
        root.Limited_24 = 0;
        root.TurnScaled_38 = 0;
        root.TurnShare_3C = 1f;
        root.Cosine_14 = 1f;
        Fk_18B408(root);
        solver.LinkCount_4C = 0;
        return solver;
    }

    // 2026-12-14
    public static void AddIkLinks_182150(IkSolver solver, int count, float[] lengths, float[]? angles)
    {
        IkLink? previous = null;
        for (int index = 0; index < count; index++)
        {
            float length = lengths[index];
            float radians = angles is not null ? angles[index] : 0f;
            IkLink last = solver;
            while (last.Next_0 is { } after) last = after;
            var link = new IkLink
            {
                X_8 = 0f, Previous_4 = previous, Length_10 = length, Next_0 = null, Y_C = 0f, Limited_24 = 0, TurnScaled_38 = 0, TurnShare_3C = 1f,
            };
            (link.Cosine_14, link.Sine_18) = GameMath.CosSin_18B918(GameMath.FromValue_11BFA0(radians, 0));
            Fk_18B408(link);
            last.Next_0 = link;
            previous = link;
        }
        solver.LinkCount_4C = CountIkLinks_18B6B0(solver);
    }

    // 2026-12-14
    public static int CountIkLinks_18B6B0(IkSolver solver)
    {
        int count = 0;
        for (var link = solver.Next_0; link is not null; link = link.Next_0) count++;
        return count;
    }

    // 2026-12-14
    public static int RunIkSolver_18B6E0(IkSolver solver, int steps, float tolerance) => Ccd_182378(solver, steps, tolerance);

    // 2026-12-14
    private static float InverseLengthOf(float x, float y) =>
        InverseUnlessWithin(GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(x, x), GameMath.Ps2Mul(y, y))), InverseEpsilon);

    // 2026-12-14
    private static float InverseUnlessWithin(float value, float epsilon) =>
        epsilon < value || value < -epsilon ? GameMath.Ps2Div(1f, value) : 0f;

    // 2026-12-14
    private static void TurnIkLinkBetween(IkLink link, float fromX, float fromY, float toX, float toY)
    {
        float sine = GameMath.Ps2Sub(GameMath.Ps2Mul(fromX, toY), GameMath.Ps2Mul(fromY, toX));
        float cosine = GameMath.Ps2Add(GameMath.Ps2Mul(fromX, toX), GameMath.Ps2Mul(fromY, toY));
        float inverse = InverseUnlessWithin(GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(cosine, cosine), GameMath.Ps2Mul(sine, sine))), InverseEpsilon);
        if (0f < inverse) Rotate_18B4A0(link, ref link.Sine_18, ref link.Cosine_14, GameMath.Ps2Mul(sine, inverse), GameMath.Ps2Mul(cosine, inverse));
    }

    // 2026-12-14
    private static int Ccd_182378(IkSolver solver, int steps, float tolerance)
    {
        int step = 0;
        var first = solver.Next_0!;
        float toTargetX = GameMath.Ps2Sub(solver.TargetX_50, first.X_8);
        float toTargetY = GameMath.Ps2Sub(solver.TargetY_54, first.Y_C);
        float distanceSquared = GameMath.Ps2Add(GameMath.Ps2Mul(toTargetX, toTargetX), GameMath.Ps2Mul(toTargetY, toTargetY));
        float reach = 0f;
        var last = first;
        for (IkLink? link = first; link is not null; link = link.Next_0)
        {
            reach = GameMath.Ps2Add(reach, link.Length_10);
            last = link;
        }
        if (distanceSquared < GameMath.Ps2Mul(reach, reach))
        {
            IkLink? link = last;
            while (link is not null && step < steps)
            {
                float endX = GameMath.Ps2Add(GameMath.Ps2Mul(last.Length_10, last.PlaneCosine_1C), last.X_8);
                solver.EndX_44 = endX;
                float endY = GameMath.Ps2Add(GameMath.Ps2Mul(last.Length_10, last.PlaneSine_20), last.Y_C);
                solver.EndY_48 = endY;
                float targetX = solver.TargetX_50;
                float targetY = solver.TargetY_54;
                float missX = GameMath.Ps2Sub(targetX, endX);
                float missY = GameMath.Ps2Sub(targetY, endY);
                if (GameMath.Ps2Add(GameMath.Ps2Mul(missX, missX), GameMath.Ps2Mul(missY, missY))
                    <= GameMath.Ps2Mul(tolerance, GameMath.Ps2Add(GameMath.Ps2Mul(targetX, endX), GameMath.Ps2Mul(targetY, endY)))) break;
                float toX = GameMath.Ps2Sub(targetX, link.X_8);
                float toY = GameMath.Ps2Sub(targetY, link.Y_C);
                float fromX = GameMath.Ps2Sub(endX, link.X_8);
                float fromY = GameMath.Ps2Sub(endY, link.Y_C);
                float toInverse = InverseLengthOf(toX, toY);
                float fromInverse = InverseLengthOf(fromX, fromY);
                TurnIkLinkBetween(link, GameMath.Ps2Mul(fromX, fromInverse), GameMath.Ps2Mul(fromY, fromInverse),
                    GameMath.Ps2Mul(toX, toInverse), GameMath.Ps2Mul(toY, toInverse));
                Normalize_18C548(ref link.Sine_18, ref link.Cosine_14, TurnTolerance);
                Normalize_18C548(ref link.PlaneSine_20, ref link.PlaneCosine_1C, TurnTolerance);
                for (var k = link; k is not null; k = k.Next_0) Fk_18B408(k);
                if (link != solver.Next_0) link = link.Previous_4;
                else
                {
                    step++;
                    link = last;
                }
            }
        }
        else
        {
            var link = first;
            float alongX = GameMath.Ps2Sub(solver.TargetX_50, link.X_8);
            float alongY = GameMath.Ps2Sub(solver.TargetY_54, link.Y_C);
            float sine = GameMath.Ps2Add(GameMath.Ps2Mul(-alongX, link.PlaneSine_20), GameMath.Ps2Mul(alongY, link.PlaneCosine_1C));
            float cosine = GameMath.Ps2Add(GameMath.Ps2Mul(alongX, link.PlaneCosine_1C), GameMath.Ps2Mul(alongY, link.PlaneSine_20));
            float inverse = InverseUnlessWithin(GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(cosine, cosine), GameMath.Ps2Mul(sine, sine))), InverseEpsilon);
            if (0f < inverse) Rotate_18B4A0(link, ref link.Sine_18, ref link.Cosine_14, GameMath.Ps2Mul(sine, inverse), GameMath.Ps2Mul(cosine, inverse));
            for (var straight = link.Next_0; straight is not null; straight = straight.Next_0)
            {
                straight.Cosine_14 = 1f;
                straight.Sine_18 = 0f;
            }
        }
        for (var k = solver.Next_0; k is not null; k = k.Next_0) Fk_18B408(k);
        solver.EndX_44 = GameMath.Ps2Add(GameMath.Ps2Mul(last.Length_10, last.PlaneCosine_1C), last.X_8);
        solver.EndY_48 = GameMath.Ps2Add(GameMath.Ps2Mul(last.Length_10, last.PlaneSine_20), last.Y_C);
        return step;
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

    // 2026-12-14
    private static void Rotate_18B4A0(IkLink link, ref float sine, ref float cosine, float turnSine, float turnCosine)
    {
        float scaledSine = turnSine, scaledCosine = turnCosine;
        if (link.TurnScaled_38 != 0) ScaleIkTurn_184020(ref scaledSine, ref scaledCosine, 2, link.TurnShare_3C);
        Rotate_18C670(ref sine, ref cosine, turnSine, turnCosine, TurnTolerance);
        Clamp_181EF0(link, ref sine, ref cosine, LimitTolerance);
    }

    // 2026-12-14
    private static void Fk_18B408(IkLink link)
    {
        link.PlaneCosine_1C = link.Cosine_14;
        link.PlaneSine_20 = link.Sine_18;
        if (link.Previous_4 is not { } previous) return;
        Rotate_18C670(ref link.PlaneSine_20, ref link.PlaneCosine_1C, previous.PlaneSine_20, previous.PlaneCosine_1C, TurnTolerance);
        link.X_8 = GameMath.Ps2Add(GameMath.Ps2Mul(previous.Length_10, previous.PlaneCosine_1C), previous.X_8);
        link.Y_C = GameMath.Ps2Add(GameMath.Ps2Mul(previous.Length_10, previous.PlaneSine_20), previous.Y_C);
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
        float inv = InverseUnlessWithin(GameMath.Ps2Sqrt(l2), InverseEpsilon);
        sin = GameMath.Ps2Mul(sin, inv);
        cos = GameMath.Ps2Mul(cos, inv);
    }

    // 2026-12-14
    private static void Clamp_181EF0(IkLink link, ref float sine, ref float cosine, float tolerance)
    {
        if (link.Limited_24 == 0) return;
        float toHigh = GameMath.Ps2Sub(GameMath.Ps2Mul(cosine, link.HighSine_34), GameMath.Ps2Mul(sine, link.HighCosine_30));
        if (-tolerance <= toHigh && GameMath.Ps2Sub(GameMath.Ps2Mul(cosine, link.LowSine_2C), GameMath.Ps2Mul(sine, link.LowCosine_28)) <= tolerance) return;
        float middleSine, middleCosine;
        float cosinePlusOne = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(link.LowCosine_28, link.HighCosine_30), GameMath.Ps2Mul(link.LowSine_2C, link.HighSine_34)), 1f);
        float scale = GameMath.Ps2Mul(GameMath.Ps2Sqrt(InverseUnlessWithin(cosinePlusOne, tolerance)), SquareRootOfHalf);
        if (0f < scale)
        {
            middleSine = GameMath.Ps2Mul(GameMath.Ps2Add(link.LowSine_2C, link.HighSine_34), scale);
            middleCosine = GameMath.Ps2Mul(GameMath.Ps2Add(link.LowCosine_28, link.HighCosine_30), scale);
            if (GameMath.Ps2Sub(GameMath.Ps2Mul(link.LowCosine_28, link.HighSine_34), GameMath.Ps2Mul(link.LowSine_2C, link.HighCosine_30)) < -tolerance)
            {
                middleSine = -middleSine;
                middleCosine = -middleCosine;
            }
        }
        else
        {
            middleSine = link.LowCosine_28;
            middleCosine = -link.LowSine_2C;
        }
        float s = sine, c = cosine;
        float toOpposite = GameMath.Ps2Sub(GameMath.Ps2Mul(c, -middleSine), GameMath.Ps2Mul(s, -middleCosine));
        bool atOpposite = -tolerance <= toOpposite && toOpposite <= tolerance;
        if (!atOpposite)
        {
            if (-tolerance <= GameMath.Ps2Sub(GameMath.Ps2Mul(c, link.LowSine_2C), GameMath.Ps2Mul(s, link.LowCosine_28)) && toOpposite <= tolerance)
            {
                sine = link.LowSine_2C;
                cosine = link.LowCosine_28;
                return;
            }
            if (-tolerance <= toOpposite && GameMath.Ps2Sub(GameMath.Ps2Mul(c, link.HighSine_34), GameMath.Ps2Mul(s, link.HighCosine_30)) <= tolerance)
            {
                sine = link.HighSine_34;
                cosine = link.HighCosine_30;
                return;
            }
        }
        sine = middleSine;
        cosine = middleCosine;
    }
}
