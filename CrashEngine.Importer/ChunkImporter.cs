using CrashEngine.Core;
using CrashEngine.Renderer;
using CrashEngine.Stealth;
using Silk.NET.OpenGL;
using SysVec3 = System.Numerics.Vector3;
using System.Numerics;
using TwinColor = Twinsanity.TwinsanityInterchange.Common.Color;
using Twinsanity.TwinsanityInterchange.Enumerations;
using Twinsanity.TwinsanityInterchange.Implementations.Base;
using Twinsanity.TwinsanityInterchange.Implementations.PS2;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Layout;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.SM2;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.Graphics;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Sections;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Sections.Graphics;

namespace CrashEngine.Importer;

public static class ChunkImporter
{
    private const float INV_SCALE = 1f;
    public static bool KeepDiscGraphics { get; set; } = true; // Amedo 2026-11-20

    // Amedo 2026-11-20
    public static (int Textures, int SubModels) ReleaseDiscGraphics(ChunkSource source)
    {
        if (KeepDiscGraphics) return (0, 0);
        int textures = 0, subModels = 0;
        var keep = source.HudIconTextures ?? (source.Rm2 is { } rm2 ? HudIconTextures(rm2, source.GlobalRm2) : new HashSet<uint>()); // Amedo 2026-11-21
        ReleaseDiscGraphics(source.Rm2?.GetItem<BaseTwinSection>((uint)Constants.LEVEL_GRAPHICS_SECTION), keep, ref textures, ref subModels);
        ReleaseDiscGraphics(source.Sm2?.GetItem<BaseTwinSection>((uint)Constants.SCENERY_GRAPHICS_SECTION), keep, ref textures, ref subModels);
        return (textures, subModels);
    }

    // Amedo 2026-11-21
    public static HashSet<uint> HudIconTextures(PS2AnyTwinsanityRM2 rm2, PS2AnyTwinsanityRM2? globalRm2)
    {
        var keep = new HashSet<uint>();
        var objectIds = new HashSet<uint>();
        for (int lid = Constants.LEVEL_LAYOUT_1_SECTION; lid <= Constants.LEVEL_LAYOUT_8_SECTION; lid++)
            if (rm2.GetItem<BaseTwinSection>((uint)lid)?.GetItem<BaseTwinSection>((uint)Constants.LAYOUT_INSTANCES_SECTION) is { } instances)
                for (int i = 0; i < instances.GetItemsAmount(); i++)
                    if (instances.GetItem(i) is PS2AnyInstance inst) objectIds.Add(inst.ObjectId);
        if (MeshDecoder.CodeSection(rm2, Constants.CODE_GAME_OBJECTS_SECTION) is { } levelObjects) // Amedo 2026-11-21
            for (int i = 0; i < levelObjects.GetItemsAmount(); i++) objectIds.Add(levelObjects.GetItem(i).GetID());
        foreach (uint id in objectIds)
        {
            var obj = MeshDecoder.CodeSection(rm2, Constants.CODE_GAME_OBJECTS_SECTION)?.GetItem<Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyObject>(id)
                   ?? MeshDecoder.CodeSection(globalRm2, Constants.CODE_GAME_OBJECTS_SECTION)?.GetItem<Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyObject>(id);
            if (obj is null) continue;
            foreach (var behaviour in MeshDecoder.ObjectBehaviourClosure(rm2, globalRm2, obj))
            {
                if (MeshDecoder.ResolveBehaviourGraph(rm2, globalRm2, behaviour) is not { } graph) continue;
                foreach (var state in graph.ScriptStates.OfType<Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.AgentLab.PS2BehaviourState>())
                    foreach (var body in state.Bodies.OfType<Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.AgentLab.PS2BehaviourStateBody>())
                        foreach (var cmd in body.Commands.OfType<Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.AgentLab.PS2BehaviourCommand>())
                            if (cmd.CommandIndex == 638 && cmd.Arguments.Count > 0 && cmd.Arguments[0] < obj.OGISlots.Count
                                && IconTextureOf(obj.OGISlots[(int)cmd.Arguments[0]], rm2, globalRm2) is { } texture)
                                keep.Add(texture);
            }
        }
        return keep;
    }

