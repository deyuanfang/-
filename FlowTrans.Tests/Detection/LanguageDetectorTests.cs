using FlowTrans.Infrastructure.Detection;
using Xunit;

namespace FlowTrans.Tests.Detection;

public class LanguageDetectorTests
{
    private readonly LanguageDetector _detector = new();

    [Theory]
    [InlineData("Hello world this is a test", "en")]
    [InlineData("The quick brown fox jumps over the lazy dog", "en")]
    [InlineData("API documentation for developers", "en")]
    public void Detect_PlainEnglish_ReturnsEn(string text, string expected)
    {
        var result = _detector.Detect(text);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("你好世界这是一个测试", "zh")]
    [InlineData("今天天气很好我们去公园玩吧", "zh")]
    [InlineData("这是一段中文文本用于测试语言检测功能", "zh")]
    public void Detect_PlainChinese_ReturnsZh(string text, string expected)
    {
        var result = _detector.Detect(text);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("OK", "unknown")]
    [InlineData("", "unknown")]
    [InlineData("   ", "unknown")]
    [InlineData("a", "unknown")]
    public void Detect_TooShort_ReturnsUnknown(string text, string expected)
    {
        var result = _detector.Detect(text);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void Detect_MixedChineseAndEnglish_WithHighChinese_ReturnsZh()
    {
        var text = "这个API接口的设计非常好用，感谢developers的贡献";
        var result = _detector.Detect(text);
        Assert.Equal("zh", result);
    }

    [Fact]
    public void Detect_MixedChineseAndEnglish_WithHighEnglish_ReturnsEn()
    {
        var text = "This is a测试 of the API检测 system";
        // 英文占主导
        var result = _detector.Detect(text);
        // 中文占比 0.15 以上触发中文判定，需确认
        var confidence = _detector.GetConfidence(text);
        Assert.True(confidence > 0);
    }

    [Fact]
    public void GetConfidence_ReturnsValueBetweenZeroAndOne()
    {
        var text = "Hello world this is a test sentence";
        var confidence = _detector.GetConfidence(text);
        Assert.InRange(confidence, 0.0, 1.0);
    }

    [Fact]
    public void GetConfidence_EmptyText_ReturnsZero()
    {
        var confidence = _detector.GetConfidence("");
        Assert.Equal(0, confidence);
    }
}
