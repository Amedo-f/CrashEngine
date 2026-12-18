using System.Numerics;
using CrashEngine.Core;
using CrashEngine.Importer;
using CrashEngine.Renderer;
using CrashEngine.Runtime.AgentLab;
using CrashEngine.Runtime.Streaming;

namespace CrashEngine.Runtime;

// Amedo 2026-10-06
public sealed partial class SceneSimulation : AgentLab.IChunkDraw
{
    public bool DrawLinkedChunks_309C52 { get; set; } = true;

    private readonly List<(Entity Entity, bool Active)> _drawSaved = new();
    private readonly HashSet<string> _drawn = new();
    private readonly AgentLab.ChunkView _sceneView = new(); // Amedo 2026-12-14
    private readonly AgentLab.ChunkView[] _linkedViews = [new(), new()]; // Amedo 2026-12-14
    private readonly Vector4[] _viewPlanes = new Vector4[6]; // Amedo 2026-12-14
    private bool _drawCells; // Amedo 2026-12-14

    private void InitChunkDraw()
    {
        _drawSaved.Clear();
        if (_chunkRoot is null) return;
        foreach (var c in _chunkRoot.Children)
            if (c.Name is "Scenery" or "Instances" or "LinkedScenery") _drawSaved.Add((c, c.Active));
        if (AnchorPart("LinkedScenery") is { } previews) previews.Active = false;
    }

    private void StopChunkDraw()
    {
        foreach (var (e, active) in _drawSaved) e.Active = active;
        _drawSaved.Clear();
        _drawn.Clear();
        foreach (var c in World.Chunks) // Amedo 2026-12-14
            if (c.Host?.Get<GameShadowCasters>() is { } casters) casters.ChunkDrawn = null;
    }

    private Entity? AnchorPart(string name) => _chunkRoot?.Children.FirstOrDefault(c => c.Name == name);

    // Amedo 2026-12-14
    private void UpdateChunkDraw_1ECB58(bool cells = true)
    {
        var root = Streamer?.Root;
        var chunk = root?.Tag is WorldChunk tagged && World.Chunks.Contains(tagged) ? tagged : World.RootChunk;
        DrawScene(chunk, cells);
        if (chunk.Tree?.Root is null) chunk.DrawFrame = World.Frame;
        if (root is null) return;
        _drawn.Clear();
        _drawn.Add(root.Name);
        foreach (var c in World.Chunks)
            if (c.DrawFrame == World.Frame) _drawn.Add(c.Name);
        if (DrawLinkedChunks_309C52 && root.Links is { } links)
            foreach (var l in links)
                if (l.Target is { } t && t.Tag is not WorldChunk && l.RenderMode != 0 && (l.Flags & StreamLink.TargetPresent) != 0 && l.Visibility != 0) _drawn.Add(t.Name);
        if (_anchorResource is { } anchor)
        {
            bool shown = _drawn.Contains(anchor.Name) && (ReferenceEquals(anchor, root) || !_anchorUnloaded || anchor.SceneryLoaded);
            if (AnchorPart("Scenery") is { } scenery && scenery.Active != shown)
            {
                scenery.Active = shown;
                _log?.Invoke($"[draw {World.Now:0.00}s] the editor's scene {anchor.Name}: scenery {(shown ? "shown" : "hidden")} (in the drawn set {_drawn.Contains(anchor.Name)}, unloaded {_anchorUnloaded}, scenery loaded {anchor.SceneryLoaded})"); // Amedo
            }
            if (!_anchorUnloaded && AnchorPart("Instances") is { } instances && instances.Active != _drawn.Contains(anchor.Name))
                instances.Active = _drawn.Contains(anchor.Name);
        }
        foreach (var (r, s) in _streamed)
        {
            bool shown = _drawn.Contains(r.Name);
            if (s.Entity.Active != shown) s.Entity.Active = shown;
        }
        if (PortalClip.Enabled) ClipThroughPortals(root);
        foreach (var (r, s) in _sceneryOnly)
        {
            bool shown = _drawn.Contains(r.Name);
            if (s.Entity.Active != shown) s.Entity.Active = shown;
        }
        if (!DrawKeysChanged(root)) return; // Amedo
        string summary = string.Join(", ", (root.Links ?? new List<StreamLink>()).Select(l =>
            $"{l.Path.Split('\\').Last()} m{l.RenderMode} v{l.Visibility}{((l.Flags & StreamLink.TargetPresent) == 0 ? " -" : "")}{(l.Target is { } t && _drawn.Contains(t.Name) ? " drawn" : "")}"));
        if (summary != _drawSummary || root.Name != _drawRoot)
        {
            _drawSummary = summary;
            _drawRoot = root.Name;
            _log?.Invoke($"[draw {World.Now:0.00}s] {root.Name.Split('\\').Last()}: {summary}");
        }
    }

