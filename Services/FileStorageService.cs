namespace AllInOne.Services;
public class FileStorageService
{
    private readonly IWebHostEnvironment _env;
    public FileStorageService(IWebHostEnvironment env) => _env = env;

    public string UploadDir => EnsureDir(Path.Combine(_env.ContentRootPath, "App_Data", "uploads"));
    public string ConvertedDir => EnsureDir(Path.Combine(_env.ContentRootPath, "App_Data", "converted"));

    private static string EnsureDir(string dir) { Directory.CreateDirectory(dir); return dir; }

    public async Task<string> SaveUploadAsync(IFormFile file)
    {
        var id = Guid.NewGuid().ToString("N");
        var path = Path.Combine(UploadDir, id + Path.GetExtension(file.FileName).ToLowerInvariant());
        await using var fs = new FileStream(path, FileMode.Create);
        await file.CopyToAsync(fs);
        return path;
    }

    public string BuildOutputPath(string fileId, string variant, string ext)
        => Path.Combine(ConvertedDir, $"{fileId}_{variant}{ext}");
}