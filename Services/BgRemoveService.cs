using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using OnnxSessionOptions = Microsoft.ML.OnnxRuntime.SessionOptions;

namespace AllInOne.Services;

public class BgRemoveService : IDisposable
{
    private readonly string _modelsDir;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private InferenceSession? _session;
    private string _inputName = "input.1";

    private const int ModelSize = 320;
    private const int Max2XDimensionPx = 6000;

    private static readonly string[] ModelDownloadUrls =
    {
        "https://github.com/danielgatis/rembg/releases/download/v0.0.0/u2netp.onnx",
        "https://huggingface.co/tomjackson2023/rembg/resolve/main/u2netp.onnx"
    };

    public BgRemoveService(IWebHostEnvironment env)
    {
        _modelsDir = Path.Combine(env.ContentRootPath, "App_Data", "models");
        Directory.CreateDirectory(_modelsDir);
        TryLoadExistingSession();
    }

    private bool TryLoadExistingSession()
    {
        if (_session != null) return true;

        string[] candidates =
        {
            Path.Combine(_modelsDir, "u2net.onnx"),
            Path.Combine(_modelsDir, "u2netp.onnx"),
            Path.Combine(_modelsDir, "silueta.onnx")
        };

        string? modelPath = candidates.FirstOrDefault(f => File.Exists(f) && new FileInfo(f).Length > 1_000_000);
        if (modelPath == null) return false;

        var opts = new OnnxSessionOptions
        {
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL
        };
        _session = new InferenceSession(modelPath, opts);
        _inputName = _session.InputMetadata.Keys.First();
        return true;
    }

    private async Task EnsureModelReadyAsync(CancellationToken ct = default)
    {
        if (_session != null) return;

        await _initLock.WaitAsync(ct);
        try
        {
            if (TryLoadExistingSession()) return;

            string targetPath = Path.Combine(_modelsDir, "u2netp.onnx");
            string tempPath = targetPath + ".downloading";

            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("AllInOne-BgRemover/1.0");

            Exception? lastError = null;
            foreach (var url in ModelDownloadUrls)
            {
                try
                {
                    using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
                    response.EnsureSuccessStatusCode();

                    await using (var netStream = await response.Content.ReadAsStreamAsync(ct))
                    await using (var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        await netStream.CopyToAsync(fileStream, ct);
                    }

                    if (new FileInfo(tempPath).Length > 1_000_000)
                    {
                        if (File.Exists(targetPath)) File.Delete(targetPath);
                        File.Move(tempPath, targetPath);
                        if (TryLoadExistingSession()) return;
                    }
                }
                catch (Exception ex)
                {
                    lastError = ex;
                    try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                }
            }

            throw new InvalidOperationException(
                $"Unable to download 'u2netp.onnx' automatically ({lastError?.Message}). " +
                $"Please download 'u2netp.onnx' from https://github.com/danielgatis/rembg/releases/download/v0.0.0/u2netp.onnx " +
                $"and place it inside '{_modelsDir}'.");
        }
        finally
        {
            _initLock.Release();
        }
    }

    public async Task<(byte[] NormalBytes, byte[] HighBytes)> RemoveBackgroundBothAsync(
        Stream inputStream,
        CancellationToken ct = default)
    {
        await EnsureModelReadyAsync(ct);

        if (inputStream.CanSeek)
            inputStream.Position = 0;

        using var sourceImage = await Image.LoadAsync<Rgba32>(inputStream, ct);
        sourceImage.Mutate(x => x.AutoOrient());

        // Run AI inference once on the source image
        using var baseMask = PredictMaskWithOnnx(sourceImage);

        // 1. Standard 1X Transparent PNG
        using var normalImg = sourceImage.Clone();
        using var normalMask = baseMask.Clone();
        normalImg.Mutate(ctx => ctx.GaussianSharpen(0.45f));
        byte[] normalBytes = CompositeCutout(normalImg, normalMask, "transparent", highQuality: false);

        // 2. High Quality 2X Enhanced Transparent PNG
        using var highImg = sourceImage.Clone();
        using var highMask = baseMask.Clone();
        int targetW = Math.Min(highImg.Width * 2, Max2XDimensionPx);
        int targetH = Math.Min(highImg.Height * 2, Max2XDimensionPx);
        if (targetW > highImg.Width && targetH > highImg.Height)
        {
            highImg.Mutate(ctx => ctx
                .Resize(targetW, targetH, KnownResamplers.Lanczos3)
                .GaussianSharpen(0.85f));
            highMask.Mutate(ctx => ctx.Resize(targetW, targetH, KnownResamplers.Bicubic));
        }
        byte[] highBytes = CompositeCutout(highImg, highMask, "transparent", highQuality: true);

        return (normalBytes, highBytes);
    }

