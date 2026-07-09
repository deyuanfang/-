using System.Diagnostics;
using System.Threading;
using FlowTrans.Core.Caching;
using FlowTrans.Core.Configuration;
using FlowTrans.Core.Detection;
using FlowTrans.Core.Rendering;
using FlowTrans.Core.Translation;
using Microsoft.Extensions.Logging;

namespace FlowTrans.Infrastructure.Detection;

/// <summary>
/// 检测调度器实现：协调 OCR/Hook → 语言检测 → 翻译 → 缓存 → 覆盖层渲染 全链路。
/// 通过定时器驱动检测周期，管理状态机，实现智能模式（Hook 优先 + OCR 降级）。
/// </summary>
public class DetectionScheduler : IDetectionScheduler, IDisposable
{
    private readonly IOcrService _ocrService;
    private readonly ITextCapture[] _textCaptures; // [UIA, MSAA, Win32]
    private readonly ILanguageDetector _languageDetector;
    private readonly TranslationService _translationService;
    private readonly ICacheService _cacheService;
    private readonly IConfigManager _configManager;
    private readonly RegionManager _regionManager;
    private readonly ScreenCaptureService _screenCapture;
    private readonly ILogger<DetectionScheduler> _logger;

    private Timer? _timer;
    private bool _isRunning;
    private bool _isPaused;
    private DetectionState _state = DetectionState.Idle;
    private readonly object _stateLock = new();

    public DetectionState State => _state;
    public bool IsRunning => _isRunning;

    public event EventHandler<DetectionResult>? TranslationReady;

    public DetectionScheduler(
        IOcrService ocrService,
        IEnumerable<ITextCapture> textCaptures,
        ILanguageDetector languageDetector,
        TranslationService translationService,
        ICacheService cacheService,
        IConfigManager configManager,
        RegionManager regionManager,
        ScreenCaptureService screenCapture,
        ILogger<DetectionScheduler> logger)
    {
        _ocrService = ocrService;
        _textCaptures = textCaptures.OrderByDescending(tc => tc.CaptureMethod switch
        {
            "UIA" => 3,
            "MSAA" => 2,
            "Win32Hook" => 1,
            _ => 0
        }).ToArray();
        _languageDetector = languageDetector;
        _translationService = translationService;
        _cacheService = cacheService;
        _configManager = configManager;
        _regionManager = regionManager;
        _screenCapture = screenCapture;
        _logger = logger;
    }

    public void Start()
    {
        if (_isRunning) return;

        var interval = _configManager.CurrentConfig.DetectionIntervalMs;
        _timer = new Timer(OnTimerTick, null, interval, interval);
        _isRunning = true;
        _logger.LogInformation("DetectionScheduler started. Interval={Interval}ms", interval);
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
        _isRunning = false;
        SetState(DetectionState.Idle);
        _logger.LogInformation("DetectionScheduler stopped");
    }

    public void SetPaused(bool paused)
    {
        _isPaused = paused;
        _logger.LogInformation("DetectionScheduler paused={Paused}", paused);
    }

