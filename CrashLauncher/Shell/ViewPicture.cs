using CrashEngine.Core;
using CrashEngine.Renderer;
using Silk.NET.OpenGL;

namespace CrashLauncher;

// Amedo 2026-12-21
internal sealed class ViewPicture : IDisposable
{
    private readonly GL _gl;
    private uint _fbo, _texture;

    public ViewPicture(GL gl) => _gl = gl;

    public int Width { get; private set; }
    public int Height { get; private set; }
    public nint Texture => (nint)_texture;
    public bool Ready { get; private set; }

    public unsafe void CopyFromScreen((int X, int Y, int W, int H) area)
    {
        var engine = Engine.Instance;
        int x = Math.Max(0, area.X), y = Math.Max(0, area.Y);
        int w = Math.Min(area.W, engine.Width - x), h = Math.Min(area.H, engine.Height - y);
        if (w < 1 || h < 1) return;
        if (_fbo == 0 || w != Width || h != Height)
        {
            Free();
            _texture = _gl.GenTexture();
            _gl.BindTexture(TextureTarget.Texture2D, _texture);
            _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)w, (uint)h, 0, PixelFormat.Rgba, PixelType.UnsignedByte, null);
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
            _gl.BindTexture(TextureTarget.Texture2D, 0);
            GlState.ForgetTextures();
            _fbo = _gl.GenFramebuffer();
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
            _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, _texture, 0);
            Width = w;
            Height = h;
        }
        int sy = engine.Height - y - h;
        _gl.Disable(EnableCap.ScissorTest);
        _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, engine.TargetFramebuffer);
        _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _fbo);
        _gl.BlitFramebuffer(x, sy, x + w, sy + h, 0, 0, w, h, ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, engine.TargetFramebuffer);
        Ready = true;
    }

    private void Free()
    {
        if (_fbo != 0) _gl.DeleteFramebuffer(_fbo);
        if (_texture != 0) _gl.DeleteTexture(_texture);
        _fbo = _texture = 0;
        Ready = false;
        GlState.ForgetTextures();
    }

    public void Dispose() => Free();
}
