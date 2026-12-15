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
        public int Meshes; // Amedo 2026-12-14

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
                Meshes = src.MeshIDs?.Count ?? 0, // Amedo 2026-12-14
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
