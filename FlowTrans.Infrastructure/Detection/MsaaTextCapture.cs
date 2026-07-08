using System.Diagnostics;
using System.Text;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using FlowTrans.Core.Detection;
using Microsoft.Extensions.Logging;

namespace FlowTrans.Infrastructure.Detection;

/// <summary>
/// MSAA 文本捕获：通过 IAccessible 接口获取遗留 WinForms/Win32 应用的文本。
/// 作为 UIA 不可用时的第一层降级方案。
/// </summary>
[SupportedOSPlatform("windows10.0.19041.0")]
public class MsaaTextCapture : ITextCapture
{
    private readonly ILogger<MsaaTextCapture> _logger;

    public string CaptureMethod => "MSAA";

    public MsaaTextCapture(ILogger<MsaaTextCapture> logger)
    {
        _logger = logger;
    }

    public bool TryCapture(int x, int y, out TextCaptureResult result)
    {
        result = new TextCaptureResult();

        try
        {
            var point = new System.Drawing.Point(x, y);

            // MSAA 通过 AccessibleObjectFromPoint 获取 IAccessible
            IntPtr ppacc = IntPtr.Zero;
            object? pvarChild = null;

            // 尝试调用 OleAcc 获取光标位置的 Accessible Object
            var hr = AccessibleObjectFromPoint(point, out ppacc, ref pvarChild);

            if (hr != S_OK || ppacc == IntPtr.Zero)
            {
                _logger.LogDebug("MSAA: No accessible object at ({X},{Y}), hr={HR}", x, y, hr);
                return false;
            }

            // 获取窗口文本
            var hwnd = WindowFromPoint(point);
            var title = new StringBuilder(512);
            GetWindowText(hwnd, title, title.Capacity);

            if (title.Length > 0)
            {
                result.Text = title.ToString();
                result.AppName = "MSAA target";
                result.CaptureMethod = CaptureMethod;
                _logger.LogDebug("MSAA captured window title: {Text}", title);
                return true;
            }

            // 尝试获取控件名称/值
            if (ppacc != IntPtr.Zero)
            {
                try
                {
                    var obj = Marshal.GetObjectForIUnknown(ppacc);
                    if (obj != null)
                    {
                        result.Text = obj.ToString() ?? string.Empty;
                        if (!string.IsNullOrEmpty(result.Text))
                        {
                            result.AppName = "MSAA object";
                            result.CaptureMethod = CaptureMethod;
                            return true;
                        }
                    }
                }
                finally
                {
                    Marshal.Release(ppacc);
                }
            }

            return false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "MSAA capture failed at ({X},{Y})", x, y);
            return false;
        }
    }

    private const uint S_OK = 0;

    [DllImport("oleacc.dll")]
    private static extern uint AccessibleObjectFromPoint(
        System.Drawing.Point point,
        out IntPtr ppacc,
        [MarshalAs(UnmanagedType.Struct)] ref object? pvarChild);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(System.Drawing.Point point);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int maxCount);
}
