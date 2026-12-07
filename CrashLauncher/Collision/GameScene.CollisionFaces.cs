using CrashEngine.Core;
using CrashEngine.Importer;
using ImGuiNET;
using Silk.NET.Input;
using System.Numerics;
using TwinConstants = Twinsanity.TwinsanityInterchange.Enumerations.Constants;
using PS2AnyCollisionData = Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.PS2AnyCollisionData;
using TwinCollisionTriangle = Twinsanity.TwinsanityInterchange.Common.Collision.TwinCollisionTriangle;

namespace CrashLauncher;

// Amedo 2026-12-02
public sealed partial class GameScene : Scene
{
    private readonly HashSet<int> _selectedFaces = new();
    private int _primaryFace = -1;
    private int _lastCollisionFaceHit = -1;
    private bool _faceHighlightDirty;
    private bool _revealFaceInTree;

    private readonly record struct FaceState(int Index, int V1, int V2, int V3, int Surface, Entity? Tile);

    private sealed class CollisionFaceEditAction : IEditAction
    {
        public required GameScene Scene;
        public required PS2AnyCollisionData Coll;
        public required FaceState[] Before;
        public required FaceState[] After;
        public required string Label;

        public void Undo() => Scene.ApplyFaceStates(Coll, Before);
        public void Redo() => Scene.ApplyFaceStates(Coll, After);
        public IEnumerable<Entity> AffectedEntities => Array.Empty<Entity>();
        public override string ToString() => Label;
    }

    private readonly HashSet<int> _faceSnapshot = new();
    private int _primaryFaceSnapshot = -1;

    private sealed class FaceSelectionAction : IEditAction
    {
        public required GameScene Scene;
        public required int[] Before;
        public required int BeforePrimary;
        public required int[] After;
        public required int AfterPrimary;

        public void Undo() => Scene.ApplyFaceSelection(Before, BeforePrimary);
        public void Redo() => Scene.ApplyFaceSelection(After, AfterPrimary);
        public IEnumerable<Entity> AffectedEntities => Array.Empty<Entity>();
    }

    private void ApplyFaceSelection(int[] faces, int primary)
    {
        _selectedFaces.Clear();
        _selectedFaces.UnionWith(faces);
        _primaryFace = primary;
        _faceHighlightDirty = true;
        _revealFaceInTree = faces.Length > 0;
        SyncFaceSnapshot();
    }

    private bool FaceSelectionChanged => !_faceSnapshot.SetEquals(_selectedFaces);

    private void SyncFaceSnapshot()
    {
        _faceSnapshot.Clear();
        _faceSnapshot.UnionWith(_selectedFaces);
        _primaryFaceSnapshot = _primaryFace;
    }

    private FaceSelectionAction FaceSelectionStep() => new()
    {
        Scene = this,
        Before = _faceSnapshot.ToArray(), BeforePrimary = _primaryFaceSnapshot,
        After = _selectedFaces.ToArray(), AfterPrimary = _primaryFace,
    };

    private bool TryGetLevelCollision(out Entity chunkRoot, out PS2AnyCollisionData coll)
    {
        chunkRoot = null!;
        coll = null!;
        var root = Roots.FirstOrDefault(r => r.Has<ChunkSource>());
        var c = root?.Get<ChunkSource>()?.Rm2?.GetItem<PS2AnyCollisionData>((uint)TwinConstants.LEVEL_COLLISION_ITEM);
        if (root is null || c is null) return false;
        chunkRoot = root;
        coll = c;
        return true;
    }

    private Entity? _faceMeshNode;

    private Entity? CollisionMeshNode(Entity chunkRoot)
    {
        if (_faceMeshNode is { } cached)
        {
            var top = cached;
            while (top.Parent is not null) top = top.Parent;
            if (top == chunkRoot) return cached;
        }
        var collRoot = AllEntities(chunkRoot).FirstOrDefault(e => e.Has<CollisionMesh>());
        _faceMeshNode = collRoot is null ? null : CollisionViewBuilder.MeshNode(collRoot);
        return _faceMeshNode;
    }

    private Entity? FaceGroupEntity(int tri)
    {
        if (tri < 0 || !TryGetLevelCollision(out var chunkRoot, out _) || CollisionMeshNode(chunkRoot) is not { } node) return null;
        foreach (var child in node.Children)
            if (child.Get<CollisionSurfaceGroup>() is { } g && Array.BinarySearch(g.Triangles, tri) >= 0) return child;
        return null;
    }

    private void SelectCollisionFace(int tri, bool additive)
    {
        _selectedSet.Clear();
        _selected = null;
        if (!additive) _selectedFaces.Clear();
        if (additive && _selectedFaces.Remove(tri))
        {
            if (_primaryFace == tri) _primaryFace = _selectedFaces.Count > 0 ? _selectedFaces.First() : -1;
        }
        else
        {
            _selectedFaces.Add(tri);
            _primaryFace = tri;
            _revealFaceInTree = true;
        }
        _faceHighlightDirty = true;
    }

