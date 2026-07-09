using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;

namespace FlowTrans.Infrastructure.Diagnostics;

/// <summary>
/// 应用性能计数器，用于运行时性能监控和诊断。
/// </summary>
public class PerformanceMonitor
{
    private readonly ILogger<PerformanceMonitor> _logger;
    private readonly Dictionary<string, Metrics> _metrics = new();
    private readonly object _lock = new();

    private long _ocrCount;
    private long _translationCount;
    private long _cacheHitCount;
    private long _cacheMissCount;
    private long _hookSuccessCount;
    private long _ocrFallbackCount;

    public long OcrCount => _ocrCount;
    public long TranslationCount => _translationCount;
    public long CacheHitCount => _cacheHitCount;
    public long CacheMissCount => _cacheMissCount;
    public long HookSuccessCount => _hookSuccessCount;
    public long OcrFallbackCount => _ocrFallbackCount;

    public PerformanceMonitor(ILogger<PerformanceMonitor> logger)
    {
        _logger = logger;
    }

    public void RecordOcr(long elapsedMs)
    {
        Interlocked.Increment(ref _ocrCount);
        Record("ocr", elapsedMs);
    }

    public void RecordTranslation(long elapsedMs)
    {
        Interlocked.Increment(ref _translationCount);
        Record("translation", elapsedMs);
    }

    public void RecordCacheHit() => Interlocked.Increment(ref _cacheHitCount);
    public void RecordCacheMiss() => Interlocked.Increment(ref _cacheMissCount);
    public void RecordHookSuccess() => Interlocked.Increment(ref _hookSuccessCount);
    public void RecordOcrFallback() => Interlocked.Increment(ref _ocrFallbackCount);

    private void Record(string metric, long elapsedMs)
    {
        lock (_lock)
        {
            if (!_metrics.TryGetValue(metric, out var m))
            {
                m = new Metrics();
                _metrics[metric] = m;
            }
            m.Count++;
            m.TotalMs += elapsedMs;
            if (elapsedMs > m.MaxMs) m.MaxMs = elapsedMs;
            if (elapsedMs < m.MinMs || m.MinMs == 0) m.MinMs = elapsedMs;
        }
    }

    /// <summary>
    /// 每隔 N 秒输出一次统计摘要到日志
    /// </summary>
    public void LogSummary()
    {
        var cacheTotal = CacheHitCount + CacheMissCount;
        var cacheRate = cacheTotal > 0 ? (double)CacheHitCount / cacheTotal * 100 : 0;

        _logger.LogInformation(
            "Perf: OCR={Ocr}ms(avg) Hook={Hook}% Fallback={Fallback} Cache={CacheRate:F0}%",
            GetAvgMs("ocr"),
            cacheTotal > 0 ? (double)HookSuccessCount / (HookSuccessCount + OcrFallbackCount) * 100 : 0,
            OcrFallbackCount,
            cacheRate);

        lock (_lock)
        {
            foreach (var (name, m) in _metrics)
            {
                _logger.LogDebug(
                    "  {Name}: count={Count} avg={Avg}ms min={Min}ms max={Max}ms",
                    name, m.Count, m.Count > 0 ? m.TotalMs / m.Count : 0, m.MinMs, m.MaxMs);
            }
        }
    }

    private long GetAvgMs(string name)
    {
        lock (_lock)
        {
            if (_metrics.TryGetValue(name, out var m) && m.Count > 0)
                return m.TotalMs / m.Count;
        }
        return 0;
    }

    /// <summary>获取健康状态报告</summary>
    public HealthReport GetHealthReport()
    {
        var cacheTotal = CacheHitCount + CacheMissCount;
        return new HealthReport
        {
            OcrCount = OcrCount,
            TranslationCount = TranslationCount,
            CacheHitRate = cacheTotal > 0 ? (double)CacheHitCount / cacheTotal : 0,
            HookSuccessRate = (HookSuccessCount + OcrFallbackCount) > 0
                ? (double)HookSuccessCount / (HookSuccessCount + OcrFallbackCount)
                : 0,
            AvgOcrMs = GetAvgMs("ocr"),
            AvgTranslationMs = GetAvgMs("translation")
        };
    }

    private class Metrics
    {
        public long Count;
        public long TotalMs;
        public long MinMs;
        public long MaxMs;
    }
}

public struct HealthReport
{
    public long OcrCount;
    public long TranslationCount;
    public double CacheHitRate;
    public double HookSuccessRate;
    public long AvgOcrMs;
    public long AvgTranslationMs;
}
