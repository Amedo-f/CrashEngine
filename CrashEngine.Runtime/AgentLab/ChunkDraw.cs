using System.Numerics;
using CrashEngine.Core;
using CrashEngine.Runtime.Physics;
using CrashEngine.Runtime.Streaming;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-12-14
public interface IChunkDraw
{
    uint RenderedFrames_3097C8 { get; }
    bool DrawLinkedChunks_309C52 { get; }
    IReadOnlyList<StreamLink>? Links_150(WorldChunk chunk);
    WorldChunk? LinkedData_4(StreamLink link);
    ChunkView LinkedChunkView_1F4FB8(int depth);
    int Render_18(SceneryTree.Node root, int parentVisibility, ChunkView view);
    void DrawCellInstances_1E9DA0(SceneryTree.Node cell, ChunkView view);
    void DrawCellInstancesCulled_1E9F90(SceneryTree.Node cell, ChunkView view);
    void ClearDrawnInstances_1F11D8();
    void DrawQueuedInstances_1FDBC8();
    bool Shadows_1DC(WorldChunk chunk);
    int ShadowCount(WorldChunk chunk);
    ReadOnlySpan<Vector4> ViewPlanes_3B4580 { get; }
    void BeginShadows_1C9048();
    void EndShadows_1C9AC0();
    void SwapShadows_1CBD50(WorldChunk chunk);
    void DrawShadows_1C9FF8(WorldChunk chunk, ReadOnlySpan<Vector4> planes, in Matrix4x4 through, in Matrix4x4 matrix);
}

// Amedo 2026-12-14
public class ChunkView
{
    public const int OutOfView = 0, InView = 1, PartlyInView = 2;
    public Vector4 Camera_E0;
    public Matrix4x4 Place = Matrix4x4.Identity;
    public Vector3 Viewer;
    public bool HasLens;
    public int Fov;
    public float Near, Far;
    public Matrix4x4? ToClip;
    public bool ThroughPortal;
    private readonly Vector4[] _clip = new Vector4[6];
    private readonly Vector4[] _portal = new Vector4[4];
    private int _tested;
    private int _meshTested; // 2026-12-17
    public readonly ChunkCulling Culling = new(); // 2026-12-17

    // Amedo
    public void Lens(bool hasLens, int fov, float near, float far, Matrix4x4? toClip)
    {
        HasLens = hasLens;
        Fov = fov;
        Near = near;
        Far = far;
        ToClip = toClip;
        if (toClip is { } m) GameMath.FrustumPlanes(m, _clip);
        if (hasLens) Culling.SetViewFrustum_1EEC80(fov, near, far, Screen.Oleg.OverlayQueue.Widescreen_30A744 ? 1.7777778f : 1.3333334f); // 2026-12-17
    }

    // Amedo
    public void Linked(ChunkView from, in Matrix4x4 chunkMatrix) =>
        Lens(from.HasLens, from.Fov, from.Near, from.Far, from.ToClip is { } m ? chunkMatrix * m : null);

    // Amedo
    public virtual void Load(in Matrix4x4 place, ReadOnlySpan<Vector4> portal)
    {
        Place = place;
        Viewer = place.Translation;
        ThroughPortal = !portal.IsEmpty;
        if (ThroughPortal) portal.Slice(1, 4).CopyTo(_portal);
        if (!HasLens) return; // 2026-12-17
        if (portal.IsEmpty) Culling.LoadChunkPlanes_1E8778(place); // 2026-12-17
        else Culling.LoadPortalPlanes_1E8910(place, portal); // 2026-12-17
    }

    // Amedo
    public virtual int Test(Vector3 min, Vector3 max)
    {
        int seen = HasLens ? Camera.RuntimeGameCamera.BoxVisibility_1F5F90(Place, Fov, Near, Far, min, max)
                 : ToClip is not null ? SceneryTree.Test(_clip, min, max) : PartlyInView;
        if (seen == OutOfView || !ThroughPortal) return seen;
        int through = SceneryTree.Test(_portal, min, max);
        return through == OutOfView ? OutOfView : through == PartlyInView ? PartlyInView : seen;
    }

    // 2026-12-17
    public virtual void TestCell(Vector3 min, Vector3 max)
    {
        if (HasLens) Culling.TestBox_1C0(new Vector4(min, 0f), new Vector4(max, 0f));
        else _tested = Test(min, max); // Amedo
    }

    public virtual int CellResult() => HasLens ? Culling.Result_1F5FB0() : _tested; // 2026-12-17

    // 2026-12-17
    public virtual void TestBoxOnVu0_1F5FE8(in Vector4 min, in Vector4 max, in Matrix4x4 model)
    {
        if (HasLens)
        {
            Culling.TestBoxAt_500(min, max, model);
            return;
        }
        var lo = new Vector3(float.MaxValue);
        var hi = new Vector3(float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            var corner = GameMath.Transform_18E4F0(model, new Vector4((i & 1) == 0 ? min.X : max.X, (i & 2) == 0 ? min.Y : max.Y, (i & 4) == 0 ? min.Z : max.Z, 1f));
            lo = Vector3.Min(lo, new Vector3(corner.X, corner.Y, corner.Z));
            hi = Vector3.Max(hi, new Vector3(corner.X, corner.Y, corner.Z));
        }
        _meshTested = Test(lo, hi);
    }

