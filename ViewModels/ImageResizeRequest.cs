namespace AllInOne.ViewModels;

public class ImageResizeRequest
{
    public IFormFile? File { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public bool KeepAspect { get; set; } = true;
    public int? TargetKb { get; set; }
}