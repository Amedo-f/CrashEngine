using System.Numerics;
using ImGuiNET;
using Native = ImGuiNET.ImGui;

namespace CrashLauncher;

// Amedo 2026-12-23
public static partial class EditorGui
{
    // ---------------------------------------------------------------- windows, layout

    public static void End() => Native.End();
    public static bool BeginChild(string id, Vector2 size = default, ImGuiChildFlags child = ImGuiChildFlags.None, ImGuiWindowFlags window = ImGuiWindowFlags.None) => Native.BeginChild(id, size, child, window);
    public static void EndChild() => Native.EndChild();
    public static void BeginGroup() => Native.BeginGroup();
    public static void EndGroup() => Native.EndGroup();
    public static void BeginDisabled(bool disabled = true) => Native.BeginDisabled(disabled);
    public static void EndDisabled() => Native.EndDisabled();
    public static bool BeginMainMenuBar() => Native.BeginMainMenuBar();
    public static void EndMainMenuBar() => Native.EndMainMenuBar();
    public static void EndMenu() => Native.EndMenu();
    public static void EndPopup() => Native.EndPopup();
    public static void CloseCurrentPopup() => Native.CloseCurrentPopup();
    public static bool BeginPopupContextItem() => Native.BeginPopupContextItem();
    public static bool BeginPopupContextItem(string id) => Native.BeginPopupContextItem(id);
    public static bool BeginPopupContextWindow(string id, ImGuiPopupFlags flags) => Native.BeginPopupContextWindow(id, flags);
    public static bool BeginTooltip() => Native.BeginTooltip();
    public static void EndTooltip() => Native.EndTooltip();
    public static void EndCombo() => Native.EndCombo();
    public static void TreePop() => Native.TreePop();
    public static bool BeginTable(string id, int columns, ImGuiTableFlags flags = ImGuiTableFlags.None, Vector2 size = default, float innerWidth = 0f) => Native.BeginTable(id, columns, flags, size, innerWidth);
    public static void EndTable() => Native.EndTable();
    public static void TableHeadersRow() => Native.TableHeadersRow();
    public static bool TableNextColumn() => Native.TableNextColumn();
    public static void TableNextRow(ImGuiTableRowFlags flags = ImGuiTableRowFlags.None, float height = 0f) => Native.TableNextRow(flags, height);
    public static bool TableSetColumnIndex(int column) => Native.TableSetColumnIndex(column);
    public static void TableSetupScrollFreeze(int columns, int rows) => Native.TableSetupScrollFreeze(columns, rows);
    public static void Columns(int count) => Native.Columns(count);
    public static void Columns(int count, string id, bool border) => Native.Columns(count, id, border);
    public static void NextColumn() => Native.NextColumn();
    public static float GetColumnWidth(int column = -1) => Native.GetColumnWidth(column);
    public static void SetColumnWidth(int column, float width) => Native.SetColumnWidth(column, width);
    public static uint DockSpace(uint id, Vector2 size, ImGuiDockNodeFlags flags) => Native.DockSpace(id, size, flags);
    public static void LoadIniSettingsFromMemory(string settings) => Native.LoadIniSettingsFromMemory(settings);
    public static string SaveIniSettingsToMemory() => Native.SaveIniSettingsToMemory();

    public static void Separator() => Native.Separator();
    public static void Spacing() => Native.Spacing();
    public static void NewLine() => Native.NewLine();
    public static void SameLine(float offset = 0f, float spacing = -1f) => Native.SameLine(offset, spacing);
    public static void Dummy(Vector2 size) => Native.Dummy(size);
    public static void Indent(float width = 0f) => Native.Indent(width);
    public static void Unindent(float width = 0f) => Native.Unindent(width);
    public static void AlignTextToFramePadding() => Native.AlignTextToFramePadding();

    public static void SetNextWindowPos(Vector2 pos, ImGuiCond cond = ImGuiCond.None, Vector2 pivot = default) => Native.SetNextWindowPos(pos, cond, pivot);
    public static void SetNextWindowSize(Vector2 size, ImGuiCond cond = ImGuiCond.None) => Native.SetNextWindowSize(size, cond);
    public static void SetNextWindowSizeConstraints(Vector2 min, Vector2 max) => Native.SetNextWindowSizeConstraints(min, max);
    public static void SetNextWindowBgAlpha(float alpha) => Native.SetNextWindowBgAlpha(alpha);
    public static void SetNextWindowDockID(uint id, ImGuiCond cond = ImGuiCond.None) => Native.SetNextWindowDockID(id, cond);
    public static void SetNextWindowFocus() => Native.SetNextWindowFocus();
    public static void SetNextItemWidth(float width) => Native.SetNextItemWidth(width);
    public static void SetNextItemOpen(bool open, ImGuiCond cond = ImGuiCond.None) => Native.SetNextItemOpen(open, cond);
    public static void SetItemDefaultFocus() => Native.SetItemDefaultFocus();
    public static void SetKeyboardFocusHere(int offset = 0) => Native.SetKeyboardFocusHere(offset);