    // Amedo 2026-11-21
    private static uint? IconTextureOf(ushort ogiId, PS2AnyTwinsanityRM2 rm2, PS2AnyTwinsanityRM2? globalRm2)
    {
        foreach (var rm in new[] { rm2, globalRm2 })
        {
            if (MeshDecoder.CodeSection(rm, Constants.CODE_OGIS_SECTION) is not { } ogis || !ogis.ContainsItem(ogiId)
                || ogis.GetItem<BaseTwinItem>(ogiId) is not Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyOGI { RigidModelIds.Count: > 0 } ogi) continue;
            foreach (var gfxRm in new[] { rm2, globalRm2 })
            {
                var gfx = gfxRm?.GetItem<PS2AnyGraphicsSection>((uint)Constants.LEVEL_GRAPHICS_SECTION);
                if (gfx?.GetItem<BaseTwinSection>((uint)Constants.GRAPHICS_RIGID_MODELS_SECTION) is not { } rigids || !rigids.ContainsItem(ogi.RigidModelIds[0])) continue;
                if (rigids.GetItem<PS2AnyRigidModel>(ogi.RigidModelIds[0]) is not { Materials.Count: > 0 } rigid) return null;
                return gfx.GetItem<BaseTwinSection>((uint)Constants.GRAPHICS_MATERIALS_SECTION)?.GetItem<PS2AnyMaterial>(rigid.Materials[0]) is { Shaders.Count: > 0 } material
                    ? material.Shaders[0].TextureId : null;
            }
        }
        return null;
    }

    // Amedo 2026-11-20
    private static void ReleaseDiscGraphics(BaseTwinSection? gfx, HashSet<uint> keep, ref int textures, ref int subModels)
    {
        if (gfx?.GetItem<BaseTwinSection>((uint)Constants.GRAPHICS_TEXTURES_SECTION) is { } texSection)
            for (int i = 0; i < texSection.GetItemsAmount(); i++)
                if (texSection.GetItem(i) is PS2AnyTexture tex && tex.TextureData is not null && !keep.Contains(tex.GetID()))
                {
                    tex.TextureData = null!;
                    tex.Colors = null!;
                    textures++;
                }
        if (gfx?.GetItem<BaseTwinSection>((uint)Constants.GRAPHICS_MODELS_SECTION) is { } modelSection)
            for (int i = 0; i < modelSection.GetItemsAmount(); i++)
                if (modelSection.GetItem(i) is PS2AnyModel model && model.SubModels is { } subs)
                    foreach (var sub in subs)
                        if (sub is Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.SubItems.PS2SubModel ps2)
                        {
                            ps2.ReleaseData();
                            subModels++;
                        }
    }

    // Amedo 2026-09-28
    public sealed record ParsedChunk(string Rm2Path, string Sm2Path, PS2AnyTwinsanityRM2 Rm2, PS2AnyTwinsanitySM2? Sm2);

    // Amedo 2026-09-28
    public static ParsedChunk ParseChunk(PackageReader pkg, string rm2Path, string sm2Path)
    {
        var rm2 = new PS2AnyTwinsanityRM2();
        using (var stream = pkg.OpenByPath(rm2Path)
               ?? throw new FileNotFoundException($"RM2 not found: {rm2Path}"))
        using (var reader = new BinaryReader(stream))
            rm2.Read(reader, (int)stream.Length);

        PS2AnyTwinsanitySM2? sm2 = null;
        var sm2Stream = pkg.OpenByPath(sm2Path);
        if (sm2Stream is not null)
        {
            sm2 = new PS2AnyTwinsanitySM2();
            using var reader = new BinaryReader(sm2Stream);
            sm2.Read(reader, (int)sm2Stream.Length);
        }
        return new ParsedChunk(rm2Path, sm2Path, rm2, sm2);
    }

    public static Entity LoadChunk(GL gl, PackageReader pkg,
                                   string rm2Path, string sm2Path,
                                   out ScriptDumper.ChunkScripts scripts,
                                   bool applyGlobalEffects = true, bool linkedScenery = true) // Amedo 2026-09-28
    {
        var timing = System.Diagnostics.Stopwatch.StartNew(); // Amedo 2026-09-28
        var parsed = ParseChunk(pkg, rm2Path, sm2Path);
        long parseMs = timing.ElapsedMilliseconds;
        var root = BuildChunk(gl, pkg, parsed, out scripts, applyGlobalEffects, linkedScenery);
        Console.WriteLine($"[ChunkImporter] {rm2Path}: parse {parseMs} ms");
        return root;
    }

