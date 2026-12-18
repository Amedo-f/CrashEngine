using System.Numerics;
using CrashEngine.Core;
using CrashEngine.Runtime.Physics;

namespace CrashEngine.Runtime.AgentLab;

// 2026-12-07
public sealed class InstanceHulls
{
    public const int NoCell = -1;
    public const uint StopsBodies = 1, KeepsJointMatrices = 2, Thin = 4;
    public const ushort NoSurfaceId = 0xFFFF;
    private const sbyte ModelSpace = -1;

    public InstanceCell Owner_0;
    public ConvexHull? Hull_4;
    public ConvexHull? GivenHull_8;
    public SceneryTree.Node? SceneryCell_C;
    public InstanceCell?[]? Cells_10;
    public int Cell_14;
    public InstanceCell? LeftOut_18;
    public Matrix4x4? HullMatrix_1C;
    public uint Bits_20;
    public MinMaxBox Box_30;
    public MinMaxBox OwnBox_50;
    public GameOgi? Ogi_70;
    public Matrix4x4[]? JointMatrices_74;
    public int JointMatrixCount_78;
    public GameOgi? JointMatricesOgi_7C;
    public ushort[]? Surfaces_80;
    private ConvexHull? _ownBoxHull; // Amedo
    private MinMaxBox _ownBoxHullOf; // Amedo

    // Amedo 2026-12-15
    internal ConvexHull OwnBoxHull()
    {
        if (_ownBoxHull is null || OwnBox_50.Min != _ownBoxHullOf.Min || OwnBox_50.Max != _ownBoxHullOf.Max)
        {
            _ownBoxHull = ConvexHull.Box(new Vector3(OwnBox_50.Min.X, OwnBox_50.Min.Y, OwnBox_50.Min.Z), new Vector3(OwnBox_50.Max.X, OwnBox_50.Max.Y, OwnBox_50.Max.Z));
            _ownBoxHullOf = OwnBox_50;
        }
        return _ownBoxHull;
    }

    public InstanceHulls(InstanceCell owner)
    {
        Owner_0 = owner;
        ConstructObjectCollision_1EFFB8(owner);
    }

    // 2026-12-07
    public InstanceHulls ConstructObjectCollision_1EFFB8(InstanceCell owner)
    {
        Bits_20 = (Bits_20 & ~StopsBodies | KeepsJointMatrices) & ~Thin;
        Cell_14 = NoCell;
        Owner_0 = owner;
        Hull_4 = null;
        GivenHull_8 = null;
        SceneryCell_C = null;
        Cells_10 = null;
        LeftOut_18 = null;
        HullMatrix_1C = null;
        Ogi_70 = null;
        JointMatrices_74 = null;
        JointMatrixCount_78 = 0;
        JointMatricesOgi_7C = null;
        Surfaces_80 = null;
        return this;
    }

    private IReadOnlyList<ConvexHull>? DynamicSceneryOf() => Owner_0.DynamicSceneryHulls;

    // 2026-12-07
    public int GetHullCount_1F04B8()
    {
        if (Hull_4 is not null || GivenHull_8 is not null) return 1;
        if (Ogi_70 is { } ogi) return ogi.HullCount_48;
        if (Owner_0.GetGameNode_192118(4) is null) return 0; // 2026-12-19: its dynamic scenery node (0x1F04F8)
        return ((IReadOnlyList<ConvexHull>)Owner_0.GetGameNode_192118(4)!).Count; // 2026-12-19: looked up again for its count (0x1F0514)
    }

    // 2026-12-07
    public ConvexHull? GetCollisionModel_1F05A0(int index)
    {
        if (Hull_4 is { } hull) return hull;
        if (GivenHull_8 is { } given) return given;
        if (Ogi_70 is { } ogi) return ogi.Hulls_84[index];
        if (DynamicSceneryOf() is not { } model) return null;
        return model[index];
    }

    // 2026-12-07
    public ushort HullOwnSurface_1F00A0(int index)
    {
        var hull = Hull_4 ?? GivenHull_8;
        if (hull is null)
        {
            if (Ogi_70 is not { } ogi) return NoSurfaceId;
            hull = ogi.Hulls_84[index];
        }
        return (ushort)hull.Surface;
    }

