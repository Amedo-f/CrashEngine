using CrashEngine.Core;
using Silk.NET.OpenGL;
using System.Numerics;

namespace CrashEngine.Renderer;

// Amedo 2026-12-24
public enum SurfaceKind { Normal, Water, Foam, Hidden }

// Amedo 2026-12-24
public sealed class WaterLook
{
    public Vector3 Tint { get; set; } = Vector3.One;
    public Vector3 Shallow { get; set; } = new(0f, 0.56f, 0.60f);
    public Vector3 Glint { get; set; } = new(1f, 0.78f, 0.47f);
    public float Clear { get; set; } = 1f;
    public float Sparkle { get; set; } = 1f;
    public float Sun { get; set; }
    public float Height { get; set; } = 1.1f;
    public float Size { get; set; } = 10f;
    public float Speed { get; set; } = 1f;
    public float Direction { get; set; }
    public float Detail { get; set; } = 12f;
    public float Depth { get; set; } = 1.5f; // Amedo 2026-12-25
    public float Bend { get; set; } = 1f;
    public float Mirror { get; set; } = 1f;
}

// Amedo 2026-12-24
public sealed class FoamLook
{
    public Vector3 Color { get; set; } = Vector3.One;
    public float Height { get; set; } = 0.35f;
    public float Reach { get; set; } = 1f;
    public float Amount { get; set; } = 1f;
    public float Speed { get; set; } = 1f;
}

// Amedo 2026-12-24
public static class WaterSurface
{
    private const uint NormalUnit = 10, NetUnit = 11;
    internal const uint FlowUnit = 15;
    private const int MostLines = 1080, DriftTiles = 128;
    private const float PixelsPerPiece = 32f, PixelsFlat = 6f, NearestFlat = 20f, FinestPiece = 0.05f, FinestFoam = 0.3f, SameLevel = 3f, SunHeight = 0.16f, SmallWater = 45f, OpenWater = 100f, CalmWaves = 0.06f, RiverPace = 0.6f, RiverSeconds = 1.6f, AlwaysFlat = 1e-3f, SameWater = 0.6f, SameShore = 6f, FoamTiles = 10f, PondClear = 5f, PondStrip = 14f, UsualStrip = 4f, LacePerMeter = 0.3f;
    private const double FoamSeconds = 7.0, Gravity = 9.8, SwellPace = 0.7, EdgeClock = Math.Tau * 100.0, SetPace = 0.11, RippleMeters = 0.55, NextMeters = 0.8, NetMeters = 0.12, CrossMeters = 0.41;
    private static readonly (float Turn, float Length, float Weight)[] Swells = [(0f, 1.55f, 0.34f), (28f, 1f, 0.27f), (-21f, 0.66f, 0.18f), (52f, 0.43f, 0.12f), (-44f, 0.29f, 0.09f)];

    public static bool InPieces => !GlCaps.Gles;

    private static List<(GpuMesh Mesh, WaterLook Look, Texture2D? Net, Vector3 Min, Vector3 Max, float Open)> _seas = new(), _seasBefore = new();
    private static readonly WaterLook _still = new() { Height = 0f };
    private static int _seasFrame = -1;
    private static Texture2D? _lace;
    private static FoamLook _laceLook = new();