    // Amedo 2026-09-28
    public static Entity BuildChunk(GL gl, PackageReader? pkg, ParsedChunk parsed,
                                    out ScriptDumper.ChunkScripts scripts,
                                    bool applyGlobalEffects = true, bool linkedScenery = true,
                                    ChunkSource? shared = null, bool editorExtras = true)
    {
        var timing = System.Diagnostics.Stopwatch.StartNew();
        using var smoothCache = CrashEngine.Renderer.SmoothNormalCache.Scope(parsed.Rm2Path); // Amedo
        var phases = new List<string>();
        long phaseBytes = GC.GetAllocatedBytesForCurrentThread(); // Amedo 2026-09-29
        void Phase(string name)
        {
            long now = GC.GetAllocatedBytesForCurrentThread();
            phases.Add($"{name} {timing.ElapsedMilliseconds} ({(now - phaseBytes) / 1048576.0:0} MB)");
            phaseBytes = now;
            timing.Restart();
        }
        string rm2Path = parsed.Rm2Path, sm2Path = parsed.Sm2Path;
        var rm2 = parsed.Rm2;
        var sm2 = parsed.Sm2;
        var root = new Entity(GamePaths.FileNameWithoutExtension(rm2Path));
        root.Transform.Scale = new SysVec3(-1f, 1f, 1f);

        var texCache = BuildTextures(gl, rm2);
        Phase("rm2 textures");

        PS2AnyTwinsanityRM2? globalRm2 = null;
        var globalTexCache = new Dictionary<uint, Texture2D>();
        if (shared?.GlobalRm2 is { } sharedGlobal)
        {
            globalRm2 = sharedGlobal;
            globalTexCache = shared.GlobalTexCache;
            foreach (var kv in globalTexCache)
                texCache[kv.Key] = kv.Value;
        }
        else if (pkg?.OpenByPath(@"Startup\Default.rm2") is { } defStream)
        {
            var def = new PS2Default();
            using (var reader = new BinaryReader(defStream))
                def.Read(reader, (int)defStream.Length);
            globalRm2 = def;
            globalTexCache = BuildTextures(gl, def);
            foreach (var kv in globalTexCache)
                texCache[kv.Key] = kv.Value;
        }
        Phase("default");
        if (GameShadowDefs.CratesReceiveShadows) GameShadowDefs.ApplyCrateReceivers(rm2, globalRm2, true); // Amedo

        var pathMap = ExtractPaths(rm2);
        ImportInstances(rm2, root, pathMap);

        var instRoot = root.Children.FirstOrDefault(c => c.Name == "Instances");
        object? meshTables = null;
        if (instRoot is not null)
            meshTables = MeshDecoder.BuildInstanceMeshes(gl, rm2, instRoot, texCache, globalRm2,
                                                         globalTexCache.Keys, shared?.MeshTables); // Amedo 2026-09-29
        Phase("instances"); // Amedo 2026-09-28

        object? sceneryTables = null;
        var sm2Tex = new Dictionary<uint, Texture2D>();
        if (sm2 is not null)
        {
            var sceneryEnt = new Entity("Scenery");
            root.AddChild(sceneryEnt);
            sm2Tex = BuildSm2Textures(gl, sm2);
            sceneryTables = MeshDecoder.BuildSceneryMeshes(gl, sm2, sceneryEnt, sm2Tex, applyGlobalEffects); // Amedo 2026-09-28

            if (linkedScenery && pkg is not null) BuildLinkedScenery(gl, pkg, sm2, root);
        }
        Phase("scenery"); // Amedo 2026-09-28

        var collData = editorExtras ? rm2.GetItem<Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.PS2AnyCollisionData>(
            (uint)Constants.LEVEL_COLLISION_ITEM) : null;
        var surfaceTypes = MeshDecoder.BuildSurfaceTypeLookup(rm2, globalRm2);
        if (collData is not null && MeshDecoder.DecodeCollisionByType(gl, collData, surfaceTypes) is { Count: > 0 } collision) // Amedo 2026-12-01
        {
            var collRoot = new Entity("Collision") { Active = false };
            collRoot.Add(new CollisionMesh());
            root.AddChild(collRoot);
            var collChild = new Entity(CollisionViewBuilder.MeshNodeName);
            collRoot.AddChild(collChild);
            CollisionViewBuilder.Fill(collChild, collision);
        }
        Phase("collision"); // Amedo 2026-09-28

        scripts = editorExtras ? ScriptDumper.DumpChunk(rm2) : new ScriptDumper.ChunkScripts();
        Phase("scripts");
        Console.WriteLine($"[ChunkImporter] {rm2Path} ms: {string.Join(", ", phases)}");

        root.Add(new ChunkSource
        {
            Rm2        = rm2,
            Sm2        = sm2,
            Rm2Path    = rm2Path,
            Sm2Path    = sm2Path,
            GlobalRm2     = globalRm2,
            TexCache      = texCache,
            GlobalTexCache = globalTexCache,
            SceneryTexCache = sm2Tex,
            MeshTables    = meshTables,
            SceneryTables = sceneryTables,
            HudIconTextures = KeepDiscGraphics ? null : HudIconTextures(rm2, globalRm2), // Amedo 2026-11-21
        });
        LiveProbe.Track("chunk", root.Get<ChunkSource>()!, GamePaths.FileNameWithoutExtension(rm2Path));

        return root;
    }

