using System.Numerics;
using CrashEngine.Core;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Camera;

// Amedo 2026-09-28
public sealed partial class GameCamera
{
    public const uint Shake = 0x3BD7B0, ShakeHandle = 0x3BD7E0, RumbleTable = 0x3C6B80;
    private static readonly float ShakeEps = BitConverter.UInt32BitsToSingle(0x312BCC76);

    public CrashEngine.Core.GameRandom Rng { get; set; } = CrashEngine.Core.GameRandom.Shared; // Amedo
    public Action<uint, float>? Rumble { get; set; }

    public void ShakeInit_26F508(uint s)
    {
        M.U(s + 0x30, 0);
        Zero4(s);
        Zero4(s + 0x10);
        Zero4(s + 0x20);
        M.M(s + 0x40, Matrix4x4.Identity);
        M.F(s + 0x80, 1f);
        M.F(s + 0x88, 0.1f);
        M.F(s + 0x84, 1f);
    }

    public void ShakeTarget(uint cameraObj) // 2026-12-16
    {
        if (Handle(ShakeHandle) == cameraObj) return;
        M.U(ShakeHandle, cameraObj == 0 ? 0u : HandleOf(cameraObj));
    }

    private void NodeSyncPosition(uint node)
    {
        LoadPlace(node).SyncPosition(); // 2026-12-07
        StorePlace(node); // Amedo 2026-12-07
    }

    public uint NodeSetMatrix_18AF40(uint node, Matrix4x4 m) // 2026-12-16
    {
        uint moved = LoadPlace(node).SetPlaceMatrix_18AF40(m); // 2026-12-16
        StorePlace(node); // Amedo 2026-12-07
        return moved; // 2026-12-16
    }

    public void ShakeUpdate_26FB40(uint s)
    {
        uint obj = Handle(s + 0x30);
        if (obj == 0) return;
        uint node = M.U(obj + 8);
        NodeSyncPosition(node);
        NodeRefresh_18AFA8(node);
        M.M(s + 0x40, GameMath.RigidInverse_18E808(M.M(node)));
        var p = M.V(s);
        var add = M.V(s + 0x20);
        p = new Vector4(Ps2Add(p.X, add.X), Ps2Add(p.Y, add.Y), Ps2Add(p.Z, add.Z), p.W); // 2026-12-16
        M.V(s, p);
        Zero4(s + 0x20);
        var prev = M.V(s + 0x10);
        float nx = Ps2Add(p.X, Ps2Sub(p.X, prev.X)), ny = Ps2Add(p.Y, Ps2Sub(p.Y, prev.Y)), nz = Ps2Add(p.Z, Ps2Sub(p.Z, prev.Z)); // 2026-12-16
        M.V(s + 0x10, p);
        float k = M.F(s + 0x88);
        nx = Ps2Sub(nx, Ps2Mul(nx, k)); // 2026-12-16
        ny = Ps2Sub(ny, Ps2Mul(ny, k)); // 2026-12-16
        nz = Ps2Sub(nz, Ps2Mul(nz, k)); // 2026-12-16
        float len = Ps2Sqrt(Ps2Add(Ps2Add(Ps2Mul(nx, nx), Ps2Mul(ny, ny)), Ps2Mul(nz, nz))); // 2026-12-16
        float max = M.F(s + 0x80);
        if (max < len)
        {
            float r = Ps2Div(max, len); // 2026-12-16
            nz = Ps2Mul(nz, r); // 2026-12-16
            nx = Ps2Mul(nx, r); // 2026-12-16
            ny = Ps2Mul(ny, r); // 2026-12-16
        }
        M.F(s, nx);
        M.F(s + 4, ny);
        M.F(s + 8, nz);
    }

    private Vector4 ShakeLocal(uint s, Vector4 source)
    {
        uint node = M.U(Handle(s + 0x30) + 8);
        NodeSyncPosition(node);
        var e = M.V(node + 0x40);
        return GameMath.Rotate3_18E4B8(M.M(s + 0x40), new Vector4(Ps2Sub(e.X, source.X), Ps2Sub(e.Y, source.Y), Ps2Sub(e.Z, source.Z), e.W)); // 2026-12-16
    }