    private sealed class Uniforms(TwinShaderProgram sh)
    {
        public readonly TwinShaderProgram.Slot[] Swells = [.. Enumerable.Range(0, WaterSurface.Swells.Length).Select(i => sh.Uniform($"WaterSwells[{i}]"))];
        public readonly TwinShaderProgram.Slot Shape = sh.Uniform("WaterShape");
        public readonly TwinShaderProgram.Slot Drift = sh.Uniform("WaterDrift");
        public readonly TwinShaderProgram.Slot Detail = sh.Uniform("WaterDetail");
        public readonly TwinShaderProgram.Slot Space = sh.Uniform("WaterSpace");
        public readonly TwinShaderProgram.Slot Tint = sh.Uniform("WaterTint");
        public readonly TwinShaderProgram.Slot Shallow = sh.Uniform("WaterShallow");
        public readonly TwinShaderProgram.Slot Glint = sh.Uniform("WaterGlint");
        public readonly TwinShaderProgram.Slot Sun = sh.Uniform("WaterSun");
        public readonly TwinShaderProgram.Slot Below = sh.Uniform("WaterBelow"); // Amedo 2026-12-25
        public readonly TwinShaderProgram.Slot Lens = sh.Uniform("WaterLens");
        public readonly TwinShaderProgram.Slot FoamBackX = sh.Uniform("FoamBackX");
        public readonly TwinShaderProgram.Slot FoamBackZ = sh.Uniform("FoamBackZ");
        public readonly TwinShaderProgram.Slot FoamSpan = sh.Uniform("FoamSpan");
        public readonly TwinShaderProgram.Slot Edge = sh.Uniform("WaterEdge");
        public readonly TwinShaderProgram.Slot FoamStream = sh.Uniform("FoamStream");
        public readonly TwinShaderProgram.Slot River = sh.Uniform("WaterRiver");
        public readonly TwinShaderProgram.Slot FlowPlace = sh.Uniform("WaterFlowPlace");
        public readonly TwinShaderProgram.Slot FlowTurn = sh.Uniform("WaterFlowTurn");
        public readonly TwinShaderProgram.Slot Foam = sh.Uniform("FoamShape");
        public readonly TwinShaderProgram.Slot FoamColor = sh.Uniform("FoamColor");
        public readonly TwinShaderProgram.Slot Blended = sh.Uniform("twin_material.alpha_blend");
        public readonly TwinShaderProgram.Slot BlendKind = sh.Uniform("twin_material.blend_func");
        public readonly TwinShaderProgram.Slot OwnBlend = sh.Uniform("twin_material.own_blend");
    }

    public static TwinShaderProgram Program(GL gl, string folder, bool foam) => InPieces
        ? new TwinShaderProgram(gl, folder, "Water.vert", "MainPass.frag", foam ? "FOAM_PIECES" : "WATER_PIECES", "Water.tesc", "Water.tese")
        : new TwinShaderProgram(gl, folder, "Water.vert", "MainPass.frag", foam ? "MODERN_FOAM" : "MODERN_WATER");

