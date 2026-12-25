using CrashEngine.Core;
using CrashEngine.Renderer;
using ImGuiNET;
using Silk.NET.OpenGL;
using Twinsanity.TwinsanityInterchange.Common.Lights;
using PS2AnyScenery = Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.SM2.PS2AnyScenery;
using TwinVec4 = Twinsanity.TwinsanityInterchange.Common.Vector4;
using System.Numerics;

namespace CrashLauncher;

// Amedo 2026-10-04
public sealed partial class GameScene
{
	private enum Workspace { Scene, Animation, Particles }

	private Workspace _workspace = Workspace.Scene;
	private Workspace? _pendingWorkspace;
	private bool _pendingWorkspaceReset;
	private string? _layout; // Amedo 2026-12-21
	private string? _savedWorkspaceLayout;
	private int _workspaceSaveTick;

	// Amedo
	private static string MigrateLayout(string ini) => ini
		.Replace("[Window][Scene##panel]", "[Window][Hierarchy##panel]")
		.Replace("[Window][Assets]", "[Window][Project##panel]")
		.Replace("[Window][Output]", "[Window][Console##panel]");

	private static string LayoutFile => System.IO.Path.Combine(AppContext.BaseDirectory, "editor_layout.ini"); // Amedo 2026-12-21

	// Amedo 2026-12-21
	private string Layout()
	{
		if (_layout is not null) return _layout;
		try
		{
			if (File.Exists(LayoutFile)) return _layout = MigrateLayout(File.ReadAllText(LayoutFile));
		}
		catch (Exception e) { _browser.Log($"Editor layout couldn't be read: {e.Message}"); }
		return DefaultDockLayout;
	}

	private void ApplyPendingWorkspaceLayout()
	{
		if (!_defaultLayoutApplied)
		{
			LeaveStageBackdrop(); // Amedo 2026-12-11
			ImGui.LoadIniSettingsFromMemory(Layout()); // Amedo 2026-12-21
			_defaultLayoutApplied = true;
			_savedWorkspaceLayout = null;
		}
		if (_pendingWorkspaceReset)
		{
			_pendingWorkspaceReset = false;
			ShowAllPanels();
			_layout = null; // Amedo 2026-12-21
			ImGui.LoadIniSettingsFromMemory(DefaultDockLayout);
			_savedWorkspaceLayout = null;
		}
		if (_pendingWorkspace is { } next && next != _workspace)
		{
			if (_workspace == Workspace.Animation) LeaveAnimationStage();
			if (_workspace == Workspace.Particles) LeaveParticleStage(); // Amedo 2026-12-11
			_workspace = next;
			if (next == Workspace.Animation) EnterAnimationStage();
			if (next == Workspace.Particles) EnterParticleStage(); // Amedo 2026-12-11
			FocusView(ViewOfWorkspace(next)); // Amedo 2026-12-21
		}
		_pendingWorkspace = null;
		if (++_workspaceSaveTick >= 120)
		{
			_workspaceSaveTick = 0;
			StoreWorkspaceLayout(force: false);
		}
	}

	private void StoreWorkspaceLayout(bool force)
	{
		string ini = ImGui.SaveIniSettingsToMemory();
		if (!force && ini == _savedWorkspaceLayout) return;
		_layout = ini; // Amedo 2026-12-21
		_savedWorkspaceLayout = ini;
		try { File.WriteAllText(LayoutFile, ini); }
		catch (Exception e) { _browser.Log($"Editor layout couldn't be saved: {e.Message}"); }
	}

	private void ResetWorkspaceLayout() => _pendingWorkspaceReset = true;

	private void ShowAllPanels()
	{
		_windowChrome.Show("Hierarchy", ref _showHierarchy); // Amedo 2026-12-11
		_windowChrome.Show("Inspector", ref _showInspector); // Amedo 2026-12-11
		_windowChrome.Show("Project", ref _showProject); // Amedo 2026-12-11
		_windowChrome.Show("Console", ref _showConsole); // Amedo 2026-12-11
		_windowChrome.Show("Characters", ref _showAnimCharacters); // Amedo 2026-12-11
		_windowChrome.Show("Bones", ref _showAnimBones); // Amedo 2026-12-11
		_windowChrome.Show("Timeline", ref _showAnimTimeline); // Amedo 2026-12-11
		_windowChrome.Show("Effects", ref _showFxEffects); // Amedo 2026-12-11
		_windowChrome.Show("Curves", ref _showFxCurves); // Amedo 2026-12-11
	}

