using AllInOne.Services;
using AllInOne.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class ImageResizeController : Controller
{
    private static readonly string[] AllowedExt = { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
    private readonly ImageResizeService _img;
    private readonly FileStorageService _storage;

    public ImageResizeController(ImageResizeService img, FileStorageService storage)
    {
        _img = img; _storage = storage;
    }

    [HttpGet] public IActionResult Index() => View();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Resize(ImageResizeRequest req)
    {
        if (req.File == null || req.File.Length == 0)
            return BadRequest(new { ok = false, message = "No file uploaded." });

        if (req.File.Length > 50L * 1024 * 1024)
            return BadRequest(new { ok = false, message = "Max upload size is 50 MB." });

        var ext = Path.GetExtension(req.File.FileName).ToLowerInvariant();
        if (!AllowedExt.Contains(ext))
            return BadRequest(new { ok = false, message = "Allowed: jpg, jpeg, png, webp, gif." });

        bool byKb = req.TargetKb.HasValue && req.TargetKb.Value > 0;
        if (byKb && (req.TargetKb!.Value < 5 || req.TargetKb > 50000))
            return BadRequest(new { ok = false, message = "Target KB must be between 5 and 50000." });
        if (!byKb)
        {
            if ((!req.Width.HasValue || req.Width <= 0) &&
                (!req.Height.HasValue || req.Height <= 0))
                return BadRequest(new { ok = false, message = "Provide width, height, or target KB." });

            if (req.Width is > 10000 || req.Height is > 10000)
                return BadRequest(new { ok = false, message = "Max dimension is 10000 px." });
        }

        var inputPath = await _storage.SaveUploadAsync(req.File);
        var fileId = Path.GetFileNameWithoutExtension(inputPath);

        try
        {
            byte[] result;
            await using (var fs = new FileStream(inputPath, FileMode.Open))
                result = byKb
                    ? _img.ResizeToTargetKb(fs, ext, req.TargetKb!.Value)
                    : _img.Resize(fs, ext, req.Width, req.Height, req.KeepAspect);

            var outExt = byKb ? ".jpg" : ext;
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