using CrashEngine.Core;
using SharpGLTF.Schema2;
using System.Numerics;

namespace CrashEngine.Assets.Modern;

// Amedo 2026-11-18
public static class ModernCharacterImporter
{
    public const int MaxInfluences = 8;
    private const int InfluencesPerSet = 4;

    public static ModernCharacter? Import(string path, out string error)
    {
        if (ModernGltf.Load(path, out string? relaxed, out error) is not { } model) return null; // Amedo 2026-11-22
        var scene = model.DefaultScene ?? model.LogicalScenes.FirstOrDefault();
        if (scene is null) { error = "the file has no scene"; return null; }

        var order = new List<Node>();
        void Walk(Node n) { order.Add(n); foreach (var c in n.VisualChildren) Walk(c); }
        foreach (var n in scene.VisualChildren) Walk(n);
        var meshNodes = order.Where(n => n.Mesh is not null).ToList();
        if (meshNodes.Count == 0) { error = "the file has no meshes"; return null; }

        var character = new ModernCharacter();
        if (relaxed is not null) character.Notes.Add($"the file breaks a glTF rule and was read without checks ({relaxed})");
        var joints = BuildJoints(model, order, character);
        foreach (var node in meshNodes) AddMeshes(node, joints, character);
        if (character.Meshes.Count == 0) { error = "the file has no triangle meshes"; return null; }
        foreach (var tex in model.LogicalTextures) character.Textures.Add(ModernGltf.ReadTexture(tex));
        foreach (var gm in model.LogicalMaterials) character.Materials.Add(ModernGltf.ReadMaterial(gm));
        foreach (var anim in model.LogicalAnimations) AddClip(anim, joints, character);
        return character;
    }

    private static Dictionary<Node, int> BuildJoints(ModelRoot model, List<Node> order, ModernCharacter character)
    {
        var inverseBind = new Dictionary<Node, Matrix4x4>();
        foreach (var skin in model.LogicalSkins)
            for (int i = 0; i < skin.JointsCount; i++)
            {
                var (joint, ibm) = skin.GetJoint(i);
                if (!inverseBind.TryAdd(joint, ibm) && !Near(inverseBind[joint], ibm))
                    character.Notes.Add($"bone '{joint.Name}' has a different bind pose in another skin; the first one is kept");
            }

        var wanted = new HashSet<Node>();
        foreach (var joint in inverseBind.Keys)
            for (var p = joint; p is not null; p = p.VisualParent) wanted.Add(p);

        var index = new Dictionary<Node, int>();
        foreach (var n in order)
        {
            if (!wanted.Contains(n)) continue;
            var t = n.LocalTransform.GetDecomposed();
            index[n] = character.Joints.Count;
            character.Joints.Add(new ModernJoint
            {
                Name = n.Name ?? $"node{n.LogicalIndex}",
                Parent = n.VisualParent is { } parent && index.TryGetValue(parent, out int pi) ? pi : -1,
                Translation = t.Translation,
                Rotation = Quaternion.Normalize(t.Rotation),
                Scale = t.Scale,
                InverseBind = inverseBind.TryGetValue(n, out var ibm) ? ibm : Inverse(n.WorldMatrix),
            });
        }
        return index;
    }

