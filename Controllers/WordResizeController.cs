using AllInOne.Services;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class WordResizeController : Controller
{
    private readonly WordResizeService _wordResizeService;
    private readonly IWebHostEnvironment _env;

    public WordResizeController(WordResizeService wordResizeService, IWebHostEnvironment env)
    {
        _wordResizeService = wordResizeService;
        _env = env;
    }

    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(52_428_800)]
    public async Task<IActionResult> Resize(
        IFormFile? File,
        int? TargetKb = null)
    {
        if (File is null || File.Length == 0)
            return BadRequest(new { success = false, error = "Please select a valid Word document." });

        string ext = Path.GetExtension(File.FileName).ToLowerInvariant();
        if (ext is not (".docx" or ".doc"))
            return BadRequest(new { success = false, error = "Please upload a valid .doc or .docx file." });

        try
        {
            byte[] inputBytes;
            using (var ms = new MemoryStream())
            {
                await File.CopyToAsync(ms);
                inputBytes = ms.ToArray();
            }

            int clampedKb = Math.Clamp(TargetKb ?? 170, 10, 50_000);
            byte[] outputBytes;
            using (var stream = new MemoryStream(inputBytes))
            {
                outputBytes = _wordResizeService.ResizeToTargetKb(stream, clampedKb);
            }

            string fileId = await SaveOutputAsync(outputBytes, ".docx");
            string baseName = Path.GetFileNameWithoutExtension(File.FileName);
            string downloadName = $"{baseName}_compressed.docx";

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