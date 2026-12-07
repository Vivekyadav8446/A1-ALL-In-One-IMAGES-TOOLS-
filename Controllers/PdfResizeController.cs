using AllInOne.Services;
using AllInOne.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class PdfResizeController : Controller
{
    private readonly PdfResizeService _pdfResizeService;
    private readonly FileStorageService _storage;

    private static readonly string[] AllowedPdfExt = { ".pdf" };
    private const long MaxUploadBytes = 104_857_600; // 100 MB

    public PdfResizeController(PdfResizeService pdfResizeService, FileStorageService storage)
    {
        _pdfResizeService = pdfResizeService;
        _storage = storage;
    }

    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<IActionResult> Process(PdfResizeRequest req)
    {
        var check = FileValidationService.Validate(req?.File, AllowedPdfExt, MaxUploadBytes);
        if (!check.IsValid)
            return BadRequest(new { ok = false, message = check.ErrorMessage });

        _storage.CleanupExpiredFiles();
        string fileId = Guid.NewGuid().ToString("N");
        const string outExt = ".pdf";

        try
        {
            byte[] resizedBytes;
            await using (var stream = req!.File.OpenReadStream())
            {
                if (req.TargetKb.HasValue && req.TargetKb.Value > 0)
                {
                    resizedBytes = _pdfResizeService.ResizeToTargetKb(stream, req.TargetKb.Value);
                }
                else
                {
                    resizedBytes = _pdfResizeService.ResizeByPercent(stream, req.ScalePercent ?? 100);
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
            return StatusCode(500, new { ok = false, message = "PDF resize failed: " + ex.Message });
        }
    }
}