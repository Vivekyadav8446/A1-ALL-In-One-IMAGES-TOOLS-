using AllInOne.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class DownloadController : Controller
{
    private static readonly string[] AllowedExt =
    {
        ".pdf", ".docx", ".doc", ".xlsx", ".xls", ".pptx", ".ppt",
        ".jpg", ".jpeg", ".png", ".webp", ".gif"
    };

    private readonly FileStorageService _storage;

    public DownloadController(FileStorageService storage) => _storage = storage;

    [HttpGet]
    public IActionResult Normal(string fileId, string ext)
    {
        if (string.IsNullOrWhiteSpace(fileId) || string.IsNullOrWhiteSpace(ext))
            return BadRequest();

        string safeExt = ext.StartsWith('.') ? ext.ToLowerInvariant() : "." + ext.ToLowerInvariant();
        if (!AllowedExt.Contains(safeExt))
            return BadRequest();

        var path = _storage.BuildOutputPath(fileId, "normal", safeExt);
        if (!System.IO.File.Exists(path))
            return NotFound("File expired. Please convert your file again.");

        return PhysicalFile(path, "application/octet-stream", Path.GetFileName(path));
    }

    [Authorize]
    [HttpGet]
    public IActionResult High(string fileId, string ext, string? returnToolUrl = null, int manual = 0)
    {
        if (string.IsNullOrWhiteSpace(fileId) || string.IsNullOrWhiteSpace(ext))
            return BadRequest();

        string safeExt = ext.StartsWith('.') ? ext.ToLowerInvariant() : "." + ext.ToLowerInvariant();
        if (!AllowedExt.Contains(safeExt))
            return BadRequest();

        // Block automatic download right after login redirect; require explicit manual click on the tool page
        string referer = Request.Headers.Referer.ToString();
        bool cameFromAuthPage = !string.IsNullOrEmpty(referer) &&
            (referer.Contains("/Login", StringComparison.OrdinalIgnoreCase) ||
             referer.Contains("/Register", StringComparison.OrdinalIgnoreCase));

        if (manual != 1 || cameFromAuthPage)
        {
            if (!string.IsNullOrWhiteSpace(returnToolUrl) && Url.IsLocalUrl(returnToolUrl))
                return Redirect(returnToolUrl);

            return Redirect("/");
        }

        var path = _storage.BuildOutputPath(fileId, "high", safeExt);
        if (!System.IO.File.Exists(path))
            return NotFound("File expired. Please convert your file again.");

        return PhysicalFile(path, "application/octet-stream", Path.GetFileName(path));
    }

    [HttpGet]
    public IActionResult PdfImage(string fileId, int page)
    {
        if (string.IsNullOrWhiteSpace(fileId) || page <= 0)
            return BadRequest();

        var path = Path.Combine(_storage.ConvertedDir, $"{fileId}_page_{page}.jpg");
        if (!System.IO.File.Exists(path))
            return NotFound();

        return PhysicalFile(path, "image/jpeg");
    }
}