    public virtual int MeshResult_1F6028() => HasLens ? Culling.Result_1F5FB0() : _meshTested; // 2026-12-17

    // Amedo
    public static void LensPlanes(int fov, float near, float far, Span<Vector4> planes)
    {
        float sy = 1f / MathF.Tan(fov * (MathF.PI / 65536f));
        float sx = sy / (Screen.Oleg.OverlayQueue.Widescreen_30A744 ? 16f / 9f : 4f / 3f);
        float a = (far + near) / (far - near), b = 2f * far * near / (far - near);
        planes[0] = new Vector4(-sx, 0f, 1f, 0f);
        planes[1] = new Vector4(sx, 0f, 1f, 0f);
        planes[2] = new Vector4(0f, -sy, 1f, 0f);
        planes[3] = new Vector4(0f, sy, 1f, 0f);
        planes[4] = new Vector4(0f, 0f, 1f - a, b);
        planes[5] = new Vector4(0f, 0f, 1f + a, -b);
    }
}

// 2026-12-14
public static class ChunkDraw
{
    // 2026-12-14
    public static void DrawScene_1F11D8(IChunkDraw draw, WorldChunk chunk, in Matrix4x4 place, ChunkView view)
    {
        DeferredClippedCount_30A924 = 0;
        DeferredInViewCount_30A928 = 0;
        draw.ClearDrawnInstances_1F11D8();
        view.Camera_E0 = new Vector4(place.M41, place.M42, place.M43, place.M44);
        DrawChunk_1ECB58(draw, chunk, view, place, 1, default);
        draw.DrawQueuedInstances_1FDBC8();
    }

    // 2026-12-14
    public static void SetUpChunkView_1E8778(WorldChunk chunk, ChunkView view, in Matrix4x4 place)
    {
        chunk.CameraMatrix_10 = place;
        view.Load(chunk.CameraMatrix_10, default); // Amedo
    }

    // 2026-12-14
    public static void SetUpLinkedChunkView_1E8910(WorldChunk chunk, ChunkView view, in Matrix4x4 place, ReadOnlySpan<Vector4> portal)
    {
        chunk.CameraMatrix_10 = place;
        view.Load(chunk.CameraMatrix_10, portal); // Amedo
    }

    // 2026-12-14
    public static void DrawChunk_1ECB58(IChunkDraw draw, WorldChunk chunk, ChunkView view, in Matrix4x4 place, int depth, ReadOnlySpan<Vector4> portal)
    {
        var root = chunk.Tree?.Root;
        chunk.Flags_120 = (chunk.Flags_120 & ~WorldChunk.HasRoot) | (root is not null ? WorldChunk.HasRoot : 0u);
        uint frame = draw.RenderedFrames_3097C8;
        if (root is null || (chunk.Flags_120 & 0xFFFF) == (frame & 0xFFFF)) return;
        chunk.Flags_120 = (chunk.Flags_120 & ~0xFFFFu) | (frame & 0xFFFF);
        if (portal.IsEmpty) SetUpChunkView_1E8778(chunk, view, place);
        else SetUpLinkedChunkView_1E8910(chunk, view, place, portal);
        chunk.DrawFrame = (int)frame;
        int drawn = draw.Render_18(root, ChunkView.PartlyInView, view);
        DrawDeferredInstances_200F38(draw, view);
        chunk.Drew_800000 = 0 < drawn;
        if (!draw.DrawLinkedChunks_309C52 || !(0 < depth)) return;
        if (draw.Links_150(chunk) is not { } links) return; // Amedo
        LinksVisibility_1EC9F8(links, view);
        for (int i = 0; i < links.Count; i++)
            if (((links[i].Flags >> 14) & 3) != ChunkView.OutOfView) DrawLinkedChunk_1E9C18(draw, links[i], view, place, depth - 1);
    }

    // 2026-12-14
    public static void DrawLinkedChunk_1E9C18(IChunkDraw draw, StreamLink link, ChunkView view, in Matrix4x4 place, int depth)
    {
        if (draw.LinkedData_4(link) is not { } linked || (link.Flags & StreamLink.TargetPresent) == 0 || (link.Flags & 0x7F) == 0) return;
        var chunkMatrix = link.ChunkMatrix_50;
        var objectMatrix = link.ObjectMatrix_10;
        linked.DrawMatrix_90 = chunkMatrix;
        var linkedView = draw.LinkedChunkView_1F4FB8(depth);
        linkedView.Linked(view, chunkMatrix); // Amedo
        linkedView.Camera_E0 = view.Camera_E0;
        var moved = GameMath.Mul_18E5A0(place, objectMatrix);
        Span<Vector4> portal = stackalloc Vector4[6];
        scoped ReadOnlySpan<Vector4> through = default;
        bool walled = false;
        if (link.Wall is not null) walled = 2 <= (link.Flags & 0x7F);
        if (walled && ((link.Flags >> 14) & 3) == ChunkView.InView)
        {
            WallHull.PortalPlanes_1EBF38(link.Wall!, new Vector3(place.M41, place.M42, place.M43), portal);
            GameMath.TransformPlanes_200E18(portal, objectMatrix);
            through = portal;
        }
        DrawChunk_1ECB58(draw, linked, linkedView, moved, depth, through);
    }

