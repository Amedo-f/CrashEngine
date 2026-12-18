using System.Numerics;
using CrashEngine.Core;
using Twinsanity.TwinsanityInterchange.Common.ScenerySubtypes;
using Twinsanity.TwinsanityInterchange.Enumerations;
using Twinsanity.TwinsanityInterchange.Implementations.PS2;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.SM2;
using Twinsanity.TwinsanityInterchange.Interfaces.Items.SM;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-27
public sealed class SceneryTree
{
    public sealed class Node
    {
        public Vector3 Min;
        public Vector3 Max;
        public readonly Node?[] Kids = new Node?[8];
        public InstanceCell? Instances_20; // 2026-12-14
        public InstanceCell? DynamicInstances_24; // 2026-12-14
        public WorldChunk? Chunk_30; // 2026-12-14
        public bool Leaf; // Amedo 2026-12-14
        public SceneryMeshes? Meshes_2C; // 2026-12-17

        // 2026-12-14
        public void SleepInstances_1F0A20(in InstanceFilter filter)
        {
            for (int i = 0; i < 8; i++)
                if (Kids[i] is { } kid) kid.SleepInstances_1F0A20(filter);
            SleepCellInstances_1E95D0(filter);
        }

        // 2026-12-14
        public void SleepCellInstances_1E95D0(in InstanceFilter filter)
        {
            var instance = Instances_20;
            while (instance is not null)
            {
                var next = instance.Next_144;
                if (filter.Passes(instance)) instance.Sleep_A4_18();
                instance = next;
            }
        }
    }

    public Node? Root { get; }
    public int NodeCount { get; }

    // Amedo 2026-12-14
    public SceneryTree(Node root, int count)
    {
        Root = root;
        NodeCount = count;
    }

    // Amedo
    internal void Own(WorldChunk chunk)
    {
        if (Root is not null) Own(Root, chunk);
    }

    // Amedo
    private static void Own(Node node, WorldChunk chunk)
    {
        node.Chunk_30 = chunk;
        foreach (var kid in node.Kids)
            if (kid is not null) Own(kid, chunk);
    }

    public SceneryTree(PS2AnyTwinsanitySM2? sm2)
    {
        if (sm2?.GetItem<PS2AnyScenery>((uint)Constants.SCENERY_SECENERY_ITEM) is not { Sceneries.Count: > 0 } scenery) return;
        int index = 0, count = 0;
        Node Build()
        {
            var src = scenery.Sceneries[index++];
            var node = new Node
            {
                Min = new Vector3(src.UnkVec2.X, src.UnkVec2.Y, src.UnkVec2.Z),
                Max = new Vector3(src.UnkVec3.X, src.UnkVec3.Y, src.UnkVec3.Z),
                Leaf = src is not TwinSceneryNode, // Amedo 2026-12-14
                Meshes_2C = SceneryMeshes.Read_1F34A8(src), // 2026-12-17
            };
            count++;
            if (src is TwinSceneryNode branch)
                for (int i = 0; i < 8 && i < branch.SceneryTypes.Length; i++)
                    if (branch.SceneryTypes[i] is ITwinScenery.SceneryType.Node or ITwinScenery.SceneryType.Leaf && index < scenery.Sceneries.Count)
                        node.Kids[i] = Build();
            return node;
        }
        Root      = Build();
        NodeCount = count;
    }

    // 2026-12-14
    public static int CellHoldsBox_1F9D20(float margin, Node cell, in Vector3 min, in Vector3 max)
    {
        var size = new Vector3(GameMath.Ps2Sub(max.X, min.X), GameMath.Ps2Sub(max.Y, min.Y), GameMath.Ps2Sub(max.Z, min.Z));
        Span<float> spans = stackalloc float[3];
        for (int axis = 0; axis < 3; axis++)
        {
            spans[axis] = GameMath.OverlappingRangesSpan_18C628(cell.Min[axis], cell.Max[axis], min[axis], max[axis]);
            if (spans[axis] <= GameMath.Ps2Mul(margin, size[axis])) return 0;
        }
        float share = GameMath.Ps2Sub(1f, margin);
        return GameMath.Ps2Mul(size.X, share) <= spans[0] && GameMath.Ps2Mul(size.Y, share) <= spans[1]
            && GameMath.Ps2Mul(size.Z, share) <= spans[2] ? 1 : 2;
    }