    // 2026-12-07
    public int GetHullSurface_1EB3B0(int index)
    {
        byte hull = (byte)index;
        if (GetHullCount_1F04B8() == 0) return -1;
        return Surfaces_80![hull];
    }

    // 2026-12-07
    public void AllocateHullSurfaces_1F06E8(int count) => Surfaces_80 = new ushort[count];

    // 2026-12-07
    public void CopyHullSurfaces_1F0018()
    {
        int count = GetHullCount_1F04B8();
        if (count <= 0) return;
        AllocateHullSurfaces_1F06E8(count);
        for (int index = 0; index < count; index++) Surfaces_80![index] = HullOwnSurface_1F00A0(index);
    }

    // 2026-12-09
    public void MarkThinAndCopySurfaces_1EAF10()
    {
        const float thinSize = 0.05f;
        float x = MathF.Abs(GameMath.Ps2Sub(OwnBox_50.Max.X, OwnBox_50.Min.X));
        float y = MathF.Abs(GameMath.Ps2Sub(OwnBox_50.Max.Y, OwnBox_50.Min.Y));
        float z = MathF.Abs(GameMath.Ps2Sub(OwnBox_50.Max.Z, OwnBox_50.Min.Z));
        float thinnest = x <= y ? MathF.Min(x, z) : MathF.Min(y, z);
        if (thinnest < thinSize) Bits_20 |= Thin;
        CopyHullSurfaces_1F0018();
    }

    // 2026-12-09
    public void ReleaseCollisionHull_1EFF28() => Hull_4 = null;

    // 2026-12-09
    public void SetCollisionBox_1F0168(in Vector4 min, in Vector4 max, bool makeHull, bool ownBoxToo)
    {
        if (makeHull) Hull_4 = ConvexHull.Box(new Vector3(min.X, min.Y, min.Z), new Vector3(max.X, max.Y, max.Z));
        Box_30.Min = min;
        Box_30.Max = max;
        if (!ownBoxToo) return;
        OwnBox_50.Min = min;
        OwnBox_50.Max = max;
    }

    // 2026-12-09
    public void SetCentredCollisionBox_1F0218(in Vector4 extent, bool makeHull, bool ownBoxToo)
    {
        var low = new Vector4(-extent.X, -extent.Y, -extent.Z, extent.W);
        SetCollisionBox_1F0168(low, extent, makeHull, ownBoxToo);
    }

    // 2026-12-09
    public void SetCollisionSolid_1EFF60(bool solid)
    {
        Owner_0.Flags_4 = solid ? Owner_0.Flags_4 | 0x80000u : Owner_0.Flags_4 & ~0x80000u;
        Owner_0.QueueObject_197048();
    }

    // 2026-12-07
    public void SetAllHullSurfaces_1F0638(ushort surface)
    {
        int count = GetHullCount_1F04B8();
        for (int index = 0; index < count; index++) Surfaces_80![index] = surface;
    }

    // 2026-12-07
    public void SetHullOwnSurface_1F0730(byte index, ushort surface)
    {
        var hull = Hull_4;
        if (hull is null)
        {
            if (GivenHull_8 is { } given)
            {
                given.Surface = (short)surface;
                return;
            }
            if (Ogi_70 is { } ogi) hull = ogi.Hulls_84[index];
            else if (DynamicSceneryOf() is { } model) hull = model[index];
        }
        if (hull is not null) hull.Surface = (short)surface;
    }

    // 2026-12-07
    public ushort HullSurfaceIndex_1F07D8(byte index)
    {
        if (!(index < GetHullCount_1F04B8())) return 0;
        return Surfaces_80![index];
    }

