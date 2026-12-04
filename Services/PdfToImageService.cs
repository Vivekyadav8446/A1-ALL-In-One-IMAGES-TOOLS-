using Aspose.Pdf;
using Aspose.Pdf.Devices;

namespace AllInOne.Services;

public class PdfToImageService
{
    /// <summary>
    /// Converts a PDF into a list of image byte arrays (one for each page).
    /// </summary>
    public List<byte[]> ConvertPdfToImages(Stream pdfStream)
    {
        var images = new List<byte[]>();
        var doc = new Aspose.Pdf.Document(pdfStream);

        // Use a standard JPEG device (High resolution 150 DPI for good quality)
        var resolution = new Resolution(150);
        var device = new JpegDevice(resolution, 90); // 90 = JPEG quality

        foreach (var page in doc.Pages)
        {
            using var ms = new MemoryStream();
            device.Process(page, ms);
            images.Add(ms.ToArray());
        }

        return images;
    }
}