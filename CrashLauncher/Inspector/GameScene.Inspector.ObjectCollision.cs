using CrashEngine.Core;
using CrashEngine.Importer;
using CrashEngine.Renderer;
using ImGuiNET;
using System.Numerics;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code;
using TwinBoundingBoxBuilder = Twinsanity.TwinsanityInterchange.Common.TwinBoundingBoxBuilder;

namespace CrashLauncher;

// Amedo 2026-12-20
public sealed partial class GameScene
{
    private static readonly string[] ColliderKindNames = Enum.GetNames<ObjectColliders.Kind>();

    private bool _objCollShow = true;
    private int _objCollNewKind;
    private readonly Dictionary<PS2AnyOGI, (List<TwinBoundingBoxBuilder> Hulls, List<byte> Joints)> _objCollGameParts = new();

    private void DrawObjectCollisionSection(Entity e)
    {
        if (e.Get<InstanceData>() is not { } data || e.Get<SceneryTile>() is not null) return;
        if (ChunkSourceFor(e) is not { } src) return;
        if (!ImGui.CollapsingHeader("Object Collision##objcoll")) return;

        var ogis = ObjectOgis(src, data.ObjectId);
        if (ogis.Count == 0) { ImGui.TextDisabled("This object has no model (OGI): nothing of it collides."); return; }
        var ogi = ogis[0];
        ImGui.Checkbox("Show collision##objcollshow", ref _objCollShow);
        if (_objCollShow) DrawObjectCollisionOverlay(e, ogi);
        ImGui.TextDisabled("Every placement of this object changes (Unique Object keeps it to one).");
        if (IsGlobalOgi(src, ogi)) ImGui.TextDisabled("Its model is in Default.rm2: every level changes.");

        var map = ObjectCollisionParts(src);
        var model = InstanceModelPoints(e);
        var baked = BakedScales(src).TryGetValue(data.ObjectId, out var b) ? b : Vector3.One;
        if (ogis.Any(TooManyHullPoints))
        {
            if (map.ContainsKey(data.ObjectId) && ApplyObjectCollision(src, data.ObjectId, model, out _))
                _browser.Log($"Object Collision of {e.Name}: built again within the game's {ObjectColliders.MostPoints} points a part.");
            else
                ImGui.TextColored(new Vector4(1f, 0.6f, 0.2f, 1f), $"A part has more than {ObjectColliders.MostPoints} points: the game reads past its room and Crash can go through it.");
        }
        if (!map.TryGetValue(data.ObjectId, out var parts))
        {
            ImGui.TextWrapped(ogi.Collisions.Count == 0
                ? "The box of the model's bounds: the game makes it when a model has no parts."
                : $"{ogi.Collisions.Count} part(s) from the game, {ogi.Collisions.Sum(h => h.BoundingBoxPoints.Count)} points in all.");
            ImGui.SetNextItemWidth(120f);
            ImGui.Combo("##objcollnewkind", ref _objCollNewKind, ColliderKindNames, ColliderKindNames.Length);
            ImGui.SameLine();
            if (ImGui.Button("Set Collision##objcollset"))
            {
                _objCollGameParts.TryAdd(ogi, (ogi.Collisions.ToList(), ogi.CollisionJointIndices.ToList()));
                SetObjectCollision(src, data.ObjectId, [ObjectColliders.Fit((ObjectColliders.Kind)_objCollNewKind, model, baked)], model);
            }
            return;
        }

        var edited = parts.Select(p => p.Clone()).ToList();
        bool changed = false;
        int remove = -1;
        if (edited.Count == 0) ImGui.TextWrapped("The box of the model's bounds (no parts).");
        for (int i = 0; i < edited.Count; i++)
        {
            var p = edited[i];
            ImGui.PushID($"objcollpart{i}");
            ImGui.Separator();
            int kind = (int)p.Kind;
            ImGui.SetNextItemWidth(-60f);
            if (ImGui.Combo($"Part {i + 1}", ref kind, ColliderKindNames, ColliderKindNames.Length))
            {
                var fitted = ObjectColliders.Fit((ObjectColliders.Kind)kind, model, baked);
                fitted.Joint = p.Joint;
                edited[i] = p = fitted;
                changed = true;
            }
            if (p.Kind == ObjectColliders.Kind.Convex)
                ImGui.TextDisabled("Wraps the model: at most 26 points, like the game's own parts.");
            else
            {
                changed |= ImGui.DragFloat3("Center", ref p.Center, 0.01f);
                switch (p.Kind)
                {
                    case ObjectColliders.Kind.Box or ObjectColliders.Kind.Wedge:
                        if (ImGui.DragFloat3("Size", ref p.Size, 0.01f, 0.01f, 10000f)) { p.Size = Vector3.Max(p.Size, new Vector3(0.01f)); changed = true; }
                        break;
                    case ObjectColliders.Kind.Sphere:
                    {
                        float radius = p.Size.X * 0.5f;
                        if (ImGui.DragFloat("Radius", ref radius, 0.01f, 0.01f, 10000f)) { p.Size = new Vector3(MathF.Max(radius, 0.01f) * 2f); changed = true; }
                        break;
                    }
                    default:
                    {
                        float radius = p.Size.X * 0.5f, height = p.Size.Y;
                        bool r = ImGui.DragFloat("Radius", ref radius, 0.01f, 0.01f, 10000f);
                        bool h = ImGui.DragFloat("Height", ref height, 0.01f, 0.01f, 10000f);
                        if (r || h) { radius = MathF.Max(radius, 0.01f); p.Size = new Vector3(radius * 2f, MathF.Max(height, 0.01f), radius * 2f); changed = true; }
                        break;
                    }
                }
                changed |= ImGui.DragFloat3("Rotation", ref p.Rotation, 0.5f);
            }
            if (ogi.Joints.Count > 1)
            {
                string shown = p.Joint == ObjectColliders.NoJoint ? "Model (no bone)" : $"Bone {p.Joint}";
                if (ImGui.BeginCombo("Bone", shown))
                {
                    if (ImGui.Selectable("Model (no bone)", p.Joint == ObjectColliders.NoJoint)) { p.Joint = ObjectColliders.NoJoint; changed = true; }
                    foreach (var j in ogi.Joints.Where(j => j.Index is >= 0 and < ObjectColliders.NoJoint))
                        if (ImGui.Selectable($"Bone {j.Index}", p.Joint == j.Index)) { p.Joint = (byte)j.Index; changed = true; }
                    ImGui.EndCombo();
                }
            }
            if (ImGui.SmallButton("Fit to Model"))
            {
                var fitted = ObjectColliders.Fit(p.Kind, model, baked);
                fitted.Joint = p.Joint;
                edited[i] = fitted;
                changed = true;
            }
            ImGui.SameLine();
            if (ImGui.SmallButton("Remove")) remove = i;
            ImGui.PopID();
        }
        ImGui.Separator();
        if (remove >= 0) { edited.RemoveAt(remove); changed = true; }
        if (ImGui.Button("+ Add Part##objcolladd", new Vector2(-1f, 0f)))
        {
            edited.Add(ObjectColliders.Fit(ObjectColliders.Kind.Box, model, baked));
            changed = true;
        }
        if (edited.Count > 0 && ImGui.Button("Use the Model's Box (no parts)##objcollbox", new Vector2(-1f, 0f)))
        {
            edited.Clear();
            changed = true;
        }
        if (changed) SetObjectCollision(src, data.ObjectId, edited, model);
        if (_objCollGameParts.TryGetValue(ogi, out var game) && ImGui.Button("Back to the Game's Collision##objcollgame", new Vector2(-1f, 0f)))
        {
            map.Remove(data.ObjectId);
            foreach (var o in ogis)
            {
                o.Collisions.Clear(); o.Collisions.AddRange(game.Hulls);
                o.CollisionJointIndices.Clear(); o.CollisionJointIndices.AddRange(game.Joints);
                CrashEngine.Runtime.Physics.OgiHulls.Forget(o);
            }
            _objCollGameParts.Remove(ogi);
        }
    }

