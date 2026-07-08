namespace FlowTrans.Core.Detection;

/// <summary>
/// 屏幕区域模型
/// </summary>
public class CaptureRegion
{
    /// <summary>区域唯一标识</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];

    /// <summary>区域名称（用户可自定义）</summary>
    public string Name { get; set; } = "翻译区";

    /// <summary>屏幕 X 坐标（像素）</summary>
    public int X { get; set; }

    /// <summary>屏幕 Y 坐标（像素）</summary>
    public int Y { get; set; }

    /// <summary>区域宽度（像素）</summary>
    public int Width { get; set; }

    /// <summary>区域高度（像素）</summary>
    public int Height { get; set; }

    /// <summary>是否启用</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>上次识别到的文本</summary>
    public string? LastRecognizedText { get; set; }

    /// <summary>上次翻译结果</summary>
    public string? LastTranslatedText { get; set; }

    /// <summary>创建时间</summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>获取区域矩形</summary>
    public System.Drawing.Rectangle ToRectangle() =>
        new System.Drawing.Rectangle(X, Y, Width, Height);
}