    private void ClearCollisionFaceSelection()
    {
        if (_selectedFaces.Count == 0) return;
        _selectedFaces.Clear();
        _primaryFace = -1;
        _faceHighlightDirty = true;
    }

    private void UpdateCollisionFaceSelection()
    {
        if (_selectedFaces.Count > 0 && _selectedSet.Count > 0) ClearCollisionFaceSelection();
        if (_selectedFaces.Count == 0 && !_faceHighlightDirty) return;
        if (!TryGetLevelCollision(out var chunkRoot, out var coll) || CollisionMeshNode(chunkRoot) is not { } node)
        {
            _selectedFaces.Clear();
            _primaryFace = -1;
            return;
        }

        var highlight = node.Get<CollisionFaceHighlight>();
        if (_faceHighlightDirty)
        {
            _faceHighlightDirty = false;
            _selectedFaces.RemoveWhere(t => t < 0 || t >= coll.Triangles.Count);
            if (_selectedFaces.Count == 0 && highlight is null) return;
            highlight ??= node.Add(new CollisionFaceHighlight());
            if (_selectedFaces.Count == 0) highlight.SetMeshes(null, null);
            else
            {
                var src = chunkRoot.Get<ChunkSource>()!;
                var types = MeshDecoder.BuildSurfaceTypeLookup(src.Rm2, src.GlobalRm2);
                var gl = Engine.Instance.GL;
                highlight.SetMeshes(
                    MeshDecoder.BuildCollisionFaceMesh(gl, coll, _selectedFaces, types, CollisionFaceHighlight.FillTowardWhite),
                    MeshDecoder.BuildCollisionFaceMesh(gl, coll, _selectedFaces, types, 1f));
            }
        }
        if (highlight is not null) highlight.Pulse = 1f + MathF.Sin(EngineTime.Total * 4.5f) * 0.3f;
    }

    private void ApplyFaceStates(PS2AnyCollisionData coll, FaceState[] states)
    {
        foreach (var s in states)
        {
            if (s.Index < 0 || s.Index >= coll.Triangles.Count) continue;
            coll.Triangles[s.Index] = new TwinCollisionTriangle
            {
                Vector1Index = s.V1, Vector2Index = s.V2, Vector3Index = s.V3, SurfaceIndex = s.Surface,
            };
            if (_collisionTileMap is not null && s.Index < _collisionTileMap.Count) _collisionTileMap[s.Index] = s.Tile;
        }
        if (TryGetLevelCollision(out var chunkRoot, out _)) RedrawLevelCollision(chunkRoot);
        _faceHighlightDirty = true;
    }

    private FaceState CurrentFaceState(PS2AnyCollisionData coll, int i)
    {
        var t = coll.Triangles[i];
        var tile = _collisionTileMap is not null && i < _collisionTileMap.Count ? _collisionTileMap[i] : null;
        return new FaceState(i, t.Vector1Index, t.Vector2Index, t.Vector3Index, t.SurfaceIndex, tile);
    }

    private CollisionFaceEditAction? EditSelectedCollisionFaces(string label, Func<FaceState, FaceState> change)
    {
        if (_selectedFaces.Count == 0 || !TryGetLevelCollision(out _, out var coll)) return null;
        var faces = _selectedFaces.Where(i => i >= 0 && i < coll.Triangles.Count).OrderBy(i => i).ToArray();
        var before = faces.Select(i => CurrentFaceState(coll, i)).ToArray();
        var after = before.Select(change).ToArray();
        var action = new CollisionFaceEditAction { Scene = this, Coll = coll, Before = before, After = after, Label = label };
        action.Redo();
        return action;
    }

    private void SetSelectedFacesSurface(int surfaceIndex)
    {
        if (EditSelectedCollisionFaces("Change Collision Face Type", s => s with { Surface = surfaceIndex }) is { } action)
            _undoStack.Push(action);
        _revealFaceInTree = true;
    }

    private void DeleteSelectedCollisionFaces()
    {
        int count = _selectedFaces.Count;
        if (EditSelectedCollisionFaces("Delete Collision Face", s => s with { V2 = s.V1, V3 = s.V1, Tile = null }) is not { } action) return;
        ClearCollisionFaceSelection();
        _undoStack.Push(new CompositeEditAction { Actions = new IEditAction[] { action, FaceSelectionStep() }, HandlesSelectionItself = true });
        SyncSelSnapshot();
        _browser.Log($"Deleted {count} collision face(s) (Ctrl+Z to undo). Save Chunk writes it into the level's collision.");
    }

    private bool TryFaceCenter(int tri, out Vector3 world)
    {
        world = default;
        if (!TryGetLevelCollision(out var chunkRoot, out var coll) || tri < 0 || tri >= coll.Triangles.Count) return false;
        if (CollisionMeshNode(chunkRoot) is not { } node) return false;
        var t = coll.Triangles[tri];
        int n = coll.Vectors.Count;
        if (t.Vector1Index >= n || t.Vector2Index >= n || t.Vector3Index >= n) return false;
        var a = coll.Vectors[t.Vector1Index]; var b = coll.Vectors[t.Vector2Index]; var c = coll.Vectors[t.Vector3Index];
        var local = new Vector3(a.X + b.X + c.X, a.Y + b.Y + c.Y, a.Z + b.Z + c.Z) / 3f;
        world = Vector3.Transform(local, node.Transform.World);
        return true;
    }

