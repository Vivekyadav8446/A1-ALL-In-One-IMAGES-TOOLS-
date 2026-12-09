using PDFtoImage;
using PdfSharpCore.Pdf;
using PdfSharpCore.Pdf.IO;
using SkiaSharp;

namespace AllInOne.Services;

public class PdfResizeService
{
    public byte[] ResizeByPercent(Stream input, int scalePercent)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        if (input.CanSeek) input.Position = 0;

        int pct = scalePercent <= 0 ? 100 : scalePercent;
        double factor = pct / 100.0;

        using var src = PdfReader.Open(input, PdfDocumentOpenMode.Import);
        using var outDoc = new PdfDocument();

        for (int i = 0; i < src.PageCount; i++)
        {
            var srcPage = src.Pages[i];
            var newPage = outDoc.AddPage(srcPage);
            double w = srcPage.Width.Point * factor;
            double h = srcPage.Height.Point * factor;
            var rect = new PdfSharpCore.Drawing.XRect(0, 0, w, h);
            newPage.MediaBox = new PdfRectangle(rect);
            newPage.CropBox = new PdfRectangle(rect);
        }

        using var ms = new MemoryStream();
        outDoc.Save(ms, false);
        return ms.ToArray();
    }

    public byte[] ResizeToTargetKb(Stream input, int targetKb, bool padIfSmaller = true)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        if (input.CanSeek) input.Position = 0;

        byte[] original;
        using (var mem = new MemoryStream())
        {
            input.CopyTo(mem);
            original = mem.ToArray();
        }

        if (original.Length == 0)
            throw new InvalidOperationException("Uploaded PDF is empty.");

        long targetBytes = Math.Max(10L, (long)targetKb) * 1024L;

        // If original is already at or below target size, pad if requested (e.g., 1.71 MB -> 5.2 MB)
        if (original.Length <= targetBytes)
        {
            return padIfSmaller ? PadPdfCommentToTarget(original, targetBytes) : original;
        }

        // Calculate starting DPI and JPEG quality directly from targetKb vs original size
        double ratio = Math.Clamp((double)targetBytes / original.Length, 0.04, 0.90);
        int startDpi = Math.Clamp((int)Math.Round(40 + ratio * 100), 36, 130);
        int startQuality = Math.Clamp((int)Math.Round(10 + ratio * 70), 8, 80);

        (int Dpi, int Quality)[] attempts =
        [
            (startDpi, startQuality),
            (Math.Max(36, startDpi - 16), Math.Max(8, startQuality - 16)),
            (Math.Max(36, startDpi - 30), Math.Max(8, startQuality - 28)),
            (36, 8)
        ];

        byte[] best = original;
        Exception? lastEx = null;
        int successCount = 0;

        foreach (var (dpi, quality) in attempts)
        {
            try
            {
                byte[] candidate = RebuildPdfWithQuality(original, dpi, quality);
                if (candidate.Length > 0)
                {
                    successCount++;
                    if (candidate.Length < best.Length)
                        best = candidate;

                    if (candidate.Length <= targetBytes)
                        return candidate;
                }
            }
            catch (Exception ex)
            {
                lastEx = ex;
            }
        }

        if (successCount == 0 && lastEx is not null)
            throw new InvalidOperationException($"PDF compression failed: {lastEx.Message}", lastEx);

        return best;
    }

    private static byte[] RebuildPdfWithQuality(byte[] pdfBytes, int dpi, int jpegQuality)
    {
        using var outMs = new MemoryStream();
        using var pdfDoc = SKDocument.CreatePdf(outMs);

        int pageCount = Conversion.GetPageCount(pdfBytes);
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

    private static byte[] PadPdfCommentToTarget(byte[] pdfBytes, long targetBytes)
    {
        if (pdfBytes.Length >= targetBytes)
            return pdfBytes;

        long deficit = targetBytes - pdfBytes.Length;
        if (deficit <= 0)
            return pdfBytes;

        using var ms = new MemoryStream((int)Math.Min(targetBytes, int.MaxValue));
        ms.Write(pdfBytes, 0, pdfBytes.Length);

        if (deficit >= 2)
        {
            ms.WriteByte((byte)'\n');
            ms.WriteByte((byte)'%');
            long padBytes = deficit - 2;
            byte[] buffer = new byte[Math.Min(padBytes, 65536)];
            Array.Fill(buffer, (byte)'0');

            while (padBytes > 0)
            {
                int chunk = (int)Math.Min(padBytes, buffer.Length);
                ms.Write(buffer, 0, chunk);
                padBytes -= chunk;
            }
        }
        else
        {
            ms.WriteByte((byte)'\n');
        }

        return ms.ToArray();
    }
}