namespace AllInOne.ViewModels;

public class PdfResizeRequest
{
    public IFormFile? File { get; set; }
    public int? ScalePercent { get; set; }
    public int? TargetKb { get; set; }
}