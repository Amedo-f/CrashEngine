using SharpGLTF.Schema2;
using System.Numerics;

namespace CrashEngine.Assets.Modern;

// Amedo 2026-11-22
public sealed class ModernSceneryModel
{
    public required string Name;
    public readonly List<ModernMesh> Parts = new();
    public Vector3 Min = new(float.MaxValue), Max = new(float.MinValue);

    public int TriangleCount => Parts.Where(p => p.LayerOf < 0).Sum(p => p.Indices.Length / 3);
}

// Amedo 2026-11-22
public readonly record struct ModernPlacement(int Model, Matrix4x4 World);

// Amedo 2026-11-22
public sealed class ModernScenery
{
    public readonly List<ModernSceneryModel> Models = new();
    public readonly List<ModernPlacement> Placements = new();
    public readonly List<ModernMaterial> Materials = new();
    public readonly List<ModernTexture> Textures = new();
    public readonly List<string> Notes = new();

    public int TriangleCount => Models.Sum(m => m.TriangleCount);
    public long PlacedTriangleCount => Placements.Sum(p => (long)Models[p.Model].TriangleCount);
}

// Amedo 2026-11-22
public static class ModernSceneryImporter
{
    public static ModernScenery? Import(string path, out string error)
    {
        if (ModernGltf.Load(path, out string? relaxed, out error) is not { } model) return null;
        var scene = model.DefaultScene ?? model.LogicalScenes.FirstOrDefault();
        if (scene is null) { error = "the file has no scene"; return null; }

        var scenery = new ModernScenery();
        if (relaxed is not null) scenery.Notes.Add($"the file breaks a glTF rule and was read without checks ({relaxed})");
        var modelOf = new Dictionary<Mesh, int>();
        int skinned = 0;

        void Walk(Node node)
        {
            if (node.Mesh is { } mesh)
            {
                if (node.Skin is not null) skinned++;
                if (!modelOf.TryGetValue(mesh, out int index))
                {
                    var read = ReadModel(mesh, scenery.Notes);
                    index = read.Parts.Count > 0 ? scenery.Models.Count : -1;
                    if (index >= 0) scenery.Models.Add(read);
                    modelOf[mesh] = index;
                }
                if (index >= 0) scenery.Placements.Add(new ModernPlacement(index, node.WorldMatrix));
            }
            foreach (var child in node.VisualChildren) Walk(child);
        }
        foreach (var node in scene.VisualChildren) Walk(node);

        if (scenery.Placements.Count == 0) { error = "the file has no triangle meshes"; return null; }
        if (skinned > 0) scenery.Notes.Add($"{skinned} mesh(es) have bones; scenery keeps them in their rest pose");
        foreach (var tex in model.LogicalTextures) scenery.Textures.Add(ModernGltf.ReadTexture(tex));
        foreach (var gm in model.LogicalMaterials) scenery.Materials.Add(ModernGltf.ReadMaterial(gm));
        return scenery;
    }

    private static ModernSceneryModel ReadModel(Mesh mesh, List<string> notes)
    {
        var result = new ModernSceneryModel { Name = mesh.Name ?? $"mesh{mesh.LogicalIndex}" };
        int primitive = 0;
        var shapeOf = new Dictionary<(int Positions, int Indices), int>();
        foreach (var prim in mesh.Primitives)
        {
            string name = $"{result.Name}#{primitive++}";
            if (prim.GetVertexAccessor("POSITION") is { } shared && prim.IndexAccessor is { } sharedIndices
                && shapeOf.TryGetValue((shared.LogicalIndex, sharedIndices.LogicalIndex), out int under))
            {
                var baseMesh = result.Parts[under];
                result.Parts.Add(new ModernMesh
                {
                    Name = name, Material = prim.Material?.LogicalIndex ?? -1, LayerOf = under,
                    Positions = baseMesh.Positions, Normals = baseMesh.Normals, Tangents = baseMesh.Tangents, Uv = baseMesh.Uv,
                    Colors = baseMesh.Colors, Joints = baseMesh.Joints, Weights = baseMesh.Weights, Indices = baseMesh.Indices,
                });
                continue;
            }
            if (prim.DrawPrimitiveType != PrimitiveType.TRIANGLES) { notes.Add($"mesh '{name}' is not triangles and was skipped"); continue; }
            var positions = prim.GetVertexAccessor("POSITION")?.AsVector3Array().ToArray();
            if (positions is null || positions.Length == 0) continue;
            var indices = prim.GetTriangleIndices().SelectMany(t => new[] { (uint)t.A, (uint)t.B, (uint)t.C }).ToArray();
            if (indices.Length == 0) continue;
            foreach (var p in positions)
            {
                result.Min = Vector3.Min(result.Min, p);
                result.Max = Vector3.Max(result.Max, p);
            }
            if (prim.GetVertexAccessor("POSITION") is { } own && prim.IndexAccessor is { } ownIndices)
                shapeOf[(own.LogicalIndex, ownIndices.LogicalIndex)] = result.Parts.Count;
            result.Parts.Add(new ModernMesh
            {
                Name = name, Material = prim.Material?.LogicalIndex ?? -1,
                Positions = positions,
                Normals = prim.GetVertexAccessor("NORMAL")?.AsVector3Array().ToArray() ?? ModernGltf.SmoothNormals(positions, indices),
                Tangents = Array.Empty<Vector4>(),
                Uv = prim.GetVertexAccessor("TEXCOORD_0")?.AsVector2Array().ToArray() ?? new Vector2[positions.Length],
                Colors = ModernGltf.ReadColors(prim),
                Joints = Array.Empty<ushort>(), Weights = Array.Empty<float>(),
                Indices = indices,
            });
        }
        return result;
    }
}