    private async void OnTimerTick(object? _)
    {
        try
        {
            if (_isPaused || !_isRunning) return;
            if (!TrySetState(DetectionState.Detecting)) return; // 防止重入

            var sw = Stopwatch.StartNew();

            try
            {
                foreach (var region in _regionManager.Regions.Where(r => r.IsEnabled))
                {
                    await ProcessRegionAsync(region);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "DetectionScheduler tick failed");
            }
            finally
            {
                sw.Stop();
                SetState(DetectionState.Idle);

                // 运行过一轮后，调整检测间隔以匹配配置（配置可能热更新了）
                if (_timer != null)
                {
                    var newInterval = _configManager.CurrentConfig.DetectionIntervalMs;
                    _timer.Change(newInterval, newInterval);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "DetectionScheduler OnTimerTick unhandled exception");
        }
    }

    /// <summary>
    /// 处理单个翻译区：智能模式 Hook 优先 → OCR 降级
    /// </summary>
    private async Task ProcessRegionAsync(CaptureRegion region)
    {
        string? sourceText = null;
        var lines = new List<OcrLine>();
        var config = _configManager.CurrentConfig;

        // === Step 1: Hook 检测（同步，~10ms） ===
        if (config.UseHookFirst)
        {
            var centerX = region.X + region.Width / 2;
            var centerY = region.Y + region.Height / 2;

            foreach (var capture in _textCaptures)
            {
                if (capture.TryCapture(centerX, centerY, out var hookResult) &&
                    !string.IsNullOrWhiteSpace(hookResult.Text))
                {
                    sourceText = hookResult.Text.Trim();
                    _logger.LogDebug("Hook[{Method}] captured: {Text}",
                        capture.CaptureMethod,
                        sourceText[..Math.Min(50, sourceText.Length)]);
                    break;
                }
            }
        }

        // === Step 2: OCR 降级 ===
        if (string.IsNullOrWhiteSpace(sourceText))
        {
            try
            {
                using var bitmap = _screenCapture.CaptureRegion(region);
                var bytes = _screenCapture.BitmapToBytes(bitmap);

                var ocrResult = await _ocrService.RecognizeAsync(bytes, region.Width, region.Height);
                sourceText = ocrResult.Text;
                lines = ocrResult.Lines;

                if (string.IsNullOrWhiteSpace(sourceText))
                {
                    _logger.LogDebug("OCR region {Id}: no text", region.Id);
                    return;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "OCR failed for region {Id}", region.Id);
                return;
            }
        }

        // === Step 3: 去重 ===
        if (sourceText == region.LastRecognizedText)
        {
            return; // 文本未变化，跳过翻译
        }

        region.LastRecognizedText = sourceText;

        // === Step 4: 语言检测 ===
        var sourceLang = _languageDetector.Detect(sourceText);
        if (sourceLang == "unknown")
        {
            _logger.LogDebug("Region {Id}: unknown language, skipping", region.Id);
            return;
        }

        var targetLang = sourceLang == "zh" ? "en" : "zh";

        // === Step 5: 翻译（先查缓存） ===
        if (!TrySetState(DetectionState.Translating))
            return; // 不能同时进行两次翻译

        var fullSw = Stopwatch.StartNew();
        string? translatedText;
        bool fromCache;

        try
        {
            var cached = _cacheService.Get(sourceText, sourceLang, targetLang);
            if (cached != null)
            {
                translatedText = cached;
                fromCache = true;
            }
            else
            {
                var translateResult = await _translationService.TranslateAsync(sourceText, sourceLang, targetLang);
                translatedText = translateResult.TranslatedText;

                if (!translatedText.StartsWith("[翻译失败]"))
                {
                    _cacheService.Set(sourceText, sourceLang, targetLang, translatedText, translateResult.EngineName);
                }
                fromCache = false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Translation failed for region {Id}", region.Id);
            SetState(DetectionState.Idle);
            return;
        }

        fullSw.Stop();

        // === Step 6: 保存结果并触发渲染 ===
        region.LastTranslatedText = translatedText;

        var detectionResult = new DetectionResult
        {
            SourceText = sourceText,
            TranslatedText = translatedText,
            SourceLanguage = sourceLang,
            TargetLanguage = targetLang,
            Lines = lines,
            RegionId = region.Id,
            FromCache = fromCache,
            TotalElapsedMs = fullSw.ElapsedMilliseconds
        };

        try
        {
            SetState(DetectionState.Rendering);
            TranslationReady?.Invoke(this, detectionResult);
        }
        finally
        {
            SetState(DetectionState.Idle);
        }
    }

    private bool TrySetState(DetectionState newState)
    {
        lock (_stateLock)
        {
            if (_state == DetectionState.Translating && newState == DetectionState.Translating)
                return false;
            _state = newState;
            return true;
        }
    }

    private void SetState(DetectionState newState)
    {
        lock (_stateLock)
        {
            _state = newState;
        }
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _timer = null;
    }
}