    private string? _drawSummary, _drawRoot;
    private readonly List<int> _drawKeys = new(); // Amedo
    private List<StreamLink>? _drawLinks;
    private string? _drawKeysRoot;

    // Amedo
    private bool DrawKeysChanged(StreamResource root)
    {
        var links = root.Links;
        int count = links?.Count ?? 0;
        bool changed = !ReferenceEquals(root.Name, _drawKeysRoot) || !ReferenceEquals(links, _drawLinks) || count != _drawKeys.Count;
        if (count < _drawKeys.Count) _drawKeys.RemoveRange(count, _drawKeys.Count - count);
        for (int i = 0; i < count; i++)
        {
            var l = links![i];
            int key = l.RenderMode | (l.Visibility << 7) | ((l.Flags & StreamLink.TargetPresent) != 0 ? 1 << 9 : 0)
                    | (l.Target is { } t && _drawn.Contains(t.Name) ? 1 << 10 : 0);
            if (i == _drawKeys.Count) _drawKeys.Add(key);
            else if (_drawKeys[i] != key) _drawKeys[i] = key;
            else continue;
            changed = true;
        }
        _drawKeysRoot = root.Name;
        _drawLinks = links;
        return changed;
    }

    public Func<(Matrix4x4 Pose, int Fov, float Near, float Far)?>? DrawCameraOverride { get; set; } // Amedo 2026-12-14
    private bool _chunkViewTurns; // Amedo 2026-12-17

    // Amedo 2026-12-14
    private void DrawScene(WorldChunk chunk, bool cells)
    {
        var rootToChunk = Matrix4x4.Identity;
        if (!ReferenceEquals(chunk, World.RootChunk)) Matrix4x4.Invert(chunk.ToRoot, out rootToChunk);
        Matrix4x4 place;
        _chunkViewTurns = _hostShowsGameCamera && DrawCameraOverride is null && GameCamera is { HasPose: true } && _controlBasis is null; // Amedo 2026-12-17
        if (DrawCameraOverride?.Invoke() is { } given)
        {
            place = given.Pose;
            _sceneView.Lens(true, given.Fov, given.Near, given.Far, null);
        }
        else if (GameCamera is { HasPose: true } cam)
        {
            var view = cam.CellView_1F4E50(rootToChunk);
            place = view.View;
            _sceneView.Lens(true, view.Fov, view.Near, view.Far, null);
        }
        else
        {
            place = Matrix4x4.CreateTranslation(Vector3.Transform(World.ViewerPosition, rootToChunk));
            _sceneView.Lens(false, 0, 0f, 0f, World.ViewProjection is { } vp ? chunk.ToRoot * vp : null);
        }
        if (_sceneView.HasLens) AgentLab.ChunkView.LensPlanes(_sceneView.Fov, _sceneView.Near, _sceneView.Far, _viewPlanes);
        _drawCells = cells && World.GateActive;
        foreach (var c in World.Chunks)
            if (c.Host?.Get<GameShadowCasters>() is { } casters) casters.ChunkDrawn = false;
        using (PerfStats.Measure(PerfSection.SimGate))
            AgentLab.ChunkDraw.DrawScene_1F11D8(this, chunk, place, _sceneView);
        AgentLab.ChunkDraw.DrawShadows_1F1280(this, chunk, GameMath.RigidInverse_18E808(place), Matrix4x4.Identity);
    }

    uint AgentLab.IChunkDraw.RenderedFrames_3097C8 => (uint)World.Frame; // Amedo 2026-12-14

    IReadOnlyList<StreamLink>? AgentLab.IChunkDraw.Links_150(WorldChunk chunk) => // Amedo 2026-12-14
        ReferenceEquals(chunk, Streamer?.Root?.Tag) ? Streamer!.Root!.Links : ResourceOf(chunk)?.Links;

    WorldChunk? AgentLab.IChunkDraw.LinkedData_4(StreamLink link) => // Amedo 2026-12-14
        link.Target?.Tag is WorldChunk c && World.Chunks.Contains(c) ? c : null;

