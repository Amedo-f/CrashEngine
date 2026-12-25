using System.Numerics;
using CrashEngine.Core;
using ImGuiNET;

namespace CrashLauncher;

// Amedo 2026-12-21
public sealed partial class GameScene
{
    private enum ViewWindow { Scene, Game, Animation, Particles }

    private static readonly string[] ViewTitles = ["Scene###SceneView", "Game###GameView", "Animation###AnimationView", "Particles###ParticlesView"];
    private static readonly string[] ViewNames = ["Scene", "Game", "Animation", "Particles"];

    private ViewWindow _liveView = ViewWindow.Scene;
    private ViewWindow _focusedView = ViewWindow.Scene;
    private ViewWindow? _focusViewNext;
    private int _focusHold;
    private readonly (int X, int Y, int W, int H)?[] _viewAreas = new (int X, int Y, int W, int H)?[4];
    private readonly uint[] _viewDock = new uint[4];
    private readonly bool[] _viewRedock = new bool[4];
    private readonly int[] _viewLoose = new int[4];
    private readonly ViewPicture?[] _viewPictures = new ViewPicture?[4];
    private (ViewWindow View, (int X, int Y, int W, int H) Area)? _mainDrawn, _extraDrawn;
    private bool _anyViewCovered;
    private static bool _rootNodeMissing;

    private ViewWindow ViewOfWorkspace(Workspace ws) => ws switch
    {
        Workspace.Animation => ViewWindow.Animation,
        Workspace.Particles => ViewWindow.Particles,
        _ => _viewTab == ViewTab.Game ? ViewWindow.Game : ViewWindow.Scene,
    };

    private static Workspace WorkspaceOfView(ViewWindow view) => view switch
    {
        ViewWindow.Animation => Workspace.Animation,
        ViewWindow.Particles => Workspace.Particles,
        _ => Workspace.Scene,
    };

    private bool Shown(ViewWindow view) => _viewAreas[(int)view] is not null;

    private void FocusView(ViewWindow view)
    {
        _focusedView = view;
        _focusViewNext = view;
        _focusHold = 2;
    }

    private static unsafe uint CentralNodeId(uint dockSpaceId)
    {
        IntPtr node = igDockBuilderGetCentralNode(dockSpaceId);
        return node == IntPtr.Zero ? 0u : *(uint*)node;
    }

    private static unsafe bool InDockSpace(uint dockId, uint dockSpaceId)
    {
        IntPtr node = igDockBuilderGetNode(dockId);
        if (node == IntPtr.Zero) return false;
        if (_rootNodeMissing) return true;
        try
        {
            IntPtr root = igDockNodeGetRootNode(node);
            return root != IntPtr.Zero && *(uint*)root == dockSpaceId;
        }
        catch (EntryPointNotFoundException)
        {
            _rootNodeMissing = true;
            return true;
        }
    }

    private void DrawViewWindows(uint dockSpaceId)
    {
        if (_anyViewCovered) KeepViewPictures();
        uint central = CentralNodeId(dockSpaceId);
        ImGui.GetIO().ConfigWindowsMoveFromTitleBarOnly = true;
        _anyViewCovered = false;
        Array.Clear(_viewAreas);
        for (int i = 0; i < _viewAreas.Length; i++)
        {
            var window = (ViewWindow)i;
            if (MergedAway(window)) continue;
            var shows = ShownIn(window);
            _viewAreas[(int)shows] = DrawViewWindow(window, shows, dockSpaceId, central);
        }
        _liveView = PickLiveView();
        if (!Simulating && WorkspaceOfView(_liveView) != _workspace) _pendingWorkspace = WorkspaceOfView(_liveView);
        if (_liveView == ViewWindow.Scene) _viewTab = ViewTab.Scene;
        else if (_liveView == ViewWindow.Game) _viewTab = ViewTab.Game;
        PlaceGameView(_viewAreas[(int)ViewWindow.Game]);
        PlaceMainView();
    }