    private static void BuildLinkedScenery(GL gl, PackageReader pkg, PS2AnyTwinsanitySM2 sm2, Entity root)
    {
        var linkItem = sm2.GetItem<PS2AnyLink>((uint)Constants.SCENERY_LINK_ITEM);
        if (linkItem is null) return;

        var linksRoot = new Entity("LinkedScenery");
        root.AddChild(linksRoot);
        if (linkItem.LinksList.Count == 0) return;

        int placed = 0;
        foreach (var link in linkItem.LinksList)
        {
            var linkEnt = new Entity($"Link_{System.IO.Path.GetFileName(link.Path)}");
            linkEnt.Transform.LocalMatrix = MeshDecoder.TwinMatToSys(link.ChunkMatrix);
            linkEnt.Add(new LinkedSceneryLink { Source = link });
            linksRoot.AddChild(linkEnt);

            if (!link.IsRendered) continue;

            using var linkedStream = pkg.OpenByPath($"{link.Path}.sm2");
            if (linkedStream is null)
            {
                Console.WriteLine($"[ChunkImporter] Linked chunk not found: {link.Path}.sm2");
                continue;
            }

            var linkedSm2 = new PS2AnyTwinsanitySM2();
            using (var reader = new BinaryReader(linkedStream))
                linkedSm2.Read(reader, (int)linkedStream.Length);

            var linkedTex = BuildSm2Textures(gl, linkedSm2);
            MeshDecoder.BuildSceneryMeshes(gl, linkedSm2, linkEnt, linkedTex, applyGlobalEffects: false);
            placed++;
        }
        Console.WriteLine($"[ChunkImporter] Linked scenery previews placed: {placed}/{linkItem.LinksList.Count} (all {linkItem.LinksList.Count} selectable in Hierarchy for retargeting)");
    }

    public static bool RetargetLinkedScenery(GL gl, PackageReader pkg, Entity linkEnt, string newPath, out string log)
    {
        var link = linkEnt.Get<LinkedSceneryLink>()?.Source;
        if (link is null) { log = "entity has no LinkedSceneryLink"; return false; }

        using var stream = pkg.OpenByPath($"{newPath}.sm2");
        if (stream is null) { log = $"'{newPath}.sm2' not found in the package"; return false; }

        var newSm2 = new PS2AnyTwinsanitySM2();
        using (var reader = new BinaryReader(stream))
            newSm2.Read(reader, (int)stream.Length);

        foreach (var child in linkEnt.Children.ToList())
            linkEnt.RemoveChild(child);

        var tex = BuildSm2Textures(gl, newSm2);
        MeshDecoder.BuildSceneryMeshes(gl, newSm2, linkEnt, tex, applyGlobalEffects: false);

        var oldPath = link.Path;
        link.Path = newPath;
        linkEnt.Name = $"Link_{System.IO.Path.GetFileName(newPath)}";

        log = $"Retargeted linked scenery '{oldPath}' -> '{newPath}'.";
        return true;
    }

    public static PS2AnyTwinsanityRM2 ParseRm2Only(PackageReader pkg, string rm2Path)
    {
        var rm2 = new PS2AnyTwinsanityRM2();
        using var stream = pkg.OpenByPath(rm2Path)
            ?? throw new FileNotFoundException($"RM2 not found: {rm2Path}");
        using var reader = new BinaryReader(stream);
        rm2.Read(reader, (int)stream.Length);
        return rm2;
    }

