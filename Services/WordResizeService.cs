using System.IO.Compression;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;

namespace AllInOne.Services;

public class WordResizeService
{
    private readonly LibreOfficeRunner? _lo;

    public WordResizeService(LibreOfficeRunner? lo = null)
    {
        _lo = lo;
    }

    public byte[] ResizeToTargetKb(Stream input, int targetKb)
    {
        int targetBytes = Math.Max(10, targetKb) * 1024;
        byte[] original;
        using (var mem = new MemoryStream())
        {
            input.CopyTo(mem);
            original = mem.ToArray();
        }

        if (IsLegacyDoc(original) && _lo != null)
        {
            using var docStream = new MemoryStream(original);
            original = _lo.ConvertFile(docStream, ".doc", "docx");
        }

        // If original is smaller than requested target size (e.g., 200 KB -> 1 MB), pad archive cleanly
        if (original.Length <= targetBytes)
        {
            return PadDocxToExactSize(original, targetBytes);
        }

        // Pass 1: Binary search JPEG quality at 100% dimensions
        int low = 15, high = 95;
        byte[] best = original;

        while (low <= high)
        {
            int mid = (low + high) / 2;
            byte[] candidate = CompressDocxImages(original, mid, scale: 1.0);
            if (candidate.Length <= targetBytes)
            {
                best = candidate;
                low = mid + 1;
            }
            else
            {
                if (candidate.Length < best.Length) best = candidate;
                high = mid - 1;
            }
        }

        if (best.Length <= targetBytes)
            return best;

        // Pass 2: Progressively downscale large images with Lanczos3
        var downscaleSteps = new (int quality, double scale)[]
        {
            (60, 0.80),
            (50, 0.65),
            (40, 0.50),
            (30, 0.35),
            (20, 0.25),
            (12, 0.18)
        };

        foreach (var (quality, scale) in downscaleSteps)
        {
            byte[] candidate = CompressDocxImages(original, quality, scale);
            if (candidate.Length < best.Length)
                best = candidate;

            if (best.Length <= targetBytes)
                return best;
        }

        return best;
    }

    private static byte[] PadDocxToExactSize(byte[] docxBytes, int targetBytes)
    {
        int deficit = targetBytes - docxBytes.Length;
        if (deficit <= 128) return docxBytes;

        using var srcStream = new MemoryStream(docxBytes);
        using var outStream = new MemoryStream();

        using (var srcZip = new ZipArchive(srcStream, ZipArchiveMode.Read, leaveOpen: true))
        using (var dstZip = new ZipArchive(outStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in srcZip.Entries)
            {
                var dstEntry = dstZip.CreateEntry(entry.FullName, CompressionLevel.Optimal);
                using var entryIn = entry.Open();
                using var entryOut = dstEntry.Open();
                entryIn.CopyTo(entryOut);
            }

            // Store an unreferenced binary padding entry with NoCompression so archive expands to exact target size
            var padEntry = dstZip.CreateEntry("docProps/padding.bin", CompressionLevel.NoCompression);
            using var padOut = padEntry.Open();
            byte[] zeros = new byte[Math.Max(0, deficit - 96)];
            padOut.Write(zeros, 0, zeros.Length);
        }

        return outStream.ToArray();
    }

    private static byte[] CompressDocxImages(byte[] originalDocx, int jpegQuality, double scale)
    {
        using var srcStream = new MemoryStream(originalDocx);
        using var outStream = new MemoryStream();

        using (var srcZip = new ZipArchive(srcStream, ZipArchiveMode.Read, leaveOpen: true))
        using (var dstZip = new ZipArchive(outStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in srcZip.Entries)
            {
                var dstEntry = dstZip.CreateEntry(entry.FullName, CompressionLevel.Optimal);
                using var entryIn = entry.Open();
                using var entryOut = dstEntry.Open();

                bool isEmbeddedImage =
                    entry.FullName.StartsWith("word/media/", StringComparison.OrdinalIgnoreCase) &&
                    (entry.FullName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                     entry.FullName.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                     entry.FullName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                     entry.FullName.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase) ||
                     entry.FullName.EndsWith(".webp", StringComparison.OrdinalIgnoreCase));

                if (isEmbeddedImage)
                {
                    try
                    {
                        using var imgMem = new MemoryStream();
                        entryIn.CopyTo(imgMem);
                        byte[] rawImgBytes = imgMem.ToArray();

                        using var image = Image.Load(rawImgBytes);

                        if (scale < 1.0 && image.Width > 100 && image.Height > 100)
                        {
                            int newW = Math.Max(64, (int)Math.Round(image.Width * scale));
                            int newH = Math.Max(64, (int)Math.Round(image.Height * scale));
                            image.Mutate(x => x.Resize(newW, newH, KnownResamplers.Lanczos3));
                        }

                        using var reencoded = new MemoryStream();
                        image.SaveAsJpeg(reencoded, new JpegEncoder { Quality = jpegQuality });

                        if (reencoded.Length < rawImgBytes.Length)
                        {
                            reencoded.Position = 0;
                            reencoded.CopyTo(entryOut);
                        }
                        else
                        {
                            entryOut.Write(rawImgBytes, 0, rawImgBytes.Length);
                        }
                        continue;
                    }
                    catch { }
                }

                entryIn.CopyTo(entryOut);
            }
        }

        return outStream.ToArray();
    }

    private static bool IsLegacyDoc(byte[] data)
    {
        return data.Length >= 4 &&
               data[0] == 0xD0 &&
               data[1] == 0xCF &&
               data[2] == 0x11 &&
               data[3] == 0xE0;
    }
}