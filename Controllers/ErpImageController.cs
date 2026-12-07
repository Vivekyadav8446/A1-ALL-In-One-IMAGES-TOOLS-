using AllInOne.Services;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class ErpImageController : Controller
{
    private readonly ErpImageService _erpService;
    private readonly FileStorageService _storage;

    private static readonly string[] AllowedImageExt = { ".jpg", ".jpeg", ".png", ".webp" };
    private const long MaxUploadBytes = 52_428_800; // 50 MB

    public ErpImageController(ErpImageService erpService, FileStorageService storage)
    {
        _erpService = erpService;
        _storage = storage;
    }

    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<IActionResult> Resize(IFormFile file, int dpiType = 300, string format = "jpg")
    {
        var check = FileValidationService.Validate(file, AllowedImageExt, MaxUploadBytes);
        if (!check.IsValid)
            return BadRequest(new { ok = false, message = check.ErrorMessage });

        _storage.CleanupExpiredFiles();
        string fileId = Guid.NewGuid().ToString("N");
        string cleanFormat = string.Equals(format, "png", StringComparison.OrdinalIgnoreCase) ? "png" : "jpg";
        string outExt = cleanFormat == "png" ? ".png" : ".jpg";
        int selectedDpi = dpiType == 600 ? 600 : 300;

        try
        {
            byte[] normalBytes;
            byte[] highBytes;

            await using (var stream = file.OpenReadStream())
            {
                normalBytes = _erpService.ResizeForErp(stream, selectedDpi, cleanFormat);
                stream.Position = 0;
                highBytes = _erpService.ResizeForErp(stream, 600, cleanFormat);
            }

            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "normal", outExt), normalBytes);
            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "high", outExt), highBytes);

            return Json(new
            {
                ok = true,
                fileId,
                extension = outExt,
                sizeBytes = normalBytes.LongLength,
                highSizeBytes = highBytes.LongLength
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { ok = false, message = "ERP photo formatting failed: " + ex.Message });
        }
    }
}