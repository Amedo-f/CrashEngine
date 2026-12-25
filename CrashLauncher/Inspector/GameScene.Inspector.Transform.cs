using CrashEngine.Core;
using CrashEngine.Importer;
using ImGuiNET;
using System.Numerics;

namespace CrashLauncher;

public sealed partial class GameScene : Scene
{
    // Amedo 2026-12-20
    private sealed class ShownEuler
    {
        public Vector3 Deg;
        public Quaternion Q;
        public readonly List<(Vector3 Deg, Quaternion Q)> Seen = new();

        public void Show(Vector3 deg, Quaternion q)
        {
            if (!SameRotation(Q, q))
            {
                Seen.Add((Deg, Q));
                if (Seen.Count > MostSeenEulers) Seen.RemoveAt(0);
            }
            (Deg, Q) = (deg, q);
        }
    }

    private const int MostSeenEulers = 1024;

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Entity, ShownEuler> _shownEuler = new();

    private static bool SameRotation(Quaternion a, Quaternion b) => MathF.Abs(Quaternion.Dot(a, b)) > 0.999999f;

    private Vector3 ShownEulerOf(Entity e, Quaternion q, Vector3 canonicalDeg)
    {
        if (!_shownEuler.TryGetValue(e, out var shown))
        {
            _shownEuler.AddOrUpdate(e, new ShownEuler { Deg = canonicalDeg, Q = q });
            return canonicalDeg;
        }
        if (SameRotation(shown.Q, q)) return shown.Deg;
        int seen = shown.Seen.FindLastIndex(s => SameRotation(s.Q, q));
        shown.Show(seen >= 0 ? shown.Seen[seen].Deg : EulerNear(q, shown.Deg), q);
        return shown.Deg;
    }

    private void TypedEuler(Entity e, Vector3 deg, Quaternion q)
    {
        if (_shownEuler.TryGetValue(e, out var shown)) shown.Show(deg, q);
        else _shownEuler.AddOrUpdate(e, new ShownEuler { Deg = deg, Q = q });
    }

    private static Vector3 EulerNear(Quaternion q, Vector3 nearDeg)
    {
        const float ToDeg = 180f / MathF.PI;
        var m = Matrix4x4.CreateFromQuaternion(q);
        var a = MatrixToEulerXYZ(m) * ToDeg;
        var candidates = new List<Vector3> { a, new(a.X + 180f, 180f - a.Y, a.Z + 180f) };
        if (MathF.Abs(m.M13) > 0.9999f && Matrix4x4.Invert(Matrix4x4.CreateRotationX(nearDeg.X / ToDeg) * Matrix4x4.CreateRotationY(a.Y / ToDeg), out var inv))
        {
            var rz = inv * m;
            candidates.Add(new Vector3(nearDeg.X, a.Y, MathF.Atan2(rz.M12, rz.M11) * ToDeg));
        }
        Vector3 best = a;
        float bestDist = float.MaxValue;
        foreach (var c in candidates)
        {
            var w = new Vector3(Wrap(c.X, nearDeg.X), Wrap(c.Y, nearDeg.Y), Wrap(c.Z, nearDeg.Z));
            if (MathF.Abs(Quaternion.Dot(EulerXYZToQuaternion(w / ToDeg), q)) < 0.9999f) continue;
            float dist = Vector3.DistanceSquared(w, nearDeg);
            if (dist < bestDist) { bestDist = dist; best = w; }
        }
        return best;

        static float Wrap(float v, float near) => v + 360f * MathF.Round((near - v) / 360f);
    }