    private static Dictionary<uint, Texture2D> BuildTextures(GL gl, PS2AnyTwinsanityRM2 rm2) =>
        DecodeTextures(gl, rm2.GetItem<PS2AnyGraphicsSection>((uint)Constants.LEVEL_GRAPHICS_SECTION));

    private static Dictionary<uint, Texture2D> BuildSm2Textures(GL gl, PS2AnyTwinsanitySM2 sm2) =>
        DecodeTextures(gl, sm2.GetItem<PS2AnyGraphicsSection>((uint)Constants.SCENERY_GRAPHICS_SECTION));

    private static Dictionary<uint, Texture2D> DecodeTextures(GL gl, PS2AnyGraphicsSection? gfx)
    {
        var map = new Dictionary<uint, Texture2D>();
        if (gfx is null) return map;

        var texSec = gfx.GetItem<PS2AnyTexturesSection>((uint)Constants.GRAPHICS_TEXTURES_SECTION);
        if (texSec is null) return map;

        for (int i = 0; i < texSec.GetItemsAmount(); i++)
        {
            if (texSec.GetItem(i) is PS2AnyTexture tex)
            {
                var t = DecodeTexture(gl, tex);
                if (t is not null) map[tex.GetID()] = t;
            }
        }
        return map;
    }

    public static Texture2D? DecodeTexture(GL gl, PS2AnyTexture tex, bool gameMips = true) // Amedo
    {
        try
        {
            if (DecodeRgba(tex, out int w, out int h) is not { } rgba) return null; // Amedo 2026-10-02
            if (HdTextureDir is null && TextureDumpDir is null) return new Texture2D(gl, rgba, (uint)w, (uint)h, gameMips ? GameMips(tex) : null); // Amedo 2026-10-02
            string key = TextureKey(rgba, w, h);
            if (TextureDumpDir is { } dump)
            {
                DumpTexture(dump, key, rgba, w, h);
                HdLog?.Invoke($"[texdump] {key} id {tex.GetID():X8} format {tex.TextureFormat}");
            }
            if (HdTextureDir is { } dir && HdMaps.Color(gl, dir, key, w, h) is { } hd) return hd; // Amedo 2026-12-23
            return new Texture2D(gl, rgba, (uint)w, (uint)h, gameMips ? GameMips(tex) : null) { SourceKey = key, Modern = HdTextureDir is { } maps ? HdMaps.For(gl, maps, key) : null }; // Amedo 2026-12-23
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ChunkImporter] Texture {tex.GetID():X8} decode failed: {ex.Message}");
            return null;
        }
    }

    // Amedo
    private static List<(byte[] Rgba, uint W, uint H)>? GameMips(PS2AnyTexture tex)
    {
        try
        {
            var levels = tex.CalculateMipLevels();
            if (levels.Count == 0) return null;
            var result = new List<(byte[] Rgba, uint W, uint H)>(levels.Count);
            foreach (var (lw, lh, colors) in levels)
            {
                var rgba = new byte[lw * lh * 4];
                int i = 0;
                foreach (TwinColor c in colors)
                {
                    rgba[i++] = c.R;
                    rgba[i++] = c.G;
                    rgba[i++] = c.B;
                    rgba[i++] = c.A;
                }
                result.Add((rgba, (uint)lw, (uint)lh));
            }
            return result;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ChunkImporter] Texture {tex.GetID():X8} mip levels failed: {ex.Message}");
            return null;
        }
    }

    // Amedo 2026-10-02
    public static byte[]? DecodeRgba(PS2AnyTexture tex, out int w, out int h)
    {
        tex.CalculateData();
        w = tex.ImageWidthPower  > 0 ? (1 << tex.ImageWidthPower)  : 1;
        h = tex.ImageHeightPower > 0 ? (1 << tex.ImageHeightPower) : 1;
        if (tex.Colors.Count == 0) return null;
        var rgba = new byte[Math.Max(tex.Colors.Count, w * h) * 4];
        int idx  = 0;
        foreach (TwinColor c in tex.Colors)
        {
            rgba[idx++] = c.R;
            rgba[idx++] = c.G;
            rgba[idx++] = c.B;
            rgba[idx++] = c.A;
        }
        return rgba;
    }

    // Amedo 2026-10-02
    public static string? SaveHd(PS2AnyTexture tex, byte[] rgba, int w, int h)
    {
        if (HdTextureDir is not { } dir || DecodeRgba(tex, out int sw, out int sh) is not { } small) return null;
        string key = TextureKey(small, sw, sh);
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, key + ".png"); // Amedo 2026-12-23
        using (var fs = File.Create(path))
            new StbImageWriteSharp.ImageWriter().WritePng(rgba, w, h, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, fs);
        HdMaps.Wrote(path); // Amedo 2026-12-23
        return key;
    }

    public static string? HdTextureDir { get; set; } // Amedo 2026-10-02
    public static string? TextureDumpDir { get; set; }
    public static Action<string>? HdLog { get; set; }

    // Amedo 2026-10-02
    public static string TextureKey(byte[] rgba, int w, int h)
    {
        var hash = System.Security.Cryptography.SHA1.HashData(rgba.AsSpan(0, Math.Min(rgba.Length, w * h * 4)));
        return $"{w}x{h}_{Convert.ToHexString(hash, 0, 8)}";
    }

    // Amedo 2026-10-02
    private static (byte[] Rgba, int W, int H)? LoadHd(string dir, string key, int w, int h)
    {
        string path = Path.Combine(dir, key + ".png");
        if (!File.Exists(path) || Texture2D.LoadRgba(path, out int hw, out int hh) is not { } data) return null;
        if (hw <= 0 || hh <= 0) return null;
        HdLog?.Invoke($"[hd] {key}: {w}x{h} -> {hw}x{hh}");
        return (data, hw, hh);
    }

    // Amedo 2026-10-02
    private static void DumpTexture(string dir, string key, byte[] rgba, int w, int h)
    {
        string path = Path.Combine(dir, key + ".png");
        if (File.Exists(path)) return;
        try
        {
            Directory.CreateDirectory(dir);
            using var fs = new FileStream(path, FileMode.CreateNew);
            new StbImageWriteSharp.ImageWriter().WritePng(rgba, w, h, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, fs);
        }
        catch (IOException) { }
    }

    private static Dictionary<uint, PatrolPath> ExtractPaths(PS2AnyTwinsanityRM2 rm2)
    {
        var map = new Dictionary<uint, PatrolPath>();

        for (int lid = Constants.LEVEL_LAYOUT_1_SECTION;
             lid <= Constants.LEVEL_LAYOUT_8_SECTION; lid++)
        {
            var layout  = rm2.GetItem<BaseTwinSection>((uint)lid);
            var pathSec = layout?.GetItem<BaseTwinSection>((uint)Constants.LAYOUT_PATHS_SECTION);
            if (pathSec is null) continue;

            for (int i = 0; i < pathSec.GetItemsAmount(); i++)
            {
                if (pathSec.GetItem(i) is PS2AnyPath path)
                {
                    var patrol = new PatrolPath();
                    patrol.Points = path.PointList
                        .Select(v => new SysVec3(v.X, v.Y, v.Z) * INV_SCALE)
                        .ToList();
                    map[path.GetID()] = patrol;
                }
            }
        }
        return map;
    }

    private static void ImportInstances(PS2AnyTwinsanityRM2 rm2,
                                        Entity root,
                                        Dictionary<uint, PatrolPath> pathMap)
    {
        var instRoot = new Entity("Instances");
        root.AddChild(instRoot);

        for (int lid = Constants.LEVEL_LAYOUT_1_SECTION;
             lid <= Constants.LEVEL_LAYOUT_8_SECTION; lid++)
        {
            var layout  = rm2.GetItem<BaseTwinSection>((uint)lid);
            var instSec = layout?.GetItem<BaseTwinSection>((uint)Constants.LAYOUT_INSTANCES_SECTION);
            if (instSec is null) continue;

            for (int i = 0; i < instSec.GetItemsAmount(); i++)
            {
                if (instSec.GetItem(i) is not PS2AnyInstance inst) continue;

                var e = ImportInstance(inst, instRoot, pathMap, instSec);
                if (IsNeutered(inst)) e.Add(new DeletedInstance()); // Amedo 2026-11-28
            }
        }
    }

    // Amedo
    public static bool IsNeutered(PS2AnyInstance inst) =>
        inst.StateFlags == 0 && inst.OnSpawnHeaderScriptID == 0xFFFF && inst.ParamList1.Count == 0 && inst.ParamList2.Count == 0 &&
        inst.ParamList3.Count == 0 && inst.Instances.Count == 0 && inst.Positions.Count == 0 && inst.Paths.Count == 0;

    // Amedo 2026-12-07
    public static Matrix4x4 InstanceMatrix(PS2AnyInstance inst)
    {
        float rx = inst.RotationX.GetRotation() * MathF.PI / 180f;
        float ry = inst.RotationY.GetRotation() * MathF.PI / 180f;
        float rz = inst.RotationZ.GetRotation() * MathF.PI / 180f;
        var pos = new SysVec3(inst.Position.X, inst.Position.Y, inst.Position.Z) * INV_SCALE;
        return Matrix4x4.CreateScale(SysVec3.One) *
               Matrix4x4.CreateRotationX(rx) *
               Matrix4x4.CreateRotationY(ry) *
               Matrix4x4.CreateRotationZ(rz) *
               Matrix4x4.CreateTranslation(pos);
    }

    public static Entity ImportInstance(PS2AnyInstance inst, Entity parent,
                                       Dictionary<uint, PatrolPath> pathMap,
                                       BaseTwinSection section,
                                       bool isUserAdded = false)
    {
        var e = new Entity($"Inst_{inst.GetID():X4}");

        e.Transform.Position = new SysVec3(inst.Position.X, inst.Position.Y, inst.Position.Z) * INV_SCALE;
        e.Transform.Scale    = SysVec3.One;
        e.Transform.LocalMatrix = InstanceMatrix(inst);

        parent.AddChild(e);

        if (inst.Paths.Count > 0)
        {
            var firstPathId = (uint)inst.Paths[0];
            if (pathMap.TryGetValue(firstPathId, out var patrol) && patrol.Count >= 2)
            {
                var enemy = e.Add(new StealthEnemy());
                enemy.Patrol         = patrol;
                enemy.DetectionRange = 18f;
                enemy.AlertRange     = 6f;
                enemy.ChaseRange     = 35f;
            }
        }

        e.Add(new InstanceData
        {
            ObjectId         = inst.ObjectId,
            StateFlags       = inst.StateFlags,
            OnSpawnScriptId  = inst.OnSpawnHeaderScriptID,
            LinkedPaths      = inst.Paths.Select(p => (uint)p).ToList(),
            LinkedInstances  = inst.Instances.Select(p => (uint)p).ToList(),
            Source           = inst,
            Section          = section,
            IsUserAdded      = isUserAdded,
        });

        return e;
    }
}

