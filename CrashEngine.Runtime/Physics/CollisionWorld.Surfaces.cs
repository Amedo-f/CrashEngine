using System.Numerics;
using Twinsanity.TwinsanityInterchange.Enumerations;
using Twinsanity.TwinsanityInterchange.Implementations.Base;
using Twinsanity.TwinsanityInterchange.Implementations.PS2;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Layout;

namespace CrashEngine.Runtime.Physics;

// Amedo 2026-12-08
public sealed partial class CollisionWorld
{
    private const int TableSize = 128;

    private static readonly Surface Blank = ConstructCollisionSurface_27E1C8();

    private readonly Surface[] _table;

    public readonly record struct Surface(uint Mask, float Grip, int Id, float Bounce = 1f, float Roll = 1f, float Twist = 1f, bool Event = false,
                                          float Accel = 1e6f, float Slide = 0f, float SlideLimit = 0f, in Vector3 Conveyor = default,
                                          in Vector3 HitSource = default, uint HitKind = 0u, int HitAmount = 0, // Amedo 2026-09-28
                                          ushort[]? EffectIds = null, float[]? Phys = null)
    {
        public bool Deadly => ((Mask >> 9) & 1) != 0; // Amedo 2026-09-28
        public bool HurtsAgents => ((Mask >> 8) & 1) != 0; // Amedo

        public ushort ImpactSound => Effect(0); // 2026-12-08

        // 2026-12-08
        public ushort GetSurfaceSound_2819C8(uint kind, ref float volume)
        {
            (int sound, int scale) = (byte)kind switch { 0 => (0, 0), 4 => (1, 1), 5 => (2, 2), 1 => (3, 3), 2 => (4, 3), 3 => (5, 4), _ => (-1, -1) };
            if (sound < 0) return 0xFFFF;
            volume = Phys is { } p ? p[scale] : -1f;
            return Effect(sound);
        }

        // 2026-12-08
        public ushort GetSurfaceParticle_281908(uint kind) =>
            (byte)kind switch { 0 => Effect(6), 1 or 2 => Effect(8), 4 => Effect(7), _ => (ushort)0xFFFF };

        private ushort Effect(int at) => EffectIds is { } e ? e[at] : (ushort)0xFFFF; // Amedo 2026-12-08
    }

    // 2026-12-08
    public static Surface ConstructCollisionSurface_27E1C8() =>
        new(0xFF000u, 0.5f, 0, Bounce: 0.5f, Accel: 0.5f, Slide: 0.5f, SlideLimit: 0.5f,
            EffectIds: [0xFFFF, 0xFFFF, 0, 0xFFFF, 0xFFFF, 0xFFFF, 0xFFFF, 0xFFFF, 0xFFFF],
            Phys: [-1f, -1f, -1f, -1f, -1f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f]);

    // 2026-12-08
    private static Surface ReadCollisionSurface_27E5D0(PS2AnyCollisionSurface s)
    {
        var p = s.PhysicsParameters;
        var contact = s.UnkBoundingBox;
        uint hitKinds = BitConverter.SingleToUInt32Bits(contact[1].X);
        return new Surface((uint)s.CollisionMask, p[6], (int)s.SurfaceId, p[7], Event: hitKinds != 0, Accel: p[5], Slide: p[8], SlideLimit: p[9],
                           Conveyor: new Vector3(s.UnkVec.X, s.UnkVec.Y, s.UnkVec.Z),
                           HitSource: new Vector3(contact[0].X, contact[0].Y, contact[0].Z), HitKind: hitKinds,
                           HitAmount: (int)(BitConverter.SingleToUInt32Bits(contact[1].Y) & 0xFF),
                           EffectIds: [s.LandSoundId1, s.UnkId3, s.UnkSoundId, s.StepSoundId1, s.StepSoundId2, s.LandSoundId2,
                                       s.WalkOnParticleSystemId, s.WalkOnParticleSystemId2, s.LandOnParticleSystemId],
                           Phys: p.ToArray());
    }

    // Amedo 2026-12-08
    private static void LoadLayoutSurfaces(PS2AnyTwinsanityRM2 source, List<Surface> registered)
    {
        for (int lid = Constants.LEVEL_LAYOUT_1_SECTION; lid <= Constants.LEVEL_LAYOUT_8_SECTION; lid++)
        {
            var sec = source.GetItem<BaseTwinSection>((uint)lid)?.GetItem<BaseTwinSection>((uint)Constants.LAYOUT_SURFACES_SECTION);
            for (int i = 0; sec is not null && i < sec.GetItemsAmount(); i++)
                if (sec.GetItem(i) is PS2AnyCollisionSurface s) registered.Add(ReadCollisionSurface_27E5D0(s));
        }
    }

    public static IReadOnlyList<Surface> LevelSurfaces(PS2AnyTwinsanityRM2 rm2, PS2AnyTwinsanityRM2? globalRm2) // Amedo 2026-10-04
    {
        var registered = new List<Surface>();
        if (globalRm2 is not null) LoadLayoutSurfaces(globalRm2, registered); // 2026-12-08
        if (globalRm2 is null || (!ReferenceEquals(rm2, globalRm2) && rm2 is not PS2Default)) LoadLayoutSurfaces(rm2, registered); // 2026-12-08
        return registered;
    }

    // 2026-12-08
    private static Surface[] SurfaceTable(IReadOnlyList<Surface> registered)
    {
        var table = new Surface[TableSize];
        for (int i = 0; i < TableSize; i++) table[i] = i < registered.Count ? registered[i] : Blank;
        return table;
    }

    public uint SurfaceMask(int surface) => (uint)surface < TableSize ? _table[surface].Mask : Blank.Mask; // 2026-12-08

    public Surface SurfaceAt(int surface) => (uint)surface < TableSize ? _table[surface] : Blank; // 2026-12-08
}
