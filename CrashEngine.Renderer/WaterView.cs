using CrashEngine.Core;
using Silk.NET.OpenGL;
using System.Numerics;

namespace CrashEngine.Renderer;

// Amedo 2026-12-25
public static class WaterView
{
    private const uint SceneUnit = 12, DepthUnit = 13, SkyUnit = 14;
    private const int SkySize = 64, SkyRest = 120, NewSkyRest = 8;
    private static readonly (Vector3 To, Vector3 Up)[] Sides = [(Vector3.UnitX, -Vector3.UnitY), (-Vector3.UnitX, -Vector3.UnitY), (Vector3.UnitY, Vector3.UnitZ), (-Vector3.UnitY, -Vector3.UnitZ), (Vector3.UnitZ, -Vector3.UnitY), (-Vector3.UnitZ, -Vector3.UnitY)];

    private static uint _color, _depth, _fbo, _target, _sky, _skyFbo;
    private static int _w, _h, _frame = -1, _skyFrame = -SkyRest;
    private static bool _failed, _skyAsked, _skyReady;
    private static (object? Draws, int Count, Matrix4x4 Turn) _skyKey;

    static WaterView() => Engine.GpuContextStarted += Forget;

    private static void Forget()
    {
        _color = _depth = _fbo = _target = _sky = _skyFbo = 0;
        _w = _h = 0;
        _frame = -1;
        _skyFrame = -SkyRest;
        _failed = _skyReady = false;
        _skyKey = default;
    }

    public static bool Below(GL gl)
    {
        if (_failed || GlCaps.Gles || !Scene.InScenePass || SunShadowPass.InDepthPass) return false;
        var engine = Engine.Instance;
        int w = engine.SceneWidth, h = engine.SceneHeight;
        if (w < 2 || h < 2) return false;
        if (_frame != RenderPipeline.Frame || _target != engine.SceneFramebuffer || _w != w || _h != h)
        {
            if (!Copy(gl, engine.SceneFramebuffer, w, h)) return false;
            (_frame, _target) = (RenderPipeline.Frame, engine.SceneFramebuffer);
        }
        GlState.Texture(gl, SceneUnit, _color);
        GlState.Texture(gl, DepthUnit, _depth);
        return true;
    }

    private static bool Copy(GL gl, uint scene, int w, int h)
    {
        bool first = _w != w || _h != h;
        if (first)
        {
            for (int i = 0; i < 16 && gl.GetError() != GLEnum.NoError; i++) { }
            Make(gl, w, h);
        }
        gl.Disable(EnableCap.ScissorTest);
        gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, scene);
        gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _fbo);
        gl.BlitFramebuffer(0, 0, w, h, 0, 0, w, h, ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit, BlitFramebufferFilter.Nearest);
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, scene);
        GpuStats.ScreenCopies++;
        if (first && gl.GetError() != GLEnum.NoError)
        {
            _failed = true;
            Console.WriteLine("[WaterView] the picture below the water cannot be read here, water stays solid");
        }
        return !_failed;
    }

    private static unsafe void Make(GL gl, int w, int h)
    {
        if (_fbo == 0) (_fbo, _color, _depth) = (gl.GenFramebuffer(), gl.GenTexture(), gl.GenTexture());
        GlState.ForgetTextures();
        GlState.Texture(gl, SceneUnit, _color);
        gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)w, (uint)h, 0, PixelFormat.Rgba, PixelType.UnsignedByte, null);
        Sampling(gl, TextureTarget.Texture2D, TextureMinFilter.Linear, TextureMagFilter.Linear);
        GlState.Texture(gl, DepthUnit, _depth);
        gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Depth24Stencil8, (uint)w, (uint)h, 0, PixelFormat.DepthStencil, PixelType.UnsignedInt248, null);
        Sampling(gl, TextureTarget.Texture2D, TextureMinFilter.Nearest, TextureMagFilter.Nearest);
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, _color, 0);
        gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthStencilAttachment, TextureTarget.Texture2D, _depth, 0);
        (_w, _h) = (w, h);
    }

    private static void Sampling(GL gl, TextureTarget target, TextureMinFilter min, TextureMagFilter mag)
    {
        gl.TexParameter(target, TextureParameterName.TextureMinFilter, (int)min);
        gl.TexParameter(target, TextureParameterName.TextureMagFilter, (int)mag);
        gl.TexParameter(target, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(target, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(target, TextureParameterName.TextureWrapR, (int)TextureWrapMode.ClampToEdge);
    }

    public static bool Sky(GL gl)
    {
        _skyAsked = true;
        if (!_skyReady) return false;
        GlState.ActiveTexture(gl, SkyUnit);
        gl.BindTexture(TextureTarget.TextureCubeMap, _sky);
        return true;
    }

    public static unsafe void RefreshSky(GL gl, object draws, int count, in Matrix4x4 turn, Action<Matrix4x4, Matrix4x4> draw, Vector3 eye)
    {
        if (count == 0 || !GraphicsSettings.Current.ModernMaterials || _skyKey == (draws, count, turn)) return;
        bool turned = _skyKey.Draws == draws && _skyKey.Count == count;
        if (turned && !_skyAsked || RenderPipeline.Frame - _skyFrame < (turned ? SkyRest : NewSkyRest)) return;
        _skyAsked = false;
        (_skyFrame, _skyKey) = (RenderPipeline.Frame, (draws, count, turn));
        if (_sky == 0)
        {
            (_sky, _skyFbo) = (gl.GenTexture(), gl.GenFramebuffer());
            GlState.ActiveTexture(gl, SkyUnit);
            gl.BindTexture(TextureTarget.TextureCubeMap, _sky);
            for (int i = 0; i < Sides.Length; i++) gl.TexImage2D(TextureTarget.TextureCubeMapPositiveX + i, 0, InternalFormat.Rgba8, SkySize, SkySize, 0, PixelFormat.Rgba, PixelType.UnsignedByte, null);
            Sampling(gl, TextureTarget.TextureCubeMap, TextureMinFilter.LinearMipmapLinear, TextureMagFilter.Linear);
        }
        var engine = Engine.Instance;
        var lens = Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 2f, 1f, 0.1f, 1e5f);
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, _skyFbo);
        gl.Viewport(0, 0, SkySize, SkySize);
        for (int i = 0; i < Sides.Length; i++)
        {
            gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.TextureCubeMapPositiveX + i, _sky, 0);
            gl.Clear(ClearBufferMask.ColorBufferBit);
            draw(Matrix4x4.CreateLookAt(eye, eye + Sides[i].To, Sides[i].Up), lens);
        }
        GlState.ActiveTexture(gl, SkyUnit);
        gl.BindTexture(TextureTarget.TextureCubeMap, _sky);
        gl.GenerateMipmap(TextureTarget.TextureCubeMap);
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, engine.SceneFramebuffer);
        gl.Viewport(0, 0, (uint)engine.SceneWidth, (uint)engine.SceneHeight);
        SceneTarget.Instance?.ResumeAfterOffscreen(gl);
        _skyReady = true;
    }
}