    private void FocusCollisionFace(int tri)
    {
        if (TryFaceCenter(tri, out var p)) _camera?.FocusOn(p);
    }

    private void DrawCollisionFaceInspector()
    {
        if (!TryGetLevelCollision(out var chunkRoot, out var coll) || _primaryFace < 0 || _primaryFace >= coll.Triangles.Count) return;
        var src = chunkRoot.Get<ChunkSource>()!;
        var types = MeshDecoder.BuildSurfaceTypeLookup(src.Rm2, src.GlobalRm2);

        ImGui.TextUnformatted(_selectedFaces.Count == 1 ? $"Collision Face {_primaryFace}" : $"{_selectedFaces.Count} Collision Faces");
        ImGui.Separator();

        var tri = coll.Triangles[_primaryFace];
        bool mixed = _selectedFaces.Any(i => i < coll.Triangles.Count && coll.Triangles[i].SurfaceIndex != tri.SurfaceIndex);
        string TypeLabel(int s) => types is not null && s >= 0 && s < types.Count
            ? $"[{s}] {MeshDecoder.CollisionTypeName(types[s])}"
            : $"[{s}] (unknown)";

        ImGui.TextUnformatted("Surface Type:");
        ImGui.SetNextItemWidth(-1f);
        if (ImGui.BeginCombo("##facesurf", mixed ? "(mixed)" : TypeLabel(tri.SurfaceIndex)))
        {
            if (types is not null)
                for (int s = 0; s < types.Count; s++)
                {
                    bool current = !mixed && s == tri.SurfaceIndex;
                    if (ImGui.Selectable($"{TypeLabel(s)}##facesurf{s}", current) && !current) SetSelectedFacesSurface(s);
                    if (current) ImGui.SetItemDefaultFocus();
                }
            ImGui.EndCombo();
        }

        if (_selectedFaces.Count == 1)
        {
            int n = coll.Vectors.Count;
            foreach (var vi in new[] { tri.Vector1Index, tri.Vector2Index, tri.Vector3Index })
                if (vi >= 0 && vi < n)
                {
                    var v = coll.Vectors[vi];
                    ImGui.TextDisabled($"  v{vi}: {v.X:0.###}, {v.Y:0.###}, {v.Z:0.###}");
                }
        }

        ImGui.Spacing();
        if (ImGui.Button("Focus##faceFocus")) FocusCollisionFace(_primaryFace);
        ImGui.SameLine();
        if (ImGui.Button(_selectedFaces.Count == 1 ? "Delete Face##faceDel" : "Delete Faces##faceDel")) DeleteSelectedCollisionFaces();
        ImGui.TextDisabled("Shift+click adds faces. Delete removes, Esc deselects.");
    }

    private unsafe void DrawCollisionFaceList(CollisionSurfaceGroup g)
    {
        int reveal = _revealFaceInTree && _primaryFace >= 0 ? Array.BinarySearch(g.Triangles, _primaryFace) : -1;
        var clipper = new ImGuiListClipperPtr(ImGuiNative.ImGuiListClipper_ImGuiListClipper());
        clipper.Begin(g.Triangles.Length);
        if (reveal >= 0) clipper.IncludeItemByIndex(reveal);
        while (clipper.Step())
        {
            for (int i = clipper.DisplayStart; i < clipper.DisplayEnd; i++)
            {
                int tri = g.Triangles[i];
                bool sel = _selectedFaces.Contains(tri);
                var flags = ImGuiTreeNodeFlags.Leaf | ImGuiTreeNodeFlags.NoTreePushOnOpen | ImGuiTreeNodeFlags.SpanAvailWidth;
                if (sel)
                {
                    flags |= ImGuiTreeNodeFlags.Selected;
                    ImGui.PushStyleColor(ImGuiCol.Header, EditorTheme.Selection);
                    ImGui.PushStyleColor(ImGuiCol.HeaderHovered, EditorTheme.SelectionHovered);
                }
                ImGui.PushID(tri);
                ImGui.TreeNodeEx($"Face {tri}", flags);
                ImGui.PopID();
                if (sel) ImGui.PopStyleColor(2);
                if (i == reveal) ImGui.SetScrollHereY(0.5f);
                if (ImGui.IsItemClicked(ImGuiMouseButton.Left))
                    SelectCollisionFace(tri, Input.KeyHeld(Key.ShiftLeft) || Input.KeyHeld(Key.ShiftRight));
                if (ImGui.IsItemHovered() && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left))
                    FocusCollisionFace(tri);
            }
        }
        clipper.End();
        clipper.Destroy();
        if (reveal >= 0) _revealFaceInTree = false;
    }
}
