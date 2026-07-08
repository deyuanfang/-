using System.Drawing;
using FlowTrans.Core.Detection;

namespace FlowTrans.Core.Rendering;

/// <summary>
/// 渲染更新事件参数
/// </summary>
public class RenderUpdateEventArgs : EventArgs
{
    /// <summary>原文行信息（含位置坐标）</summary>
    public List<OcrLine> Lines { get; set; } = new();

    /// <summary>翻译文本</summary>
    public string TranslatedText { get; set; } = string.Empty;

    /// <summary>原文（用于源/译对照显示）</summary>
    public string SourceText { get; set; } = string.Empty;

    /// <summary>翻译区屏幕坐标</summary>
    public CaptureRegion? Region { get; set; }

    /// <summary>字体大小</summary>
    public double FontSize { get; set; } = 14;

    /// <summary>字体颜色</summary>
    public string FontColor { get; set; } = "#888888";

    /// <summary>不透明度 (0.0-1.0)</summary>
    public double Opacity { get; set; } = 0.85;
}