    private static float LenSqPs2(in Vector4 v) => LengthSquared_18AE00(new Vector3(v.X, v.Y, v.Z)); // 2026-12-16

    public void Impulse_26F5E8(float strength, float falloff, uint s, Vector4 source)
    {
        if (Handle(s + 0x30) == 0) return;
        var v = ShakeLocal(s, source);
        if (0.0001f < falloff) strength = Ps2Div(strength, Ps2Add(Ps2Mul(LenSqPs2(v), falloff), 1f)); // 2026-12-16
        float inv = GameMath.InvLength_11C030(ShakeEps, v);
        v = new Vector4(Ps2Mul(v.X, inv), Ps2Mul(v.Y, inv), Ps2Mul(v.Z, inv), v.W); // 2026-12-16
        var jittered = Rng.JitterVector_23C848(new Vector3(v.X, v.Y, v.Z), 0.2f, 1f, 1f, 1f);
        v = new Vector4(jittered, v.W);
        float ix = Ps2Mul(v.X, strength), iy = Ps2Mul(v.Y, strength), iz = Ps2Mul(v.Z, strength); // 2026-12-16
        M.F(s + 0x20, Ps2Add(M.F(s + 0x20), ix)); // 2026-12-16
        M.F(s + 0x24, Ps2Add(M.F(s + 0x24), iy)); // 2026-12-16
        M.F(s + 0x28, Ps2Add(M.F(s + 0x28), iz)); // 2026-12-16
        Rumble_27B4F0(strength);
    }

    public void ImpulseAxes_26F7E8(float ax, float ay, float az, float falloff, uint s, Vector4 source)
    {
        if (Handle(s + 0x30) == 0) return;
        var v = ShakeLocal(s, source);
        float ox, oy, oz, peak;
        if (0.0001f < falloff)
        {
            float k = Ps2Div(1f, Ps2Add(Ps2Mul(LenSqPs2(v), falloff), 1f)); // 2026-12-16
            float kz = Ps2Mul(az, k), kx = Ps2Mul(ax, k), ky = Ps2Mul(ay, k); // 2026-12-16
            ox = 0f < v.X ? kx : -kx;
            oy = 0f < v.Y ? ky : -ky;
            oz = 0f < v.Z ? kz : -kz;
            peak = kx;
            if (peak < ky) peak = ky;
            if (peak < kz) peak = kz;
        }
        else
        {
            float inv = GameMath.InvLength_11C030(ShakeEps, v);
            ox = Ps2Mul(Ps2Mul(v.X, inv), ax); // 2026-12-16
            oy = Ps2Mul(Ps2Mul(v.Y, inv), ay); // 2026-12-16
            oz = Ps2Mul(Ps2Mul(v.Z, inv), az); // 2026-12-16
            peak = ax;
            if (peak < ay) peak = ay;
            if (peak < az) peak = az;
        }
        M.F(s + 0x20, Ps2Add(M.F(s + 0x20), ox)); // 2026-12-16
        M.F(s + 0x24, Ps2Add(M.F(s + 0x24), oy)); // 2026-12-16
        M.F(s + 0x28, Ps2Add(M.F(s + 0x28), oz)); // 2026-12-16
        Rumble_27B4F0(peak);
    }

    public void Rumble_27B4F0(float strength)
    {
        int level = Trunc(Ps2Mul(strength, 1024f)); // 2026-12-16
        if (!(level < 0x100)) level = 0xFF;
        if (!(0x13 < level)) level = 0x14;
        SetRumble(0x21u | ((uint)(level & 0xFF) << 7), BitConverter.SingleToUInt32Bits(0.4f)); // 2026-12-16
    }

    // 2026-12-16
    public void RumbleSet_2B36D0(uint request) => SetRumble(M.U(request), M.U(request + 4));

    private void SetRumble(uint word, uint seconds) // 2026-12-16
    {
        if (!M.IsMapped(RumbleTable)) M.Map(RumbleTable, 0x100, "pad rumble table");
        uint e = RumbleTable + ((word & 0x1F) - 1) * 8;
        M.U(e, word);
        M.U(e + 4, seconds);
        M.U(e, M.U(e) | 0x20);
        Rumble?.Invoke(M.U(e), BitConverter.UInt32BitsToSingle(seconds));
    }
}
