using System.Numerics;
using CrashEngine.Core;
using CrashEngine.Runtime.AgentLab;

namespace CrashEngine.Runtime.Physics;

// 2026-12-09
public sealed class MassSprings
{
    // 2026-12-09
    public sealed class Point
    {
        public float Mass_0, Drag_4;
        public byte Pinned_8;
        public Vector4 Position_10, Velocity_20, Force_30;

        // 2026-12-10
        public void Stop_190DF0()
        {
            Velocity_20 = GameMath.DefaultBoxMin_3234D0;
            Velocity_20.W = 1f;
            Force_30 = GameMath.DefaultBoxMin_3234D0;
            Force_30.W = 1f;
        }

        // 2026-12-09
        public void Move_18F388(float seconds, Vector4? fixedAxis)
        {
            float share = GameMath.Ps2Div(seconds, Mass_0);
            float x = GameMath.Ps2Mul(Force_30.X, share);
            float y = GameMath.Ps2Mul(Force_30.Y, share);
            float z = GameMath.Ps2Mul(Force_30.Z, share);
            float kept = GameMath.Ps2Sub(1f, GameMath.Ps2Mul(Drag_4, seconds));
            Velocity_20.X = GameMath.Ps2Add(Velocity_20.X, x);
            Velocity_20.Y = GameMath.Ps2Add(Velocity_20.Y, y);
            Velocity_20.Z = GameMath.Ps2Add(Velocity_20.Z, z);
            if (fixedAxis is { } axis) GameMath.RemoveAlong_18DC90(ref Velocity_20, axis, false);
            Position_10.X = GameMath.Ps2Add(Position_10.X, GameMath.Ps2Mul(Velocity_20.X, seconds));
            Position_10.Y = GameMath.Ps2Add(Position_10.Y, GameMath.Ps2Mul(Velocity_20.Y, seconds));
            Position_10.Z = GameMath.Ps2Add(Position_10.Z, GameMath.Ps2Mul(Velocity_20.Z, seconds));
            if (0f < kept)
            {
                Velocity_20.X = GameMath.Ps2Mul(Velocity_20.X, kept);
                Velocity_20.Y = GameMath.Ps2Mul(Velocity_20.Y, kept);
                Velocity_20.Z = GameMath.Ps2Mul(Velocity_20.Z, kept);
            }
            else
            {
                Velocity_20 = GameMath.DefaultBoxMin_3234D0;
                Velocity_20.W = 1f;
            }
        }
    }

    // 2026-12-09
    public sealed class Link
    {
        public Point Start_0 = null!, End_4 = null!;
        public float RestLength_8, Stiffness_C, Damping_10;

