using CrashEngine.Importer;
using ImGuiNET;
using System.Numerics;
using TwinParticleSystem = Twinsanity.TwinsanityInterchange.Common.Particles.TwinParticleSystem;

namespace CrashLauncher;

// Amedo 2026-12-11
public sealed partial class GameScene
{
	private static readonly string[] FxShapeNames =
	{
		"Box", "Unknown 1", "Box (between two ranges)", "Vertical (between two ranges)", "Vertical (between two ranges)",
		"Box (between two ranges)", "Sphere", "Spiral", "Half Disc", "Box + Ground Bounce", "Unknown 10", "Even Sphere", "Unknown 12",
	};

	private static string FxShapeName(int shape) => shape >= 0 && shape < FxShapeNames.Length ? FxShapeNames[shape] : $"Unknown {shape}";

	private static string FxBlendName(int blend) => blend switch
	{
		0 => "Add (glow)",
		1 => "Subtract (dark)",
		2 => "Mix (smoke, dust)",
		3 => "Opaque",
		7 => "Special (hexagon)",
		_ => $"Unknown {blend}",
	};

	private static string FxVec(Vector3 v) => $"{v.X:0.###}, {v.Y:0.###}, {v.Z:0.###}";
	private static string FxFloat(float v) => v >= 999999f ? "no limit" : v.ToString("0.###");
	private static int FxShort(short[]? shorts, int i) => shorts is not null && i < shorts.Length ? shorts[i] : 0;

	private void DrawParticleInspector()
	{
		if (SelectedFxSystem is not { } s)
		{
			ImGui.TextDisabled("Pick an effect from the Effects list.");
			return;
		}
		var d = ParticleFx.DefFor(s);
		var cursor = ImGui.GetCursorScreenPos();
		ImGui.GetWindowDrawList().AddRectFilled(cursor + new Vector2(0f, 2f), cursor + new Vector2(14f, 16f), ImGui.ColorConvertFloat4ToU32(d.Swatch), 3f);
		ImGui.Dummy(new Vector2(18f, 16f));
		ImGui.SameLine();
		ImGui.TextUnformatted(d.Name);
		ImGui.TextDisabled(_fxSelectedLevel ?? "");
		DrawFxTextureCell(d);

		if (FxSection("General"))
		{
			FxRow("Emission Shape", $"{FxShapeName(d.SpawnClass)}  ({d.SpawnClass})", "Where new particles start and which way they fly.");
			FxRow("Spawn Hook", d.GenCode == 0 ? "none" : d.GenCode.ToString(), "Extra step the game runs on every new particle (0 = none).");
			FxRow("Blend", $"{FxBlendName(d.Blend)}  ({d.Blend})", "How the sprite mixes with what is behind it.");
			FxRow("Draw Layer", s.UnkByte9.ToString(), "Which draw list it goes in (drawn layer by layer).");
			FxRow("Texture Page", d.Page.ToString(), "Which of the 3 particle texture pages the sprite comes from.");
			FxRow("Sprite Rect", $"{d.UvRect.X:0}, {d.UvRect.Y:0} .. {d.UvRect.Z:0}, {d.UvRect.W:0}", "The sprite's corner pixels inside the texture page.");
			FxRow("File Version", $"0x{s.Version:X}", null);
			FxEnd();
		}
		if (FxSection("Emission"))
		{
			FxRow("Rate", d.Rate >= 0 ? $"{d.Rate} per frame" : $"1 every {-d.Rate} frames", "How many particles come out.");
			FxRow("Start Phase", d.Phase.ToString(), "Frame offset so effects of the same kind don't start together.");
			FxRow("On Time", $"{d.OnFrames} frames  (+ random {d.OnRand})", "How long it emits in one go.");
			FxRow("Off Time", d.OffFrames == 0 ? "never stops" : $"{d.OffFrames} frames  (+ random {d.OffRand})", "How long it waits between goes.");
			FxRow("Repeats", d.RepeatCount.ToString(), "Extra copies of the whole burst.");
			FxRow("Repeat Delay", $"{d.RepeatDelay:0.###} s", "Time between those copies.");
			FxRow("Max Alive", d.MaxAlive.ToString(), "Most particles alive at once, worked out like the game does.");
			FxRow("Max Alive (file)", s.UnkUShort2.ToString(), "The value written in the file; the game works it out again and ignores this.");
			FxRow("Burst Length", $"{d.ReleaseFrames} frames", "Life plus all the repeats, in frames.");
			FxEnd();
		}
		if (FxSection("Life & Motion"))
		{
			FxRow("Life", $"{d.Life:0.###} s  ({d.Life * 60f:0} frames)", "How long one particle lives.");
			FxRow("Base Speed", d.BaseSpeedY.ToString("0.###"), "Starting speed (upwards for the box shapes, outwards for the round ones).");
			FxRow("Gravity", d.GravityHalf.ToString("0.###"), "Half the fall acceleration (position adds this x time squared).");
			FxRow("Speed Range", FxVec(d.VelRange), "Random spread added to the speed.");
			FxRow("Start Range", FxVec(d.PosRange), "Random spread of where particles start.");
			FxRow("Grow Time", $"{d.RadiusRamp:0.###} s", "For the sphere shape: the start radius grows over this time (0 = full at once).");
			FxRow("Toward Camera", d.TowardCamera.ToString("0.###"), "Each sprite is pulled this far toward the camera when drawn.");
			if (d.SpawnClass is >= 2 and <= 5)
			{
				FxRow("Start Scale", FxVec(d.StartScale), "Start position between this and Start Base.");
				FxRow("Start Base", FxVec(d.StartBase), null);
				FxRow("Speed Scale", FxVec(d.VelScale), "Speed between this and Speed Base.");
				FxRow("Speed Base", FxVec(d.VelBase), null);
			}
			FxEnd();
		}
		if (FxSection("Distances"))
		{
			FxRow("Emit Closer Than", FxFloat(d.EmitMinDist), "Stops emitting when the camera is nearer than this.");
			FxRow("Emit Farther Than", FxFloat(d.EmitMaxDist), "Stops emitting when the camera is farther than this.");
			FxRow("Draw Distance", FxFloat(d.DrawMaxDist), "Not drawn past this distance.");
			FxRow("Cull Box", FxVec(d.Bounds), "Half size of the box used to skip it when off screen.");
			FxEnd();
		}
		if (FxSection("Shape & Hazard"))
		{
			FxRow("Star Points", d.StarPoints.ToString(), null);
			FxRow("Star Ratio", d.StarRatio.ToString("0.###"), null);
			FxRow("Hazard Spheres", d.SphereCount.ToString(), "Spheres that hurt the player (their size is in Curves).");
			FxEnd();
		}
		if (FxSection("Unknown (raw)", open: false))
		{
			FxRow("UnkByte1", s.UnkByte1.ToString(), null);
			FxRow("UnkByte5", s.UnkByte5.ToString(), null);
			FxRow("UnkByte6", s.UnkByte6.ToString(), null);
			FxRow("UnkByte7", s.UnkByte7.ToString(), null);
			FxRow("UnkUShort8", s.UnkUShort8.ToString(), null);
			FxRow("UnkFloat1", s.UnkFloat1.ToString("0.###"), null);
			FxRow("UnkFloat5", s.UnkFloat5.ToString("0.###"), null);
			FxRow("UnkFloat6", s.UnkFloat6.ToString("0.###"), null);
			FxRow("UnkFloat22", s.UnkFloat22.ToString("0.###"), null);
			FxRow("UnkFloat27", s.UnkFloat27.ToString("0.###"), null);
			FxRow("UnkFloat28", s.UnkFloat28.ToString("0.###"), null);
			FxRow("UnkFloat29", s.UnkFloat29.ToString("0.###"), null);
			FxRow("UnkFloat30", s.UnkFloat30.ToString("0.###"), null);
			FxRow("UnkFloat31", s.UnkFloat31.ToString("0.###"), null);
			FxRow("UnkFloat32", s.UnkFloat32.ToString("0.###"), null);
			FxRow("UnkShorts[0]", FxShort(s.UnkShorts, 0).ToString(), null);
			FxRow("UnkShorts[3]", FxShort(s.UnkShorts, 3).ToString(), null);
			FxRow("UnkVec3.W", s.UnkVec3.W.ToString("0.###"), null);
			FxEnd();
		}
	}

