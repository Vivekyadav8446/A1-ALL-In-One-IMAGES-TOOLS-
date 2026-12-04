using AllInOne.Services;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class ImageToPdfController : Controller
{
    private readonly ImageToPdfService _service;
    private readonly FileStorageService _storage;

    public ImageToPdfController(ImageToPdfService service, FileStorageService storage)
    {
        _service = service;
        _storage = storage;
    }

    [HttpGet] public IActionResult Index() => View();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Convert(List<IFormFile> files)
    {
        if (files == null || files.Count == 0) return BadRequest(new { ok = false, message = "No files uploaded." });

        var streams = new List<Stream>();
        var fileId = Guid.NewGuid().ToString("N");

        try
        {
            foreach (var file in files)
            {
                var stream = new MemoryStream();
                await file.CopyToAsync(stream);
                stream.Position = 0;
                streams.Add(stream);
            }

            var result = _service.ConvertImagesToPdf(streams);
            const string ext = ".pdf";
            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "normal", ext), result);
            await System.IO.File.WriteAllBytesAsync(_storage.BuildOutputPath(fileId, "high", ext), result);

            return Json(new { ok = true, fileId, extension = ext, sizeBytes = result.LongLength });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { ok = false, message = ex.Message });
        }
        finally
        {
            foreach (var s in streams) s.Dispose();
        }
    }
}