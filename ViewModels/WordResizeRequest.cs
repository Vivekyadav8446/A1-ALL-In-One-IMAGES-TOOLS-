namespace AllInOne.ViewModels;

public class WordResizeRequest
{
    public IFormFile? File { get; set; }
    public int TargetKb { get; set; }
}