    // 2026-12-14
    public static void LinksVisibility_1EC9F8(IReadOnlyList<StreamLink> links, ChunkView view)
    {
        StreamLink? tested = null;
        for (int i = 0; i < links.Count; i++)
        {
            var link = links[i];
            if (link.Wall is not { } wall || (link.Flags & 0x7F) == 1)
            {
                link.Flags = (link.Flags & ~0xC000u) | ((uint)ChunkView.InView << 14);
                continue;
            }
            var box = default(MinMaxBox);
            CollisionWorld.ResetBox_1FF7B8(ref box);
            for (int corner = 0; corner < 4; corner++) CollisionWorld.GrowBoxByPoint_1FF678(ref box, new Vector4(wall.Corners[corner], 1f));
            if (tested is not null) tested.Flags = (tested.Flags & ~0xC000u) | ((uint)(view.CellResult() & 3) << 14);
            view.TestCell(new Vector3(box.Min.X, box.Min.Y, box.Min.Z), new Vector3(box.Max.X, box.Max.Y, box.Max.Z));
            tested = link;
        }
        if (tested is not null) tested.Flags = (tested.Flags & ~0xC000u) | ((uint)(view.CellResult() & 3) << 14);
    }

    public static readonly SceneryTree.Node?[] DeferredInView_3D8280 = new SceneryTree.Node?[0x100]; // 2026-12-14
    public static readonly SceneryTree.Node?[] DeferredClipped_3D8680 = new SceneryTree.Node?[0x100]; // 2026-12-14
    [ThreadStatic] public static int DeferredInViewCount_30A928; // 2026-12-14
    [ThreadStatic] public static int DeferredClippedCount_30A924; // 2026-12-14

    // 2026-12-14
    public static void DrawDeferredInstances_200F38(IChunkDraw draw, ChunkView view)
    {
        if (DeferredInViewCount_30A928 != 0)
            for (int i = 0; i < DeferredInViewCount_30A928; i++) draw.DrawCellInstances_1E9DA0(DeferredInView_3D8280[i]!, view);
        if (DeferredClippedCount_30A924 != 0)
            for (int i = 0; i < DeferredClippedCount_30A924; i++) draw.DrawCellInstancesCulled_1E9F90(DeferredClipped_3D8680[i]!, view);
        DeferredInViewCount_30A928 = 0;
        DeferredClippedCount_30A924 = 0;
    }

    // 2026-12-14
    public static void DrawShadows_1F1280(IChunkDraw draw, WorldChunk chunk, in Matrix4x4 toCamera, in Matrix4x4 matrix)
    {
        if (!draw.Shadows_1DC(chunk)) return;
        draw.BeginShadows_1C9048();
        DrawChunkShadows_1ECCD8(draw, chunk, 1, toCamera, matrix);
        draw.EndShadows_1C9AC0();
    }

    // 2026-12-14
    public static void DrawChunkShadows_1ECCD8(IChunkDraw draw, WorldChunk chunk, int depth, in Matrix4x4 toCamera, in Matrix4x4 matrix)
    {
        if ((chunk.Flags_120 & WorldChunk.StateBits) == WorldChunk.Shown && draw.Shadows_1DC(chunk) && draw.ShadowCount(chunk) != 0)
        {
            if (!chunk.Drew_800000) draw.SwapShadows_1CBD50(chunk);
            else
            {
                Span<Vector4> planes = stackalloc Vector4[6];
                var view = draw.ViewPlanes_3B4580;
                for (int plane = 0; plane < 6; plane++) planes[plane] = view[plane];
                GameMath.TransformPlanes_200E18(planes, chunk.CameraMatrix_10);
                var through = GameMath.Mul_18E5A0(matrix, toCamera);
                draw.DrawShadows_1C9FF8(chunk, planes, through, matrix);
            }
        }
        if (!(0 < depth)) return;
        if (draw.Links_150(chunk) is not { } links) return; // Amedo
        for (int i = 0; i < links.Count; i++)
        {
            var link = links[i];
            if (draw.LinkedData_4(link) is { } linked && (link.Flags & StreamLink.TargetPresent) != 0 && (link.Flags & 0x7F) != 0)
                DrawChunkShadows_1ECCD8(draw, linked, depth - 1, toCamera, link.ChunkMatrix_50);
        }
    }
}
