using CrashEngine.Core;
using CrashEngine.Importer;
using TwinVec4 = Twinsanity.TwinsanityInterchange.Common.Vector4;
using PS2AnyObject = Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyObject;
using TwinConstants = Twinsanity.TwinsanityInterchange.Enumerations.Constants;
using PS2AnyTwinsanityRM2 = Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2AnyTwinsanityRM2;

namespace CrashLauncher;

// Amedo 2026-12-20
public sealed partial class GameScene : Scene
{
    private const string DjSourceLevel = @"Levels\Earth\Hub\beach";

    private static bool IsDjObject(PS2AnyTwinsanityRM2 rm2, ushort objectId) =>
        MeshDecoder.CodeSection(rm2, TwinConstants.CODE_GAME_OBJECTS_SECTION) is { } objects && objects.ContainsItem(objectId) &&
        objects.GetItem<PS2AnyObject>(objectId).RefBehaviours.Contains((ushort)DjDefaultBehaviourId);

    private void AddDj()
    {
        var chunkRoot   = Roots.FirstOrDefault(r => r.Has<ChunkSource>());
        var chunkSource = chunkRoot?.Get<ChunkSource>();
        if (chunkRoot is null || chunkSource?.Rm2 is null) { _browser.Log("Add DJ: no level currently loaded."); return; }

        var existing = AllEntities(chunkRoot).FirstOrDefault(e => e.Get<InstanceData>() is { } d && IsDjObject(chunkSource.Rm2, d.ObjectId));
        if (existing is not null)
        {
            SelectClicked(existing, false);
            _browser.Log("Add DJ: this level already has its DJ (one DJ plays a level's music); selected it. Its music is in the Inspector under DJ Music.");
            return;
        }

        try
        {
            using var pkg = PackageReader.Open(_extractedRoot);
            using var stream = pkg.OpenByPath(DjSourceLevel + ".rm2")
                ?? throw new FileNotFoundException($"'{DjSourceLevel}.rm2' not found in the package.");
            var sourceRm2 = new PS2AnyTwinsanityRM2();
            using (var reader = new BinaryReader(stream))
                sourceRm2.Read(reader, (int)stream.Length);

            var rec = MeshDecoder.TransplantObjectFull(Engine.Instance.GL, chunkSource.Rm2, chunkSource.MeshTables,
                chunkSource.TexCache, sourceRm2, SceneFromScratch.MusicObjectId, out string log);
            if (rec is null) { _browser.Log($"Add DJ: {log}"); return; }
            chunkSource.FullTransplants[rec.RootObjectId] = rec;

            var section = FindInstanceSection(chunkRoot, chunkSource);
            if (section is null) { _browser.Log("Add DJ: this level has no instances section to add to."); return; }

            var srcInst = FindLayoutInstance(sourceRm2, c => c.ObjectId == SceneFromScratch.MusicObjectId);
            var inst = NewInstance(new TwinVec4(0f, 0f, 0f, 1f), rec.RootObjectId, srcInst, 0);
            var newEntity = AddOrReuseInstance(section, inst, InstancesRoot(chunkRoot), chunkSource);
            SelectClicked(newEntity, false);
            _browser.Log($"Add DJ: {log} Placed at the world origin (0,0,0), playing the beach's music; pick the level's music in the Inspector " +
                         "under DJ Music. Save Chunk to keep it.");
        }
        catch (Exception ex) { _browser.Log($"Add DJ failed: {ex.Message}"); }
    }
}
