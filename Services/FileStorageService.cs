namespace AllInOne.Services;

public class FileStorageService
{
    private readonly IWebHostEnvironment _env;

    public FileStorageService(IWebHostEnvironment env) => _env = env;

    public string ConvertedDir => EnsureDir(Path.Combine(_env.ContentRootPath, "App_Data", "converted"));

    private static string EnsureDir(string dir)
    {
        Directory.CreateDirectory(dir);
        return dir;
    }

    public string BuildOutputPath(string fileId, string variant, string ext)
        => Path.Combine(ConvertedDir, $"{fileId}_{variant}{ext}");

    public void CleanupExpiredFiles(int maxAgeMinutes = 30)
    {
        try
        {
            var cutoff = DateTime.UtcNow.AddMinutes(-maxAgeMinutes);
            foreach (var file in Directory.EnumerateFiles(ConvertedDir))
            {
                if (File.GetCreationTimeUtc(file) < cutoff)
                {
                    try { File.Delete(file); } catch { }
                }
            }
        }
        catch { }
    }
}