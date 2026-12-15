using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Character;

// Amedo 2026-09-28
public sealed partial class CharacterController
{
    // Amedo 2026-10-04
    public float GoldenSeconds = 8f;
    public Action? InvincibilityEnded;
    public Func<CharacterController, bool>? GoldenCheck_2C8260; // Amedo

    public bool CutsceneMode { get; set; } // Amedo

    // Amedo 2026-12-08
    private bool CollisionActive => Self is null || InstanceFlagsOf is not { } flagsOf || (flagsOf(Self) & 0x10) != 0;
    public int GroundSurfaceId = -1; // Amedo 2026-09-30
    public Action<CollisionWorld, CollisionWorld.Triangle, Vector3>? TouchWater_22EDD8; // Amedo 2026-12-14
    public Action? LeftWater_134; // Amedo 2026-12-14

    private void SurfaceHazards()
    {
        if (CurrentSurface() is { } ground && ground.Deadly) SurfaceHit(ground);
        var solid = Collision.Solid_20; // Amedo 2026-12-08
        for (int index = 0; index < solid.Count_1200; index++) // Amedo 2026-12-08
        {
            var r = solid.Contacts_0[index]; // Amedo 2026-12-08
            CollisionWorld.Surface s;
            if ((r.Kind_10 & ContactKind.Triangle) != 0) // 2026-12-08
            {
                if ((r.Kind_10 & (ContactKind.Touched | ContactKind.StoodOn | ContactKind.Ground)) == 0) continue; // 2026-12-08
                s = _world.SurfaceAt(solid.Triangles_A00[index].Surface); // Amedo 2026-12-08
            }
            else
            {
                if ((r.Kind_10 & (ContactKind.Touched | ContactKind.StoodOn | ContactKind.Ground | ContactKind.PushedOut)) == 0) continue; // 2026-12-08
                s = _world.SurfaceAt(r.Instance_8 is { } owner ? HullSurfaceOf?.Invoke(owner, r.HullIndex_C) ?? 0 : 0); // Amedo 2026-12-08
            }
            if (s.Deadly) SurfaceHit(s);
        }
    }

    private void NonSolidContacts()
    {
        var p = Center_13F8C8(); // 2026-12-14
        bool wet = false;
        var others = Collision.Others_1230; // Amedo 2026-12-08
        for (int index = 0; index < others.Count_1200; index++) // Amedo 2026-12-08
        {
            var r = others.Contacts_0[index]; // Amedo 2026-12-08
            if (!CharacterCollision.PointInsidePlanes_2879A8(0f, r.Space_0, p, ref r.Outside_14)) continue; // 2026-12-08
            if ((r.Kind_10 & ContactKind.Triangle) == 0) // 2026-12-08
            {
                if (r.Instance_8 is { } owner) SendTouch_1320A8(owner, 0f); // Amedo 2026-12-08
                continue;
            }
            var s = _world.SurfaceAt(others.Triangles_A00[index].Surface); // Amedo 2026-12-08
            wet = true;
            TouchWater_22EDD8?.Invoke(_world, others.Triangles_A00[index], p); // Amedo 2026-12-14
            if (s.Deadly) SurfaceHit(s);
        }
        if (!wet) LeftWater_134?.Invoke(); // Amedo 2026-12-14
    }

    private void SurfaceHit(CollisionWorld.Surface s)
    {
        if (HitPoints != 0) Log?.Invoke($"[player] deadly surface {s.Id} (kind 0x{s.HitKind:X}, damage {s.HitAmount})");
        Damage(new Vector4(s.HitSource, 1f), s.HitKind, s.HitAmount, this); // Amedo 2026-12-14
    }
}
