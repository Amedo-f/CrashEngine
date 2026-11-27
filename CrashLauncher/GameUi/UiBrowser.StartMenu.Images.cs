using System.Numerics;
using CrashEngine.Core;
using CrashEngine.Importer;
using CrashEngine.Runtime.Screen;
using CrashEngine.Runtime.Screen.Oleg;
using ImGuiNET;
using StbImageSharp;
using StbImageWriteSharp;
using PS2PSM = Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2PSM;
using PS2AnyTexture = Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.Graphics.PS2AnyTexture;
using TwinColor = Twinsanity.TwinsanityInterchange.Common.Color;

namespace CrashLauncher;

public sealed partial class GameScene
{
    private const int TiledPictureIndex = -1;

    private sealed record UiMenuImageSource(string Path, int Index, string Name);

    private readonly record struct UiImageOrientation(bool UAxisX, bool UPositive, bool VPositive)
    {
        public static readonly UiImageOrientation Upright = new(true, true, true);
    }

    private readonly record struct UiImagePart(int Ptc, GameFont.Page Page, UiImageOrientation Orientation, Vector2 Origin, Vector2 Scale);

    private (string Path, int Index)? _menuReselectImage;

    private UiMenuImageSource? UiMenuImageSourceOf(UiMenuElement element)
    {
        if (_menuOleg is not { } oleg || _menuScreen is not { } screen || element.Image is not { } image) return null;
        string language = oleg.LanguageName_309758;
        if (element.Widget is TiledPicture && UiMenuPicturePath(oleg, UiMenuShownPicture(oleg)) is { } picture)
            return new UiMenuImageSource(picture, TiledPictureIndex, Path.GetFileNameWithoutExtension(picture));
        if (SameImage(oleg.Sprites_B4C[1].Material_00, image))
            return new UiMenuImageSource($@"Language\Titles\{language}\Crash.psm", 0, "Logo");
        if (SameImage(oleg.Sprites_B4C[2].Material_00, image) && (int)((oleg.Picture_318 >> 9) & 0xFF) is var level && level < UiMenuLevelPictures.Length)
            return new UiMenuImageSource($@"Language\Titles\{language}\{UiMenuLevelPictures[level]}.psm", 0, UiMenuLevelPictures[level]);
        if (screen.Icons is { } icons)
            for (int slot = GameScreen.FirstIconSlot; slot < icons.Length; slot++)
                if (SameImage(icons[slot], image))
                    return new UiMenuImageSource(GameScreen.IconsPath, slot - GameScreen.FirstIconSlot, $"Icon {slot - GameScreen.FirstIconSlot}");
        return null;
    }

    private static bool SameImage(GameFont.Page? candidate, GameFont.Page image) => candidate is { } page && ReferenceEquals(page.Rgba, image.Rgba);

    private static List<UiImagePart> UiImageParts(UiMenuElement element, UiMenuImageSource source, GameFont.Page image)
    {
        if (source.Index != TiledPictureIndex)
            return [new UiImagePart(source.Index, image, element.Sprite is { } sprite ? UiImageOrientationOf(sprite) : UiImageOrientation.Upright, Vector2.Zero, Vector2.One)];
        var scale = new Vector2(1f / TiledPicture.Columns, 1f / TiledPicture.Rows);
        var parts = new List<UiImagePart>(element.Sprites.Count);
        for (int tile = 0; tile < element.Sprites.Count && tile < TiledPicture.Columns * TiledPicture.Rows; tile++)
            if (element.Sprites[tile].Image is { } page)
                parts.Add(new UiImagePart(tile, page, UiImageOrientationOf(element.Sprites[tile]),
                    new Vector2(tile % TiledPicture.Columns, tile / TiledPicture.Columns) * scale, scale));
        return parts;
    }

