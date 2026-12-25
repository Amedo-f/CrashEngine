using System.Numerics;
using System.Reflection;
using System.Text.RegularExpressions;
using CrashEngine.Runtime.Screen;
using CrashEngine.Runtime.Screen.Oleg;
using ImGuiNET;
using OlegUi = CrashEngine.Runtime.Screen.Oleg.Oleg;

namespace CrashLauncher;

public sealed partial class GameScene
{
    private sealed class UiMenuElement
    {
        public string Name = "";
        public object Source = null!;
        public Widget? Widget;
        public Vector2 Min, Max;
        public int? TextLine;
        public string? Text;
        public GameFont.Page? Image;
        public ScreenItems.Item? Sprite;
        public readonly List<ScreenItems.Item> Sprites = new();
        public readonly List<UiMenuElement> Children = new();
        public float Area => MathF.Max(0f, Max.X - Min.X) * MathF.Max(0f, Max.Y - Min.Y);
        public bool Contains(Vector2 p) => p.X >= Min.X && p.X <= Max.X && p.Y >= Min.Y && p.Y <= Max.Y;
    }

    private readonly OverlayQueue _menuPickOverlay = new();
    private readonly List<UiMenuElement> _menuElements = new();
    private Dictionary<Widget, string>? _menuWidgetNames;
    private int _menuElementsVersion = -1;
    private object? _menuSelected;

    private static readonly Regex AddressSuffix = new("_[0-9A-F]{3,}$", RegexOptions.Compiled);

    private void CollectUiMenuElements(OlegUi oleg, GameScreen screen)
    {
        if (_menuElementsVersion == _menuVersion) return;
        _menuElementsVersion = _menuVersion;
        _menuElements.Clear();
        _menuWidgetNames ??= UiMenuWidgetNames(oleg);
        var overlay = _menuPickOverlay;
        overlay.FallbackFor = screen.FallbackFor;
        foreach (var w in UiMenuWidgets(oleg))
            if (UiMenuElementOf(w, overlay) is { } element) _menuElements.Add(element);
        if (UiTitleElement(oleg, overlay) is { } title) _menuElements.Add(title);
        ReselectUiMenuElement();
    }

    private static List<Widget> UiMenuWidgets(OlegUi oleg)
    {
        var seen = new HashSet<Widget>(ReferenceEqualityComparer.Instance);
        var widgets = new List<Widget>();
        foreach (var top in oleg.Widgets_208)
            for (var w = top; w is not null && seen.Add(w); w = w.Next_1C) widgets.Add(w);
        return widgets;
    }

    private UiMenuElement? UiMenuElementOf(Widget widget, OverlayQueue overlay)
    {
        var next = widget.Next_1C;
        widget.Next_1C = null;
        try
        {
            overlay.Begin(1f);
            widget.Draw_25A038(overlay);
            overlay.DrawOverlay_19B120();
        }
        finally
        {
            widget.Next_1C = next;
        }
        if (overlay.Items.Count == 0) return null;

        var element = new UiMenuElement
        {
            Widget = widget,
            Source = widget,
            Name = _menuWidgetNames!.TryGetValue(widget, out var name) ? name : widget.GetType().Name,
        };
        var texts = new Dictionary<object, UiMenuElement>(ReferenceEqualityComparer.Instance);
        bool haveShape = false;
        foreach (var item in overlay.Items)
        {
            if (item.Kind == ScreenItems.ItemKind.Glyph && item.Owner is { } owner && owner is not string)
            {
                if (!texts.TryGetValue(owner, out var text))
                {
                    texts[owner] = text = UiMenuTextElement(widget, owner);
                    text.Min = new Vector2(float.MaxValue);
                    text.Max = new Vector2(float.MinValue);
                    element.Children.Add(text);
                }
                Grow(text, item);
                continue;
            }
            if (!haveShape)
            {
                element.Min = new Vector2(float.MaxValue);
                element.Max = new Vector2(float.MinValue);
                haveShape = true;
            }
            Grow(element, item);
            if (item.Kind != ScreenItems.ItemKind.Sprite || item.Image is not { } image) continue;
            element.Sprites.Add(item);
            if (element.Image is null)
            {
                element.Image = image;
                element.Sprite = item;
            }
        }
        if (!haveShape)
        {
            if (element.Children.Count == 1) return element.Children[0];
            element.Min = new Vector2(element.Children.Min(c => c.Min.X), element.Children.Min(c => c.Min.Y));
            element.Max = new Vector2(element.Children.Max(c => c.Max.X), element.Children.Max(c => c.Max.Y));
        }
        return element;
    }

    private static UiMenuElement UiMenuTextElement(Widget widget, object owner)
    {
        var element = new UiMenuElement { Widget = widget, Source = owner };
        switch (owner)
        {
            case MenuItem item:
                element.Text = item.Text;
                if (item.Name_00 is null) element.TextLine = item.TextIndex;
                break;
            case MenuPage page:
                element.Text = page.TitleString;
                element.TextLine = page.TitleText;
                break;
            case Label label:
                element.Text = label.Texts_309770?[label.TextIndex_90] ?? "";
                element.TextLine = label.TextIndex_90;
                break;
            case StringLabel label:
                element.Text = label.Text_90;
                break;
        }
        element.Name = string.IsNullOrWhiteSpace(element.Text) ? owner.GetType().Name : element.Text!.Replace('~', ' '); // Amedo 2026-12-23
        return element;
    }