    public static void Draw(GL gl, TwinShaderProgram sh, GpuMesh mesh, Texture2D? picture, ModernMaps maps, in Matrix4x4 world, in Matrix4x4 waveSpace, float seconds, bool keepsDepth, Vector2 scroll)
    {
        var u = sh.Cached(static s => new Uniforms(s));
        var look = maps.Water;
        var foam = maps.Surface == SurfaceKind.Foam ? maps.Foam : null;
        if (mesh.BindBounds(out var min, out var max)) (min, max) = Box(min, max, world);
        float open;
        if (foam is null)
        {
            open = Open(min, max); // Amedo 2026-12-25
            bool covered = open <= 0f && Covered(mesh, min, max);
            Remember(mesh, look, picture, min, max, open);
            if (covered) return;
            maps.Normal?.Bind(NormalUnit);
            bool clear = ShowBelow(gl, sh, u, look, open, keepsDepth);
            var lace = clear && _lace is { Uploaded: true } ? _lace : null;
            sh.Set(u.Edge, lace is not null ? new Vector4(_laceLook.Color, _laceLook.Amount) : Vector4.Zero);
            uint flow = open <= 0f && scroll != Vector2.Zero ? mesh.WaterFlow(gl, scroll) : 0;
            bool river = flow != 0;
            if (river) PlaceFlow(gl, sh, u, mesh, flow, world * waveSpace);
            sh.Set(u.River, new Vector4(river ? RiverPace : 0f, RiverSeconds, Part(seconds * look.Speed / RiverSeconds), (float)((double)seconds * look.Speed % EdgeClock)));
            (lace ?? picture)?.Bind(NetUnit);
            float sun = look.Sun * MathF.PI / 180f;
            sh.Set(u.Tint, new Vector4(look.Tint, maps.Normal is null ? 0f : maps.NormalStrength));
            sh.Set(u.Glint, new Vector4(look.Glint, look.Sparkle));
            sh.Set(u.Sun, Vector3.Normalize(new Vector3(MathF.Sin(sun), SunHeight, MathF.Cos(sun))));
        }
        else
        {
            (var under, var net, open) = Under(min, max); // Amedo 2026-12-25
            look = under ?? _still;
            net?.Bind(NetUnit);
            (_lace, _laceLook) = (picture, foam);
            bool deep = WaterView.Below(gl);
            var span = mesh.FoamSpan();
            if (deep && open <= 0f && span.X > PondStrip) return;
            sh.Set(u.FoamSpan, new Vector4(UsualStrip / span.X, span.X * LacePerMeter, MathF.Max(MathF.Round(span.Y * LacePerMeter), 1f), deep ? 1f : 0f));
            var turn = world * waveSpace;
            uint shoreward = Matrix4x4.Invert(turn, out var back) && open > 0f ? mesh.WaterFlow(gl, GpuMesh.ToShore) : 0;
            if (shoreward != 0)
            {
                PlaceFlow(gl, sh, u, mesh, shoreward, turn);
                sh.Set(u.FoamBackX, new Vector4(back.M11, back.M31, back.M21 * turn.M42 + back.M41, 1f));
                sh.Set(u.FoamBackZ, new Vector4(back.M13, back.M33, back.M23 * turn.M42 + back.M43, 1f));
            }
            else sh.Set(u.FoamBackX, Vector4.Zero);
            var glass = RenderPipeline.Instance!.Camera.Projection;
            sh.Set(u.Lens, new Vector4(glass.M33, glass.M43, 0.5f * glass.M11, 0.5f * glass.M22));
            sh.Set(u.Foam, new Vector4(Part(seconds * foam.Speed / FoamSeconds), foam.Height * MathF.Max(open, CalmWaves), foam.Reach, foam.Amount));
            sh.Set(u.FoamColor, new Vector4(foam.Color, net is null ? 0f : MathF.Max(open, CalmWaves)));
            sh.Set(u.FoamStream, open <= 0f ? (float)((double)seconds * scroll.Y * RiverPace % FoamTiles) : 0f);
            Cover(gl, sh, u);
        }
        picture?.Bind();
        GlState.ActiveTexture(gl, 0);

        double tile = Math.Max(look.Detail, 0.5), moved = seconds * look.Speed / tile;
        float wind = look.Direction * MathF.PI / 180f;
        float sets = 0f;
        for (int i = 0; i < Swells.Length; i++) sets += Swells[i].Weight * Sets(i, seconds * look.Speed);
        for (int i = 0; i < Swells.Length; i++)
        {
            var (turn, length, weight) = Swells[i];
            weight *= Sets(i, seconds * look.Speed) / sets;
            double size = Math.Tau / (Math.Max(look.Size, 0.5) * length), way = wind + turn * Math.PI / 180.0;
            sh.Set(u.Swells[i], new Vector4((float)(Math.Cos(way) * size), (float)(Math.Sin(way) * size), (float)(-Math.Sqrt(Gravity * size) * SwellPace * look.Speed * seconds % Math.Tau), weight));
        }
        float zoom = Math.Min(Engine.Instance.SceneHeight, MostLines) * 0.5f * (RenderPipeline.Instance?.Camera.Projection.M22 ?? 1f);
        float height = look.Height * MathF.Max(open, CalmWaves); // Amedo 2026-12-25
        sh.Set(u.Shape, new Vector4((float)(1.0 / tile), height, MathF.Cos(wind), MathF.Sin(wind)));
        sh.Set(u.Drift, new Vector4((float)(moved * RippleMeters % DriftTiles), (float)(moved * NextMeters % DriftTiles), Part(moved * NetMeters), (float)(moved * CrossMeters % DriftTiles)));
        sh.Set(u.Detail, new Vector4(zoom / PixelsPerPiece, open <= 0f ? AlwaysFlat : MathF.Max(MathF.Max(height, foam?.Height ?? 0f) * zoom / PixelsFlat, NearestFlat), 0f, foam is null ? look.Size * FinestPiece : FinestFoam));
        sh.Set(u.Space, waveSpace);
        sh.Set(u.Shallow, new Vector4(look.Shallow, look.Clear));
        if (InPieces) mesh.DrawPatches(gl);
        else mesh.Draw(gl);
    }

    // Amedo 2026-12-25
    private static void PlaceFlow(GL gl, TwinShaderProgram sh, Uniforms u, GpuMesh mesh, uint flow, in Matrix4x4 turn)
    {
        GlState.Texture(gl, FlowUnit, flow);
        mesh.BindBounds(out var low, out var high);
        sh.Set(u.FlowPlace, new Vector4(low.X, low.Z, 1f / MathF.Max(high.X - low.X, 1e-3f), 1f / MathF.Max(high.Z - low.Z, 1e-3f)));
        sh.Set(u.FlowTurn, new Vector4(turn.M11, turn.M31, turn.M13, turn.M33));
    }

