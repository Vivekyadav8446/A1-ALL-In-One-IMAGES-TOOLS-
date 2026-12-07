using AllInOne.Services;
using AllInOne.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class ImageResizeController : Controller
{
    private readonly ImageResizeService _resizeService;
    private readonly FileStorageService _storage;

    private static readonly string[] AllowedImageExt = { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
    private const long MaxUploadBytes = 52_428_800; // 50 MB

    public ImageResizeController(ImageResizeService resizeService, FileStorageService storage)
    {
        _resizeService = resizeService;
        _storage = storage;
    }

    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<IActionResult> Process(ImageResizeRequest req)
    {
        var check = FileValidationService.Validate(req?.File, AllowedImageExt, MaxUploadBytes);
        if (!check.IsValid)
            return BadRequest(new { ok = false, message = check.ErrorMessage });

        _storage.CleanupExpiredFiles();
        string fileId = Guid.NewGuid().ToString("N");
        string outExt = check.Extension;

        try
        {
            byte[] resizedBytes;
            await using (var stream = req!.File.OpenReadStream())
            {
                if (req.TargetKb.HasValue && req.TargetKb.Value > 0)
                {
                    outExt = ".jpg";
                    resizedBytes = _resizeService.ResizeToTargetKb(stream, outExt, req.TargetKb.Value);
                }
                else
                {
                    resizedBytes = _resizeService.Resize(stream, outExt, req.Width, req.Height, req.KeepAspect);
                }
            }

            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "normal", outExt), resizedBytes);
            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "high", outExt), resizedBytes);

            return Json(new
            {
                ok = true,
                fileId,
                extension = outExt,
                sizeBytes = resizedBytes.LongLength,
                highSizeBytes = resizedBytes.LongLength
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { ok = false, message = "Image resize failed: " + ex.Message });
        }
    }
}