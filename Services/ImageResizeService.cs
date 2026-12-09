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
        if (input is null) throw new ArgumentNullException(nameof(input));
        if (input.CanSeek) input.Position = 0;

        using var image = Image.Load(input);
        int targetW = width ?? image.Width;
        int targetH = height ?? image.Height;

        if (keepAspect)
        {
            if (width.HasValue && !height.HasValue)
                targetH = Math.Max(1, (int)Math.Round(image.Height * (width.Value / (double)image.Width)));
            else if (height.HasValue && !width.HasValue)
                targetW = Math.Max(1, (int)Math.Round(image.Width * (height.Value / (double)image.Height)));
            else if (width.HasValue && height.HasValue)
            {
                double ratio = Math.Min(width.Value / (double)image.Width, height.Value / (double)image.Height);
                targetW = Math.Max(1, (int)Math.Round(image.Width * ratio));
                targetH = Math.Max(1, (int)Math.Round(image.Height * ratio));
            }
        }

        image.Mutate(x => x.Resize(new ResizeOptions
        {
            Size = new Size(Math.Max(1, targetW), Math.Max(1, targetH)),
            Mode = keepAspect ? ResizeMode.Max : ResizeMode.Stretch,
            Sampler = KnownResamplers.Lanczos3
        }));

        using var ms = new MemoryStream();
        WriteByExt(image, ms, NormalizeExt(ext), 92);
        return ms.ToArray();
    }

    public byte[] ResizeToTargetKb(Stream input, string ext, int targetKb)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        if (input.CanSeek) input.Position = 0;

        string normalizedExt = NormalizeExt(ext);
        long targetBytes = Math.Max(5L, (long)targetKb) * 1024L;

        using var image = Image.Load(input);

        byte[] maxQualityBytes = EncodeByFormat(image, normalizedExt, 95);
        if (maxQualityBytes.Length <= targetBytes)
        {
            long deficit = targetBytes - maxQualityBytes.Length;
            if (deficit <= 0)
                return maxQualityBytes;

            double upscale = Math.Min(2.0, Math.Sqrt((double)targetBytes / Math.Max(1, maxQualityBytes.Length)));
            byte[] current = maxQualityBytes;

            if (upscale > 1.05)
            {
                int upW = Math.Max(1, (int)Math.Round(image.Width * upscale));
                int upH = Math.Max(1, (int)Math.Round(image.Height * upscale));
                using var bigImg = image.Clone(x => x.Resize(upW, upH, KnownResamplers.Lanczos3));
                byte[] candidate = EncodeByFormat(bigImg, normalizedExt, 95);
                if (candidate.Length <= targetBytes)
                    current = candidate;
            }

            if (current.Length < targetBytes && current.Length > 0)
            {
                byte[] padded = new byte[targetBytes];
                Buffer.BlockCopy(current, 0, padded, 0, current.Length);
                return padded;
            }

            return current;
        }

        byte[]? bestFit = BinarySearchQuality(image, normalizedExt, targetBytes);
        if (bestFit is not null)
            return bestFit;

        double scale = 0.85;
        byte[] smallestAttempt = maxQualityBytes;

        while (scale >= 0.15)
        {
            int newW = Math.Max(32, (int)Math.Round(image.Width * scale));
            int newH = Math.Max(32, (int)Math.Round(image.Height * scale));
            using var scaledImg = image.Clone(x => x.Resize(newW, newH, KnownResamplers.Lanczos3));

            bestFit = BinarySearchQuality(scaledImg, normalizedExt, targetBytes);
            if (bestFit is not null)
                return bestFit;

            byte[] lowAttempt = EncodeByFormat(scaledImg, normalizedExt, 10);
            if (lowAttempt.Length < smallestAttempt.Length)
                smallestAttempt = lowAttempt;

            scale -= 0.10;
        }

        return smallestAttempt;
    }

    private static byte[]? BinarySearchQuality(Image img, string ext, long targetBytes)
    {
        int low = 10;
        int high = 95;
        byte[]? bestUnderTarget = null;

        while (low <= high)
        {
            int mid = (low + high) / 2;
            byte[] encoded = EncodeByFormat(img, ext, mid);

            if (encoded.Length <= targetBytes)
            {
                bestUnderTarget = encoded;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        return bestUnderTarget;
    }

    private static byte[] EncodeByFormat(Image img, string ext, int quality)
    {
        using var ms = new MemoryStream();
        WriteByExt(img, ms, ext, quality);
        return ms.ToArray();
    }

    private static string NormalizeExt(string? ext)
    {
        string clean = (ext ?? ".jpg").Trim().ToLowerInvariant();
        if (!clean.StartsWith('.')) clean = "." + clean;
        return clean == ".jpeg" ? ".jpg" : clean;
    }

    private static void WriteByExt(Image image, Stream output, string ext, int quality)
    {
        int q = Math.Clamp(quality, 5, 100);
        switch (ext)
        {
            case ".jpg":
                image.SaveAsJpeg(output, new JpegEncoder { Quality = q });
                break;
            case ".png":
                image.SaveAsPng(output, new PngEncoder
                {
                    CompressionLevel = q >= 75 ? PngCompressionLevel.DefaultCompression : PngCompressionLevel.BestCompression
                });
                break;
            case ".webp":
                image.SaveAsWebp(output, new WebpEncoder { Quality = q });
                break;
            case ".gif":
                image.SaveAsGif(output);
                break;
            default:
                image.SaveAsJpeg(output, new JpegEncoder { Quality = q });
                break;
        }
    }
}