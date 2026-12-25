using CrashEngine.Assets;
using CrashEngine.Core;
using CrashEngine.Importer;
using CrashEngine.Renderer;
using ImGuiNET;
using System.Numerics;

namespace CrashLauncher;

// Amedo
public sealed partial class GameScene
{
    // Amedo
    private void DrawMainMenus()
    {
        bool scene = _workspace == Workspace.Scene;
        if (ImGui.BeginMenu("File")) { DrawFileMenu(); ImGui.EndMenu(); }
        if (ImGui.BeginMenu("Edit", _workspace != Workspace.Particles)) { DrawEditMenu(); ImGui.EndMenu(); } // Amedo 2026-12-11
        if (ImGui.BeginMenu("GameObject", scene)) { DrawGameObjectMenu(); ImGui.EndMenu(); }
        if (ImGui.BeginMenu("Collision", scene)) { DrawCollisionMenu(); ImGui.EndMenu(); }
        if (ImGui.BeginMenu("View", scene)) { DrawViewMenu(); ImGui.EndMenu(); }
        if (ImGui.BeginMenu("Window")) { DrawWindowMenu(); ImGui.EndMenu(); }
        if (ImGui.BeginMenu("Help")) { DrawHelpMenu(); ImGui.EndMenu(); }
        ImGui.TextDisabled("|");
        _windowChrome.DrawMinimizedTabs();
    }

    // Amedo
    private void DrawFileMenu()
    {
        ImGui.BeginDisabled(_building);
        if (ImGui.MenuItem("Save Chunk (.rm2/.sm2)")) SaveChunk();
        ImGui.Separator();
        if (ImGui.MenuItem("Reload Level (keep saved edits)")) ReloadLevel();
        if (ImGui.MenuItem("Reload Level from Disc (back to the original)...", null, false, LevelOpen)) _openRevertLevelPopup = true; // Amedo 2026-11-19
        ImGui.PushStyleColor(ImGuiCol.Text, new System.Numerics.Vector4(1f, 0.45f, 0.45f, 1f));
        if (ImGui.MenuItem("Reset ALL Levels From Disc (every level back to the original)...")) _openResetAllConfirmPopup = true; // Amedo 2026-11-19
        ImGui.PopStyleColor();
        ImGui.Separator();
        if (ImGui.MenuItem("Build...")) _windowChrome.Show("Build", ref _showBuildWindow); // Amedo 2026-12-11
        ImGui.EndDisabled();
        ImGui.Separator();
        if (ImGui.BeginMenu("Import")) { DrawImportMenu(); ImGui.EndMenu(); } // Amedo 2026-11-22
        if (ImGui.BeginMenu("Export")) // Amedo 2026-11-22
        {
            if (ImGui.MenuItem("Collision (OBJ)...")) ExportCollisionToObj();
            ImGui.EndMenu();
        }
        ImGui.Separator();
        ImGui.BeginDisabled(_building); // Amedo 2026-11-12
        if (_browser.HasProject)
        {
            if (ImGui.MenuItem("New Game Mode", null, _browser.IsNewGame)) ToggleNewGame();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(LevelBrowserScene.NewGameHelp);
        }
        ImGui.EndDisabled();
    }

    // Amedo 2026-11-22
    private void DrawImportMenu()
    {
        bool level = LevelOpen;
        if (ImGui.BeginMenu("Model", level))
        {
            if (ImGui.MenuItem("For PC...")) PickModelFile("Import Model (PC)", path => BakeExternalModel(path, modernLook: true));
            if (ImGui.MenuItem("For PS2...")) PickModelFile("Import Model (PS2)", path => BakeExternalModel(path, modernLook: false));
            ImGui.EndMenu();
        }
        if (ImGui.BeginMenu("Scenery", level))
        {
            if (ImGui.MenuItem("For PC...")) PickModelFile("Import Scenery (PC)", ImportModernScenery);
            if (ImGui.MenuItem("For PS2...")) PickModelFile("Import Scenery (PS2)", BakeExternalModelAsScenery);
            ImGui.EndMenu();
        }
        if (ImGui.MenuItem("Collision (OBJ)...", null, false, level)) ImportCollisionFromObj();
    }

    private void PickModelFile(string title, Action<string> import)
    {
        _importError = null;
        ShowOpenFileDialog(title, ModelImporter.FileFilter, path => { if (path != null) import(path); });
    }

