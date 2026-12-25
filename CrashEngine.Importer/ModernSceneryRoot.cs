using CrashEngine.Assets.Modern;
using CrashEngine.Core;
using CrashEngine.Renderer;
using Silk.NET.OpenGL;
using System.Numerics;

namespace CrashEngine.Importer;

// Amedo 2026-11-22
public sealed class ModernSceneryRoot : Component
{
    private const float PlainVertexColor = 0.5f;
    private static readonly Vector3 UndoLevelMirror = new(-1f, 1f, 1f);

    public string File { get; }
    private ModernScenery? _data; // Amedo 2026-11-22

    private readonly List<GpuMesh> _meshes = new();
    private readonly List<Texture2D> _textures = new();
    private readonly GL _gl; // Amedo 2026-11-22
    private readonly Texture2D?[] _textureSlots; // Amedo 2026-11-22
    private readonly Material?[] _materialSlots; // Amedo 2026-11-22
    private readonly List<(List<Entity> Places, List<GpuMesh> Meshes, List<Texture2D> Textures)> _waiting = new(); // Amedo 2026-11-22

    private ModernSceneryRoot(GL gl, string file, ModernScenery data)
    {
        _gl = gl;
        File = file;
        _data = data;
        _textureSlots = new Texture2D?[data.Textures.Count];
        _materialSlots = new Material?[data.Materials.Count];
    }

    public static Entity Build(GL gl, ModernScenery data, string file, string name)
    {
        var entity = new Entity(name);
        var root = entity.Add(new ModernSceneryRoot(gl, file, data));
        entity.Transform.Scale = UndoLevelMirror;
        bool deferred = GpuUploadQueue.Recording; // Amedo 2026-11-22

        var fallback = new Material { Unlit = false, GameLit = true, ShadowReceiver = true };
        var layered = new Dictionary<string, Material>();
        var parts = new List<(GpuMesh Mesh, Material Material)[]>();
        var needs = new List<(List<GpuMesh> Meshes, List<Texture2D> Textures)>(); // Amedo 2026-11-22
        foreach (var model in data.Models)
        {
            var built = new List<(GpuMesh, Material)>();
            var meshes = new List<GpuMesh>();
            var textures = new List<Texture2D>();
            Material Use(int index) // Amedo 2026-11-22: textures are made with the first model that uses them, so each model uploads in one go
            {
                var m = index >= 0 && index < data.Materials.Count ? root.MaterialAt(index) : fallback;
                if (m.Albedo is { } albedo && !textures.Contains(albedo)) textures.Add(albedo);
                return m;
            }
            for (int i = 0; i < model.Parts.Count; i++)
            {
                var part = model.Parts[i];
                if (part.LayerOf >= 0) continue;
                var layers = model.Parts.Where(p => p.LayerOf == i).Select(p => p.Material).ToList();
                var material = Use(part.Material);
                if (layers.Count > 0)
                {
                    string key = $"{part.Material}+{string.Join("+", layers)}";
                    if (!layered.TryGetValue(key, out var withLayers))
                    {
                        withLayers = root.ToMaterial(part.Material >= 0 && part.Material < data.Materials.Count ? data.Materials[part.Material] : new ModernMaterial { Name = "Layered" });
                        withLayers.Layers = layers.Select(Use).ToList();
                        layered[key] = withLayers;
                    }
                    else foreach (var l in layers) Use(l);
                    material = withLayers;
                }
                var mesh = GpuMesh.FromOwned(gl, Vertices(part), part.Indices);
                root._meshes.Add(mesh);
                meshes.Add(mesh);
                built.Add((mesh, material));
            }
            parts.Add(built.ToArray());
            needs.Add((meshes, textures));
        }

        var placesOf = new List<Entity>[data.Models.Count]; // Amedo 2026-11-22
        foreach (var placement in data.Placements)
        {
            var place = new Entity(data.Models[placement.Model].Name);
            place.Transform.LocalMatrix = placement.World;
            if (deferred) (placesOf[placement.Model] ??= new()).Add(place); // Amedo 2026-11-22
            place.Active = !deferred;
            entity.AddChild(place);
            foreach (var (mesh, material) in parts[placement.Model])
            {
                var holder = parts[placement.Model].Length == 1 ? place : new Entity(place.Name);
                holder.Add(new MeshRenderer { Mesh = mesh, Material = material });
                if (!ReferenceEquals(holder, place)) place.AddChild(holder);
            }
        }
        for (int m = 0; m < placesOf.Length; m++) // Amedo 2026-11-22
            if (placesOf[m] is { } places) root._waiting.Add((places, needs[m].Meshes, needs[m].Textures));
        root._data = null; // Amedo 2026-11-22
        return entity;
    }

    // Amedo 2026-11-22
    public int RevealReady()
    {
        for (int i = _waiting.Count - 1; i >= 0; i--)
        {
            var (places, meshes, textures) = _waiting[i];
            if (!meshes.TrueForAll(m => m.Uploaded) || !textures.TrueForAll(t => t.Uploaded)) continue;
            foreach (var place in places) place.Active = true;
            _waiting.RemoveAt(i);
        }
        return _waiting.Count;
    }

    // Amedo 2026-11-22
    private Material MaterialAt(int index) => _materialSlots[index] ??= ToMaterial(_data!.Materials[index]);

    // Amedo 2026-11-22
    private Texture2D TextureAt(int index)
    {
        if (_textureSlots[index] is { } made) return made;
        var encoded = _data!.Textures[index].Encoded;
        Texture2D texture;
        if (encoded.Length > 0)
        {
            using var stream = new MemoryStream(encoded);
            texture = Texture2D.FromStream(_gl, stream, true); // Amedo 2026-12-23
        }
        else texture = Texture2D.White(_gl);
        _textures.Add(texture);
        return _textureSlots[index] = texture;
    }

    public override void OnDestroy() => Release(); // Amedo 2026-11-22

    // Amedo 2026-11-22
    public void Release()
    {
        foreach (var m in _meshes) m.Dispose();
        foreach (var t in _textures) t.Dispose();
        _meshes.Clear();
        _textures.Clear();
        _waiting.Clear(); // Amedo 2026-11-22
    }

    private Texture2D? MapAt(int index) => index >= 0 && index < _textureSlots.Length ? TextureAt(index) : null; // Amedo 2026-12-23

    private Material ToMaterial(ModernMaterial m) => new()
    {
        OwnMaps = HdMaps.OfModel(m, MapAt, File), // Amedo 2026-12-24
        Name = m.Name,
        Albedo = m.BaseColorTexture >= 0 && m.BaseColorTexture < _textureSlots.Length ? TextureAt(m.BaseColorTexture) : null, // Amedo 2026-11-22
        BaseColor = m.BaseColor,
        Culling = Material.CullMode.Both,
        AlphaTest = m.Alpha == ModernAlpha.Mask ? m.AlphaCutoff : 0f,
        AlphaBlend = m.Alpha == ModernAlpha.Blend,
        Unlit = m.Unlit,
        GameLit = !m.Unlit,
        ShadowReceiver = true,
    };

    private static GpuMesh.Vertex[] Vertices(ModernMesh m)
    {
        var verts = new GpuMesh.Vertex[m.Positions.Length];
        for (int v = 0; v < verts.Length; v++)
            verts[v] = new GpuMesh.Vertex
            {
                Position = m.Positions[v],
                Normal = m.Normals[v],
                UV = m.Uv[v],
                Color = m.Colors is { } c ? c[v] * PlainVertexColor : new Vector4(PlainVertexColor, PlainVertexColor, PlainVertexColor, 1f),
            };
        return verts;
    }
}
