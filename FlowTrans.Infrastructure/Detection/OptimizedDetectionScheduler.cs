using System.Drawing;
using System.Runtime.Versioning;
using FlowTrans.Core.Caching;
using FlowTrans.Core.Configuration;
using FlowTrans.Core.Detection;
using FlowTrans.Core.Translation;
using FlowTrans.Infrastructure.Detection;
using FlowTrans.Infrastructure.Diagnostics;
using Microsoft.Extensions.Logging;

namespace FlowTrans.Infrastructure.Detection;

/// <summary>
/// V1.0 优化版检测调度器 — 在原版基础上增加了：
/// 1. BitmapPool 对象池减少 GC
/// 2. PerformanceMonitor 性能诊断
/// 3. 更详细的错误处理和降级日志
/// </summary>
[SupportedOSPlatform("windows10.0.19041.0")]
public class OptimizedDetectionScheduler : IDetectionScheduler, IDisposable
{
    private readonly IOcrService _ocrService;
    private readonly ITextCapture[] _textCaptures;
    private readonly ILanguageDetector _languageDetector;
    private readonly TranslationService _translationService;
    private readonly ICacheService _cacheService;
    private readonly IConfigManager _configManager;
    private readonly RegionManager _regionManager;
    private readonly ScreenCaptureService _screenCapture;
    private readonly BitmapPool _bitmapPool;
    private readonly PerformanceMonitor _perf;
    private readonly ILogger<OptimizedDetectionScheduler> _logger;

    private Timer? _timer;
    private bool _isRunning;
    private bool _isPaused;
    private DetectionState _state = DetectionState.Idle;
    private int _consecutiveErrors;

    public DetectionState State => _state;
    public bool IsRunning => _isRunning;

    /// <summary>
    /// 翻译结果事件（委托给 IDetectionScheduler 兼容接口）
    /// </summary>
    public event EventHandler<DetectionResult>? TranslationReady;

    public OptimizedDetectionScheduler(
        IOcrService ocrService,
        IEnumerable<ITextCapture> textCaptures,
        ILanguageDetector languageDetector,
        TranslationService translationService,
        ICacheService cacheService,
        IConfigManager configManager,
        RegionManager regionManager,
        ScreenCaptureService screenCapture,
        BitmapPool bitmapPool,
        PerformanceMonitor perf,
        ILogger<OptimizedDetectionScheduler> logger)
    {
        _ocrService = ocrService;
        _textCaptures = textCaptures.OrderByDescending(tc => tc.CaptureMethod switch
        {
            "UIA" => 3, "MSAA" => 2, "Win32Hook" => 1, _ => 0
        }).ToArray();
        _languageDetector = languageDetector;
        _translationService = translationService;
        _cacheService = cacheService;
        _configManager = configManager;
        _regionManager = regionManager;
        _screenCapture = screenCapture;
        _bitmapPool = bitmapPool;
        _perf = perf;
        _logger = logger;
    }

    public void Start()
    {
        if (_isRunning) return;
        var interval = _configManager.CurrentConfig.DetectionIntervalMs;
        _timer = new Timer(OnTick, null, interval, interval);
        _isRunning = true;
        _logger.LogInformation("OptimizedDetectionScheduler started. Interval={Interval}ms", interval);
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
        _isRunning = false;
    }

    public void SetPaused(bool paused) => _isPaused = paused;

    private async void OnTick(object? _)
    {
        if (_isPaused || !_isRunning) return;

        try
        {
            // 连续错误过多时，降低频率
            if (_consecutiveErrors > 10)
            {
                _logger.LogWarning("{Count} consecutive errors, slowing tick rate", _consecutiveErrors);
                await Task.Delay(2000);
            }

            foreach (var region in _regionManager.Regions.Where(r => r.IsEnabled))
            {
                await ProcessRegionAsync(region);
            }

            _consecutiveErrors = 0;

            // 每 60 秒输出一次性能摘要
            if (DateTime.UtcNow.Second % 60 == 0)
                _perf.LogSummary();
        }
        catch (Exception ex)
        {
            _consecutiveErrors++;
            _logger.LogError(ex, "Scheduler tick error ({Consecutive}/10)", _consecutiveErrors);
        }
    }