public sealed class CollisionMesh : CrashEngine.Core.Component
{
}

// Amedo 2026-11-28
public sealed class DeletedInstance : CrashEngine.Core.Component
{
}

public sealed class SceneryTile : CrashEngine.Core.Component
{
    public Twinsanity.TwinsanityInterchange.Common.Matrix4 Source { get; set; } = null!;

    public Twinsanity.TwinsanityInterchange.Common.ScenerySubtypes.TwinSceneryBaseType Node { get; set; } = null!;
    public uint SourceId { get; set; }
    public bool IsLod { get; set; }
}

public sealed class LinkedSceneryLink : CrashEngine.Core.Component
{
    public Twinsanity.TwinsanityInterchange.Common.TwinChunkLink Source { get; set; } = null!;
}

public sealed class LoadWallMarker : CrashEngine.Core.Component
{
    public Twinsanity.TwinsanityInterchange.Common.TwinChunkLink Source { get; set; } = null!;
}

public sealed class LoadZoneBoxMarker : CrashEngine.Core.Component
{
    public Twinsanity.TwinsanityInterchange.Common.TwinChunkLink Link { get; set; } = null!;
    public Twinsanity.TwinsanityInterchange.Common.TwinChunkLinkBoundingBoxBuilder Box { get; set; } = null!;
}

