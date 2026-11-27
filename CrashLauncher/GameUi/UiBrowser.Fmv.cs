using ImGuiNET;
using System.Diagnostics;
using System.Numerics;

namespace CrashLauncher;

public sealed partial class GameScene
{
    private bool    _fmvConverting;
    private string? _fmvConvertTarget;
    private string? _fmvConvertLog;

    private readonly record struct FmvFile(string Full, string Relative, long Length, bool HasBackup);
    private List<FmvFile>? _fmvFiles;
    private string? _fmvListError;

    private void DrawUiFmvList()
    {
        ImGui.TextWrapped("Replace a video with your own, or skip it in-game. The original is backed up first.");
        ImGui.Separator();

        var files = _fmvFiles ??= ListFmvFiles();
        if (_fmvListError is { } error) { ImGui.TextDisabled(error); return; }

        // Amedo 2026-09-20
        foreach (var (full, rel, length, hasBackup) in files)
        {
            var backupPath = GetFmvBackupPath(rel);

            ImGui.PushID(rel);
            ImGui.Text(rel);
            ImGui.SameLine();
            ImGui.TextDisabled($"({length / 1024.0 / 1024.0:F1} MB)");
            if (hasBackup)
            {
                ImGui.SameLine();
                ImGui.TextColored(new Vector4(1f, 0.7f, 0.2f, 1f), "[swapped]");
            }

            if (ImGui.Button("Play (external player)##fmvplay"))
                PlayFmvExternal(full);
            ImGui.SameLine();
            if (ImGui.Button("Import...##fmvimport"))
                ImportFmv(full, rel);
            ImGui.SameLine();
            ImGui.BeginDisabled(_fmvConverting);
            if (ImGui.Button("Convert & Import...##fmvconvert"))
                ConvertAndImportFmv(full, rel);
            ImGui.EndDisabled();
            ImGui.SameLine();
            ImGui.BeginDisabled(!hasBackup);
            if (ImGui.Button("Restore Original##fmvrestore"))
                RestoreFmvOriginal(full, rel, backupPath);
            ImGui.EndDisabled();

            if (_fmvConverting && _fmvConvertTarget == full)
                ImGui.TextColored(new Vector4(0.4f, 0.8f, 1f, 1f), "  Converting with FFmpeg — this can take a while for longer clips...");

            var proj = GetGameProject();
            if (proj is not null) // Amedo 2026-09-20
            {
                bool excluded = proj.ExcludedCutscenes.Contains(rel);
                if (ImGui.Checkbox("Exclude & skip in-game##fmvexclude", ref excluded))
                {
                    if (excluded) proj.ExcludedCutscenes.Add(rel);
                    else proj.ExcludedCutscenes.RemoveAll(p => string.Equals(p, rel, StringComparison.OrdinalIgnoreCase));
                    proj.Save();
                }
            }

            ImGui.PopID();
            ImGui.Separator();
        }

        if (!string.IsNullOrEmpty(_fmvConvertLog))
        {
            ImGui.Separator();
            ImGui.TextWrapped(_fmvConvertLog);
        }
    }

    private List<FmvFile> ListFmvFiles()
    {
        _fmvListError = null;
        var fmvRoot = System.IO.Path.Combine(_extractedRoot, "FMV");
        if (!System.IO.Directory.Exists(fmvRoot)) { _fmvListError = "(no FMV\\ folder found on this disc)"; return new(); }
        try
        {
            return System.IO.Directory.EnumerateFiles(fmvRoot, "*.pss", System.IO.SearchOption.AllDirectories)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .Select(full =>
                {
                    var rel = System.IO.Path.GetRelativePath(fmvRoot, full);
                    return new FmvFile(full, rel, new System.IO.FileInfo(full).Length, System.IO.File.Exists(GetFmvBackupPath(rel)));
                })
                .ToList();
        }
        catch (Exception ex)
        {
            _fmvListError = $"(couldn't list FMV\\: {ex.Message})";
            return new();
        }
    }

