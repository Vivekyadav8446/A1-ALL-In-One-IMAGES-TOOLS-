using AllInOne.Services;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class ExcelPdfController : Controller
{
    private readonly ExcelPdfService _excelService;
    private readonly FileStorageService _storage;

    public ExcelPdfController(ExcelPdfService excelService, FileStorageService storage)
    {
        _excelService = excelService;
        _storage = storage;
    }

    [HttpGet] public IActionResult Index() => View();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Convert(IFormFile file, string type)
    {
        if (file == null || file.Length == 0) return BadRequest(new { ok = false, message = "No file uploaded." });

        var inputPath = await _storage.SaveUploadAsync(file);
        var fileId = Path.GetFileNameWithoutExtension(inputPath);
        var ext = type == "pdf2excel" ? ".xlsx" : ".pdf";

        try
        {
            byte[] result;
            await using (var fs = new FileStream(inputPath, FileMode.Open))
            {
                result = type == "pdf2excel" ? _excelService.PdfToExcel(fs) : _excelService.ExcelToPdf(fs);
            }

            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "normal", ext), result);
            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "high", ext), result);

            return Json(new { ok = true, fileId, extension = ext, sizeBytes = result.LongLength });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { ok = false, message = ex.Message });
        }
    }
}