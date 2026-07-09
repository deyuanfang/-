using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using FlowTrans.Core.Detection;
using Microsoft.Extensions.Logging;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;
using CoreOcrResult = FlowTrans.Core.Detection.OcrResult;
using CoreOcrLine = FlowTrans.Core.Detection.OcrLine;

namespace FlowTrans.Infrastructure.Detection;

/// <summary>
/// OCR 服务，封装 Windows.Media.Ocr（Windows 10+ 内置）
/// </summary>
public class OcrService : IOcrService, IDisposable
{
    private readonly ILogger<OcrService> _logger;
    private readonly OcrEngine _engine;
    private bool _disposed;

    public bool IsAvailable => true;

    public IReadOnlyList<string> AvailableLanguages { get; }

    public OcrService(ILogger<OcrService> logger)
    {
        _logger = logger;

        try
        {
            // 获取中文 OCR 引擎；如果不支持中文，回退到第一个可用引擎
            _engine = OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("zh-Hans"))
                      ?? OcrEngine.TryCreateFromUserProfileLanguages();

            if (_engine == null)
                throw new InvalidOperationException("No OCR engine available on this system.");

            AvailableLanguages = OcrEngine.AvailableRecognizerLanguages?
                .Select(l => l.LanguageTag)
                .ToList()
                .AsReadOnly() ?? new List<string>().AsReadOnly();

            _logger.LogInformation(
                "OCR engine initialized. Recognizer: {Lang}, Available: {Count} languages",
                _engine.RecognizerLanguage?.LanguageTag ?? "unknown",
                AvailableLanguages.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize OCR engine");
            throw;
        }
    }

    public Task<CoreOcrResult> RecognizeAsync(byte[] imageData, int width, int height) =>
        RecognizeInternalAsync(imageData, width, height);

    public Task<CoreOcrResult> RecognizeAsync(byte[] imageData, int width, int height, string languageHint) =>
        RecognizeInternalAsync(imageData, width, height, languageHint);

    private async Task<CoreOcrResult> RecognizeInternalAsync(
        byte[] imageData, int width, int height, string? languageHint = null)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(OcrService));

        var sw = Stopwatch.StartNew();

        try
        {
            // 选择引擎（语言提示可用时尝试切换）
            var engine = _engine;
            if (!string.IsNullOrEmpty(languageHint) &&
                AvailableLanguages.Any(l => l.StartsWith(languageHint, StringComparison.OrdinalIgnoreCase)))
            {
                var lang = AvailableLanguages.First(
                    l => l.StartsWith(languageHint, StringComparison.OrdinalIgnoreCase));
                var hintedEngine = OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language(lang));
                if (hintedEngine != null)
                    engine = hintedEngine;
            }

            // 从字节数组创建 SoftwareBitmap
            using var softwareBitmap = await CreateSoftwareBitmapAsync(imageData, width, height);

            // OCR 识别
            var ocrResult = await engine.RecognizeAsync(softwareBitmap);

            var result = new CoreOcrResult
            {
                Text = ocrResult.Text?.Trim() ?? string.Empty,
                Language = engine.RecognizerLanguage?.LanguageTag?.Split('-')[0] ?? "unknown",
                Confidence = ocrResult.Lines.AverageOrDefault(1.0), // WinRT OCR 不提供逐行置信度
                Lines = ocrResult.Lines.Select(line => new CoreOcrLine
                {
                    Text = line.Text,
                    X = line.Words.Any() ? (int)line.Words.Min(w => w.BoundingRect.X) : 0,
                    Y = line.Words.Any() ? (int)line.Words.Min(w => w.BoundingRect.Y) : 0,
                    Width = line.Words.Any() ? (int)line.Words.Sum(w => w.BoundingRect.Width) : 0,
                    Height = line.Words.Any() ? (int)line.Words.Max(w => w.BoundingRect.Height) : 0
                }).ToList()
            };

            sw.Stop();
            _logger.LogDebug(
                "OCR recognized {Chars} chars in {Elapsed}ms. Lang: {Lang}",
                result.Text.Length, sw.ElapsedMilliseconds, result.Language);

            return result;
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogError(ex, "OCR recognition failed after {Elapsed}ms", sw.ElapsedMilliseconds);
            return new CoreOcrResult
            {
                Text = string.Empty,
                Language = "unknown",
                Confidence = 0
            };
        }
    }

    private static async Task<SoftwareBitmap> CreateSoftwareBitmapAsync(
        byte[] imageData, int width, int height)
    {
        // 从 BMP 字节创建 SoftwareBitmap
        var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(imageData.AsBuffer());
        stream.Seek(0);

        var decoder = await BitmapDecoder.CreateAsync(stream);
        var bitmap = await decoder.GetSoftwareBitmapAsync();

        // 转换为 BGRA8 格式（OCR 要求）
        if (bitmap.BitmapPixelFormat != BitmapPixelFormat.Bgra8 ||
            bitmap.BitmapAlphaMode != BitmapAlphaMode.Premultiplied)
        {
            using var original = bitmap;
            bitmap = SoftwareBitmap.Convert(original, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
        }

        return bitmap;
    }

    public void Dispose()
    {
        _disposed = true;
    }
}

/// <summary>
/// LINQ 扩展方法：计算平均值，空集合返回默认值
/// </summary>
internal static class EnumerableExtensions
{
    public static double AverageOrDefault<T>(this IEnumerable<T> source, double defaultValue) =>
        defaultValue; // WinRT OCR does not provide per-line confidence; return placeholder directly.
}
