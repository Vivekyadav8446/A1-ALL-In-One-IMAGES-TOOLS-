using AllInOne.Services;
using AllInOne.ViewModels;
using Microsoft.AspNetCore.Mvc;
namespace AllInOne.Controllers;

public class PdfResizeController : Controller
{
    private readonly PdfResizeService _pdf;
    private readonly FileStorageService _storage;
    public PdfResizeController(PdfResizeService pdf, FileStorageService storage) { _pdf = pdf; _storage = storage; }

    [HttpGet] public IActionResult Index() => View();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Resize(PdfResizeRequest req)
    {
        if (req.File == null || req.File.Length == 0) return BadRequest(new { ok = false, message = "No file." });
        if (Path.GetExtension(req.File.FileName).ToLowerInvariant() != ".pdf") return BadRequest(new { ok = false, message = "Requires PDF." });

        var inputPath = await _storage.SaveUploadAsync(req.File);
        var fileId = Path.GetFileNameWithoutExtension(inputPath);
        const string ext = ".pdf";

        try
        {
            byte[] result;
            await using (var fs = new FileStream(inputPath, FileMode.Open))
                result = (req.TargetKb.HasValue && req.TargetKb > 0)
                    ? _pdf.ResizeToTargetKb(fs, req.TargetKb.Value)
                    : _pdf.ResizeByPercent(fs, req.ScalePercent ?? 100);

            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "normal", ext), result);
            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "high", ext), result);

            return Json(new ToolResult { Ok = true, FileId = fileId, Extension = ext, Downloadable = true, SizeBytes = result.LongLength });
        }
        catch (Exception ex) { return StatusCode(500, new { ok = false, message = ex.Message }); }
    }
}