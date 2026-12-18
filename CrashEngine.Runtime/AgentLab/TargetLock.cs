using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.AgentLab;

// Amedo
public sealed class TargetLock
{
    private const uint QueryMask = 0x3FF000;
    private const float Eps = 2.4999998e-09f;
    private static readonly HullBuilder Builder = new();
    private static readonly (AgentLabAgent? Agent, int Score)[] Found_30B860 = new (AgentLabAgent?, int)[0x40]; // 2026-12-14
    private static int FoundCount_3095A4; // 2026-12-14
    private static readonly Comparison<(AgentLabAgent? Agent, int Score)> ByScore_161CB8 = (a, b) => unchecked(a.Score - b.Score); // 2026-12-14

    public ulong Word;
    public uint Mask;
    public Vector4 Offset;
    public float Length, Near, Far;
    public readonly (byte Id, byte Priority)[] Kinds = new (byte, byte)[16];
    public int Confirmed;
    private AgentLabAgent? _target, _marker;
    public Matrix4x4 TargetMatrix;
    public Matrix4x4 Frame;
    public ConvexHull Hull = new();

    public int KindCount => (int)((Word >> 8) & 0xF);
    public bool AnyInstance => (Word & 0x1000) != 0;
    public AgentLabAgent? Target => Live(ref _target);
    public AgentLabAgent? Marker => Live(ref _marker);
    public Vector3 AimPoint => new(TargetMatrix.M41, TargetMatrix.M42, TargetMatrix.M43);

    private static AgentLabAgent? Live(ref AgentLabAgent? handle)
    {
        if (handle is { Destroyed: true }) handle = null;
        return handle;
    }

    public void Construct_15D128()
    {
        Mask = 0;
        _target = null;
        _marker = null;
        Hull = new ConvexHull();
        Word &= ~0xFFFFFFFFUL;
        Reset_15D178();
    }

    public void Reset_15D178()
    {
        ulong keep = Word & 0x1F00UL;
        Word = (Word & ~0xFFFFFFFFUL) | keep;
        Confirmed = 0;
        _target = null;
        _marker = null;
    }

    public void SetShape_161CC8(float length, float near, float far)
    {
        Length = length;
        Near = near;
        Far = far;
        MakeHull_15CE18(false);
    }

    public void SetFlatShape_161CF8(float length, float near, float far)
    {
        Length = length;
        Near = near;
        Far = far;
        MakeHull_15CE18(true);
    }

    public void AddKind_161DE8(byte id, byte priority)
    {
        int k = KindCount;
        Kinds[k] = (id, priority);
        Word = (Word & ~0xF00UL) | ((ulong)((k + 1) & 0xF) << 8);
    }

    // 2026-12-14
    private void MakeHull_15CE18(bool flat)
    {
        float b = Near;
        float f5 = Ps2Add(Ps2Mul(Far, 0.5f), Ps2Mul(b, 0.5f));
        float f7 = Ps2Add(Ps2Mul(Length, 0.5f), -0.25f);
        float f4, f6;
        if (flat) { f4 = -b; f6 = -f5; }
        else { f4 = -f5; f6 = f4; }
        float c = Far, a = Length;
        Span<Vector4> v =
        [
            new(-b, -b, -0.5f, 1f), new(b, -b, -0.5f, 1f), new(b, b, -0.5f, 1f), new(-b, b, -0.5f, 1f),
            new(f6, f4, f7, 1f), new(f5, f4, f7, 1f), new(f5, f5, f7, 1f), new(f6, f5, f7, 1f),
            new(-c, f4, a, 1f), new(c, f4, a, 1f), new(c, f5, a, 1f), new(-c, f5, a, 1f),
        ];
        var hb = Builder;
        hb.Begin_1FFF00();
        foreach (var p in v) hb.AddPoint_1FFF80(p);
        hb.AddQuad_1FB450(v[0], v[1], v[2], v[3]);
        hb.AddQuad_1FB450(v[0], v[4], v[5], v[1]);
        hb.AddQuad_1FB450(v[1], v[5], v[6], v[2]);
        hb.AddQuad_1FB450(v[3], v[2], v[6], v[7]);
        hb.AddQuad_1FB450(v[3], v[7], v[4], v[0]);
        hb.AddQuad_1FB450(v[4], v[8], v[9], v[5]);
        hb.AddQuad_1FB450(v[5], v[9], v[10], v[6]);
        hb.AddQuad_1FB450(v[7], v[6], v[10], v[11]);
        hb.AddQuad_1FB450(v[7], v[11], v[8], v[4]);
        hb.AddQuad_1FB450(v[9], v[8], v[11], v[10]);
        hb.EndPoints_1FFF20();
        if (hb.Finish_1FFF28(out var hull)) Hull = hull;
    }

    private static bool HasComponent(AgentLabAgent a, byte id) => id < 32 && (a.ComponentMask & (1u << id)) != 0;

    private int Priority(AgentLabAgent a)
    {
        for (int j = 0; j < KindCount; j++)
            if (HasComponent(a, Kinds[j].Id)) return Kinds[j].Priority << 24;
        return 0;
    }

    public bool CanTarget_15C978(AgentLabAgent? a)
    {
        if (a is null || a.Destroyed || (a.AgentFlags & 1) != 0) return false;
        if (!AnyInstance && !a.LockOnFlag_200) return false;
        return 0 < Priority(a);
    }

    public bool TargetPoint_161DB8(out Vector3 point)
    {
        point = AimPoint;
        return Target is not null;
    }

    public void Keep_161D28(int now, AgentLabAgent self, AgentLabAgent? weapon)
    {
        if (Target is { } current && CanTarget_15C978(current)) Confirmed = now;
        PlaceMarker_15CA60(self, weapon);
    }

