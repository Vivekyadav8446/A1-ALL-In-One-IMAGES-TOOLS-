using Aspose.Words;
using Aspose.Words.Drawing;
using System.Drawing;
using System.Drawing.Imaging;
namespace AllInOne.Services;

public class WordResizeService
{
    public byte[] ResizeToTargetKb(Stream input, int targetKb)
    {
        int targetBytes = Math.Max(10, targetKb) * 1024;
        byte[] original;
        using (var mem = new MemoryStream()) { input.CopyTo(mem); original = mem.ToArray(); }

        foreach (int quality in new[] { 95, 85, 75, 60, 45, 30, 20, 10 })
        {
            using var src = new MemoryStream(original);
            var doc = new Document(src);
            CompressImages(doc, quality);
            using var ms = new MemoryStream();
            doc.Save(ms, SaveFormat.Docx);
            if (ms.Length <= targetBytes) return ms.ToArray();
        }

        using (var src = new MemoryStream(original))
        {
            var doc = new Document(src);
            CompressImages(doc, 10);
            using var fallback = new MemoryStream();
            doc.Save(fallback, SaveFormat.Docx);
            return fallback.ToArray();
        }
    }

    private static void CompressImages(Document doc, int jpegQuality)
    {
        foreach (Shape shape in doc.GetChildNodes(NodeType.Shape, true))
        {
            if (!shape.HasImage) continue;
            try
            {
                using var srcStream = shape.ImageData.ToStream();
                using var srcBmp = new Bitmap(srcStream);
                using var outStream = new MemoryStream();
                var codec = ImageCodecInfo.GetImageDecoders().FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);
                if (codec == null) continue;

                using var encParams = new EncoderParameters(1);
                encParams.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, jpegQuality);

                using var rgb = new Bitmap(srcBmp.Width, srcBmp.Height, PixelFormat.Format24bppRgb);
                using (var g = Graphics.FromImage(rgb)) { g.Clear(Color.White); g.DrawImage(srcBmp, 0, 0, srcBmp.Width, srcBmp.Height); }
                rgb.Save(outStream, codec, encParams);
                outStream.Position = 0;
                shape.ImageData.SetImage(outStream);
            }
            catch { }
        }
    }
}