using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Processing;
using SkiaSharp;

namespace AllInOne.Services;

public class ImageToPdfService
{
    private const float MaxPdfPoints = 14000f;
    private const float MinPdfPoints = 72f;
    private const float A4WidthPts = 595.28f;
    private const float A4HeightPts = 841.89f;
    private const int Max2XDimensionPx = 8000;

    public byte[] ConvertImagesToPdf(List<Stream> imageStreams, string pageSizeMode = "normal", bool highQuality = false)
    {
        using var outMs = new MemoryStream();
        using var pdfDoc = SKDocument.CreatePdf(outMs);

        bool useNormalA4 = string.Equals(pageSizeMode, "normal", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(pageSizeMode, "a4", StringComparison.OrdinalIgnoreCase);

        foreach (var stream in imageStreams)
        {
            if (stream.CanSeek)
                stream.Position = 0;

            using var img = Image.Load(stream);
            img.Mutate(x => x.AutoOrient());

            if (img.Width <= 0 || img.Height <= 0)
                continue;

            // For High Quality (2X), upscale pixel resolution by 2X (capped safely to prevent memory spikes)
            if (highQuality)
            {
                int targetW = Math.Min(img.Width * 2, Max2XDimensionPx);
                int targetH = Math.Min(img.Height * 2, Max2XDimensionPx);
                if (targetW > img.Width && targetH > img.Height)
                {
                    img.Mutate(x => x.Resize(targetW, targetH, KnownResamplers.Lanczos3));
                }
            }

            using var pngMs = new MemoryStream();
            img.Save(pngMs, new PngEncoder());
            byte[] pngBytes = pngMs.ToArray();

            using var skImage = SKImage.FromEncodedData(pngBytes);
            if (skImage == null)
                continue;

            if (useNormalA4)
            {
                bool isLandscape = img.Width > img.Height;
                float pageW = isLandscape ? A4HeightPts : A4WidthPts;
                float pageH = isLandscape ? A4WidthPts : A4HeightPts;

                using var canvas = pdfDoc.BeginPage(pageW, pageH);
                canvas.Clear(SKColors.White);
                canvas.DrawImage(skImage, new SKRect(0, 0, pageW, pageH));
                pdfDoc.EndPage();
            }
            else
            {
                double dpiX = (img.Metadata.HorizontalResolution is > 10 and < 2400)
                    ? img.Metadata.HorizontalResolution
                    : 96.0;
                double dpiY = (img.Metadata.VerticalResolution is > 10 and < 2400)
                    ? img.Metadata.VerticalResolution
                    : 96.0;

                float widthPts = (float)(img.Width * 72.0 / dpiX);
                float heightPts = (float)(img.Height * 72.0 / dpiY);

                float maxDim = Math.Max(widthPts, heightPts);
                if (maxDim > MaxPdfPoints)
                {
                    float clampScale = MaxPdfPoints / maxDim;
                    widthPts *= clampScale;
                    heightPts *= clampScale;
                }

                float minDim = Math.Min(widthPts, heightPts);
                if (minDim < MinPdfPoints && minDim > 0)
                {
                    float upScale = Math.Min(MinPdfPoints / minDim, MaxPdfPoints / Math.Max(widthPts, heightPts));
                    widthPts *= upScale;
                    heightPts *= upScale;
                }

                widthPts = Math.Clamp(widthPts, 1f, MaxPdfPoints);
                heightPts = Math.Clamp(heightPts, 1f, MaxPdfPoints);

                using var canvas = pdfDoc.BeginPage(widthPts, heightPts);
                canvas.DrawImage(skImage, new SKRect(0, 0, widthPts, heightPts));
                pdfDoc.EndPage();
            }
        }

        pdfDoc.Close();
        return outMs.ToArray();
    }
}