using CrashEngine.Core;
using CrashEngine.Importer;
using ImGuiNET;
using System.Numerics;
using TwinParticleSystem = Twinsanity.TwinsanityInterchange.Common.Particles.TwinParticleSystem;

namespace CrashLauncher;

// Amedo 2026-12-11
public sealed partial class GameScene
{
	private bool _showFxEffects = true, _showFxCurves = true;
	private string _fxFilter = "";
	private string _emitterFilter = "";
	private string? _fxSelected;
	private string? _fxSelectedLevel;
	private bool _fxWholeFamily = true;
	private bool _fxThisLevelOnly;
	private readonly List<int> _fxShown = new();
	private string? _fxShownFor;

	private string? CurrentLevelPath
	{
		get
		{
			var src = Roots.FirstOrDefault(r => r.Has<ChunkSource>())?.Get<ChunkSource>();
			return src?.Rm2Path is { } p ? System.IO.Path.ChangeExtension(p, null) : null;
		}
	}

	private TwinParticleSystem? SelectedFxSystem =>
		_fxSelected is null || _fxSelectedLevel is null ? null
			: ResolveGlobalParticleSystem(_fxSelectedLevel, _fxSelected, Roots.FirstOrDefault(r => r.Has<ChunkSource>())?.Get<ChunkSource>());

	private static string LevelShort(string level) => level.Contains('\\') ? level[(level.LastIndexOf('\\') + 1)..] : level;

	private void DrawParticleWorkspace()
	{
		if (_showFxEffects && _windowChrome.Begin("Effects##fx", ref _showFxEffects))
		{
			DrawFxEffectsPanel();
			ImGui.End();
		}
		if (_showFxCurves && _windowChrome.Begin("Curves##fx", ref _showFxCurves))
		{
			DrawFxCurvesPanel();
			ImGui.End();
		}
	}

	private unsafe void DrawFxEffectsPanel()
	{
		if (_fxGlobalCatalog is null && !_fxGlobalLoading) LoadGlobalFxCatalog();
		if (_fxGlobalLoading)
		{
			ImGui.TextDisabled(_fxGlobalLoadTotal > 0
				? $"Scanning level {_fxGlobalLoadProgress}/{_fxGlobalLoadTotal} for particle effects (one-time)..."
				: "Scanning Startup\\Default.rm2 for particle effects...");
			return;
		}
		if (_fxGlobalCatalog is not { Count: > 0 } catalog)
		{
			ImGui.TextDisabled("(no particle effects found)");
			return;
		}

		ImGui.SetNextItemWidth(-1f);
		ImGui.InputTextWithHint("##fxFilter", "Search (e.g. NITRO, EXP, MIST)...", ref _fxFilter, 128);
		string? current = CurrentLevelPath;
		ImGui.BeginDisabled(current is null);
		ImGui.Checkbox("This level only##fxthislevel", ref _fxThisLevelOnly);
		ImGui.EndDisabled();
		RefreshFxShown(catalog, _fxThisLevelOnly ? current : null);
		ImGui.SameLine();
		ImGui.TextDisabled($"{_fxShown.Count} / {catalog.Count}");

		float listHeight = MathF.Max(120f, ImGui.GetContentRegionAvail().Y * 0.6f);
		if (ImGui.BeginChild("##fxList", new Vector2(-1f, listHeight), ImGuiChildFlags.Border))
		{
			var dl = ImGui.GetWindowDrawList();
			var clipper = new ImGuiListClipperPtr(ImGuiNative.ImGuiListClipper_ImGuiListClipper());
			clipper.Begin(_fxShown.Count);
			while (clipper.Step())
			{
				for (int row = clipper.DisplayStart; row < clipper.DisplayEnd; row++)
				{
					var (name, level, page, swatch) = catalog[_fxShown[row]];
					var cursor = ImGui.GetCursorScreenPos();
					dl.AddRectFilled(cursor + new Vector2(0f, 2f), cursor + new Vector2(12f, 14f), ImGui.ColorConvertFloat4ToU32(swatch), 3f);
					ImGui.Dummy(new Vector2(16f, 14f));
					ImGui.SameLine();
					if (ImGui.Selectable($"{name}  [{LevelShort(level)}]##fx{row}", _fxSelected == name && _fxSelectedLevel == level))
						SelectFx(name, level);
					if (ImGui.IsItemHovered()) ImGui.SetTooltip($"{name}\n{level}\ntexture page {page}");
				}
			}
			clipper.End();
			clipper.Destroy();
		}
		ImGui.EndChild();

		DrawFxImportButton(current);
		ImGui.Separator();
		DrawFxAmbientList(current);
	}

