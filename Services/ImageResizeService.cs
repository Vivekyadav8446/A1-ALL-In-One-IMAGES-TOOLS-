using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace AllInOne.Services;

public class ImageResizeService
{
    public byte[] Resize(Stream input, string ext, int? width, int? height, bool keepAspect)
    {
        using var image = Image.Load(input);
        int targetW = width ?? image.Width;
        int targetH = height ?? image.Height;

        if (keepAspect)
        {
            if (width.HasValue && !height.HasValue)
                targetH = (int)Math.Round(image.Height * (width.Value / (double)image.Width));
            else if (height.HasValue && !width.HasValue)
                targetW = (int)Math.Round(image.Width * (height.Value / (double)image.Height));
            else if (width.HasValue && height.HasValue)
            {
                double ratio = Math.Min(width.Value / (double)image.Width, height.Value / (double)image.Height);
                targetW = (int)Math.Round(image.Width * ratio);
                targetH = (int)Math.Round(image.Height * ratio);
            }
        }

        image.Mutate(x => x.Resize(new ResizeOptions
        {
            Size = new Size(Math.Max(1, targetW), Math.Max(1, targetH)),
            Mode = ResizeMode.Stretch,
            Sampler = KnownResamplers.Lanczos3
        }));

        using var ms = new MemoryStream();
        WriteByExt(image, ms, ext.ToLowerInvariant());
        return ms.ToArray();
    }

    public byte[] ResizeToTargetKb(Stream input, string ext, int targetKb)
    {
        int targetBytes = Math.Max(5, targetKb) * 1024;
        using var image = Image.Load(input);

        // Case 1: Check maximum quality at original resolution
        byte[] maxQualityBytes = EncodeJpeg(image, 100);
        if (maxQualityBytes.Length <= targetBytes)
        {
            // User requested a larger file size (e.g., 1 MB from a 250 KB photo)
            // Upscale resolution smoothly up to 2.5x to utilize quality, then pad trailing JPEG bytes if needed
            double upscale = Math.Min(2.5, Math.Sqrt((double)targetBytes / Math.Max(1, maxQualityBytes.Length)));
            byte[] upscaled = maxQualityBytes;

            if (upscale > 1.05)
            {
                int upW = (int)Math.Round(image.Width * upscale);
                int upH = (int)Math.Round(image.Height * upscale);
                using var bigImg = image.Clone(x => x.Resize(upW, upH, KnownResamplers.Lanczos3));
                byte[] candidate = EncodeJpeg(bigImg, 100);
                if (candidate.Length <= targetBytes)
                    upscaled = candidate;
            }

            if (upscaled.Length < targetBytes)
            {
                // Standard JPEG decoders ignore trailing bytes after EOI marker (0xFF 0xD9)
                byte[] padded = new byte[targetBytes];
                Buffer.BlockCopy(upscaled, 0, padded, 0, upscaled.Length);
                return padded;
            }

            return upscaled;
        }

        // Case 2: Shrink down to targetBytes using binary search on JPEG quality (10..100)
        byte[]? bestFit = BinarySearchJpegQuality(image, targetBytes);
        if (bestFit != null)
            return bestFit;

        // Case 3: If quality=10 at full dimensions is still larger than targetBytes, scale down progressively
        double scale = 0.85;
        while (scale >= 0.15)
        {
            int newW = Math.Max(32, (int)Math.Round(image.Width * scale));
            int newH = Math.Max(32, (int)Math.Round(image.Height * scale));
            using var scaledImg = image.Clone(x => x.Resize(newW, newH, KnownResamplers.Lanczos3));

            bestFit = BinarySearchJpegQuality(scaledImg, targetBytes);
            if (bestFit != null)
                return bestFit;

            scale -= 0.12;
        }

        // Minimum possible fallback
        using var tiny = image.Clone(x => x.Resize(Math.Max(32, image.Width / 8), Math.Max(32, image.Height / 8), KnownResamplers.Lanczos3));
        return EncodeJpeg(tiny, 10);
    }

    private static byte[]? BinarySearchJpegQuality(Image img, int targetBytes)
    {
        int low = 10;
        int high = 100;
        byte[]? bestUnderTarget = null;

        while (low <= high)
        {
            int mid = (low + high) / 2;
            byte[] encoded = EncodeJpeg(img, mid);

            if (encoded.Length <= targetBytes)
            {
                bestUnderTarget = encoded;
                low = mid + 1; // Try higher quality to get as close to targetBytes as possible
            }
            else
            {
                high = mid - 1;
            }
        }

        return bestUnderTarget;
    }

    private static byte[] EncodeJpeg(Image img, int quality)
    {
        using var ms = new MemoryStream();
        img.SaveAsJpeg(ms, new JpegEncoder { Quality = Math.Clamp(quality, 1, 100) });
        return ms.ToArray();
    }

    private static void WriteByExt(Image image, Stream output, string ext)
    {
        switch (ext)
        {
            case ".jpg":
            case ".jpeg":
                image.SaveAsJpeg(output, new JpegEncoder { Quality = 95 });
                break;
            case ".png":
                image.SaveAsPng(output, new PngEncoder());
                break;
            case ".webp":
                image.SaveAsWebp(output, new WebpEncoder { Quality = 92 });
                break;
            case ".gif":
                image.SaveAsGif(output);
                break;
            default:
                image.SaveAsPng(output);
                break;
        }
    }
}