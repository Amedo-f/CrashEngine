using System.Numerics;
using System.Runtime.InteropServices;
using CrashEngine.Core;
using CrashEngine.Renderer;
using ImGuiNET;

namespace CrashLauncher;

// Amedo
public sealed partial class GameScene
{
    [DllImport("cimgui", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr igDockBuilderGetCentralNode(uint nodeId);

    [DllImport("cimgui", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr igDockBuilderGetNode(uint nodeId); // Amedo 2026-12-21

    [DllImport("cimgui", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr igDockNodeGetRootNode(IntPtr node); // Amedo 2026-12-21

    private static int ViewW => Engine.Instance.ViewWidth;
    private static int ViewH => Engine.Instance.ViewHeight;
    private static Vector2 ViewOrigin => Engine.Instance.SceneViewport is { } v ? new Vector2(v.X, v.Y) : Vector2.Zero;

    // Amedo
    private static bool MouseInView(Vector2 mouse)
    {
        var o = ViewOrigin;
        return mouse.X >= o.X && mouse.Y >= o.Y && mouse.X < o.X + ViewW && mouse.Y < o.Y + ViewH;
    }

	private bool WorldToScreen(System.Numerics.Vector3 world, int sw, int sh, out System.Numerics.Vector2 screen)
	{
		screen = System.Numerics.Vector2.Zero;
		if (_camera == null)
		{
			return false;
		}
		System.Numerics.Vector4 vector = System.Numerics.Vector4.Transform(new System.Numerics.Vector4(world, 1f), _camera.View * _camera.Projection);
		if (vector.W <= ViewNearW) // Amedo 2026-12-11
		{
			return false;
		}
		screen = ClipToScreen(vector, sw, sh); // Amedo 2026-12-11
		return true;
	}

	private const float ViewNearW = 0.01f; // Amedo 2026-12-11

	// Amedo 2026-12-20
	private bool LineToScreen(System.Numerics.Vector3 a, System.Numerics.Vector3 b, int sw, int sh, out System.Numerics.Vector2 sa, out System.Numerics.Vector2 sb)
	{
		sa = sb = System.Numerics.Vector2.Zero;
		if (_camera == null) return false;
		var viewProj = _camera.View * _camera.Projection;
		var ca = System.Numerics.Vector4.Transform(new System.Numerics.Vector4(a, 1f), viewProj);
		var cb = System.Numerics.Vector4.Transform(new System.Numerics.Vector4(b, 1f), viewProj);
		bool aIn = ca.W > ViewNearW, bIn = cb.W > ViewNearW;
		if (!aIn && !bIn) return false;
		if (!aIn) ca = System.Numerics.Vector4.Lerp(ca, cb, (ViewNearW - ca.W) / (cb.W - ca.W));
		else if (!bIn) cb = System.Numerics.Vector4.Lerp(ca, cb, (ViewNearW - ca.W) / (cb.W - ca.W));
		sa = ClipToScreen(ca, sw, sh);
		sb = ClipToScreen(cb, sw, sh);
		return true;
	}

	// Amedo 2026-12-11
	private static System.Numerics.Vector2 ClipToScreen(System.Numerics.Vector4 c, int sw, int sh) =>
		ViewOrigin + new System.Numerics.Vector2((c.X / c.W + 1f) * 0.5f * sw, (1f - c.Y / c.W) * 0.5f * sh);

	// Amedo 2026-12-11
	private static void ClipToView(ImGuiNET.ImDrawListPtr dl) =>
		dl.PushClipRect(ViewOrigin, ViewOrigin + new System.Numerics.Vector2(ViewW, ViewH), true);

	private Entity? HitTestCameraIcons(System.Numerics.Vector2 mouse, int sw, int sh)
	{
		if (_camerasRoot is not { Active: true } camerasRoot) return null;
		if (_cameraIconModel is not null || _playerCameraModel is not null) return HitTestCameraIcon3D(mouse, sw, sh); // Amedo 2026-11-15
		foreach (var child in camerasRoot.Children)
		{
			if (!WorldToScreen(child.Transform.World.Translation, sw, sh, out var screen)) continue;
			var hitMin = _cameraIconTexture is not null ? CameraIconMin : new System.Numerics.Vector2(-11f, -12.5f); // Amedo 2026-10-04
			var hitMax = _cameraIconTexture is not null ? CameraIconMax : new System.Numerics.Vector2(11f, 7.5f); // Amedo 2026-10-04
			if (mouse.X >= screen.X + hitMin.X && mouse.X <= screen.X + hitMax.X &&
			    mouse.Y >= screen.Y + hitMin.Y && mouse.Y <= screen.Y + hitMax.Y)
				return child;
		}
		return null;
	}

	private int _undoCountSeen = -1;

	private bool KeepHeldPictureFresh()
	{
		var io = ImGui.GetIO();
		bool touched = ImGui.IsAnyItemActive() || io.WantTextInput || _undoStack.Count != _undoCountSeen
		               || ImGui.IsMouseDown(ImGuiMouseButton.Left) || ImGui.IsMouseDown(ImGuiMouseButton.Right) || ImGui.IsMouseDown(ImGuiMouseButton.Middle)
		               || io.MouseWheel != 0f;
		for (var key = ImGuiKey.NamedKey_BEGIN; !touched && key < ImGuiKey.NamedKey_END; key++)
			touched = ImGui.IsKeyDown(key);
		_undoCountSeen = _undoStack.Count;
		if (touched) SceneTarget.DrawFresh(3);
		return touched; // Amedo 2026-11-29
	}
}
