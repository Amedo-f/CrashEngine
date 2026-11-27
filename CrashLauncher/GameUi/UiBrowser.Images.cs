using CrashEngine.Core;
using CrashEngine.Importer;
using CrashEngine.Renderer;
using ImGuiNET;
using System.Numerics;
using Twinsanity.TwinsanityInterchange.Interfaces;
using PS2PSM = Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2PSM;
using PS2PSF = Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2PSF;
using PS2PTC = Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2PTC;

namespace CrashLauncher;

public sealed partial class GameScene
{
    private enum UiAssetKind { Psm, TiledPicture, Ptc, Psf }

    private readonly Dictionary<string, List<Texture2D>?> _uiTextureCache = new();
    private Texture2D? _uiZoomTex;
    private bool       _uiZoomFlip180;
    private bool       _uiZoomFlipV;

    private void DrawUiAssets(IReadOnlyList<string> paths, UiAssetKind kind = UiAssetKind.Psm, bool flip180 = false, bool flipV = false)
    {
        foreach (var path in paths)
        {
            ImGui.Text(System.IO.Path.GetFileName(path));
            var textures = GetOrDecodeUiAsset(path, kind);
            if (textures is null) { ImGui.TextDisabled("  (failed to decode — see Output log)"); continue; }
            DrawUiTextureGrid(textures, flip180, flipV, kind == UiAssetKind.TiledPicture ? MathF.Min(ImGui.GetContentRegionAvail().X, 512f) : 150f);
            ImGui.Separator();
        }
    }

    private List<Texture2D>? GetOrDecodeUiAsset(string path, UiAssetKind kind)
    {
        var cacheKey = $"{kind}:{path}";
        if (_uiTextureCache.TryGetValue(cacheKey, out var cached)) return cached;
        try
        {
            using var pkg = PackageReader.Open(_extractedRoot);
            pkg.ShadowDir = SavedChunksDir; // Amedo 2026-09-24
            using var stream = pkg.OpenByPath(path);
            if (stream is null)
            {
                _browser.Log($"UI Browser: '{path}' not found in the disc archive.");
                _uiTextureCache[cacheKey] = null;
                return null;
            }
            using var reader = new BinaryReader(stream);
            var gl = Engine.Instance.GL;
            int length = (int)stream.Length;

            List<Texture2D> textures = kind switch
            {
                UiAssetKind.Psf          => MeshDecoder.DecodePsf(gl, ReadUiAsset(new PS2PSF(), reader, length)),
                UiAssetKind.Ptc          => MeshDecoder.DecodeUiTexture(gl, ReadUiAsset(new PS2PTC(), reader, length)) is { } tex
                                                ? new List<Texture2D> { tex } : new List<Texture2D>(),
                UiAssetKind.TiledPicture => DecodeUiTiledPicture(gl, ReadUiAsset(new PS2PSM(), reader, length)),
                _                        => MeshDecoder.DecodePsm(gl, ReadUiAsset(new PS2PSM(), reader, length)),
            };
            _uiTextureCache[cacheKey] = textures;
            return textures;
        }
        catch (Exception ex)
        {
            _browser.Log($"UI Browser: failed to decode '{path}': {ex.Message}");
            _uiTextureCache[cacheKey] = null;
            return null;
        }
    }

    private static T ReadUiAsset<T>(T asset, BinaryReader reader, int length) where T : ITwinSerializable
    {
        asset.Read(reader, length);
        return asset;
    }

    private static List<Texture2D> DecodeUiTiledPicture(Silk.NET.OpenGL.GL gl, PS2PSM psm) =>
        MeshDecoder.DecodeTiledPicture(gl, psm) is { } picture ? new List<Texture2D> { picture } : MeshDecoder.DecodePsm(gl, psm);

