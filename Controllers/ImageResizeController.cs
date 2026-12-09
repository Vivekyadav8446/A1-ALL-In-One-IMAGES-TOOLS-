using AllInOne.Services;
using Microsoft.AspNetCore.Mvc;
using SixLabors.ImageSharp;

namespace AllInOne.Controllers;

public class ImageResizeController : Controller
{
    private readonly ImageResizeService _imageResizeService;
    private readonly IWebHostEnvironment _env;

    public ImageResizeController(ImageResizeService imageResizeService, IWebHostEnvironment env)
    {
        _imageResizeService = imageResizeService;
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
        int? Width = null,
        int? Height = null,
        bool KeepAspect = true)
    {
        if (File is null || File.Length == 0)
            return BadRequest(new { success = false, error = "Please select a valid image file." });

        string ext = Path.GetExtension(File.FileName).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(ext)) ext = ".jpg";
        if (ext == ".jpeg") ext = ".jpg";

        try
        {
            byte[] inputBytes;
            using (var ms = new MemoryStream())
            {
                await File.CopyToAsync(ms);
                inputBytes = ms.ToArray();
            }

            byte[] outputBytes;
            if (TargetKb.HasValue)
            {
                int clampedKb = Math.Clamp(TargetKb.Value, 5, 50_000);
                using var stream = new MemoryStream(inputBytes);
                outputBytes = _imageResizeService.ResizeToTargetKb(stream, ext, clampedKb);
            }
            else
            {
                using var stream = new MemoryStream(inputBytes);
                outputBytes = _imageResizeService.Resize(stream, ext, Width, Height, KeepAspect);
            }

            string fileId = await SaveOutputAsync(outputBytes, ext);
            string baseName = Path.GetFileNameWithoutExtension(File.FileName);
            string downloadName = $"{baseName}_resized{ext}";

            return Ok(new
            {
                success = true,
                fileId,
                fileName = downloadName,
                originalSize = inputBytes.Length,
                outputSize = outputBytes.Length,
                normalSize = outputBytes.Length,
                highSize = outputBytes.Length,
                downloadUrl = Url.Action("Download", "Download", new { fileId, quality = "normal", name = downloadName })
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, error = ex.Message });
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