    // Amedo
    private void DrawEditMenu()
    {
        bool anim = _workspace == Workspace.Animation;
        if (ImGui.MenuItem("Undo", "Ctrl+Z", false, anim ? _animUndo.CanUndo : _undoStack.CanUndo))
        {
            if (anim) AnimUndo();
            else { CommitInspectorEdit(force: true); SelectAffected(_undoStack.Undo()); } // Amedo
        }
        if (ImGui.MenuItem("Redo", "Ctrl+Y", false, anim ? _animUndo.CanRedo : _undoStack.CanRedo))
        {
            if (anim) AnimRedo();
            else SelectAffected(_undoStack.Redo());
        }
        if (anim) return;
        ImGui.Separator();
        if (ImGui.MenuItem("Deselect")) SelectClicked(null, additive: false);
        if (ImGui.MenuItem("Delete Selected", "Del", false, _selectedSet.Count > 0)) DeleteSelected();
    }

    // Amedo
    private void DrawGameObjectMenu()
    {
        foreach (var shape in Enum.GetValues<Shape>()) // Amedo 2026-12-20
            if (ImGui.MenuItem(shape.ToString())) _pendingShape = shape;
        ImGui.Separator();
        if (ImGui.MenuItem("Crash (full, with scripts)...")) _windowChrome.Show("##crashpicker", ref _showCrashPicker); // Amedo 2026-12-11
        if (ImGui.MenuItem("DJ (level music)")) AddDj(); // Amedo 2026-12-20
        if (ImGui.MenuItem("Object (full, from another level)..."))
        {
            _objectTransplantLevelFilter = "";
            _windowChrome.Show("##objtransplantlevel", ref _showObjectTransplantLevelPicker); // Amedo 2026-12-11
        }
        if (ImGui.MenuItem("Trigger (from another level)..."))
        {
            _triggerTransplantLevelFilter = "";
            _windowChrome.Show("##trigtransplantlevel", ref _showTriggerTransplantLevelPicker); // Amedo 2026-12-11
        }
        ImGui.Separator();
        if (ImGui.MenuItem("Trigger")) AddTriggerHere(); // Amedo 2026-12-02
        if (ImGui.MenuItem("Camera Trigger")) AddCameraTriggerHere(); // Amedo 2026-12-02
        if (ImGui.MenuItem("Position")) AddPositionHere(); // Amedo 2026-11-20
        if (ImGui.MenuItem("AI Position")) AddAiPositionAt(System.Numerics.Vector3.Zero);
    }

    // Amedo
    private void DrawCollisionMenu()
    {
        if (ImGui.MenuItem("Collision Box")) _pendingSpawnCollisionBox = true;
        if (ImGui.MenuItem("Cylinder Collision")) _pendingSpawnCollisionCylinder = true;
        if (ImGui.MenuItem("Plane Collision")) _pendingSpawnCollisionPlane = true;
        ImGui.Separator();
        if (ImGui.MenuItem("Show Collision", null, ref _showCollision)) SetCollisionVisible(_showCollision);
        if (ImGui.MenuItem("Show Object Collision", null, ref _showObjectCollision) && _objectCollisionRoot != null)
            _objectCollisionRoot.Active = _showObjectCollision;
        ImGui.Separator();
        if (ImGui.MenuItem("Clear Collision Data (experimental)")) ClearCollisionData();
    }

    // Amedo
    private static bool MenuToggle(string label, ref bool value)
    {
        float mark = ImGui.GetFontSize();
        float gap = ImGui.GetStyle().ItemInnerSpacing.X;
        int blanks = (int)MathF.Ceiling((mark + gap * 2f) / MathF.Max(ImGui.CalcTextSize(" ").X, 1f));
        bool clicked = ImGui.Selectable($"{label}{new string(' ', blanks)}###{label}", false,
                                        ImGuiSelectableFlags.DontClosePopups);
        if (value)
        {
            var min = ImGui.GetItemRectMin();
            var max = ImGui.GetItemRectMax();
            float size = mark;
            float thickness = MathF.Max(size / 5f, 1f);
            size -= thickness * 0.5f;
            var at = new Vector2(max.X - mark - gap, min.Y + (max.Y - min.Y - mark) * 0.5f)
                   + new Vector2(thickness * 0.25f, thickness * 0.25f);
            float third = size / 3f;
            float bx = at.X + third, by = at.Y + size - third * 0.5f;
            var draw = ImGui.GetWindowDrawList();
            draw.PathLineTo(new Vector2(bx - third, by - third));
            draw.PathLineTo(new Vector2(bx, by));
            draw.PathLineTo(new Vector2(bx + third * 2f, by - third * 2f));
            draw.PathStroke(ImGui.GetColorU32(ImGuiCol.Text), 0, thickness);
        }
        if (clicked) value = !value;
        return clicked;
    }

