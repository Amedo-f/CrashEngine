using CrashEngine.Core;
using CrashEngine.Importer;
using CrashEngine.Renderer;
using System.Numerics;
using TwinVec4 = Twinsanity.TwinsanityInterchange.Common.Vector4;
using BaseTwinSection = Twinsanity.TwinsanityInterchange.Implementations.Base.BaseTwinSection;
using BaseTwinItem = Twinsanity.TwinsanityInterchange.Implementations.Base.BaseTwinItem;
using TwinConstants = Twinsanity.TwinsanityInterchange.Enumerations.Constants;
using TriggerActivatorObjects = Twinsanity.TwinsanityInterchange.Enumerations.Enums.TriggerActivatorObjects;
using CameraType = Twinsanity.TwinsanityInterchange.Interfaces.Items.RM.Layout.ITwinCamera.CameraType;
using PS2AnyTrigger = Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Layout.PS2AnyTrigger;
using PS2AnyCamera = Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Layout.PS2AnyCamera;
using PS2AnyTwinsanityRM2 = Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2AnyTwinsanityRM2;

namespace CrashLauncher;

// Amedo 2026-12-02
public sealed partial class GameScene : Scene
{
    private static readonly Vector4 TriggerMarkerColor = new(0.2f, 0.85f, 0.3f, 0.35f);
    private static readonly Vector4 CameraMarkerColor  = new(0.15f, 0.4f, 0.9f, 0.35f);

    private const uint  NewTriggerHeader       = 0x32;
    private const float NewTriggerInterval     = 0.3f;
    private const uint  NewTriggerExtension    = 0xA;
    private const uint  NewCameraTriggerHeader = 0x00140000;
    private const uint  NewCameraHeader        = (1u << 2) | (1u << 3) | (1u << 7) | (1u << 8);
    private const float NewZoneHalfSize        = 2f;
    private const float NewZoneDistance        = 6f;

    private Entity MakeBoxMarker(Entity parent, string name, TwinVec4 pos, TwinVec4 scale, Vector4 color, Texture2D? icon = null, TwinVec4? rotation = null)
    {
        var e = new Entity(name);
        e.Transform.Position = new Vector3(pos.X, pos.Y, pos.Z);
        var sc = new Vector3(MathF.Max(scale.X, 0.05f), MathF.Max(scale.Y, 0.05f), MathF.Max(scale.Z, 0.05f));
        e.Transform.Scale = sc;
        if (rotation is not null) e.Transform.Rotation = BoxMarkerRotation(rotation.Value);

        var fillEnt = new Entity($"{name}_fill");
        var fillRdr = fillEnt.Add(new DirectCubeRenderer { Mesh = _boxZoneMesh, Color = color });
        fillRdr.Mat.AlphaBlend = true;
        fillRdr.Mat.DepthWrite = false;
        e.AddChild(fillEnt);

        var edgeEnt = new Entity($"{name}_edge");
        var edgeRdr = edgeEnt.Add(new DirectCubeRenderer { Mesh = _boxZoneWireMesh, Color = new Vector4(color.X, color.Y, color.Z, 1f) });
        edgeRdr.Mat.DepthWrite = false;
        e.AddChild(edgeEnt);

        if (icon is not null)
        {
            var iconEnt = new Entity($"{name}_icon");
            iconEnt.Transform.Position = new Vector3(pos.X, pos.Y + sc.Y, pos.Z);
            const float iconWorldSize = 0.9f;
            iconEnt.Transform.Scale = new Vector3(iconWorldSize, iconWorldSize, iconWorldSize);
            var iconRdr = iconEnt.Add(new DirectCubeRenderer { Mesh = _quadMesh, Color = Vector4.One });
            iconRdr.Mat.Albedo          = icon;
            iconRdr.Mat.AlphaBlend      = true;
            iconRdr.Mat.BillboardRender = true;
            iconRdr.Mat.Culling         = Material.CullMode.Both;
            iconRdr.Mat.DepthWrite      = false;
            parent.AddChild(iconEnt);
        }

        parent.AddChild(e);
        return e;
    }