    private string SaveProjectPsm(string gamePath, PS2PSM psm)
    {
        var dest = GamePaths.OnDisk(SavedChunksDir, gamePath);
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(dest)!);
        using (var fs = System.IO.File.Create(dest))
        using (var bw = new BinaryWriter(fs))
            psm.Write(bw);
        ForgetUiTextures(gamePath);
        return dest;
    }

    private void ForgetUiTextures(string gamePath)
    {
        foreach (var key in _uiTextureCache.Keys.Where(k => k.EndsWith(gamePath, StringComparison.OrdinalIgnoreCase)).ToList())
            _uiTextureCache.Remove(key);
    }

    private static (Vector2 Uv0, Vector2 Uv1) UiImageUv(bool flip180, bool flipV) =>
        flip180 ? (new Vector2(1f, 1f), new Vector2(0f, 0f))
        : flipV ? (new Vector2(0f, 1f), new Vector2(1f, 0f))
        : (Vector2.Zero, Vector2.One);

    private void DrawUiTextureGrid(List<Texture2D> textures, bool flip180, bool flipV, float cell)
    {
        if (textures.Count == 0) { ImGui.TextDisabled("  (no decodable textures)"); return; }

        float avail  = ImGui.GetContentRegionAvail().X;
        int   perRow = Math.Max(1, (int)(avail / (cell + 12f)));
        var (uv0, uv1) = UiImageUv(flip180, flipV);

        for (int i = 0; i < textures.Count; i++)
        {
            var tex     = textures[i];
            float aspect = tex.Height > 0 ? (float)tex.Width / tex.Height : 1f;
            float th     = MathF.Min(cell / MathF.Max(aspect, 0.01f), cell);
            float tw     = th * aspect;

            ImGui.BeginGroup();
            ImGui.Image((nint)tex.GlId, new Vector2(tw, th), uv0, uv1);
            if (ImGui.IsItemHovered() && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left))
            {
                _uiZoomTex = tex;
                _uiZoomFlip180 = flip180;
                _uiZoomFlipV = flipV;
            }
            ImGui.TextDisabled($"{tex.Width}x{tex.Height}");
            ImGui.EndGroup();

            if ((i + 1) % perRow != 0 && i != textures.Count - 1) ImGui.SameLine();
        }
    }

    private void DrawUiZoomOverlay()
    {
        if (_uiZoomTex is null) return;
        var tex = _uiZoomTex;

        var vp = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(vp.Pos);
        ImGui.SetNextWindowSize(vp.Size);
        ImGui.SetNextWindowBgAlpha(0.92f);
        var flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings
                  | ImGuiWindowFlags.NoDocking | ImGuiWindowFlags.NoNav;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 0f);
        ImGui.Begin("##uiZoomOverlay", flags);

        ImGui.Text($"{tex.Width}x{tex.Height}  —  double-click, click the background, or press Esc to close");

        var avail  = ImGui.GetContentRegionAvail();
        float aspect = tex.Height > 0 ? (float)tex.Width / tex.Height : 1f;
        float dh = avail.Y;
        float dw = dh * aspect;
        if (dw > avail.X) { dw = avail.X; dh = dw / aspect; }

        var cursor = ImGui.GetCursorPos();
        ImGui.SetCursorPos(new Vector2(cursor.X + MathF.Max(0f, (avail.X - dw) * 0.5f), cursor.Y));
        var (uv0, uv1) = UiImageUv(_uiZoomFlip180, _uiZoomFlipV);
        ImGui.Image((nint)tex.GlId, new Vector2(dw, dh), uv0, uv1);
        bool clickedImage = ImGui.IsItemHovered() && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left);

        bool clickedBackground = ImGui.IsWindowHovered() && !ImGui.IsItemHovered() &&
                                  ImGui.IsMouseClicked(ImGuiMouseButton.Left);

        if (clickedImage || clickedBackground || ImGui.IsKeyPressed(ImGuiKey.Escape))
            _uiZoomTex = null;

        ImGui.End();
        ImGui.PopStyleVar();
    }
}