	private void DrawFxTextureCell(ParticleDef d)
	{
		if (_fxTexturePages is not { } pages || d.Page < 0 || d.Page >= pages.Length || pages[d.Page].Tex is not { } tex) return;
		var page = pages[d.Page];
		float pw = MathF.Max(1f, d.UvRect.Z - d.UvRect.X), ph = MathF.Max(1f, d.UvRect.W - d.UvRect.Y);
		float scale = MathF.Min(96f / pw, 96f / ph);
		var uv0 = new Vector2(d.UvRect.X / MathF.Max(page.Width, 1), d.UvRect.Y / MathF.Max(page.Height, 1));
		var uv1 = new Vector2(d.UvRect.Z / MathF.Max(page.Width, 1), d.UvRect.W / MathF.Max(page.Height, 1));
		ImGui.Image((nint)tex.GlId, new Vector2(pw, ph) * scale, uv0, uv1, Vector4.One, ImGui.GetStyle().Colors[(int)ImGuiCol.Border]);
		if (ImGui.IsItemHovered()) ImGui.SetTooltip("The sprite this effect draws");
	}

	private static bool FxSection(string title, bool open = true)
	{
		if (!ImGui.CollapsingHeader($"{title}##fxsec", open ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.None)) return false;
		if (ImGui.BeginTable($"##fxtable{title}", 2, ImGuiTableFlags.SizingFixedFit)) return true;
		return false;
	}

	private static void FxRow(string label, string value, string? help)
	{
		ImGui.TableNextRow();
		ImGui.TableSetColumnIndex(0);
		ImGui.TextDisabled(label);
		if (help is not null && ImGui.IsItemHovered()) ImGui.SetTooltip(help);
		ImGui.TableSetColumnIndex(1);
		ImGui.TextUnformatted(value);
	}

	private static void FxEnd() => ImGui.EndTable();
}
