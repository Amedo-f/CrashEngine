using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo
public abstract partial class InstanceCell
{
    public const int CellCount = 0x301;
    public const int GlobalCell = 0x300;

    private static readonly float[] Size_2FBB30 = [4f, 8f, 20f, 500f];
    private static readonly float[] Margin_2FBB40 = [2f, 4f, 10f, 250f];
    private static readonly int[] Span_2FBB50 = [16, 16, 16, 1];
    private static readonly int[] Base_3B4640 = [0, 0x100, 0x200, 0x300];
    private static readonly int[] Mask_2FBB70 = [0xF, 0xF, 0xF, 0];

    internal InstanceCell? Prev_148;
    internal InstanceCell? Next_14C;
    internal bool Queued_4;

    // Amedo 2026-12-07
    internal Vector3 BoxMin_40
    {
        get => new(Collision_10.Box_30.Min.X, Collision_10.Box_30.Min.Y, Collision_10.Box_30.Min.Z);
        set => Collision_10.Box_30.Min = new Vector4(value, 1f);
    }

    // Amedo 2026-12-07
    internal Vector3 BoxMax_50
    {
        get => new(Collision_10.Box_30.Max.X, Collision_10.Box_30.Max.Y, Collision_10.Box_30.Max.Z);
        set => Collision_10.Box_30.Max = new Vector4(value, 1f);
    }

    public abstract uint Flags_4 { get; set; } // Amedo 2026-12-09
    public abstract uint Components_D4 { get; }

    public readonly InstanceHulls Collision_10; // 2026-12-07
    public abstract PlaceTransform Place_8 { get; } // 2026-12-07
    public virtual IReadOnlyList<Physics.ConvexHull>? DynamicSceneryHulls => null; // Amedo 2026-12-07
    public virtual bool CopyModelJointTransform(uint joint, ref Matrix4x4 transform) => false; // Amedo 2026-12-07
    public virtual void QueueObject_197048() { } // Amedo 2026-12-07
    public virtual object Owner => this; // Amedo 2026-12-08
    public virtual bool Gone => false; // Amedo 2026-12-08
    public virtual Vector4? SphereBody_E0 => null; // Amedo 2026-12-08

    // Amedo 2026-12-08
    public static InstanceCell? Of(object? owner) => owner switch
    {
        AgentLabAgent a => a.Cell,
        DynamicSceneryInstance d => d.Cell,
        _ => null,
    };

    protected InstanceCell() => Collision_10 = new InstanceHulls(this); // 2026-12-07

    // 2026-12-07
    public Matrix4x4 UpdateObjectMatrix_197150()
    {
        if (Collision_10.HullMatrix_1C is { } matrix) return matrix;
        var place = Place_8;
        place.RotateAndTranslate_18AFA8();
        return place.Matrix;
    }

    // 2026-12-07
    public static int CellLevel_1E8C10(in Physics.MinMaxBox box)
    {
        float size = MathF.Max(GameMath.Ps2Sub(box.Max.Z, box.Min.Z), GameMath.Ps2Sub(box.Max.X, box.Min.X));
        if (size < Margin_2FBB40[0]) return 0;
        if (size < Margin_2FBB40[1]) return 1;
        if (size < Margin_2FBB40[2]) return 2;
        return 3;
    }

    // 2026-12-07
    public static int InstanceCell_1E8C88(InstanceCell instance)
    {
        var place = instance.Place_8;
        place.RotateAndTranslate_18AFA8();
        int level = CellLevel_1E8C10(instance.Collision_10.Box_30);
        float size = Size_2FBB30[level];
        int mask = Mask_2FBB70[level];
        int z = GameMath.Trunc(GameMath.Ps2Div(place.Matrix.M43, size));
        int x = GameMath.Trunc(GameMath.Ps2Div(place.Matrix.M41, size));
        return Base_3B4640[level] + (x & mask) + (z & mask) * Span_2FBB50[level];
    }

