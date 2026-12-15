using CrashEngine.Core;
using CrashEngine.Importer;
using CrashEngine.Renderer;
using Silk.NET.Input;
using Silk.NET.OpenGL;
using System.Numerics;
using TwinParticleSystem = Twinsanity.TwinsanityInterchange.Common.Particles.TwinParticleSystem;

namespace CrashLauncher;

// Amedo 2026-12-11
public sealed partial class GameScene
{
	private Entity? _fxStage;
	private ParticleStageView? _fxStageView;
	private (Vector3 Pos, float Yaw, float Pitch, float Speed)? _fxCameraRestore;
	private bool _fxCameraOrtho;
	private string? _fxPrevKey;
	private bool _fxPrevBurst;
	private bool _fxPrevPaused;
	private bool _fxPrevMeasured; // Amedo 2026-12-14
	private Vector3 _fxPrevCenter;
	private float _fxPrevRadius = 1f;
	private float _fxPrevRestartIn = -1f;

	private ParticleWorld? FxPreviewWorld => _fxStageView?.World;

	private void EnterParticleStage()
	{
		EnsureFxTexturePagesLoaded();
		if (_camera is not null)
		{
			_fxCameraRestore ??= _camera.SaveState();
			_fxCameraOrtho = _camera.Orthographic;
			_camera.Orthographic = false;
		}
		EnterStageBackdrop();
		_fxStage = new Entity("__ParticleStage");
		_fxStage.Add(new StageGrid());
		var view = new Entity("__ParticleStageView");
		view.Transform.Scale = new Vector3(-1f, 1f, 1f);
		_fxStageView = view.Add(new ParticleStageView());
		_fxStage.AddChild(view);
		LoadAndAddRoot(_fxStage);
		var keep = Roots.Where(r => r == _fxStage || r.Has<RenderPipeline>() || r.Has<CameraComponent>());
		Isolation = new RenderIsolation(_fxStage, keep);
		_fxPrevKey = null;
		PickSelectedLevelEmitter();
		_camera?.OrbitAround(Vector3.Zero, FxStageDistance, 145f, -15f); // Amedo 2026-12-14
	}

	private const float FxStageDistance = 5f; // Amedo 2026-12-14

	private void LeaveParticleStage()
	{
		Isolation = null;
		if (_fxStage is not null) { RemoveRoot(_fxStage); _fxStage = null; }
		_fxStageView = null;
		_fxPrevKey = null;
		if (_camera is not null)
		{
			_camera.OrbitTarget = null;
			if (_fxCameraRestore is { } c) _camera.RestoreState(c);
			_camera.Orthographic = _fxCameraOrtho;
		}
		_fxCameraRestore = null;
		LeaveStageBackdrop();
	}

	private void PickSelectedLevelEmitter()
	{
		if (_selected?.Get<ParticleEmitterMarker>()?.Source is not { } em) return;
		var src = Roots.FirstOrDefault(r => r.Has<ChunkSource>())?.Get<ChunkSource>();
		if (src?.Rm2Path is null) return;
		_fxSelected = ParticleNames.Clean(em.Name);
		_fxSelectedLevel = System.IO.Path.ChangeExtension(src.Rm2Path, null);
		_fxPrevBurst = false;
	}

	private void UpdateParticleWorkspace()
	{
		UpdateFxPreview();
		if (TextTyping) return;
		if (Input.KeyDown(Key.Escape)) _pendingWorkspace = Workspace.Scene;
		if (Input.KeyDown(Key.Space)) _fxPrevPaused = !_fxPrevPaused;
		if (Input.KeyDown(Key.F)) FrameParticleStage();
	}

