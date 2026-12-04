using Aspose.Pdf;
using Aspose.Pdf.Drawing;
using SixLabors.ImageSharp;

namespace AllInOne.Services;

public class ImageToPdfService
{
    public byte[] ConvertImagesToPdf(List<Stream> imageStreams)
    {
        using var pdfDoc = new Aspose.Pdf.Document();

        foreach (var stream in imageStreams)
        {
            // Add a new page
            var page = pdfDoc.Pages.Add();

            // Load the image to get its dimensions using ImageSharp
            using var img = SixLabors.ImageSharp.Image.Load(stream);
            stream.Position = 0; // Reset stream for Aspose

            // Set page size to match image dimensions (or fit to A4)
            page.PageInfo.Width = img.Width;
            page.PageInfo.Height = img.Height;

            // Add image to page
            var pdfImage = new Aspose.Pdf.Image
            {
                ImageStream = stream
            };

            page.Paragraphs.Add(pdfImage);
        }

        using var ms = new MemoryStream();
        pdfDoc.Save(ms);
        return ms.ToArray();
    }
}