using System.Numerics;
using System.Reflection;
using CrashEngine.Core;
using CrashEngine.Runtime.Game;
using CrashEngine.Runtime.Screen;
using CrashEngine.Runtime.Screen.Oleg;
using ImGuiNET;
using OlegUi = CrashEngine.Runtime.Screen.Oleg.Oleg;

namespace CrashLauncher;

public sealed partial class GameScene
{
    private sealed record UiMenuScreen(string Key, string Name, int Depth, MenuWidget? Widget, MenuPage? Page, int Group)
    {
        public string Label { get; } = Name + "##" + Key;
    }

    private const int UiMenuSettleFrames = 60, UiMenuSettleTicks = 150;

    private GameScreen? _menuScreen;
    private OlegUi? _menuOleg;
    private string? _menuLanguage;
    private readonly OlegClock _menuClock = new();
    private readonly ScreenDraw _menuDraw = new();
    private readonly List<UiMenuScreen> _menuScreens = new();
    private long _menuCheckedAt = long.MinValue;
    private int _menuDrawnFrame = -2, _menuVersion;
    private string? _menuShownKey;

    private void DrawUiStartMenu()
    {
        if (Simulating)
        {
            ForgetUiMenu();
            ImGui.TextDisabled("Stop Play to see the menus here.");
            return;
        }
        if (_menuDrawnFrame != ImGui.GetFrameCount() - 1) ForgetUiMenu();
        ReloadUiMenuIfAsked();
        _menuDrawnFrame = ImGui.GetFrameCount();
        var oleg = EnsureUiMenu();
        if (oleg is null || _menuScreen is null) { ImGui.TextDisabled("The menu font or texts could not be read from the disc."); return; }
        if (!ReferenceEquals(_menuLevelScene, CodeSource?.Rm2))
        {
            _menuLevelScene = CodeSource?.Rm2;
            _menuLevel = null;
            SetUiMenuProgressLevel(oleg, UiMenuShownLevel());
            SettleUiMenu(oleg);
        }

        ImGui.BeginChild("##uiMenuScreens", new Vector2(190f, -1f), ImGuiChildFlags.Border);
        DrawUiMenuScreenTree(oleg);
        ImGui.EndChild();

        const float sideWidth = 280f;
        ImGui.SameLine();
        ImGui.BeginChild("##uiMenuView", new Vector2(MathF.Max(100f, ImGui.GetContentRegionAvail().X - sideWidth - ImGui.GetStyle().ItemSpacing.X), -1f), ImGuiChildFlags.Border);
        CollectUiMenuElements(oleg, _menuScreen);
        var avail = ImGui.GetContentRegionAvail();
        var size = new Vector2(avail.X, avail.X * 0.75f);
        if (size.Y > avail.Y) size = new Vector2(avail.Y / 0.75f, avail.Y);
        var origin = ImGui.GetCursorScreenPos() + new Vector2(MathF.Max(0f, (avail.X - size.X) * 0.5f), 0f);
        var list = ImGui.GetWindowDrawList();
        list.AddRectFilled(origin, origin + size, 0xFF000000u);
        list.PushClipRect(origin, origin + size, true);
        _menuDraw.Draw(_menuScreen, list, origin, size, _menuVersion);
        ImGui.SetCursorScreenPos(origin);
        ImGui.InvisibleButton("##uiMenuCanvas", size);
        DrawUiMenuOverlay(list, origin, size, ImGui.IsItemHovered());
        list.PopClipRect();
        ImGui.EndChild();

        ImGui.SameLine();
        ImGui.BeginChild("##uiMenuSide", new Vector2(sideWidth, -1f), ImGuiChildFlags.Border);
        DrawUiMenuLevelPicker(oleg);
        DrawUiMenuGameOverPicker(oleg);
        DrawUiMenuHierarchy();
        DrawUiMenuInspector();
        ImGui.EndChild();
    }

    private OlegUi? EnsureUiMenu()
    {
        long now = Environment.TickCount64;
        if (_menuOleg is not null && now - _menuCheckedAt < 1000) return _menuOleg;
        _menuCheckedAt = now;
        var settings = CurrentPlaySettings(CodeSource);
        string key = (settings.LanguageDirectory ?? "") + "|" + settings.DiscLanguage;
        if (_menuOleg is not null && _menuLanguage == key) return _menuOleg;
        ForgetUiMenu();
        _menuLanguage = key;
        _menuLanguageDir = settings.LanguageDirectory;
        var screen = GameScreen.Load(DiscCrash6, null, settings.LanguageDirectory, settings.DiscLanguage, CodeSource?.GlobalRm2, settings.SavedChunksDirectory);
        if (screen.Font is null || screen.CodeTexts is null) { screen.Dispose(); return null; }
        var oleg = new OlegUi(screen.Font, new GameProgress(), screen.CodeTexts, screen.Icons)
        {
            LanguageName_309758 = screen.DiscLanguage,
            ReadPicture = screen.ReadPicture,
        };
        screen.Oleg = oleg;
        oleg.Initialise_1700D8(null, screen.Font, screen.Font, screen.FrontendSounds, null);
        oleg.SetUpParticles_16D368(screen.ParticlePage_0);
        oleg.Picture_314 &= 0xFFFE01FFu;
        oleg.LoadPicture_170ED0(0, false);
        _menuLevelScene = CodeSource?.Rm2;
        SetUiMenuProgressLevel(oleg, UiMenuShownLevel());
        _menuScreen = screen;
        _menuOleg = oleg;
        _menuClock.Now_04 = 0;
        ListUiMenuScreens(oleg);
        if ((_menuScreens.FirstOrDefault(s => s.Key == _menuShownKey) ?? _menuScreens.FirstOrDefault()) is { } shown) ShowUiMenuScreen(oleg, shown);
        return oleg;
    }

