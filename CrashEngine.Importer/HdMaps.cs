using CrashEngine.Core;
using CrashEngine.Renderer;
using Silk.NET.OpenGL;
using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace CrashEngine.Importer;

// Amedo 2026-12-23
public static class HdMaps
{
    public const string NormalSuffix = "_normal.png", MaskSuffix = "_orm.png", EmissiveSuffix = "_emissive.png", CoverSuffix = "_cover.png", FurSuffix = "_fur.png", SettingsSuffix = "_material.json"; // Amedo 2026-12-24
    private const string PictureExtension = ".png";
    private const string SkinFolder = "Skins";
    private const string UvExtension = ".uv";
    private const uint UvMagic = 0x31565543;
    private const uint UvChunk = 0x63655576;
    private const ulong PngStart = 0x89504E470D0A1A0A;
    private const int UvHeader = 8;
    private static readonly string[] MapSuffixes = [NormalSuffix, MaskSuffix, EmissiveSuffix, CoverSuffix, FurSuffix, SettingsSuffix]; // Amedo 2026-12-24

    public sealed record Settings(float NormalStrength = 1f, float OcclusionStrength = 1f, float Roughness = 1f, float Metallic = 1f, float Shine = 0f,
                                  int FurLayers = 16, float FurLength = 0.15f, float FurDensity = 10f, float FurLean = 0.5f, string? Surface = null, WaterSettings? Water = null, FoamSettings? Foam = null); // Amedo 2026-12-24

    // Amedo 2026-12-24
    public sealed record WaterSettings(string? Tint = null, string? Shallow = null, string? Glint = null, float Clear = 1f, float Sparkle = 1f, float Sun = 0f,
                                       float Height = 1.1f, float Size = 10f, float Speed = 1f, float Direction = 0f, float Detail = 12f, float Depth = 1.5f, float Bend = 1f, float Mirror = 1f);

    // Amedo 2026-12-24
    public sealed record FoamSettings(string? Color = null, float Height = 0.35f, float Reach = 1f, float Amount = 1f, float Speed = 1f);

