using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-10-05
public sealed partial class AgentLabAgent
{
    private const int MaxSensors = 8;
    private const float SensorEps = 2.4999998e-09f;

    private sealed class Sensor_23F718
    {
        public required IReadOnlyList<uint> Args;
        public float Value;
        public bool Enabled = true;
        public int Last;
    }

    private List<Sensor_23F718>? _sensors110;
    private Vector3 _sensorDir170;
    private readonly List<AgentLabAgent> _sensorNear = new();
    internal float Influence08;

    private static uint SensorArg(IReadOnlyList<uint> a, int i) => i < a.Count ? a[i] : 0u;
    private static float SensorF(IReadOnlyList<uint> a, int i) => BitConverter.UInt32BitsToSingle(SensorArg(a, i));
    private static float Clamp_18C2A0(float v, float min, float max) => v < min ? min : max < v ? max : v;

    private void AddSensor_23D9E8(IReadOnlyList<uint> a)
    {
        _keep88 |= 0x400000; // 2026-12-02
        if (_sensors110 is null)
        {
            _sensors110 = new List<Sensor_23F718>(MaxSensors); // 2026-12-18
            _sensorDir170 = Vector3.Zero; // 2026-12-18
        }
        if (_sensors110.Count == MaxSensors || FindSensor_23F910((int)(SensorArg(a, 0) & 7)) is not null) return;
        _sensors110.Add(new Sensor_23F718 { Args = a });
    }

    // Amedo
    private void ReleasePerception_23DAA8() => _sensors110 = null;

    private Sensor_23F718? FindSensor_23F910(int type)
    {
        if (_sensors110 is not { } list) return null;
        foreach (var s in list)
            if ((SensorArg(s.Args, 0) & 7) == type) return s;
        return null;
    }

    private float SensorValue_22B140() => TakesPackets ? FindSensor_23F910(0)?.Value ?? 0f : 0f; // 2026-12-17

    public float? SensorValue(int type) => FindSensor_23F910(type)?.Value;

    private void SetSensor_223CB0(IReadOnlyList<uint> a)
    {
        if (FindSensor_23F910((int)(SensorArg(a, 0) & 0xFF)) is { } s) s.Value = Clamp_18C2A0(SensorF(a, 1), 0f, 1f);
    }

    private void SetInfluence_223DB0(IReadOnlyList<uint> a) => Influence08 = Clamp_18C2A0(SensorF(a, 0), -1f, 1f);

    private void UpdateSensors_2378C0()
    {
        if (_sensors110 is not { Count: > 0 } list) return;
        int now = World.NowTicks;
        foreach (var s in list)
        {
            if (!s.Enabled || !(GameMath.ZeroDenormal(SensorF(s.Args, 11)) <= GameMath.Ps2Mul(now - s.Last, World.Clocks.SecondsPerClockUnit_3097E0))) continue; // 2026-12-14
            s.Last = now;
            switch (SensorArg(s.Args, 0) & 7)
            {
                case 0: Flee_234338(s); break;
                case 1: Decay_23E810(s); break;
                case 2: Speed_23E730(s); break;
            }
        }
    }

    // 2026-12-18
    private static void Decay_23E810(Sensor_23F718 s) =>
        s.Value = Clamp_18C2A0(GameMath.Ps2Add(s.Value, GameMath.Ps2Mul(SensorF(s.Args, 10), 0.3f)), SensorF(s.Args, 12), SensorF(s.Args, 13));