    private static byte[] CompositeCutout(
        Image<Rgba32> image,
        Image<L8> alphaMask,
        string bgColorHex,
        bool highQuality)
    {
        Rgba32 avgBgRgb = EstimateBorderRgb(image);
        bool useSolidBackdrop = !string.IsNullOrWhiteSpace(bgColorHex) &&
                                !bgColorHex.Equals("transparent", StringComparison.OrdinalIgnoreCase);
        Rgba32 fillBg = useSolidBackdrop ? ParseHexColor(bgColorHex) : new Rgba32(0, 0, 0, 0);

        int fullW = image.Width;
        int fullH = image.Height;

        image.ProcessPixelRows(alphaMask, (imgAcc, maskAcc) =>
        {
            for (int y = 0; y < fullH; y++)
            {
                var imgRow = imgAcc.GetRowSpan(y);
                var maskRow = maskAcc.GetRowSpan(y);

                for (int x = 0; x < fullW; x++)
                {
                    float rawA = maskRow[x].PackedValue / 255f;
                    float a = Math.Clamp((rawA - 0.15f) / 0.70f, 0f, 1f);
                    a = a * a * (3f - 2f * a);

                    if (a <= 0.01f)
                    {
                        imgRow[x] = fillBg;
                        continue;
                    }

                    Rgba32 px = imgRow[x];
                    byte r = px.R;
                    byte g = px.G;
                    byte b = px.B;

                    if (a < 0.95f)
                    {
                        float invA = 1f / Math.Max(0.35f, a);
                        r = (byte)Math.Clamp(Math.Round((px.R - avgBgRgb.R * (1f - a)) * invA), 0, 255);
                        g = (byte)Math.Clamp(Math.Round((px.G - avgBgRgb.G * (1f - a)) * invA), 0, 255);
                        b = (byte)Math.Clamp(Math.Round((px.B - avgBgRgb.B * (1f - a)) * invA), 0, 255);
                    }

                    if (useSolidBackdrop)
                    {
                        byte outR = (byte)Math.Round(r * a + fillBg.R * (1f - a));
                        byte outG = (byte)Math.Round(g * a + fillBg.G * (1f - a));
                        byte outB = (byte)Math.Round(b * a + fillBg.B * (1f - a));
                        imgRow[x] = new Rgba32(outR, outG, outB, 255);
                    }
                    else
                    {
                        byte outA = (byte)Math.Clamp(Math.Round(px.A * a), 0, 255);
                        imgRow[x] = new Rgba32(r, g, b, outA);
                    }
                }
            }
        });

        using var outMs = new MemoryStream();
        var encoder = new PngEncoder
        {
            ColorType = PngColorType.RgbWithAlpha,
            CompressionLevel = highQuality ? PngCompressionLevel.BestSpeed : PngCompressionLevel.BestCompression
        };
        image.SaveAsPng(outMs, encoder);
        return outMs.ToArray();
    }

    private Image<L8> PredictMaskWithOnnx(Image<Rgba32> source)
    {
        using var resized = source.Clone(ctx => ctx.Resize(ModelSize, ModelSize, KnownResamplers.Bicubic));

        var inputTensor = new DenseTensor<float>(new[] { 1, 3, ModelSize, ModelSize });

        const float meanR = 0.485f, meanG = 0.456f, meanB = 0.406f;
        const float stdR = 0.229f, stdG = 0.224f, stdB = 0.225f;

        resized.ProcessPixelRows(accessor =>
        {
            for (int y = 0; y < ModelSize; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (int x = 0; x < ModelSize; x++)
                {
                    Rgba32 p = row[x];
                    inputTensor[0, 0, y, x] = ((p.R / 255f) - meanR) / stdR;
                    inputTensor[0, 1, y, x] = ((p.G / 255f) - meanG) / stdG;
                    inputTensor[0, 2, y, x] = ((p.B / 255f) - meanB) / stdB;
                }
            }
        });

        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor(_inputName, inputTensor)
        };

        using var results = _session!.Run(inputs);
        var outputTensor = results.First().AsTensor<float>();

        float minVal = float.MaxValue;
        float maxVal = float.MinValue;
        foreach (float v in outputTensor)
        {
            if (v < minVal) minVal = v;
            if (v > maxVal) maxVal = v;
        }
        float range = Math.Max(1e-6f, maxVal - minVal);

        var maskSmall = new Image<L8>(ModelSize, ModelSize);
        maskSmall.ProcessPixelRows(accessor =>
        {
            for (int y = 0; y < ModelSize; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (int x = 0; x < ModelSize; x++)
                {
                    float norm = (outputTensor[0, 0, y, x] - minVal) / range;
                    row[x] = new L8((byte)Math.Clamp(Math.Round(norm * 255f), 0, 255));
                }
            }
        });

        maskSmall.Mutate(ctx => ctx
            .Resize(source.Width, source.Height, KnownResamplers.Bicubic)
            .GaussianBlur(0.8f));

        return maskSmall;
    }

    private static Rgba32 EstimateBorderRgb(Image<Rgba32> image)
    {
        long r = 0, g = 0, b = 0, count = 0;
        int w = image.Width;
        int h = image.Height;
        int stepX = Math.Max(1, w / 30);
        int stepY = Math.Max(1, h / 30);

        for (int x = 0; x < w; x += stepX)
        {
            var top = image[x, 0];
            var bot = image[x, h - 1];
            r += top.R + bot.R;
            g += top.G + bot.G;
            b += top.B + bot.B;
            count += 2;
        }
        for (int y = 0; y < h; y += stepY)
        {
            var left = image[0, y];
            var right = image[w - 1, y];
            r += left.R + right.R;
            g += left.G + right.G;
            b += left.B + right.B;
            count += 2;
        }

        if (count == 0) return new Rgba32(255, 255, 255, 255);
        return new Rgba32((byte)(r / count), (byte)(g / count), (byte)(b / count), 255);
    }

    private static Rgba32 ParseHexColor(string hex)
    {
        string clean = hex.Trim().TrimStart('#');
        if (clean.Length == 6 &&
            byte.TryParse(clean[..2], System.Globalization.NumberStyles.HexNumber, null, out byte r) &&
            byte.TryParse(clean[2..4], System.Globalization.NumberStyles.HexNumber, null, out byte g) &&
            byte.TryParse(clean[4..6], System.Globalization.NumberStyles.HexNumber, null, out byte b))
        {
            return new Rgba32(r, g, b, 255);
        }
        return new Rgba32(255, 255, 255, 255);
    }

    public void Dispose()
    {
        _session?.Dispose();
        _initLock.Dispose();
    }
}