    private static readonly object Gate = new();
    private static readonly Dictionary<string, Texture2D> Pictures = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, ModernMaps> Maps = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, HashSet<string>> Folders = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, (string Key, Vector2[] Uv)> Worn = new(StringComparer.Ordinal);
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull }; // Amedo 2026-12-24

    static HdMaps() => Engine.GpuContextStarted += Forget;

    public static void Forget()
    {
        lock (Gate)
        {
            Pictures.Clear();
            Maps.Clear();
            Folders.Clear();
        }
    }

    public static string? SkinDir => ChunkImporter.HdTextureDir is { } dir && Path.GetDirectoryName(dir) is { } hd ? Path.Combine(hd, SkinFolder) : null;

    public static bool OfSkin(ModernMaps maps) => maps.Files is { } files && SkinDir is { } dir && string.Equals(Path.GetDirectoryName(files), dir, StringComparison.OrdinalIgnoreCase);

    private static HashSet<string> FilesOf(string folder)
    {
        if (Folders.TryGetValue(folder, out var known)) return known;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (Directory.Exists(folder))
            foreach (var file in Directory.EnumerateFiles(folder)) names.Add(Path.GetFileName(file));
        return Folders[folder] = names;
    }

    private static bool Alive(Texture2D? t) => t is null || t.Uploaded || t.PendingBytes > 0;

    private static Texture2D? Picture(GL gl, string folder, string file, string? key = null)
    {
        string path = Path.Combine(folder, file);
        if (!FilesOf(folder).Contains(file)) return null;
        if (Pictures.TryGetValue(path, out var known) && Alive(known)) return known;
        return ReadPicture(gl, folder, file, 0, 0, key) is { } made ? Pictures[path] = made : null;
    }

    private static Texture2D? ReadPicture(GL gl, string folder, string file, int w, int h, string? key)
    {
        if (!FilesOf(folder).Contains(file) || Texture2D.LoadRgba(Path.Combine(folder, file), out int pw, out int ph) is not { } rgba || pw <= 0 || ph <= 0) return null;
        ChunkImporter.HdLog?.Invoke(w > 0 ? $"[hd] {key}: {w}x{h} -> {pw}x{ph}" : $"[hd] {Path.GetFileNameWithoutExtension(file)}: {pw}x{ph}");
        return new Texture2D(gl, rgba, (uint)pw, (uint)ph, (uint)(w > 0 ? w : pw), (uint)(h > 0 ? h : ph), true) { SourceKey = key, Modern = key is null ? null : MapsOf(gl, folder, key) };
    }

    public static Texture2D? Color(GL gl, string folder, string key, int w, int h)
    {
        lock (Gate) return ReadPicture(gl, folder, key + PictureExtension, w, h, key);
    }

    public static ModernMaps For(GL gl, string folder, string name)
    {
        lock (Gate) return MapsOf(gl, folder, name);
    }

    private static ModernMaps MapsOf(GL gl, string folder, string name)
    {
        string files = Path.Combine(folder, name);
        if (Maps.TryGetValue(files, out var known) && Alive(known.Normal) && Alive(known.RoughnessMetallic) && Alive(known.Emissive) && Alive(known.Cover) && Alive(known.Fur)) return known; // Amedo 2026-12-24
        return Maps[files] = Fill(gl, folder, name, new ModernMaps { Files = files });
    }

    private static ModernMaps Fill(GL gl, string folder, string name, ModernMaps maps)
    {
        maps.Normal = Picture(gl, folder, name + NormalSuffix);
        maps.RoughnessMetallic = maps.Occlusion = Picture(gl, folder, name + MaskSuffix);
        maps.Emissive = Picture(gl, folder, name + EmissiveSuffix);
        maps.EmissiveColor = maps.Emissive is null ? Vector3.Zero : Vector3.One;
        maps.Cover = Picture(gl, folder, name + CoverSuffix);
        maps.Fur = Picture(gl, folder, name + FurSuffix); // Amedo 2026-12-24
        Use(maps, FilesOf(folder).Contains(name + SettingsSuffix) ? ReadSettings(Path.Combine(folder, name + SettingsSuffix)) : new Settings());
        return maps;
    }

    // Amedo 2026-12-24
    public static ModernMaps? OfModel(Assets.Modern.ModernMaterial m, Func<int, Texture2D?> at, string? model = null)
    {
        if (ModelMaps(m, at, model is null ? null : FilesOfModel(model, m.Name)) is not { } maps) return null;
        if (maps.Files is { } files && File.Exists(files + SettingsSuffix)) UseSurface(maps, ReadSettings(files + SettingsSuffix));
        return maps;
    }

    // Amedo 2026-12-24
    private static string? FilesOfModel(string model, string material) => ChunkImporter.HdTextureDir is { } dir && material.Length > 0
        ? Path.Combine(dir, string.Join('_', $"{Path.GetFileNameWithoutExtension(model)}_{material}".Split(Path.GetInvalidFileNameChars()))) : null;

    private static ModernMaps? ModelMaps(Assets.Modern.ModernMaterial m, Func<int, Texture2D?> at, string? files) => m.Unlit ? null : new ModernMaps // Amedo 2026-12-24
    {
        Files = files,
        Always = true,
        Normal = at(m.NormalTexture), RoughnessMetallic = at(m.MetallicRoughnessTexture), Occlusion = at(m.OcclusionTexture), Emissive = at(m.EmissiveTexture),
        NormalStrength = m.NormalScale, OcclusionStrength = m.OcclusionStrength, Roughness = m.Roughness, Metallic = m.Metallic, EmissiveColor = m.Emissive,
    };

    private static Settings ReadSettings(string path)
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)) ?? new Settings(); }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            ChunkImporter.HdLog?.Invoke($"[hd] {Path.GetFileName(path)}: {ex.Message}");
            return new Settings();
        }
    }

    // Amedo 2026-12-24
    private static void Use(ModernMaps maps, Settings s)
    {
        (maps.NormalStrength, maps.OcclusionStrength, maps.Roughness, maps.Metallic, maps.Shine) = (s.NormalStrength, s.OcclusionStrength, s.Roughness, s.Metallic, s.Shine);
        (maps.FurLayers, maps.FurLength, maps.FurDensity, maps.FurLean) = (s.FurLayers, s.FurLength, s.FurDensity, s.FurLean);
        UseSurface(maps, s);
    }

    // Amedo 2026-12-24
    private static void UseSurface(ModernMaps maps, Settings s)
    {
        maps.Surface = Enum.TryParse<SurfaceKind>(s.Surface, true, out var surface) ? surface : SurfaceKind.Normal;
        var (water, usual) = (s.Water ?? new WaterSettings(), new WaterLook());
        (maps.Water.Tint, maps.Water.Shallow, maps.Water.Glint) = (ReadColor(water.Tint, usual.Tint), ReadColor(water.Shallow, usual.Shallow), ReadColor(water.Glint, usual.Glint));
        (maps.Water.Clear, maps.Water.Sparkle, maps.Water.Sun, maps.Water.Detail) = (water.Clear, water.Sparkle, water.Sun, water.Detail);
        (maps.Water.Depth, maps.Water.Bend, maps.Water.Mirror) = (water.Depth, water.Bend, water.Mirror); // Amedo 2026-12-25
        (maps.Water.Height, maps.Water.Size, maps.Water.Speed, maps.Water.Direction) = (water.Height, water.Size, water.Speed, water.Direction);
        var foam = s.Foam ?? new FoamSettings();
        maps.Foam.Color = ReadColor(foam.Color, Vector3.One);
        (maps.Foam.Height, maps.Foam.Reach, maps.Foam.Amount, maps.Foam.Speed) = (foam.Height, foam.Reach, foam.Amount, foam.Speed);
    }

    // Amedo 2026-12-24
    private static Vector3 ReadColor(string? hex, Vector3 usual) =>
        uint.TryParse(hex?.TrimStart('#'), System.Globalization.NumberStyles.HexNumber, null, out uint c) ? new Vector3(c >> 16 & 255, c >> 8 & 255, c & 255) / 255f : usual;

    // Amedo 2026-12-24
    private static string WriteColor(Vector3 color)
    {
        var c = Vector3.Clamp(color, Vector3.Zero, Vector3.One) * 255f + new Vector3(0.5f);
        return $"#{(int)c.X:X2}{(int)c.Y:X2}{(int)c.Z:X2}";
    }

    // Amedo 2026-12-24
    private static WaterSettings WaterOf(WaterLook w) => new(WriteColor(w.Tint), WriteColor(w.Shallow), WriteColor(w.Glint), w.Clear, w.Sparkle, w.Sun, w.Height, w.Size, w.Speed, w.Direction, w.Detail, w.Depth, w.Bend, w.Mirror);

    // Amedo 2026-12-24
    private static FoamSettings FoamOf(FoamLook f) => new(WriteColor(f.Color), f.Height, f.Reach, f.Amount, f.Speed);

    public static void SaveSettings(ModernMaps maps)
    {
        if (maps.Files is not { } files) return;
        Directory.CreateDirectory(Path.GetDirectoryName(files)!);
        File.WriteAllText(files + SettingsSuffix, JsonSerializer.Serialize(new Settings(maps.NormalStrength, maps.OcclusionStrength, maps.Roughness, maps.Metallic, maps.Shine,
                                                                               maps.FurLayers, maps.FurLength, maps.FurDensity, maps.FurLean, maps.Surface == SurfaceKind.Normal ? null : maps.Surface.ToString(),
                                                                               maps.Surface == SurfaceKind.Water ? WaterOf(maps.Water) : null, maps.Surface == SurfaceKind.Foam ? FoamOf(maps.Foam) : null), Json)); // Amedo 2026-12-24
        Known(files + SettingsSuffix, true);
    }

    private static void Known(string path, bool there)
    {
        lock (Gate)
        {
            var names = FilesOf(Path.GetDirectoryName(path)!);
            if (there) names.Add(Path.GetFileName(path));
            else names.Remove(Path.GetFileName(path));
        }
    }

    public static void Wrote(string path)
    {
        Known(path, true);
        lock (Gate) Pictures.Remove(path);
    }

    public static Texture2D WritePicture(GL gl, string path, byte[] rgba, int w, int h)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using (var fs = File.Create(path))
            new StbImageWriteSharp.ImageWriter().WritePng(rgba, w, h, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, fs);
        Known(path, true);
        lock (Gate)
        {
            if (Pictures.TryGetValue(path, out var shown) && shown.Uploaded)
            {
                shown.UpdateHighRes(rgba, (uint)w, (uint)h, (uint)w, (uint)h);
                return shown;
            }
            return Pictures[path] = new Texture2D(gl, rgba, (uint)w, (uint)h, (uint)w, (uint)h, true);
        }
    }

    public static void ImportNormal(GL gl, ModernMaps maps, byte[] rgba, int w, int h) => maps.Normal = WritePicture(gl, maps.Files + NormalSuffix, rgba, w, h);

    public static void ImportMask(GL gl, ModernMaps maps, byte[] rgba, int w, int h) =>
        maps.RoughnessMetallic = maps.Occlusion = WritePicture(gl, maps.Files + MaskSuffix, IsGrey(rgba) ? RoughnessOnly(rgba) : rgba, w, h);

    public static void ImportCover(GL gl, ModernMaps maps, byte[] rgba, int w, int h) => maps.Cover = WritePicture(gl, maps.Files + CoverSuffix, rgba, w, h);

    // Amedo 2026-12-24
    public static void ImportFur(GL gl, ModernMaps maps, byte[] rgba, int w, int h) => maps.Fur = WritePicture(gl, maps.Files + FurSuffix, IsSolid(rgba) ? LengthOnly(rgba) : rgba, w, h);

    private static bool IsSolid(byte[] rgba)
    {
        for (int i = 3; i < rgba.Length; i += 4)
            if (rgba[i] < 254) return false;
        return true;
    }

    private static byte[] LengthOnly(byte[] picture)
    {
        var fur = new byte[picture.Length];
        for (int i = 0; i < picture.Length; i += 4)
            (fur[i], fur[i + 1], fur[i + 2], fur[i + 3]) = (128, 128, 128, (byte)((picture[i] * 77 + picture[i + 1] * 150 + picture[i + 2] * 29) >> 8));
        return fur;
    }

    public static bool IsGrey(byte[] rgba)
    {
        for (int i = 0; i < rgba.Length; i += 4)
            if (Math.Abs(rgba[i] - rgba[i + 1]) > 2 || Math.Abs(rgba[i] - rgba[i + 2]) > 2) return false;
        return true;
    }

    private static byte[] RoughnessOnly(byte[] grey)
    {
        var mask = new byte[grey.Length];
        for (int i = 0; i < grey.Length; i += 4) (mask[i], mask[i + 1], mask[i + 2], mask[i + 3]) = (255, grey[i], 0, 255);
        return mask;
    }

    public static void Removed(ModernMaps maps, string suffix)
    {
        Known(maps.Files + suffix, false);
        if (suffix == NormalSuffix) maps.Normal = null;
        else if (suffix == MaskSuffix) maps.RoughnessMetallic = maps.Occlusion = null;
        else if (suffix == CoverSuffix) maps.Cover = null;
        else if (suffix == FurSuffix) maps.Fur = null; // Amedo 2026-12-24
    }

    private static ModernMaps CopyTo(GL gl, ModernMaps from, string folder, string name)
    {
        string files = Path.Combine(folder, name);
        if (from.Files is { } old && !string.Equals(old, files, StringComparison.OrdinalIgnoreCase))
            foreach (var suffix in MapSuffixes)
                if (File.Exists(old + suffix) && !File.Exists(files + suffix))
                {
                    File.Copy(old + suffix, files + suffix);
                    Known(files + suffix, true);
                }
        lock (Gate) Maps.Remove(files);
        return For(gl, folder, name);
    }

    public static void Replaced(GL gl, Texture2D shown, string key, bool keepMaps)
    {
        if (ChunkImporter.HdTextureDir is not { } folder || shown.Modern is not { } maps) return;
        shown.Modern = keepMaps ? CopyTo(gl, maps, folder, key) : For(gl, folder, key);
        shown.SourceKey = key;
    }

    public static string? ApplyUv(GpuMesh.Vertex[] corners)
    {
        if (SkinDir is not { } dir) return null;
        string start = $"{corners.Length / 3}_";
        string? file = null;
        lock (Gate)
        {
            foreach (var name in FilesOf(dir))
                if (name.StartsWith(start, StringComparison.Ordinal) && name.EndsWith(UvExtension, StringComparison.OrdinalIgnoreCase))
                {
                    start = SkinKey(corners);
                    file = FilesOf(dir).FirstOrDefault(f => f.StartsWith(start, StringComparison.Ordinal) && f.EndsWith(UvExtension, StringComparison.OrdinalIgnoreCase));
                    break;
                }
        }
        if (file is null) return null;
        var data = File.ReadAllBytes(Path.Combine(dir, file));
        if (!IsLayout(data, corners.Length)) return null;
        var game = GpuMesh.KeepVertices ? Array.ConvertAll(corners, c => c.UV) : null;
        var uv = MemoryMarshal.Cast<byte, Vector2>(data.AsSpan(UvHeader));
        for (int i = 0; i < corners.Length; i++) corners[i].UV = uv[i];
        if (game is not null)
            lock (Gate) Worn[SkinKey(corners)] = (start, game);
        ChunkImporter.HdLog?.Invoke($"[hd] skin {start}: {corners.Length / 3} triangles");
        return Path.GetFileNameWithoutExtension(file);
    }

    private static bool IsLayout(byte[] data, int corners) =>
        data.Length == UvHeader + corners * 8 && BitConverter.ToUInt32(data) == UvMagic && BitConverter.ToInt32(data, 4) == corners;

    public static string SkinKey(GpuMesh.Vertex[] corners)
    {
        var values = new float[corners.Length * 5];
        for (int i = 0; i < corners.Length; i++)
        {
            var (p, uv) = (corners[i].Position, corners[i].UV);
            (values[i * 5], values[i * 5 + 1], values[i * 5 + 2], values[i * 5 + 3], values[i * 5 + 4]) = (p.X, p.Y, p.Z, uv.X, uv.Y);
        }
        return $"{corners.Length / 3}_{Convert.ToHexString(SHA1.HashData(MemoryMarshal.AsBytes(values.AsSpan())), 0, 8)}";
    }

    public static void Dress(GL gl, Material mat, string? skin)
    {
        if (skin is null || SkinDir is not { } dir) return;
        string name = skin.Split('_', 3) is [_, _, var picture] ? picture : skin;
        lock (Gate)
            if (Picture(gl, dir, name + PictureExtension, name) is { } texture)
            {
                if (mat.Albedo?.Modern is not { } worn || !OfSkin(worn)) mat.GamePicture = mat.Albedo;
                mat.Albedo = texture;
            }
    }

    public sealed record Layout(string Key, byte[] Data);
    public sealed record SkinFile(string File, string Key, string Name);
    public sealed record SkinImport(string Name, HashSet<string> Keys, List<string> Replaced, List<(string To, string? From, byte[]? Data)> Files);
    public sealed record Relaid(int Done, int Later, HashSet<Texture2D> GamePictures);

    private static bool SameName(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static SkinFile? LayoutFile(string file) =>
        file.EndsWith(UvExtension, StringComparison.OrdinalIgnoreCase) && file[..^UvExtension.Length].Split('_', 3) is [var triangles, var hash, var name]
            ? new SkinFile(file, $"{triangles}_{hash}", name) : null;

    public static List<SkinFile> SkinFiles()
    {
        if (SkinDir is not { } dir) return [];
        lock (Gate)
        {
            Folders.Remove(dir);
            return [.. FilesOf(dir).Select(LayoutFile).OfType<SkinFile>()];
        }
    }

    public static List<string> FilesOfSkin(string name)
    {
        if (SkinDir is not { } dir) return [];
        List<string> files = [.. SkinFiles().Where(f => SameName(f.Name, name)).Select(f => f.File), name + PictureExtension, .. MapSuffixes.Select(s => name + s)];
        return files.ConvertAll(f => Path.Combine(dir, f)).FindAll(File.Exists);
    }

    public static List<Layout> LayoutsOf(string picture, out int damaged)
    {
        var found = LayoutsInside(picture);
        if (found.Count == 0)
            foreach (var file in Directory.EnumerateFiles(Path.GetDirectoryName(Path.GetFullPath(picture))!, "*" + UvExtension))
                if (LayoutFile(Path.GetFileName(file)) is { } uv && SameName(uv.Name, Path.GetFileNameWithoutExtension(picture))) found.Add(new Layout(uv.Key, File.ReadAllBytes(file)));
        damaged = found.RemoveAll(l => !Fits(l));
        return found;
    }

    private static bool Fits(Layout l) =>
        l.Key.Split('_') is [var triangles, { Length: 16 } hash] && hash.All(char.IsAsciiHexDigit) && triangles.All(char.IsAsciiDigit) &&
        int.TryParse(triangles, out int n) && n < int.MaxValue / 24 && IsLayout(l.Data, n * 3);

    private static List<Layout> LayoutsInside(string picture)
    {
        var found = new List<Layout>();
        using var stream = File.OpenRead(picture);
        Span<byte> head = stackalloc byte[8];
        if (stream.ReadAtLeast(head, 8, false) < 8 || BinaryPrimitives.ReadUInt64BigEndian(head) != PngStart) return found;
        while (stream.ReadAtLeast(head, 8, false) == 8)
        {
            long size = BinaryPrimitives.ReadUInt32BigEndian(head), next = stream.Position + size + 4;
            if (next > stream.Length) break;
            if (BinaryPrimitives.ReadUInt32BigEndian(head[4..]) == UvChunk)
            {
                var body = new byte[size];
                stream.ReadExactly(body);
                if (Array.IndexOf(body, (byte)0) is > 0 and int end) found.Add(new Layout(System.Text.Encoding.ASCII.GetString(body, 0, end), body[(end + 1)..]));
            }
            stream.Position = next;
        }
        return found;
    }

    public static SkinImport? PlanSkin(string picture, List<Layout> layouts, byte[] rgba, int w, int h)
    {
        if (SkinDir is not { } dir) return null;
        string stem = Path.GetFileNameWithoutExtension(picture), from = Path.GetDirectoryName(Path.GetFullPath(picture))!, name = stem;
        var keys = layouts.Select(l => l.Key).ToHashSet();
        var there = SkinFiles();
        for (int n = 2; there.Any(f => SameName(f.Name, name)) && !there.Any(f => SameName(f.Name, name) && keys.Contains(f.Key)); n++) name = $"{stem}_{n}";

        bool png = Path.GetExtension(picture).Equals(PictureExtension, StringComparison.OrdinalIgnoreCase);
        List<(string To, string? From, byte[]? Data)> files =
        [
            .. layouts.Select(l => (Path.Combine(dir, $"{l.Key}_{name}{UvExtension}"), (string?)null, (byte[]?)l.Data)),
            (Path.Combine(dir, name + PictureExtension), png ? picture : null, png ? null : Png(rgba, w, h)),
        ];
        foreach (var suffix in MapSuffixes)
            if (File.Exists(Path.Combine(from, stem + suffix)) && !(suffix == SettingsSuffix && File.Exists(Path.Combine(dir, name + suffix))))
                files.Add((Path.Combine(dir, name + suffix), Path.Combine(from, stem + suffix), null));
        files.RemoveAll(f => File.Exists(f.To) && File.ReadAllBytes(f.To).AsSpan().SequenceEqual(f.Data ?? File.ReadAllBytes(f.From!)));

        var replaced = files.Select(f => f.To).Where(File.Exists).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var touched = new HashSet<string>(keys);
        foreach (var old in there)
        {
            bool mine = SameName(old.Name, name);
            if (mine == keys.Contains(old.Key)) continue;
            touched.Add(old.Key);
            replaced.Add(Path.Combine(dir, old.File));
            if (!mine && !there.Any(f => SameName(f.Name, old.Name) && !keys.Contains(f.Key))) replaced.UnionWith(FilesOfSkin(old.Name));
        }
        return new SkinImport(name, touched, [.. replaced], files);
    }

    private static byte[] Png(byte[] rgba, int w, int h)
    {
        using var made = new MemoryStream();
        new StbImageWriteSharp.ImageWriter().WritePng(rgba, w, h, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, made);
        return made.ToArray();
    }

    public static void WriteSkin(GL gl, SkinImport import)
    {
        foreach (var (to, from, data) in import.Files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            if (from is not null) File.Copy(from, to, true);
            else File.WriteAllBytes(to, data!);
        }
        SkinChanged(gl, import.Name, [.. import.Replaced, .. import.Files.Select(f => f.To)]);
    }

    public static void SkinChanged(GL gl, string name, IReadOnlyCollection<string> files)
    {
        if (SkinDir is not { } dir) return;
        lock (Gate)
        {
            Folders.Remove(dir);
            foreach (var path in files)
                if (File.Exists(path) && Pictures.TryGetValue(path, out var shown))
                {
                    if (shown.Uploaded && Texture2D.LoadRgba(path, out int w, out int h) is { } rgba) shown.UpdateHighRes(rgba, (uint)w, (uint)h, (uint)w, (uint)h);
                    else Pictures.Remove(path);
                }
            if (Maps.TryGetValue(Path.Combine(dir, name), out var maps)) Fill(gl, dir, name, maps);
        }
    }

    public static string? GameKey(GpuMesh mesh)
    {
        if (mesh.RaycastVertices is not { } corners) return null;
        string now = SkinKey(corners);
        lock (Gate) return Worn.TryGetValue(now, out var worn) ? worn.Key : now;
    }

    public static string? GameKey(GpuMesh mesh, IReadOnlySet<string> keys) =>
        mesh.RaycastVertices is { } corners && keys.Any(k => k.StartsWith($"{corners.Length / 3}_", StringComparison.Ordinal)) && GameKey(mesh) is { } key && keys.Contains(key) ? key : null;

    public static Relaid Relayout(GL gl, IEnumerable<(GpuMesh Mesh, Material Mat)> parts, IReadOnlySet<GpuMesh> faces, IReadOnlySet<string> keys)
    {
        var pictures = new HashSet<Texture2D>(ReferenceEqualityComparer.Instance);
        var skins = new Dictionary<GpuMesh, (bool Touched, string? Skin)>(ReferenceEqualityComparer.Instance);
        int later = 0;
        foreach (var (mesh, mat) in parts)
        {
            if (!skins.TryGetValue(mesh, out var now))
            {
                if (GameKey(mesh, keys) is not null)
                {
                    if (mesh.Dynamic && !faces.Contains(mesh)) later++;
                    else now = (true, NewLayout(gl, mesh));
                }
                skins[mesh] = now;
            }
            if (!now.Touched) continue;
            if (now.Skin is not null) Dress(gl, mat, now.Skin);
            else if (mat.Albedo?.Modern is { } worn && OfSkin(worn))
            {
                mat.Albedo = mat.GamePicture;
                if (mat.GamePicture is { } picture) pictures.Add(picture);
                mat.GamePicture = null;
            }
        }
        return new Relaid(skins.Values.Count(s => s.Touched), later, pictures);
    }

    private static string? NewLayout(GL gl, GpuMesh mesh)
    {
        var corners = mesh.RaycastVertices!;
        lock (Gate)
            if (Worn.TryGetValue(SkinKey(corners), out var worn))
                for (int i = 0; i < corners.Length; i++) corners[i].UV = worn.Uv[i];
        string? skin = ApplyUv(corners);
        mesh.ResendVertices(gl);
        return skin;
    }
}
