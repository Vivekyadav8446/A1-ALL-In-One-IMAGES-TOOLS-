using AllInOne.Services;
using AllInOne.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class WordResizeController : Controller
{
    private readonly WordResizeService _word;
    private readonly FileStorageService _storage;

    public WordResizeController(WordResizeService word, FileStorageService storage)
    {
        _word = word; _storage = storage;
    }

    [HttpGet] public IActionResult Index() => View();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Resize(WordResizeRequest req)
    {
        if (req.File == null || req.File.Length == 0)
            return BadRequest(new { ok = false, message = "No file uploaded." });

        if (req.File.Length > 50L * 1024 * 1024)
            return BadRequest(new { ok = false, message = "Max upload size is 50 MB." });

        var ext = Path.GetExtension(req.File.FileName).ToLowerInvariant();
        if (ext != ".doc" && ext != ".docx")
            return BadRequest(new { ok = false, message = "Please upload a .doc or .docx file." });

        if (req.TargetKb < 10 || req.TargetKb > 50000)
            return BadRequest(new { ok = false, message = "Target KB must be between 10 and 50000." });

        var inputPath = await _storage.SaveUploadAsync(req.File);
        var fileId = Path.GetFileNameWithoutExtension(inputPath);
        const string outExt = ".docx";

        try
        {
            byte[] result;
            await using (var fs = new FileStream(inputPath, FileMode.Open))
                result = _word.ResizeToTargetKb(fs, req.TargetKb);

            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "normal", outExt), result);
            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "high", outExt), result);

            return Json(new ToolResult
            {
                Ok = true,
                FileId = fileId,
                Extension = outExt,
                Downloadable = true,
                FileName = Path.GetFileNameWithoutExtension(req.File.FileName),
                SizeBytes = result.LongLength
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { ok = false, message = "Resize failed: " + ex.Message });
        }
    }
}