    public static bool IsWindowAppearing() => Native.IsWindowAppearing();
    public static bool IsWindowDocked() => Native.IsWindowDocked();
    public static bool IsWindowFocused(ImGuiFocusedFlags flags = ImGuiFocusedFlags.None) => Native.IsWindowFocused(flags);
    public static bool IsWindowHovered(ImGuiHoveredFlags flags = ImGuiHoveredFlags.None) => Native.IsWindowHovered(flags);
    public static uint GetWindowDockID() => Native.GetWindowDockID();
    public static ImDrawListPtr GetWindowDrawList() => Native.GetWindowDrawList();
    public static ImDrawListPtr GetBackgroundDrawList() => Native.GetBackgroundDrawList();
    public static ImDrawListPtr GetForegroundDrawList() => Native.GetForegroundDrawList();
    public static Vector2 GetWindowPos() => Native.GetWindowPos();
    public static Vector2 GetWindowSize() => Native.GetWindowSize();
    public static float GetWindowWidth() => Native.GetWindowWidth();
    public static float GetWindowHeight() => Native.GetWindowHeight();
    public static ImGuiViewportPtr GetMainViewport() => Native.GetMainViewport();
    public static Vector2 GetContentRegionAvail() => Native.GetContentRegionAvail();

    public static float GetScrollX() => Native.GetScrollX();
    public static float GetScrollY() => Native.GetScrollY();
    public static float GetScrollMaxY() => Native.GetScrollMaxY();
    public static void SetScrollX(float x) => Native.SetScrollX(x);
    public static void SetScrollY(float y) => Native.SetScrollY(y);
    public static void SetScrollHereY(float ratio = 0.5f) => Native.SetScrollHereY(ratio);

    public static Vector2 GetCursorPos() => Native.GetCursorPos();
    public static float GetCursorPosX() => Native.GetCursorPosX();
    public static Vector2 GetCursorScreenPos() => Native.GetCursorScreenPos();
    public static void SetCursorPos(Vector2 pos) => Native.SetCursorPos(pos);
    public static void SetCursorPosX(float x) => Native.SetCursorPosX(x);
    public static void SetCursorPosY(float y) => Native.SetCursorPosY(y);
    public static void SetCursorScreenPos(Vector2 pos) => Native.SetCursorScreenPos(pos);

    // ---------------------------------------------------------------- items without text

    public static bool InvisibleButton(string id, Vector2 size, ImGuiButtonFlags flags = ImGuiButtonFlags.None) => Native.InvisibleButton(id, size, flags);
    public static bool ArrowButton(string id, ImGuiDir direction) => Native.ArrowButton(id, direction);
    public static void Image(nint texture, Vector2 size) => Native.Image(texture, size);
    public static void Image(nint texture, Vector2 size, Vector2 uv0, Vector2 uv1) => Native.Image(texture, size, uv0, uv1);
    public static void Image(nint texture, Vector2 size, Vector2 uv0, Vector2 uv1, Vector4 tint, Vector4 border) => Native.Image(texture, size, uv0, uv1, tint, border);
    public static bool ImageButton(string id, nint texture, Vector2 size, Vector2 uv0, Vector2 uv1) => Native.ImageButton(id, texture, size, uv0, uv1);
    public static bool ImageButton(string id, nint texture, Vector2 size, Vector2 uv0, Vector2 uv1, Vector4 background, Vector4 tint) => Native.ImageButton(id, texture, size, uv0, uv1, background, tint);

    public static bool IsItemHovered(ImGuiHoveredFlags flags = ImGuiHoveredFlags.None) => Native.IsItemHovered(flags);
    public static bool IsItemActive() => Native.IsItemActive();
    public static bool IsItemClicked(ImGuiMouseButton button = ImGuiMouseButton.Left) => Native.IsItemClicked(button);
    public static bool IsItemDeactivated() => Native.IsItemDeactivated();
    public static bool IsItemDeactivatedAfterEdit() => Native.IsItemDeactivatedAfterEdit();
    public static bool IsItemToggledOpen() => Native.IsItemToggledOpen();
    public static bool IsAnyItemActive() => Native.IsAnyItemActive();
    public static Vector2 GetItemRectMin() => Native.GetItemRectMin();
    public static Vector2 GetItemRectMax() => Native.GetItemRectMax();
    public static Vector2 GetItemRectSize() => Native.GetItemRectSize();

