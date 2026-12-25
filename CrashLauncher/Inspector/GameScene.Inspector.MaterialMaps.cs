using CrashEngine.Core;
using CrashEngine.Importer;
using CrashEngine.Renderer;
using ImGuiNET;
using System.Numerics;

namespace CrashLauncher;

// Amedo 2026-12-23
public sealed partial class GameScene : Scene
{
    private const float MapThumbSize = 44f;
    private const int MapMaxSide = 8192;
    private const string MapImageFilter = "Images\0*.png;*.jpg;*.jpeg;*.bmp;*.tga\0All Files\0*.*\0\0";
    private const string ColorMapHint = "The base color of the surface.\nA picture that carries its own layout (inside it, or in a .uv file beside it) brings the layout and its other maps with it.";
    private const string NormalMapHint = "Bumps and folds. OpenGL style (green points up), the one Blender and Unity use.";
    private const string MaskMapHint = "One picture: red = occlusion, green = roughness, blue = metal.\nA grey picture is read as roughness only.";

    private const string CoverMapHint = "For a surface whose picture slides, like an eyelid. This picture stays still, seen from the front, and gives the color.\nThe Color Map keeps the see-through parts and the movement.";

    // Amedo 2026-12-24
    private const string FurMapHint = "Real fur that stands out of the surface. Black and white picture: white = full length, black = none.\nA picture with transparency: alpha = length, color = the way the hair lies.";
    private const string FurLayersHint = "More layers = thicker, smoother fur, and more work for the graphics card. Far away it uses fewer by itself. 0 = off.";
    private const string FurLengthHint = "How far the hair stands out, in the game's meters.";
    private const string FurDensityHint = "Higher = thinner hairs, closer together.";
    private const string FurLeanHint = "How much the hair lies down along its direction. 0 = straight out.";
    private const float FurLongest = 0.3f, FurDensest = 24f;

    // Amedo 2026-12-24
    private const string SurfaceKinds = "Normal\0Water\0Foam\0Hidden\0";
    private const string SurfaceHint = "Water = for the sea, pools and rivers. What lies below it shows where it is not deep. Wide water moves in waves, small water runs the way the game's own picture runs. Color Map: the water seen from above, its transparency is the net of light in shallow water. Normal Map: the small ripples. Both must repeat.\nFoam = for the strip along the beach: a small wave comes in, breaks, runs up the sand and goes back. Color Map: the foam, its transparency says which parts stay longest. The left side of the strip is the sand, the right side is the sea.\nHidden = not drawn, for a second layer that lies on top of the water.\nOnly the picture changes. What the player touches stays the same.";
    private const string WaveHeightHint = "How deep the waves go, in the game's meters. The top of a wave stays at the level of the surface.";
    private const string WaveSizeHint = "How far one wave is from the next, in the game's meters.";
    private const string WaveDirectionHint = "Where the waves go, in degrees.";
    private const string ClearHint = "How much of the shallow color and the net of light shows near the camera. 0 = none.";
    private const string SparkleHint = "How strong the light of the sun on the water is. 0 = none.";
    private const string SunHint = "Where the sun stands, in degrees.";
    private const string DepthHint = "How deep the water is, in the game's meters, when half of the ground below it can no longer be seen. 0 = the water is solid.";
    private const string BendHint = "How much the ripples bend what lies below the water. 0 = none.";
    private const string MirrorHint = "How much of the sky, and in small water of the trees around it, shows in the water. 0 = none.";
    private const string DetailHint = "How many meters one copy of the pictures covers.";
    private const string FoamHeightHint = "How high the wave that comes in to the beach is, in the game's meters.";
    private const string FoamReachHint = "How far the water runs up the sand. 0 = it stays at the edge.";
    private const string FoamAmountHint = "How much white foam there is. 0 = only the thin edge.";
    private const float FoamHighest = 1.5f, FoamMost = 1.5f;
    private const float WaveHighest = 3f, WaveWidest = 40f, WaveFastest = 4f, WaveBrightest = 2f, FullTurn = 360f, DetailWidest = 40f, DeepestSeen = 10f, MostBend = 2f;

    private readonly HashSet<object> _mapsDrawn = new(ReferenceEqualityComparer.Instance);