    // Amedo
    private void DrawViewMenu()
    {
        if (MenuToggle("Triggers", ref _showTriggers) && _triggersRoot != null) _triggersRoot.Active = _showTriggers;
        if (MenuToggle("Cameras", ref _showCameras) && _camerasRoot != null) _camerasRoot.Active = _showCameras;
        if (MenuToggle("Positions", ref _showPositions) && _positionsRoot != null) _positionsRoot.Active = _showPositions;
        if (MenuToggle("AI Positions", ref _showAiPositions) && _aiPosRoot != null) _aiPosRoot.Active = _showAiPositions;
        if (MenuToggle("Load Scenes", ref _showLoadScenes) && _loadScenesRoot != null) _loadScenesRoot.Active = _showLoadScenes;
        if (MenuToggle("Particle Emitters", ref _showParticleEmitters) && _particleEmittersRoot != null) _particleEmittersRoot.Active = _showParticleEmitters;
        if (MenuToggle("Lights", ref _showLights) && _lightsRoot != null) _lightsRoot.Active = _showLights;
        ImGui.Separator();
        if (MenuToggle("Particle Effects", ref _showParticleEffects) && _particleEffectsRoot != null) _particleEffectsRoot.Active = _showParticleEffects;
        if (MenuToggle("Game Distance Culling", ref _particleDistanceGating) && _particleEffects != null) _particleEffects.DistanceGating = _particleDistanceGating;
        if (RenderPipeline.Instance is { } pipeline)
        {
            ImGui.Separator();
            bool wire = pipeline.Wireframe;
            if (MenuToggle("Wireframe", ref wire)) pipeline.Wireframe = wire;
            bool lighting = GameLightingEnvironment.Enabled;
            if (MenuToggle("Game Lighting", ref lighting)) GameLightingEnvironment.Enabled = lighting;
            bool shadows = GameShadowPass.ShowShadows;
            if (MenuToggle("Game Shadows", ref shadows)) GameShadowPass.ShowShadows = shadows;
            DrawSunShadowsMenu(); // Amedo
            bool modern = GraphicsSettings.Current.ModernMaterials; // Amedo 2026-12-23
            if (MenuToggle("Modern Materials (PC)", ref modern)) GraphicsSettings.Set(GraphicsSettings.Current with { ModernMaterials = modern });
        }
        ImGui.Separator();
        DrawIdleFrameRateMenu(); // Amedo 2026-11-29
    }

