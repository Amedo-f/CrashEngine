using CrashEngine.Importer;
using ImGuiNET;
using System.Numerics;
using PS2AnyOGI = Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyOGI;

namespace CrashLauncher;

// Amedo 2026-10-04
public sealed partial class GameScene
{
	private readonly Dictionary<int, Matrix4x4> _armatureWorlds = new();
	private Vector2[] _armatureScreen = Array.Empty<Vector2>();
	private bool[] _armatureVisible = Array.Empty<bool>();
	private float[] _armatureRadius = Array.Empty<float>(); // Amedo 2026-12-11
	private float[] _armatureDepth = Array.Empty<float>(); // Amedo 2026-12-11
	private int[] _armatureOrder = Array.Empty<int>(); // Amedo 2026-12-11
	private const float ArmatureSphereScale = 0.023f, ArmatureArrowPixels = 7f; // Amedo 2026-12-11
	private static readonly (Vector3[] Verts, int[] Faces, Vector3[] Normals) JointSphere = BuildIcosphere(); // Amedo 2026-12-11
	private readonly Vector4[] _sphereClip = new Vector4[JointSphere.Verts.Length]; // Amedo 2026-12-11
	private Matrix4x4 _armatureViewProj; // Amedo 2026-12-11

	// Amedo 2026-12-11
	private bool ArmatureClip(Vector3 world, out Vector4 clip)
	{
		clip = Vector4.Transform(new Vector4(world, 1f), _armatureViewProj);
		return clip.W > ViewNearW;
	}

	// Amedo 2026-12-11
	private static void FillClippedTriangle(ImDrawListPtr dl, Vector4 a, Vector4 b, Vector4 c, uint fill, uint edge, float edgeWidth, int sw, int sh)
	{
		Span<Vector4> tri = stackalloc Vector4[3] { a, b, c };
		Span<Vector2> poly = stackalloc Vector2[4];
		int count = 0;
		var prev = c;
		foreach (var cur in tri)
		{
			bool curIn = cur.W >= ViewNearW, prevIn = prev.W >= ViewNearW;
			if (curIn != prevIn) poly[count++] = ClipToScreen(Vector4.Lerp(prev, cur, (ViewNearW - prev.W) / (cur.W - prev.W)), sw, sh);
			if (curIn) poly[count++] = ClipToScreen(cur, sw, sh);
			prev = cur;
		}
		if (count < 3) return;
		var saved = dl.Flags;
		dl.Flags &= ~ImDrawListFlags.AntiAliasedFill;
		dl.AddTriangleFilled(poly[0], poly[1], poly[2], fill);
		if (count == 4) dl.AddTriangleFilled(poly[0], poly[2], poly[3], fill);
		dl.Flags = saved;
		if (edgeWidth <= 0f) return;
		for (int k = 0; k < count; k++) dl.AddLine(poly[k], poly[(k + 1) % count], edge, edgeWidth);
	}
	private (PS2AnyOGI? Ogi, float Height) _restSkeleton; // Amedo 2026-12-11

	// Amedo 2026-12-11
	private float RestJointSphere(PS2AnyOGI ogi)
	{
		if (!ReferenceEquals(_restSkeleton.Ogi, ogi))
		{
			float lo = float.MaxValue, hi = float.MinValue;
			foreach (var m in MeshDecoder.ComputeJointWorlds(ogi).Values) { lo = MathF.Min(lo, m.Translation.Y); hi = MathF.Max(hi, m.Translation.Y); }
			_restSkeleton = (ogi, hi > lo ? hi - lo : 1f);
		}
		float scale = PreviewBody is { } body ? Vector3.TransformNormal(Vector3.UnitY, body.Transform.World).Length() : 1f;
		return MathF.Max(0.005f, _restSkeleton.Height * scale * ArmatureSphereScale);
	}

