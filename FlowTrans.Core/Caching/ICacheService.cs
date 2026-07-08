namespace FlowTrans.Core.Caching;

/// <summary>
/// 翻译缓存服务接口
/// </summary>
public interface ICacheService
{
    /// <summary>从缓存获取翻译结果</summary>
    /// <param name="sourceText">源文本</param>
    /// <param name="sourceLang">源语言</param>
    /// <param name="targetLang">目标语言</param>
    /// <returns>翻译文本，未命中返回 null</returns>
    string? Get(string sourceText, string sourceLang, string targetLang);

    /// <summary>写入缓存</summary>
    void Set(string sourceText, string sourceLang, string targetLang,
        string translatedText, string engineName);

    /// <summary>缓存条目数</summary>
    int Count { get; }

    /// <summary>清除过期条目</summary>
    int EvictExpired(TimeSpan ttl);

    /// <summary>清空所有缓存</summary>
    void Clear();
}