public sealed class SkydomeMarker : CrashEngine.Core.Component
{
    public float Brightness = 1f;
    public float BakedBrightness = 1f;
    public Dictionary<object, List<Twinsanity.TwinsanityInterchange.Common.Vector4>>? BaseColors;
}

public sealed class ParticleEmitterMarker : CrashEngine.Core.Component
{
    public Twinsanity.TwinsanityInterchange.Common.Particles.TwinParticleEmitter Source { get; set; } = null!;
}

public sealed class TriggerMarker : CrashEngine.Core.Component
{
    public PS2AnyTrigger Source { get; set; } = null!;
    public BaseTwinSection? Layout { get; set; } // Amedo 2026-11-29
    public BaseTwinSection? InstanceSection => Layout?.GetItem<BaseTwinSection>((uint)Constants.LAYOUT_INSTANCES_SECTION); // Amedo 2026-11-29
}
public sealed class CameraMarker : CrashEngine.Core.Component
{
    public PS2AnyCamera Source { get; set; } = null!;
}

public sealed class PositionMarker : CrashEngine.Core.Component
{
    public PS2AnyPosition Source { get; set; } = null!;
}
public sealed class AiPositionMarker : CrashEngine.Core.Component
{
    public PS2AnyAIPosition Source { get; set; } = null!;
}
// Amedo 2026-09-19
public sealed class SceneryLightMarker : CrashEngine.Core.Component
{
    public Twinsanity.TwinsanityInterchange.Common.Lights.Light Source { get; set; } = null!;
    public bool IsNegative { get; set; }
}

