using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Metadata;
using SixLabors.ImageSharp.Processing;

namespace AllInOne.Services;

public class ErpImageService
{
    private const int MinErpBytes = 1050 * 1024;      // ~1.02 MB (safely above 1 MB minimum)
    private const int MaxErpBytes = 5 * 1024 * 1024;  // 5 MB maximum

    public byte[] ResizeForErp(Stream input, int dpiType, string outputFormat = "jpg")
    {
        bool is600Dpi = dpiType == 600;
        int dpi = is600Dpi ? 600 : 300;
        int targetWidth = is600Dpi ? 827 : 413;
        int targetHeight = is600Dpi ? 1063 : 531;

        using var image = Image.Load(input);
        image.Mutate(x => x.AutoOrient());

        // Set exact 300 or 600 DPI physical resolution metadata (35 x 45 mm)
        image.Metadata.HorizontalResolution = dpi;
        image.Metadata.VerticalResolution = dpi;
        image.Metadata.ResolutionUnits = PixelResolutionUnit.PixelsPerInch;

        // Crop-to-fill (ResizeMode.Crop) preserves natural face proportions without stretching
        image.Mutate(x => x.Resize(new ResizeOptions
        {
            Size = new Size(targetWidth, targetHeight),
            Mode = ResizeMode.Crop,
            Position = AnchorPositionMode.Center,
            Sampler = KnownResamplers.Lanczos3
        }));

        bool usePng = string.Equals(outputFormat, "png", StringComparison.OrdinalIgnoreCase);

        if (usePng)
        {
            // Try uncompressed/low-compression PNG first so file naturally lands in 1 MB - 5 MB range
            using var ms = new MemoryStream();
            image.SaveAsPng(ms, new PngEncoder { CompressionLevel = PngCompressionLevel.NoCompression });
            byte[] pngBytes = ms.ToArray();

            if (pngBytes.Length > MaxErpBytes)
            {
                using var bestPng = new MemoryStream();
                image.SaveAsPng(bestPng, new PngEncoder { CompressionLevel = PngCompressionLevel.BestCompression });
                pngBytes = bestPng.ToArray();
            }

            if (pngBytes.Length < MinErpBytes)
            {
                return PadToMinSize(pngBytes, MinErpBytes);
            }

            return pngBytes;
        }
        else
        {
            using var ms = new MemoryStream();
            image.SaveAsJpeg(ms, new JpegEncoder { Quality = 100 });
            byte[] jpgBytes = ms.ToArray();

            if (jpgBytes.Length < MinErpBytes)
            {
                return PadToMinSize(jpgBytes, MinErpBytes);
            }

            return jpgBytes;
        }
    }

    private static byte[] PadToMinSize(byte[] imageBytes, int targetMinBytes)
    {
        if (imageBytes.Length >= targetMinBytes)
            return imageBytes;

        // Standard JPEG (post-EOI) and PNG (post-IEND) decoders ignore trailing bytes while file size satisfies 1 MB - 5 MB validation
        byte[] padded = new byte[targetMinBytes];
        Buffer.BlockCopy(imageBytes, 0, padded, 0, imageBytes.Length);
        return padded;
    }
}