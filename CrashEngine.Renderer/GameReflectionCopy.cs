using CrashEngine.Core;
using Silk.NET.OpenGL;

namespace CrashEngine.Renderer;

// Amedo 2026-12-01
public static class GameReflectionCopy
{
    public const int Size = 256;

    private static uint _copy, _copyFbo, _full, _fullFbo, _levelFbo;
    private static int _fullW, _fullH, _level = -1;
    private static int _frame = -1;
    private static uint _target;
    private static object? _owner;
    private static bool _failed, _verified;

    static GameReflectionCopy() => Engine.GpuContextStarted += Forget;

    private static void Forget()
    {
        _copy = _copyFbo = _full = _fullFbo = _levelFbo = 0;
        _fullW = _fullH = 0;
        _level = _frame = -1;
        _owner = null;
        _failed = _verified = false;
    }

    public static bool Bind(GL gl, uint unit, Material material)
    {
        if (_failed || !Scene.InScenePass || SunShadowPass.InDepthPass) return false;
        var engine = Engine.Instance;
        int w = engine.SceneWidth, h = engine.SceneHeight;
        if (w < 2 || h < 2) return false;
        uint scene = engine.SceneFramebuffer;
        object owner = material.SourceShader ?? material;
        if (_frame != RenderPipeline.Frame || _target != scene || !ReferenceEquals(_owner, owner) || _fullW != w || _fullH != h)
        {
            if (!Capture(gl, scene, w, h)) return false;
            _frame = RenderPipeline.Frame;
            _target = scene;
            _owner = owner;
        }
        GlState.Texture(gl, unit, _copy);
        return true;
    }

    private static bool Capture(GL gl, uint scene, int w, int h)
    {
        if (!EnsureTargets(gl, w, h)) return false;
        if (!_verified) for (int i = 0; i < 16 && gl.GetError() != GLEnum.NoError; i++) { }
        gl.Disable(EnableCap.ScissorTest);

        gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, scene);
        gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _fullFbo);
        gl.BlitFramebuffer(0, 0, w, h, 0, 0, w, h, ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest);
        if (_level > 0)
        {
            GlState.Texture(gl, 0, _full);
            gl.GenerateMipmap(TextureTarget.Texture2D);
        }
        int lw = Math.Max(1, w >> _level), lh = Math.Max(1, h >> _level);
        gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _level > 0 ? _levelFbo : _fullFbo);
        gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _copyFbo);
        gl.BlitFramebuffer(0, 0, lw, lh, 0, Size, Size, 0, ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Linear);

        gl.BindFramebuffer(FramebufferTarget.Framebuffer, scene);
        GpuStats.Draws += _level > 0 ? 3 : 2;
        GpuStats.ScreenCopies++;
        if (!_verified)
        {
            if (gl.GetError() != GLEnum.NoError) return Fail("screen copy blit unsupported");
            _verified = true;
        }
        return true;
    }

    private static unsafe bool EnsureTargets(GL gl, int w, int h)
    {
        if (_copy == 0)
        {
            _copy = gl.GenTexture();
            gl.BindTexture(TextureTarget.Texture2D, _copy);
            gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, Size, Size, 0, PixelFormat.Rgba, PixelType.UnsignedByte, null);
            Sampling(gl, TextureMinFilter.Linear);
            _copyFbo = gl.GenFramebuffer();
            if (!Attach(gl, _copyFbo, _copy, 0)) return Fail("copy target incomplete");
        }
        if (_full != 0 && _fullW == w && _fullH == h) return true;

        int level = 0;
        while ((w >> (level + 1)) >= Size && (h >> (level + 1)) >= Size) level++;
        if (_full == 0)
        {
            _full = gl.GenTexture();
            _fullFbo = gl.GenFramebuffer();
            _levelFbo = gl.GenFramebuffer();
        }
        gl.BindTexture(TextureTarget.Texture2D, _full);
        gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)w, (uint)h, 0, PixelFormat.Rgba, PixelType.UnsignedByte, null);
        Sampling(gl, level > 0 ? TextureMinFilter.LinearMipmapLinear : TextureMinFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureBaseLevel, 0);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMaxLevel, level);
        if (level > 0) gl.GenerateMipmap(TextureTarget.Texture2D);
        _fullW = w;
        _fullH = h;
        _level = level;
        if (!Attach(gl, _fullFbo, _full, 0)) return Fail("screen target incomplete");
        if (level > 0 && !Attach(gl, _levelFbo, _full, level)) return Fail("level target incomplete");
        return true;
    }

    private static void Sampling(GL gl, TextureMinFilter min)
    {
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)min);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
    }

    private static bool Attach(GL gl, uint fbo, uint texture, int level)
    {
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);
        gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, texture, level);
        bool ok = gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer) == GLEnum.FramebufferComplete;
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, Engine.Instance.SceneFramebuffer);
        GlState.ForgetTextures();
        return ok;
    }

    private static bool Fail(string why)
    {
        _failed = true;
        Console.WriteLine($"[GameReflectionCopy] {why}, reflective surfaces keep their own texture");
        return false;
    }
}
