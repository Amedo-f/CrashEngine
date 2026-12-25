using CrashEngine.Core;
using Silk.NET.OpenGL;
using System.Numerics;

namespace CrashEngine.Renderer;

// Amedo 2026-12-25
public sealed partial class GpuMesh
{
    private const int FlowSide = 32, FlowSoft = 5;
    private const float SameSheet = 0.02f, MostFlow = 3f, UsualAcross = 4f, UsualAlong = 14f;
    private uint _waterFlow;
    private bool _waterFlowSent;
    private Vector2[]? _flowWays;

    public void TakeWaterFlow(Vector2[]? ways) => _flowWays = ways;

    public uint WaterFlow(GL gl, Vector2 scroll)
    {
        if (_waterFlowSent) return _waterFlow;
        _waterFlowSent = true;
        if (_flowWays is null && RaycastVertices is { } own && RaycastIndices is { } corners) _flowWays = FlowOf(own, corners, scroll);
        if (_flowWays is { } ways) SendFlow(gl, ways);
        return _waterFlow;
    }

    public static Vector2[]? FlowOf(Vertex[] verts, uint[] corners, Vector2 scroll)
    {
        if (verts.Length < 3 || scroll == Vector2.Zero) return null;
        var (min, max) = (verts[0].Position, verts[0].Position);
        foreach (ref readonly var v in verts.AsSpan()) (min, max) = (Vector3.Min(min, v.Position), Vector3.Max(max, v.Position));
        var flow = new Vector3[FlowSide * FlowSide];
        var top = new float[flow.Length];
        Array.Fill(top, float.MinValue);
        var cells = new Vector2(FlowSide / MathF.Max(max.X - min.X, 1e-3f), FlowSide / MathF.Max(max.Z - min.Z, 1e-3f));
        for (int i = 0; i + 2 < corners.Length; i += 3) SpreadFlow(flow, top, scroll, verts[corners[i]], verts[corners[i + 1]], verts[corners[i + 2]], min, cells);
        for (int i = 0; i < FlowSoft; i++) flow = Soften(flow, false);
        for (int i = 0; i < FlowSide && Array.Exists(flow, f => f.Z <= 0f); i++) flow = Soften(flow, true);
        return Array.ConvertAll(flow, f => new Vector2(f.X, f.Y) / MathF.Max(f.Z, 1e-3f));
    }

    private Vector2 _foamSpan;

    public void TakeFoamSpan(Vector2 span) => _foamSpan = span;

    public Vector2 FoamSpan()
    {
        if (_foamSpan == Vector2.Zero) _foamSpan = RaycastVertices is { } own && RaycastIndices is { } corners ? SpanOf(own, corners) : new Vector2(UsualAcross, UsualAlong);
        return _foamSpan;
    }

    public static Vector2 SpanOf(Vertex[] verts, uint[] corners)
    {
        var (across, along) = (new List<float>(corners.Length / 3), new List<float>(corners.Length / 3));
        for (int i = 0; i + 2 < corners.Length; i += 3)
        {
            ref readonly var a = ref verts[corners[i]];
            ref readonly var b = ref verts[corners[i + 1]];
            ref readonly var c = ref verts[corners[i + 2]];
            var (e1, e2, d1, d2) = (b.Position - a.Position, c.Position - a.Position, b.UV - a.UV, c.UV - a.UV);
            float turn = d1.X * d2.Y - d2.X * d1.Y;
            if (MathF.Abs(turn) < 1e-9f) continue;
            across.Add(GameMath.Length(e1 * (d2.Y / turn) - e2 * (d1.Y / turn)));
            along.Add(GameMath.Length(e2 * (d1.X / turn) - e1 * (d2.X / turn)));
        }
        if (across.Count == 0) return new Vector2(UsualAcross, UsualAlong);
        across.Sort();
        along.Sort();
        return new Vector2(MathF.Max(across[across.Count / 2], 0.5f), MathF.Max(along[along.Count / 2], 0.5f));
    }

    public static readonly Vector2 ToShore = new(1f, 0f);

    private static void SpreadFlow(Vector3[] flow, float[] top, Vector2 scroll, in Vertex a, in Vertex b, in Vertex c, Vector3 min, Vector2 cells)
    {
        Vector2 At(in Vertex v) => new Vector2(v.Position.X - min.X, v.Position.Z - min.Z);
        var (pa, pb, pc) = (At(a), At(b), At(c));
        var (e1, e2, d1, d2) = (pb - pa, pc - pa, b.UV - a.UV, c.UV - a.UV);
        float turn = d1.X * d2.Y - d2.X * d1.Y, area = e1.X * e2.Y - e1.Y * e2.X;
        if (MathF.Abs(turn) < 1e-9f || MathF.Abs(area) < 1e-6f) return;
        var along = ((e2 * d1.Y - e1 * d2.Y) * scroll.X + (e1 * d2.X - e2 * d1.X) * scroll.Y) / turn;
        float speed = GameMath.Length(along);
        if (speed > MostFlow) along *= MostFlow / speed;
        var (low, high) = (Vector2.Min(pa, Vector2.Min(pb, pc)) * cells, Vector2.Max(pa, Vector2.Max(pb, pc)) * cells);
        for (int y = Math.Max(0, (int)low.Y); y <= Math.Min(FlowSide - 1, (int)high.Y); y++)
            for (int x = Math.Max(0, (int)low.X); x <= Math.Min(FlowSide - 1, (int)high.X); x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f) / cells - pa;
                float u = (p.X * e2.Y - p.Y * e2.X) / area, v = (e1.X * p.Y - e1.Y * p.X) / area;
                if (u < -0.05f || v < -0.05f || u + v > 1.05f) continue;
                int cell = y * FlowSide + x;
                float height = a.Position.Y + (b.Position.Y - a.Position.Y) * u + (c.Position.Y - a.Position.Y) * v;
                if (height < top[cell] - SameSheet) continue;
                if (height > top[cell] + SameSheet) flow[cell] = Vector3.Zero;
                top[cell] = MathF.Max(top[cell], height);
                flow[cell] += new Vector3(along, 1f);
            }
    }

    private static Vector3[] Soften(Vector3[] from, bool emptyOnly)
    {
        var to = new Vector3[from.Length];
        for (int y = 0; y < FlowSide; y++)
            for (int x = 0; x < FlowSide; x++)
            {
                int at = y * FlowSide + x;
                if (from[at].Z > 0f == emptyOnly)
                {
                    to[at] = from[at];
                    continue;
                }
                var sum = Vector3.Zero;
                for (int j = Math.Max(0, y - 1); j <= Math.Min(FlowSide - 1, y + 1); j++)
                    for (int i = Math.Max(0, x - 1); i <= Math.Min(FlowSide - 1, x + 1); i++)
                        if (from[j * FlowSide + i] is { Z: > 0f } near) sum += near / near.Z;
                to[at] = sum;
            }
        return to;
    }

    private unsafe void SendFlow(GL gl, Vector2[] ways)
    {
        _waterFlow = gl.GenTexture();
        GlState.ForgetTextures();
        GlState.Texture(gl, WaterSurface.FlowUnit, _waterFlow);
        fixed (Vector2* p = ways) gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.RG16f, FlowSide, FlowSide, 0, PixelFormat.RG, PixelType.Float, p);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
    }

    private void FreeWaterFlow()
    {
        if (_waterFlow != 0)
        {
            _gl.DeleteTexture(_waterFlow);
            GlState.ForgetTextures();
        }
        _waterFlow = 0;
        _waterFlowSent = false;
    }
}
