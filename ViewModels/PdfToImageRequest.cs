using Microsoft.AspNetCore.Http;

namespace AllInOne.ViewModels;

public class PdfToImageRequest
{
    public IFormFile? File { get; set; }
}