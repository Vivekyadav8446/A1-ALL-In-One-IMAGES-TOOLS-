namespace AllInOne.ViewModels;

public class ConvertRequest
{
    public IFormFile? File { get; set; }
    public string ConversionType { get; set; } = "word2pdf";
}