    private async Task ProcessRegionAsync(CaptureRegion region)
    {
        string? sourceText = null;
        var lines = new List<OcrLine>();
        var config = _configManager.CurrentConfig;

        // Hook
        if (config.UseHookFirst)
        {
            var centerX = region.X + region.Width / 2;
            var centerY = region.Y + region.Height / 2;

            var captured = false;
            foreach (var capture in _textCaptures)
            {
                try
                {
                    if (capture.TryCapture(centerX, centerY, out var hookResult) &&
                        !string.IsNullOrWhiteSpace(hookResult.Text))
                    {
                        sourceText = hookResult.Text.Trim();
                        _perf.RecordHookSuccess();
                        captured = true;
                        break;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Hook[{Method}] exception", capture.CaptureMethod);
                }
            }

            if (!captured)
                _perf.RecordOcrFallback();
        }

        // OCR 降级（使用对象池）
        if (string.IsNullOrWhiteSpace(sourceText))
        {
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var bitmap = _bitmapPool.Rent(region.Width, region.Height);

                try
                {
                    using var graphics = System.Drawing.Graphics.FromImage(bitmap);
                    graphics.CopyFromScreen(region.X, region.Y, 0, 0,
                        new System.Drawing.Size(region.Width, region.Height),
                        System.Drawing.CopyPixelOperation.SourceCopy);

                    var bytes = _screenCapture.BitmapToBytes(bitmap);
                    var ocrResult = await _ocrService.RecognizeAsync(bytes, region.Width, region.Height);
                    sourceText = ocrResult.Text;
                    lines = ocrResult.Lines;
                }
                finally
                {
                    _bitmapPool.Return(bitmap);
                }

                sw.Stop();
                _perf.RecordOcr(sw.ElapsedMilliseconds);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "OCR failed for region {Id}", region.Id);
                return;
            }
        }

        if (string.IsNullOrWhiteSpace(sourceText)) return;

        // 去重
        if (sourceText == region.LastRecognizedText) return;
        region.LastRecognizedText = sourceText;

        // 语言检测
        var sourceLang = _languageDetector.Detect(sourceText);
        if (sourceLang == "unknown") return;
        var targetLang = sourceLang == "zh" ? "en" : "zh";

        // 翻译
        var sw2 = System.Diagnostics.Stopwatch.StartNew();
        string? translatedText;
        bool fromCache;

        var cached = _cacheService.Get(sourceText, sourceLang, targetLang);
        if (cached != null)
        {
            translatedText = cached;
            fromCache = true;
            _perf.RecordCacheHit();
        }
        else
        {
            _perf.RecordCacheMiss();
            var translateResult = await _translationService.TranslateAsync(sourceText, sourceLang, targetLang);
            translatedText = translateResult.TranslatedText;

            if (!translatedText.StartsWith("[翻译失败]"))
            {
                _cacheService.Set(sourceText, sourceLang, targetLang, translatedText, translateResult.EngineName);
            }
            fromCache = false;
        }

        sw2.Stop();
        _perf.RecordTranslation(sw2.ElapsedMilliseconds);

        region.LastTranslatedText = translatedText;

        TranslationReady?.Invoke(this, new DetectionResult
        {
            SourceText = sourceText,
            TranslatedText = translatedText,
            SourceLanguage = sourceLang,
            TargetLanguage = targetLang,
            Lines = lines,
            RegionId = region.Id,
            FromCache = fromCache,
            TotalElapsedMs = sw2.ElapsedMilliseconds
        });
    }

    public void Dispose()
    {
        _timer?.Dispose();
    }
}
