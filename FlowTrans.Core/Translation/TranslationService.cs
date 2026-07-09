using Microsoft.Extensions.Logging;

namespace FlowTrans.Core.Translation;

/// <summary>
/// 翻译门面服务：管理多个翻译引擎的注册、优先级和自动切换
/// </summary>
public class TranslationService
{
    private readonly List<EngineEntry> _engines = new();
    private readonly ILogger<TranslationService> _logger;
    private int _maxRetryPerEngine = 2;

    public TranslationService(ILogger<TranslationService> logger)
    {
        _logger = logger;
    }

    /// <summary>当前活跃的引擎</summary>
    public ITranslationEngine? ActiveEngine { get; private set; }

    /// <summary>引擎列表（按优先级排序）</summary>
    public IReadOnlyList<ITranslationEngine> Engines => _engines.Select(e => e.Engine).ToList().AsReadOnly();

    /// <summary>引擎状态变更事件</summary>
    public event EventHandler<string>? EngineSwitched;

    /// <summary>
    /// 注册引擎（先注册的优先级更高）
    /// </summary>
    public TranslationService RegisterEngine(ITranslationEngine engine, int priority = 0)
    {
        if (_engines.Any(e => e.Engine.Name == engine.Name))
        {
            _logger.LogWarning("Engine {Name} already registered, skipping", engine.Name);
            return this;
        }

        _engines.Add(new EngineEntry(engine, priority));
        _engines.Sort((a, b) => b.Priority.CompareTo(a.Priority)); // 高优先级在前

        _logger.LogInformation("Engine registered: {Name} (priority={Priority}, online={Online})",
            engine.Name, priority, engine.IsOnline);

        // 设置第一个可用引擎为活跃引擎
        if (ActiveEngine == null && engine.IsAvailable)
            SwitchToEngine(engine);

        return this;
    }

    /// <summary>
    /// 执行翻译。按优先级依次尝试各引擎，失败则自动切换。
    /// </summary>
    public async Task<TranslationResult> TranslateAsync(string text, string from, string to)
    {
        if (string.IsNullOrWhiteSpace(text))
            return new TranslationResult { TranslatedText = text, SourceLanguage = from, TargetLanguage = to };

        // 优先使用当前引擎
        if (ActiveEngine?.IsAvailable == true)
        {
            try
            {
                var result = await RetryTranslateAsync(ActiveEngine, text, from, to);
                if (result != null) return result;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Active engine {Engine} failed, trying fallback", ActiveEngine.Name);
            }
        }

        // 遍历其他引擎
        foreach (var entry in _engines)
        {
            if (entry.Engine == ActiveEngine) continue;
            if (!entry.Engine.IsAvailable) continue;

            try
            {
                var result = await RetryTranslateAsync(entry.Engine, text, from, to);
                if (result != null)
                {
                    SwitchToEngine(entry.Engine);
                    return result;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Fallback engine {Engine} failed", entry.Engine.Name);
            }
        }

        _logger.LogError("All translation engines failed for text: {Text}",
            text.Length > 50 ? text[..50] + "..." : text);

        return new TranslationResult
        {
            TranslatedText = $"[翻译失败] {text}",
            SourceLanguage = from,
            TargetLanguage = to,
            EngineName = "none"
        };
    }

    private async Task<TranslationResult?> RetryTranslateAsync(
        ITranslationEngine engine, string text, string from, string to)
    {
        for (int attempt = 0; attempt <= _maxRetryPerEngine; attempt++)
        {
            try
            {
                return await engine.TranslateAsync(text, from, to);
            }
            catch (HttpRequestException ex)
            {
                if (attempt == _maxRetryPerEngine) throw;
                _logger.LogDebug("Retry {Attempt}/{Max} for {Engine}: {Error}",
                    attempt + 1, _maxRetryPerEngine, engine.Name, ex.Message);
                await Task.Delay(200 * (attempt + 1)); // 递增退避
            }
        }
        return null;
    }

    private void SwitchToEngine(ITranslationEngine engine)
    {
        var oldName = ActiveEngine?.Name;
        ActiveEngine = engine;
        _logger.LogInformation("Engine switched: {Old} → {New}", oldName ?? "none", engine.Name);
        EngineSwitched?.Invoke(this, engine.Name);
    }

    /// <summary>
    /// 切换到指定名称的引擎。若引擎不存在或不可用则返回 false。
    /// </summary>
    public bool TrySwitchEngine(string engineName)
    {
        var target = _engines.FirstOrDefault(e => e.Engine.Name == engineName)?.Engine;
        if (target == null)
        {
            target = _engines.FirstOrDefault(e =>
                e.Engine.Name.StartsWith(engineName, StringComparison.OrdinalIgnoreCase))?.Engine;
        }

        if (target == null || !target.IsAvailable)
        {
            _logger.LogWarning("Cannot switch to engine {Name}: not found or unavailable", engineName);
            return false;
        }

        SwitchToEngine(target);
        return true;
    }

    private class EngineEntry
    {
        public ITranslationEngine Engine { get; }
        public int Priority { get; }

        public EngineEntry(ITranslationEngine engine, int priority)
        {
            Engine = engine;
            Priority = priority;
        }
    }
}
