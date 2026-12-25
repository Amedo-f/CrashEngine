using Twinsanity.TwinsanityInterchange.Common.AgentLab;
using Twinsanity.TwinsanityInterchange.Common.Lights;
using Twinsanity.TwinsanityInterchange.Common.ScenerySubtypes;
using Twinsanity.TwinsanityInterchange.Enumerations;
using Twinsanity.TwinsanityInterchange.Implementations.Base;
using Twinsanity.TwinsanityInterchange.Implementations.PS2;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.Graphics;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Layout;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.SM2;
using Twinsanity.TwinsanityInterchange.Interfaces;
using Twinsanity.TwinsanityInterchange.Interfaces.Items;
using Twinsanity.TwinsanityInterchange.Interfaces.Items.SM;
using TVec4 = Twinsanity.TwinsanityInterchange.Common.Vector4;

namespace CrashEngine.Importer;

// Amedo 2026-12-20
public static class SceneFromScratch
{
    public const uint CrashObjectId    = 0x0000;
    public const uint MusicObjectId    = 0x013C;
    public const uint AmbienceObjectId = 0x02F5;
    public const uint NoFogColor       = 6;

    public static (PS2AnyTwinsanityRM2 Rm2, PS2AnyTwinsanitySM2 Sm2) Build(PS2AnyTwinsanityRM2 donor, string scenePath, List<string> log)
    {
        var objects = new[] { CrashObjectId, MusicObjectId, AmbienceObjectId };
        var rm2 = new PS2AnyTwinsanityRM2();
        foreach (int id in new[] { 11, 10, 8, 9, 0, 1, 2, 3, 4, 5, 6, 7 })
        {
            if (id is >= 3 and <= 7) { rm2.AddItem(EmptyItem((uint)id)); continue; }
            var item = Make(rm2, (uint)id);
            if (item is BaseTwinSection s)
            {
                int parts = id == Constants.LEVEL_CODE_SECTION ? 13 : 9;
                for (uint p = 0; p < parts; p++)
                    s.AddItem(id == Constants.LEVEL_CODE_SECTION && p == 5 ? EmptyItem(p) : Make(s, p));
            }
            rm2.AddItem(item);
        }
        var coll = rm2.GetItem<PS2AnyCollisionData>((uint)Constants.LEVEL_COLLISION_ITEM);
        coll.UnkInt = donor.GetItem<PS2AnyCollisionData>((uint)Constants.LEVEL_COLLISION_ITEM).UnkInt;

        var copier = new Copier(donor, rm2, log);
        foreach (uint oid in objects) copier.Object(oid);

        var layout = (BaseTwinSection)rm2.GetItem<ITwinItem>(0);
        var instances = Part(layout, Constants.LAYOUT_INSTANCES_SECTION);
        foreach (uint oid in objects)
        {
            var (srcLayout, srcInst) = FindInstance(donor, oid);
            if (srcInst is null) { log.Add($"object {oid:X4}: no instance of it in the donor"); continue; }
            var inst = Clone(srcInst, (uint)instances.GetItemsAmount());
            inst.Instances.Clear();
            inst.Positions = inst.Positions.Select(p => CopyLayoutItem(srcLayout!, layout, Constants.LAYOUT_POSITIONS_SECTION, p)).ToList();
            inst.Paths = inst.Paths.Select(p => CopyLayoutItem(srcLayout!, layout, Constants.LAYOUT_PATHS_SECTION, p)).ToList();
            var pos = inst.Position;
            pos.X = 0f; pos.Y = oid == CrashObjectId ? 1f : 4f + instances.GetItemsAmount(); pos.Z = 0f;
            inst.Position = pos;
            instances.AddItem(inst);
        }
        var donorSurfaces = Part((BaseTwinSection)donor.GetItem<ITwinItem>(0), Constants.LAYOUT_SURFACES_SECTION);
        if (donorSurfaces.GetItemsAmount() > 0)
        {
            var surface = Clone((PS2AnyCollisionSurface)donorSurfaces.GetItem(0), 0);
            Part(layout, Constants.LAYOUT_SURFACES_SECTION).AddItem(surface);
            foreach (var sound in new[] { surface.StepSoundId1, surface.StepSoundId2, surface.LandSoundId1, surface.LandSoundId2, surface.UnkSoundId })
                if (sound != 0 && sound != 0xFFFF) copier.Sound(sound);
        }

        var sm2 = new PS2AnyTwinsanitySM2();
        foreach (int id in new[] { 6, 0, 1, 2, 3, 4, 5 })
        {
            var item = id is 1 or 2 or 3 ? EmptyItem((uint)id) : Make(sm2, (uint)id);
            if (item is BaseTwinSection s) for (uint p = 0; p < 9; p++) s.AddItem(Make(s, p));
            if (item is PS2AnyScenery scenery)
            {
                scenery.Name = scenePath.Replace('/', '\\').ToLowerInvariant();
                scenery.FogColor = NoFogColor;
                AddDefaultLights(scenery);
                scenery.Sceneries.Add(TwinSceneryRoot.CreateEmpty(scenery.AmbientLights.Count + scenery.DirectionalLights.Count, PS2AnyScenery.EmptyRootHalf));
            }
            sm2.AddItem(item);
        }
        return (rm2, sm2);
    }

