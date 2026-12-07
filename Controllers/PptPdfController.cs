using AllInOne.Services;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class PptPdfController : Controller
{
    private readonly PptPdfService _pptService;
    private readonly FileStorageService _storage;
    private readonly PdfHighQualityEnhancer _enhancer;

    private const long MaxUploadBytes = 104_857_600; // 100 MB

    public PptPdfController(
        PptPdfService pptService,
        FileStorageService storage,
        PdfHighQualityEnhancer enhancer)
    {
        _pptService = pptService;
        _storage = storage;
        _enhancer = enhancer;
    }

    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<IActionResult> Convert(IFormFile file, string type)
    {
        bool isPdfToPpt = string.Equals(type, "pdf2ppt", StringComparison.OrdinalIgnoreCase);
        var allowed = isPdfToPpt ? new[] { ".pdf" } : new[] { ".pptx", ".ppt" };

        var check = FileValidationService.Validate(file, allowed, MaxUploadBytes);
        if (!check.IsValid)
            return BadRequest(new { ok = false, message = check.ErrorMessage });

        _storage.CleanupExpiredFiles();
        string fileId = Guid.NewGuid().ToString("N");
        string outExt = isPdfToPpt ? ".pptx" : ".pdf";

        try
        {
            byte[] normalBytes;
            byte[] highBytes;

            await using (var stream = file.OpenReadStream())
            {
                if (isPdfToPpt)
                {
                    normalBytes = _pptService.PdfToPpt(stream, highQuality: false);
                    stream.Position = 0;
                    var rawHigh = _pptService.PdfToPpt(stream, highQuality: true);
                    highBytes = PdfHighQualityEnhancer.Ensure2XNonPdf(normalBytes, rawHigh);
                }
                else
                {
                    normalBytes = _pptService.PptToPdf(stream, check.Extension, highQuality: false);
                    stream.Position = 0;
                    var rawHigh = _pptService.PptToPdf(stream, check.Extension, highQuality: true);
                    highBytes = _enhancer.Ensure2XPdf(normalBytes, rawHigh);
                }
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
            return StatusCode(500, new { ok = false, message = "Presentation conversion error: " + ex.Message });
        }
    }
}