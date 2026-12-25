using Silk.NET.OpenGL;

namespace CrashEngine.Renderer;

// Amedo 2026-12-24
public sealed partial class GpuMesh
{
    private FurUps? _furUps;
    private int _furPart;
    private uint _furBuffer;

    public void TakeFurUps(FurUps? ups, int part) => (_furUps, _furPart) = (ups, part);

    internal unsafe int BindFurUps(GL gl, uint binding)
    {
        if (_furBuffer == 0)
        {
            if (_furUps is null && RaycastVertices is { } own && RaycastIndices is { } indices) TakeFurUps(FurUps.For([own], [indices], true), 0);
            if (_furUps?.Of(_furPart) is not { } ups || ups.Length != VertexCount) return -1;
            _furBuffer = GlNames.Buffer(gl);
            gl.BindBuffer(BufferTargetARB.ShaderStorageBuffer, _furBuffer);
            fixed (uint* p = ups)
                gl.BufferData(BufferTargetARB.ShaderStorageBuffer, (nuint)(ups.Length * sizeof(uint)), p, BufferUsageARB.StaticDraw);
            gl.BindBuffer(BufferTargetARB.ShaderStorageBuffer, 0);
        }
        gl.BindBufferBase(BufferTargetARB.ShaderStorageBuffer, binding, _furBuffer);
        return _page is null ? 0 : _baseVertex;
    }

    private void FreeFurUps()
    {
        if (_furBuffer != 0) _gl.DeleteBuffer(_furBuffer);
        _furBuffer = 0;
    }
}
