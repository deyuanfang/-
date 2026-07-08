namespace FlowTrans.Core.Translation;

/// <summary>
/// 翻译引擎插件接口，所有翻译引擎需实现此接口
/// </summary>
public interface ITranslationEngine
{
    /// <summary>引擎唯一名称</summary>
    string Name { get; }

    /// <summary>引擎显示名称</summary>
    string DisplayName { get; }

    /// <summary>当前是否可用</summary>
    bool IsAvailable { get; }

    /// <summary>是否在线引擎（false 表示离线）</summary>
    bool IsOnline { get; }

    /// <summary>执行翻译</summary>
    /// <param name="text">待翻译文本</param>
    /// <param name="from">源语言代码</param>
    /// <param name="to">目标语言代码</param>
    /// <returns>翻译结果</returns>
    Task<TranslationResult> TranslateAsync(string text, string from, string to);

    /// <summary>检测引擎可用性</summary>
    /// <returns>是否可用</returns>
    Task<bool> CheckAvailabilityAsync();
}
