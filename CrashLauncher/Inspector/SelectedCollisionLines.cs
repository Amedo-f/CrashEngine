using CrashEngine.Core;
using CrashEngine.Renderer;
using Silk.NET.OpenGL;
using System.Numerics;

namespace CrashLauncher;

// Amedo 2026-12-21
internal sealed class SelectedCollisionLines : Component
{
    private const float HiddenAlpha = 0.22f;
    private readonly Material _mat = new() { Unlit = true, Culling = Material.CullMode.Both, AlphaBlend = true, DepthWrite = false, FogEnabled = false };
    private readonly List<GpuMesh.Vertex> _verts = new();
    private GpuMesh.Vertex[] _upload = [];
    private GpuMesh? _mesh;

    public Action<List<GpuMesh.Vertex>>? Fill { get; set; }

    public override bool IsTranslucent => true;

    public override void OnRender(GL gl)
    {
        if (RenderPipeline.Instance is not { } pipeline || Fill is null) return;
        _verts.Clear();
        Fill(_verts);
        if (_verts.Count == 0) return;
        if (_verts.Count > _upload.Length)
        {
            _upload = new GpuMesh.Vertex[Math.Max(_verts.Count, _upload.Length * 2)];
            _mesh?.Dispose();
            _mesh = new GpuMesh(gl, _upload, PrimitiveType.Lines);
        }
        _verts.CopyTo(_upload);
        Array.Clear(_upload, _verts.Count, _upload.Length - _verts.Count);
        _mesh!.UpdateVertices(gl, _upload);

        var sh = pipeline.Shader;
        sh.Set("StartModel", Matrix4x4.Identity);
        _mat.BaseColor = new Vector4(1f, 1f, 1f, HiddenAlpha);
        _mat.Apply(gl, sh);
        GlState.DepthFunc(gl, DepthFunction.Greater);
        _mesh.Draw(gl);
        _mat.Restore(gl, sh);
        _mat.BaseColor = Vector4.One;
        _mat.Apply(gl, sh);
        _mesh.Draw(gl);
        _mat.Restore(gl, sh);
    }

    public override void OnDestroy()
    {
        _mesh?.Dispose();
        _mesh = null;
    }
}