    public static void AddDefaultLights(PS2AnyScenery scenery)
    {
        scenery.HasLighting = true;
        if (scenery.AmbientLights.Count == 0)
            scenery.AmbientLights.Add(new AmbientLight { UnkData = 0x100, Radius = 4.5f, Color = new TVec4(1f / 3, 1f / 3, 1f / 3, 0f) });
        if (scenery.DirectionalLights.Count == 0)
        {
            var dir = System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(0.38f, 0.82f, 0.43f));
            scenery.DirectionalLights.Add(new DirectionalLight
                { UnkData = 0x101, Radius = 5f, Color = new TVec4(1f / 3, 1f / 3, 1f / 3, 0f), UnkVec3 = new TVec4(dir.X, dir.Y, dir.Z, 0f) });
        }
    }

    private static ITwinItem Make(ITwinSection parent, uint id)
    {
        var item = (ITwinItem)Activator.CreateInstance(((BaseTwinSection)parent).IdToClass(id))!;
        item.SetID(id);
        return item;
    }

    private static BaseTwinItem EmptyItem(uint id)
    {
        var item = new BaseTwinItem();
        item.SetID(id);
        return item;
    }

    private static BaseTwinSection Part(BaseTwinSection layout, int kind) => (BaseTwinSection)layout.GetItem<ITwinItem>((uint)kind);

    private static (BaseTwinSection?, PS2AnyInstance?) FindInstance(PS2AnyTwinsanityRM2 rm2, uint objectId)
    {
        for (uint l = 0; l < 8; l++)
            if (rm2.GetItem<ITwinItem>(l) is BaseTwinSection layout && layout.GetItem<ITwinItem>((uint)Constants.LAYOUT_INSTANCES_SECTION) is BaseTwinSection instances)
                for (int i = 0; i < instances.GetItemsAmount(); i++)
                    if (instances.GetItem(i) is PS2AnyInstance inst && inst.ObjectId == objectId) return (layout, inst);
        return (null, null);
    }

    private static ushort CopyLayoutItem(BaseTwinSection fromLayout, BaseTwinSection toLayout, int kind, ushort id)
    {
        var item = Part(fromLayout, kind).GetItem<ITwinItem>(id);
        if (item is null) return id;
        var to = Part(toLayout, kind);
        uint newId = (uint)to.GetItemsAmount();
        to.AddItem(Clone(item, newId));
        return (ushort)newId;
    }

    private static T Clone<T>(T item, uint id) where T : ITwinItem
    {
        BlankSceneTemplate.PrepSkinsForWrite(new Holder(item));
        using var ms = new MemoryStream();
        using (var writer = new BinaryWriter(ms, System.Text.Encoding.Default, true)) item.Write(writer);
        ms.Position = 0;
        var copy = (T)Activator.CreateInstance(item.GetType())!;
        using (var reader = new BinaryReader(ms)) copy.Read(reader, (int)ms.Length);
        if (item is PS2AnySound sound && copy is PS2AnySound soundCopy) soundCopy.Sound = (byte[])sound.Sound.Clone();
        copy.SetID(id);
        return copy;
    }

    private sealed class Holder : BaseTwinSection
    {
        public Holder(ITwinItem item) { AddItem(item); }
    }

    private sealed class Copier(PS2AnyTwinsanityRM2 from, PS2AnyTwinsanityRM2 to, List<string> log)
    {
        private readonly HashSet<uint> _objects = new();

        private BaseTwinSection From(int top, int k) => (BaseTwinSection)((BaseTwinSection)from.GetItem<ITwinItem>((uint)top)).GetItem<ITwinItem>((uint)k);
        private BaseTwinSection To(int top, int k) => (BaseTwinSection)((BaseTwinSection)to.GetItem<ITwinItem>((uint)top)).GetItem<ITwinItem>((uint)k);
        private BaseTwinSection Code(bool source, int k) => source ? From(Constants.LEVEL_CODE_SECTION, k) : To(Constants.LEVEL_CODE_SECTION, k);
        private BaseTwinSection Gfx(bool source, int k) => source ? From(Constants.LEVEL_GRAPHICS_SECTION, k) : To(Constants.LEVEL_GRAPHICS_SECTION, k);

        public void Object(uint first)
        {
            var queue = new Queue<uint>();
            queue.Enqueue(first);
            int unknown = 0;
            while (queue.Count > 0)
            {
                uint id = queue.Dequeue();
                if (!_objects.Add(id)) continue;
                var obj = Code(true, Constants.CODE_GAME_OBJECTS_SECTION).GetItem<PS2AnyObject>(id);
                if (obj is null) { log.Add($"object {id:X4} not in the donor"); continue; }
                Copy(Code(true, Constants.CODE_GAME_OBJECTS_SECTION), Code(false, Constants.CODE_GAME_OBJECTS_SECTION), id);
                foreach (var x in obj.ObjectSlots.Concat(obj.RefObjects)) if (x != 0xFFFF) queue.Enqueue(x);
                foreach (var x in obj.OGISlots.Concat(obj.RefOGIs)) if (x != 0xFFFF) Ogi(x);
                foreach (var x in obj.AnimationSlots.Concat(obj.RefAnimations)) if (x != 0xFFFF) Copy(Code(true, 2), Code(false, 2), x);
                foreach (var x in obj.BehaviourSlots.Concat(obj.RefBehaviours)) if (x != 0xFFFF) Behaviour(x);
                foreach (var x in obj.SoundSlots.Concat(obj.RefSounds)) if (x != 0xFFFF) Sound(x);
                foreach (var x in obj.RefCodeModels) Copy(Code(true, 4), Code(false, 4), x);
                unknown += obj.RefUnknowns.Count;
            }
            if (unknown > 0) log.Add($"object {first:X4}: {unknown} reference(s) of the unknown kind not followed");
        }

        public void Sound(uint id)
        {
            for (int k = 6; k <= 12; k++)
                if (Code(true, k) is { } sounds && sounds.ContainsItem(id)) Copy(sounds, Code(false, k), id);
        }

        private void Ogi(uint id)
        {
            if (!Copy(Code(true, 3), Code(false, 3), id)) return;
            var ogi = Code(true, 3).GetItem<PS2AnyOGI>(id);
            foreach (var rigid in ogi.RigidModelIds) RigidModel(rigid);
            if (ogi.SkinID != 0 && Copy(Gfx(true, 4), Gfx(false, 4), ogi.SkinID))
                foreach (var sub in Gfx(true, 4).GetItem<PS2AnySkin>(ogi.SkinID).SubSkins) Material(sub.Material);
            if (ogi.BlendSkinID != 0 && Copy(Gfx(true, 5), Gfx(false, 5), ogi.BlendSkinID))
                foreach (var sub in Gfx(true, 5).GetItem<PS2AnyBlendSkin>(ogi.BlendSkinID).SubBlends) Material(sub.Material);
        }

        private void RigidModel(uint id)
        {
            if (!Copy(Gfx(true, 3), Gfx(false, 3), id)) return;
            var rigid = Gfx(true, 3).GetItem<PS2AnyRigidModel>(id);
            Copy(Gfx(true, 2), Gfx(false, 2), rigid.Model);
            foreach (var m in rigid.Materials) Material(m);
        }

        private void Material(uint id)
        {
            if (id == 0 || !Copy(Gfx(true, 1), Gfx(false, 1), id)) return;
            foreach (var shader in Gfx(true, 1).GetItem<PS2AnyMaterial>(id).Shaders)
                if (shader.TextureId != 0) Copy(Gfx(true, 0), Gfx(false, 0), shader.TextureId);
        }

        private void Behaviour(uint id)
        {
            if (!Copy(Code(true, 1), Code(false, 1), id)) return;
            if (Code(true, 1).GetItem<ITwinItem>(id) is TwinBehaviourStarter starter)
                foreach (var assigner in starter.Assigners) if (assigner.Behaviour != 0) Behaviour((uint)assigner.Behaviour);
        }

        private bool Copy(BaseTwinSection source, BaseTwinSection dest, uint id)
        {
            if (dest.ContainsItem(id)) return false;
            var item = source.GetItem<ITwinItem>(id);
            if (item is null) { log.Add($"{source.GetType().Name} {id:X}: not in the donor"); return false; }
            dest.AddItem(Clone(item, id));
            return true;
        }
    }
}
