using CrashEngine.Assets.Modern;
using CrashEngine.Core;
using CrashEngine.Renderer;
using Silk.NET.OpenGL;
using System.Numerics;
using System.Text.Json;

namespace CrashEngine.Importer;

// Amedo 2026-11-22
public sealed record ModernSceneryLink(string File, string Name, float[] Position, float[] Rotation, float[] Scale);

// Amedo 2026-11-22
public static class ModernSceneryLinks
{
    private const string Extension = ".scenery.json";

    public static string PathFor(string modernDir, string level) => Path.Combine(modernDir, level + Extension);

    public static List<ModernSceneryLink> Read(string path) =>
        File.Exists(path) ? JsonSerializer.Deserialize<List<ModernSceneryLink>>(File.ReadAllText(path)) ?? new() : new();

    public static void Write(string path, IReadOnlyList<ModernSceneryLink> links)
    {
        if (links.Count == 0)
        {
            if (File.Exists(path)) File.Delete(path);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(links, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static ModernSceneryLink LinkOf(Entity entity)
    {
        var t = entity.Transform;
        return new ModernSceneryLink(entity.Get<ModernSceneryRoot>()!.File, entity.Name, [t.Position.X, t.Position.Y, t.Position.Z],
            [t.Rotation.X, t.Rotation.Y, t.Rotation.Z, t.Rotation.W], [t.Scale.X, t.Scale.Y, t.Scale.Z]);
    }

    public static int AttachAll(GL gl, Entity chunkRoot, string modernDir, string level, Action<string> log)
    {
        List<ModernSceneryLink> links;
        string path = PathFor(modernDir, level);
        try { links = Read(path); }
        catch (Exception ex) { log($"Modern scenery: {Path.GetFileName(path)} unreadable ({ex.Message})."); return 0; }

        int attached = 0;
        foreach (var link in links)
        {
            string file = Path.Combine(modernDir, link.File);
            var data = File.Exists(file) ? ModernSceneryImporter.Import(file, out _) : null;
            if (data is null) { log($"Modern scenery: {link.File} is missing or unreadable, so it was not loaded."); continue; }
            var entity = ModernSceneryRoot.Build(gl, data, link.File, link.Name);
            Place(entity, link); // Amedo 2026-11-22
            chunkRoot.AddChild(entity);
            attached++;
        }
        return attached;
    }

    // Amedo 2026-11-22
    public static int BeginAttach(ModernSceneryLoad load, GL gl, Entity chunkRoot, string modernDir, string level, Action<string> log)
    {
        List<ModernSceneryLink> links;
        string path = PathFor(modernDir, level);
        try { links = Read(path); }
        catch (Exception ex) { log($"Modern scenery: {Path.GetFileName(path)} unreadable ({ex.Message})."); return 0; }

        foreach (var link in links)
        {
            string file = Path.Combine(modernDir, link.File);
            load.Add(gl, link.File, () =>
            {
                if (!File.Exists(file)) throw new FileNotFoundException("the file is missing");
                return (ModernSceneryImporter.Import(file, out string error) ?? throw new InvalidDataException(error), link.File, link.Name);
            }, (entity, _) =>
            {
                Place(entity, link);
                chunkRoot.AddChild(entity);
                return true;
            }, link);
        }
        return links.Count;
    }

    // Amedo 2026-11-22
    private static void Place(Entity entity, ModernSceneryLink link)
    {
        entity.Transform.Position = new Vector3(link.Position[0], link.Position[1], link.Position[2]);
        entity.Transform.Rotation = new Quaternion(link.Rotation[0], link.Rotation[1], link.Rotation[2], link.Rotation[3]);
        entity.Transform.Scale = new Vector3(link.Scale[0], link.Scale[1], link.Scale[2]);
    }
}

// Amedo 2026-11-22
public sealed class ModernSceneryLoad
{
    private sealed record Built(Entity Entity, ModernScenery Data);

    private sealed class Item
    {
        public required string Name;
        public required Task<Built> Build;
        public required GpuUploadQueue Uploads;
        public required Func<Entity, ModernScenery, bool> Attach;
        public Action<ModernScenery>? Done;
        public ModernSceneryLink? Link;
        public bool Attached;
    }

    private readonly List<Item> _items = new();
    private readonly Action<string> _log;

    public ModernSceneryLoad(Action<string> log) => _log = log;

    public bool Finished => _items.Count == 0;
    public IEnumerable<ModernSceneryLink> PendingLinks => _items.Where(i => !i.Attached && i.Link is not null).Select(i => i.Link!);

    public void Add(GL gl, string name, Func<(ModernScenery Data, string File, string Name)> read,
                    Func<Entity, ModernScenery, bool> attach, ModernSceneryLink? link = null, Action<ModernScenery>? done = null)
    {
        var uploads = new GpuUploadQueue();
        var build = Task.Run(() =>
        {
            Entity entity;
            ModernScenery data;
            using (uploads.Begin())
            {
                var (d, file, shown) = read();
                data = d;
                entity = ModernSceneryRoot.Build(gl, d, file, shown);
            }
            uploads.Warm();
            return new Built(entity, data);
        });
        _items.Add(new Item { Name = name, Build = build, Uploads = uploads, Attach = attach, Link = link, Done = done });
    }

    public bool Step(double budgetMs)
    {
        while (_items.Count > 0)
        {
            var item = _items[0];
            if (!item.Build.IsCompleted) return false;
            if (!item.Build.IsCompletedSuccessfully)
            {
                _items.RemoveAt(0);
                item.Uploads.DisposeAll();
                _log($"Modern scenery: {item.Name} was not loaded ({item.Build.Exception?.GetBaseException().Message}).");
                continue;
            }
            var (entity, data) = item.Build.Result;
            if (!item.Attached)
            {
                if (!Try(item, () => item.Attach(entity, data)))
                {
                    _items.RemoveAt(0);
                    item.Uploads.DisposeAll();
                    continue;
                }
                item.Attached = true;
            }
            bool uploaded = item.Uploads.Upload(budgetMs);
            int waiting = entity.Get<ModernSceneryRoot>()?.RevealReady() ?? 0;
            if (!uploaded || waiting > 0) return false;
            _items.RemoveAt(0);
            if (item.Done is { } done) Try(item, () => { done(data); return true; });
        }
        return true;
    }

    private bool Try(Item item, Func<bool> action)
    {
        try { return action(); }
        catch (Exception ex)
        {
            _log($"Modern scenery: {item.Name}: {ex.GetType().Name}: {ex.Message}");
            return false;
        }
    }

    public void Cancel()
    {
        foreach (var item in _items)
        {
            if (item.Attached) item.Build.Result.Entity.Active = false;
            if (item.Build.IsCompleted) item.Uploads.DisposeAll();
            else item.Build.ContinueWith(_ => item.Uploads.DisposeAll());
        }
        _items.Clear();
    }
}
