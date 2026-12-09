using AllInOne.Services;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class PdfResizeController : Controller
{
    private readonly PdfResizeService _pdfResizeService;
    private readonly IWebHostEnvironment _env;

    public PdfResizeController(PdfResizeService pdfResizeService, IWebHostEnvironment env)
    {
        _pdfResizeService = pdfResizeService;
        _env = env;
    }

    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(52_428_800)]
    public async Task<IActionResult> Resize(
        IFormFile? File,
        int? TargetKb = null,
        int? ScalePercent = null)
    {
        if (File is null || File.Length == 0)
            return BadRequest(new { ok = false, success = false, error = "Please select a valid PDF file." });

        if (!string.Equals(Path.GetExtension(File.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { ok = false, success = false, error = "Only .pdf files are supported." });

        try
        {
            byte[] inputBytes;
            using (var ms = new MemoryStream())
            {
                await File.CopyToAsync(ms);
                inputBytes = ms.ToArray();
            }

            byte[] outputBytes;
            using (var stream = new MemoryStream(inputBytes))
            {
                if (TargetKb.HasValue)
                {
                    int clampedKb = Math.Clamp(TargetKb.Value, 10, 50_000);
                    outputBytes = _pdfResizeService.ResizeToTargetKb(stream, clampedKb, padIfSmaller: true);
                }
                else
                {
                    int pct = Math.Clamp(ScalePercent ?? 100, 10, 200);
                    outputBytes = _pdfResizeService.ResizeByPercent(stream, pct);
                }
            }

            string fileId = await SaveOutputAsync(outputBytes, ".pdf");
            string baseName = Path.GetFileNameWithoutExtension(File.FileName);
            string downloadName = $"{baseName}_compressed.pdf";

            return Ok(new
            {
                ok = true,
                success = true,
                fileId,
                extension = ".pdf",
                ext = ".pdf",
                fileName = downloadName,
                originalSize = inputBytes.Length,
                sizeBytes = outputBytes.Length,
                outputSize = outputBytes.Length,
                highSizeBytes = outputBytes.Length,
                downloadUrl = Url.Action("Download", "Download", new { fileId, quality = "normal", name = downloadName })
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new { ok = false, success = false, error = ex.Message });
        }
    }

    private async Task<string> SaveOutputAsync(byte[] bytes, string ext)
    {
        string convertedDir = Path.Combine(_env.ContentRootPath, "App_Data", "converted");
        Directory.CreateDirectory(convertedDir);

        string fileId = Guid.NewGuid().ToString("N");
        await System.IO.File.WriteAllBytesAsync(Path.Combine(convertedDir, $"{fileId}_normal{ext}"), bytes);
        await System.IO.File.WriteAllBytesAsync(Path.Combine(convertedDir, $"{fileId}_high{ext}"), bytes);
        return fileId;
    }
}