    private static void AddMeshes(Node node, Dictionary<Node, int> joints, ModernCharacter character)
    {
        var skin = node.Skin;
        int rigid = -1;
        for (var p = node; p is not null && rigid < 0; p = p.VisualParent)
            if (joints.TryGetValue(p, out int j)) rigid = j;
        var rigidBake = Matrix4x4.Identity;
        if (skin is null)
        {
            rigidBake = node.WorldMatrix;
            if (rigid >= 0) rigidBake *= Inverse(WorldOf(character, rigid)) * Inverse(character.Joints[rigid].InverseBind);
            character.Notes.Add(rigid >= 0 ? $"mesh '{node.Mesh!.Name ?? node.Name}' has no skin and moves with bone '{character.Joints[rigid].Name}'"
                                           : $"mesh '{node.Mesh!.Name ?? node.Name}' has no skin and stays still");
        }

        int primitive = 0;
        foreach (var prim in node.Mesh!.Primitives)
        {
            string name = $"{node.Mesh.Name ?? node.Name ?? "mesh"}#{primitive++}";
            if (prim.DrawPrimitiveType != PrimitiveType.TRIANGLES) { character.Notes.Add($"mesh '{name}' is not triangles and was skipped"); continue; }
            var positions = prim.GetVertexAccessor("POSITION")?.AsVector3Array().ToArray();
            if (positions is null || positions.Length == 0) continue;
            int count = positions.Length;
            var indices = prim.GetTriangleIndices().SelectMany(t => new[] { (uint)t.A, (uint)t.B, (uint)t.C }).ToArray();
            var normals = prim.GetVertexAccessor("NORMAL")?.AsVector3Array().ToArray() ?? ModernGltf.SmoothNormals(positions, indices);
            var uv = prim.GetVertexAccessor("TEXCOORD_0")?.AsVector2Array().ToArray() ?? new Vector2[count];
            var tangents = prim.GetVertexAccessor("TANGENT")?.AsVector4Array().ToArray() ?? ModernGltf.Tangents(positions, normals, uv, indices);
            var colors = ModernGltf.ReadColors(prim);
            if (prim.MorphTargetsCount > 0) character.Notes.Add($"mesh '{name}' has {prim.MorphTargetsCount} shape key(s); they are not read yet");

            var jointIds = new ushort[count * MaxInfluences];
            var weights = new float[count * MaxInfluences];
            int influences = 0;
            if (skin is not null)
            {
                var map = new int[skin.JointsCount];
                for (int i = 0; i < map.Length; i++) map[i] = joints[skin.GetJoint(i).Joint];
                int sets = 0;
                while (prim.GetVertexAccessor($"JOINTS_{sets}") is not null && prim.GetVertexAccessor($"WEIGHTS_{sets}") is not null) sets++;
                if (sets * InfluencesPerSet > MaxInfluences) character.Notes.Add($"mesh '{name}' has {sets * InfluencesPerSet} weights per vertex; the strongest {MaxInfluences} are kept");
                var all = new List<(int Joint, float Weight)>[count];
                for (int s = 0; s < sets; s++)
                {
                    var js = prim.GetVertexAccessor($"JOINTS_{s}").AsVector4Array();
                    var ws = prim.GetVertexAccessor($"WEIGHTS_{s}").AsVector4Array();
                    for (int v = 0; v < count; v++)
                        for (int k = 0; k < InfluencesPerSet; k++)
                        {
                            float w = Component(ws[v], k);
                            if (w > 0f) (all[v] ??= new()).Add((map[(int)Component(js[v], k)], w));
                        }
                }
                int unweighted = 0;
                for (int v = 0; v < count; v++)
                {
                    var list = all[v];
                    if (list is null) { unweighted++; jointIds[v * MaxInfluences] = (ushort)Math.Max(rigid, 0); weights[v * MaxInfluences] = rigid >= 0 ? 1f : 0f; continue; }
                    var top = list.OrderByDescending(x => x.Weight).Take(MaxInfluences).ToList();
                    float sum = top.Sum(x => x.Weight);
                    influences = Math.Max(influences, top.Count);
                    for (int k = 0; k < top.Count; k++)
                    {
                        jointIds[v * MaxInfluences + k] = (ushort)top[k].Joint;
                        weights[v * MaxInfluences + k] = top[k].Weight / sum;
                    }
                }
                if (unweighted > 0) character.Notes.Add($"mesh '{name}' has {unweighted} vertex(es) with no weights");
            }
            else
            {
                for (int v = 0; v < count; v++)
                {
                    positions[v] = Vector3.Transform(positions[v], rigidBake);
                    normals[v] = GameMath.Normalize(Vector3.TransformNormal(normals[v], rigidBake));
                    var t = GameMath.Normalize(Vector3.TransformNormal(new Vector3(tangents[v].X, tangents[v].Y, tangents[v].Z), rigidBake));
                    tangents[v] = new Vector4(t, tangents[v].W);
                    jointIds[v * MaxInfluences] = (ushort)Math.Max(rigid, 0);
                    weights[v * MaxInfluences] = rigid >= 0 ? 1f : 0f;
                }
                influences = rigid >= 0 ? 1 : 0;
            }

            character.Meshes.Add(new ModernMesh
            {
                Name = name, Material = prim.Material?.LogicalIndex ?? -1,
                Positions = positions, Normals = normals, Tangents = tangents, Uv = uv, Colors = colors,
                Influences = influences, Joints = jointIds, Weights = weights, Indices = indices,
            });
        }
    }

