namespace AllInOne.Services;

public static class FileValidationService
{
    public static (bool IsValid, string ErrorMessage, string Extension) Validate(
        IFormFile? file,
        string[] allowedExtensions,
        long maxBytes = 104_857_600)
    {
        if (file == null || file.Length == 0)
            return (false, "No file uploaded. Please select a valid file.", string.Empty);

        if (file.Length > maxBytes)
        {
            double maxMb = Math.Round(maxBytes / (1024.0 * 1024.0), 1);
            return (false, $"File \"{file.FileName}\" exceeds the maximum allowed size of {maxMb} MB.", string.Empty);
        }

        string ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (string.IsNullOrEmpty(ext) || !allowedExtensions.Contains(ext))
        {
            string expectedList = string.Join(", ", allowedExtensions);
            return (false, $"Unsupported file \"{file.FileName}\". Allowed formats: {expectedList}.", ext);
        }

        // Verify file header magic bytes so renamed invalid files are caught cleanly
        using var stream = file.OpenReadStream();
        byte[] header = new byte[16];
        int bytesRead = stream.Read(header, 0, header.Length);

        if (!MatchesSignature(ext, header, bytesRead))
        {
            return (false, $"The file \"{file.FileName}\" does not match a valid {ext.ToUpperInvariant()} structure or is corrupted.", ext);
        }

        return (true, string.Empty, ext);
    }

    private static bool MatchesSignature(string ext, byte[] h, int len)
    {
        if (len < 4) return false;

        return ext switch
        {
            // %PDF
            ".pdf" => h[0] == 0x25 && h[1] == 0x50 && h[2] == 0x44 && h[3] == 0x46,

            // OpenXML Office containers (.docx, .xlsx, .pptx) are ZIP archives (PK\x03\x04)
            ".docx" or ".xlsx" or ".pptx" => h[0] == 0x50 && h[1] == 0x4B && h[2] == 0x03 && h[3] == 0x04,

            // Legacy binary Office containers (.doc, .xls, .ppt) use OLE Compound File header (D0 CF 11 E0)
            ".doc" or ".xls" or ".ppt" => h[0] == 0xD0 && h[1] == 0xCF && h[2] == 0x11 && h[3] == 0xE0,

            // JPEG (FF D8 FF)
            ".jpg" or ".jpeg" => h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF,

            // PNG (89 50 4E 47 0D 0A 1A 0A)
            ".png" => len >= 8 && h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47,

            // WEBP (RIFF....WEBP)
            ".webp" => len >= 12 &&
                       h[0] == 0x52 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x46 &&
                       h[8] == 0x57 && h[9] == 0x45 && h[10] == 0x42 && h[11] == 0x50,

            // GIF (GIF87a / GIF89a)
            ".gif" => h[0] == 0x47 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x38,

            _ => true
        };
    }
}