using AllInOne.Services;
using AllInOne.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class ConvertController : Controller
{
    private readonly ConversionService _conv;
    private readonly FileStorageService _storage;

    public ConvertController(ConversionService conv, FileStorageService storage)
    {
        _conv = conv; _storage = storage;
    }

    [HttpGet]
    public IActionResult Index() => View(); // Word to PDF Page

    [HttpGet]
    public IActionResult PdfToWord() => View(); // PDF to Word Page

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Convert(ConvertRequest req)
    {
        if (req.File == null || req.File.Length == 0)
            return BadRequest(new { ok = false, message = "No file uploaded." });

        if (req.File.Length > 50L * 1024 * 1024)
            return BadRequest(new { ok = false, message = "Max upload size is 50 MB." });

        var ext = Path.GetExtension(req.File.FileName).ToLowerInvariant();
        bool isPdf = ext == ".pdf";
        bool isWord = ext == ".doc" || ext == ".docx";

        if (req.ConversionType == "pdf2word" && !isPdf)
            return BadRequest(new { ok = false, message = "PDF → Word requires a .pdf file." });
        if (req.ConversionType == "word2pdf" && !isWord)
            return BadRequest(new { ok = false, message = "Word → PDF requires a .doc or .docx file." });

        var inputPath = await _storage.SaveUploadAsync(req.File);
        var fileId = Path.GetFileNameWithoutExtension(inputPath);

        try
        {
            if (req.ConversionType == "pdf2word")
            {
                byte[] docx;
                await using (var fs = new FileStream(inputPath, FileMode.Open))
                    docx = _conv.PdfToWord(fs);

                await System.IO.File.WriteAllBytesAsync(
                    _storage.BuildOutputPath(fileId, "preview", ".docx"), docx);

                return Json(new ToolResult
                {
                    Ok = true,
                    FileId = fileId,
                    Extension = ".docx",
                    Downloadable = false,
                    SizeBytes = docx.LongLength,
                    Message = "PDF → Word preview ready. Download is disabled by policy."
                });
            }
            else
            {
                byte[] normal, high;
                await using (var fs = new FileStream(inputPath, FileMode.Open))
                {
                    normal = _conv.WordToPdf(fs, false); fs.Position = 0;
                    high = _conv.WordToPdf(fs, true);
                }
                await System.IO.File.WriteAllBytesAsync(
                    _storage.BuildOutputPath(fileId, "normal", ".pdf"), normal);
                await System.IO.File.WriteAllBytesAsync(
                    _storage.BuildOutputPath(fileId, "high", ".pdf"), high);

                return Json(new ToolResult
                {
                    Ok = true,
                    FileId = fileId,
                    Extension = ".pdf",
                    Downloadable = true,
                    FileName = Path.GetFileNameWithoutExtension(req.File.FileName),
                    SizeBytes = normal.LongLength
                });
            }
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { ok = false, message = "Conversion failed: " + ex.Message });
        }
    }
}