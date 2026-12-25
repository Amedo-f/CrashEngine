using CrashEngine.Core;
using Silk.NET.OpenGL;
using System.Numerics;

namespace CrashEngine.Renderer;

// Amedo 2026-12-24
public static class FurShells
{
    public const int MaxLayers = 32;
    private const uint MapUnit = 15, StrandUnit = 16, UpsBinding = 5;
    private const int TileSize = 512, HairsAcross = 84, TuftsAcross = 28, TileSeed = 5;
    private const float HairReach = 0.82f, HairTaper = 1.25f, HairShortest = 0.7f, HairInGap = 0.3f, Jitter = 0.84f;
    private const float TuftReach = 0.85f, TuftTaper = 1.1f, TuftShortest = 0.6f;
    private const float PixelsPerLayer = 1f, PixelsGone = 1f, PixelsFull = 3f;

    public static bool Supported { get; } = !OperatingSystem.IsAndroid() && !OperatingSystem.IsIOS();

    private static Texture2D? _strands;

    static FurShells() => Engine.GpuContextStarted += static () => _strands = null;

    private sealed class Uniforms(TwinShaderProgram sh)
    {
        public readonly TwinShaderProgram.Slot Shell = sh.Uniform("FurShell");
        public readonly TwinShaderProgram.Slot Lean = sh.Uniform("FurLean");
        public readonly TwinShaderProgram.Slot First = sh.Uniform("FurFirst");
    }

    public static float Layers(GL gl, ModernMaps maps, in Matrix4x4 world, out float shown)
    {
        shown = 0f;
        if (!Supported || maps.Fur is null || maps.FurLayers <= 0 || maps.FurLength <= 0f) return 0;
        float pixels = LengthInPixels(maps.FurLength, world);
        shown = Ease(Math.Clamp((pixels - PixelsGone) / (PixelsFull - PixelsGone), 0f, 1f));
        if (shown <= 0f || !Ready(gl, maps.Fur)) return 0;
        return Math.Clamp(pixels / PixelsPerLayer, 1f, Math.Min(maps.FurLayers, MaxLayers));
    }

    private static bool Ready(GL gl, Texture2D fur)
    {
        if (_strands is null)
            using (GpuOwner.Shared()) _strands = new Texture2D(gl, Strands(), TileSize, TileSize, TileSize, TileSize, true);
        return _strands.GlId != 0 && fur.GlId != 0;
    }

    private static float LengthInPixels(float length, in Matrix4x4 world)
    {
        if (!RenderPipeline.ViewProjectionValid) return float.MaxValue;
        var m = RenderPipeline.ViewProjection;
        float depth = world.M41 * m.M14 + world.M42 * m.M24 + world.M43 * m.M34 + m.M44;
        float zoom = GameMath.Length(new Vector3(m.M12, m.M22, m.M32));
        float size = MathF.Max(GameMath.Length(new Vector3(world.M11, world.M12, world.M13)),
                     MathF.Max(GameMath.Length(new Vector3(world.M21, world.M22, world.M23)), GameMath.Length(new Vector3(world.M31, world.M32, world.M33))));
        return length * size * zoom * Engine.Instance.SceneHeight * 0.5f / MathF.Max(depth, 0.1f);
    }

    public static void DrawDepth(GL gl, TwinShaderProgram sh, GpuMesh mesh, ModernMaps maps, float layers, float shown)
    {
        gl.ColorMask(false, false, false, false);
        GlState.DepthMask(gl, true);
        DrawShells(gl, sh, mesh, maps, layers, shown);
        gl.ColorMask(true, true, true, true);
    }

    public static void Draw(GL gl, TwinShaderProgram sh, GpuMesh mesh, ModernMaps maps, float layers, float shown)
    {
        sh.Set(sh.Cached(static s => new Uniforms(s)).Shell, new Vector4(0f, 0f, maps.FurDensity, shown));
        Bind(gl, maps);
        mesh.Draw(gl);
        GlState.DepthMask(gl, false);
        GlState.DepthFunc(gl, DepthFunction.Equal);
        DrawShells(gl, sh, mesh, maps, layers, shown);
    }

    private static void DrawShells(GL gl, TwinShaderProgram sh, GpuMesh mesh, ModernMaps maps, float layers, float shown)
    {
        Bind(gl, maps);
        var u = sh.Cached(static s => new Uniforms(s));
        sh.Set(u.Lean, maps.FurLean);
        sh.Set(u.First, mesh.BindFurUps(gl, UpsBinding));
        sh.Set(u.Shell, new Vector4(layers, maps.FurLength * shown, maps.FurDensity, shown));
        mesh.DrawInstanced(gl, (int)MathF.Ceiling(layers));
    }

    private static void Bind(GL gl, ModernMaps maps)
    {
        _strands!.Bind(StrandUnit);
        maps.Fur!.Bind(MapUnit);
        GlState.ActiveTexture(gl, 0);
    }

    private static byte[] Strands()
    {
        var random = new Random(TileSeed);
        float[] tuft = new float[TileSize * TileSize], height = new float[TileSize * TileSize];
        byte[] tuftTint = new byte[TileSize * TileSize], tint = new byte[TileSize * TileSize];
        Cones(random, TuftsAcross, TuftReach, TuftTaper, static (_, r) => TuftShortest + (1f - TuftShortest) * r, tuft, tuftTint);
        Cones(random, HairsAcross, HairReach, HairTaper, (at, r) => (HairInGap + (1f - HairInGap) * tuft[at]) * (HairShortest + (1f - HairShortest) * r), height, tint);
        float top = height.Max();
        var rgba = new byte[TileSize * TileSize * 4];
        for (int i = 0; i < height.Length; i++)
        {
            float tall = height[i] / top;
            (rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]) = ((byte)(tall * 255f + 0.5f), (byte)((tint[i] + tuftTint[i]) / 2), (byte)(tall * tall * 255f + 0.5f), 255);
        }
        return rgba;
    }

    private static void Cones(Random random, int across, float reachInCells, float taper, Func<int, float, float> tallest, float[] height, byte[] tint)
    {
        float cell = (float)TileSize / across, reach = cell * reachInCells;
        int around = (int)MathF.Ceiling(reach) + 1;
        for (int i = 0; i < across; i++)
            for (int j = 0; j < across; j++)
            {
                float x = (j + 0.5f + (random.NextSingle() - 0.5f) * Jitter) * cell, y = (i + 0.5f + (random.NextSingle() - 0.5f) * Jitter) * cell;
                float tall = tallest(Wrap((int)y) * TileSize + Wrap((int)x), random.NextSingle());
                byte shade = (byte)random.Next(256);
                for (int v = (int)y - around; v <= (int)y + around; v++)
                    for (int h = (int)x - around; h <= (int)x + around; h++)
                    {
                        float dx = h + 0.5f - x, dy = v + 0.5f - y, away = MathF.Sqrt(dx * dx + dy * dy) / reach;
                        if (away >= 1f) continue;
                        float here = tall * (1f - MathF.Pow(away, taper));
                        int at = Wrap(v) * TileSize + Wrap(h);
                        if (here <= height[at]) continue;
                        height[at] = here;
                        tint[at] = shade;
                    }
            }
    }

    private static float Ease(float t) => t * t * (3f - 2f * t);

    private static int Wrap(int i) => (i % TileSize + TileSize) % TileSize;
}