    // 2026-12-18
    private void Speed_23E730(Sensor_23F718 s)
    {
        var v = OwnCharacter is { } character ? character.Velocity : _physics?.Body is { } body ? body.Velocity : _velocity;
        float speed = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(v.X, v.X), GameMath.Ps2Mul(v.Y, v.Y)), GameMath.Ps2Mul(v.Z, v.Z)));
        s.Value = Clamp_18C2A0(GameMath.Ps2Mul(speed, SensorF(s.Args, 14)), SensorF(s.Args, 12), SensorF(s.Args, 13));
    }

    // 2026-12-18
    private void Flee_234338(Sensor_23F718 s)
    {
        var a = s.Args;
        float min = SensorF(a, 12), max = SensorF(a, 13);
        var dir = Vector3.Zero;
        float sum = 0f;
        var near = Near_234230(a);
        if (near.Count > 0)
        {
            var p = SyncedPlacePosition();
            foreach (var other in near)
            {
                var q = other.SyncedPlacePosition();
                float dx = GameMath.Ps2Sub(p.X, q.X), dy = GameMath.Ps2Sub(p.Y, q.Y), dz = GameMath.Ps2Sub(p.Z, q.Z);
                float d2 = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(dx, dx), GameMath.Ps2Mul(dy, dy)), GameMath.Ps2Mul(dz, dz));
                float w = GameMath.Ps2Add(other.Influence08, GameMath.Ps2Mul(SensorF(a, 15), Facing_2346E0(other)));
                w = GameMath.Ps2Mul(w, GameMath.Ps2Sub(1f, Clamp_18C2A0(GameMath.Ps2Div(d2, SensorF(a, 9)), min, max)));
                float k = GameMath.InvLength_11C030(SensorEps, dx, dy, dz);
                float share = GameMath.Ps2Div(w, SensorF(a, 1));
                dir = new Vector3(GameMath.Ps2Add(dir.X, GameMath.Ps2Mul(GameMath.Ps2Mul(dx, k), w)),
                                  GameMath.Ps2Add(dir.Y, GameMath.Ps2Mul(GameMath.Ps2Mul(dy, k), w)),
                                  GameMath.Ps2Add(dir.Z, GameMath.Ps2Mul(GameMath.Ps2Mul(dz, k), w)));
                sum = GameMath.Ps2Add(sum, share);
            }
            sum = Clamp_18C2A0(sum, min, max);
            float kd = GameMath.InvLength_11C030(SensorEps, dir.X, dir.Y, dir.Z);
            dir = new Vector3(GameMath.Ps2Mul(dir.X, kd), GameMath.Ps2Mul(dir.Y, kd), GameMath.Ps2Mul(dir.Z, kd));
        }
        _sensorDir170 = dir;
        s.Value = s.Value <= sum ? sum : Clamp_18C2A0(GameMath.Ps2Add(s.Value, GameMath.Ps2Mul(SensorF(a, 10), 0.3f)), min, max);
    }

    // 2026-12-18
    private List<AgentLabAgent> Near_234230(IReadOnlyList<uint> a)
    {
        _sensorNear.Clear();
        uint arg0 = SensorArg(a, 0);
        int count = (int)(SensorArg(a, 7) & 0xFF);
        foreach (var o in World.QuerySphere(SyncedPlacePosition(), SensorF(a, 8), SensorArg(a, 2), 1, this, true, 0x10, true, 0x38))
        {
            if (o is not AgentLabAgent other) continue; // Amedo
            int id = other.Instance.ObjectId & 0x7FFF;
            for (int k = 0; k < count; k++)
            {
                uint word = SensorArg(a, 3 + k / 2);
                if (((k & 1) == 0 ? word & 0xFFFF : word >> 16) != id) continue;
                _sensorNear.Add(other);
                break;
            }
        }
        if ((arg0 & 8) != 0 && World.Player is { } player) _sensorNear.Add(player);
        return _sensorNear;
    }

    // 2026-12-18
    private float Facing_2346E0(AgentLabAgent other)
    {
        if (!other.TakesPackets || other._sensors110 is null || other.FindSensor_23F910(2) is not { } speed) return 0f; // 2026-12-18: the original checks the perception (+0x110) before PerceptionValue (0x234740)
        var p = SyncedPlacePosition();
        var q = other.SyncedPlacePosition();
        var m = other.PlaceMatrix_18AFA8();
        float dx = GameMath.Ps2Sub(p.X, q.X), dy = GameMath.Ps2Sub(p.Y, q.Y), dz = GameMath.Ps2Sub(p.Z, q.Z);
        float k = GameMath.InvLength_11C030(SensorEps, dx, dy, dz);
        float v = GameMath.Ps2Mul(speed.Value, GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(m.M31, GameMath.Ps2Mul(dx, k)), GameMath.Ps2Mul(m.M32, GameMath.Ps2Mul(dy, k))), GameMath.Ps2Mul(m.M33, GameMath.Ps2Mul(dz, k))));
        return GameMath.Ps2Add(v, v);
    }
}