    // Amedo 2026-12-21
    private void DrawObjectCollisionOverlay(Entity e, PS2AnyOGI ogi)
    {
        _objCollLinesTarget = (e, ogi);
        _objCollLinesFrame = ImGui.GetFrameCount();
        if (_objCollLines is not null) return;
        var ent = new Entity("SelectedObjectCollision");
        _objCollLines = ent.Add(new SelectedCollisionLines { Fill = FillObjectCollisionLines });
        AddEntity(ent);
    }

    private SelectedCollisionLines? _objCollLines;
    private (Entity Entity, PS2AnyOGI Ogi)? _objCollLinesTarget;
    private int _objCollLinesFrame;

    // Amedo 2026-12-21
    private void FillObjectCollisionLines(List<GpuMesh.Vertex> into)
    {
        if (ImGui.GetFrameCount() - _objCollLinesFrame > 1 || _objCollLinesTarget is not var (e, ogi) || !e.Active) return;
        var world = e.Transform.World;
        var anim = e.Get<AnimatedObject>();
        var pose = anim?.CurrentGroup is not null && anim.ShownJointWorlds is { } live ? live : MeshDecoder.ComputeJointWorlds(ogi);
        void Line(Vector3 a, Vector3 b, Matrix4x4 m, Vector4 color)
        {
            into.Add(new GpuMesh.Vertex { Position = Vector3.Transform(a, m), Normal = Vector3.UnitY, Color = color });
            into.Add(new GpuMesh.Vertex { Position = Vector3.Transform(b, m), Normal = Vector3.UnitY, Color = color });
        }
        if (ogi.Collisions.Count == 0)
        {
            var dim = new Vector4(0.3f, 0.9f, 0.4f, 0.6f);
            var mn = new Vector3(ogi.BoundingBox[0].X, ogi.BoundingBox[0].Y, ogi.BoundingBox[0].Z);
            var mx = new Vector3(ogi.BoundingBox[1].X, ogi.BoundingBox[1].Y, ogi.BoundingBox[1].Z);
            Vector3 C(int i) => new((i & 1) == 0 ? mn.X : mx.X, (i & 2) == 0 ? mn.Y : mx.Y, (i & 4) == 0 ? mn.Z : mx.Z);
            for (int i = 0; i < 8; i++)
                for (int bit = 1; bit < 8; bit <<= 1)
                    if ((i & bit) == 0) Line(C(i), C(i | bit), world, dim);
            return;
        }
        var color = new Vector4(0.3f, 1f, 0.4f, 0.95f);
        for (int h = 0; h < ogi.Collisions.Count; h++)
        {
            byte joint = h < ogi.CollisionJointIndices.Count ? ogi.CollisionJointIndices[h] : ObjectColliders.NoJoint;
            var m = joint != ObjectColliders.NoJoint && pose.TryGetValue(joint, out var jm) ? jm * world : world;
            var hull = ogi.Collisions[h];
            foreach (var edge in hull.UnkShorts)
            {
                int a = edge & 0xFF, c = edge >> 8;
                if (a >= hull.BoundingBoxPoints.Count || c >= hull.BoundingBoxPoints.Count) continue;
                var pa = hull.BoundingBoxPoints[a];
                var pc = hull.BoundingBoxPoints[c];
                Line(new Vector3(pa.X, pa.Y, pa.Z), new Vector3(pc.X, pc.Y, pc.Z), m, color);
            }
        }
    }
}