    private void DrawUiMenuImageEditor(UiMenuElement element, GameFont.Page image)
    {
        var source = UiMenuImageSourceOf(element);
        bool tiled = source?.Index == TiledPictureIndex;
        ImGui.TextDisabled(tiled ? $"Picture of {TiledPicture.Columns}x{TiledPicture.Rows} tiles, {image.Width}x{image.Height} each" : $"Image {image.Width}x{image.Height}");
        if (source is null) { ImGui.TextDisabled("This image can't be replaced here yet."); return; }
        var parts = UiImageParts(element, source, image);
        ImGui.PushTextWrapPos(0f);
        ImGui.TextDisabled(source.Path == GameScreen.IconsPath ? $"{source.Path}, picture {source.Index}" : source.Path);
        ImGui.PopTextWrapPos();
        if (ImGui.Button("Replace...##menuimagereplace"))
            ShowOpenFileDialog("Replace image", "Images\0*.png;*.jpg;*.jpeg;*.bmp;*.tga\0All Files\0*.*\0\0",
                picked => { if (picked is not null) ReplaceUiMenuImage(source, parts, picked); });
        ImGui.SameLine();
        if (ImGui.Button("Export PNG...##menuimageexport"))
            ShowSaveFileDialog("Export image", "PNG Image\0*.png\0\0", source.Name + ".png",
                path => { if (path is not null) ExportUiMenuImage(parts, path); });
        var own = GamePaths.OnDisk(SavedChunksDir, source.Path);
        if (File.Exists(own))
        {
            ImGui.SameLine();
            if (ImGui.Button("Restore original##menuimagerestore")) RestoreUiMenuImage(source, own);
            if (source.Path == GameScreen.IconsPath) ImGui.TextDisabled("Restore brings back every icon in this file.");
        }
        ImGui.PushTextWrapPos(0f);
        ImGui.TextDisabled("The picture keeps its size and is saved in this project. Shows in Play, Build to PC and Build ISO.");
        ImGui.PopTextWrapPos();
    }

    private static UiImageOrientation UiImageOrientationOf(in ScreenItems.Item sprite)
    {
        var d1 = sprite.P1 - sprite.P0;
        var d3 = sprite.P3 - sprite.P0;
        var m1 = sprite.Uv1 - sprite.Uv0;
        var m3 = sprite.Uv3 - sprite.Uv0;
        float det = m1.X * m3.Y - m3.X * m1.Y;
        if (MathF.Abs(det) < 1e-6f) return UiImageOrientation.Upright;
        var alongU = (d1 * m3.Y - d3 * m1.Y) / det;
        var alongV = (d3 * m1.X - d1 * m3.X) / det;
        bool uAxisX = MathF.Abs(alongU.X) >= MathF.Abs(alongU.Y);
        return new UiImageOrientation(uAxisX, (uAxisX ? alongU.X : alongU.Y) > 0f, (uAxisX ? alongV.Y : alongV.X) > 0f);
    }

    private static Vector2 TexelToScreen(UiImageOrientation o, float u, float v)
    {
        float a = o.UPositive ? u : 1f - u, b = o.VPositive ? v : 1f - v;
        return o.UAxisX ? new Vector2(a, b) : new Vector2(b, a);
    }

    private static Vector2 ScreenToTexel(UiImageOrientation o, float x, float y)
    {
        var (a, b) = o.UAxisX ? (x, y) : (y, x);
        return new Vector2(o.UPositive ? a : 1f - a, o.VPositive ? b : 1f - b);
    }

    private void ReplaceUiMenuImage(UiMenuImageSource source, IReadOnlyList<UiImagePart> parts, string picked)
    {
        try
        {
            ImageResult png;
            using (var file = File.OpenRead(picked)) png = ImageResult.FromStream(file, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
            PS2PSM psm;
            using (var pkg = PackageReader.Open(_extractedRoot))
            {
                pkg.ShadowDir = SavedChunksDir;
                using var stream = pkg.OpenByPath(source.Path) ?? throw new FileNotFoundException($"{source.Path} is not in the disc archive.");
                psm = new PS2PSM();
                psm.Read(new BinaryReader(stream), (int)stream.Length);
            }
            foreach (var part in parts)
            {
                if (part.Ptc >= psm.PTCs.Count || psm.PTCs[part.Ptc].Texture is not PS2AnyTexture texture)
                    throw new InvalidDataException($"picture {part.Ptc} is missing in {source.Path}.");
                texture.CalculateData();
                int w = texture.ImageWidthPower > 0 ? 1 << texture.ImageWidthPower : 1;
                int h = texture.ImageHeightPower > 0 ? 1 << texture.ImageHeightPower : 1;
                var colors = new List<TwinColor>(w * h);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        var at = part.Origin + TexelToScreen(part.Orientation, (x + 0.5f) / w, (y + 0.5f) / h) * part.Scale;
                        colors.Add(SamplePng(png, at.X * png.Width - 0.5f, at.Y * png.Height - 0.5f));
                    }
                texture.FromBitmap(colors, w, texture.TexFun, texture.TextureFormat);
            }
            var dest = SaveProjectPsm(source.Path, psm);
            _browser.Log($"UI Browser: {source.Name} replaced with {Path.GetFileName(picked)} ({png.Width}x{png.Height}), saved to {dest}.");
            UiMenuImageChanged(source);
        }
        catch (Exception ex)
        {
            _browser.Log($"UI Browser: could not replace {source.Name}: {ex.Message}");
        }
    }

