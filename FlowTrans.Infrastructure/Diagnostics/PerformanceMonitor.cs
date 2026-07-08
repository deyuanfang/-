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

    /// <summary>OCR 识别次数</summary>
    public long OcrCount { get; private set; }

    /// <summary>翻译次数（不含缓存命中）</summary>
    public long TranslationCount { get; private set; }

    /// <summary>缓存命中次数</summary>
    public long CacheHitCount { get; private set; }

    /// <summary>缓存未命中次数</summary>
    public long CacheMissCount { get; private set; }

    /// <summary>Hook 成功次数</summary>
    public long HookSuccessCount { get; private set; }

    /// <summary>降级到 OCR 次数</summary>
    public long OcrFallbackCount { get; private set; }

    public PerformanceMonitor(ILogger<PerformanceMonitor> logger)
    {
        _logger = logger;
    }

    public void RecordOcr(long elapsedMs)
    {
        Interlocked.Increment(ref OcrCount);
        Record("ocr", elapsedMs);
    }

    public void RecordTranslation(long elapsedMs)
    {
        Interlocked.Increment(ref TranslationCount);
        Record("translation", elapsedMs);
    }

    public void RecordCacheHit() => Interlocked.Increment(ref CacheHitCount);
    public void RecordCacheMiss() => Interlocked.Increment(ref CacheMissCount);
    public void RecordHookSuccess() => Interlocked.Increment(ref HookSuccessCount);
    public void RecordOcrFallback() => Interlocked.Increment(ref OcrFallbackCount);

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
