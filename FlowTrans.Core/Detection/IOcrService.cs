namespace FlowTrans.Core.Detection;

/// <summary>
/// OCR 光学字符识别服务接口
/// </summary>
public interface IOcrService
{
    /// <summary>当前是否可用</summary>
    bool IsAvailable { get; }

    /// <summary>可用语言列表</summary>
    IReadOnlyList<string> AvailableLanguages { get; }

    /// <summary>从图像中识别文本</summary>
    /// <param name="imageData">图像原始字节（BMP/PNG/JPEG）</param>
    /// <param name="width">图像宽度（像素）</param>
    /// <param name="height">图像高度（像素）</param>
    /// <returns>识别结果</returns>
    Task<OcrResult> RecognizeAsync(byte[] imageData, int width, int height);

    /// <summary>从图像中识别文本（指定语言提示）</summary>
    Task<OcrResult> RecognizeAsync(byte[] imageData, int width, int height, string languageHint);
}