    private static bool ShownUnder(Entity? part, Entity top)
    {
        for (var e = part; e is not null && e != top; e = e.Parent)
            if (!e.Active) return false;
        return true;
    }

    private void DrawMaterialMaps(IEnumerable<Material?> materials, string id)
    {
        _mapsDrawn.Clear();
        foreach (var mat in materials)
        {
            if (mat?.Albedo is not { } color) continue;
            var maps = mat.OwnMaps ?? color.Modern;
            if (!_mapsDrawn.Add(maps as object ?? color)) continue;
            int n = _mapsDrawn.Count;
            string name = maps?.Files is { } files && HdMaps.OfSkin(maps) ? Path.GetFileName(files) : $"{color.Width}x{color.Height}{color.HdLabel}";
            if (!ImGui.TreeNodeEx($"Material {n}: {name}###maps_{id}_{n}", n == 1 ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.None)) continue;
            DrawMaterialMapRows(mat, color, maps);
            ImGui.TreePop();
        }
    }

    private void DrawMaterialMapRows(Material mat, Texture2D color, ModernMaps? maps)
    {
        bool own = mat.OwnMaps is not null;
        bool skin = maps is not null && HdMaps.OfSkin(maps);
        if (MapRow("Color Map", color, ColorMapHint, !own, !own, "Reset", out bool resetColor)) ImportTextureOverMaterial(mat);
        if (resetColor) ResetTextureToOriginal(mat);
        if (maps is null)
        {
            ImGui.TextDisabled("Open a project to add a Normal Map and a Mask Map.");
            return;
        }
        bool surface = !skin && DrawSurface(maps); // Amedo 2026-12-24
        if (surface && maps.Surface != SurfaceKind.Water) return;
        if (MapRow("Normal Map", maps.Normal, NormalMapHint, !own, !own && maps.Normal is not null, "Remove", out bool removeNormal))
            ImportMap(maps, "Normal Map", (rgba, w, h) => HdMaps.ImportNormal(Engine.Instance.GL, maps, rgba, w, h));
        if (removeNormal) RemoveMap(maps, HdMaps.NormalSuffix, "Normal Map");
        if (surface) return; // Amedo 2026-12-24
        if (MapRow("Mask Map", maps.RoughnessMetallic ?? maps.Occlusion, MaskMapHint, !own, !own && maps.RoughnessMetallic is not null, "Remove", out bool removeMask))
            ImportMap(maps, "Mask Map", (rgba, w, h) => HdMaps.ImportMask(Engine.Instance.GL, maps, rgba, w, h));
        if (removeMask) RemoveMap(maps, HdMaps.MaskSuffix, "Mask Map");
        if (!own) // Amedo 2026-12-24
        {
            if (MapRow("Fur Map", maps.Fur, FurMapHint, true, maps.Fur is not null, "Remove", out bool removeFur))
                ImportMap(maps, "Fur Map", (rgba, w, h) => HdMaps.ImportFur(Engine.Instance.GL, maps, rgba, w, h));
            if (removeFur) RemoveMap(maps, HdMaps.FurSuffix, "Fur Map");
        }
        if (!own && !skin && (maps.Cover is not null || mat.LocalCenter is not null && mat.UvScrollSpeed != Vector2.Zero))
        {
            if (MapRow("Cover Map", maps.Cover, CoverMapHint, true, maps.Cover is not null, "Remove", out bool removeCover))
                ImportMap(maps, "Cover Map", (rgba, w, h) => HdMaps.ImportCover(Engine.Instance.GL, maps, rgba, w, h));
            if (removeCover) RemoveMap(maps, HdMaps.CoverSuffix, "Cover Map");
        }
        if (own) ImGui.TextDisabled("These maps come from the model's own file.");
        if (!maps.Any) return;
        if (!GraphicsSettings.Current.ModernMaterials) ImGui.TextDisabled("Hidden now: turn on View > Modern Materials (PC).");
        DrawMaterialMapStrengths(maps, own);
    }

