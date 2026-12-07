using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using PDFtoImage;
using SkiaSharp;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Graphics.Colors;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;
using WordPageSize = DocumentFormat.OpenXml.Wordprocessing.PageSize;

namespace AllInOne.Services;

public class ConversionService
{
    private readonly LibreOfficeRunner _lo;

    public ConversionService(LibreOfficeRunner lo)
    {
        _lo = lo;
    }

    public byte[] WordToPdf(Stream word, bool highQuality, string inputExtension = ".docx")
    {
        using var inputMs = new MemoryStream();
        word.CopyTo(inputMs);
        byte[] wordBytes = inputMs.ToArray();

        string safeExt = string.IsNullOrWhiteSpace(inputExtension) ? ".docx" : inputExtension.ToLowerInvariant();

        try
        {
            using var loStream = new MemoryStream(wordBytes);
            return _lo.ConvertFile(loStream, safeExt, "pdf:writer_pdf_Export", highQuality: highQuality);
        }
        catch when (safeExt == ".docx")
        {
            return ConvertDocxToPdfFallback(wordBytes, highQuality);
        }
    }

    private static byte[] ConvertDocxToPdfFallback(byte[] docxBytes, bool highQuality)
    {
        using var docStream = new MemoryStream(docxBytes);
        using var wordDoc = WordprocessingDocument.Open(docStream, false);
        var body = wordDoc.MainDocumentPart?.Document?.Body;

        using var outMs = new MemoryStream();
        using var pdfDoc = SKDocument.CreatePdf(outMs);

        float pageW = 595.28f; // A4 width in pts
        float pageH = 841.89f; // A4 height in pts
        float margin = 48f;
        float maxTextWidth = pageW - (margin * 2);

        using var regularTypeface = SKTypeface.FromFamilyName("Arial", SKFontStyle.Normal) ?? SKTypeface.Default;
        using var boldTypeface = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold) ?? SKTypeface.Default;

        using var bodyFont = new SKFont(regularTypeface, highQuality ? 11.5f : 11f);
        using var boldFont = new SKFont(boldTypeface, highQuality ? 12f : 11.5f);
        using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        using var borderPaint = new SKPaint { Color = new SKColor(203, 213, 225), StrokeWidth = 1f, Style = SKPaintStyle.Stroke };

        var canvas = pdfDoc.BeginPage(pageW, pageH);
        float y = margin + 14f;