    private void ForgetUiMenu()
    {
        if (_menuOleg is null && _menuScreen is null) return;
        _menuDraw.Dispose();
        _menuScreen?.Dispose();
        _menuScreen = null;
        _menuOleg = null;
        _menuLanguage = null;
        _menuCheckedAt = long.MinValue;
        _menuScreens.Clear();
        _menuWidgetNames = null;
        _menuElements.Clear();
        _menuElementsVersion = -1;
        _menuSelected = null;
        _menuTextUses = null;
        _menuTitle = null;
    }

    private void ListUiMenuScreens(OlegUi oleg)
    {
        _menuScreens.Clear();
        _menuTree = null;
        _menuScreens.Add(new UiMenuScreen(UiTitleScreenKey, "Title Screen", 0, null, null, -1));
        var seen = new HashSet<MenuPage>(ReferenceEqualityComparer.Instance);
        foreach (var field in typeof(OlegUi).GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            var widgets = field.GetValue(oleg) switch { MenuWidget m => new[] { m }, MenuWidget[] a => a, _ => Array.Empty<MenuWidget>() };
            for (int i = 0; i < widgets.Length; i++)
            {
                var widget = widgets[i];
                if (widget.Home_8C is not { } home || UiMenuGroupOf(oleg, widget) is not { } group) continue;
                string widgetKey = field.Name + (widgets.Length > 1 ? $"[{i}]" : "");
                AddUiMenuPage(widget, home, group, widgetKey, 0, seen, widgets.Length > 1 ? $" {i + 1}" : "");
            }
        }
    }

    private void AddUiMenuPage(MenuWidget widget, MenuPage page, int group, string widgetKey, int depth, HashSet<MenuPage> seen, string suffix = "")
    {
        if (!seen.Add(page) || page.GetType() == typeof(MenuPage)) return;
        string title = page.TitleString.Length > 0 ? page.TitleString : page.GetType().Name.Replace("Page", "");
        string name = string.Join(' ', title.Replace('~', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => char.ToUpperInvariant(w[0]) + w[1..]));
        _menuScreens.Add(new UiMenuScreen($"{widgetKey}/{page.GetType().Name}/{page.TitleText}", name + suffix, depth, widget, page, group)); // Amedo 2026-12-23
        foreach (var item in page.Items_3C)
            if (item.Linked_0C is { } linked) AddUiMenuPage(widget, linked, group, widgetKey, depth + 1, seen);
        foreach (var field in page.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            if (field.GetValue(page) is MenuPage child) AddUiMenuPage(widget, child, group, widgetKey, depth + 1, seen);
    }

    private static int? UiMenuGroupOf(OlegUi oleg, MenuWidget widget)
    {
        int slot = Array.IndexOf(oleg.Widgets_208, widget);
        if (slot < 0) return null;
        for (int g = 0; g < oleg.Groups_08.Length; g++)
            if (g != OlegUi.AllButOverlaysGroup && ((oleg.Groups_08[g] >> slot) & 1) != 0) return g;
        return null;
    }

    private void ShowUiMenuScreen(OlegUi oleg, UiMenuScreen target)
    {
        _menuShownKey = target.Key;
        oleg.Game_3095C8 = null;
        if (target.Widget is not { } widget || target.Page is not { } page)
        {
            ShowUiTitleScreen(oleg);
            SettleUiMenu(oleg);
            return;
        }
        try
        {
            if (widget.Phase == 3 && widget.Current_A4 is { } current)
            {
                if (ReferenceEquals(current, page)) return;
                current.Leave_25BA18(page);
                widget.Current_A4 = page;
                page.Enter_257570(current);
            }
            else
            {
                widget.Start_90 = page;
                oleg.Hide_259BC0(oleg.Groups_08[OlegUi.AllButOverlaysGroup], 0, 0);
                oleg.Show_259B20(oleg.Groups_08[target.Group], 0, 0);
                PrepareUiMenuGroup(oleg, target.Group);
            }
        }
        catch (Exception ex)
        {
            _browser.Log($"UI Browser: '{target.Name}' could not be shown here: {ex.Message}");
        }
        SettleUiMenu(oleg);
    }

    private void SettleUiMenu(OlegUi oleg)
    {
        var graphics = GraphicsSettings.Current;
        try
        {
            for (int i = 0; i < UiMenuSettleFrames; i++)
            {
                _menuClock.FrameTicks_08 = UiMenuSettleTicks;
                _menuClock.Now_04 += UiMenuSettleTicks;
                oleg.Update_1714A8(_menuClock, null, 0, null);
            }
        }
        catch (Exception ex)
        {
            _browser.Log($"UI Browser: the menu could not finish drawing: {ex.Message}");
        }
        if (GraphicsSettings.Current != graphics) GraphicsSettings.Set(graphics);
        _menuVersion++;
    }

    private void OpenUiMenuLink(MenuItem item)
    {
        if (_menuOleg is not { } oleg) return;
        var target = item.Linked_0C is { } linked
            ? _menuScreens.FirstOrDefault(s => ReferenceEquals(s.Page, linked))
            : _menuScreens.FirstOrDefault(s => s.Depth == 0 && string.Equals(s.Page?.TitleString, item.Text, StringComparison.OrdinalIgnoreCase));
        if (target is not null) ShowUiMenuScreen(oleg, target);
    }
}
