using FlowTrans.Core.Detection;

namespace FlowTrans.Infrastructure.Detection;

/// <summary>
/// 基于字符集分析的语言检测器。
/// 通过统计文本中中文字符和拉丁字符的占比来判定语言。
/// 适用于中英双语检测场景，无需额外依赖。
/// </summary>
public class LanguageDetector : ILanguageDetector
{
    /// <summary>判定为中文的最低中文字符占比</summary>
    private const double ChineseThreshold = 0.15;

    /// <summary>最少有效字符数（低于此值不判定）</summary>
    private const int MinCharCount = 4;

    public string Detect(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "unknown";

        var stats = Analyze(text);

        if (stats.TotalChars < MinCharCount)
            return "unknown";

        if (stats.ChineseRatio >= ChineseThreshold)
            return "zh";

        if (stats.LatinRatio > 0.5)
            return "en";

        return "unknown";
    }

    public double GetConfidence(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return 0;

        var stats = Analyze(text);

        if (stats.TotalChars < MinCharCount)
            return 0;

        var result = Detect(text);
        return result switch
        {
            "zh" => stats.ChineseRatio,
            "en" => stats.LatinRatio,
            _ => 0
        };
    }

    private static CharStats Analyze(string text)
    {
        var stats = new CharStats();

        foreach (var c in text)
        {
            // CJK 统一汉字区 U+4E00-U+9FFF，补充区 U+3400-U+4DBF
            if ((c >= '一' && c <= '鿿') ||
                (c >= '㐀' && c <= '䶿'))
            {
                stats.ChineseChars++;
                stats.TotalChars++;
            }
            // 基本拉丁字母
            else if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'))
            {
                stats.LatinChars++;
                stats.TotalChars++;
            }
            // 数字
            else if (c >= '0' && c <= '9')
            {
                stats.TotalChars++;
            }
        }

        return stats;
    }

    private struct CharStats
    {
        public int TotalChars;
        public int ChineseChars;
        public int LatinChars;
        public double ChineseRatio => TotalChars > 0 ? (double)ChineseChars / TotalChars : 0;
        public double LatinRatio => TotalChars > 0 ? (double)LatinChars / TotalChars : 0;
    }
}