        // 2026-12-09
        public void Apply_18F1D0()
        {
            Point end = End_4, start = Start_0;
            float x = GameMath.Ps2Sub(end.Position_10.X, start.Position_10.X);
            float y = GameMath.Ps2Sub(end.Position_10.Y, start.Position_10.Y);
            float z = GameMath.Ps2Sub(end.Position_10.Z, start.Position_10.Z);
            float length = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(x, x), GameMath.Ps2Mul(y, y)), GameMath.Ps2Mul(z, z)));
            if (!(0.001f <= length)) return;
            float inverse = GameMath.Ps2Div(1f, length);
            x = GameMath.Ps2Mul(x, inverse);
            y = GameMath.Ps2Mul(y, inverse);
            z = GameMath.Ps2Mul(z, inverse);
            float partX = GameMath.Ps2Sub(end.Velocity_20.X, start.Velocity_20.X);
            float partY = GameMath.Ps2Sub(end.Velocity_20.Y, start.Velocity_20.Y);
            float partZ = GameMath.Ps2Sub(end.Velocity_20.Z, start.Velocity_20.Z);
            float parting = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(partX, x), GameMath.Ps2Mul(partY, y)), GameMath.Ps2Mul(partZ, z));
            float force = GameMath.Ps2Add(GameMath.Ps2Mul(Stiffness_C, GameMath.Ps2Sub(length, RestLength_8)), GameMath.Ps2Mul(Damping_10, parting));
            x = GameMath.Ps2Mul(x, force);
            y = GameMath.Ps2Mul(y, force);
            z = GameMath.Ps2Mul(z, force);
            end.Force_30.X = GameMath.Ps2Sub(end.Force_30.X, x);
            end.Force_30.Y = GameMath.Ps2Sub(end.Force_30.Y, y);
            end.Force_30.Z = GameMath.Ps2Sub(end.Force_30.Z, z);
            start = Start_0;
            start.Force_30.X = GameMath.Ps2Add(start.Force_30.X, x);
            start.Force_30.Y = GameMath.Ps2Add(start.Force_30.Y, y);
            start.Force_30.Z = GameMath.Ps2Add(start.Force_30.Z, z);
        }
    }

    // 2026-12-09
    public sealed class Strand
    {
        public Link[] Links_0 = [];
        public uint LinkCount_4, LinkCapacity_8, LinkGrowth_C;
        public uint Segments_14;
        public Point First_18 = null!, Last_1C = null!;

        // 2026-12-09
        public void ApplySprings_18F138()
        {
            for (int i = 0; i >= 0 && (uint)i < LinkCount_4; i++) Links_0[i].Apply_18F1D0();
        }

        // 2026-12-10
        public void Construct_191338(uint segments, MassSprings body)
        {
            LinkCount_4 = 0;
            LinkGrowth_C = 10;
            LinkCapacity_8 = 10;
            Links_0 = new Link[10];
            Segments_14 = segments;
            Vector4 down = new(0f, -1f, 0f, 1f);
            Vector4 origin = new(0f, 0f, 0f, 1f);
            Build_190400(down, origin, body);
        }

        // 2026-12-10
        public void Build_190400(in Vector4 along, in Vector4 start, MassSprings body)
        {
            float length = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(along.X, along.X), GameMath.Ps2Mul(along.Y, along.Y)), GameMath.Ps2Mul(along.Z, along.Z)));
            float restLength = GameMath.Ps2Div(length, UnsignedToFloat(Segments_14));
            Vector4 position = start;
            Vector4 step = along;
            First_18 = body.AddPoint(position);
            float share = GameMath.Ps2Div(1f, UnsignedToFloat(Segments_14));
            step.X = GameMath.Ps2Mul(step.X, share);
            step.Y = GameMath.Ps2Mul(step.Y, share);
            step.Z = GameMath.Ps2Mul(step.Z, share);
            position.X = GameMath.Ps2Add(position.X, step.X);
            position.Y = GameMath.Ps2Add(position.Y, step.Y);
            position.Z = GameMath.Ps2Add(position.Z, step.Z);
            Point previous = First_18;
            for (uint index = 1; index < Segments_14; index++)
            {
                Point point = body.AddPoint(position);
                AddLink(previous, point, restLength);
                previous = point;
                position.X = GameMath.Ps2Add(position.X, step.X);
                position.Y = GameMath.Ps2Add(position.Y, step.Y);
                position.Z = GameMath.Ps2Add(position.Z, step.Z);
            }
            Last_1C = body.AddPoint(position);
            AddLink(previous, Last_1C, restLength);
        }

        // 2026-12-10
        private void AddLink(Point start, Point end, float restLength)
        {
            Link link = new() { Start_0 = start, End_4 = end, RestLength_8 = restLength, Stiffness_C = 1000f, Damping_10 = 0f };
            Append(ref Links_0, LinkCount_4, ref LinkCapacity_8, LinkGrowth_C, link);
            LinkCount_4++;
        }

        // 2026-12-10
        public void SetSprings_190CE0(float stiffness, float damping)
        {
            for (int i = 0; i >= 0 && (uint)i < LinkCount_4; i++)
            {
                Link link = Links_0[i];
                link.Damping_10 = damping;
                link.Stiffness_C = stiffness;
            }
        }

        // 2026-12-10
        public void Pin_191428(Vector4? point)
        {
            Point first = First_18;
            if (point is not { } at)
            {
                first.Pinned_8 = 0;
                return;
            }
            first.Pinned_8 = 1;
            first.Position_10 = at;
            first.Stop_190DF0();
        }

        // 2026-12-10
        public void Lay_1909A0(in Vector4 start, in Vector4 end)
        {
            Vector4 position = start;
            Vector4 step = end;
            step.X = GameMath.Ps2Sub(step.X, position.X);
            step.Y = GameMath.Ps2Sub(step.Y, position.Y);
            step.Z = GameMath.Ps2Sub(step.Z, position.Z);
            float share = GameMath.Ps2Div(1f, UnsignedToFloat(Segments_14));
            step.X = GameMath.Ps2Mul(step.X, share);
            step.Y = GameMath.Ps2Mul(step.Y, share);
            step.Z = GameMath.Ps2Mul(step.Z, share);
            float restLength = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(step.X, step.X), GameMath.Ps2Mul(step.Y, step.Y)), GameMath.Ps2Mul(step.Z, step.Z)));
            for (int i = 0; i >= 0 && (uint)i < LinkCount_4; i++)
            {
                Link link = Links_0[i];
                Point point = link.Start_0;
                point.Position_10 = position;
                point.Stop_190DF0();
                link.RestLength_8 = restLength;
                position.X = GameMath.Ps2Add(position.X, step.X);
                position.Y = GameMath.Ps2Add(position.Y, step.Y);
                position.Z = GameMath.Ps2Add(position.Z, step.Z);
            }
            Last_1C.Position_10 = position;
            Last_1C.Stop_190DF0();
        }
    }

    private static readonly float SecondsPerClockUnit = AnimationPlayback.SecondsPerClockUnit; // 2026-12-15

    public uint Passes_0;
    public Vector4 FixedAxis_10;
    public Point[] Points_20 = [];
    public uint PointCount_24, PointCapacity_28, PointGrowth_2C;
    public Strand[] Strands_30 = [];
    public uint StrandCount_34, StrandCapacity_38, StrandGrowth_3C;

    // 2026-12-10
    private static float UnsignedToFloat(uint value)
    {
        if ((int)value >= 0) return GameMath.CvtSW((int)value);
        float half = GameMath.CvtSW((int)((value & 1) | (value >> 1)));
        return GameMath.Ps2Add(half, half);
    }

    // 2026-12-10
    private static void Append<T>(ref T[] data, uint count, ref uint capacity, uint growth, T item)
    {
        if (count == capacity)
        {
            uint grown = count + growth;
            T[] moved = new T[grown];
            for (uint i = 0; i < count; i++) moved[i] = data[i];
            data = moved;
            capacity = grown;
        }
        data[count] = item;
    }

    // 2026-12-10
    internal Point AddPoint(in Vector4 position)
    {
        Point point = new() { Mass_0 = 1f, Position_10 = position, Drag_4 = 0f, Pinned_8 = 0 };
        point.Stop_190DF0();
        Append(ref Points_20, PointCount_24, ref PointCapacity_28, PointGrowth_2C, point);
        PointCount_24++;
        return point;
    }

    // 2026-12-10
    public void AddChain_191098(Strand chain)
    {
        Append(ref Strands_30, StrandCount_34, ref StrandCapacity_38, StrandGrowth_3C, chain);
        StrandCount_34++;
    }

    // 2026-12-10
    public void SetDrag_190FF0(float drag)
    {
        for (int i = 0; i >= 0 && (uint)i < PointCount_24; i++) Points_20[i].Drag_4 = drag;
    }

    // 2026-12-09
    public void StartForces_18F4F8(Vector4? force, Vector4? gravity)
    {
        for (int i = 0; i >= 0 && (uint)i < PointCount_24; i++)
        {
            Point point = Points_20[i];
            if (point.Pinned_8 != 0)
            {
                point.Force_30 = GameMath.DefaultBoxMin_3234D0;
                point.Force_30.W = 1f;
                continue;
            }
            Vector4 total;
            if (gravity is { } pull)
            {
                total = pull;
                total.X = GameMath.Ps2Mul(total.X, point.Mass_0);
                total.Y = GameMath.Ps2Mul(total.Y, point.Mass_0);
                total.Z = GameMath.Ps2Mul(total.Z, point.Mass_0);
            }
            else
            {
                total = GameMath.DefaultBoxMin_3234D0;
                total.W = 1f;
            }
            if (force is { } push)
            {
                total.X = GameMath.Ps2Add(total.X, push.X);
                total.Y = GameMath.Ps2Add(total.Y, push.Y);
                total.Z = GameMath.Ps2Add(total.Z, push.Z);
            }
            point.Force_30 = total;
        }
    }

    // 2026-12-09
    public void MovePoints_18F678(float seconds)
    {
        Vector4? fixedAxis = MathF.Abs(FixedAxis_10.X) <= 5e-05f && MathF.Abs(FixedAxis_10.Y) <= 5e-05f &&
            MathF.Abs(FixedAxis_10.Z) <= 5e-05f ? null : FixedAxis_10;
        for (int i = 0; i >= 0 && (uint)i < PointCount_24; i++)
        {
            Point point = Points_20[i];
            if (point.Pinned_8 == 0) point.Move_18F388(seconds, fixedAxis);
        }
    }

    // 2026-12-09
    public void Simulate_18F938(TimeClock clock, Vector4? force, Vector4? gravity)
    {
        if (!clock.Running_00) return;
        float seconds = GameMath.Ps2Mul((int)clock.Advance_08, SecondsPerClockUnit);
        uint passes = Passes_0;
        if (0.02f < seconds) passes *= (uint)GameMath.Trunc(GameMath.Ps2Mul(seconds, 50f));
        float count;
        if ((int)passes >= 0) count = GameMath.CvtSW((int)passes);
        else
        {
            float half = GameMath.CvtSW((int)((passes & 1) | (passes >> 1)));
            count = GameMath.Ps2Add(half, half);
        }
        float step = GameMath.Ps2Div(seconds, count);
        if (passes == 0) return;
        uint pass = 0;
        do
        {
            StartForces_18F4F8(force, gravity);
            pass++;
            for (int i = 0; i >= 0 && (uint)i < StrandCount_34; i++) Strands_30[i].ApplySprings_18F138();
            MovePoints_18F678(step);
        }
        while (pass < passes);
    }
}