    private static void Grow(UiMenuElement element, in ScreenItems.Item item)
    {
        int corners = item.Kind == ScreenItems.ItemKind.Triangle ? 3 : 4;
        for (int i = 0; i < corners; i++)
        {
            var p = i switch { 0 => item.P0, 1 => item.P1, 2 => item.P2, _ => item.P3 };
            element.Min = Vector2.Min(element.Min, p);
            element.Max = Vector2.Max(element.Max, p);
        }
    }

    private static Dictionary<Widget, string> UiMenuWidgetNames(OlegUi oleg)
    {
        var names = new Dictionary<Widget, string>(ReferenceEqualityComparer.Instance);
        foreach (var field in typeof(OlegUi).GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            string name = AddressSuffix.Replace(field.Name, "");
            switch (field.GetValue(oleg))
            {
                case Widget w:
                    names.TryAdd(w, name);
                    break;
                case Widget?[] array:
                    for (int i = 0; i < array.Length; i++)
                        if (array[i] is { } item) names.TryAdd(item, $"{name} {i + 1}");
                    break;
            }
        }
        return names;
    }

    private UiMenuElement? UiMenuElementAt(Vector2 p)
    {
        UiMenuElement? best = null;
        foreach (var element in _menuElements)
        {
            if (element.Contains(p) && (best is null || element.Area < best.Area)) best = element;
            foreach (var child in element.Children)
                if (child.Contains(p) && (best is null || child.Area < best.Area)) best = child;
        }
        return best;
    }

    private UiMenuElement? FindUiMenuElement(object? source)
    {
        if (source is null) return null;
        foreach (var element in _menuElements)
        {
            if (ReferenceEquals(element.Source, source)) return element;
            foreach (var child in element.Children)
                if (ReferenceEquals(child.Source, source)) return child;
        }
        return null;
    }

    private void DrawUiMenuOverlay(ImDrawListPtr list, Vector2 origin, Vector2 size, bool hoveredView)
    {
        UiMenuElement? hovered = null;
        if (hoveredView)
        {
            var p = (ImGui.GetMousePos() - origin) / size;
            hovered = UiMenuElementAt(p);
            if (ImGui.IsMouseClicked(ImGuiMouseButton.Left)) _menuSelected = hovered?.Source;
            if (ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left) && hovered?.Source is MenuItem item) OpenUiMenuLink(item);
        }
        if (hovered is not null && !ReferenceEquals(hovered.Source, _menuSelected))
            list.AddRect(origin + hovered.Min * size, origin + hovered.Max * size, 0x90FFFFFFu, 0f, ImDrawFlags.None, 1f);
        if (FindUiMenuElement(_menuSelected) is { } selected)
            list.AddRect(origin + selected.Min * size, origin + selected.Max * size, 0xFF22B4FFu, 0f, ImDrawFlags.None, 2f);
    }

    private void DrawUiMenuHierarchy()
    {
        ImGui.SeparatorText("Elements");
        foreach (var element in _menuElements)
        {
            ImGui.PushID(element.GetHashCode());
            var flags = ImGuiTreeNodeFlags.OpenOnArrow | ImGuiTreeNodeFlags.DefaultOpen | ImGuiTreeNodeFlags.SpanAvailWidth;
            if (element.Children.Count == 0) flags |= ImGuiTreeNodeFlags.Leaf | ImGuiTreeNodeFlags.NoTreePushOnOpen;
            if (ReferenceEquals(element.Source, _menuSelected)) flags |= ImGuiTreeNodeFlags.Selected;
            bool open = ImGui.TreeNodeEx(element.Name, flags);
            if (ImGui.IsItemClicked() && !ImGui.IsItemToggledOpen()) _menuSelected = element.Source;
            if (open && element.Children.Count > 0)
            {
                foreach (var child in element.Children)
                {
                    ImGui.PushID(child.GetHashCode());
                    if (ImGui.Selectable(child.Name, ReferenceEquals(child.Source, _menuSelected), ImGuiSelectableFlags.AllowDoubleClick))
                    {
                        _menuSelected = child.Source;
                        if (ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left) && child.Source is MenuItem item) OpenUiMenuLink(item);
                    }
                    ImGui.PopID();
                }
                ImGui.TreePop();
            }
            ImGui.PopID();
        }
    }

    private void DrawUiMenuInspector()
    {
        ImGui.SeparatorText("Inspector");
        if (FindUiMenuElement(_menuSelected) is not { } element) { ImGui.TextDisabled("Click an element to select it."); return; }
        ImGui.Text(element.Name);
        if (element.TextLine is { } line) DrawUiMenuTextEditor(element, line);
        else if (element.Text is { } text) ImGui.TextWrapped(text.Replace('~', ' '));
        if (element.Image is { } image) DrawUiMenuImageEditor(element, image);
        if (element.Widget is { } widget) ImGui.TextDisabled($"Kind: {widget.GetType().Name}");
    }
}
