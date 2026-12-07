using CrashEngine.Core;
using CrashEngine.Importer;
using SurfaceType = Twinsanity.TwinsanityInterchange.Enumerations.Enums.SurfaceType;
using PS2AnyTwinsanityRM2 = Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2AnyTwinsanityRM2;

namespace CrashLauncher;

// Amedo 2026-12-01
public sealed partial class GameScene : Scene
{
    private const float GeneratedCollisionAlpha = 0.6f;

    private readonly HashSet<Entity> _selectionChain = new();
    private PS2AnyTwinsanityRM2? _surfaceLookupRm2;
    private List<SurfaceType>? _surfaceLookup;

    private void UpdateCollisionShapeDisplay()
    {
        _selectionChain.Clear();
        foreach (var sel in _selectedSet)
            for (var p = sel; p is not null; p = p.Parent)
                if (!_selectionChain.Add(p)) break;

        foreach (var cube in _cubes)
        {
            var ent = cube.Ent;
            var marker = ent.Get<CollisionShapeMarker>();
            if (marker is null) continue;

            bool shown = _showCollision || _selectionChain.Contains(ent)
                         || (ent.Parent is { } parent && _selectionChain.Contains(parent));
            var fill = cube.Renderer;
            fill.Enabled = shown;

            if (marker is not GeneratedCollisionMarker) continue;

            var edges = ent.Get<CollisionEdgeRenderer>() ?? ent.Add(new CollisionEdgeRenderer { Overlay = true });
            edges.Mesh = fill.Mesh;
            edges.Enabled = shown;
            if (shown) fill.Color = GeneratedCollisionColor(ent, marker.SurfaceIndex);
        }
    }

    private System.Numerics.Vector4 GeneratedCollisionColor(Entity ent, int surfaceIndex)
    {
        var types = SurfaceLookupFor(ent);
        var type = types is not null && surfaceIndex >= 0 && surfaceIndex < types.Count
            ? types[surfaceIndex]
            : SurfaceType.SURF_DEFAULT;
        var c = MeshDecoder.SurfaceDebugColor(type);
        return c with { W = GeneratedCollisionAlpha };
    }

    private List<SurfaceType>? SurfaceLookupFor(Entity ent)
    {
        Entity? root = ent;
        while (root is not null && !root.Has<ChunkSource>()) root = root.Parent;
        var src = root?.Get<ChunkSource>();
        if (src?.Rm2 is null) return null;
        if (!ReferenceEquals(src.Rm2, _surfaceLookupRm2))
        {
            _surfaceLookupRm2 = src.Rm2;
            _surfaceLookup = MeshDecoder.BuildSurfaceTypeLookup(src.Rm2, src.GlobalRm2);
        }
        return _surfaceLookup;
    }
}
