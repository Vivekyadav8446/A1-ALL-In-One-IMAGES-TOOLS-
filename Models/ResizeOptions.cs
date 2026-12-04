namespace AllInOne.Models;

public class ResizeOptions
{
    // Image
    public int? Width { get; set; }
    public int? Height { get; set; }
    public bool KeepAspectRatio { get; set; } = true;

    // PDF (scale percentage, e.g. 50 = half size)
    public int? ScalePercent { get; set; }
}