public sealed class InstanceData : CrashEngine.Core.Component
{
    public ushort     ObjectId        { get; set; }
    public uint       StateFlags      { get; set; }
    public ushort     OnSpawnScriptId { get; set; }
    public List<uint> LinkedPaths     { get; set; } = new();
    public List<uint> LinkedInstances { get; set; } = new();

    public bool        IsUserAdded    { get; set; }

    public bool?       ShadowOverride { get; set; } // Amedo 2026-09-28
    public uint?       RuntimeFlags   { get; set; } // Amedo 2026-10-01
    public bool?       RuntimeDrawn   { get; set; } // Amedo 2026-12-03
    public uint?       RuntimeMetric  { get; set; } // Amedo 2026-12-03
    public GameShadowShape?[]? RuntimeShadowSlots { get; set; } // Amedo
    public int         RuntimeShadowActive { get; set; } // Amedo

    public Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Layout.PS2AnyInstance Source { get; set; } = null!;

    public Twinsanity.TwinsanityInterchange.Implementations.Base.BaseTwinSection Section { get; set; } = null!;

    
}

public sealed class ChunkSource : CrashEngine.Core.Component
{
    public Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2AnyTwinsanityRM2  Rm2 { get; set; } = null!;
    public Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2AnyTwinsanitySM2? Sm2 { get; set; }
    public string  Rm2Path { get; set; } = "";
    public string? Sm2Path { get; set; }

    public Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2AnyTwinsanityRM2? GlobalRm2 { get; set; }

    public Dictionary<uint, Texture2D> GlobalTexCache { get; set; } = new();

    public bool GlobalRm2Dirty { get; set; }

    public Dictionary<uint, Texture2D> TexCache { get; set; } = new();

    public Dictionary<uint, Texture2D> SceneryTexCache { get; set; } = new();

    public object? MeshTables { get; set; }

    public object? SceneryTables { get; set; }

    public HashSet<uint>? HudIconTextures { get; set; } // Amedo 2026-11-21

    public Dictionary<uint, TransplantRecord> Transplants { get; } = new();

    public Dictionary<uint, MeshDecoder.FullTransplantRecord> FullTransplants { get; } = new();

    public Dictionary<uint, MeshDecoder.SceneryBakeRecord> SceneryBakes { get; } = new();

    // Amedo 2026-12-03
    public bool HasObject(ushort objectId) =>
        Rm2?.GetItem<Twinsanity.TwinsanityInterchange.Implementations.Base.BaseTwinSection>((uint)Twinsanity.TwinsanityInterchange.Enumerations.Constants.LEVEL_CODE_SECTION)
            ?.GetItem<Twinsanity.TwinsanityInterchange.Implementations.Base.BaseTwinSection>((uint)Twinsanity.TwinsanityInterchange.Enumerations.Constants.CODE_GAME_OBJECTS_SECTION)
            ?.GetItem<Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyObject>(objectId) is not null;

    // Amedo 2026-12-03
    public static object? MeshTablesFor(CrashEngine.Core.Entity parent, ushort objectId)
    {
        ChunkSource? near = null;
        for (var e = parent; e is not null && near is null; e = e.Parent) near = e.Get<ChunkSource>();
        if (near is null || near.HasObject(objectId)) return near?.MeshTables;
        var root = parent;
        while (root.Parent is not null) root = root.Parent;
        var stack = new Stack<CrashEngine.Core.Entity>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var e = stack.Pop();
            if (e.Get<ChunkSource>() is { MeshTables: { } tables } src && src.HasObject(objectId)) return tables;
            foreach (var c in e.Children)
                if (!c.Has<InstanceData>()) stack.Push(c);
        }
        return near.MeshTables;
    }
}
