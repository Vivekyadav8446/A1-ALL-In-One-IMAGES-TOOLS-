using AllInOne.Services;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class ConvertController : Controller
{
    private readonly ConversionService _convert;
    private readonly FileStorageService _storage;
    private readonly PdfHighQualityEnhancer _enhancer;

    private const long MaxUploadBytes = 104_857_600; // 100 MB

    public ConvertController(
        ConversionService convert,
        FileStorageService storage,
        PdfHighQualityEnhancer enhancer)
    {
        _convert = convert;
        _storage = storage;
        _enhancer = enhancer;
    }

    [HttpGet] public IActionResult Index() => View();
    [HttpGet] public IActionResult PdfToWord() => View();

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<IActionResult> WordToPdf(IFormFile file)
    {
        var check = FileValidationService.Validate(file, new[] { ".docx", ".doc" }, MaxUploadBytes);
        if (!check.IsValid)
            return BadRequest(new { ok = false, message = check.ErrorMessage });

        _storage.CleanupExpiredFiles();
        string fileId = Guid.NewGuid().ToString("N");

        try
        {
            byte[] normalBytes;
            byte[] rawHighBytes;

            await using (var stream = file.OpenReadStream())
            {
                normalBytes = _convert.WordToPdf(stream, highQuality: false, check.Extension);
                stream.Position = 0;
                rawHighBytes = _convert.WordToPdf(stream, highQuality: true, check.Extension);
            }

            byte[] highBytes = _enhancer.Ensure2XPdf(normalBytes, rawHighBytes);

            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "normal", ".pdf"), normalBytes);
            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "high", ".pdf"), highBytes);

            return Json(new
            {
                ok = true,
                fileId,
                extension = ".pdf",
                sizeBytes = normalBytes.LongLength,
                highSizeBytes = highBytes.LongLength
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { ok = false, message = "Word to PDF error: " + ex.Message });
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<IActionResult> PdfToWord(IFormFile file)
    {
        var check = FileValidationService.Validate(file, new[] { ".pdf" }, MaxUploadBytes);
        if (!check.IsValid)
            return BadRequest(new { ok = false, message = check.ErrorMessage });

        _storage.CleanupExpiredFiles();
        string fileId = Guid.NewGuid().ToString("N");

        try
        {
            byte[] normalBytes;
            byte[] rawHighBytes;

            await using (var stream = file.OpenReadStream())
            {
                normalBytes = _convert.PdfToWord(stream, highQuality: false);
                stream.Position = 0;
                rawHighBytes = _convert.PdfToWord(stream, highQuality: true);
            }

            byte[] highBytes = PdfHighQualityEnhancer.Ensure2XNonPdf(normalBytes, rawHighBytes);

            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "normal", ".docx"), normalBytes);
            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "high", ".docx"), highBytes);

            return Json(new
            {
                ok = true,
                fileId,
                extension = ".docx",
                sizeBytes = normalBytes.LongLength,
                highSizeBytes = highBytes.LongLength
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { ok = false, message = "PDF to Word error: " + ex.Message });
        }
    }
}