    // 2026-12-07
    public static int CellsOfVolume_1E8D50(Span<int> cells, in Physics.BoxAndSphere volume)
    {
        int count = 0;
        for (int level = 0; level < 3; level++)
        {
            float margin = Margin_2FBB40[level];
            float size = Size_2FBB30[level];
            int rows = Span_2FBB50[level];
            int lowX = GameMath.Trunc(GameMath.Ps2Div(GameMath.Ps2Sub(volume.Min.X, margin), size));
            int lowZ = GameMath.Trunc(GameMath.Ps2Div(GameMath.Ps2Sub(volume.Min.Z, margin), size));
            int highX = GameMath.Trunc(GameMath.Ps2Div(GameMath.Ps2Add(volume.Max.X, margin), size));
            int highZ = GameMath.Trunc(GameMath.Ps2Div(GameMath.Ps2Add(volume.Max.Z, margin), size));
            if (!(highX < lowX + rows - 1)) highX = lowX + rows - 1;
            if (!(highZ < lowZ + rows - 1)) highZ = lowZ + rows - 1;
            for (int x = lowX; x <= highX; x++)
            {
                int mask = Mask_2FBB70[level];
                int column = Base_3B4640[level] + (x & mask);
                for (int z = lowZ; z <= highZ; z++) cells[count++] = (z & mask) * Span_2FBB50[level] + column;
            }
        }
        cells[count] = GlobalCell;
        return count + 1;
    }

    // Amedo
    public static void Insert_1999B0(InstanceCell?[] grid, int index, InstanceCell item)
    {
        var head = grid[index];
        if (head is null)
        {
            grid[index] = item;
            item.Prev_148 = null;
            item.Next_14C = null;
            return;
        }
        head.Prev_148 = item;
        item.Next_14C = head;
        grid[index] = item;
    }

    // Amedo
    public static void Remove_199938(InstanceCell?[] grid, int index, InstanceCell item)
    {
        var prev = item.Prev_148;
        var next = item.Next_14C;
        if (prev is null)
        {
            if (next is null) grid[index] = null;
            else
            {
                next.Prev_148 = null;
                grid[index] = next;
            }
        }
        else if (next is null) prev.Next_14C = null;
        else
        {
            prev.Next_14C = next;
            next.Prev_148 = prev;
        }
        item.Next_14C = null;
        item.Prev_148 = null;
    }
}

// Amedo
public sealed class AgentCell : InstanceCell
{
    public readonly AgentLabAgent Agent;
    public AgentCell(AgentLabAgent agent) => Agent = agent;
    public override uint Flags_4 { get => Agent.AgentFlags; set => Agent.AgentFlags = value; } // Amedo 2026-12-09
    public override uint Components_D4 => Agent.ComponentMask;
    public override PlaceTransform Place_8 => Agent.Place; // Amedo 2026-12-07
    public override bool CopyModelJointTransform(uint joint, ref Matrix4x4 transform) => Agent.ModelJointTransform(joint, ref transform); // Amedo 2026-12-07
    public override void QueueObject_197048() => Agent.MarkMoved_197048(); // Amedo 2026-12-07
    public override object Owner => Agent; // Amedo 2026-12-08
    public override bool Gone => Agent.Destroyed || !Agent.Entity.Active; // Amedo 2026-12-08
    public override Vector4? SphereBody_E0 => Agent.Component5 is { IsBox: false } body ? new Vector4(body.Position, body.Radius) : null; // Amedo 2026-12-08
}

// Amedo
public sealed class TriggerCell : InstanceCell
{
    public const uint TriggerComponent_80 = 0x80;
    public readonly LayoutTrigger Trigger;
    public TriggerCell(LayoutTrigger trigger) => Trigger = trigger;
    public override object Owner => Trigger; // Amedo 2026-12-08
    public override uint Flags_4 { get; set; } // Amedo 2026-12-09
    public override uint Components_D4 => TriggerComponent_80;
    private PlaceTransform? _place; // Amedo 2026-12-07

    // Amedo 2026-12-07
    public override PlaceTransform Place_8
    {
        get
        {
            if (_place is not null) return _place;
            _place = new PlaceTransform().Construct_18AE40();
            _place.SetPlaceMatrix_18AF40(Trigger.Matrix);
            return _place;
        }
    }
}

// Amedo
public sealed class SceneryCell : InstanceCell
{
    public readonly DynamicSceneryInstance Scenery;
    public SceneryCell(DynamicSceneryInstance scenery) => Scenery = scenery;
    public override uint Flags_4 { get => Scenery.AgentFlags; set => Scenery.AgentFlags = value; } // Amedo 2026-12-09
    public override uint Components_D4 => Scenery.ComponentMask;
    public override PlaceTransform Place_8 => Scenery.Place; // Amedo 2026-12-07
    public override IReadOnlyList<Physics.ConvexHull>? DynamicSceneryHulls => Scenery.Hulls; // Amedo 2026-12-07
    public override object Owner => Scenery; // Amedo 2026-12-08
}
