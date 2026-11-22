using CrashEngine.Core;
using SharpGLTF.Schema2;
using SharpGLTF.Validation;
using System.Numerics;
using GMaterial = SharpGLTF.Schema2.Material;

namespace CrashEngine.Assets.Modern;

// Amedo 2026-11-22
internal static class ModernGltf
{
    public static ModelRoot? Load(string path, out string? relaxed, out string error)
    {
        error = "";
        relaxed = null;
        try { return ModelRoot.Load(path, new ReadSettings { Validation = ValidationMode.TryFix }); }
        catch (Exception strict)
        {
            try
            {
                var model = ModelRoot.Load(path, new ReadSettings { Validation = ValidationMode.Skip });
                relaxed = strict.Message;
                return model;
            }
            catch (Exception ex) { error = $"the file could not be read as glTF: {ex.Message}"; return null; }
        }
    }

    public static Vector4[]? ReadColors(MeshPrimitive prim) =>
        prim.GetVertexAccessor("COLOR_0") is { } colorAccessor
            ? (colorAccessor.Dimensions == DimensionType.VEC3 ? colorAccessor.AsVector3Array().Select(c => new Vector4(c, 1f)).ToArray() : colorAccessor.AsVector4Array().ToArray())
            : null;

    public static ModernTexture ReadTexture(Texture tex)
    {
        var image = tex.PrimaryImage?.Content;
        return new ModernTexture
        {
            Name = tex.Name ?? tex.PrimaryImage?.Name ?? $"texture{tex.LogicalIndex}",
            Encoded = image is { IsValid: true } img ? img.Content.ToArray() : Array.Empty<byte>(),
            MimeType = image is { IsValid: true } m ? m.MimeType : "",
        };
    }

    public static ModernMaterial ReadMaterial(GMaterial gm)
    {
        var mat = new ModernMaterial
        {
            Name = gm.Name ?? $"material{gm.LogicalIndex}",
            Alpha = gm.Alpha switch { AlphaMode.MASK => ModernAlpha.Mask, AlphaMode.BLEND => ModernAlpha.Blend, _ => ModernAlpha.Opaque },
            AlphaCutoff = gm.AlphaCutoff,
            DoubleSided = gm.DoubleSided,
            Unlit = gm.Unlit,
        };
        if (gm.FindChannel("BaseColor") is { } baseColor)
        {
            mat.BaseColor = baseColor.Parameter;
            mat.BaseColorTexture = baseColor.Texture?.LogicalIndex ?? -1;
        }
        if (gm.FindChannel("MetallicRoughness") is { } mr)
        {
            mat.Metallic = mr.Parameter.X;
            mat.Roughness = mr.Parameter.Y;
            mat.MetallicRoughnessTexture = mr.Texture?.LogicalIndex ?? -1;
        }
        if (gm.FindChannel("Normal") is { } normal)
        {
            mat.NormalScale = normal.Parameter.X;
            mat.NormalTexture = normal.Texture?.LogicalIndex ?? -1;
        }
        if (gm.FindChannel("Occlusion") is { } occlusion)
        {
            mat.OcclusionStrength = occlusion.Parameter.X;
            mat.OcclusionTexture = occlusion.Texture?.LogicalIndex ?? -1;
        }
        if (gm.FindChannel("Emissive") is { } emissive)
        {
            mat.Emissive = new Vector3(emissive.Parameter.X, emissive.Parameter.Y, emissive.Parameter.Z);
            mat.EmissiveTexture = emissive.Texture?.LogicalIndex ?? -1;
        }
        return mat;
    }

    public static Vector3[] SmoothNormals(Vector3[] positions, uint[] indices)
    {
        var normals = new Vector3[positions.Length];
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            var (a, b, c) = (indices[i], indices[i + 1], indices[i + 2]);
            var n = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
            normals[a] += n; normals[b] += n; normals[c] += n;
        }
        for (int v = 0; v < normals.Length; v++) normals[v] = GameMath.LengthSquared(normals[v]) > 0f ? GameMath.Normalize(normals[v]) : Vector3.UnitY;
        return normals;
    }

    public static Vector4[] Tangents(Vector3[] positions, Vector3[] normals, Vector2[] uv, uint[] indices)
    {
        var tan = new Vector3[positions.Length];
        var bit = new Vector3[positions.Length];
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            var (a, b, c) = (indices[i], indices[i + 1], indices[i + 2]);
            var e1 = positions[b] - positions[a];
            var e2 = positions[c] - positions[a];
            var d1 = uv[b] - uv[a];
            var d2 = uv[c] - uv[a];
            float det = d1.X * d2.Y - d2.X * d1.Y;
            if (MathF.Abs(det) < 1e-12f) continue;
            float r = 1f / det;
            var t = (e1 * d2.Y - e2 * d1.Y) * r;
            var s = (e2 * d1.X - e1 * d2.X) * r;
            tan[a] += t; tan[b] += t; tan[c] += t;
            bit[a] += s; bit[b] += s; bit[c] += s;
        }
        var result = new Vector4[positions.Length];
        for (int v = 0; v < result.Length; v++)
        {
            var n = normals[v];
            var t = tan[v] - n * GameMath.Dot(n, tan[v]);
            if (GameMath.LengthSquared(t) < 1e-12f) t = Vector3.Cross(n, MathF.Abs(n.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY);
            t = GameMath.Normalize(t);
            float w = GameMath.Dot(Vector3.Cross(n, t), bit[v]) < 0f ? -1f : 1f;
            result[v] = new Vector4(t, w);
        }
        return result;
    }
}
