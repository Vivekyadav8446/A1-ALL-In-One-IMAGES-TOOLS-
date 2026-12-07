using System.Diagnostics;

namespace AllInOne.Services;

public class LibreOfficeRunner
{
    public byte[] ConvertFile(
        Stream inputStream,
        string inputExtension,
        string targetFormat,
        string? importFilter = null,
        bool highQuality = true)
    {
        string workDir = Path.Combine(Path.GetTempPath(), "AllInOne_LO_" + Guid.NewGuid().ToString("N"));
        string profileDir = Path.Combine(workDir, "profile");
        Directory.CreateDirectory(workDir);
        Directory.CreateDirectory(profileDir);

        try
        {
            string safeExt = inputExtension.StartsWith('.') ? inputExtension : "." + inputExtension;
            string inputPath = Path.Combine(workDir, "source" + safeExt);

            if (inputStream.CanSeek)
                inputStream.Position = 0;

            using (var fs = new FileStream(inputPath, FileMode.Create, FileAccess.Write))
            {
                inputStream.CopyTo(fs);
            }

            string soffice = ResolveSofficePath();
            string userInstallationUri = new Uri(profileDir).AbsoluteUri;
            string inFilterArg = string.IsNullOrWhiteSpace(importFilter)
                ? string.Empty
                : $"--infilter=\"{importFilter}\" ";

            // Configure 150 DPI / 75% quality (Medium Standard) vs. 300 DPI / Lossless (2X High Quality)
            string finalTarget = BuildTargetWithPdfFilterOptions(targetFormat, highQuality);

            var psi = new ProcessStartInfo
            {
                FileName = soffice,
                Arguments = $"-env:UserInstallation={userInstallationUri} --headless --nologo --nodefault --nofirststartwizard {inFilterArg}--convert-to \"{finalTarget}\" --outdir \"{workDir}\" \"{inputPath}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi)
                ?? throw new InvalidOperationException("Unable to start LibreOffice.");

            string stdOut = process.StandardOutput.ReadToEnd();
            string stdErr = process.StandardError.ReadToEnd();

            if (!process.WaitForExit(60000))
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                throw new TimeoutException("Document conversion timed out after 60 seconds.");
            }

            string cleanExt = targetFormat.Split(':')[0].TrimStart('.');
            string expectedOutput = Path.Combine(workDir, "source." + cleanExt);

            if (!File.Exists(expectedOutput))
            {
                string details = !string.IsNullOrWhiteSpace(stdErr) ? stdErr : stdOut;
                throw new InvalidOperationException($"LibreOffice conversion failed: {details}");
            }

            return File.ReadAllBytes(expectedOutput);
        }
        finally
        {
            try
            {
                if (Directory.Exists(workDir))
                    Directory.Delete(workDir, recursive: true);
            }
            catch { }
        }
    }

    private static string BuildTargetWithPdfFilterOptions(string targetFormat, bool highQuality)
    {
        if (!targetFormat.Contains("_pdf_Export", StringComparison.OrdinalIgnoreCase) || targetFormat.Contains(":{"))
            return targetFormat;

        // Escape double quotes inside JSON options so ProcessStartInfo passes valid JSON to soffice
        string jsonOptions = highQuality
            ? "{\\\"UseLosslessCompression\\\":{\\\"type\\\":\\\"boolean\\\",\\\"value\\\":\\\"true\\\"},\\\"ReduceImageResolution\\\":{\\\"type\\\":\\\"boolean\\\",\\\"value\\\":\\\"true\\\"},\\\"MaxImageResolution\\\":{\\\"type\\\":\\\"long\\\",\\\"value\\\":\\\"300\\\"}}"
            : "{\\\"UseLosslessCompression\\\":{\\\"type\\\":\\\"boolean\\\",\\\"value\\\":\\\"false\\\"},\\\"Quality\\\":{\\\"type\\\":\\\"long\\\",\\\"value\\\":\\\"75\\\"},\\\"ReduceImageResolution\\\":{\\\"type\\\":\\\"boolean\\\",\\\"value\\\":\\\"true\\\"},\\\"MaxImageResolution\\\":{\\\"type\\\":\\\"long\\\",\\\"value\\\":\\\"150\\\"}}";

        return $"{targetFormat}:{jsonOptions}";
    }

    private static string ResolveSofficePath()
    {
        if (OperatingSystem.IsWindows())
        {
            string[] candidates =
            {
                @"C:\Program Files\LibreOffice\program\soffice.exe",
                @"C:\Program Files (x86)\LibreOffice\program\soffice.exe"
            };
            foreach (var path in candidates)
            {
                if (File.Exists(path)) return path;
            }
            return "soffice.exe";
        }
        return "soffice";
    }
}