    private void PlayFmvExternal(string realPath)
    {
        try
        {
            var tempPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                System.IO.Path.GetFileNameWithoutExtension(realPath) + ".mpg");
            System.IO.File.Copy(realPath, tempPath, overwrite: true);
            Process.Start(new ProcessStartInfo(tempPath) { UseShellExecute = true });
            _browser.Log($"FMV: playing '{System.IO.Path.GetFileName(realPath)}' via default video player.");
        }
        catch (Exception ex)
        {
            _browser.Log($"FMV playback failed: {ex.Message} " +
                         "(no default .mpg player set? try VLC or Windows Media Player).");
        }
    }

    private string GetFmvBackupPath(string relativePath) =>
        System.IO.Path.Combine(_extractedRoot, "FMV_Backups", relativePath);

    private void BackUpFmvOnce(string realPath, string relativePath)
    {
        var backupPath = GetFmvBackupPath(relativePath);
        if (System.IO.File.Exists(backupPath)) return;
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(backupPath)!);
        System.IO.File.Copy(realPath, backupPath);
        _browser.Log($"FMV: backed up original '{relativePath}' -> FMV_Backups\\{relativePath}");
    }

    private void ImportFmv(string realPath, string relativePath)
    {
        ShowOpenFileDialog("Import Video (replaces this file on disc)",
            "PSS Video\0*.pss;*.PSS\0All Files\0*.*\0\0", picked =>
        {
            if (picked is null) return;

            try
            {
                BackUpFmvOnce(realPath, relativePath);
                System.IO.File.Copy(picked, realPath, overwrite: true);
                _browser.Log($"FMV: replaced '{relativePath}' with '{System.IO.Path.GetFileName(picked)}'. " +
                              "This is a REAL change to the disc content — Build ISO will include it. " +
                              "Use \"Restore Original\" to undo.");
                _fmvFiles = null;
            }
            catch (Exception ex) { _browser.Log($"FMV import failed: {ex.Message}"); }
        });
    }

    private void RestoreFmvOriginal(string realPath, string relativePath, string backupPath)
    {
        try
        {
            System.IO.File.Copy(backupPath, realPath, overwrite: true);
            _browser.Log($"FMV: restored original '{relativePath}' from backup.");
            _fmvFiles = null;
        }
        catch (Exception ex) { _browser.Log($"FMV restore failed: {ex.Message}"); }
    }

    private void ConvertAndImportFmv(string realPath, string relativePath)
    {
        ShowOpenFileDialog("Convert & Import Video (any format)",
            "Video Files\0*.mp4;*.avi;*.mov;*.mkv;*.webm;*.wmv;*.flv;*.mpg;*.mpeg\0All Files\0*.*\0\0", picked =>
        {
            if (picked is null) return;

            var ffmpeg = FmvConvert.FindFfmpeg();
            if (ffmpeg is null)
            {
                _browser.Log("Convert & Import: FFmpeg not found. Install it (winget install Gyan.FFmpeg) and try again.");
                return;
            }

            _fmvConverting = true;
            _fmvConvertTarget = realPath;
            _fmvConvertLog = $"Converting '{System.IO.Path.GetFileName(picked)}' -> '{relativePath}'...";

            Task.Run(() =>
            {
                string? tempOut = null;
                try
                {
                    var probeSource = System.IO.File.Exists(GetFmvBackupPath(relativePath))
                        ? GetFmvBackupPath(relativePath) : realPath;
                    var spec = FmvConvert.Probe(ffmpeg, probeSource) ?? FmvConvert.Fallback;
                    tempOut = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                        $"fmvconvert_{Guid.NewGuid():N}.pss");

                    var (exitCode, stderr) = FmvConvert.Run(ffmpeg, FmvConvert.EncoderArgs(picked, spec, tempOut));
                    if (exitCode != 0 || !System.IO.File.Exists(tempOut) || new System.IO.FileInfo(tempOut).Length == 0)
                    {
                        var tail = stderr.Length > 800 ? stderr[^800..] : stderr;
                        _browser.Log($"Convert & Import: FFmpeg failed (exit {exitCode}).\n{tail}");
                        return;
                    }

                    System.IO.File.WriteAllBytes(tempOut, FmvConvert.AlignToSectors(System.IO.File.ReadAllBytes(tempOut)));

                    BackUpFmvOnce(realPath, relativePath);
                    System.IO.File.Copy(tempOut, realPath, overwrite: true);
                    _browser.Log($"Convert & Import: '{System.IO.Path.GetFileName(picked)}' -> '{relativePath}' " +
                                 $"({spec.Width}x{spec.Height}@{spec.Fps}fps, {spec.BitrateKbps}kb/s, " +
                                 "sector-aligned to match the disc's real stream layout). " +
                                 "Real change to the disc content — Build ISO will include it. \"Restore Original\" to undo.");
                    _fmvFiles = null;
                }
                catch (Exception ex)
                {
                    _browser.Log($"Convert & Import failed: {ex.Message}");
                }
                finally
                {
                    if (tempOut is not null) { try { System.IO.File.Delete(tempOut); } catch { } }
                    _fmvConverting = false;
                    _fmvConvertTarget = null;
                    _fmvConvertLog = null;
                }
            });
        });
    }
}
