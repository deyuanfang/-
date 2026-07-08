namespace FlowTrans.Core.Detection;

/// <summary>
/// 语言检测服务接口
/// </summary>
public interface ILanguageDetector
{
    /// <summary>检测文本的语言</summary>
    /// <param name="text">待检测文本</param>
    /// <returns>语言代码（"zh"/"en"/"unknown"）</returns>
    string Detect(string text);

    /// <summary>获取置信度 (0.0 - 1.0)</summary>
    double GetConfidence(string text);
}
