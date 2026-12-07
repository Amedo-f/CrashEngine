using CrashEngine.Core;
using CrashEngine.Renderer;
using Silk.NET.OpenGL;

namespace CrashEngine.Importer;

// Amedo 2026-12-01
public sealed class CollisionSurfaceGroup : Component
{
    public int SurfaceIndex { get; init; }
    public int[] Triangles { get; init; } = [];
}

// Amedo 2026-12-01
public sealed class CollisionEdgeRenderer : Component
{
    public GpuMesh? Mesh { get; set; }
    public Material Material { get; } = new()
    {
        Culling     = Material.CullMode.Both,
        DoubleColor = 1f,
        DepthWrite  = false,
        FogEnabled  = false,
        ShaderType  = "StandardUnlit",
        BaseColor   = new System.Numerics.Vector4(0.35f, 0.35f, 0.35f, 1f),
    };

    public bool Overlay { get; init; }

    public override bool IsTranslucent => !Overlay;
    public override bool IsOverlay => Overlay;
    public override int RenderOrder => int.MaxValue - 1;

    public override void OnRender(GL gl)
    {
        if (Mesh is null || !GlCaps.PolygonMode || RenderPipeline.Instance is not { } pipeline) return;
        var sh = pipeline.Shader;
        sh.Set("StartModel", Entity!.Transform.World);
        Material.Apply(gl, sh);
        Material.SetSelectPulse(sh, 1f);
        gl.Enable(EnableCap.PolygonOffsetLine);
        gl.PolygonOffset(-2f, -8f);
        gl.PolygonMode(GLEnum.FrontAndBack, GLEnum.Line);
        Mesh.Draw(gl);
        gl.PolygonMode(GLEnum.FrontAndBack, pipeline.Wireframe ? GLEnum.Line : GLEnum.Fill);
        gl.Disable(EnableCap.PolygonOffsetLine);
        Material.Restore(gl, sh);
    }
}

// Amedo 2026-12-02
public sealed class CollisionFaceHighlight : Component
{
    public const float FillTowardWhite = 0.45f;

    public GpuMesh? Mesh { get; set; }
    public GpuMesh? EdgeMesh { get; set; }
    public float Pulse { get; set; } = 1f;

    public Material Fill { get; } = new()
    {
        Culling     = Material.CullMode.Both,
        DoubleColor = 1f,
        DepthWrite  = false,
        FogEnabled  = false,
        ShaderType  = "StandardUnlit",
    };

    public Material Edges { get; } = new()
    {
        Culling     = Material.CullMode.Both,
        DoubleColor = 1f,
        DepthWrite  = false,
        FogEnabled  = false,
        ShaderType  = "StandardUnlit",
        BaseColor   = new System.Numerics.Vector4(1f, 0.55f, 0.1f, 1f),
    };

    public override bool IsOverlay => true;

    public override void OnRender(GL gl)
    {
        if (Mesh is null || RenderPipeline.Instance is not { } pipeline) return;
        var sh = pipeline.Shader;
        sh.Set("StartModel", Entity!.Transform.World);
        Fill.Apply(gl, sh);
        GlState.PolygonOffset(gl, true);
        gl.PolygonOffset(-3f, -12f);
        Material.SetSelectPulse(sh, Pulse);
        Mesh.Draw(gl);
        GlState.PolygonOffset(gl, false);
        Fill.Restore(gl, sh);
        if (!GlCaps.PolygonMode) return;
        Edges.Apply(gl, sh);
        Material.SetSelectPulse(sh, 1f);
        gl.Enable(EnableCap.PolygonOffsetLine);
        gl.PolygonOffset(-4f, -16f);
        gl.PolygonMode(GLEnum.FrontAndBack, GLEnum.Line);
        (EdgeMesh ?? Mesh).Draw(gl);
        gl.PolygonMode(GLEnum.FrontAndBack, pipeline.Wireframe ? GLEnum.Line : GLEnum.Fill);
        gl.Disable(EnableCap.PolygonOffsetLine);
        Edges.Restore(gl, sh);
    }

    public void SetMeshes(GpuMesh? fill, GpuMesh? edges)
    {
        Mesh?.Dispose();
        EdgeMesh?.Dispose();
        Mesh = fill;
        EdgeMesh = edges;
    }

    public override void OnDestroy() => SetMeshes(null, null);
}

// Amedo 2026-12-01
public static class CollisionViewBuilder
{
    public const string MeshNodeName = "collision_mesh";

    public static Entity? MeshNode(Entity collisionRoot) =>
        collisionRoot.Children.FirstOrDefault(c => c.Name == MeshNodeName);

    public static void Fill(Entity meshNode, IEnumerable<MeshDecoder.CollisionTypeView> views)
    {
        foreach (var old in meshNode.Children.ToList())
        {
            old.Get<MeshRenderer>()?.Mesh?.Dispose();
            meshNode.RemoveChild(old);
        }
        foreach (var v in views)
        {
            var e = new Entity(v.Name);
            e.Add(new MeshRenderer { Mesh = v.Mesh, Material = v.Mat });
            e.Add(new CollisionEdgeRenderer { Mesh = v.Mesh });
            e.Add(new CollisionSurfaceGroup { SurfaceIndex = v.SurfaceIndex, Triangles = v.Triangles });
            meshNode.AddChild(e);
        }
    }
}