    private void PlaceMainView()
    {
        ViewWindow main = _workspace switch
        {
            Workspace.Animation => ViewWindow.Animation,
            Workspace.Particles => ViewWindow.Particles,
            _ => Shown(ViewWindow.Scene) || !Shown(ViewWindow.Game) ? ViewWindow.Scene : ViewWindow.Game,
        };
        var area = main == ViewWindow.Game ? _gameScreen : _viewAreas[(int)main];
        if (area is { } a) _mainDrawn = (main, a);
        Engine.Instance.SceneViewport = _mainDrawn?.Area;
        _extraDrawn = _extraGameView is { } g ? (ViewWindow.Game, g) : null;
    }

    private void KeepViewPictures()
    {
        if (_mainDrawn is { } m) Keep(m.View, m.Area);
        if (_extraDrawn is { } x) Keep(x.View, x.Area);

        void Keep(ViewWindow view, (int X, int Y, int W, int H) area) =>
            (_viewPictures[(int)view] ??= new ViewPicture(Engine.Instance.GL)).CopyFromScreen(area);
    }

    private ViewWindow PickLiveView()
    {
        bool held = _focusHold > 0;
        if (held) _focusHold--;
        var want = held || Shown(_focusedView) ? _focusedView : _liveView;
        if (!held && !Shown(want))
            for (int i = 0; i < _viewAreas.Length; i++)
                if (_viewAreas[i] is not null) { want = (ViewWindow)i; break; }
        if (Simulating && WorkspaceOfView(want) != Workspace.Scene)
            want = Shown(_liveView) && WorkspaceOfView(_liveView) == Workspace.Scene ? _liveView
                : Shown(ViewWindow.Game) ? ViewWindow.Game
                : Shown(ViewWindow.Scene) ? ViewWindow.Scene
                : _viewTab == ViewTab.Game ? ViewWindow.Game : ViewWindow.Scene;
        return want;
    }

    private bool DrawnLive(ViewWindow view) => view switch
    {
        ViewWindow.Scene => _workspace == Workspace.Scene,
        ViewWindow.Game => _workspace == Workspace.Scene && (Simulating || _gameViewReady || _mainGameCamera),
        _ => WorkspaceOfView(view) == _workspace,
    };

    private (int X, int Y, int W, int H)? DrawViewWindow(ViewWindow window, ViewWindow view, uint dockSpaceId, uint central)
    {
        int i = (int)window;
        if (_viewRedock[i] && central != 0)
        {
            ImGui.SetNextWindowDockID(_viewDock[i] != 0 && InDockSpace(_viewDock[i], dockSpaceId) ? _viewDock[i] : central, ImGuiCond.Always);
            _viewRedock[i] = false;
        }
        else if (central != 0) ImGui.SetNextWindowDockID(central, ImGuiCond.FirstUseEver);
        if (_focusViewNext == window || _focusViewNext == view)
        {
            ImGui.SetNextWindowFocus();
            _focusViewNext = null;
        }
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        const ImGuiWindowFlags flags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoBackground;
        bool open = ImGui.Begin(ViewTitles[i], flags);
        ImGui.PopStyleVar();
        DrawViewMergeMenu(window);
        bool docked = ImGui.IsWindowDocked() && InDockSpace(ImGui.GetWindowDockID(), dockSpaceId);
        if (docked)
        {
            _viewDock[i] = ImGui.GetWindowDockID();
            _viewLoose[i] = 0;
        }
        else if (ImGui.IsMouseDown(ImGuiMouseButton.Left)) _viewLoose[i] = 0;
        else if (++_viewLoose[i] >= 3)
        {
            _viewRedock[i] = true;
            _viewLoose[i] = 0;
        }
        if (!open)
        {
            ImGui.End();
            return null;
        }
        bool focused = ImGui.IsWindowFocused(ImGuiFocusedFlags.RootAndChildWindows);
        if (_focusHold == 0 && focused) _focusedView = view;
        if (ViewsMerged && window == ViewWindow.Scene) DrawMergedViewToolbar(ImGui.GetCursorScreenPos(), ImGui.GetContentRegionAvail().X);
        else if (view == ViewWindow.Game) DrawGameViewToolbar(ImGui.GetCursorScreenPos(), ImGui.GetContentRegionAvail().X);
        var min = ImGui.GetCursorScreenPos();
        var size = ImGui.GetContentRegionAvail();
        bool usable = !(Simulating && WorkspaceOfView(view) != Workspace.Scene);
        if (!usable || !DrawnLive(view)) DrawViewCover(view, min, size, usable);
        else if (view == ViewWindow.Game) DrawGameViewBorder(min, size);
        var mouse = ImGui.GetMousePos();
        bool hovered = ImGui.IsWindowHovered() && mouse.X >= min.X && mouse.Y >= min.Y && mouse.X < min.X + size.X && mouse.Y < min.Y + size.Y;
        bool typing = ImGui.GetIO().WantTextInput;
        if (view == ViewWindow.Game)
        {
            if (Simulating && (hovered || focused) && !typing) ImGui.SetNextFrameWantCaptureKeyboard(false);
        }
        else if (hovered && usable && DrawnLive(view))
        {
            ImGui.SetNextFrameWantCaptureMouse(false);
            if (!typing) ImGui.SetNextFrameWantCaptureKeyboard(false);
        }
        if (view == ViewWindow.Game && usable && DrawnLive(view)) CaptureSimulatorTouchInView();
        ImGui.Dummy(Vector2.Max(size, Vector2.One));
        ImGui.End();
        if (size.X < 16f || size.Y < 16f) return null;
        return ((int)MathF.Round(min.X), (int)MathF.Round(min.Y), (int)MathF.Round(size.X), (int)MathF.Round(size.Y));
    }