    // Amedo 2026-12-25
    private static float Open(Vector3 min, Vector3 max) => Math.Clamp((MathF.Min(max.X - min.X, max.Z - min.Z) - SmallWater) / (OpenWater - SmallWater), 0f, 1f);

    // Amedo 2026-12-25
    private static bool ShowBelow(GL gl, TwinShaderProgram sh, Uniforms u, WaterLook look, float open, bool keepsDepth)
    {
        bool clear = look.Depth > 0f && WaterView.Below(gl);
        sh.Set(u.Below, new Vector4(clear ? 1f / (look.Depth * (PondClear + (1f - PondClear) * open)) : 0f, look.Bend, look.Mirror > 0f && WaterView.Sky(gl) ? look.Mirror : 0f, open));
        var lens = RenderPipeline.Instance!.Camera.Projection;
        sh.Set(u.Lens, new Vector4(lens.M33, lens.M43, 0.5f * lens.M11, 0.5f * lens.M22));
        if (clear || look.Depth > 0f && !keepsDepth) Cover(gl, sh, u, clear || keepsDepth);
        sh.Set(u.Foam, new Vector4(0f, 0f, 0f, clear || keepsDepth ? 1f : ThinWater));
        return clear;
    }

    private const float ThinWater = 0.8f;

    private static void Cover(GL gl, TwinShaderProgram sh, Uniforms u, bool keepsDepth = false)
    {
        sh.Set(u.Blended, 1f);
        sh.Set(u.BlendKind, 0);
        sh.Set(u.OwnBlend, 0f);
        GlBlend.Set(gl, true);
        gl.BlendEquation(BlendEquationModeEXT.FuncAdd);
        gl.BlendFuncSeparate(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);
        GlState.DepthMask(gl, keepsDepth);
    }

    // Amedo 2026-12-25
    private static bool Covered(GpuMesh mesh, Vector3 min, Vector3 max)
    {
        var before = _seasFrame == RenderPipeline.Frame ? _seasBefore : _seas;
        bool passed = false;
        foreach (var sea in before)
        {
            if (sea.Open > 0f || MathF.Abs(sea.Max.Y - max.Y) >= SameWater || !Near(sea.Min.X, min.X) || !Near(sea.Max.X, max.X) || !Near(sea.Min.Z, min.Z) || !Near(sea.Max.Z, max.Z)) continue;
            if (sea.Mesh == mesh) passed = true;
            else if (passed) return true;
        }
        return false;
    }

    private static bool Near(float a, float b) => MathF.Abs(a - b) < SameShore;

    private static void Remember(GpuMesh mesh, WaterLook look, Texture2D? net, Vector3 min, Vector3 max, float open)
    {
        int frame = RenderPipeline.Frame;
        if (_seasFrame != frame)
        {
            (_seas, _seasBefore) = (_seasBefore, _seas);
            _seas.Clear();
        }
        _seasFrame = frame;
        _seas.Add((mesh, look, net, min, max, open));
    }

    private static (WaterLook? Look, Texture2D? Net, float Open) Under(Vector3 min, Vector3 max)
    {
        (WaterLook?, Texture2D?, float) found = default;
        float nearest = SameLevel;
        foreach (var sea in _seas)
        {
            float away = MathF.Abs(sea.Max.Y - max.Y);
            if (away >= nearest || sea.Min.X > max.X || sea.Max.X < min.X || sea.Min.Z > max.Z || sea.Max.Z < min.Z) continue;
            (found, nearest) = ((sea.Look, sea.Net, sea.Open), away);
        }
        return found;
    }

    private static (Vector3 Min, Vector3 Max) Box(Vector3 min, Vector3 max, in Matrix4x4 world)
    {
        var (low, high) = (new Vector3(float.MaxValue), new Vector3(float.MinValue));
        for (int i = 0; i < 8; i++)
        {
            var p = Vector3.Transform(new Vector3((i & 1) == 0 ? min.X : max.X, (i & 2) == 0 ? min.Y : max.Y, (i & 4) == 0 ? min.Z : max.Z), world);
            (low, high) = (Vector3.Min(low, p), Vector3.Max(high, p));
        }
        return (low, high);
    }

    private static float Sets(int swell, double seconds) => 1f + 0.45f * (float)Math.Sin(seconds * SetPace * (1.0 + 0.37 * swell) + swell * 2.1);

    private static float Part(double tiles) => (float)(tiles - Math.Floor(tiles));
}
