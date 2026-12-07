using AllInOne.Services;
using Microsoft.AspNetCore.Mvc;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace AllInOne.Controllers;

public class BgRemoveController : Controller
{
    private readonly BgRemoveService _bgService;
    private readonly FileStorageService _storage;

    private static readonly string[] AllowedImageExt = { ".jpg", ".jpeg", ".png", ".webp" };
    private const long MaxUploadBytes = 52_428_800; // 50 MB

    public BgRemoveController(BgRemoveService bgService, FileStorageService storage)
    {
        _bgService = bgService;
        _storage = storage;
    }

    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<IActionResult> Process(IFormFile file, CancellationToken ct)
    {
        var check = FileValidationService.Validate(file, AllowedImageExt, MaxUploadBytes);
        if (!check.IsValid)
            return BadRequest(new { ok = false, message = check.ErrorMessage });

        _storage.CleanupExpiredFiles();
        string fileId = Guid.NewGuid().ToString("N");
        const string outExt = ".png";

        try
        {
            await using var stream = file.OpenReadStream();
            var (normalBytes, highBytes) = await _bgService.RemoveBackgroundBothAsync(stream, ct);

            highBytes = PdfHighQualityEnhancer.Ensure2XNonPdf(normalBytes, highBytes);

            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "normal", outExt), normalBytes, ct);
            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "high", outExt), highBytes, ct);

            return Json(new
            {
                ok = true,
                fileId,
                extension = outExt,
                previewUrl = $"/BgRemove/Preview?fileId={fileId}",
                sizeBytes = normalBytes.LongLength,
                highSizeBytes = highBytes.LongLength
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { ok = false, message = ex.Message });
        }
    }

    [HttpGet]
    public IActionResult Preview(string fileId)
    {
        if (string.IsNullOrWhiteSpace(fileId))
            return BadRequest();

        var path = _storage.BuildOutputPath(fileId, "normal", ".png");
        if (!System.IO.File.Exists(path))
            return NotFound();

        return PhysicalFile(path, "image/png");
    }

    [HttpGet]
    public IActionResult DownloadColored(string fileId, string color = "FFFFFF", string quality = "normal")
    {
        if (string.IsNullOrWhiteSpace(fileId))
            return BadRequest();

        string tier = (quality == "high" && User?.Identity?.IsAuthenticated == true) ? "high" : "normal";
        var path = _storage.BuildOutputPath(fileId, tier, ".png");
        if (!System.IO.File.Exists(path))
            return NotFound("File expired. Please upload the image again.");

        string cleanHex = (color ?? "FFFFFF").Trim().TrimStart('#');
        Rgba32 bgColor = new Rgba32(255, 255, 255, 255);
        if (cleanHex.Length == 6 &&
            byte.TryParse(cleanHex[..2], System.Globalization.NumberStyles.HexNumber, null, out byte r) &&
            byte.TryParse(cleanHex[2..4], System.Globalization.NumberStyles.HexNumber, null, out byte g) &&
            byte.TryParse(cleanHex[4..6], System.Globalization.NumberStyles.HexNumber, null, out byte b))
        {
            bgColor = new Rgba32(r, g, b, 255);
        }

        using var fg = Image.Load<Rgba32>(path);
        using var canvas = new Image<Rgba32>(fg.Width, fg.Height, bgColor);
        canvas.Mutate(ctx => ctx.DrawImage(fg, new Point(0, 0), 1f));

        using var outMs = new MemoryStream();
        canvas.SaveAsPng(outMs, new PngEncoder { ColorType = PngColorType.Rgb });
        return File(outMs.ToArray(), "image/png", $"bg_color_{cleanHex}_{fileId[..6]}.png");
    }
}