	// Amedo 2026-12-11
	private static (Vector3[] Verts, int[] Faces, Vector3[] Normals) BuildIcosphere()
	{
		float t = (1f + MathF.Sqrt(5f)) * 0.5f;
		var verts = new List<Vector3>
		{
			new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0),
			new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t),
			new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
		};
		for (int i = 0; i < verts.Count; i++) verts[i] = Vector3.Normalize(verts[i]);
		int[] ico =
		{
			0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
			3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
		};
		var mids = new Dictionary<(int, int), int>();
		int Mid(int a, int b)
		{
			var key = a < b ? (a, b) : (b, a);
			if (mids.TryGetValue(key, out int m)) return m;
			verts.Add(Vector3.Normalize(verts[a] + verts[b]));
			return mids[key] = verts.Count - 1;
		}
		var faces = new List<int>();
		for (int f = 0; f < ico.Length; f += 3)
		{
			int a = ico[f], b = ico[f + 1], c = ico[f + 2];
			int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
			faces.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
		}
		var normals = new Vector3[faces.Count / 3];
		for (int f = 0; f < normals.Length; f++)
			normals[f] = Vector3.Normalize(verts[faces[f * 3]] + verts[faces[f * 3 + 1]] + verts[faces[f * 3 + 2]]);
		return (verts.ToArray(), faces.ToArray(), normals);
	}

	private enum ArmatureStyle { Spheres, Octahedral } // Amedo 2026-12-11
	private ArmatureStyle _armatureStyle = ArmatureStyle.Spheres; // Amedo 2026-12-11
	private static readonly (ArmatureStyle Style, string Label, string Help)[] ArmatureStyles = // Amedo 2026-12-11
	{
		(ArmatureStyle.Spheres, "Spheres", "Bones as joint spheres with small arrows from parent to child."),
		(ArmatureStyle.Octahedral, "Octahedral", "Bones as Blender's octahedral shapes from each joint to its child."),
	};
	private static readonly int[] OctahedronFaces = { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 1, 5, 2, 1, 5, 3, 2, 5, 4, 3, 5, 1, 4 }; // Amedo 2026-12-11
	private readonly Vector3[] _bonePoints = new Vector3[6]; // Amedo 2026-12-11
	private readonly Vector4[] _boneClip = new Vector4[6]; // Amedo 2026-12-11
	private static readonly Vector3 SelectedTint = new(1f, 0.62f, 0.2f);

	// Amedo 2026-12-11
	private Vector3 ArmatureLight() =>
		Vector3.Normalize(-_camera!.Forward * 0.75f - _camera.Right * 0.35f + _camera.Up * 0.6f);

	// Amedo 2026-12-11
	private bool FacesCamera(Vector3 normal, Vector3 point) =>
		Vector3.Dot(normal, _camera!.Orthographic ? -_camera.Forward : _camera.Transform.Position - point) > 0f;

	private static uint ShadedFace(Vector3 normal, Vector3 tint, Vector3 light) =>
		ImGui.GetColorU32(new Vector4(tint * (0.28f + 0.72f * MathF.Max(0f, Vector3.Dot(normal, light))), 1f));

	// Amedo 2026-12-11
	private void DrawJointSphere(ImDrawListPtr dl, Vector3 center, float radius, bool selected, int sw, int sh)
	{
		if (_camera is null) return;
		var (verts, faces, normals) = JointSphere;
		bool any = false;
		for (int v = 0; v < verts.Length; v++) any |= ArmatureClip(center + verts[v] * radius, out _sphereClip[v]);
		if (!any) return;
		var light = ArmatureLight();
		var tint = selected ? SelectedTint : new Vector3(0.86f, 0.86f, 0.88f);
		for (int f = 0; f < normals.Length; f++)
		{
			var n = normals[f];
			if (!FacesCamera(n, center + n * radius)) continue;
			FillClippedTriangle(dl, _sphereClip[faces[f * 3]], _sphereClip[faces[f * 3 + 1]], _sphereClip[faces[f * 3 + 2]], ShadedFace(n, tint, light), 0, 0f, sw, sh);
		}
	}

	// Amedo 2026-12-11
	private float DrawBoneOctahedron(ImDrawListPtr dl, Matrix4x4 parent, Vector3 tail, bool selected, int sw, int sh)
	{
		if (_camera is null) return 0f;
		var head = parent.Translation;
		var d = tail - head;
		float len = d.Length();
		if (len < 1e-5f) return 0f;
		var dir = d / len;
		var roll = Vector3.TransformNormal(Vector3.UnitX, parent);
		var alt = Vector3.TransformNormal(Vector3.UnitY, parent);
		var alt2 = Vector3.TransformNormal(Vector3.UnitZ, parent);
		if (MathF.Abs(Vector3.Dot(Vector3.Normalize(alt), dir)) < MathF.Abs(Vector3.Dot(Vector3.Normalize(roll), dir))) roll = alt;
		if (MathF.Abs(Vector3.Dot(Vector3.Normalize(alt2), dir)) < MathF.Abs(Vector3.Dot(Vector3.Normalize(roll), dir))) roll = alt2;
		var u = roll - dir * Vector3.Dot(roll, dir);
		if (!(u.LengthSquared() > 1e-10f)) u = Vector3.Cross(dir, MathF.Abs(dir.Y) < 0.99f ? Vector3.UnitY : Vector3.UnitX);
		u = Vector3.Normalize(u);
		var v = Vector3.Cross(dir, u);
		float r = len * 0.1f;
		var mid = head + d * 0.1f;
		_bonePoints[0] = head;
		_bonePoints[1] = mid + u * r;
		_bonePoints[2] = mid + v * r;
		_bonePoints[3] = mid - u * r;
		_bonePoints[4] = mid - v * r;
		_bonePoints[5] = tail;
		bool any = false;
		for (int k = 0; k < 6; k++) any |= ArmatureClip(_bonePoints[k], out _boneClip[k]);
		if (!any) return 0f;
		var light = ArmatureLight();
		var tint = selected ? new Vector3(0.86f, 0.72f, 0.55f) : new Vector3(0.66f, 0.66f, 0.68f);
		uint edge = ImGui.GetColorU32(selected ? new Vector4(SelectedTint, 1f) : new Vector4(0f, 0f, 0f, 0.35f));
		float edgeWidth = selected ? 1.6f : 1f;
		for (int f = 0; f < OctahedronFaces.Length; f += 3)
		{
			int a = OctahedronFaces[f], b = OctahedronFaces[f + 1], c = OctahedronFaces[f + 2];
			var pa = _bonePoints[a];
			var n = Vector3.Cross(_bonePoints[b] - pa, _bonePoints[c] - pa);
			if (n.LengthSquared() < 1e-14f) continue;
			n = Vector3.Normalize(n);
			var centroid = (pa + _bonePoints[b] + _bonePoints[c]) / 3f;
			if (Vector3.Dot(n, centroid - mid) < 0f) n = -n;
			if (!FacesCamera(n, centroid)) continue;
			FillClippedTriangle(dl, _boneClip[a], _boneClip[b], _boneClip[c], ShadedFace(n, tint, light), edge, edgeWidth, sw, sh);
		}
		return r / MathF.Max(_camera.WorldPerPixel(Vector3.Distance(_camera.Transform.Position, mid), sh), 1e-9f);
	}

	private Dictionary<int, Matrix4x4>? PreviewJointWorlds(out PS2AnyOGI? ogi)
	{
		ogi = null;
		if (PreviewAnim is not { } anim || PreviewBody is not { } body) return null;
		ogi = _animGroup?.Ogi ?? SkeletonOf(anim);
		if (ogi is null) return null;
		var local = anim.JointWorlds ?? MeshDecoder.ComputeJointWorlds(ogi);
		var world = body.Transform.World;
		_armatureWorlds.Clear();
		foreach (var (k, m) in local) _armatureWorlds[k] = m * world;
		return _armatureWorlds;
	}

	private void DrawArmatureOverlay()
	{
		CheckPending();
		if (_camera is null) return;
		var worlds = PreviewJointWorlds(out var ogi);
		if (worlds is null || ogi is null) return;
		if (_showArmature) DrawArmature(worlds, ogi);
		DrawEventFlashes(worlds, ogi);
		DrawBoneGizmo(worlds, ogi);
	}

	private void DrawArmature(Dictionary<int, Matrix4x4> worlds, PS2AnyOGI ogi)
	{
		if (_camera is null) return;
		int sw = ViewW, sh = ViewH; // Amedo
		int n = ogi.Joints.Count;
		if (_armatureScreen.Length < n)
		{
			_armatureScreen = new Vector2[n];
			_armatureVisible = new bool[n];
			_armatureRadius = new float[n];
			_armatureDepth = new float[n * 2];
			_armatureOrder = new int[n * 2];
		}
		bool octahedral = _armatureStyle == ArmatureStyle.Octahedral; // Amedo 2026-12-11
		_armatureViewProj = _camera.View * _camera.Projection; // Amedo 2026-12-11
		var camPos = _camera.Transform.Position;
		float sphere = RestJointSphere(ogi) * (octahedral ? 0.55f : 1f); // Amedo 2026-12-11
		int shown = 0;
		for (int i = 0; i < n; i++) // Amedo 2026-12-11
		{
			_armatureVisible[i] = false;
			if (!worlds.TryGetValue(i, out var m) || !ArmatureClip(m.Translation, out var clip)) continue;
			_armatureVisible[i] = true;
			_armatureScreen[i] = ClipToScreen(clip, sw, sh);
			float dist = Vector3.Distance(camPos, m.Translation);
			_armatureRadius[i] = MathF.Max(3f, sphere / MathF.Max(_camera.WorldPerPixel(dist, sh), 1e-9f));
			_armatureDepth[shown] = -dist;
			_armatureOrder[shown++] = i;
		}
		for (int i = 0; octahedral && i < n; i++) // Amedo 2026-12-11
		{
			int p = ogi.Joints[i].ParentIndex;
			if (p < 0 || p >= n || p == i || !worlds.ContainsKey(p) || !worlds.ContainsKey(i) || (!_armatureVisible[p] && !_armatureVisible[i])) continue; // Amedo 2026-12-11
			_armatureDepth[shown] = -Vector3.Distance(camPos, Vector3.Lerp(worlds[p].Translation, worlds[i].Translation, 0.5f));
			_armatureOrder[shown++] = n + i;
		}
		Array.Sort(_armatureDepth, _armatureOrder, 0, shown);
		var dl = ImGui.GetBackgroundDrawList();
		if (!octahedral) DrawArmatureArrows(dl, ogi, n);
		var mouse = ImGui.GetMousePos();
		bool canPick = !ImGui.GetIO().WantCaptureMouse && _gizmoDrag is null && _boneGizmoHover < 0;
		int hover = -1;
		for (int k = 0; k < shown; k++) // Amedo 2026-12-11
		{
			int item = _armatureOrder[k];
			if (item >= n)
			{
				int i = item - n, p = ogi.Joints[i].ParentIndex;
				float px = DrawBoneOctahedron(dl, worlds[p], worlds[i].Translation, p == _animJoint, sw, sh);
				if (canPick && px > 0f && _armatureVisible[p] && _armatureVisible[i]
				    && SegmentDistance(mouse, _armatureScreen[p], _armatureScreen[i]) < MathF.Max(5f, px)) hover = p;
				continue;
			}
			DrawJointSphere(dl, worlds[item].Translation, sphere * (item == _animJoint ? 1.15f : 1f), item == _animJoint, sw, sh);
			if (canPick && Vector2.Distance(mouse, _armatureScreen[item]) < _armatureRadius[item] + 2f) hover = item;
		}
		if (hover >= 0)
		{
			ImGui.SetTooltip(JointLabel(ogi.Joints[hover]));
			if (ImGui.IsMouseClicked(ImGuiMouseButton.Left)) _animJoint = hover;
		}
	}

	// Amedo 2026-12-11
	private void DrawArmatureArrows(ImDrawListPtr dl, PS2AnyOGI ogi, int n)
	{
		uint link = ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.85f));
		for (int i = 0; i < n; i++)
		{
			int p = ogi.Joints[i].ParentIndex;
			if (p < 0 || p >= n || p == i || !_armatureVisible[p] || !_armatureVisible[i]) continue;
			var d = _armatureScreen[i] - _armatureScreen[p];
			float len = d.Length();
			if (len < _armatureRadius[p] + _armatureRadius[i] + ArmatureArrowPixels) continue;
			var dir = d / len;
			var tip = _armatureScreen[i] - dir * _armatureRadius[i];
			var back = tip - dir * ArmatureArrowPixels;
			var side = new Vector2(-dir.Y, dir.X) * (ArmatureArrowPixels * 0.5f);
			dl.AddLine(_armatureScreen[p] + dir * _armatureRadius[p], back, link, 1.5f);
			dl.AddTriangleFilled(tip, back + side, back - side, link);
		}
	}

	private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
	{
		var d = b - a;
		float len2 = d.LengthSquared();
		float t = len2 > 1e-6f ? Math.Clamp(Vector2.Dot(p - a, d) / len2, 0f, 1f) : 0f;
		return Vector2.Distance(p, a + d * t);
	}
}