    // Amedo 2026-12-24
    private static bool DrawSurface(ModernMaps maps)
    {
        int kind = (int)maps.Surface;
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X * 0.55f);
        bool done = ImGui.Combo("Surface", ref kind, SurfaceKinds);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(SurfaceHint);
        maps.Surface = (SurfaceKind)kind;
        if (maps.Surface == SurfaceKind.Water) DrawWaterSettings(maps, ref done);
        if (maps.Surface == SurfaceKind.Foam) DrawFoamSettings(maps.Foam, ref done);
        if (done) HdMaps.SaveSettings(maps);
        if (maps.Surface != SurfaceKind.Normal && !GraphicsSettings.Current.ModernMaterials) ImGui.TextDisabled("Hidden now: turn on View > Modern Materials (PC).");
        return maps.Surface != SurfaceKind.Normal;
    }

    // Amedo 2026-12-24
    private static void DrawWaterSettings(ModernMaps maps, ref bool done)
    {
        var water = maps.Water;
        water.Tint = WaterTint("Water Tint", water.Tint, ref done);
        water.Shallow = WaterTint("Shallow Color", water.Shallow, ref done);
        water.Glint = WaterTint("Sun Color", water.Glint, ref done);
        water.Depth = Strength("See Depth", water.Depth, DeepestSeen, true, ref done, "%.2f", DepthHint); // Amedo 2026-12-25
        water.Bend = Strength("Refraction", water.Bend, MostBend, true, ref done, "%.2f", BendHint);
        water.Mirror = Strength("Reflection", water.Mirror, 1f, true, ref done, "%.2f", MirrorHint);
        water.Clear = Strength("Shallow Light", water.Clear, 1f, true, ref done, "%.2f", ClearHint);
        water.Sparkle = Strength("Sparkle", water.Sparkle, WaveBrightest, true, ref done, "%.2f", SparkleHint);
        water.Sun = Strength("Sun Direction", water.Sun, FullTurn, true, ref done, "%.0f", SunHint);
        water.Height = Strength("Wave Height", water.Height, WaveHighest, true, ref done, "%.2f", WaveHeightHint);
        water.Size = MathF.Max(1f, Strength("Wave Size", water.Size, WaveWidest, true, ref done, "%.1f", WaveSizeHint));
        water.Speed = Strength("Wave Speed", water.Speed, WaveFastest, true, ref done);
        water.Direction = Strength("Wave Direction", water.Direction, FullTurn, true, ref done, "%.0f", WaveDirectionHint);
        water.Detail = MathF.Max(1f, Strength("Picture Size", water.Detail, DetailWidest, true, ref done, "%.1f", DetailHint));
        maps.NormalStrength = Strength("Ripples", maps.NormalStrength, 2f, maps.Normal is not null, ref done);
    }

    // Amedo 2026-12-24
    private static void DrawFoamSettings(FoamLook foam, ref bool done)
    {
        foam.Color = WaterTint("Foam Color", foam.Color, ref done);
        foam.Amount = Strength("Foam Amount", foam.Amount, FoamMost, true, ref done, "%.2f", FoamAmountHint);
        foam.Height = Strength("Wave Height", foam.Height, FoamHighest, true, ref done, "%.2f", FoamHeightHint);
        foam.Reach = Strength("Reach", foam.Reach, 1f, true, ref done, "%.2f", FoamReachHint);
        foam.Speed = Strength("Wave Speed", foam.Speed, WaveFastest, true, ref done);
    }

    // Amedo 2026-12-24
    private static Vector3 WaterTint(string label, Vector3 color, ref bool done)
    {
        ImGui.ColorEdit3(label, ref color, ImGuiColorEditFlags.NoInputs);
        done |= ImGui.IsItemDeactivatedAfterEdit();
        return color;
    }

    private static bool MapRow(string label, Texture2D? picture, string hint, bool canImport, bool canClear, string clearLabel, out bool clear)
    {
        ImGui.PushID(label);
        var size = new Vector2(MapThumbSize);
        if (picture is not null) ImGui.Image((nint)picture.GlId, size, new Vector2(0f, 1f), new Vector2(1f, 0f));
        else
        {
            var at = ImGui.GetCursorScreenPos();
            ImGui.Dummy(size);
            ImGui.GetWindowDrawList().AddRect(at, at + size, ImGui.GetColorU32(ImGuiCol.Border));
        }
        ImGui.SameLine();
        ImGui.BeginGroup();
        ImGui.TextUnformatted(label);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(hint);
        ImGui.BeginDisabled(!canImport);
        bool import = ImGui.SmallButton("Import...");
        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGui.BeginDisabled(!canClear);
        clear = ImGui.SmallButton(clearLabel);
        ImGui.EndDisabled();
        ImGui.EndGroup();
        ImGui.PopID();
        return import;
    }

    private void DrawMaterialMapStrengths(ModernMaps maps, bool own)
    {
        bool done = false;
        maps.NormalStrength = Strength("Normal Strength", maps.NormalStrength, 2f, maps.Normal is not null, ref done);
        maps.Roughness = Strength("Roughness", maps.Roughness, own ? 1f : 2f, true, ref done);
        maps.Metallic = Strength("Metal", maps.Metallic, 1f, own || maps.RoughnessMetallic is not null, ref done);
        maps.OcclusionStrength = Strength("Occlusion", maps.OcclusionStrength, 1f, maps.Occlusion is not null, ref done);
        maps.Shine = Strength("Shine", maps.Shine, 2f, true, ref done);
        if (maps.Fur is not null) DrawFurSettings(maps, ref done); // Amedo 2026-12-24
        if (done && !own) HdMaps.SaveSettings(maps);
    }

    // Amedo 2026-12-24
    private static void DrawFurSettings(ModernMaps maps, ref bool done)
    {
        int layers = maps.FurLayers;
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X * 0.55f);
        ImGui.SliderInt("Fur Layers", ref layers, 0, FurShells.MaxLayers);
        maps.FurLayers = Math.Clamp(layers, 0, FurShells.MaxLayers);
        done |= ImGui.IsItemDeactivatedAfterEdit();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(FurLayersHint);
        bool on = maps.FurLayers > 0;
        maps.FurLength = Strength("Fur Length", maps.FurLength, FurLongest, on, ref done, "%.3f", FurLengthHint);
        maps.FurDensity = Strength("Fur Density", maps.FurDensity, FurDensest, on, ref done, "%.1f", FurDensityHint);
        maps.FurLean = Strength("Fur Lean", maps.FurLean, 1f, on, ref done, "%.2f", FurLeanHint);
    }

    private static float Strength(string label, float value, float max, bool enabled, ref bool done, string format = "%.2f", string? hint = null) // Amedo 2026-12-24
    {
        ImGui.BeginDisabled(!enabled);
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X * 0.55f);
        ImGui.SliderFloat(label, ref value, 0f, max, format);
        done |= ImGui.IsItemDeactivatedAfterEdit();
        if (hint is not null && ImGui.IsItemHovered()) ImGui.SetTooltip(hint);
        ImGui.EndDisabled();
        return value;
    }

    private void ImportMap(ModernMaps maps, string what, Action<byte[], int, int> use, Material? color = null) =>
        ShowOpenFileDialog($"Import {what}", MapImageFilter, path =>
        {
            if (path is null || color is not null && ImportWithLayout(color, path)) return;
            if (Texture2D.LoadRgba(path, out int w, out int h) is not { } rgba) { _browser.Log($"Import {what}: {Path.GetFileName(path)} is not a picture this can read."); return; }
            if (w > MapMaxSide || h > MapMaxSide) { _browser.Log($"Import {what}: {w}x{h} is too big, the limit is {MapMaxSide} on a side."); return; }
            try
            {
                use(rgba, w, h);
                _browser.Log($"Imported {what} ({w}x{h}) for {Path.GetFileName(maps.Files)}. It is saved in the project (PC only).");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _browser.Log($"Import {what} failed: {ex.Message}"); }
        });

    private void RemoveMap(ModernMaps maps, string suffix, string what)
    {
        string path = maps.Files + suffix;
        if (File.Exists(path))
        {
            var (folder, moved, _) = LevelProjectFiles.MoveToDiscarded([new LevelProjectFile(what, path, false)], ProjectRoot(), "MaterialMap", m => _browser.Log($"Remove {what}: {m}"));
            if (moved == 0) return;
            _browser.Log($"Removed {what}. Its file was moved to {Path.GetRelativePath(ProjectRoot(), folder)}.");
        }
        HdMaps.Removed(maps, suffix);
    }
}