    private static void AddClip(Animation anim, Dictionary<Node, int> joints, ModernCharacter character)
    {
        var clip = new ModernClip { Name = anim.Name ?? $"clip{anim.LogicalIndex}" };
        int skipped = 0, morph = 0;
        foreach (var channel in anim.Channels)
        {
            if (channel.TargetNodePath == PropertyPath.weights) { morph++; continue; }
            if (channel.TargetNode is not { } node || !joints.TryGetValue(node, out int joint)) { skipped++; continue; }
            var c = channel.TargetNodePath switch
            {
                PropertyPath.translation => Channel(channel.GetTranslationSampler(), joint, ModernChannelPath.Translation, v => new Vector4(v, 0f)),
                PropertyPath.rotation => Channel(channel.GetRotationSampler(), joint, ModernChannelPath.Rotation, q => new Vector4(q.X, q.Y, q.Z, q.W)),
                PropertyPath.scale => Channel(channel.GetScaleSampler(), joint, ModernChannelPath.Scale, v => new Vector4(v, 0f)),
                _ => null,
            };
            if (c is null) { skipped++; continue; }
            clip.Channels.Add(c);
            clip.Duration = MathF.Max(clip.Duration, c.Times[^1]);
        }
        if (skipped > 0) character.Notes.Add($"clip '{clip.Name}': {skipped} channel(s) move nodes outside the skeleton and were skipped");
        if (morph > 0) character.Notes.Add($"clip '{clip.Name}': {morph} shape key channel(s) are not read yet");
        character.Clips.Add(clip);
    }

    private static ModernChannel Channel<T>(IAnimationSampler<T> sampler, int joint, ModernChannelPath path, Func<T, Vector4> pack)
    {
        var times = new List<float>();
        var values = new List<Vector4>();
        var mode = sampler.InterpolationMode switch
        {
            AnimationInterpolationMode.STEP => ModernInterpolation.Step,
            AnimationInterpolationMode.CUBICSPLINE => ModernInterpolation.CubicSpline,
            _ => ModernInterpolation.Linear,
        };
        if (mode == ModernInterpolation.CubicSpline)
            foreach (var (time, (tangentIn, value, tangentOut)) in sampler.GetCubicKeys())
            {
                times.Add(time);
                values.Add(pack(tangentIn)); values.Add(pack(value)); values.Add(pack(tangentOut));
            }
        else
            foreach (var (time, value) in sampler.GetLinearKeys())
            {
                times.Add(time);
                values.Add(pack(value));
            }
        return new ModernChannel { Joint = joint, Path = path, Interpolation = mode, Times = times.ToArray(), Values = values.ToArray() };
    }

    private static Matrix4x4 WorldOf(ModernCharacter character, int joint)
    {
        var world = Matrix4x4.Identity;
        for (int j = joint; j >= 0; j = character.Joints[j].Parent) world *= character.Joints[j].RestLocal;
        return world;
    }

    private static float Component(Vector4 v, int k) => k switch { 0 => v.X, 1 => v.Y, 2 => v.Z, _ => v.W };

    private static Matrix4x4 Inverse(in Matrix4x4 m) => Matrix4x4.Invert(m, out var inv) ? inv : Matrix4x4.Identity;

    private static bool Near(in Matrix4x4 a, in Matrix4x4 b)
    {
        var d = a - b;
        return MathF.Abs(d.M11) + MathF.Abs(d.M12) + MathF.Abs(d.M13) + MathF.Abs(d.M21) + MathF.Abs(d.M22) + MathF.Abs(d.M23)
             + MathF.Abs(d.M31) + MathF.Abs(d.M32) + MathF.Abs(d.M33) + MathF.Abs(d.M41) + MathF.Abs(d.M42) + MathF.Abs(d.M43) < 1e-3f;
    }
}
