using FlowTrans.Core.Detection;

namespace FlowTrans.Core.Detection;

/// <summary>
/// 检测调度状态
/// </summary>
public enum DetectionState
{
    /// <summary>空闲</summary>
    Idle,
    /// <summary>检测中</summary>
    Detecting,
    /// <summary>翻译中</summary>
    Translating,
    /// <summary>渲染中</summary>
    Rendering
}

/// <summary>
/// 检测调度器接口：协调 OCR/Hook 检测 → 语言判定 → 翻译 → 缓存 → 覆盖层渲染 全链路
/// </summary>
public interface IDetectionScheduler
{
    /// <summary>当前状态</summary>
    DetectionState State { get; }

    /// <summary>是否已启动</summary>
    bool IsRunning { get; }

    /// <summary>启动调度器（开始定时检测）</summary>
    void Start();

    /// <summary>停止调度器</summary>
    void Stop();

    /// <summary>暂停/恢复</summary>
    void SetPaused(bool paused);

    /// <summary>翻译结果事件</summary>
    event EventHandler<DetectionResult>? TranslationReady;
}

/// <summary>
/// 一次完整的检测→翻译结果
/// </summary>
public class DetectionResult
{
    /// <summary>检测到的原文</summary>
    public string SourceText { get; set; } = string.Empty;

    /// <summary>翻译后的文本</summary>
    public string TranslatedText { get; set; } = string.Empty;

    /// <summary>源语言</summary>
    public string SourceLanguage { get; set; } = string.Empty;

    /// <summary>目标语言</summary>
    public string TargetLanguage { get; set; } = string.Empty;

    /// <summary>原文行坐标列表（用于覆盖层定位）</summary>
    public List<OcrLine> Lines { get; set; } = new();

    /// <summary>翻译区 ID</summary>
    public string RegionId { get; set; } = string.Empty;

    /// <summary>是否来自缓存</summary>
    public bool FromCache { get; set; }

    /// <summary>总耗时（毫秒）</summary>
    public long TotalElapsedMs { get; set; }
}
