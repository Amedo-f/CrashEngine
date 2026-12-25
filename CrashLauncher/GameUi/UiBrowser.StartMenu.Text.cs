using System.Numerics;
using CrashEngine.Runtime.Screen;
using CrashEngine.Runtime.Screen.Oleg;
using ImGuiNET;
using OlegUi = CrashEngine.Runtime.Screen.Oleg.Oleg;

namespace CrashLauncher;

public sealed partial class GameScene
{
    private static readonly Vector4 UiMenuWarning = new(1f, 0.7f, 0.2f, 1f);

    private string? _menuLanguageDir;
    private readonly Dictionary<(string Language, int Line), string> _menuTextEdits = new();
    private Dictionary<int, int>? _menuTextUses;
    private int? _menuReselectLine;
    private bool _menuReloadAsked;

    private void DrawUiMenuTextEditor(UiMenuElement element, int line)
    {
        ImGui.TextDisabled($"Line {line} in Code.txt");
        ImGui.PushTextWrapPos(0f);
        ImGui.TextDisabled($"Original: {(OriginalTexts().CodeTexts?[line] ?? "").Replace('~', ' ')}"); // Amedo 2026-12-23
        if (_menuOleg is { } oleg && UiMenuTextUses(oleg).TryGetValue(line, out int uses) && uses > 1)
            ImGui.TextColored(UiMenuWarning, $"{uses} menu texts use this line. Changing it changes all of them.");
        ImGui.PopTextWrapPos();

        if (_menuLanguageDir is not { } language)
        {
            ImGui.TextWrapped("The original texts are read-only. Make an editable copy to change them.");
            if (ImGui.Button("Make an editable English copy##menutextcopy") && GetGameProject() is { } proj)
            {
                try
                {
                    CreateLanguageFromOriginal(proj, "English");
                    _browser.Log($"Text: {Path.Combine(LanguagesRoot, "English")} created from the disc and selected.");
                    AskUiMenuReload(line);
                }
                catch (Exception ex)
                {
                    _browser.Log($"Text: could not create the English copy: {ex.Message}");
                }
            }
            return;
        }

        var key = (language, line);
        if (!_menuTextEdits.TryGetValue(key, out var buffer)) buffer = (element.Text ?? "").Replace('~', '\n');
        if (RtlTextBox.Draw("##menutextedit", ref buffer, new Vector2(-1f, ImGui.GetTextLineHeight() * 3.2f), out bool committed))
        {
            _menuTextEdits[key] = buffer;
            ShowUiMenuTextLive(line, buffer);
        }
        bool empty = _menuTextEdits.TryGetValue(key, out var pending) && pending.Trim().Length == 0;
        ImGui.PushTextWrapPos(0f);
        if (empty) ImGui.TextColored(UiMenuWarning, "A text line can't be empty. Type something to save it.");
        ImGui.TextDisabled("Shows in Play and Build to PC. Build ISO keeps the disc text.");
        ImGui.PopTextWrapPos();
        if (!committed || empty || pending is null) return;
        try
        {
            GameTexts.SetLine(Path.Combine(language, GameTexts.CodeFile), line, pending);
            _menuTextEdits.Remove(key);
            _browser.Log($"Text: line {line} saved to {Path.Combine(language, GameTexts.CodeFile)}.");
            BakeLanguageFonts();
            AskUiMenuReload(line);
        }
        catch (Exception ex)
        {
            _browser.Log($"Text: line {line} not saved: {ex.Message}");
        }
    }

    private void AskUiMenuReload(int? reselectLine = null, (string Path, int Index)? reselectImage = null)
    {
        _menuReloadAsked = true;
        _menuReselectLine = reselectLine;
        _menuReselectImage = reselectImage;
    }

    private void ReloadUiMenuIfAsked()
    {
        if (!_menuReloadAsked) return;
        _menuReloadAsked = false;
        var (line, image) = (_menuReselectLine, _menuReselectImage);
        ForgetUiMenu();
        (_menuReselectLine, _menuReselectImage) = (line, image);
    }

    private void ShowUiMenuTextLive(int line, string text)
    {
        if (_menuOleg is not { } oleg || _menuScreen?.CodeTexts is not { } texts || line >= texts.Count) return;
        string shown = text.Trim().Length == 0 ? texts[line] : text.Replace("\r\n", "~").Replace('\n', '~').Replace('\r', '~');
        var lines = new string[texts.Count];
        for (int i = 0; i < lines.Length; i++) lines[i] = i == line ? shown : texts[i];
        var live = new GameTexts(string.Join("\n", lines));
        foreach (var screen in _menuScreens)
        {
            if (screen.Page is not { } page) continue;
            page.Texts = live;
            foreach (var item in page.Items_3C) item.Texts = live;
        }
        if (_menuTitle is not null) _menuTitle.Texts = live;
        foreach (var w in UiMenuWidgets(oleg))
            if (w is Label label) label.Texts_309770 = live;
        _menuVersion++;
    }

    private void ReselectUiMenuElement()
    {
        if (_menuReselectLine is null && _menuReselectImage is null) return;
        foreach (var element in _menuElements)
            foreach (var candidate in element.Children.Prepend(element))
                if (_menuReselectLine is { } line ? candidate.TextLine == line : UiMenuImageSourceOf(candidate) is { } source && (source.Path, source.Index) == _menuReselectImage)
                {
                    _menuSelected = candidate.Source;
                    (_menuReselectLine, _menuReselectImage) = (null, null);
                    return;
                }
    }

    private Dictionary<int, int> UiMenuTextUses(OlegUi oleg)
    {
        if (_menuTextUses is not null) return _menuTextUses;
        var uses = new Dictionary<int, int>();
        void Count(int line) => uses[line] = uses.GetValueOrDefault(line) + 1;
        foreach (var screen in _menuScreens)
        {
            if (screen.Page is not { } page) continue;
            if (page.Title_00 is null && page.TitleString.Length > 0) Count(page.TitleText);
            foreach (var item in page.Items_3C)
                if (item.Name_00 is null) Count(item.TextIndex);
        }
        foreach (var w in UiMenuWidgets(oleg))
            if (w is Label label) Count(label.TextIndex_90);
        return _menuTextUses = uses;
    }
}
