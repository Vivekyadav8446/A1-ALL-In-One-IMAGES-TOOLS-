using Aspose.Slides;

namespace AllInOne.Services;

public class PptPdfService
{
    public byte[] PptToPdf(Stream pptStream)
    {
        using var pres = new Presentation(pptStream);
        using var ms = new MemoryStream();
        pres.Save(ms, Aspose.Slides.Export.SaveFormat.Pdf);
        return ms.ToArray();
    }

    public byte[] PdfToPpt(Stream pdfStream)
    {
        // Aspose.Slides cannot directly convert PDF to PPT. 
        // We use Aspose.PDF to load the PDF and Aspose.Slides to save it.
        // Note: This works best for image-based PDFs.
        using var pdfDoc = new Aspose.Pdf.Document(pdfStream);
        using var presentation = new Presentation();

        // Remove the default empty slide
        presentation.Slides.RemoveAt(0);

        foreach (var page in pdfDoc.Pages)
        {
            // Render PDF page to image
            using var imageStream = new MemoryStream();
            var device = new Aspose.Pdf.Devices.JpegDevice(150);
            device.Process(page, imageStream);
            imageStream.Position = 0;

            // Add image to PPT slide
            var slide = presentation.Slides.AddEmptySlide(presentation.LayoutSlides[0]);
            var img = presentation.Images.AddImage(imageStream);
            slide.Shapes.AddPictureFrame(Aspose.Slides.ShapeType.Rectangle, 0, 0, presentation.SlideSize.Size.Width, presentation.SlideSize.Size.Height, img);
        }

        using var output = new MemoryStream();
        presentation.Save(output, Aspose.Slides.Export.SaveFormat.Pptx);
        return output.ToArray();
    }
}