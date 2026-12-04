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
            if (width.HasValue && !height.HasValue) targetH = (int)Math.Round(image.Height * (width.Value / (double)image.Width));
            else if (height.HasValue && !width.HasValue) targetW = (int)Math.Round(image.Width * (height.Value / (double)image.Height));
            else if (width.HasValue && height.HasValue)
            {
                double ratio = Math.Min(width.Value / (double)image.Width, height.Value / (double)image.Height);
                targetW = (int)Math.Round(image.Width * ratio);
                targetH = (int)Math.Round(image.Height * ratio);
            }
        }

        image.Mutate(x => x.Resize(targetW, targetH));
        using var ms = new MemoryStream();
        WriteByExt(image, ms, ext);
        return ms.ToArray();
    }

    public byte[] ResizeToTargetKb(Stream input, string ext, int targetKb)
    {
        int targetBytes = Math.Max(5, targetKb) * 1024;
        using var image = Image.Load(input);
        foreach (int q in new[] { 95, 85, 75, 60, 45, 30, 20, 10 })
        {
            using var ms = new MemoryStream();
            image.SaveAsJpeg(ms, new JpegEncoder { Quality = q });
            if (ms.Length <= targetBytes) return ms.ToArray();
        }
        using var fallback = new MemoryStream();
        image.SaveAsJpeg(fallback, new JpegEncoder { Quality = 10 });
        return fallback.ToArray();
    }

    private static void WriteByExt(Image image, Stream output, string ext)
    {
        switch (ext)
        {
            case ".jpg": case ".jpeg": image.SaveAsJpeg(output, new JpegEncoder { Quality = 92 }); break;
            case ".png": image.SaveAsPng(output, new PngEncoder()); break;
            case ".webp": image.SaveAsWebp(output, new WebpEncoder()); break;
            case ".gif": image.SaveAsGif(output); break;
            default: image.SaveAsPng(output); break;
        }
    }
}