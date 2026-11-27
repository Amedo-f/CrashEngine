using System.Diagnostics;

namespace CrashLauncher;

internal static class FmvConvert
{
    internal readonly record struct Spec(int Width, int Height, int Fps, int BitrateKbps, bool HasAudio);

    internal static readonly Spec Fallback = new(640, 480, 25, 9000, false);

    internal static string EncoderArgs(string input, Spec spec, string output)
    {
        var audioArgs = spec.HasAudio ? "-c:a mp2 -b:a 224k -ar 48000 -ac 2 " : "-an ";
        return $"-y -i \"{input}\" " +
               $"-c:v mpeg2video -b:v {spec.BitrateKbps}k -maxrate {spec.BitrateKbps}k " +
               $"-minrate {spec.BitrateKbps}k -bufsize {spec.BitrateKbps * 200} " +
               $"-s {spec.Width}x{spec.Height} -r {spec.Fps} -aspect 4:3 -pix_fmt yuv420p " +
               $"-flags +ilme+ildct -top 0 " +
               $"-color_primaries bt470bg -color_trc bt470m -colorspace bt470bg " +
               audioArgs +
               $"-f mpeg \"{output}\"";
    }

    internal static (int ExitCode, string StdErr) Run(string ffmpeg, string args)
    {
        var psi = new ProcessStartInfo(ffmpeg, args)
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        using var proc = Process.Start(psi)!;
        string stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit();
        return (proc.ExitCode, stderr);
    }

    internal static byte[] AlignToSectors(byte[] data)
    {
        const int Sector = 16384;
        var packMarker = new byte[] { 0x00, 0x00, 0x01, 0xBA };

        var offsets = new List<int>();
        int idx = 0;
        while (true)
        {
            idx = IndexOf(data, packMarker, idx);
            if (idx < 0) break;
            offsets.Add(idx);
            idx += 4;
        }
        offsets.Add(data.Length);

        using var outStream = new System.IO.MemoryStream(data.Length + data.Length / 8 + 4096);
        for (int i = 0; i < offsets.Count - 1; i++)
        {
            int packStart = offsets[i], packEnd = offsets[i + 1];
            outStream.Write(data, packStart, packEnd - packStart);

            long pos = outStream.Position;
            int remainder = (int)(pos % Sector);
            if (remainder == 0) continue;

            int gap = Sector - remainder;
            if (gap < 6) gap += Sector;
            int padLen = gap - 6;

            outStream.WriteByte(0x00); outStream.WriteByte(0x00);
            outStream.WriteByte(0x01); outStream.WriteByte(0xBE);
            outStream.WriteByte((byte)(padLen >> 8));
            outStream.WriteByte((byte)(padLen & 0xFF));
            for (int p = 0; p < padLen; p++) outStream.WriteByte(0xFF);
        }
        return outStream.ToArray();
    }

    private static int IndexOf(byte[] haystack, byte[] needle, int start)
    {
        for (int i = start; i <= haystack.Length - needle.Length; i++)
        {
            bool match = true;
            for (int j = 0; j < needle.Length; j++)
                if (haystack[i + j] != needle[j]) { match = false; break; }
            if (match) return i;
        }
        return -1;
    }

    internal static Spec? Probe(string ffmpegPath, string videoPath)
    {
        try
        {
            var ffprobePath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(ffmpegPath) ?? "", "ffprobe.exe");
            if (!System.IO.File.Exists(ffprobePath)) return null;

            var psi = new ProcessStartInfo(ffprobePath,
                $"-v error -select_streams v:0 -show_entries stream=width,height,r_frame_rate,bit_rate " +
                $"-of csv=p=0 \"{videoPath}\"")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
            };
            using var proc = Process.Start(psi)!;
            string outp = proc.StandardOutput.ReadToEnd().Trim();
            proc.WaitForExit(5000);

            var parts = outp.Split(',');
            if (parts.Length < 3) return null;
            int w = int.Parse(parts[0]);
            int h = int.Parse(parts[1]);
            int fps = 25;
            var fpsParts = parts[2].Split('/');
            if (fpsParts.Length == 2 && double.TryParse(fpsParts[1], out var den) && den > 0 &&
                double.TryParse(fpsParts[0], out var num))
                fps = (int)Math.Round(num / den);
            int bitrateKbps = 9000;
            if (parts.Length > 3 && long.TryParse(parts[3], out var br) && br > 0)
                bitrateKbps = (int)(br / 1000);

            bool hasAudio = HasAudioStream(ffprobePath, videoPath);

            return new Spec(w, h, fps, bitrateKbps, hasAudio);
        }
        catch { return null; }
    }

    private static bool HasAudioStream(string ffprobePath, string videoPath)
    {
        try
        {
            var psi = new ProcessStartInfo(ffprobePath,
                $"-v error -select_streams a -show_entries stream=index -of csv=p=0 \"{videoPath}\"")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
            };
            using var proc = Process.Start(psi)!;
            string outp = proc.StandardOutput.ReadToEnd().Trim();
            proc.WaitForExit(5000);
            return outp.Length > 0;
        }
        catch { return false; }
    }

    internal static string? FindFfmpeg()
    {
        try
        {
            var psi = new ProcessStartInfo("ffmpeg", "-version")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using var p = Process.Start(psi);
            p?.WaitForExit(3000);
            if (p is not null && p.ExitCode == 0) return "ffmpeg";
        }
        catch { }

        try
        {
            var pkgRoot = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft", "WinGet", "Packages");
            if (System.IO.Directory.Exists(pkgRoot))
            {
                var found = System.IO.Directory.EnumerateFiles(pkgRoot, "ffmpeg.exe", System.IO.SearchOption.AllDirectories)
                    .FirstOrDefault();
                if (found is not null) return found;
            }
        }
        catch { }

        return null;
    }
}