    // 2026-12-07
    public void GetHullAndMatrix_1EB268(in Matrix4x4 matrix, int index, out ConvexHull? hull, ref Matrix4x4 placed)
    {
        if (Hull_4 is { } own)
        {
            hull = own;
            placed = matrix;
            return;
        }
        if (GivenHull_8 is { } given)
        {
            hull = given;
            placed = matrix;
            return;
        }
        if (Ogi_70 is { } ogi)
        {
            sbyte joint = ogi.HullJoints_88[index];
            hull = ogi.Hulls_84[index];
            if (joint == ModelSpace)
            {
                placed = matrix;
                return;
            }
            HullJointMatrix_1EADE0((uint)joint, index, ref placed);
            placed = GameMath.Mul_18E5A0(placed, matrix);
            return;
        }
        if (DynamicSceneryOf() is not { } model)
        {
            hull = null;
            return;
        }
        hull = model[index];
        placed = matrix;
    }

    // 2026-12-07
    public void GetInstanceHull_1F0538(int index, out ConvexHull? hull, ref Matrix4x4 matrix)
    {
        var placed = Owner_0.UpdateObjectMatrix_197150();
        GetHullAndMatrix_1EB268(placed, index, out hull, ref matrix);
    }

    // 2026-12-07
    public void GetInstanceHullBounds_1EB158(in Matrix4x4 matrix, ref MinMaxBox box)
    {
        int count = GetHullCount_1F04B8();
        if (count == 1)
        {
            var placed = default(Matrix4x4);
            GetHullAndMatrix_1EB268(matrix, 0, out var hull, ref placed);
            hull!.GetHullBoundingBox_2001C0(placed, out box.Min, out box.Max);
            return;
        }
        if (count <= 0)
        {
            box.Min = OwnBox_50.Min;
            box.Max = OwnBox_50.Max;
            CollisionWorld.TransformBox_1F99E0(ref box, matrix);
            return;
        }
        CollisionWorld.ResetBox_1FF7B8(ref box);
        for (int index = 0; index < count; index++)
        {
            var placed = default(Matrix4x4);
            GetHullAndMatrix_1EB268(matrix, index, out var hull, ref placed);
            MinMaxBox hullBox;
            hull!.GetHullBoundingBox_2001C0(placed, out hullBox.Min, out hullBox.Max);
            CollisionWorld.MergeBox_1FF718(ref box, hullBox);
        }
    }

    // 2026-12-07
    public void HullJointMatrix_1EADE0(uint joint, int hull, ref Matrix4x4 placed)
    {
        if (Owner_0.CopyModelJointTransform(joint, ref placed))
        {
            if ((Bits_20 & KeepsJointMatrices) == 0) return;
            if (JointMatrices_74 is null || JointMatricesOgi_7C != Ogi_70) MakeJointMatrices_1EACD8();
            JointMatrices_74![hull] = placed;
            return;
        }
        if (Ogi_70 != JointMatricesOgi_7C || JointMatrices_74 is null)
        {
            placed = Matrix4x4.Identity;
            return;
        }
        placed = JointMatrices_74[hull];
    }

    // 2026-12-07
    public void SetCollisionMatrix_1F02E8(in Matrix4x4 matrix)
    {
        HullMatrix_1C = matrix;
        GetInstanceHullBounds_1EB158(matrix, ref Box_30);
    }

    // 2026-12-07
    public void SetCollisionOgi_1EAC70(GameOgi? ogi)
    {
        if (ogi is null)
        {
            OwnBox_50.Max = GameMath.DefaultBoxMin_3234D0;
            OwnBox_50.Min = GameMath.DefaultBoxMin_3234D0;
        }
        else
        {
            OwnBox_50.Min = ogi.Bounds_20.Min;
            OwnBox_50.Max = ogi.Bounds_20.Max;
        }
        Ogi_70 = ogi;
        CopyHullSurfaces_1F0018();
        Owner_0.QueueObject_197048();
    }

    // 2026-12-07
    public void MakeJointMatrices_1EACD8()
    {
        var ogi = Ogi_70!;
        JointMatricesOgi_7C = ogi;
        int count = ogi.HullCount_48;
        JointMatrixCount_78 = count;
        JointMatrices_74 = new Matrix4x4[count];
        for (int index = 0; index < JointMatrixCount_78; index++) JointMatrices_74[index] = Matrix4x4.Identity;
        AllocateHullSurfaces_1F06E8(JointMatrixCount_78);
        for (int index = 0; index < JointMatrixCount_78; index++) Surfaces_80![index] = HullOwnSurface_1F00A0(index);
    }
}