    private static TwinColor SamplePng(ImageResult png, float fx, float fy)
    {
        fx = Math.Clamp(fx, 0f, png.Width - 1f);
        fy = Math.Clamp(fy, 0f, png.Height - 1f);
        int x0 = (int)fx, y0 = (int)fy, x1 = Math.Min(x0 + 1, png.Width - 1), y1 = Math.Min(y0 + 1, png.Height - 1);
        float tx = fx - x0, ty = fy - y0;
        byte Channel(int c)
        {
            float top = png.Data[(y0 * png.Width + x0) * 4 + c] * (1f - tx) + png.Data[(y0 * png.Width + x1) * 4 + c] * tx;
            float bottom = png.Data[(y1 * png.Width + x0) * 4 + c] * (1f - tx) + png.Data[(y1 * png.Width + x1) * 4 + c] * tx;
            return (byte)Math.Clamp(MathF.Round(top * (1f - ty) + bottom * ty), 0f, 255f);
        }
        return new TwinColor(Channel(0), Channel(1), Channel(2), Channel(3));
    }

    private void ExportUiMenuImage(IReadOnlyList<UiImagePart> parts, string path)
    {
        try
        {
            if (parts.Count == 0) return;
            var first = parts[0];
            float seenW = first.Orientation.UAxisX ? first.Page.Width : first.Page.Height;
            float seenH = first.Orientation.UAxisX ? first.Page.Height : first.Page.Width;
            int outW = (int)MathF.Round(seenW / first.Scale.X), outH = (int)MathF.Round(seenH / first.Scale.Y);
            var rgba = new byte[outW * outH * 4];
            foreach (var part in parts)
            {
                int w = part.Page.Width, h = part.Page.Height;
                int x0 = (int)MathF.Round(part.Origin.X * outW), y0 = (int)MathF.Round(part.Origin.Y * outH);
                int rw = (int)MathF.Round(part.Scale.X * outW), rh = (int)MathF.Round(part.Scale.Y * outH);
                for (int y = 0; y < rh; y++)
                    for (int x = 0; x < rw; x++)
                    {
                        var uv = ScreenToTexel(part.Orientation, (x + 0.5f) / rw, (y + 0.5f) / rh);
                        int tx = Math.Min(w - 1, (int)(uv.X * w)), ty = Math.Min(h - 1, (int)(uv.Y * h));
                        Array.Copy(part.Page.Rgba, (ty * w + tx) * 4, rgba, ((y0 + y) * outW + x0 + x) * 4, 4);
                    }
            }
            if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) path += ".png";
            using var file = File.Create(path);
            new ImageWriter().WritePng(rgba, outW, outH, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, file);
            _browser.Log($"UI Browser: image exported to {path}.");
        }
        catch (Exception ex)
        {
            _browser.Log($"UI Browser: could not export the image: {ex.Message}");
        }
    }

    private void UiMenuImageChanged(UiMenuImageSource source) => AskUiMenuReload(reselectImage: (source.Path, source.Index));

    private void RestoreUiMenuImage(UiMenuImageSource source, string own)
    {
        try
        {
            File.Delete(own);
            _browser.Log($"UI Browser: {source.Path} is back to the original.");
            ForgetUiTextures(source.Path);
            UiMenuImageChanged(source);
        }
        catch (Exception ex)
        {
            _browser.Log($"UI Browser: could not restore {source.Path}: {ex.Message}");
        }
    }
}
