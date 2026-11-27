using CrashEngine.Importer;
using ImGuiNET;
using System.Numerics;
using PS2PSM = Twinsanity.TwinsanityInterchange.Implementations.PS2.PS2PSM;
using PS2AnyTexture = Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.Graphics.PS2AnyTexture;
using TwinColor = Twinsanity.TwinsanityInterchange.Common.Color;
using BootPatchDef = CrashLauncher.BuildIsoToPS2.BootPatchDef;

namespace CrashLauncher;

public sealed partial class GameScene
{
    private void DrawUiBootPatch()
    {
        BuildIsoToPS2.BootRegionDef? region = null;
        string exePath = "";
        foreach (var r in BuildIsoToPS2.BootRegions)
        {
            var candidate = System.IO.Path.Combine(_extractedRoot, r.ExeName);
            if (System.IO.File.Exists(candidate)) { region = r; exePath = candidate; break; }
        }
        if (region is null)
        {
            ImGui.TextDisabled("No known game executable (SLES_525.68 / SLUS_209.09) found at " +
                                "this disc path — patches unavailable.");
            return;
        }
        var reg = region.Value;

        var backupPath = System.IO.Path.Combine(_extractedRoot, reg.ExeName + ".orig_backup");
        bool isPal = reg.ExeName == "SLES_525.68";

        ImGui.TextColored(new Vector4(1f, 0.7f, 0.2f, 1f), "Boot-sequence patches");
        ImGui.TextDisabled($"Detected region: {reg.ExeName} ({(isPal ? "PAL/Europe" : "NTSC-U/America")})");

        ImGui.Separator();
        ImGui.Text("Starting Level");
        ImGui.TextDisabled("Set on Build ISO to the level you build from.");

        var patchesForThisExe = BuildIsoToPS2.BootPatches.Where(d => d.ExeName == reg.ExeName).ToList();
        if (patchesForThisExe.Count > 0)
        {
            foreach (var def in patchesForThisExe)
            {
                ImGui.PushID(def.Name);
                bool isPatched = IsBootPatchApplied(exePath, def);
                // Amedo 2026-09-24
                var includedBy = patchesForThisExe.FirstOrDefault(o =>
                    o.Supersedes != null && o.Supersedes.Contains(def.Name) && IsBootPatchApplied(exePath, o));
                bool isIncluded = !isPatched && includedBy.Name != null;
                ImGui.Separator();
                ImGui.Text(def.Name);
                ImGui.TextWrapped(def.Description);
                if (isPatched) ImGui.TextColored(new Vector4(0.4f, 1f, 0.4f, 1f), "Status: PATCHED");
                else if (isIncluded) ImGui.TextColored(new Vector4(0.4f, 1f, 0.4f, 1f), $"Status: included by '{includedBy.Name}'");
                else ImGui.TextDisabled("Status: original (unpatched)");

                ImGui.BeginDisabled(isPatched || isIncluded);
                if (ImGui.Button("Apply Patch##apply"))
                    ApplyBootPatch(exePath, backupPath, def);
                ImGui.EndDisabled();
                ImGui.PopID();
            }
        }
        else
        {
            ImGui.Separator();
            ImGui.TextDisabled($"No boot patches known yet for {reg.ExeName}.");
        }

        ImGui.Separator();
        ImGui.BeginDisabled(!System.IO.File.Exists(backupPath));
        if (ImGui.Button("Restore Original (undoes ALL boot patches)##bootpatchrestore"))
            RestoreBootPatch(exePath, backupPath);
        ImGui.EndDisabled();
    }

    private static bool IsBootPatchApplied(string exePath, BootPatchDef def)
    {
        try
        {
            using var fs = System.IO.File.OpenRead(exePath);
            foreach (var edit in def.Edits)
            {
                fs.Seek(edit.FileOffset, System.IO.SeekOrigin.Begin);
                var buf = new byte[edit.NewBytes.Length];
                int read = fs.Read(buf, 0, buf.Length);
                if (read != buf.Length || !buf.AsSpan().SequenceEqual(edit.NewBytes)) return false;
            }
            return true;
        }
        catch { return false; }
    }

