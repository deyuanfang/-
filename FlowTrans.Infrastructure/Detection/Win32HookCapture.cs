using System.Text;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using FlowTrans.Core.Detection;
using Microsoft.Extensions.Logging;
using Point = System.Drawing.Point;

namespace FlowTrans.Infrastructure.Detection;

/// <summary>
/// Win32 Hook 文本捕获：作为第三层降级方案，
/// 通过 SetWinEventHook 监听焦点变化和 GetWindowText 获取窗口文本。
/// 覆盖 UIA 和 MSAA 均不可用的传统 Win32 应用。
/// </summary>
[SupportedOSPlatform("windows10.0.19041.0")]
public class Win32HookCapture : ITextCapture
{
    private readonly ILogger<Win32HookCapture> _logger;

    public string CaptureMethod => "Win32Hook";

    public Win32HookCapture(ILogger<Win32HookCapture> logger)
    {
        _logger = logger;
    }

    public bool TryCapture(int x, int y, out TextCaptureResult result)
    {
        result = new TextCaptureResult();

        try
        {
            var point = new System.Drawing.Point(x, y);
            var hwnd = WindowFromPoint(point);

            if (hwnd == IntPtr.Zero)
            {
                _logger.LogDebug("Win32Hook: No window at ({X},{Y})", x, y);
                return false;
            }

            // 尝试获取窗口标题
            var title = GetWindowTextSafe(hwnd);
            if (!string.IsNullOrWhiteSpace(title))
            {
                result.Text = title;
                var className = GetClassNameSafe(hwnd);
                result.AppName = className ?? "Win32";
                result.CaptureMethod = CaptureMethod;
                _logger.LogDebug("Win32Hook captured title from {Class}: {Text}",
                    className, title[..Math.Min(30, title.Length)]);
                return true;
            }

            // 递归检查子窗口
            var captured = CaptureFromChildren(hwnd, point, 3);
            if (!string.IsNullOrWhiteSpace(captured))
            {
                result.Text = captured;
                result.AppName = GetClassNameSafe(hwnd) ?? "Win32";
                result.CaptureMethod = CaptureMethod;
                return true;
            }

            // 最后尝试：获取顶层窗口的完整窗口文本
            var fullText = GetWindowFullText(hwnd);
            if (!string.IsNullOrWhiteSpace(fullText))
            {
                result.Text = fullText;
                result.AppName = GetClassNameSafe(hwnd) ?? "Win32";
                result.CaptureMethod = CaptureMethod;
                _logger.LogDebug("Win32Hook captured full text: {Text}",
                    fullText[..Math.Min(30, fullText.Length)]);
                return true;
            }

            _logger.LogDebug("Win32Hook: No text captured at ({X},{Y})", x, y);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Win32Hook capture failed at ({X},{Y})", x, y);
            return false;
        }
    }

    /// <summary>
    /// 递归遍历子窗口获取文本
    /// </summary>
    private string? CaptureFromChildren(IntPtr parentHwnd, System.Drawing.Point point, int maxDepth)
    {
        if (maxDepth <= 0) return null;

        var childHwnd = ChildWindowFromPoint(parentHwnd, point);
        if (childHwnd == IntPtr.Zero || childHwnd == parentHwnd)
            return null;

        // 先尝试子窗口自身文本
        var text = GetWindowTextSafe(childHwnd);
        if (!string.IsNullOrWhiteSpace(text))
            return text;

        // 转为子窗口相对坐标继续递归
        var clientPoint = point;
        ScreenToClient(parentHwnd, ref clientPoint);
        var deeperChild = ChildWindowFromPoint(parentHwnd, clientPoint);
        if (deeperChild != IntPtr.Zero && deeperChild != childHwnd)
        {
            return CaptureFromChildren(childHwnd, point, maxDepth - 1);
        }

        return null;
    }

    private string GetWindowTextSafe(IntPtr hwnd)
    {
        var sb = new StringBuilder(2048);
        var len = GetWindowText(hwnd, sb, sb.Capacity);
        return len > 0 ? sb.ToString().Trim() : string.Empty;
    }

    private string? GetClassNameSafe(IntPtr hwnd)
    {
        var sb = new StringBuilder(256);
        GetClassName(hwnd, sb, sb.Capacity);
        return sb.Length > 0 ? sb.ToString() : null;
    }

    /// <summary>
    /// 获取窗口所有子控件的组合文本（用于获取编辑框内容）
    /// </summary>
    private string GetWindowFullText(IntPtr hwnd)
    {
        var sb = new StringBuilder(8192);
        var childHwnd = GetWindow(hwnd, GW_CHILD);
        while (childHwnd != IntPtr.Zero)
        {
            var childText = GetWindowTextSafe(childHwnd);
            if (!string.IsNullOrWhiteSpace(childText) && childText.Length > 1)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(childText);
            }
            childHwnd = GetWindow(childHwnd, GW_HWNDNEXT);
        }
        return sb.ToString().Trim();
    }

    private const uint GW_CHILD = 5;
    private const uint GW_HWNDNEXT = 2;

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(System.Drawing.Point point);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int maxCount);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder className, int maxCount);

    [DllImport("user32.dll")]
    private static extern IntPtr ChildWindowFromPoint(IntPtr hWnd, System.Drawing.Point point);

    [DllImport("user32.dll")]
    private static extern bool ScreenToClient(IntPtr hWnd, ref System.Drawing.Point point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
}