    // 2026-12-14
    public void Drop_15D938()
    {
        if (Target is not null) _target = null;
        if (Marker is { } m) m.SetRendered(false);
    }

    // 2026-12-14
    public void Search_15D250(int now, AgentLabAgent self, AgentLabAgent? weapon)
    {
        var place = self.Place;
        place.RotateAndTranslate_18AFA8();
        Frame = place.Matrix;
        var turned = Rotate3_18E4B8(Frame, Offset);
        Frame.M41 = Ps2Add(Frame.M41, turned.X);
        Frame.M42 = Ps2Add(Frame.M42, turned.Y);
        Frame.M43 = Ps2Add(Frame.M43, turned.Z);
        var query = self.World.StartQuery(0x40, 1, 0, true, self);
        var inHull = self.OwnCharacter?.InstancesInHull ?? InstanceCell.ChunkInstancesInHull_1F17C8; // Amedo 2026-12-14
        uint found = inHull(self.Chunk.Cells_160, Hull, Frame, QueryMask, query, true);
        FoundCount_3095A4 = 0;
        bool listed = false;
        AgentLabAgent? best = null;
        if (found != 0)
        {
            var origin = new Vector4(Frame.M41, Frame.M42, Frame.M43, Frame.M44);
            for (int k = 0; k < found; k++)
            {
                if (query.Results_0[k] is not AgentCell { Agent: var a }) continue; // Amedo 2026-12-14
                if (!CanTarget_15C978(a) && (a.ComponentMask & Mask) == 0) continue;
                var middle = a.BoxMiddle();
                var cast = default(CollisionWorld.CastOut);
                if (CollisionWorld.GetCollisionCheck_281ED8(self.Chunk.Collision, origin, new Vector4(middle, 1f), 0x10, ref cast)) continue;
                int priority = Priority(a);
                float dx = Ps2Sub(middle.X, Frame.M41), dy = Ps2Sub(middle.Y, Frame.M42), dz = Ps2Sub(middle.Z, Frame.M43);
                float distSq = Ps2Add(Ps2Add(Ps2Mul(dx, dx), Ps2Mul(dy, dy)), Ps2Mul(dz, dz));
                float inv = InvLength_11C030(Eps, dx, dy, dz);
                float ux = Ps2Mul(dx, inv), uy = Ps2Mul(dy, inv), uz = Ps2Mul(dz, inv);
                float side = Ps2Mul(MathF.Abs(Ps2Add(Ps2Add(Ps2Mul(ux, Frame.M11), Ps2Mul(uy, Frame.M12)), Ps2Mul(uz, Frame.M13))), 100f);
                Found_30B860[FoundCount_3095A4++] = (a, unchecked(priority + Trunc(Ps2Mul(side, distSq))));
                if (ReferenceEquals(Target, a)) listed = true;
            }
            if (FoundCount_3095A4 == 1) best = Found_30B860[0].Agent;
            else if (FoundCount_3095A4 != 0)
            {
                QuickSort.Sort_2C7850(Found_30B860.AsSpan(0, FoundCount_3095A4), ByScore_161CB8);
                best = Found_30B860[0].Agent;
            }
        }
        if (best is not null && (best.ComponentMask & Mask) != 0)
        {
            FoundCount_3095A4 = 0;
            best = null;
        }
        if (ReferenceEquals(Target, best)) Confirmed = now;
        else if (unchecked(now - Confirmed) < Trunc(Ps2Mul(SecToTick, 0.25f)) && (listed || best is not null))
        {
            if (!CanTarget_15C978(Target))
            {
                if (!ReferenceEquals(Target, best)) _target = best;
                Confirmed = now;
            }
        }
        else _target = best;
        PlaceMarker_15CA60(self, weapon);
    }

    // 2026-12-14
    public void PlaceMarker_15CA60(AgentLabAgent self, AgentLabAgent? weapon)
    {
        if (Marker is null && weapon is not null && weapon.GetGameNode_192118(6) is not null && weapon.LinkCount != 0) _marker = weapon.FirstLink; // 2026-12-19: the weapon's attachments node (0x15CA9C)
        if (Marker is not { } marker) return;
        if (Target is not { } target)
        {
            marker.SetRendered(false);
            return;
        }
        var cam = (self.GetGameNode_192118(22) as ICutsceneCamera)?.Pose ?? Matrix4x4.Identity; // 2026-12-19: its follow node's camera (0x15CBB0); Amedo: the identity without one
        var place = target.Place;
        place.RotateAndTranslate_18AFA8();
        TargetMatrix = place.Matrix;
        var middle = target.BoxMiddle();
        TargetMatrix.M41 = middle.X;
        TargetMatrix.M42 = middle.Y;
        TargetMatrix.M43 = middle.Z;
        TargetMatrix.M44 = target.Cell.Collision_10.Box_30.Max.W;
        float dx = Ps2Sub(middle.X, cam.M41), dy = Ps2Sub(middle.Y, cam.M42), dz = Ps2Sub(middle.Z, cam.M43);
        float len = Ps2Sqrt(Ps2Add(Ps2Add(Ps2Mul(dx, dx), Ps2Mul(dy, dy)), Ps2Mul(dz, dz)));
        if (2f < len)
        {
            float k = Ps2Div(Ps2Sub(len, 2f), len);
            dz = Ps2Mul(dz, k);
            dx = Ps2Mul(dx, k);
            dy = Ps2Mul(dy, k);
        }
        cam.M41 = Ps2Add(cam.M41, dx);
        cam.M42 = Ps2Add(cam.M42, dy);
        cam.M43 = Ps2Add(cam.M43, dz);
        marker.SetRendered(true);
        if (marker.Place.SetPlaceMatrix_18AF40(cam) != 0) marker.PlaceMoved();
    }
}