    private void ApplyBootPatch(string exePath, string backupPath, BootPatchDef def)
    {
        try
        {
            if (!System.IO.File.Exists(backupPath))
            {
                System.IO.File.Copy(exePath, backupPath);
                _browser.Log($"Boot Patch: backed up original {System.IO.Path.GetFileName(exePath)} -> {System.IO.Path.GetFileName(backupPath)}");
            }
            using (var fs = new System.IO.FileStream(exePath, System.IO.FileMode.Open, System.IO.FileAccess.ReadWrite))
            {
                // Amedo 2026-09-24
                foreach (var edit in def.Edits)
                {
                    if (edit.NewBytes.Length <= 4) continue;
                    fs.Seek(edit.FileOffset, System.IO.SeekOrigin.Begin);
                    var cur = new byte[edit.NewBytes.Length];
                    if (fs.Read(cur, 0, cur.Length) != cur.Length) throw new Exception($"exe too short for cave at 0x{edit.FileOffset:X}");
                    bool free = cur.All(b => b == 0) || cur.AsSpan().SequenceEqual(edit.NewBytes);
                    if (!free) throw new Exception($"code cave at 0x{edit.FileOffset:X} is not free — patch NOT applied");
                }
                foreach (var edit in def.Edits)
                {
                    fs.Seek(edit.FileOffset, System.IO.SeekOrigin.Begin);
                    fs.Write(edit.NewBytes, 0, edit.NewBytes.Length);
                }
            }
            _browser.Log($"Boot Patch: applied '{def.Name}' — {def.AppliedLog}. Real change to " +
                         "the disc content — Build ISO will include it. \"Restore Original\" to undo.");
        }
        catch (Exception ex) { _browser.Log($"Boot Patch failed: {ex.Message}"); }
    }

    private void RestoreBootPatch(string exePath, string backupPath)
    {
        try
        {
            System.IO.File.Copy(backupPath, exePath, overwrite: true);
            _browser.Log($"Boot Patch: restored original {System.IO.Path.GetFileName(exePath)} from backup (all patches undone).");
        }
        catch (Exception ex) { _browser.Log($"Boot Patch restore failed: {ex.Message}"); }
    }

    // Amedo 2026-09-24
    private void DrawUiLegalBlackout()
    {
        ImGui.TextColored(new Vector4(1f, 0.7f, 0.2f, 1f), "Legal / Copyright screen image");
        ImGui.TextWrapped("Shows a black screen instead of the Legal image. Saved in this project.");
        var legalDir = System.IO.Path.Combine(SavedChunksDir, "Language", "Legal");
        bool active = System.IO.Directory.Exists(legalDir) && System.IO.Directory.GetFiles(legalDir, "*.psm").Length > 0;
        if (active) ImGui.TextColored(new Vector4(0.4f, 1f, 0.4f, 1f), "Status: black");
        else ImGui.TextDisabled("Status: original image");

        ImGui.BeginDisabled(active);
        if (ImGui.Button("Black out Legal screen##legalblack")) BlackOutLegalScreen();
        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGui.BeginDisabled(!active);
        if (ImGui.Button("Restore original image##legalrestore")) RestoreLegalScreen(legalDir);
        ImGui.EndDisabled();
    }

    private void BlackOutLegalScreen()
    {
        try
        {
            using var pkg = PackageReader.Open(_extractedRoot);
            var records = pkg.Records
                .Where(r => r.Path.StartsWith(@"Language\Legal\", StringComparison.OrdinalIgnoreCase) &&
                            r.Path.EndsWith(".psm", StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (records.Count == 0) { _browser.Log("Legal blackout: no Language\\Legal\\*.psm found in the disc archive."); return; }

            int written = 0;
            foreach (var rec in records)
            {
                using var stream = pkg.OpenRecord(rec);
                using var reader = new System.IO.BinaryReader(stream);
                var psm = new PS2PSM();
                psm.Read(reader, (int)stream.Length);

                foreach (var ptc in psm.PTCs)
                {
                    if (ptc.Texture is not PS2AnyTexture tex) continue;
                    tex.CalculateData();
                    int w = tex.ImageWidthPower  > 0 ? 1 << tex.ImageWidthPower  : 1;
                    int h = tex.ImageHeightPower > 0 ? 1 << tex.ImageHeightPower : 1;
                    var black = new List<TwinColor>(w * h);
                    for (int i = 0; i < w * h; i++) black.Add(new TwinColor(0, 0, 0, 255));
                    tex.FromBitmap(black, w, tex.TexFun, tex.TextureFormat);
                }

                SaveProjectPsm(rec.Path, psm);
                written++;
            }
            _browser.Log($"Legal blackout: wrote {written} black Legal image(s) to SavedChunks\\Language\\Legal — Build ISO will include them.");
        }
        catch (Exception ex) { _browser.Log($"Legal blackout failed: {ex.Message}"); }
    }

    private void RestoreLegalScreen(string legalDir)
    {
        try
        {
            foreach (var f in System.IO.Directory.GetFiles(legalDir, "*.psm"))
            {
                System.IO.File.Delete(f);
                ForgetUiTextures(@"Language\Legal\" + System.IO.Path.GetFileName(f));
            }
            _browser.Log("Legal blackout: override removed — the original Legal image is back for the next build.");
        }
        catch (Exception ex) { _browser.Log($"Legal restore failed: {ex.Message}"); }
    }
}
