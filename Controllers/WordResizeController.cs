using AllInOne.Services;
using AllInOne.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class WordResizeController : Controller
{
    private readonly WordResizeService _wordResizeService;
    private readonly FileStorageService _storage;

    private static readonly string[] AllowedWordExt = { ".docx", ".doc" };
    private const long MaxUploadBytes = 52_428_800; // 50 MB

    public WordResizeController(WordResizeService wordResizeService, FileStorageService storage)
    {
        _wordResizeService = wordResizeService;
        _storage = storage;
    }

    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<IActionResult> Process(WordResizeRequest req)
    {
        var check = FileValidationService.Validate(req?.File, AllowedWordExt, MaxUploadBytes);
        if (!check.IsValid)
            return BadRequest(new { ok = false, message = check.ErrorMessage });

        _storage.CleanupExpiredFiles();
        string fileId = Guid.NewGuid().ToString("N");
        const string outExt = ".docx";

        try
        {
            byte[] resizedBytes;
            await using (var stream = req!.File.OpenReadStream())
            {
                int targetKb = req.TargetKb > 0 ? req.TargetKb : 500;
                resizedBytes = _wordResizeService.ResizeToTargetKb(stream, targetKb);
            }

            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "normal", outExt), resizedBytes);
            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "high", outExt), resizedBytes);

            return Json(new
            {
                ok = true,
                fileId,
                extension = outExt,
                sizeBytes = resizedBytes.LongLength,
                highSizeBytes = resizedBytes.LongLength
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { ok = false, message = "Word resize failed: " + ex.Message });
        }
    }
}