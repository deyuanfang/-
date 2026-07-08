namespace FlowTrans.Core.Translation;

/// <summary>
/// 翻译结果
/// </summary>
public class TranslationResult
{
    /// <summary>翻译后的文本</summary>
    public string TranslatedText { get; set; } = string.Empty;

    /// <summary>源语言代码</summary>
    public string SourceLanguage { get; set; } = string.Empty;

    /// <summary>目标语言代码</summary>
    public string TargetLanguage { get; set; } = string.Empty;

    /// <summary>使用的翻译引擎名称</summary>
    public string EngineName { get; set; } = string.Empty;

    /// <summary>翻译耗时（毫秒）</summary>
    public long ElapsedMs { get; set; }

    /// <summary>是否来自缓存</summary>
    public bool FromCache { get; set; }
}
