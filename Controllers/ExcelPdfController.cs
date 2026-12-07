using AllInOne.Services;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class ExcelPdfController : Controller
{
    private readonly ExcelPdfService _excelService;
    private readonly FileStorageService _storage;
    private readonly PdfHighQualityEnhancer _enhancer;

    private const long MaxUploadBytes = 104_857_600; // 100 MB

    public ExcelPdfController(
        ExcelPdfService excelService,
        FileStorageService storage,
        PdfHighQualityEnhancer enhancer)
    {
        _excelService = excelService;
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
        bool isPdfToExcel = string.Equals(type, "pdf2excel", StringComparison.OrdinalIgnoreCase);
        var allowed = isPdfToExcel ? new[] { ".pdf" } : new[] { ".xlsx", ".xls" };

        var check = FileValidationService.Validate(file, allowed, MaxUploadBytes);
        if (!check.IsValid)
            return BadRequest(new { ok = false, message = check.ErrorMessage });

        _storage.CleanupExpiredFiles();
        string fileId = Guid.NewGuid().ToString("N");
        string ext = isPdfToExcel ? ".xlsx" : ".pdf";

        try
        {
            byte[] normalBytes;
            byte[] highBytes;

            await using (var stream = file.OpenReadStream())
            {
                if (isPdfToExcel)
                {
                    normalBytes = _excelService.PdfToExcel(stream);
                    highBytes = PdfHighQualityEnhancer.Ensure2XNonPdf(normalBytes, normalBytes);
                }
                else
                {
                    normalBytes = _excelService.ExcelToPdf(stream, check.Extension, highQuality: false);
                    stream.Position = 0;
                    var rawHigh = _excelService.ExcelToPdf(stream, check.Extension, highQuality: true);
                    highBytes = _enhancer.Ensure2XPdf(normalBytes, rawHigh);
                }
            }

            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "normal", ext), normalBytes);
            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "high", ext), highBytes);

            return Json(new
            {
                ok = true,
                fileId,
                extension = ext,
                sizeBytes = normalBytes.LongLength,
                highSizeBytes = highBytes.LongLength
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { ok = false, message = "Excel conversion error: " + ex.Message });
        }
    }
}