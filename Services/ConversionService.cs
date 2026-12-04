using Aspose.Words;
using Aspose.Words.Loading;
using Aspose.Words.Saving;
namespace AllInOne.Services;
public class ConversionService
{
    public byte[] PdfToWord(Stream pdf)
    {
        var options = new PdfLoadOptions { Password = "", LoadFormat = LoadFormat.Pdf };
        var doc = new Document(pdf, options);
        using var ms = new MemoryStream();
        doc.Save(ms, SaveFormat.Docx);
        return ms.ToArray();
    }

    public byte[] WordToPdf(Stream word, bool highQuality)
    {
        var doc = new Document(word, new LoadOptions { Password = "" });
        var pdfOpts = new PdfSaveOptions { JpegQuality = highQuality ? 100 : 50 };
        using var ms = new MemoryStream();
        doc.Save(ms, pdfOpts);
        return ms.ToArray();
    }
}