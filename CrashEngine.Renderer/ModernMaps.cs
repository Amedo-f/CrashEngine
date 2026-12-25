using CrashEngine.Core;
using Silk.NET.OpenGL;
using System.Numerics;

namespace CrashEngine.Renderer;

// Amedo 2026-12-23
public sealed class ModernMaps
{
    public Texture2D? Normal { get; set; }
    public Texture2D? RoughnessMetallic { get; set; }
    public Texture2D? Occlusion { get; set; }
    public Texture2D? Emissive { get; set; }
    public Texture2D? Cover { get; set; } // Amedo 2026-12-23
    public Texture2D? Fur { get; set; } // Amedo 2026-12-24
    public int FurLayers { get; set; }
    public float FurLength { get; set; }
    public float FurDensity { get; set; }
    public float FurLean { get; set; }
    public SurfaceKind Surface { get; set; } // Amedo 2026-12-24
    public WaterLook Water { get; } = new(); // Amedo 2026-12-24
    public FoamLook Foam { get; } = new(); // Amedo 2026-12-24
    public float NormalStrength { get; set; } = 1f;
    public float OcclusionStrength { get; set; } = 1f;
    public float Roughness { get; set; } = 1f;
    public float Metallic { get; set; } = 1f;
    public float Shine { get; set; } = 1f;
    public Vector3 EmissiveColor { get; set; }

    public string? Files { get; init; }
    public bool Always { get; init; }

    public bool Any => Always || Surface != SurfaceKind.Normal || Normal is not null || RoughnessMetallic is not null || Occlusion is not null || Emissive is not null || Cover is not null || Fur is not null;

    private const uint FirstUnit = 10;

    private sealed class Uniforms(TwinShaderProgram sh)
    {
        public readonly TwinShaderProgram.Slot Has = sh.Uniform("ModernHas");
        public readonly TwinShaderProgram.Slot Factors = sh.Uniform("ModernFactors");
        public readonly TwinShaderProgram.Slot Emissive = sh.Uniform("ModernEmissive");
        public readonly TwinShaderProgram.Slot Shine = sh.Uniform("ModernShine");
        public readonly TwinShaderProgram.Slot Cover = sh.Uniform("ModernCover");
    }

    // Amedo 2026-12-23
    private Vector4 CoverPlace(Material mat) =>
        Cover is not null && mat.LocalCenter is { } center && mat.BoundingRadius > 0f ? new Vector4(center.X, center.Y, 0.5f / mat.BoundingRadius, 0f) : Vector4.Zero;

    public void Apply(GL gl, TwinShaderProgram sh, Material mat)
    {
        var u = sh.Cached(static s => new Uniforms(s));
        Normal?.Bind(FirstUnit);
        RoughnessMetallic?.Bind(FirstUnit + 1);
        Occlusion?.Bind(FirstUnit + 2);
        Emissive?.Bind(FirstUnit + 3);
        Cover?.Bind(FirstUnit + 4);
        GlState.ActiveTexture(gl, 0);
        sh.Set(u.Has, new Vector4(Has(Normal), Has(RoughnessMetallic), Has(Occlusion), Has(Emissive)));
        sh.Set(u.Factors, new Vector4(NormalStrength, OcclusionStrength, Roughness, RoughnessMetallic is null && !Always ? 0f : Metallic));
        sh.Set(u.Emissive, EmissiveColor);
        sh.Set(u.Shine, Shine);
        sh.Set(u.Cover, CoverPlace(mat));
    }

    private static float Has(Texture2D? map) => map is null ? 0f : 1f;
}