	private void RefreshFxShown(List<(string Name, string Level, int TexturePage, Vector4 Swatch)> catalog, string? onlyLevel)
	{
		string key = $"{_fxFilter}|{onlyLevel}|{catalog.Count}";
		if (key == _fxShownFor) return;
		_fxShownFor = key;
		_fxShown.Clear();
		for (int i = 0; i < catalog.Count; i++)
		{
			var (name, level, _, _) = catalog[i];
			if (onlyLevel is not null && !string.Equals(level, onlyLevel, StringComparison.OrdinalIgnoreCase)
			    && level != @"Startup\Default") continue;
			if (!string.IsNullOrWhiteSpace(_fxFilter) && !name.Contains(_fxFilter, StringComparison.OrdinalIgnoreCase)) continue;
			_fxShown.Add(i);
		}
	}

	private void SelectFx(string name, string level)
	{
		_fxSelected = name;
		_fxSelectedLevel = level;
		_fxPrevBurst = _emitterGlobalCatalog is not null && !_emitterGlobalCatalog.Any(e => // Amedo 2026-09-26
			string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
	}

	private void DrawFxImportButton(string? current)
	{
		if (_fxSelected is null || _fxSelectedLevel is null) return;
		string familyKey = GetFxFamilyKey(_fxSelected);
		var family = FxFamilyOf(_fxSelected, _fxSelectedLevel);
		bool isSameLevel = current is not null && string.Equals(current, _fxSelectedLevel, StringComparison.OrdinalIgnoreCase);
		ImGui.BeginDisabled(current is null || isSameLevel || SelectedFxSystem is null);
		if (ImGui.Button($"Import '{familyKey}*' into this level##fximport", new Vector2(-1f, 0f)))
			ImportParticleFamilyIntoCurrentLevel(familyKey, _fxSelectedLevel, family);
		ImGui.EndDisabled();
		if (isSameLevel) ImGui.TextDisabled("(already this level's own effect)");
	}

	private void DrawFxAmbientList(string? current)
	{
		if (!ImGui.CollapsingHeader("Ambient World Effects (placed)##fxambient")) return;
		if (_emitterGlobalCatalog is null && !_emitterGlobalLoading) LoadGlobalEmitterCatalog();
		if (_emitterGlobalLoading) { ImGui.TextDisabled("Scanning every level for placed effects (one-time)..."); return; }
		if (_emitterGlobalCatalog is not { Count: > 0 } placed) { ImGui.TextDisabled("(no placed effects found)"); return; }
		ImGui.SetNextItemWidth(-1f);
		ImGui.InputTextWithHint("##emitterFilter", "Search placed effects (e.g. SNOW, MIST)...", ref _emitterFilter, 128);
		if (ImGui.BeginChild("##emitterList", new Vector2(-1f, -1f), ImGuiChildFlags.Border))
		{
			foreach (var (name, level, count) in placed)
			{
				if (!string.IsNullOrWhiteSpace(_emitterFilter) && !name.Contains(_emitterFilter, StringComparison.OrdinalIgnoreCase)) continue;
				bool sameLevel = current is not null && string.Equals(current, level, StringComparison.OrdinalIgnoreCase);
				ImGui.BeginDisabled(current is null || sameLevel);
				if (ImGui.SmallButton($"+##emadd{name}{level}")) ImportEmitterIntoCurrentLevel(name, level);
				ImGui.EndDisabled();
				if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("Place it in this level at the camera position");
				ImGui.SameLine();
				if (ImGui.Selectable($"{name}  [{LevelShort(level)}, {count}x]##em{name}{level}", _fxSelected == name && _fxSelectedLevel == level))
				{
					_fxSelected = name;
					_fxSelectedLevel = level;
					_fxPrevBurst = false;
				}
			}
		}
		ImGui.EndChild();
	}

	private void DrawFxCurvesPanel()
	{
		if (ImGui.SmallButton(_fxPrevPaused ? "Play##fxplay" : "Pause##fxplay")) _fxPrevPaused = !_fxPrevPaused;
		ImGui.SameLine();
		if (ImGui.SmallButton("Restart##fxrestart")) RestartFxPreview();
		ImGui.SameLine();
		ImGui.Checkbox("Burst##fxburst", ref _fxPrevBurst);
		if (ImGui.IsItemHovered()) ImGui.SetTooltip("Play it once then repeat (like a hit or a pickup), instead of emitting all the time");
		ImGui.SameLine();
		ImGui.Checkbox("Whole family##fxfamily", ref _fxWholeFamily);
		if (ImGui.IsItemHovered()) ImGui.SetTooltip("Play every system of the effect together (e.g. NITRO1A, NITRO1B...)");
		ImGui.SameLine();
		if (ImGui.SmallButton("Frame (F)##fxframe")) FrameParticleStage();
		if (FxPreviewWorld is { } world)
		{
			ImGui.SameLine();
			ImGui.TextDisabled($"  time {world.RenderTime:0.00}s   Space = pause, F = frame, Esc = back to Scene");
		}
		ImGui.Separator();
		if (SelectedFxSystem is not { } sys)
		{
			ImGui.TextDisabled("Pick an effect from the Effects list.");
			return;
		}
		if (ImGui.BeginChild("##fxcurves", Vector2.Zero)) DrawFxCurves(sys, ParticleFx.DefFor(sys));
		ImGui.EndChild();
	}
}
