using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Metadata;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.Processing;

namespace AllInOne.Services;

public class ErpImageService
{
    public byte[] ResizeForErp(Stream input, string dpiType)
    {
        int targetWidth, targetHeight, dpi;

        if (dpiType == "600")
        {
            targetWidth = 827;
            targetHeight = 1063;
            dpi = 600;
        }
        else // Default to 300
        {
            targetWidth = 413;
            targetHeight = 531;
            dpi = 300;
        }

        using var image = Image.Load(input);

        // 1. Resize and Crop to exact aspect ratio
        image.Mutate(x => x.Resize(new ResizeOptions
        {
            Size = new Size(targetWidth, targetHeight),
            Mode = ResizeMode.Crop, // Prevents stretching
            Position = AnchorPositionMode.Center
        }));

        // 2. Inject DPI Metadata (Safest Method)
        image.Metadata.HorizontalResolution = dpi;
        image.Metadata.VerticalResolution = dpi;

        // This is the built-in, strongly-typed way to set the unit
        image.Metadata.ResolutionUnits = PixelResolutionUnit.PixelsPerInch;

        // 3. Save as high-quality JPEG
        using var ms = new MemoryStream();
        image.SaveAsJpeg(ms, new JpegEncoder { Quality = 95 });

        return ms.ToArray();
    }
}