    private void DrawInspectorTransform(Entity e)
    {
        ImGui.Separator();
        if (ImGui.CollapsingHeader("Transform", ImGuiTreeNodeFlags.DefaultOpen))
        {
            var lmForPos = e.Transform.LocalMatrix;
            var pos = lmForPos is { } m0 ? new Vector3(m0.M41, m0.M42, m0.M43) : e.Transform.Position;
            ImGui.SetNextItemWidth(-1f);
            bool posChanged = ImGui.DragFloat3("Pos##t", ref pos, 0.05f);
            if (posChanged)
            {
                if (lmForPos is { } m1)
                {
                    m1.M41 = pos.X; m1.M42 = pos.Y; m1.M43 = pos.Z;
                    e.Transform.LocalMatrix = m1;
                }
                else e.Transform.Position = pos;
            }

            var lmForRot = e.Transform.LocalMatrix;
            bool haveRot = true;
            Vector3 scaleForRot = Vector3.One, posForRot = Vector3.Zero;
            Vector3 eulerDeg;
            Quaternion shownQ = Quaternion.Identity;
            if (lmForRot is { } mRot)
            {
                if (Matrix4x4.Decompose(mRot, out scaleForRot, out var rotQ, out posForRot))
                {
                    shownQ = rotQ;
                    eulerDeg = MatrixToEulerXYZ(Matrix4x4.CreateFromQuaternion(rotQ)) * (180f / MathF.PI);
                }
                else { haveRot = false; eulerDeg = Vector3.Zero; }
            }
            else
            {
                shownQ = e.Transform.Rotation;
                eulerDeg = MatrixToEulerXYZ(Matrix4x4.CreateFromQuaternion(e.Transform.Rotation)) * (180f / MathF.PI);
            }
            if (haveRot) eulerDeg = ShownEulerOf(e, shownQ, eulerDeg); // Amedo 2026-12-20

            ImGui.BeginDisabled(!haveRot);
            ImGui.SetNextItemWidth(-1f);
            bool rotChanged = ImGui.DragFloat3("Rot##t", ref eulerDeg, 0.5f);
            if (rotChanged)
            {
                var newQuat = EulerXYZToQuaternion(eulerDeg * (MathF.PI / 180f));
                TypedEuler(e, eulerDeg, newQuat); // Amedo 2026-12-20
                if (lmForRot is not null)
                {
                    e.Transform.LocalMatrix = Matrix4x4.CreateScale(scaleForRot)
                                             * Matrix4x4.CreateFromQuaternion(newQuat)
                                             * Matrix4x4.CreateTranslation(posForRot);
                }
                else e.Transform.Rotation = newQuat;
            }
            ImGui.EndDisabled();

            var baked = BakedScaleOf(e); // Amedo 2026-12-20
            var scale = (lmForRot is not null ? scaleForRot : e.Transform.Scale) * baked;

            void ApplyScale(Vector3 newScale)
            {
                newScale /= baked; // Amedo 2026-12-20
                if (lmForRot is not null)
                {
                    var rotQ2 = Matrix4x4.Decompose(lmForRot.Value, out _, out var q2, out _) ? q2 : Quaternion.Identity;
                    e.Transform.LocalMatrix = Matrix4x4.CreateScale(newScale)
                                             * Matrix4x4.CreateFromQuaternion(rotQ2)
                                             * Matrix4x4.CreateTranslation(posForRot);
                }
                else e.Transform.Scale = newScale;
            }

            float uniform = (scale.X + scale.Y + scale.Z) / 3f;
            ImGui.SetNextItemWidth(-1f);
            bool uniformChanged = ImGui.DragFloat("Uniform Scale##t", ref uniform, 0.01f, 0.001f, 1000f);
            if (uniformChanged) { scale = new Vector3(uniform, uniform, uniform); ApplyScale(scale); }

            ImGui.SetNextItemWidth(-1f);
            bool scaleChanged = ImGui.DragFloat3("Scale##t", ref scale, 0.01f, 0.001f, 1000f);
            if (scaleChanged) ApplyScale(scale);

            var wp = e.Transform.World.Translation;
            ImGui.TextDisabled($"World  {wp.X:F2}  {wp.Y:F2}  {wp.Z:F2}");
        }
    }

    private void DrawInspectorChunkTransform(Entity e)
    {
        if (e.Has<ChunkSource>())
        {
            ImGui.Separator();
            if (ImGui.CollapsingHeader("Whole-Chunk Transform##chunktf", ImGuiTreeNodeFlags.DefaultOpen))
            {
                bool hasOffset = e.Transform.Position.LengthSquared() > 1e-8f ||
                                  Quaternion.Dot(e.Transform.Rotation, Quaternion.Identity) < 0.999999f;
                ImGui.BeginDisabled(!hasOffset);
                if (ImGui.Button("Apply Chunk Transform (bake + save + reload)##applychunktf", new Vector2(-1f, 0f)))
                    ApplyChunkTransform();
                ImGui.EndDisabled();
                if (!hasOffset) ImGui.TextDisabled("(move or rotate this chunk above to enable)");
            }
        }
    }
}
