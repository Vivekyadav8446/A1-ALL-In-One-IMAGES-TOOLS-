using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Presentation;
using PDFtoImage;
using SkiaSharp;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace AllInOne.Services;

public class PptPdfService
{
    private readonly LibreOfficeRunner _lo;

    public PptPdfService(LibreOfficeRunner lo)
    {
        _lo = lo;
    }

    public byte[] PptToPdf(Stream pptStream, string inputExtension = ".pptx", bool highQuality = true)
    {
        string safeExt = string.IsNullOrWhiteSpace(inputExtension) ? ".pptx" : inputExtension;
        return _lo.ConvertFile(pptStream, safeExt, "pdf:impress_pdf_Export", highQuality: highQuality);
    }

    public byte[] PdfToPpt(Stream pdfStream, bool highQuality = true)
    {
        using var inputMs = new MemoryStream();
        pdfStream.CopyTo(inputMs);
        byte[] pdfBytes = inputMs.ToArray();

        int dpi = highQuality ? 280 : 140;
        int jpegQuality = highQuality ? 96 : 75;
        int pageCount = Conversion.GetPageCount(pdfBytes);

        using var outMs = new MemoryStream();
        using (var presDoc = PresentationDocument.Create(outMs, PresentationDocumentType.Presentation, true))
        {
            var presPart = presDoc.AddPresentationPart();
            presPart.Presentation = new Presentation();

            var slideMasterPart = presPart.AddNewPart<SlideMasterPart>();
            var slideLayoutPart = slideMasterPart.AddNewPart<SlideLayoutPart>();
            slideLayoutPart.SlideLayout = new SlideLayout(new CommonSlideData(new ShapeTree(
                new P.NonVisualGroupShapeProperties(
                    new P.NonVisualDrawingProperties { Id = 1U, Name = "" },
                    new P.NonVisualGroupShapeDrawingProperties(),
                    new ApplicationNonVisualDrawingProperties()),
                new GroupShapeProperties(new A.TransformGroup()))));
            slideLayoutPart.SlideLayout.Save();

            slideMasterPart.SlideMaster = new SlideMaster(
                new CommonSlideData(new ShapeTree(
                    new P.NonVisualGroupShapeProperties(
                        new P.NonVisualDrawingProperties { Id = 1U, Name = "" },
                        new P.NonVisualGroupShapeDrawingProperties(),
                        new ApplicationNonVisualDrawingProperties()),
                    new GroupShapeProperties(new A.TransformGroup()))),
                new SlideLayoutIdList(new SlideLayoutId
                {
                    Id = 2147483649U,
                    RelationshipId = slideMasterPart.GetIdOfPart(slideLayoutPart)
                }));
            slideMasterPart.SlideMaster.Save();

            long slideWidthEmu = 12192000L;
            long slideHeightEmu = 6858000L;

            var slideIdList = new SlideIdList();
            uint slideIdCounter = 256U;

            for (int i = 0; i < pageCount; i++)
            {
                using var bitmap = Conversion.ToImage(pdfBytes, page: i, options: new RenderOptions(Dpi: dpi));
                using var skImg = SKImage.FromBitmap(bitmap);
                using var encoded = skImg.Encode(SKEncodedImageFormat.Jpeg, jpegQuality);
                byte[] imgBytes = encoded.ToArray();

                var slidePart = presPart.AddNewPart<SlidePart>();
                var imgPart = slidePart.AddImagePart(ImagePartType.Jpeg);
                using (var imgStream = new MemoryStream(imgBytes))
                {
                    imgPart.FeedData(imgStream);
                }

                string imgRelId = slidePart.GetIdOfPart(imgPart);

                double imgAspect = (double)bitmap.Width / bitmap.Height;
                double slideAspect = (double)slideWidthEmu / slideHeightEmu;

                long picW, picH, offsetX, offsetY;
                if (imgAspect > slideAspect)
                {
                    picW = slideWidthEmu;
                    picH = (long)(slideWidthEmu / imgAspect);
                    offsetX = 0L;
                    offsetY = (slideHeightEmu - picH) / 2L;
                }
                else
                {
                    picH = slideHeightEmu;
                    picW = (long)(slideHeightEmu * imgAspect);
                    offsetX = (slideWidthEmu - picW) / 2L;
                    offsetY = 0L;
                }

                var pic = new P.Picture(
                    new P.NonVisualPictureProperties(
                        new P.NonVisualDrawingProperties { Id = 2U, Name = $"SlideImage_{i + 1}" },
                        new P.NonVisualPictureDrawingProperties(new A.PictureLocks { NoChangeAspect = true }),
                        new ApplicationNonVisualDrawingProperties()),
                    new P.BlipFill(
                        new A.Blip { Embed = imgRelId },
                        new A.Stretch(new A.FillRectangle())),
                    new P.ShapeProperties(
                        new A.Transform2D(
                            new A.Offset { X = offsetX, Y = offsetY },
                            new A.Extents { Cx = picW, Cy = picH }),
                        new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle }));

                slidePart.Slide = new Slide(new CommonSlideData(new ShapeTree(
                    new P.NonVisualGroupShapeProperties(
                        new P.NonVisualDrawingProperties { Id = 1U, Name = "" },
                        new P.NonVisualGroupShapeDrawingProperties(),
                        new ApplicationNonVisualDrawingProperties()),
                    new GroupShapeProperties(new A.TransformGroup()),
                    pic)));
                slidePart.Slide.Save();

                slidePart.AddPart(slideLayoutPart);

                slideIdList.Append(new SlideId
                {
                    Id = slideIdCounter++,
                    RelationshipId = presPart.GetIdOfPart(slidePart)
                });
            }

            presPart.Presentation.Append(
                new SlideMasterIdList(new SlideMasterId
                {
                    Id = 2147483648U,
                    RelationshipId = presPart.GetIdOfPart(slideMasterPart)
                }),
                slideIdList,
                new SlideSize { Cx = (int)slideWidthEmu, Cy = (int)slideHeightEmu, Type = SlideSizeValues.Screen16x9 },
                new NotesSize { Cx = 6858000, Cy = 9144000 });

            presPart.Presentation.Save();
        }

        return outMs.ToArray();
    }
}