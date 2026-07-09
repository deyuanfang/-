using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FlowTrans.Core.Translation;
using Microsoft.Extensions.Logging;

namespace FlowTrans.Infrastructure.Translation;

/// <summary>
/// DeepL 翻译引擎实现
/// API 文档: https://www.deepl.com/docs-api
/// </summary>
public sealed class DeepLTranslationEngine : ITranslationEngine, IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<DeepLTranslationEngine> _logger;
    private readonly string? _apiKey;
    private const string ApiBaseUrl = "https://api-free.deepl.com/v2";
    private const string ProApiBaseUrl = "https://api.deepl.com/v2";

    public string Name => "DeepL";
    public string DisplayName => "DeepL 翻译";
    public bool IsAvailable { get; private set; }
    public bool IsOnline => true;

    /// <summary>
    /// </summary>
    /// <param name="httpClient">HTTP 客户端</param>
    /// <param name="apiKey">DeepL API Key（null 时引擎不可用）</param>
    /// <param name="isPro">是否 Pro 订阅（Pro 使用不同域名）</param>
    /// <param name="logger">日志</param>
    public DeepLTranslationEngine(
        HttpClient httpClient,
        string? apiKey,
        bool isPro,
        ILogger<DeepLTranslationEngine> logger)
    {
        _httpClient = httpClient;
        _apiKey = apiKey;
        _logger = logger;
        IsAvailable = !string.IsNullOrWhiteSpace(apiKey);

        _httpClient.BaseAddress = new Uri(isPro ? ProApiBaseUrl : ApiBaseUrl);
        _httpClient.DefaultRequestHeaders.Add("Authorization", $"DeepL-Auth-Key {apiKey}");
        _httpClient.Timeout = TimeSpan.FromSeconds(10);

        logger.LogInformation("DeepL engine created. Available={Avail}, Pro={Pro}", IsAvailable, isPro);
    }

    public Task<bool> CheckAvailabilityAsync()
    {
        IsAvailable = !string.IsNullOrWhiteSpace(_apiKey);
        return Task.FromResult(IsAvailable);
    }

    public async Task<TranslationResult> TranslateAsync(string text, string from, string to)
    {
        if (!IsAvailable)
            throw new InvalidOperationException("DeepL engine is not available. API key not configured.");

        if (string.IsNullOrWhiteSpace(text))
            return new TranslationResult
            {
                TranslatedText = text,
                SourceLanguage = from,
                TargetLanguage = to,
                EngineName = Name
            };

        var sw = System.Diagnostics.Stopwatch.StartNew();

        var sourceLang = NormalizeLanguageCode(from);
        var targetLang = NormalizeLanguageCode(to);

        // 自动检测源语言时不传 source_lang
        var requestBody = new Dictionary<string, string>
        {
            ["text"] = text,
            ["target_lang"] = targetLang
        };

        if (!string.IsNullOrEmpty(sourceLang) && sourceLang != "auto")
            requestBody["source_lang"] = sourceLang;

        try
        {
            var content = new FormUrlEncodedContent(requestBody);
            var response = await _httpClient.PostAsync("/v2/translate", content);
            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<DeepLResponse>();

            sw.Stop();

            if (result?.Translations?.Length > 0)
            {
                var detectedLang = result.Translations[0].DetectedSourceLanguage ?? sourceLang;
                return new TranslationResult
                {
                    TranslatedText = result.Translations[0].Text ?? text,
                    SourceLanguage = detectedLang,
                    TargetLanguage = targetLang,
                    EngineName = Name,
                    ElapsedMs = sw.ElapsedMilliseconds
                };
            }

            _logger.LogWarning("DeepL returned empty translations for text: {Text}",
                text[..Math.Min(50, text.Length)]);
        }
        catch (HttpRequestException ex)
        {
            sw.Stop();
            _logger.LogError(ex, "DeepL API request failed after {Elapsed}ms", sw.ElapsedMilliseconds);
            throw;
        }

        return new TranslationResult
        {
            TranslatedText = text,
            SourceLanguage = sourceLang,
            TargetLanguage = targetLang,
            EngineName = Name,
            ElapsedMs = sw.ElapsedMilliseconds
        };
    }

    /// <summary>
    /// 规范化为 DeepL 支持的语言代码
    /// "zh" → "ZH", "en" → "EN-GB", "auto" → ""
    /// </summary>
    private static string NormalizeLanguageCode(string code) => code.ToLowerInvariant() switch
    {
        "zh" or "zh-cn" or "zh-hans" => "ZH",
        "en" => "EN-US",
        "ja" => "JA",
        "ko" => "KO",
        "fr" => "FR",
        "de" => "DE",
        "es" => "ES",
        "auto" => "",
        _ => code.ToUpperInvariant()
    };

    public void Dispose()
    {
        // HttpClient is managed by DI (IHttpClientFactory), do not dispose here.
    }

    // JSON 反序列化模型
    private class DeepLResponse
    {
        [JsonPropertyName("translations")]
        public DeepLTranslation[]? Translations { get; set; }
    }

    private class DeepLTranslation
    {
        [JsonPropertyName("detected_source_language")]
        public string? DetectedSourceLanguage { get; set; }

        [JsonPropertyName("text")]
        public string? Text { get; set; }
    }
}
