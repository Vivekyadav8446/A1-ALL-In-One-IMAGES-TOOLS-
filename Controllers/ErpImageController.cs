using AllInOne.Services;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class ErpImageController : Controller
{
    private readonly ErpImageService _erpService;
    private readonly FileStorageService _storage;

    public ErpImageController(ErpImageService erpService, FileStorageService storage)
    {
        _erpService = erpService;
        _storage = storage;
    }

    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Resize(IFormFile file, string dpiType)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { ok = false, message = "No image uploaded." });

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext != ".jpg" && ext != ".jpeg" && ext != ".png")
            return BadRequest(new { ok = false, message = "Only JPEG and PNG files are allowed." });

        var inputPath = await _storage.SaveUploadAsync(file);
        var fileId = Path.GetFileNameWithoutExtension(inputPath);
        const string outExt = ".jpg";

        try
        {
            byte[] result;
            await using (var fs = new FileStream(inputPath, FileMode.Open))
                result = _erpService.ResizeForErp(fs, dpiType);

            // Save for download
            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "normal", outExt), result);
            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "high", outExt), result);

            return Json(new
            {
                ok = true,
                fileId = fileId,
                extension = outExt,
                sizeBytes = result.LongLength
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { ok = false, message = "Processing failed: " + ex.Message });
        }
    }
}