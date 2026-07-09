using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using FlowTrans.Core.Detection;
using Microsoft.Extensions.Logging;

namespace FlowTrans.Infrastructure.Detection;

/// <summary>
/// UI Automation 文本捕获：通过 Windows UIA 框架获取 UI 元素的文本内容。
/// </summary>
[SupportedOSPlatform("windows10.0.19041.0")]
public class UiaTextCapture : ITextCapture
{
    private readonly ILogger<UiaTextCapture> _logger;

    public string CaptureMethod => "UIA";

    public UiaTextCapture(ILogger<UiaTextCapture> logger)
    {
        _logger = logger;
    }

    public bool TryCapture(int x, int y, out TextCaptureResult result)
    {
        result = new TextCaptureResult();

        try
        {
            var point = new Point(x, y);

            // 使用 Interop.UIAutomationCore 通过 P/Invoke 做轻量级捕获
            // 完整 UIA 需要引用 UIAutomationClient.dll，这里先用 Win32 轻量方式

            var hwnd = WindowFromPoint(point);
            if (hwnd == IntPtr.Zero)
            {
                _logger.LogDebug("UIA: No window at ({X},{Y})", x, y);
                return false;
            }

            // 获取窗口标题
            var title = new StringBuilder(512);
            GetWindowText(hwnd, title, title.Capacity);
            var windowTitle = title.ToString();

            // 获取窗口类名作为应用名
            var classBuilder = new StringBuilder(256);
            GetClassName(hwnd, classBuilder, classBuilder.Capacity);
            var className = classBuilder.ToString();

            // 尝试获取焦点控件文本
            var focusedHwnd = GetFocus();
            if (focusedHwnd != IntPtr.Zero)
            {
                var controlText = new StringBuilder(4096);
                var len = (int)SendMessage(focusedHwnd, WM_GETTEXT, controlText.Capacity, controlText);
                if (len > 0)
                {
                    result.Text = controlText.ToString();
                    result.AppName = className;
                    result.CaptureMethod = CaptureMethod;
                    _logger.LogDebug("UIA captured {Len} chars from {App}", len, className);
                    return true;
                }
            }

            // 尝试获取光标所在位置的窗口文本（WM_GETTEXT）
            var ptClient = point;
            ScreenToClient(hwnd, ref ptClient);
            var childHwnd = ChildWindowFromPoint(hwnd, ptClient);
            if (childHwnd != IntPtr.Zero && childHwnd != hwnd)
            {
                var childText = new StringBuilder(4096);
                var len = (int)SendMessage(childHwnd, WM_GETTEXT, childText.Capacity, childText);
                if (len > 0)
                {
                    result.Text = childText.ToString();
                    result.AppName = className;
                    result.CaptureMethod = CaptureMethod;
                    _logger.LogDebug("UIA captured {Len} chars from child of {App}", len, className);
                    return true;
                }
            }

            _logger.LogDebug("UIA: No text found at ({X},{Y}) in {App}", x, y, className);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "UIA capture failed at ({X},{Y})", x, y);
            return false;
        }
    }

    private const uint WM_GETTEXT = 0x000D;

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(Point point);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int maxCount);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder className, int maxCount);

    [DllImport("user32.dll")]
    private static extern IntPtr GetFocus();

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, int wParam, StringBuilder lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr ChildWindowFromPoint(IntPtr hWnd, Point point);

    [DllImport("user32.dll")]
    private static extern bool ScreenToClient(IntPtr hWnd, ref Point point);
}