	private static readonly Vector3 StageBackdrop = new(0.239f, 0.239f, 0.239f); // Amedo 2026-12-11
	private static readonly PS2AnyScenery StageLights = BuildStageLights(); // Amedo 2026-12-11

	// Amedo 2026-12-11
	private static PS2AnyScenery BuildStageLights()
	{
		var s = new PS2AnyScenery { HasLighting = true };
		s.AmbientLights.Add(new AmbientLight { Radius = 1.1f, Color = new TwinVec4(1f, 1f, 1f, 1f) });
		s.DirectionalLights.Add(StageLight(1.2f, GameMath.Normalize(new Vector3(0.4f, 0.8f, 0.45f))));
		s.DirectionalLights.Add(StageLight(0.5f, GameMath.Normalize(new Vector3(-0.5f, 0.3f, -0.6f))));
		return s;
	}

	private static DirectionalLight StageLight(float strength, Vector3 toLight) => new()
	{
		Radius = strength,
		Color = new TwinVec4(1f, 1f, 1f, 1f),
		UnkVec3 = new TwinVec4(toLight.X, toLight.Y, toLight.Z, 0f),
	};
	private static bool _stageSkyHidden;
	private static IReadOnlyList<(GpuMesh Mesh, Material Mat)>? _stageSkyBackup;
	private static (int? Fog, Vector3 Color)? _stageFogBackup; // Amedo 2026-12-11

	// Amedo 2026-12-11
	private sealed class StageGrid : Component
	{
		private const int Extent = 40;
		private GpuMesh? _mesh;

		public override void OnLoad()
		{
			var verts = new List<GpuMesh.Vertex>();
			var minor = new Vector4(0.275f, 0.275f, 0.275f, 1f);
			var major = new Vector4(0.33f, 0.33f, 0.33f, 1f);
			var axisX = new Vector4(0.72f, 0.24f, 0.29f, 1f);
			var axisZ = new Vector4(0.42f, 0.62f, 0.16f, 1f);
			for (int i = -Extent; i <= Extent; i++)
			{
				if (i == 0) continue;
				var col = i % 5 == 0 ? major : minor;
				verts.Add(V(new Vector3(-Extent, 0f, i), col));
				verts.Add(V(new Vector3(Extent, 0f, i), col));
				verts.Add(V(new Vector3(i, 0f, -Extent), col));
				verts.Add(V(new Vector3(i, 0f, Extent), col));
			}
			verts.Add(V(new Vector3(-Extent, 0f, 0f), axisX));
			verts.Add(V(new Vector3(Extent, 0f, 0f), axisX));
			verts.Add(V(new Vector3(0f, 0f, -Extent), axisZ));
			verts.Add(V(new Vector3(0f, 0f, Extent), axisZ));
			_mesh = new GpuMesh(Engine.Instance.GL, verts.ToArray(), PrimitiveType.Lines);
		}

		public override void OnRender(GL gl)
		{
			if (_mesh is null || RenderPipeline.Instance is not { } pipeline) return;
			Material.ApplyVertexColorsOnly(pipeline.Shader, Matrix4x4.CreateTranslation(Transform.World.Translation)); // Amedo 2026-11-15
			GlState.Culling(gl, false);
			_mesh.Draw(gl);
		}

		public override void OnDestroy() => _mesh?.Dispose();

		private static GpuMesh.Vertex V(Vector3 p, Vector4 c) => new() { Position = p, Normal = Vector3.UnitY, UV = Vector2.Zero, Color = c };
	}

	// Amedo 2026-12-11
	private static void EnterStageBackdrop()
	{
		if (_stageSkyHidden) return;
		_stageSkyBackup = RenderPipeline.SkydomeOverride;
		RenderPipeline.SkydomeOverride = Array.Empty<(GpuMesh, Material)>();
		_stageSkyHidden = true;
		if (RenderPipeline.Instance is not { } rp) return;
		_stageFogBackup = (rp.FogOverride, rp.FogOverrideColor);
		rp.FogOverride = -1;
		rp.FogOverrideColor = StageBackdrop;
	}

