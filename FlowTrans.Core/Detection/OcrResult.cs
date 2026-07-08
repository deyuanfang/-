namespace FlowTrans.Core.Detection;

/// <summary>
/// OCR 识别结果
/// </summary>
public class OcrResult
{
    /// <summary>识别到的完整文本</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>检测到的语言代码（例如 "en", "zh"）</summary>
    public string Language { get; set; } = string.Empty;

    /// <summary>整体置信度 (0.0 - 1.0)</summary>
    public double Confidence { get; set; }

    /// <summary>按行分割的文本信息，包含位置坐标</summary>
    public List<OcrLine> Lines { get; set; } = new();
}

/// <summary>
/// OCR 识别到的单行文本及其位置
/// </summary>
public class OcrLine
{
    public string Text { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
}