	private void UpdateFxPreview()
	{
		if (_fxStageView is not { } stage) return;
		stage.Pages = _fxTexturePages;
		var systems = FxPreviewSystems(out string key);
		if (_fxPrevKey != key)
		{
			stage.Rebuild(systems, _fxPrevBurst);
			_fxPrevKey = key;
			_fxPrevMeasured = false; // Amedo 2026-12-14
			_fxPrevRestartIn = -1f;
		}
		var world = stage.World;
		world.Advance(_fxPrevPaused ? 0f : EngineTime.Delta, null, distanceGating: false);
		if (_fxPrevBurst && !_fxPrevPaused)
		{
			float now = world.RenderTime;
			if (world.Emitters.All(e => e.Finished && !e.AnyAlive(now)))
			{
				if (_fxPrevRestartIn < 0f) _fxPrevRestartIn = 0.6f;
				_fxPrevRestartIn -= EngineTime.Delta;
				if (_fxPrevRestartIn <= 0f) { world.Reset(); _fxPrevRestartIn = -1f; }
			}
		}

		if (ParticleFx.LiveBounds(world, _fxStageView.Transform.World, out var mn, out var mx))
		{
			var c = (mn + mx) * 0.5f;
			float r = MathF.Max(GameMath.Length(mx - mn) * 0.5f, 0.25f);
			if (!_fxPrevMeasured) // Amedo 2026-12-14
			{
				_fxPrevCenter = c;
				_fxPrevRadius = r;
				_fxPrevMeasured = true;
			}
			else
			{
				float k = 1f - MathF.Exp(-EngineTime.Delta * 2f);
				_fxPrevCenter = Vector3.Lerp(_fxPrevCenter, c, k);
				_fxPrevRadius += (r - _fxPrevRadius) * (r > _fxPrevRadius ? k : k * 0.15f);
			}
		}
	}

	private List<TwinParticleSystem> FxPreviewSystems(out string key)
	{
		key = "";
		var systems = new List<TwinParticleSystem>();
		if (_fxSelected is null || _fxSelectedLevel is null) return systems;
		var src = Roots.FirstOrDefault(r => r.Has<ChunkSource>())?.Get<ChunkSource>();
		var names = _fxWholeFamily ? FxFamilyOf(_fxSelected, _fxSelectedLevel) : new List<string> { _fxSelected };
		foreach (var name in names)
			if (ResolveGlobalParticleSystem(_fxSelectedLevel, name, src) is { } sys) systems.Add(sys);
		key = $"{_fxSelectedLevel}|{string.Join(",", names)}|{_fxPrevBurst}";
		return systems;
	}

	private List<string> FxFamilyOf(string name, string level)
	{
		string familyKey = GetFxFamilyKey(name);
		if (_fxGlobalCatalog is null) return new List<string> { name };
		return _fxGlobalCatalog.Where(e => e.Level == level && GetFxFamilyKey(e.Name) == familyKey)
			.Select(e => e.Name).Distinct().ToList();
	}

	private void FrameParticleStage()
	{
		if (_camera is null) return;
		const float fov = 50f * MathF.PI / 180f;
		_camera.OrbitAround(_fxPrevMeasured ? _fxPrevCenter : Vector3.Zero, MathF.Max(1f, _fxPrevRadius / MathF.Sin(fov * 0.5f)), 145f, -15f); // Amedo 2026-12-14
	}

	private void RestartFxPreview()
	{
		FxPreviewWorld?.Reset();
		_fxPrevRestartIn = -1f;
	}

	private sealed class ParticleStageView : Component
	{
		public ParticleWorld World { get; private set; } = new();
		public MeshDecoder.ParticleTexturePage[]? Pages { get; set; }

		public override bool IsTranslucent => true;

		public void Rebuild(List<TwinParticleSystem> systems, bool burst)
		{
			World = new ParticleWorld();
			World.Rng = World.Decals.Rng = new GameRandom();
			foreach (var sys in systems)
			{
				var def = ParticleFx.DefFor(sys);
				World.Emitters.Add(new ParticleEmitterSim(def, World, def.Phase, burst ? 1 : 0));
			}
		}

		public override void OnRender(GL gl)
		{
			var pipeline = RenderPipeline.Instance;
			if (pipeline?.Camera is not { } camera || Pages is null || World.Emitters.Count == 0) return;
			ParticleFx.Draw(gl, World, camera.View, camera.Projection, Transform.World, Pages, drawDistanceCull: false);
			pipeline.Shader.Use();
		}
	}
}
