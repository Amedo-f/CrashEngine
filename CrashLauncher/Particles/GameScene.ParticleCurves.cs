using CrashEngine.Importer;
using ImGuiNET;
using System.Numerics;
using TwinParticleSystem = Twinsanity.TwinsanityInterchange.Common.Particles.TwinParticleSystem;

namespace CrashLauncher;

// Amedo 2026-12-11
public sealed partial class GameScene
{
	private const int FxCurveSteps = 64;
	private const float FxCurveLabelWidth = 150f, FxCurveHeight = 44f;
	private static readonly float[] FxCurveValues = new float[FxCurveSteps + 1];

	private static float FxKeyTime(long key) => BitConverter.Int32BitsToSingle((int)key);
	private static float FxKeyValue(long key) => BitConverter.Int32BitsToSingle((int)(key >> 32));

	private void DrawFxCurves(TwinParticleSystem s, ParticleDef def)
	{
		ImGui.TextDisabled("Each row is one value over the particle's life (left = born, right = gone). Dots = the points stored in the file.");
		DrawFxColorRow(s, def);
		DrawFxCurveRow("Alpha", "How see-through it is (128 = fully opaque).", s.UnkLongs1, 0f, 0f, false);
		DrawFxCurveRow("Width", "Half the width of the sprite.", s.UnkLongs2, 0f, 0f, false);
		DrawFxCurveRow("Height", "Half the height of the sprite.", s.UnkLongs3, 0f, 0f, false);
		DrawFxCurveRow("Rotation", "Spin angle (65536 = one full turn).", s.UnkLongs4, 0f, 0f, false);
		DrawFxCurveRow("Wobble X", $"Side-to-side wave: speed {s.UnkFloat23:0.###}, size {s.UnkFloat24:0.###}.", null, s.UnkFloat23, s.UnkFloat24, false);
		DrawFxCurveRow("Wobble Y", $"Up-and-down wave: speed {s.UnkFloat25:0.###}, size {s.UnkFloat26:0.###}.", null, s.UnkFloat25, s.UnkFloat26, false);
		if (def.SphereCount > 0) DrawFxCurveRow("Hazard Radius", "Size of the spheres that hurt the player.", s.UnkLongs7, 0f, 0f, false);
		DrawFxCurveRow("Unknown 5", "UnkLongs5: stored in the file, the game code doesn't read it.", s.UnkLongs5, 0f, 0f, true);
		DrawFxCurveRow("Unknown 6", "UnkLongs6: stored in the file, the game code doesn't read it.", s.UnkLongs6, 0f, 0f, true);
	}

	private static void DrawFxRowLabel(string label, string help, string? detail, bool dim)
	{
		var start = ImGui.GetCursorScreenPos();
		if (dim) ImGui.TextDisabled(label);
		else ImGui.TextUnformatted(label);
		if (ImGui.IsItemHovered()) ImGui.SetTooltip(help);
		if (detail is not null) ImGui.TextDisabled(detail);
		ImGui.SetCursorScreenPos(start + new Vector2(FxCurveLabelWidth, 0f));
	}