    private void DrawGameViewBorder(Vector2 min, Vector2 size)
    {
        if (_gameScreen is not { } g) return;
        var dl = ImGui.GetWindowDrawList();
        uint bg = ImGui.GetColorU32(new Vector4(0.08f, 0.08f, 0.09f, 1f));
        var gMin = new Vector2(g.X, g.Y);
        var gMax = gMin + new Vector2(g.W, g.H);
        var max = min + size;
        if (gMin.Y > min.Y) dl.AddRectFilled(min, new Vector2(max.X, gMin.Y), bg);
        if (gMax.Y < max.Y) dl.AddRectFilled(new Vector2(min.X, gMax.Y), max, bg);
        if (gMin.X > min.X) dl.AddRectFilled(new Vector2(min.X, gMin.Y), new Vector2(gMin.X, gMax.Y), bg);
        if (gMax.X < max.X) dl.AddRectFilled(new Vector2(gMax.X, gMin.Y), new Vector2(max.X, gMax.Y), bg);
    }

    private void DrawViewCover(ViewWindow view, Vector2 min, Vector2 size, bool usable)
    {
        _anyViewCovered = true;
        var dl = ImGui.GetWindowDrawList();
        dl.AddRectFilled(min, min + size, ImGui.GetColorU32(ImGuiCol.WindowBg));
        string text;
        if (!usable) text = $"Stop the game to use {ViewNames[(int)view]}.";
        else if (_viewPictures[(int)view] is { Ready: true } picture)
        {
            float scale = MathF.Min(size.X / picture.Width, size.Y / picture.Height);
            var shown = new Vector2(picture.Width, picture.Height) * scale;
            var at = min + (size - shown) * 0.5f;
            dl.AddImage(picture.Texture, at, at + shown, new Vector2(0f, 1f), new Vector2(1f, 0f));
            return;
        }
        else if (view == ViewWindow.Game && _workspace == Workspace.Scene) text = "No player camera in this level yet. Press Play to see the game here.";
        else text = $"Click here to show {ViewNames[(int)view]}.";
        var t = ImGui.CalcTextSize(text);
        dl.AddText(min + (size - t) * 0.5f, ImGui.GetColorU32(ImGuiCol.TextDisabled), text);
    }

    private void FreeViewPictures()
    {
        for (int i = 0; i < _viewPictures.Length; i++)
        {
            _viewPictures[i]?.Dispose();
            _viewPictures[i] = null;
        }
    }
}
