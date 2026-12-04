using Aspose.Cells;
using Aspose.Cells.Rendering;
using System.Drawing.Imaging;

namespace AllInOne.Services;

public class ExcelPdfService
{
    public byte[] ExcelToPdf(Stream excelStream)
    {
        using var workbook = new Workbook(excelStream);
        using var ms = new MemoryStream();
        workbook.Save(ms, SaveFormat.Pdf);
        return ms.ToArray();
    }

    // PDF to Excel is not natively supported by Aspose.Cells.
    // However, we can simulate it by extracting tables or using Aspose.PDF's Excel export.
    public byte[] PdfToExcel(Stream pdfStream)
    {
        using var pdfDoc = new Aspose.Pdf.Document(pdfStream);
        using var ms = new MemoryStream();
        // Aspose.Pdf has a built-in ExcelSaveOption
        var saveOptions = new Aspose.Pdf.ExcelSaveOptions { Format = Aspose.Pdf.ExcelSaveOptions.ExcelFormat.XMLSpreadSheet2003 };
        pdfDoc.Save(ms, saveOptions);
        return ms.ToArray();
    }
}