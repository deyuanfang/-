using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FlowTrans.Core.Translation;
using Microsoft.Extensions.Logging;

namespace FlowTrans.Infrastructure.Translation;

/// <summary>
/// Microsoft Translator 引擎实现（Azure Cognitive Services）
/// 使用 Azure 中国区节点，大陆免代理直连
/// </summary>
public sealed class MicrosoftTranslatorEngine : ITranslationEngine, IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<MicrosoftTranslatorEngine> _logger;
    private readonly string? _apiKey;
    private readonly string _region;
    private string? _accessToken;
    private DateTime _tokenExpiry = DateTime.MinValue;
    private const string ApiBaseUrl = "https://api.translator.azure.cn";
    private static readonly SemaphoreSlim TokenLock = new(1, 1);

    public string Name => "MicrosoftTranslator";
    public string DisplayName => "微软翻译";
    public bool IsAvailable { get; private set; }
    public bool IsOnline => true;

    public MicrosoftTranslatorEngine(
        HttpClient httpClient,
        string? apiKey,
        string region,
        ILogger<MicrosoftTranslatorEngine> logger)
    {
        _httpClient = httpClient;
        _apiKey = apiKey;
        _region = region;
        _logger = logger;
        IsAvailable = !string.IsNullOrWhiteSpace(apiKey);

        _httpClient.BaseAddress = new Uri(ApiBaseUrl);
        _httpClient.Timeout = TimeSpan.FromSeconds(10);

        logger.LogInformation("MS Translator engine created. Available={Avail}, Region={Region}",
            IsAvailable, region);
    }

    public Task<bool> CheckAvailabilityAsync() =>
        Task.FromResult(!string.IsNullOrWhiteSpace(_apiKey));

    public async Task<TranslationResult> TranslateAsync(string text, string from, string to)
    {
        if (!IsAvailable)
            throw new InvalidOperationException("MS Translator is not available. API key not configured.");

        if (string.IsNullOrWhiteSpace(text))
            return new TranslationResult
            {
                TranslatedText = text,
                SourceLanguage = from,
                TargetLanguage = to,
                EngineName = Name
            };

        var sw = System.Diagnostics.Stopwatch.StartNew();

        await EnsureAccessTokenAsync();

        var sourceLang = NormalizeLanguageCode(from);
        var targetLang = NormalizeLanguageCode(to);

        var url = $"/translate?api-version=3.0&to={targetLang}";
        if (!string.IsNullOrEmpty(sourceLang) && sourceLang != "auto")
            url += $"&from={sourceLang}";

        var requestBody = new[] { new { Text = text } };
        var jsonBody = JsonSerializer.Serialize(requestBody);

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(jsonBody, Encoding.UTF8, "application/json")
        };
        request.Headers.Add("Authorization", $"Bearer {_accessToken}");

        try
        {
            var response = await _httpClient.SendAsync(request);
            response.EnsureSuccessStatusCode();

            var results = await response.Content.ReadFromJsonAsync<List<MsTranslatorResult>>();

            sw.Stop();

            if (results?.Count > 0 && results[0].Translations is { Length: > 0 } translations)
            {
                var detectedLang = results[0].DetectedLanguage?.Language ?? sourceLang;
                return new TranslationResult
                {
                    TranslatedText = translations[0]?.Text ?? text,
                    SourceLanguage = detectedLang,
                    TargetLanguage = targetLang,
                    EngineName = Name,
                    ElapsedMs = sw.ElapsedMilliseconds
                };
            }
        }
        catch (HttpRequestException ex)
        {
            sw.Stop();
            _logger.LogError(ex, "MS Translator API request failed after {Elapsed}ms", sw.ElapsedMilliseconds);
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

    private async Task EnsureAccessTokenAsync()
    {
        if (_accessToken != null && DateTime.UtcNow < _tokenExpiry.AddMinutes(-1))
            return;

        await TokenLock.WaitAsync();
        try
        {
            // 双重检查
            if (_accessToken != null && DateTime.UtcNow < _tokenExpiry.AddMinutes(-1))
                return;

            var url = $"/translator/text/v3.0/translate?api-version=3.0&to=en";
            _httpClient.DefaultRequestHeaders.Remove("Ocp-Apim-Subscription-Key");
            _httpClient.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", _apiKey);

            // Reuse _httpClient (managed by DI) instead of creating a new HttpClient each time.
            // Could also use IHttpClientFactory for even better lifecycle management.
            var tokenRequest = new HttpRequestMessage(HttpMethod.Post,
                "https://api.translator.azure.cn/sts/v1.0/issueToken");
            tokenRequest.Headers.Add("Ocp-Apim-Subscription-Key", _apiKey);
            var tokenResponse = await _httpClient.SendAsync(tokenRequest);
            tokenResponse.EnsureSuccessStatusCode();

            _accessToken = await tokenResponse.Content.ReadAsStringAsync();
            _tokenExpiry = DateTime.UtcNow.AddMinutes(9); // Token 有效期 10 分钟
        }
        finally
        {
            TokenLock.Release();
        }
    }

    private static string NormalizeLanguageCode(string code) => code.ToLowerInvariant() switch
    {
        "zh" or "zh-cn" or "zh-hans" => "zh-Hans",
        "zh-tw" or "zh-hant" => "zh-Hant",
        "en" => "en",
        "ja" => "ja",
        "ko" => "ko",
        "fr" => "fr",
        "de" => "de",
        "auto" => "",
        _ => code.ToLowerInvariant()
    };

    public void Dispose()
    {
        // HttpClient is managed by DI (IHttpClientFactory), do not dispose here.
    }

    private class MsTranslatorResult
    {
        [JsonPropertyName("detectedLanguage")]
        public DetectedLanguage? DetectedLanguage { get; set; }

        [JsonPropertyName("translations")]
        public Translation[]? Translations { get; set; }
    }

    private class DetectedLanguage
    {
        [JsonPropertyName("language")]
        public string? Language { get; set; }
    }

    private class Translation
    {
        [JsonPropertyName("text")]
        public string? Text { get; set; }
    }
}