    public void AddTriggerHere()
    {
        var chunkRoot = Roots.FirstOrDefault(r => r.Has<ChunkSource>());
        if (chunkRoot?.Get<ChunkSource>()?.Rm2 is not { } rm2 || _triggersRoot is null) { _browser.Log("Add Trigger: no level loaded."); return; }
        var owner = SingleSelectedInstance();
        var inst = owner?.Get<InstanceData>();
        var rec = new LayoutEditRecorder();
        if (ZoneSection(rm2, inst is not null ? InstanceLayoutOf(inst.Source) : null, TwinConstants.LAYOUT_TRIGGERS_SECTION, rec) is not var (layout, section))
        { _browser.Log("Add Trigger: this level has no layout to add to."); return; }
        rec.Section(section);

        var at = NewZonePlace(owner);
        var trig = new PS2AnyTrigger();
        var t = trig.Trigger;
        t.Header                 = NewTriggerHeader;
        t.ObjectActivatorMask    = TriggerActivatorObjects.PlayableCharacter;
        t.UnkFloat               = NewTriggerInterval;
        t.InstanceExtensionValue = NewTriggerExtension;
        t.Rotation               = new TwinVec4(0f, 0f, 0f, 1f);
        t.Position               = new TwinVec4(at.X, at.Y, at.Z, 1f);
        t.Scale                  = new TwinVec4(NewZoneHalfSize, NewZoneHalfSize, NewZoneHalfSize, 1f);
        if (inst is not null && ReferenceEquals(InstanceLayoutOf(inst.Source), layout)) t.Instances.Add((ushort)inst.Source.GetID());
        trig.SetID(GenerateUniqueInstanceId(section));
        section.AddItem(trig);

        EnsureBoxZoneMesh(Engine.Instance.GL);
        var ent = MakeBoxMarker(_triggersRoot, $"Trigger_{trig.GetID():X4}", t.Position, t.Scale, TriggerMarkerColor, rotation: t.Rotation);
        ent.Add(new TriggerMarker { Source = trig, Layout = layout });
        rec.Added(_triggersRoot, ent);
        _undoStack.Push(rec.Finish(ent));
        _triggersRoot.Active = true; _showTriggers = true;
        SelectNewZone(ent);
        _browser.Log($"Added Trigger 0x{trig.GetID():X4}" + (t.Instances.Count > 0 ? $", linked to {owner!.Name}" : "") +
                     ". It sends nothing yet: in the Inspector tick an event (First Enter...), pick its message, and link the objects that get it. Save Chunk to keep.");
    }

    public void AddCameraTriggerHere()
    {
        var chunkRoot = Roots.FirstOrDefault(r => r.Has<ChunkSource>());
        if (chunkRoot?.Get<ChunkSource>()?.Rm2 is not { } rm2 || _camerasRoot is null) { _browser.Log("Add Camera Trigger: no level loaded."); return; }
        var owner = SingleSelectedInstance();
        var inst = owner?.Get<InstanceData>();
        var rec = new LayoutEditRecorder();
        if (ZoneSection(rm2, inst is not null ? InstanceLayoutOf(inst.Source) : null, TwinConstants.LAYOUT_CAMERAS_SECTION, rec) is not var (_, section))
        { _browser.Log("Add Camera Trigger: this level has no layout to add to."); return; }
        rec.Section(section);

        var at = NewZonePlace(owner);
        var cam = new PS2AnyCamera();
        var t = cam.CamTrigger;
        t.Header                 = NewCameraTriggerHeader;
        t.ObjectActivatorMask    = TriggerActivatorObjects.PlayableCharacter;
        t.UnkFloat               = NewTriggerInterval;
        t.InstanceExtensionValue = NewTriggerExtension;
        t.Rotation               = new TwinVec4(0f, 0f, 0f, 1f);
        t.Position               = new TwinVec4(at.X, at.Y, at.Z, 1f);
        t.Scale                  = new TwinVec4(NewZoneHalfSize * 2f, NewZoneHalfSize * 2f, NewZoneHalfSize * 2f, 1f);
        EmptyZone(cam);
        cam.CameraHeader = NewCameraHeader;
        cam.UnkFloat1    = 1f;
        foreach (int bit in new[] { 2, 3, 7, 8 }) FillEmptyZoneValues(cam, bit);
        cam.TypeIndex1 = CameraType.Null;
        cam.TypeIndex2 = CameraType.Null;
        cam.SetID(GenerateUniqueInstanceId(section));
        section.AddItem(cam);

        EnsureBoxZoneMesh(Engine.Instance.GL);
        var ent = MakeBoxMarker(_camerasRoot, $"Camera_{cam.GetID():X4}", t.Position, t.Scale, CameraMarkerColor, rotation: t.Rotation);
        ent.Add(new CameraMarker { Source = cam });
        rec.Added(_camerasRoot, ent);
        _undoStack.Push(rec.Finish(ent));
        _camerasRoot.Active = true; _showCameras = true;
        SelectNewZone(ent);
        _browser.Log($"Added Camera Trigger 0x{cam.GetID():X4} with the player camera's pitch, distance, field of view and look-at point. " +
                     "Change them in the Inspector (Camera Data). Save Chunk to keep.");
    }

    private static void EmptyZone(PS2AnyCamera c)
    {
        float empty = BitConverter.UInt32BitsToSingle(ZoneEmpty);
        float emptyVector = BitConverter.UInt32BitsToSingle(ZoneEmptyVector);
        c.UnkFloat2 = c.UnkFloat3 = c.UnkFloat4 = c.UnkFloat5 = c.UnkFloat6 = c.UnkFloat7 = c.UnkFloat8 = empty;
        c.UnkInt1 = c.UnkInt2 = c.UnkInt3 = c.UnkInt4 = c.UnkInt5 = c.UnkInt6 = c.UnkInt7 = c.UnkInt8 = c.UnkInt9 = ZoneEmpty;
        c.UnkVector1 = new TwinVec4(emptyVector, emptyVector, emptyVector, emptyVector);
        c.UnkVector2 = new TwinVec4(emptyVector, emptyVector, emptyVector, emptyVector);
    }

