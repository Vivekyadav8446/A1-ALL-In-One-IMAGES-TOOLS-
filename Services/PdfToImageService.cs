using PDFtoImage;
using SkiaSharp;

namespace AllInOne.Services;

public class PdfToImageService
{
    /// <summary>
    /// Converts a PDF into a list of image byte arrays (one for each page).
    /// </summary>
    public List<byte[]> ConvertPdfToImages(Stream pdfStream)
    {
        using var inputMs = new MemoryStream();
        pdfStream.CopyTo(inputMs);
        byte[] pdfBytes = inputMs.ToArray();

        var images = new List<byte[]>();
        int pageCount = Conversion.GetPageCount(pdfBytes);

        for (int i = 0; i < pageCount; i++)
        {
            using var bitmap = Conversion.ToImage(pdfBytes, page: i, options: new RenderOptions(Dpi: 200));
            using var skImage = SKImage.FromBitmap(bitmap);
            using var encoded = skImage.Encode(SKEncodedImageFormat.Jpeg, 92);
            images.Add(encoded.ToArray());
        }

        return images;
    }
}