    public Node? Find(Vector3 min, Vector3 max)
    {
        if (Root is null || CellHoldsBox_1F9D20(4.99999987e-05f, Root, min, max) == 0) return null; // 2026-12-14
        var node   = Root;
        var center = (min + max) * 0.5f;
        while (true)
        {
            Node? best = null;
            float bestDistance = 1e11f; // Amedo
            foreach (var kid in node.Kids)
            {
                if (kid is null || !Physics.CollisionWorld.BoxContainsRegion_1FF950(kid.Min, kid.Max, min, max)) continue; // 2026-12-08
                var c = (kid.Min + kid.Max) * 0.5f;
                float dx = c.X - center.X, dy = c.Y - center.Y, dz = c.Z - center.Z;
                float distance = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
                if (!(distance < bestDistance)) continue;
                best = kid;
                bestDistance = distance;
            }
            if (best is null) return node;
            node = best;
        }
    }

    internal static int Test(Vector4[] planes, Node node) => Test(planes, node.Min, node.Max); // Amedo

    // Amedo 2026-12-03
    internal static int Test(Vector4[] planes, Vector3 min, Vector3 max)
    {
        var c = (min + max) * 0.5f;
        var h = (max - min) * 0.5f;
        bool inside = true;
        foreach (var p in planes)
        {
            float dist = p.X * c.X + p.Y * c.Y + p.Z * c.Z + p.W;
            float r = MathF.Abs(p.X) * h.X + MathF.Abs(p.Y) * h.Y + MathF.Abs(p.Z) * h.Z;
            if (dist + r < 0f) return 0;
            if (dist - r < 0f) inside = false;
        }
        return inside ? 1 : 2;
    }
}

// 2026-12-17
public sealed class SceneryMeshes
{
    public readonly int MeshCount_0, LodCount_2;
    public readonly Vector4[] Boxes_4;
    public readonly Matrix4x4[] Matrices_C;
    public bool FirstItem_8 = true; // Amedo 2026-12-17

    // 2026-12-17
    public SceneryMeshes(int meshCount, int lodCount)
    {
        MeshCount_0 = meshCount;
        LodCount_2 = lodCount;
        Boxes_4 = new Vector4[2 * (meshCount + lodCount)];
        Matrices_C = new Matrix4x4[meshCount + lodCount];
    }

    // 2026-12-17
    public static SceneryMeshes? Read_1F34A8(TwinSceneryBaseType source)
    {
        int meshes = source.MeshIDs.Count, total = meshes + source.LodIDs.Count;
        if (total == 0) return null; // Amedo 2026-12-17
        var set = new SceneryMeshes(meshes, total - meshes);
        for (int i = 0; i < total; i++)
        {
            var box = source.BoundingBoxes[i];
            set.Boxes_4[2 * i] = Camera.SubCamera.V(box[0]);
            set.Boxes_4[2 * i + 1] = Camera.SubCamera.V(box[1]);
            set.Matrices_C[i] = Camera.SubCamera.M(i < meshes ? source.MeshModelMatrices[i] : source.LodModelMatrices[i - meshes]);
        }
        return set;
    }

    // 2026-12-17
    public void SetBox_1E9700(float extra, in Vector4 min, in Vector4 max, int index)
    {
        float x = GameMath.Ps2Mul(GameMath.Ps2Sub(min.X, max.X), 0.5f);
        float y = GameMath.Ps2Mul(GameMath.Ps2Sub(min.Y, max.Y), 0.5f);
        float z = GameMath.Ps2Mul(GameMath.Ps2Sub(min.Z, max.Z), 0.5f);
        float radius = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(x, x), GameMath.Ps2Mul(y, y)), GameMath.Ps2Mul(z, z)));
        Boxes_4[2 * index] = new Vector4(min.X, min.Y, min.Z, radius);
        Boxes_4[2 * index + 1] = new Vector4(max.X, max.Y, max.Z, extra);
    }

    // 2026-12-17
    public int Draw_1EDF38(ChunkView view) => MeshCount_0 + LodCount_2;

    // 2026-12-17
    public int DrawCulled_1EE130(ChunkView view)
    {
        if (!FirstItem_8) return 0;
        int drawn = 0;
        for (int i = 0; i < MeshCount_0 + LodCount_2; i++)
        {
            view.TestBoxOnVu0_1F5FE8(Boxes_4[2 * i], Boxes_4[2 * i + 1], Matrices_C[i]);
            if (view.MeshResult_1F6028() != ChunkView.OutOfView) drawn++;
        }
        return drawn;
    }
}
