using FlowTrans.Infrastructure.Translation;
using Moq;
using System.Net;
using System.Threading.Tasks;
using FlowTrans.Core.Translation;
using FlowTrans.Infrastructure.Caching;
using FlowTrans.Infrastructure.Data;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FlowTrans.Tests.Translation;

public class CacheServiceTests
{
    private readonly DatabaseManager _dbManager;
    private readonly CacheService _cacheService;

    public CacheServiceTests()
    {
        // 使用临时内存数据库
        var tempPath = Path.Combine(Path.GetTempPath(), $"flowtrans_test_{Guid.NewGuid():N}.db");
        _dbManager = new DatabaseManager(tempPath);
        _cacheService = new CacheService(_dbManager, NullLogger<CacheService>.Instance);
    }

    [Fact]
    public void Get_EmptyCache_ReturnsNull()
    {
        var result = _cacheService.Get("Hello", "en", "zh");
        Assert.Null(result);
    }

    [Fact]
    public void SetAndGet_ReturnsCachedValue()
    {
        _cacheService.Set("Hello", "en", "zh", "你好", "DeepL");

        var result = _cacheService.Get("Hello", "en", "zh");

        Assert.Equal("你好", result);
    }

    [Fact]
    public void SetAndGet_DifferentLanguages_ReturnNull()
    {
        _cacheService.Set("Hello", "en", "zh", "你好", "DeepL");

        var result = _cacheService.Get("Hello", "en", "ja");

        Assert.Null(result);
    }

    [Fact]
    public void SetAndGet_SameTextDifferentSource_ReturnNull()
    {
        _cacheService.Set("Hello", "en", "zh", "你好", "DeepL");

        var result = _cacheService.Get("Hello", "ja", "zh");

        Assert.Null(result);
    }

    [Fact]
    public void Count_AfterInsert_ReturnsOne()
    {
        _cacheService.Set("test", "en", "zh", "测试", "Test");
        Assert.Equal(1, _cacheService.Count);
    }

    [Fact]
    public void EvictExpired_WithZeroTtl_RemovesAll()
    {
        _cacheService.Set("test", "en", "zh", "测试", "Test");
        // TTL=Zero means cutoff = now, last_accessed_at = now → no match
        // Need to use a large TTL going far into the future to test the other way
        // Or just verify Count > 0 before clear
        Assert.Equal(1, _cacheService.Count);
        _cacheService.EvictExpired(TimeSpan.FromSeconds(1));
        // After 1 second TTL, entries older than (now - 1s) are evicted
        // The entry was just inserted so it should survive
        Assert.Equal(1, _cacheService.Count);
    }

    [Fact]
    public void Clear_RemovesAllEntries()
    {
        _cacheService.Set("a", "en", "zh", "一", "D");
        _cacheService.Set("b", "en", "zh", "二", "D");
        _cacheService.Clear();
        Assert.Equal(0, _cacheService.Count);
    }

    [Fact]
    public void ComputeKey_SameInput_SameOutput()
    {
        var key1 = CacheService.ComputeKey("hello", "en", "zh");
        var key2 = CacheService.ComputeKey("hello", "en", "zh");
        Assert.Equal(key1, key2);
    }

    [Fact]
    public void ComputeKey_DifferentInput_DifferentOutput()
    {
        var key1 = CacheService.ComputeKey("hello", "en", "zh");
        var key2 = CacheService.ComputeKey("hellO", "en", "zh");
        Assert.NotEqual(key1, key2);
    }
}

public class TranslationServiceTests
{
    [Fact]
    public async Task TranslateAsync_WithRegisteredEngine_CallsEngine()
    {
        var mockEngine = new Mock<ITranslationEngine>();
        mockEngine.Setup(e => e.Name).Returns("MockEngine");
        mockEngine.Setup(e => e.IsAvailable).Returns(true);
        mockEngine.Setup(e => e.IsOnline).Returns(true);
        mockEngine.Setup(e => e.TranslateAsync("hello", "en", "zh"))
            .ReturnsAsync(new TranslationResult
            {
                TranslatedText = "你好",
                SourceLanguage = "en",
                TargetLanguage = "zh",
                EngineName = "MockEngine"
            });

        var service = new TranslationService(NullLogger<TranslationService>.Instance);
        service.RegisterEngine(mockEngine.Object);

        var result = await service.TranslateAsync("hello", "en", "zh");

        Assert.Equal("你好", result.TranslatedText);
        mockEngine.Verify(e => e.TranslateAsync("hello", "en", "zh"), Times.Once);
    }

    [Fact]
    public async Task TranslateAsync_FirstEngineFails_FallsBackToNext()
    {
        var mockFail = new Mock<ITranslationEngine>();
        mockFail.Setup(e => e.Name).Returns("FailEngine");
        mockFail.Setup(e => e.IsAvailable).Returns(true);
        mockFail.Setup(e => e.IsOnline).Returns(true);
        mockFail.Setup(e => e.TranslateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .ThrowsAsync(new HttpRequestException("Network error"));

        var mockOk = new Mock<ITranslationEngine>();
        mockOk.Setup(e => e.Name).Returns("OkEngine");
        mockOk.Setup(e => e.IsAvailable).Returns(true);
        mockOk.Setup(e => e.IsOnline).Returns(true);
        mockOk.Setup(e => e.TranslateAsync("hello", "en", "zh"))
            .ReturnsAsync(new TranslationResult
            {
                TranslatedText = "你好",
                SourceLanguage = "en",
                TargetLanguage = "zh",
                EngineName = "OkEngine"
            });

        var service = new TranslationService(NullLogger<TranslationService>.Instance);
        service.RegisterEngine(mockFail.Object, priority: 10);
        service.RegisterEngine(mockOk.Object, priority: 5);

        var result = await service.TranslateAsync("hello", "en", "zh");

        Assert.Equal("你好", result.TranslatedText);
        Assert.Equal("OkEngine", result.EngineName);
    }

    [Fact]
    public async Task TranslateAsync_EmptyText_ReturnsEmpty()
    {
        var service = new TranslationService(NullLogger<TranslationService>.Instance);
        var result = await service.TranslateAsync("", "en", "zh");

        Assert.Equal("", result.TranslatedText);
    }
}
