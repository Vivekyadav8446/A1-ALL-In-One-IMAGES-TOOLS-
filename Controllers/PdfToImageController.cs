using AllInOne.Services;
using AllInOne.ViewModels;
using Microsoft.AspNetCore.Mvc;
using System.IO.Compression;

namespace AllInOne.Controllers;

public class PdfToImageController : Controller
{
    private readonly PdfToImageService _pdfToImageService;
    private readonly FileStorageService _storage;

    public PdfToImageController(PdfToImageService pdfToImageService, FileStorageService storage)
    {
        _pdfToImageService = pdfToImageService;
        _storage = storage;
    }

    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Process(PdfToImageRequest req)
    {
        if (req.File == null || req.File.Length == 0)
            return BadRequest(new { ok = false, message = "No file uploaded." });

        if (Path.GetExtension(req.File.FileName).ToLowerInvariant() != ".pdf")
            return BadRequest(new { ok = false, message = "Please upload a PDF file." });

        var inputPath = await _storage.SaveUploadAsync(req.File);
        var fileId = Path.GetFileNameWithoutExtension(inputPath);

        try
        {
            List<byte[]> images;
            await using (var fs = new FileStream(inputPath, FileMode.Open))
                images = _pdfToImageService.ConvertPdfToImages(fs);

            // Save images to App_Data/converted for downloading later
            var imageUrls = new List<string>();
            for (int i = 0; i < images.Count; i++)
            {
                var imgFileName = $"{fileId}_page_{i + 1}.jpg";
                var imgPath = Path.Combine(_storage.ConvertedDir, imgFileName);

                await System.IO.File.WriteAllBytesAsync(imgPath, images[i]);

                // Add to list for the frontend UI
                imageUrls.Add($"/Download/PdfImage?fileId={fileId}&page={i + 1}");
            }

            return Json(new
            {
                ok = true,
                fileId = fileId,
                pageCount = images.Count,
                images = imageUrls
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { ok = false, message = "Conversion failed: " + ex.Message });
        }
    }

    [HttpGet]
    public IActionResult DownloadZip(string fileId, int pageCount)
    {
        var folderPath = _storage.ConvertedDir;
        var zipName = $"PDF_Images_{fileId.Substring(0, 6)}.zip";
        var zipPath = Path.Combine(folderPath, zipName);

        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            for (int i = 1; i <= pageCount; i++)
            {
                var imgPath = Path.Combine(folderPath, $"{fileId}_page_{i}.jpg");
                if (System.IO.File.Exists(imgPath))
                {
                    zip.CreateEntryFromFile(imgPath, $"Page_{i}.jpg");
                }
            }
        }

        return PhysicalFile(zipPath, "application/zip", zipName);
    }
}