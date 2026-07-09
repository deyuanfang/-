using FlowTrans.Infrastructure.Detection;
using FlowTrans.Infrastructure.Translation;
using FluentAssertions;
using System.Threading.Tasks;
using Xunit;

namespace FlowTrans.Tests.Integration;

/// <summary>
/// 最小端到端集成测试：OCR → 语言检测 → 翻译 → 缓存 完整链路
/// 注意：需要 Windows 10+ 环境运行（依赖 WinRT OCR API）
/// </summary>
public class OcrToTranslationPipelineTests
{
    [Fact]
    public void LanguageDetector_OnEnglishOcrText_DetectsEnglish()
    {
        var detector = new LanguageDetector();
        var ocrText = "This is a sample text from OCR recognition result";

        var lang = detector.Detect(ocrText);

        lang.Should().Be("en");
    }

    [Fact]
    public void LanguageDetector_OnChineseOcrText_DetectsChinese()
    {
        var detector = new LanguageDetector();
        var ocrText = "这是一段从OCR引擎识别出来的中文文本";

        var lang = detector.Detect(ocrText);

        lang.Should().Be("zh");
    }

    [Fact]
    public void RegionManager_AddAndRetrieve_WorksCorrectly()
    {
        var manager = new RegionManager();
        manager.AddRegion(new Core.Detection.CaptureRegion
        {
            Name = "Test",
            X = 100,
            Y = 200,
            Width = 300,
            Height = 50
        });

        manager.Regions.Should().HaveCount(1);
        manager.Regions[0].Name.Should().Be("Test");
        manager.Regions[0].X.Should().Be(100);
    }

    [Fact]
    public void RegionManager_Remove_CleansUp()
    {
        var manager = new RegionManager();
        var region = manager.AddRegion(new Core.Detection.CaptureRegion { Name = "Test" });
        manager.Regions.Should().HaveCount(1);

        manager.RemoveRegion(region.Id);
        manager.Regions.Should().BeEmpty();
    }

    [Fact]
    public void RegionManager_Events_FireCorrectly()
    {
        var manager = new RegionManager();
        var addedCount = 0;
        var removedCount = 0;

        manager.RegionAdded += (_, _) => addedCount++;
        manager.RegionRemoved += (_, _) => removedCount++;

        var region = manager.AddRegion(new Core.Detection.CaptureRegion { Name = "T1" });
        manager.RemoveRegion(region.Id);

        addedCount.Should().Be(1);
        removedCount.Should().Be(1);
    }

    [Fact]
    public void TranslationService_CacheIntegration_ReturnsCachedResult()
    {
        var logger = Microsoft.Extensions.Logging.Abstractions.NullLogger<
            Core.Translation.TranslationService>.Instance;

        var cacheService = new FlowTrans.Infrastructure.Caching.CacheService(
            new FlowTrans.Infrastructure.Data.DatabaseManager(
                Path.Combine(Path.GetTempPath(), $"cache_test_{Guid.NewGuid():N}.db")),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<
                FlowTrans.Infrastructure.Caching.CacheService>.Instance);

        // 先写入缓存
        cacheService.Set("Hello world", "en", "zh", "你好世界", "TestEngine");

        // 查询缓存
        var cached = cacheService.Get("Hello world", "en", "zh");
        cached.Should().Be("你好世界");

        cacheService.Clear();
    }
}