	// Amedo 2026-12-11
	private static void LeaveStageBackdrop()
	{
		if (!_stageSkyHidden) return;
		RenderPipeline.SkydomeOverride = _stageSkyBackup;
		_stageSkyHidden = false;
		_stageSkyBackup = null;
		if (_stageFogBackup is { } fog && RenderPipeline.Instance is { } rp) (rp.FogOverride, rp.FogOverrideColor) = fog;
		_stageFogBackup = null;
	}

	private const float WorkspaceTabHeight = 24f;
	private float _topBarPlayWidth;

	// Amedo 2026-12-21
	private void DrawTopBarPlay(int width)
	{
		if (_workspace != Workspace.Scene) return;
		float minX = ImGui.GetItemRectMax().X - ImGui.GetWindowPos().X + 16f;
		ImGui.SameLine(MathF.Max(minX, (width - _topBarPlayWidth) * 0.5f));
		ImGui.BeginGroup();
		if (_simulation is not null) DrawStopButton();
		else DrawPlayButton();
		ImGui.EndGroup();
		_topBarPlayWidth = ImGui.GetItemRectSize().X;
	}

	private bool _defaultLayoutApplied;

	private const string DefaultDockLayout = // Amedo 2026-12-21
@"[Window][##dockhost]
Pos=0,32
Size=1920,977
Collapsed=0

[Window][Hierarchy##panel]
Pos=0,32
Size=325,400
Collapsed=0
DockId=0x00000003,0

[Window][Characters##anim]
Pos=0,32
Size=325,400
Collapsed=0
DockId=0x00000003,1

[Window][Effects##fx]
Pos=0,32
Size=325,400
Collapsed=0
DockId=0x00000003,2

[Window][Bones##anim]
Pos=0,434
Size=325,326
Collapsed=0
DockId=0x00000007,0

[Window][Inspector##panel]
Pos=1505,32
Size=415,977
Collapsed=0
DockId=0x00000006,0

[Window][Project##panel]
Pos=0,762
Size=1503,247
Collapsed=0
DockId=0x00000001,0

[Window][Console##panel]
Pos=0,762
Size=1503,247
Collapsed=0
DockId=0x00000001,1

[Window][Behaviour##panel]
Pos=0,762
Size=1503,247
Collapsed=0
DockId=0x00000001,2

[Window][Timeline##anim]
Pos=0,762
Size=1503,247
Collapsed=0
DockId=0x00000001,3

[Window][Curves##fx]
Pos=0,762
Size=1503,247
Collapsed=0
DockId=0x00000001,4

[Window][Scene###SceneView]
Pos=327,32
Size=1176,728
Collapsed=0
DockId=0x00000002,0

[Window][Game###GameView]
Pos=327,32
Size=1176,728
Collapsed=0
DockId=0x00000002,1

[Window][Animation###AnimationView]
Pos=327,32
Size=1176,728
Collapsed=0
DockId=0x00000002,2

[Window][Particles###ParticlesView]
Pos=327,32
Size=1176,728
Collapsed=0
DockId=0x00000002,3

[Docking][Data]
DockSpace         ID=0x50DE06D3 Window=0x5B220BC7 Pos=0,32 Size=1920,977 Split=X
  DockNode        ID=0x00000005 Parent=0x50DE06D3 SizeRef=1503,977 Split=Y
    DockNode      ID=0x00000004 Parent=0x00000005 SizeRef=1503,728 Split=X
      DockNode    ID=0x00000008 Parent=0x00000004 SizeRef=325,728 Split=Y
        DockNode  ID=0x00000003 Parent=0x00000008 SizeRef=325,400
        DockNode  ID=0x00000007 Parent=0x00000008 SizeRef=325,326
      DockNode    ID=0x00000002 Parent=0x00000004 SizeRef=1176,728 CentralNode=1
    DockNode      ID=0x00000001 Parent=0x00000005 SizeRef=1503,247
  DockNode        ID=0x00000006 Parent=0x50DE06D3 SizeRef=415,977
";
}
