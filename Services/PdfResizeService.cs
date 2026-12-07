using System.Diagnostics;
using PDFtoImage;
using PdfSharpCore.Drawing;
using PdfSharpCore.Pdf;
using PdfSharpCore.Pdf.IO;
using SkiaSharp;

namespace AllInOne.Services;

public class PdfResizeService
{
    public byte[] ResizeByPercent(Stream input, int scalePercent)
    {
        if (scalePercent <= 0) scalePercent = 100;
        double factor = scalePercent / 100.0;
        using var src = PdfReader.Open(input, PdfDocumentOpenMode.Import);
        using var outDoc = new PdfDocument();

        for (int i = 0; i < src.PageCount; i++)
        {
            var srcPage = src.Pages[i];
            var newPage = outDoc.AddPage(srcPage);
            double w = srcPage.Width.Point * factor;
            double h = srcPage.Height.Point * factor;
            var rect = new XRect(0, 0, w, h);
            newPage.MediaBox = new PdfRectangle(rect);
            newPage.CropBox = new PdfRectangle(rect);
        }

        using var ms = new MemoryStream();
        outDoc.Save(ms, false);
        return ms.ToArray();
    }

    public byte[] ResizeToTargetKb(Stream input, int targetKb)
    {
        byte[] original;
        using (var mem = new MemoryStream())
        {
            input.CopyTo(mem);
            original = mem.ToArray();
        }

        int targetBytes = Math.Max(10, targetKb) * 1024;

        // If user requested a larger size than original (e.g., 1 MB from a 300 KB PDF), pad cleanly with PDF comments
        if (original.Length <= targetBytes)
        {
            return PadPdfToExactSize(original, targetBytes);
        }

        byte[] best = original;

        // Step 1: Try Ghostscript lossless-text compression presets if installed
        try
        {
            foreach (var preset in new[] { "/printer", "/ebook", "/screen" })
            {
                byte[] candidate = RunGhostscript(original, preset);
                if (candidate.Length > 0 && candidate.Length < best.Length)
                    best = candidate;

                if (best.Length <= targetBytes)
                    return best;
            }
        }
        catch
        {
            // Ghostscript not installed; fall through to built-in pure C# compression
        }

        // Step 2: Built-in SkiaSharp PDF rebuilder (avoids PdfSharpCore + ImageSharp v3 conflict)
        var levels = new (int dpi, int quality)[]
        {
            (150, 75),
            (130, 60),
            (110, 48),
            (96, 38),
            (80, 28),
            (72, 20),
            (60, 14)
        };

        foreach (var (dpi, quality) in levels)
        {
            byte[] candidate = RebuildPdfWithQuality(original, dpi, quality);
            if (candidate.Length > 0 && candidate.Length < best.Length)
                best = candidate;

            if (best.Length <= targetBytes)
                return best;
        }

        return best;
    }

    private static byte[] RebuildPdfWithQuality(byte[] pdfBytes, int dpi, int jpegQuality)
    {
        int pageCount = Conversion.GetPageCount(pdfBytes);
        using var outMs = new MemoryStream();
        using var pdfDoc = SKDocument.CreatePdf(outMs);

        for (int i = 0; i < pageCount; i++)
        {
            using var bitmap = Conversion.ToImage(pdfBytes, page: i, options: new RenderOptions(Dpi: dpi));
            using var skImg = SKImage.FromBitmap(bitmap);
            using var encoded = skImg.Encode(SKEncodedImageFormat.Jpeg, jpegQuality);
            using var jpgImage = SKImage.FromEncodedData(encoded);

            float pageWidthPts = bitmap.Width * 72f / dpi;
            float pageHeightPts = bitmap.Height * 72f / dpi;

            using var canvas = pdfDoc.BeginPage(pageWidthPts, pageHeightPts);
            canvas.DrawImage(jpgImage, new SKRect(0, 0, pageWidthPts, pageHeightPts));
            pdfDoc.EndPage();
        }

        pdfDoc.Close();
        return outMs.ToArray();
    }

    private static byte[] PadPdfToExactSize(byte[] pdfBytes, int targetBytes)
    {
        if (pdfBytes.Length >= targetBytes) return pdfBytes;
        int extra = targetBytes - pdfBytes.Length;
        using var ms = new MemoryStream(targetBytes);
        ms.Write(pdfBytes, 0, pdfBytes.Length);
        ms.WriteByte((byte)'\n');
        ms.WriteByte((byte)'%');
        for (int i = 2; i < extra; i++)
            ms.WriteByte((byte)'0');
        return ms.ToArray();
    }

    private static byte[] RunGhostscript(byte[] pdfBytes, string pdfSettingsPreset)
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "AllInOne_GS_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            string inPdf = Path.Combine(tempDir, "in.pdf");
            string outPdf = Path.Combine(tempDir, "out.pdf");
            File.WriteAllBytes(inPdf, pdfBytes);

            string gsExe = ResolveGhostscriptPath();
            var psi = new ProcessStartInfo
            {
                FileName = gsExe,
                Arguments = $"-sDEVICE=pdfwrite -dCompatibilityLevel=1.4 -dPDFSETTINGS={pdfSettingsPreset} -dNOPAUSE -dQUIET -dBATCH -sOutputFile=\"{outPdf}\" \"{inPdf}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var proc = Process.Start(psi)
                ?? throw new InvalidOperationException("Ghostscript is not installed.");
            proc.WaitForExit(45000);

            return File.Exists(outPdf) ? File.ReadAllBytes(outPdf) : pdfBytes;
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
        }
    }

    private static string ResolveGhostscriptPath()
    {
        if (!OperatingSystem.IsWindows()) return "gs";

        string gsRoot = @"C:\Program Files\gs";
        if (Directory.Exists(gsRoot))
        {
            var exe = Directory.GetFiles(gsRoot, "gswin64c.exe", SearchOption.AllDirectories)
                .OrderByDescending(p => p)
                .FirstOrDefault();
            if (exe != null) return exe;
        }
        return "gswin64c.exe";
    }
}