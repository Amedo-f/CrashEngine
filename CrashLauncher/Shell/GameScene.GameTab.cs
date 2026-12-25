using System.Numerics;
using CrashEngine.Core;
using CrashEngine.Importer;
using CrashEngine.Renderer;
using CrashEngine.Runtime.Debug;
using CrashEngine.Runtime.Screen;

namespace CrashLauncher;

// Amedo 2026-12-21
public sealed partial class GameScene
{
    private enum ViewTab { Scene, Game }

    private const int GameViewSlot = 1;
    private const float GameViewFov = 45f;

    private ViewTab _viewTab = ViewTab.Scene;
    private Func<Component, bool>? _gameViewFilter;
    private Func<Component, bool>? _noCameraFilter;
    private bool _fullViewFreeCamera;
    private bool _mainGameCamera;
    private bool _gameViewNoCamera;
    private bool _gameViewReady;
    private CameraComponent? _gameViewCamera;
    private (int X, int Y, int W, int H)? _gameScreen;
    private (int X, int Y, int W, int H)? _extraGameView;

    private bool SceneViewShown => !PlayFullView && (_workspace != Workspace.Scene || Shown(ViewWindow.Scene));
    private bool GameViewShown => PlayFullView || (_workspace == Workspace.Scene && Shown(ViewWindow.Game));
    private bool SceneToolsOn => SceneViewShown;
    private bool GameScreenOn => Simulating && GameViewShown && _gameScreen is not null;
    private bool GameOnMain => PlayFullView ? !_fullViewFreeCamera : GameViewShown && !SceneViewShown;

    private Vector2 GameOrigin => _gameScreen is { } g ? new Vector2(g.X, g.Y) : ViewOrigin;
    private Vector2 GameSize => _gameScreen is { } g ? new Vector2(g.W, g.H) : new Vector2(ViewW, ViewH);
    private float GameAspect => _gameScreen is { W: > 0, H: > 0 } g ? (float)g.W / g.H : _camera?.Aspect ?? 16f / 9f;

    private void ShowViewTab(ViewTab tab)
    {
        _viewTab = tab;
        if (ViewsMerged) _mergedShowsGame = tab == ViewTab.Game;
        FocusView(tab == ViewTab.Game ? ViewWindow.Game : ViewWindow.Scene);
    }

    private void SyncGameCameraWithView()
    {
        _simGameCamera = PlayFullView ? !_fullViewFreeCamera : !ViewsMerged || _mergedShowsGame;
        bool main = GameOnMain && (Simulating || _playerCamera is { Active: true });
        if (main == _mainGameCamera) return;
        _mainGameCamera = main;
        if (main) SaveSceneCamera();
        else if (!RestoreSceneCamera() && _camera is not null) _camera.External = false;
    }

    private void UpdateGameView()
    {
        SyncGameCameraWithView();
        PlaceGameViewBeforePlay();
    }

    private void ShowGameCamera(in Vector3 eye, in Vector3 forward, in Vector3 up, float fov, float near, float far, in Vector2 shift)
    {
        if (_mainGameCamera && _camera is not null)
        {
            _camera.SetExternal(eye, forward, up, fov, near, far, shift);
            _gameViewReady = false;
            return;
        }
        var cam = _gameViewCamera ??= new Entity("__GameViewCamera").Add(new CameraComponent());
        if (_gameScreen is { } g) cam.OnResize(g.W, g.H);
        cam.SetExternal(eye, forward, up, fov, near, far, shift);
        _gameViewReady = true;
    }

    private void ApplyViewRenderFilter()
    {
        _gameViewFilter ??= c => !EditorOnly(c);
        bool hide = (GameOnMain || PlayFullView) && _simPipeline?.NoCamera != true;
        if (hide) CrashEngine.Core.Scene.RenderFilter = _gameViewFilter;
        else if (ReferenceEquals(CrashEngine.Core.Scene.RenderFilter, _gameViewFilter)) CrashEngine.Core.Scene.RenderFilter = null;
    }

    private Action? _extraViewsHook;

    private void PlaceFullGameView()
    {
        var engine = Engine.Instance;
        var full = (0, 0, engine.Width, engine.Height);
        _gameScreen = FitGameArea(full);
        _extraGameView = null;
        engine.SceneViewport = _gameScreen == full ? null : _gameScreen;
    }

    private void PlaceGameView((int X, int Y, int W, int H)? window)
    {
        _gameScreen = window is { } w ? FitGameArea(w) : null;
        _extraGameView = !PlayFullView && _workspace == Workspace.Scene && Shown(ViewWindow.Scene) ? _gameScreen : null;
    }

    private void PlaceGameViewBeforePlay()
    {
        if (Simulating) return;
        _gameViewNoCamera = false;
        _gameViewReady = false;
        if (_playerCamera is not { Active: true } marker || _camera is null) return;
        var world = marker.Transform.World;
        var forward = -new Vector3(world.M31, world.M32, world.M33);
        var up = new Vector3(world.M21, world.M22, world.M23);
        if (GameMath.LengthSquared(forward) <= 0f) return;
        forward = GameMath.Normalize(forward);
        up = GameMath.LengthSquared(up) > 0f ? GameMath.Normalize(up) : Vector3.UnitY;
        ShowGameCamera(world.Translation, forward, up, ScreenFit.FovDegrees(GameViewFov, GameAspect), _camera.Near, _camera.Far, Vector2.Zero);
    }

    private void RenderGameView()
    {
        if (_extraGameView is not { } area || RenderPipeline.Instance is not { } pipeline) return;
        if (!_gameViewNoCamera && (!_gameViewReady || _gameViewCamera is null)) return;
        var mainCamera = pipeline.Camera;
        var filter = CrashEngine.Core.Scene.RenderFilter;
        bool noCamera = pipeline.NoCamera;
        try
        {
            if (_gameViewCamera is not null) pipeline.Camera = _gameViewCamera;
            pipeline.NoCamera = _gameViewNoCamera;
            CrashEngine.Core.Scene.RenderFilter = _gameViewNoCamera ? _noCameraFilter ??= static c => c is RenderPipeline : _gameViewFilter;
            Engine.Instance.RenderSceneView(area, GameViewSlot);
        }
        finally
        {
            pipeline.Camera = mainCamera;
            pipeline.NoCamera = noCamera;
            CrashEngine.Core.Scene.RenderFilter = filter;
        }
    }

    private bool EditorOnly(Component c)
    {
        if (c is GizmoRenderer or ObjectCollisionOverlay or GameCameraOverlay or SelectedCollisionLines) return true;
        for (var e = c.Entity; e is not null; e = e.Parent)
        {
            if (e.Name.StartsWith("__", StringComparison.Ordinal)) return true;
            if (ReferenceEquals(e, _triggersRoot) || ReferenceEquals(e, _camerasRoot) || ReferenceEquals(e, _positionsRoot) ||
                ReferenceEquals(e, _aiPosRoot) || ReferenceEquals(e, _loadScenesRoot) || ReferenceEquals(e, _particleEmittersRoot) ||
                ReferenceEquals(e, _lightsRoot) || ReferenceEquals(e, _objectCollisionRoot)) return true;
            if (e.Has<CollisionMesh>() || e.Has<CollisionShapeMarker>()) return true;
        }
        return false;
    }
}
