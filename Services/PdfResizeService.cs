using PdfSharpCore.Drawing;
using PdfSharpCore.Pdf;
using PdfSharpCore.Pdf.IO;
using Aspose.Pdf;
using Aspose.Pdf.Optimization;
namespace AllInOne.Services;

public class PdfResizeService
{
    public byte[] ResizeByPercent(Stream input, int scalePercent)
    {
        if (scalePercent <= 0) scalePercent = 100;
        double factor = scalePercent / 100.0;
        using var src = PdfReader.Open(input, PdfDocumentOpenMode.Import);
        using var outDoc = new PdfDocument();

        for (int i = 0; i < src.PageCount; i++)
        {
            var srcPage = src.Pages[i];
            var newPage = outDoc.AddPage(srcPage);
            double w = srcPage.Width.Point * factor;
            double h = srcPage.Height.Point * factor;
            var rect = new XRect(0, 0, w, h);
            newPage.MediaBox = new PdfRectangle(rect);
            newPage.CropBox = new PdfRectangle(rect);
        }

        using var ms = new MemoryStream();
        outDoc.Save(ms, false);
        return ms.ToArray();
    }

    public byte[] ResizeToTargetKb(Stream input, int targetKb)
    {
        byte[] original;
        using (var mem = new MemoryStream()) { input.CopyTo(mem); original = mem.ToArray(); }
        int targetBytes = Math.Max(10, targetKb) * 1024;

        var passes = new (int quality, int dpi)[] { (60, 150), (35, 100), (20, 72) };
        foreach (var (quality, dpi) in passes)
        {
            using var src = new MemoryStream(original);
            var doc = new Aspose.Pdf.Document(src);
            var opts = new OptimizationOptions { RemoveUnusedObjects = true, RemoveUnusedStreams = true, LinkDuplicateStreams = true };
            opts.ImageCompressionOptions.CompressImages = true;
            opts.ImageCompressionOptions.ImageQuality = quality;
            opts.ImageCompressionOptions.ResizeImages = true;
            opts.ImageCompressionOptions.MaxResolution = dpi;

            doc.OptimizeResources(opts);
            using var ms = new MemoryStream();
            doc.Save(ms);
            if (ms.Length <= targetBytes) return ms.ToArray();
        }

        using (var src = new MemoryStream(original))
        {
            var doc = new Aspose.Pdf.Document(src);
            var opts = new OptimizationOptions();
            opts.ImageCompressionOptions.CompressImages = true;
            opts.ImageCompressionOptions.ImageQuality = 20;
            doc.OptimizeResources(opts);
            using var ms = new MemoryStream();
            doc.Save(ms);
            return ms.ToArray();
        }
    }
}