    private (BaseTwinSection Layout, BaseTwinSection Section)? ZoneSection(PS2AnyTwinsanityRM2 rm2, BaseTwinSection? prefer, int sectionId, LayoutEditRecorder rec)
    {
        var layout = prefer
                  ?? Layouts(rm2).Where(l => l.GetItem<BaseTwinSection>((uint)sectionId) is not null)
                                 .OrderByDescending(l => l.GetItem<BaseTwinSection>((uint)sectionId)!.GetItemsAmount()).FirstOrDefault()
                  ?? Layouts(rm2).FirstOrDefault(l => l.GetItem<BaseTwinSection>((uint)TwinConstants.LAYOUT_INSTANCES_SECTION) is not null);
        if (layout is null) return null;
        if (layout.GetItem<BaseTwinSection>((uint)sectionId) is { } have) return (layout, have);
        var made = new BaseTwinSection();
        made.SetID((uint)sectionId);
        layout.AddItem(made);
        rec.Changed(() => layout.RemoveItem(made), () => layout.AddItem(made));
        return (layout, made);
    }

    private Vector3 NewZonePlace(Entity? owner)
    {
        if (owner is not null) return owner.Transform.World.Translation;
        if (_camera is null) return Vector3.Zero;
        return _camera.Transform.Position + _camera.Transform.Forward * NewZoneDistance;
    }

    private void SelectNewZone(Entity ent)
    {
        _selectedSet.Clear();
        _selectedSet.Add(ent);
        SyncSelectionOrder();
        _selected = ent;
        _revealSelectionInTree = true;
    }

    private static T CloneLayoutItem<T>(T item) where T : BaseTwinItem, new()
    {
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, System.Text.Encoding.Default, leaveOpen: true)) item.Write(w);
        ms.Position = 0;
        var copy = new T();
        using (var r = new BinaryReader(ms)) copy.Read(r, (int)ms.Length);
        return copy;
    }

    private static BaseTwinSection? SectionOf(PS2AnyTwinsanityRM2 rm2, int sectionId, BaseTwinItem item) =>
        Layouts(rm2).Select(l => l.GetItem<BaseTwinSection>((uint)sectionId))
                    .FirstOrDefault(s => s is not null && SectionHolds(s, item));

    private void DuplicateTrigger(TriggerMarker marker, Entity original, ChunkSource chunkSource, Vector3 offset, List<IEditAction> actions, List<Entity> newSelection)
    {
        if (chunkSource.Rm2 is not { } rm2 || original.Parent is not { } parent) return;
        if (SectionOf(rm2, TwinConstants.LAYOUT_TRIGGERS_SECTION, marker.Source) is not { } section) return;
        WriteTriggerBox(original, marker.Source.Trigger);
        var rec = new LayoutEditRecorder();
        rec.Section(section);
        var clone = CloneLayoutItem(marker.Source);
        MoveTriggerBox(clone.Trigger, offset);
        clone.SetID(GenerateUniqueInstanceId(section));
        section.AddItem(clone);
        var t = clone.Trigger;
        var ent = MakeBoxMarker(parent, $"Trigger_{clone.GetID():X4}", t.Position, t.Scale, TriggerMarkerColor, rotation: t.Rotation);
        ent.Add(new TriggerMarker { Source = clone, Layout = marker.Layout });
        rec.Added(parent, ent);
        actions.Add(rec.Finish(ent));
        newSelection.Add(ent);
    }

    private void DuplicateCameraZone(CameraMarker marker, Entity original, ChunkSource chunkSource, Vector3 offset, List<IEditAction> actions, List<Entity> newSelection)
    {
        if (chunkSource.Rm2 is not { } rm2 || original.Parent is not { } parent) return;
        if (SectionOf(rm2, TwinConstants.LAYOUT_CAMERAS_SECTION, marker.Source) is not { } section) return;
        WriteTriggerBox(original, marker.Source.CamTrigger);
        var rec = new LayoutEditRecorder();
        rec.Section(section);
        var clone = CloneLayoutItem(marker.Source);
        MoveTriggerBox(clone.CamTrigger, offset);
        clone.SetID(GenerateUniqueInstanceId(section));
        section.AddItem(clone);
        var t = clone.CamTrigger;
        var ent = MakeBoxMarker(parent, $"Camera_{clone.GetID():X4}", t.Position, t.Scale, CameraMarkerColor, rotation: t.Rotation);
        ent.Add(new CameraMarker { Source = clone });
        rec.Added(parent, ent);
        actions.Add(rec.Finish(ent));
        newSelection.Add(ent);
    }

    private static void MoveTriggerBox(Twinsanity.TwinsanityInterchange.Common.TwinTrigger t, Vector3 offset) =>
        t.Position = new TwinVec4(t.Position.X + offset.X, t.Position.Y + offset.Y, t.Position.Z + offset.Z, t.Position.W);
}