    // Amedo
    private static void DrawSunShadowsMenu()
    {
        var s = GraphicsSettings.Current;
        bool sun = s.Shadows == ShadowMode.Sun;
        if (MenuToggle("Sun Shadows (PC)", ref sun)) GraphicsSettings.Set(s with { Shadows = sun ? ShadowMode.Sun : ShadowMode.Original });
        if (!sun) return;
        if (ImGui.BeginMenu("Sun Settings"))
        {
            int strength = s.SunStrength, azimuth = s.SunAzimuth, elevation = s.SunElevation, range = s.SunRange, softness = s.SunSoftness;
            bool changed = ImGui.SliderInt("Strength", ref strength, GraphicsSettings.SunStrengthMin, GraphicsSettings.SunStrengthMax);
            bool done = ImGui.IsItemDeactivatedAfterEdit();
            bool fromLevel = s.SunFromLevel;
            bool levelChanged = ImGui.Checkbox("Follow Level Sun", ref fromLevel);
            changed |= levelChanged;
            done |= levelChanged;
            ImGui.BeginDisabled(fromLevel);
            changed |= ImGui.SliderInt("Direction", ref azimuth, 0, 359, "%d deg");
            done |= ImGui.IsItemDeactivatedAfterEdit();
            changed |= ImGui.SliderInt("Height", ref elevation, 5, 90, "%d deg");
            done |= ImGui.IsItemDeactivatedAfterEdit();
            ImGui.EndDisabled();
            changed |= ImGui.SliderInt("Shadow Range", ref range, GraphicsSettings.SunRangeMin, GraphicsSettings.SunRangeMax);
            done |= ImGui.IsItemDeactivatedAfterEdit();
            changed |= ImGui.SliderInt("Softness", ref softness, GraphicsSettings.SunSoftnessMin, GraphicsSettings.SunSoftnessMax);
            done |= ImGui.IsItemDeactivatedAfterEdit();
            int shapeSoft = s.ShapeSoftness;
            changed |= ImGui.SliderInt("Shape Softness", ref shapeSoft, GraphicsSettings.ShapeSoftnessMin, GraphicsSettings.ShapeSoftnessMax);
            done |= ImGui.IsItemDeactivatedAfterEdit();
            ImGui.Separator();
            bool points = s.PointLights;
            int pointStrength = s.PointLightStrength;
            bool pointsChanged = ImGui.Checkbox("Point Lights", ref points);
            changed |= pointsChanged;
            done |= pointsChanged;
            ImGui.BeginDisabled(!points);
            changed |= ImGui.SliderInt("Point Light Strength", ref pointStrength, GraphicsSettings.PointLightStrengthMin, GraphicsSettings.PointLightStrengthMax);
            done |= ImGui.IsItemDeactivatedAfterEdit();
            ImGui.EndDisabled();
            if (changed)
                GraphicsSettings.Set(s with { SunStrength = strength, SunAzimuth = azimuth, SunElevation = elevation, SunRange = range, SunSoftness = softness, SunFromLevel = fromLevel,
                                              PointLights = points, PointLightStrength = pointStrength, ShapeSoftness = shapeSoft },
                    save: false);
            if (done) GraphicsSettings.Current.Save();
            ImGui.EndMenu();
        }
    }

    // Amedo
    private void DrawWindowMenu()
    {
        if (_workspace == Workspace.Scene)
        {
            _windowChrome.MenuItem("Hierarchy", ref _showHierarchy); // Amedo 2026-12-11
            _windowChrome.MenuItem("Inspector", ref _showInspector); // Amedo 2026-12-11
            _windowChrome.MenuItem("Project", ref _showProject); // Amedo 2026-12-11
            _windowChrome.MenuItem("Console", ref _showConsole); // Amedo 2026-12-11
            _windowChrome.MenuItem("Behaviour", ref _showBehaviour); // Amedo 2026-12-11
        }
        else if (_workspace == Workspace.Particles) // Amedo 2026-12-11
        {
            _windowChrome.MenuItem("Effects", ref _showFxEffects); // Amedo 2026-12-11
            _windowChrome.MenuItem("Inspector", ref _showInspector); // Amedo 2026-12-11
            _windowChrome.MenuItem("Curves", ref _showFxCurves); // Amedo 2026-12-11
        }
        else
        {
            _windowChrome.MenuItem("Characters", ref _showAnimCharacters); // Amedo 2026-12-11
            _windowChrome.MenuItem("Bones", ref _showAnimBones); // Amedo 2026-12-11
            _windowChrome.MenuItem("Inspector", ref _showInspector); // Amedo 2026-12-11
            _windowChrome.MenuItem("Timeline", ref _showAnimTimeline); // Amedo 2026-12-11
        }
        ImGui.Separator();
        _windowChrome.MenuItem("Build", ref _showBuildWindow); // Amedo 2026-12-11
        _windowChrome.MenuItem("Game Settings", ref _showGameSettings); // Amedo 2026-12-11
        _windowChrome.MenuItem("UI Browser", ref _showUiBrowser); // Amedo 2026-12-11
        _windowChrome.MenuItem("Default.rm2 Data", ref _showGlobalData); // Amedo 2026-12-11
        ImGui.Separator();
        if (ImGui.MenuItem("Reset Layout")) ResetWorkspaceLayout();
    }

    // Amedo
    private void DrawHelpMenu()
    {
        _windowChrome.MenuItem("Shortcuts", ref _showShortcuts); // Amedo 2026-12-11
        _windowChrome.MenuItem("About", ref _showAbout); // Amedo 2026-12-11
    }
}