	private static void DrawFxCurveRow(string label, string help, long[]? keys, float waveSpeed, float waveSize, bool dim)
	{
		float min = float.MaxValue, max = float.MinValue;
		for (int i = 0; i <= FxCurveSteps; i++)
		{
			float t = i / (float)FxCurveSteps;
			float v = keys is not null ? ParticleDef.Curve(keys, t)
				: 2f * waveSize * MathF.Sin((int)(waveSpeed * t * 65536f) * ParticleDef.AngleUnit);
			FxCurveValues[i] = v;
			min = MathF.Min(min, v);
			max = MathF.Max(max, v);
		}
		if (max - min < 1e-4f) { min -= 1f; max += 1f; }

		DrawFxRowLabel(label, help, $"{min:0.##} .. {max:0.##}", dim);
		var p0 = ImGui.GetCursorScreenPos();
		var size = new Vector2(MathF.Max(64f, ImGui.GetContentRegionAvail().X), FxCurveHeight);
		ImGui.InvisibleButton($"##fxcurve{label}", size);
		bool hovered = ImGui.IsItemHovered();
		var dl = ImGui.GetWindowDrawList();
		var p1 = p0 + size;
		dl.AddRectFilled(p0, p1, ImGui.GetColorU32(ImGuiCol.FrameBg), 3f);
		Vector2 At(float t, float v) => new(p0.X + t * size.X, p1.Y - 3f - (v - min) / (max - min) * (size.Y - 6f));
		if (min < 0f && max > 0f) dl.AddLine(At(0f, 0f), At(1f, 0f), ImGui.GetColorU32(ImGuiCol.Border));
		uint ink = ImGui.GetColorU32(dim ? ImGuiCol.TextDisabled : ImGuiCol.PlotLines);
		for (int i = 0; i < FxCurveSteps; i++)
			dl.AddLine(At(i / (float)FxCurveSteps, FxCurveValues[i]), At((i + 1) / (float)FxCurveSteps, FxCurveValues[i + 1]), ink, 1.5f);
		if (keys is not null)
		{
			for (int k = 0; k < keys.Length; k++)
			{
				float t = FxKeyTime(keys[k]);
				if (t < 0f || t > 1f || (k > 0 && t <= FxKeyTime(keys[k - 1]))) break;
				dl.AddCircleFilled(At(t, FxKeyValue(keys[k])), 3.5f, ImGui.GetColorU32(ImGuiCol.PlotLinesHovered));
			}
		}
		if (hovered)
		{
			float t = Math.Clamp((ImGui.GetMousePos().X - p0.X) / size.X, 0f, 1f);
			float v = FxCurveValues[(int)MathF.Round(t * FxCurveSteps)];
			dl.AddLine(new Vector2(p0.X + t * size.X, p0.Y), new Vector2(p0.X + t * size.X, p1.Y), ImGui.GetColorU32(ImGuiCol.Text));
			ImGui.SetTooltip($"{label}\nlife {t * 100f:0}%%\nvalue {v:0.###}");
		}
		ImGui.Dummy(new Vector2(0f, 4f));
	}

	private static void DrawFxColorRow(TwinParticleSystem s, ParticleDef def)
	{
		DrawFxRowLabel("Color", "Color over the particle's life, drawn with its alpha (PS2 scale: 128 = full).", null, false);
		var p0 = ImGui.GetCursorScreenPos();
		var size = new Vector2(MathF.Max(64f, ImGui.GetContentRegionAvail().X), FxCurveHeight * 0.6f);
		ImGui.InvisibleButton("##fxcolor", size);
		bool hovered = ImGui.IsItemHovered();
		var dl = ImGui.GetWindowDrawList();
		dl.AddRectFilled(p0, p0 + size, ImGui.GetColorU32(ImGuiCol.FrameBg));
		float w = size.X / ParticleDef.SampleCount;
		for (int i = 0; i < ParticleDef.SampleCount; i++)
		{
			var c = def.Samples[i].Color;
			var min = new Vector2(p0.X + i * w, p0.Y);
			dl.AddRectFilled(min, new Vector2(min.X + w + 1f, p0.Y + size.Y), ImGui.ColorConvertFloat4ToU32(new Vector4(c.X, c.Y, c.Z, Math.Clamp(c.W, 0f, 1f))));
		}
		for (int k = 0; k < s.UnkVecs.Length; k++)
		{
			float t = s.UnkVecs[k].X;
			if (t < 0f || t > 1f || (k > 0 && t <= s.UnkVecs[k - 1].X)) break;
			var at = new Vector2(p0.X + t * size.X, p0.Y + size.Y);
			dl.AddTriangleFilled(at, at + new Vector2(-4f, 6f), at + new Vector2(4f, 6f), ImGui.GetColorU32(ImGuiCol.PlotLinesHovered));
		}
		if (hovered)
		{
			float t = Math.Clamp((ImGui.GetMousePos().X - p0.X) / size.X, 0f, 1f);
			var rgb = ParticleDef.ColorCurve(s.UnkVecs, t);
			float alpha = ParticleDef.Curve(s.UnkLongs1, t);
			ImGui.SetTooltip($"life {t * 100f:0}%%\nR {rgb.X:0} G {rgb.Y:0} B {rgb.Z:0}\nalpha {alpha:0}");
		}
		ImGui.Dummy(new Vector2(0f, 10f));
	}
}
