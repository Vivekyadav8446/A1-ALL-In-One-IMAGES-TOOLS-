using ClosedXML.Excel;
using UglyToad.PdfPig;

namespace AllInOne.Services;

public class ExcelPdfService
{
    private readonly LibreOfficeRunner _lo;

    public ExcelPdfService(LibreOfficeRunner lo)
    {
        _lo = lo;
    }

    public byte[] ExcelToPdf(Stream excelStream, string inputExtension = ".xlsx", bool highQuality = true)
    {
        string safeExt = string.IsNullOrWhiteSpace(inputExtension) ? ".xlsx" : inputExtension;
        return _lo.ConvertFile(excelStream, safeExt, "pdf:calc_pdf_Export", highQuality: highQuality);
    }

    public byte[] PdfToExcel(Stream pdfStream)
    {
        using var workbook = new XLWorkbook();
        using var pdfDoc = PdfDocument.Open(pdfStream);

        for (int pageNum = 1; pageNum <= pdfDoc.NumberOfPages; pageNum++)
        {
            var page = pdfDoc.GetPage(pageNum);
            var sheet = workbook.Worksheets.Add($"Page {pageNum}");

            var words = page.GetWords().ToList();
            var rows = words
                .GroupBy(w => Math.Round(w.BoundingBox.Bottom / 6.0) * 6.0)
                .OrderByDescending(g => g.Key)
                .ToList();

            int excelRow = 1;
            foreach (var rowGroup in rows)
            {
                var orderedWords = rowGroup.OrderBy(w => w.BoundingBox.Left).ToList();
                int excelCol = 1;
                double? lastRight = null;
                string cellBuffer = string.Empty;

                foreach (var word in orderedWords)
                {
                    if (lastRight.HasValue && (word.BoundingBox.Left - lastRight.Value) > 18.0)
                    {
                        sheet.Cell(excelRow, excelCol).Value = cellBuffer.Trim();
                        excelCol++;
                        cellBuffer = word.Text;
                    }
                    else
                    {
                        cellBuffer = string.IsNullOrEmpty(cellBuffer)
                            ? word.Text
                            : cellBuffer + " " + word.Text;
                    }
                    lastRight = word.BoundingBox.Right;
                }

                if (!string.IsNullOrEmpty(cellBuffer))
                    sheet.Cell(excelRow, excelCol).Value = cellBuffer.Trim();

                excelRow++;
            }

            sheet.Columns().AdjustToContents();
        }

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }
}