    // ---------------------------------------------------------------- ids, style, fonts

    public static uint GetID(string id) => Native.GetID(id);
    public static void PushID(string id) => Native.PushID(id);
    public static void PushID(int id) => Native.PushID(id);
    public static void PopID() => Native.PopID();
    public static void PushStyleColor(ImGuiCol index, uint colour) => Native.PushStyleColor(index, colour);
    public static void PushStyleColor(ImGuiCol index, Vector4 colour) => Native.PushStyleColor(index, colour);
    public static void PopStyleColor(int count = 1) => Native.PopStyleColor(count);
    public static void PushStyleVar(ImGuiStyleVar index, float value) => Native.PushStyleVar(index, value);
    public static void PushStyleVar(ImGuiStyleVar index, Vector2 value) => Native.PushStyleVar(index, value);
    public static void PopStyleVar(int count = 1) => Native.PopStyleVar(count);
    public static void PushFont(ImFontPtr font) => Native.PushFont(font);
    public static void PopFont() => Native.PopFont();
    public static ImFontPtr GetFont() => Native.GetFont();
    public static float GetFontSize() => Native.GetFontSize();
    public static float GetTextLineHeight() => Native.GetTextLineHeight();
    public static float GetFrameHeight() => Native.GetFrameHeight();
    public static float GetFrameHeightWithSpacing() => Native.GetFrameHeightWithSpacing();
    public static ImGuiStylePtr GetStyle() => Native.GetStyle();
    public static uint GetColorU32(ImGuiCol index) => Native.GetColorU32(index);
    public static uint GetColorU32(ImGuiCol index, float alpha) => Native.GetColorU32(index, alpha);
    public static uint GetColorU32(Vector4 colour) => Native.GetColorU32(colour);
    public static uint ColorConvertFloat4ToU32(Vector4 colour) => Native.ColorConvertFloat4ToU32(colour);
    public static Vector4 ColorConvertU32ToFloat4(uint colour) => Native.ColorConvertU32ToFloat4(colour);

    // ---------------------------------------------------------------- mouse, keyboard, clipboard, time

    public static ImGuiIOPtr GetIO() => Native.GetIO();
    public static double GetTime() => Native.GetTime();
    public static int GetFrameCount() => Native.GetFrameCount();
    public static Vector2 GetMousePos() => Native.GetMousePos();
    public static bool IsMouseClicked(ImGuiMouseButton button, bool repeat = false) => Native.IsMouseClicked(button, repeat);
    public static bool IsMouseDoubleClicked(ImGuiMouseButton button) => Native.IsMouseDoubleClicked(button);
    public static bool IsMouseDown(ImGuiMouseButton button) => Native.IsMouseDown(button);
    public static bool IsMouseDragging(ImGuiMouseButton button, float threshold = -1f) => Native.IsMouseDragging(button, threshold);
    public static bool IsMouseReleased(ImGuiMouseButton button) => Native.IsMouseReleased(button);
    public static bool IsMouseHoveringRect(Vector2 min, Vector2 max, bool clip = true) => Native.IsMouseHoveringRect(min, max, clip);
    public static void SetMouseCursor(ImGuiMouseCursor cursor) => Native.SetMouseCursor(cursor);
    public static bool IsKeyDown(ImGuiKey key) => Native.IsKeyDown(key);
    public static bool IsKeyPressed(ImGuiKey key, bool repeat = true) => Native.IsKeyPressed(key, repeat);
    public static bool IsKeyReleased(ImGuiKey key) => Native.IsKeyReleased(key);
    public static void SetNextFrameWantCaptureKeyboard(bool capture) => Native.SetNextFrameWantCaptureKeyboard(capture);
    public static void SetNextFrameWantCaptureMouse(bool capture) => Native.SetNextFrameWantCaptureMouse(capture);
    public static string GetClipboardText() => Native.GetClipboardText();
    public static void SetClipboardText(string text) => Native.SetClipboardText(text);
    public static bool SetDragDropPayload(string type, nint data, uint size) => Native.SetDragDropPayload(type, data, size);
    public static bool BeginDragDropSource(ImGuiDragDropFlags flags = ImGuiDragDropFlags.None) => Native.BeginDragDropSource(flags);
    public static void EndDragDropSource() => Native.EndDragDropSource();
    public static bool BeginDragDropTarget() => Native.BeginDragDropTarget();
    public static void EndDragDropTarget() => Native.EndDragDropTarget();
    public static ImGuiPayloadPtr AcceptDragDropPayload(string type) => Native.AcceptDragDropPayload(type);
}