    AgentLab.ChunkView AgentLab.IChunkDraw.LinkedChunkView_1F4FB8(int depth) => _linkedViews[depth & 1]; // Amedo 2026-12-14

    // Amedo 2026-12-14
    int AgentLab.IChunkDraw.Render_18(AgentLab.SceneryTree.Node root, int parentVisibility, AgentLab.ChunkView view) =>
        _drawCells ? World.Render_18(root, parentVisibility, view) : root.Chunk_30?.Drew_800000 == true ? 1 : 0;

    void AgentLab.IChunkDraw.DrawCellInstances_1E9DA0(AgentLab.SceneryTree.Node cell, AgentLab.ChunkView view) => World.DrawCellInstances_1E9DA0(cell, view); // Amedo 2026-12-14

    void AgentLab.IChunkDraw.DrawCellInstancesCulled_1E9F90(AgentLab.SceneryTree.Node cell, AgentLab.ChunkView view) => World.DrawCellInstancesCulled_1E9F90(cell, view); // Amedo 2026-12-14

    void AgentLab.IChunkDraw.ClearDrawnInstances_1F11D8() // Amedo 2026-12-14
    {
        if (_drawCells) World.ClearDrawnInstances_1F11D8();
    }

    void AgentLab.IChunkDraw.DrawQueuedInstances_1FDBC8() // Amedo 2026-12-14
    {
        if (_drawCells) World.DrawQueuedInstances_1FDBC8();
    }

    bool AgentLab.IChunkDraw.Shadows_1DC(WorldChunk chunk) => chunk.Host?.Get<GameShadowCasters>() is not null; // Amedo 2026-12-14

    int AgentLab.IChunkDraw.ShadowCount(WorldChunk chunk) => chunk.Host?.Get<GameShadowCasters>()?.Candidates ?? 0; // Amedo 2026-12-14

    ReadOnlySpan<Vector4> AgentLab.IChunkDraw.ViewPlanes_3B4580 => _viewPlanes; // Amedo 2026-12-14

    void AgentLab.IChunkDraw.BeginShadows_1C9048() { } // Amedo 2026-12-14

    void AgentLab.IChunkDraw.EndShadows_1C9AC0() { } // Amedo 2026-12-14

    void AgentLab.IChunkDraw.SwapShadows_1CBD50(WorldChunk chunk) // Amedo 2026-12-14
    {
        if (chunk.Host?.Get<GameShadowCasters>() is { } casters) casters.ChunkDrawn = false;
    }

    // Amedo 2026-12-14
    void AgentLab.IChunkDraw.DrawShadows_1C9FF8(WorldChunk chunk, ReadOnlySpan<Vector4> planes, in Matrix4x4 through, in Matrix4x4 matrix)
    {
        if (chunk.Host?.Get<GameShadowCasters>() is { } casters) casters.ChunkDrawn = true;
    }

    private void ClipThroughPortals(StreamResource root)
    {
        Span<Vector4> planes = stackalloc Vector4[6];
        Span<Vector4> world = stackalloc Vector4[4];
        var toWorld = RootToWorld;
        Matrix4x4.Invert(toWorld, out var toGame);
        var toWorldPlanes = Matrix4x4.Transpose(toGame);
        foreach (var (r, s) in _streamed)
        {
            var clip = s.Entity.Get<PortalClip>() ?? s.Entity.Add(new PortalClip());
            var link = root.Links?.FirstOrDefault(l => ReferenceEquals(l.Target, r));
            if (link is not { Wall: { } wall } || link.RenderMode < 2 || link.Visibility != 1 || GameCamera is not { } cam)
            {
                clip.Clear();
                continue;
            }
            WallHull.PortalPlanes_1EBF38(wall, cam.Pose.Translation, planes);
            for (int i = 0; i < 4; i++) world[i] = Vector4.Transform(planes[i + 1], toWorldPlanes);
            clip.Set(world);
        }
    }

    public IEnumerable<(string Target, int Mode, int Visibility, bool Present, bool Drawn)> DrawState() // Amedo
    {
        if (Streamer?.Root?.Links is not { } links) yield break;
        foreach (var l in links)
            yield return (l.Path.Split('\\').Last(), l.RenderMode, l.Visibility, (l.Flags & StreamLink.TargetPresent) != 0, l.Target is { } t && _drawn.Contains(t.Name));
    }
}
