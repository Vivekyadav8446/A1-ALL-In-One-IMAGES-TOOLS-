using AllInOne.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace AllInOne.Controllers;

public class DownloadController : Controller
{
    private static readonly string[] AllowedExt = { ".pdf", ".docx", ".doc", ".jpg", ".jpeg", ".png", ".webp", ".gif" };
    private readonly FileStorageService _storage;
    public DownloadController(FileStorageService storage) => _storage = storage;

    [HttpGet]
    public IActionResult Normal(string fileId, string ext)
    {
        if (string.IsNullOrWhiteSpace(fileId) || !AllowedExt.Contains(ext.ToLowerInvariant())) return BadRequest();
        var path = _storage.BuildOutputPath(fileId, "normal", ext.ToLowerInvariant());
        if (!System.IO.File.Exists(path)) return NotFound("File expired.");
        return PhysicalFile(path, "application/octet-stream", Path.GetFileName(path));
    }

    [Authorize]
    [HttpGet]
    public IActionResult High(string fileId, string ext)
    {
        if (string.IsNullOrWhiteSpace(fileId) || !AllowedExt.Contains(ext.ToLowerInvariant())) return BadRequest();
        var path = _storage.BuildOutputPath(fileId, "high", ext.ToLowerInvariant());
        if (!System.IO.File.Exists(path)) return NotFound("File expired.");
        return PhysicalFile(path, "application/octet-stream", Path.GetFileName(path));
    }
    [HttpGet]
    public IActionResult PdfImage(string fileId, int page)
    {
        if (string.IsNullOrWhiteSpace(fileId) || page <= 0) return BadRequest();

        var path = _storage.BuildOutputPath(fileId, $"page_{page}", ".jpg"); // Using built path
                                                                             // Wait, PdfToImageService saves it directly. Let's make sure it matches.
        path = System.IO.Path.Combine(_storage.ConvertedDir, $"{fileId}_page_{page}.jpg");

        if (!System.IO.File.Exists(path)) return NotFound();

        // Serve as a viewable image, not a forced download
        return PhysicalFile(path, "image/jpeg");
    }
}