namespace FlowTrans.Core.Detection;

/// <summary>
/// 文本捕获接口，不同 Hook 方式实现此接口
/// </summary>
public interface ITextCapture
{
    /// <summary>捕获方式名称</summary>
    string CaptureMethod { get; }

    /// <summary>尝试从当前焦点位置捕获文本</summary>
    /// <param name="x">屏幕 X 坐标</param>
    /// <param name="y">屏幕 Y 坐标</param>
    /// <param name="result">捕获结果</param>
    /// <returns>是否成功捕获</returns>
    bool TryCapture(int x, int y, out TextCaptureResult result);
}

/// <summary>
/// 文本捕获结果
/// </summary>
public class TextCaptureResult
{
    public string Text { get; set; } = string.Empty;
    public string AppName { get; set; } = string.Empty;
    public string CaptureMethod { get; set; } = string.Empty;
}
