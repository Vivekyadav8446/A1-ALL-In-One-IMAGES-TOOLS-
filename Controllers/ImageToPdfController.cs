using AllInOne.Services;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class ImageToPdfController : Controller
{
    private readonly ImageToPdfService _service;
    private readonly FileStorageService _storage;
    private readonly PdfHighQualityEnhancer _enhancer;

    private static readonly string[] AllowedImageExt = { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
    private const long MaxUploadBytes = 104_857_600; // 100 MB

    public ImageToPdfController(
        ImageToPdfService service,
        FileStorageService storage,
        PdfHighQualityEnhancer enhancer)
    {
        _service = service;
        _storage = storage;
        _enhancer = enhancer;
    }

    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<IActionResult> Convert(List<IFormFile> files, string pageSize = "normal")
    {
        if (files == null || files.Count == 0)
            return BadRequest(new { ok = false, message = "No files uploaded. Please select at least one image." });

        long totalBytes = 0;
        foreach (var file in files)
        {
            var check = FileValidationService.Validate(file, AllowedImageExt, MaxUploadBytes);
            if (!check.IsValid)
                return BadRequest(new { ok = false, message = check.ErrorMessage });

            totalBytes += file.Length;
            if (totalBytes > MaxUploadBytes)
                return BadRequest(new { ok = false, message = "Total upload size exceeds the 100 MB limit." });
        }

        _storage.CleanupExpiredFiles();
        var streams = new List<Stream>();
        string fileId = Guid.NewGuid().ToString("N");

        try
        {
            foreach (var file in files)
            {
                var stream = new MemoryStream();
                await file.CopyToAsync(stream);
                stream.Position = 0;
                streams.Add(stream);
            }

            byte[] normalBytes = _service.ConvertImagesToPdf(streams, pageSize, highQuality: false);
            if (normalBytes.Length == 0)
                return BadRequest(new { ok = false, message = "Unable to decode the selected image(s)." });

            foreach (var s in streams)
                s.Position = 0;

            byte[] rawHighBytes = _service.ConvertImagesToPdf(streams, pageSize, highQuality: true);
            byte[] highBytes = _enhancer.Ensure2XPdf(normalBytes, rawHighBytes);

            const string ext = ".pdf";
            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "normal", ext), normalBytes);
            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "high", ext), highBytes);

            return Json(new
            {
                ok = true,
                fileId,
                extension = ext,
                pageCount = streams.Count,
                sizeBytes = normalBytes.LongLength,
                highSizeBytes = highBytes.LongLength
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { ok = false, message = "Image to PDF conversion failed: " + ex.Message });
        }
        finally
        {
            foreach (var s in streams)
                await s.DisposeAsync();
        }
    }
}