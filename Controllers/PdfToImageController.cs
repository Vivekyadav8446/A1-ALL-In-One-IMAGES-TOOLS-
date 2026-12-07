using System.IO.Compression;
using AllInOne.Services;
using AllInOne.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class PdfToImageController : Controller
{
    private readonly PdfToImageService _pdfToImageService;
    private readonly FileStorageService _storage;

    private static readonly string[] AllowedPdfExt = { ".pdf" };
    private const long MaxUploadBytes = 104_857_600; // 100 MB

    public PdfToImageController(PdfToImageService pdfToImageService, FileStorageService storage)
    {
        _pdfToImageService = pdfToImageService;
        _storage = storage;
    }

    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<IActionResult> Process(PdfToImageRequest req)
    {
        var check = FileValidationService.Validate(req?.File, AllowedPdfExt, MaxUploadBytes);
        if (!check.IsValid)
            return BadRequest(new { ok = false, message = check.ErrorMessage });

        _storage.CleanupExpiredFiles();
        string fileId = Guid.NewGuid().ToString("N");

        try
        {
            List<byte[]> images;
            await using (var stream = req!.File.OpenReadStream())
            {
                images = _pdfToImageService.ConvertPdfToImages(stream);
            }

            if (images.Count == 0)
                return BadRequest(new { ok = false, message = "No pages could be extracted from the uploaded PDF." });

            var imageUrls = new List<string>();
            for (int i = 0; i < images.Count; i++)
            {
                var imgFileName = $"{fileId}_page_{i + 1}.jpg";
                var imgPath = Path.Combine(_storage.ConvertedDir, imgFileName);

                await System.IO.File.WriteAllBytesAsync(imgPath, images[i]);
                imageUrls.Add($"/Download/PdfImage?fileId={fileId}&page={i + 1}");
            }

            return Json(new
            {
                ok = true,
                fileId,
                pageCount = images.Count,
                images = imageUrls
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { ok = false, message = "PDF to Image conversion failed: " + ex.Message });
        }
    }

    [HttpGet]
    public IActionResult DownloadZip(string fileId, int pageCount)
    {
        if (string.IsNullOrWhiteSpace(fileId) || pageCount <= 0)
            return BadRequest("Invalid download parameters.");

        var folderPath = _storage.ConvertedDir;
        var zipName = $"PDF_Images_{fileId[..Math.Min(6, fileId.Length)]}.zip";
        var zipPath = Path.Combine(folderPath, zipName);

        if (System.IO.File.Exists(zipPath))
            System.IO.File.Delete(zipPath);

        int addedCount = 0;
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            for (int i = 1; i <= pageCount; i++)
            {
                var imgPath = Path.Combine(folderPath, $"{fileId}_page_{i}.jpg");
                if (System.IO.File.Exists(imgPath))
                {
                    zip.CreateEntryFromFile(imgPath, $"Page_{i}.jpg");
                    addedCount++;
                }
            }
        }

        if (addedCount == 0)
            return NotFound("Converted images expired. Please convert the PDF again.");

        return PhysicalFile(zipPath, "application/zip", zipName);
    }
}