        if (body != null)
        {
            foreach (var element in body.ChildElements)
            {
                if (element is Paragraph para)
                {
                    string text = para.InnerText ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        y += 12f;
                        continue;
                    }

                    bool isHeading = para.ParagraphProperties?.ParagraphStyleId?.Val?.Value?.StartsWith("Heading", StringComparison.OrdinalIgnoreCase) == true;
                    var activeFont = isHeading ? boldFont : bodyFont;
                    float lineHeight = isHeading ? 18f : 16f;

                    var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    string line = string.Empty;

                    foreach (var w in words)
                    {
                        string candidate = string.IsNullOrEmpty(line) ? w : line + " " + w;
                        if (activeFont.MeasureText(candidate) > maxTextWidth && !string.IsNullOrEmpty(line))
                        {
                            if (y > pageH - margin)
                            {
                                pdfDoc.EndPage();
                                canvas = pdfDoc.BeginPage(pageW, pageH);
                                y = margin + 14f;
                            }
                            canvas.DrawText(line, margin, y, SKTextAlign.Left, activeFont, paint);
                            y += lineHeight;
                            line = w;
                        }
                        else
                        {
                            line = candidate;
                        }
                    }

                    if (!string.IsNullOrEmpty(line))
                    {
                        if (y > pageH - margin)
                        {
                            pdfDoc.EndPage();
                            canvas = pdfDoc.BeginPage(pageW, pageH);
                            y = margin + 14f;
                        }
                        canvas.DrawText(line, margin, y, SKTextAlign.Left, activeFont, paint);
                        y += lineHeight + 4f;
                    }
                }
                else if (element is Table table)
                {
                    foreach (var row in table.Elements<TableRow>())
                    {
                        var cells = row.Elements<TableCell>().ToList();
                        if (cells.Count == 0) continue;

                        float cellW = maxTextWidth / cells.Count;
                        float rowH = 24f;

                        if (y + rowH > pageH - margin)
                        {
                            pdfDoc.EndPage();
                            canvas = pdfDoc.BeginPage(pageW, pageH);
                            y = margin + 14f;
                        }

                        for (int c = 0; c < cells.Count; c++)
                        {
                            float x = margin + (c * cellW);
                            canvas.DrawRect(new SKRect(x, y - 14f, x + cellW, y - 14f + rowH), borderPaint);
                            string cellText = (cells[c].InnerText ?? string.Empty).Trim();
                            if (cellText.Length > 45) cellText = cellText[..42] + "…";
                            canvas.DrawText(cellText, x + 5f, y + 2f, SKTextAlign.Left, bodyFont, paint);
                        }
                        y += rowH;
                    }
                    y += 8f;
                }
            }
        }

        pdfDoc.EndPage();
        pdfDoc.Close();
        return outMs.ToArray();
    }

    public byte[] PdfToWord(Stream pdf, bool highQuality)
    {
        using var inputMs = new MemoryStream();
        pdf.CopyTo(inputMs);
        byte[] pdfBytes = inputMs.ToArray();

        using var outStream = new MemoryStream();

        using (var wordDoc = WordprocessingDocument.Create(outStream, WordprocessingDocumentType.Document, true))
        {
            var mainPart = wordDoc.AddMainDocumentPart();
            mainPart.Document = new Document(new Body());
            var body = mainPart.Document.Body!;

            using var pdfDoc = PdfDocument.Open(pdfBytes);
            int totalPages = pdfDoc.NumberOfPages;
            uint imageCounter = 1;

            for (int pageNum = 1; pageNum <= totalPages; pageNum++)
            {
                var page = pdfDoc.GetPage(pageNum);
                List<Word> words;
                List<IPdfImage> pdfImages;

                try
                {
                    words = page.GetWords().Where(w => !string.IsNullOrWhiteSpace(w.Text)).ToList();
                    pdfImages = page.GetImages().ToList();
                }
                catch
                {
                    words = new List<Word>();
                    pdfImages = new List<IPdfImage>();
                }

                uint pageWidthTwips = (uint)Math.Clamp(Math.Round(page.Width * 20), 2880, 31680);
                uint pageHeightTwips = (uint)Math.Clamp(Math.Round(page.Height * 20), 2880, 31680);
                double printableWidthPts = Math.Max(200, page.Width - 72);

                if (words.Count > 0)
                {
                    var pageElements = new List<(double TopY, bool IsImage, List<Word>? LineWords, IPdfImage? PdfImg)>();

                    var groupedLines = words
                        .GroupBy(w => Math.Round(w.BoundingBox.Bottom / 3.5) * 3.5)
                        .ToList();

                    foreach (var grp in groupedLines)
                    {
                        var ordered = grp.OrderBy(w => w.BoundingBox.Left).ToList();
                        double topY = ordered.Max(w => w.BoundingBox.Top);
                        pageElements.Add((topY, false, ordered, null));
                    }

                    foreach (var img in pdfImages)
                    {
                        if (img.Bounds.Width > 20 && img.Bounds.Height > 20)
                            pageElements.Add((img.Bounds.Top, true, null, img));
                    }

                    pageElements = pageElements.OrderByDescending(e => e.TopY).ToList();

                    int idx = 0;
                    double? previousBottom = null;

                    while (idx < pageElements.Count)
                    {
                        var current = pageElements[idx];

                        if (current.IsImage && current.PdfImg != null)
                        {
                            AppendPdfImageToBody(mainPart, body, current.PdfImg, printableWidthPts, ref imageCounter);
                            previousBottom = current.PdfImg.Bounds.Bottom;
                            idx++;
                            continue;
                        }

                        var tableBlock = CollectTableBlock(pageElements, idx);
                        if (tableBlock.Count >= 2)
                        {
                            AppendStructuredTable(body, tableBlock, printableWidthPts);
                            previousBottom = tableBlock.Last().Min(w => w.BoundingBox.Bottom);
                            idx += tableBlock.Count;
                            continue;
                        }

                        var lineWords = current.LineWords!;
                        double lineBottom = lineWords.Min(w => w.BoundingBox.Bottom);
                        double lineLeft = lineWords.Min(w => w.BoundingBox.Left);
                        double lineRight = lineWords.Max(w => w.BoundingBox.Right);

                        double gapBeforePts = previousBottom.HasValue
                            ? Math.Max(0, previousBottom.Value - lineWords.Max(w => w.BoundingBox.Top))
                            : 0;
                        previousBottom = lineBottom;

                        var p = new Paragraph();
                        var pProps = new ParagraphProperties();

                        double leftMarginPts = Math.Max(0, lineLeft - 36);
                        double rightMarginPts = Math.Max(0, (page.Width - 36) - lineRight);

                        if (Math.Abs(leftMarginPts - rightMarginPts) < 18 && leftMarginPts > 60)
                            pProps.Append(new Justification { Val = JustificationValues.Center });
                        else if (leftMarginPts > 180 && rightMarginPts < 30)
                            pProps.Append(new Justification { Val = JustificationValues.Right });
                        else if (leftMarginPts > 12)
                            pProps.Append(new Indentation { Left = ((int)(leftMarginPts * 20)).ToString() });

                        pProps.Append(new SpacingBetweenLines
                        {
                            Before = gapBeforePts > 6 ? ((int)Math.Min(600, gapBeforePts * 20)).ToString() : "20",
                            After = "40",
                            LineRule = LineSpacingRuleValues.Auto
                        });

                        p.Append(pProps);
                        AppendFormattedWordsToParagraph(p, lineWords);
                        body.Append(p);
                        idx++;
                    }
                }
                else
                {
                    int dpi = highQuality ? 300 : 180;
                    int jpegQuality = highQuality ? 95 : 80;

                    using var bitmap = Conversion.ToImage(pdfBytes, page: pageNum - 1, options: new RenderOptions(Dpi: dpi));
                    using var skImg = SKImage.FromBitmap(bitmap);
                    using var encoded = skImg.Encode(SKEncodedImageFormat.Jpeg, jpegQuality);
                    byte[] imgBytes = encoded.ToArray();

                    var imagePart = mainPart.AddImagePart(ImagePartType.Jpeg);
                    using (var imgStream = new MemoryStream(imgBytes))
                    {
                        imagePart.FeedData(imgStream);
                    }

                    string relId = mainPart.GetIdOfPart(imagePart);
                    long widthEmu = (long)(printableWidthPts * 12700);
                    long heightEmu = (long)(widthEmu * ((double)bitmap.Height / bitmap.Width));

                    body.Append(CreateImageParagraph(relId, widthEmu, heightEmu, imageCounter++));
                }

                var secProps = new SectionProperties(
                    new WordPageSize { Width = pageWidthTwips, Height = pageHeightTwips },
                    new PageMargin { Top = 720, Bottom = 720, Left = 720U, Right = 720U });

                if (pageNum < totalPages)
                    body.Append(new Paragraph(new ParagraphProperties(secProps)));
                else
                    body.Append(secProps);
            }

            mainPart.Document.Save();
        }

        return outStream.ToArray();
    }

    private static List<List<Word>> CollectTableBlock(
        List<(double TopY, bool IsImage, List<Word>? LineWords, IPdfImage? PdfImg)> elements,
        int startIndex)
    {
        var tableLines = new List<List<Word>>();
        for (int i = startIndex; i < elements.Count; i++)
        {
            if (elements[i].IsImage || elements[i].LineWords == null) break;
            if (SplitLineIntoColumns(elements[i].LineWords!).Count < 2) break;
            tableLines.Add(elements[i].LineWords!);
        }
        return tableLines;
    }

    private static List<List<Word>> SplitLineIntoColumns(List<Word> lineWords)
    {
        var columns = new List<List<Word>>();
        var currentCol = new List<Word>();
        double? lastRight = null;

        foreach (var word in lineWords)
        {
            if (lastRight.HasValue && (word.BoundingBox.Left - lastRight.Value) > 22.0)
            {
                columns.Add(currentCol);
                currentCol = new List<Word>();
            }
            currentCol.Add(word);
            lastRight = word.BoundingBox.Right;
        }

        if (currentCol.Count > 0) columns.Add(currentCol);
        return columns;
    }

    private static void AppendStructuredTable(Body body, List<List<Word>> tableLines, double printableWidthPts)
    {
        var splitRows = tableLines.Select(SplitLineIntoColumns).ToList();
        int maxCols = splitRows.Max(r => r.Count);
        int colWidthTwips = (int)((printableWidthPts * 20) / Math.Max(1, maxCols));

        var table = new Table();
        var tblProps = new TableProperties(
            new TableBorders(
                new TopBorder { Val = BorderValues.Single, Size = 4, Color = "CBD5E1" },
                new BottomBorder { Val = BorderValues.Single, Size = 4, Color = "CBD5E1" },
                new LeftBorder { Val = BorderValues.Single, Size = 4, Color = "CBD5E1" },
                new RightBorder { Val = BorderValues.Single, Size = 4, Color = "CBD5E1" },
                new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4, Color = "E2E8F0" },
                new InsideVerticalBorder { Val = BorderValues.Single, Size = 4, Color = "E2E8F0" }
            ),
            new TableWidth { Width = ((int)(printableWidthPts * 20)).ToString(), Type = TableWidthUnitValues.Dxa }
        );
        table.Append(tblProps);

        foreach (var rowCells in splitRows)
        {
            var tr = new TableRow();
            for (int c = 0; c < maxCols; c++)
            {
                var tc = new TableCell(new TableCellProperties(
                    new TableCellWidth { Width = colWidthTwips.ToString(), Type = TableWidthUnitValues.Dxa },
                    new TableCellMargin(
                        new TopMargin { Width = "60", Type = TableWidthUnitValues.Dxa },
                        new BottomMargin { Width = "60", Type = TableWidthUnitValues.Dxa },
                        new LeftMargin { Width = "100", Type = TableWidthUnitValues.Dxa },
                        new RightMargin { Width = "100", Type = TableWidthUnitValues.Dxa }
                    )));

                var p = new Paragraph(new ParagraphProperties(new SpacingBetweenLines { Before = "0", After = "0" }));
                if (c < rowCells.Count) AppendFormattedWordsToParagraph(p, rowCells[c]);

                tc.Append(p);
                tr.Append(tc);
            }
            table.Append(tr);
        }

        body.Append(table);
        body.Append(new Paragraph(new ParagraphProperties(new SpacingBetweenLines { Before = "0", After = "40" })));
    }

    private static void AppendFormattedWordsToParagraph(Paragraph p, List<Word> words)
    {
        double? lastRight = null;

        foreach (var word in words)
        {
            string prefix = string.Empty;
            if (lastRight.HasValue)
            {
                double gap = word.BoundingBox.Left - lastRight.Value;
                if (gap > 14) prefix = "   ";
                else if (gap > 1.2) prefix = " ";
            }
            lastRight = word.BoundingBox.Right;

            var firstLetter = word.Letters.FirstOrDefault();
            double ptSize = firstLetter != null && firstLetter.PointSize > 4
                ? Math.Clamp(firstLetter.PointSize, 7, 48)
                : 11;

            string rawFont = firstLetter?.FontName ?? "Calibri";
            string cleanFont = MapPdfFontToWordFont(rawFont);
            bool isBold = rawFont.Contains("Bold", StringComparison.OrdinalIgnoreCase) ||
                          rawFont.Contains("Black", StringComparison.OrdinalIgnoreCase) ||
                          rawFont.Contains("SemiBold", StringComparison.OrdinalIgnoreCase);
            bool isItalic = rawFont.Contains("Italic", StringComparison.OrdinalIgnoreCase) ||
                            rawFont.Contains("Oblique", StringComparison.OrdinalIgnoreCase);

            string hexColor = ExtractHexColor(firstLetter?.Color);

            var runProps = new RunProperties(
                new RunFonts { Ascii = cleanFont, HighAnsi = cleanFont, ComplexScript = cleanFont },
                new FontSize { Val = ((int)Math.Round(ptSize * 2)).ToString() },
                new FontSizeComplexScript { Val = ((int)Math.Round(ptSize * 2)).ToString() }
            );

            if (!string.IsNullOrEmpty(hexColor) && hexColor != "000000")
                runProps.Append(new Color { Val = hexColor });

            if (isBold) runProps.Append(new Bold());
            if (isItalic) runProps.Append(new Italic());

            p.Append(new Run(runProps, new Text(prefix + word.Text) { Space = SpaceProcessingModeValues.Preserve }));
        }
    }

    private static string MapPdfFontToWordFont(string pdfFontName)
    {
        int plusIdx = pdfFontName.IndexOf('+');
        string name = plusIdx >= 0 ? pdfFontName[(plusIdx + 1)..] : pdfFontName;

        if (name.Contains("Times", StringComparison.OrdinalIgnoreCase) || name.Contains("Serif", StringComparison.OrdinalIgnoreCase))
            return "Times New Roman";
        if (name.Contains("Courier", StringComparison.OrdinalIgnoreCase) || name.Contains("Mono", StringComparison.OrdinalIgnoreCase))
            return "Courier New";
        if (name.Contains("Arial", StringComparison.OrdinalIgnoreCase) || name.Contains("Helvetica", StringComparison.OrdinalIgnoreCase))
            return "Arial";
        if (name.Contains("Georgia", StringComparison.OrdinalIgnoreCase))
            return "Georgia";
        if (name.Contains("Verdana", StringComparison.OrdinalIgnoreCase))
            return "Verdana";

        return "Calibri";
    }

    private static string ExtractHexColor(IColor? color)
    {
        if (color == null) return "000000";
        var (r, g, b) = color.ToRGBValues();
        byte rb = (byte)Math.Clamp((int)Math.Round(r * 255), 0, 255);
        byte gb = (byte)Math.Clamp((int)Math.Round(g * 255), 0, 255);
        byte bb = (byte)Math.Clamp((int)Math.Round(b * 255), 0, 255);
        return $"{rb:X2}{gb:X2}{bb:X2}";
    }

    private static void AppendPdfImageToBody(
        MainDocumentPart mainPart,
        Body body,
        IPdfImage pdfImg,
        double maxWidthPts,
        ref uint imageCounter)
    {
        try
        {
            byte[]? imgBytes = null;
            PartTypeInfo partType = ImagePartType.Png;

            if (pdfImg.TryGetPng(out var pngBytes) && pngBytes != null && pngBytes.Length > 0)
            {
                imgBytes = pngBytes;
                partType = ImagePartType.Png;
            }
            else
            {
                imgBytes = pdfImg.RawBytes.ToArray();
                partType = ImagePartType.Jpeg;
            }

            if (imgBytes == null || imgBytes.Length == 0) return;

            var imagePart = mainPart.AddImagePart(partType);
            using (var ms = new MemoryStream(imgBytes))
            {
                imagePart.FeedData(ms);
            }

            string relId = mainPart.GetIdOfPart(imagePart);
            double displayWidthPts = Math.Min(maxWidthPts, Math.Max(40, pdfImg.Bounds.Width));
            double aspect = pdfImg.Bounds.Width > 0 ? (pdfImg.Bounds.Height / pdfImg.Bounds.Width) : 0.75;
            long widthEmu = (long)(displayWidthPts * 12700);
            long heightEmu = (long)(widthEmu * aspect);

            body.Append(CreateImageParagraph(relId, widthEmu, heightEmu, imageCounter++));
        }
        catch { }
    }

    private static Paragraph CreateImageParagraph(string relationshipId, long widthEmu, long heightEmu, uint docPrId)
    {
        var element = new Drawing(
            new DW.Inline(
                new DW.Extent { Cx = widthEmu, Cy = heightEmu },
                new DW.EffectExtent { LeftEdge = 0L, TopEdge = 0L, RightEdge = 0L, BottomEdge = 0L },
                new DW.DocProperties { Id = docPrId, Name = $"Image_{docPrId}" },
                new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }),
                new A.Graphic(
                    new A.GraphicData(
                        new PIC.Picture(
                            new PIC.NonVisualPictureProperties(
                                new PIC.NonVisualDrawingProperties { Id = docPrId, Name = $"Img_{docPrId}.png" },
                                new PIC.NonVisualPictureDrawingProperties()),
                            new PIC.BlipFill(
                                new A.Blip { Embed = relationshipId },
                                new A.Stretch(new A.FillRectangle())),
                            new PIC.ShapeProperties(
                                new A.Transform2D(
                                    new A.Offset { X = 0L, Y = 0L },
                                    new A.Extents { Cx = widthEmu, Cy = heightEmu }),
                                new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle })))
                    { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" }))
            {
                DistanceFromTop = 0U,
                DistanceFromBottom = 0U,
                DistanceFromLeft = 0U,
                DistanceFromRight = 0U
            });

        return new Paragraph(new Run(element));
    }
}