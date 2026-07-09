using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FlowTrans.Core.Rendering;

namespace FlowTrans.App.Rendering;

/// <summary>
/// 翻译覆盖层窗口：透明、置顶、鼠标穿透的 LayeredWindow。
/// 在原文行下方以灰色小字渲染翻译文本。
/// </summary>
[SupportedOSPlatform("windows10.0.19041.0")]
public class OverlayWindow : Window
{
    private RenderUpdateEventArgs? _lastRenderArgs;
    private RenderTargetBitmap? _renderTarget;
    private bool _isVisible;

    public OverlayWindow()
    {
        // 透明窗口基础属性
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Topmost = true;
        ShowInTaskbar = false;
        IsHitTestVisible = false; // WPF 层面的鼠标穿透
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;

        // 初始化为全屏大小（后续根据翻译区位置调整）
        Width = SystemParameters.PrimaryScreenWidth;
        Height = SystemParameters.PrimaryScreenHeight;
        Left = 0;
        Top = 0;

        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // 设置 WS_EX_TRANSPARENT + WS_EX_LAYERED + WS_EX_TOPMOST
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            var exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            exStyle |= WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOPMOST | WS_EX_NOACTIVATE;
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle);

            // 设置半透明
            SetLayeredWindowAttributes(hwnd, 0, 220, LWA_ALPHA);
        }
    }

    /// <summary>
    /// 更新覆盖层内容
    /// </summary>
    public void UpdateContent(RenderUpdateEventArgs args)
    {
        _lastRenderArgs = args;
        Redraw();
    }

    /// <summary>
    /// 显示覆盖层
    /// </summary>
    public void ShowOverlay()
    {
        if (!_isVisible)
        {
            Show();
            _isVisible = true;
        }
    }

    /// <summary>
    /// 隐藏覆盖层
    /// </summary>
    public void HideOverlay()
    {
        if (_isVisible)
        {
            Hide();
            _isVisible = false;
        }
    }

    /// <summary>
    /// 切换显示/隐藏
    /// </summary>
    public void Toggle()
    {
        if (_isVisible)
            HideOverlay();
        else
            ShowOverlay();
    }

    private void Redraw()
    {
        if (_lastRenderArgs == null) return;

        var args = _lastRenderArgs;

        // 使用 DrawingVisual 渲染文本
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            var color = ParseColor(args.FontColor);
            var brush = new SolidColorBrush(color);
            brush.Opacity = args.Opacity;

            var typeface = new Typeface(new FontFamily("Microsoft YaHei"),
                FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

            var pixelPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            foreach (var line in args.Lines)
            {
                // 从 "原文 = 翻译" 格式构建显示文本
                var combinedText = $"{line.Text} = {args.TranslatedText}";

                // 如果行数过多，只显示翻译文本
                if (args.Lines.Count > 3)
                    combinedText = args.TranslatedText;

                var formattedText = new FormattedText(
                    combinedText,
                    System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    typeface,
                    args.FontSize,
                    brush,
                    pixelPerDip);

                // 计算渲染位置：原文行下方 4px
                var renderX = (double)line.X;
                var renderY = (double)(line.Y + line.Height + 4);

                // 边界检查
                if (renderY + formattedText.Height > Height)
                    renderY = (double)line.Y - formattedText.Height - 2;
                if (renderX + formattedText.Width > Width)
                    renderX = Width - formattedText.Width - 8;
                if (renderX < 0) renderX = 4;

                dc.DrawText(formattedText, new Point(renderX, renderY));
            }
        }

        // 渲染到 RenderTargetBitmap
        var dpiScale = VisualTreeHelper.GetDpi(this);
        _renderTarget = new RenderTargetBitmap(
            (int)(Width * dpiScale.DpiScaleX),
            (int)(Height * dpiScale.DpiScaleY),
            dpiScale.PixelsPerInchX,
            dpiScale.PixelsPerInchY,
            PixelFormats.Pbgra32);
        _renderTarget.Render(dv);

        // 更新 LayeredWindow
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            var hdc = GetDC(IntPtr.Zero);
            var memDc = CreateCompatibleDC(hdc);
            IntPtr hBitmap = IntPtr.Zero;

            try
            {
                var bitmap = _renderTarget;
                var bits = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
                bitmap.CopyPixels(bits, bitmap.PixelWidth * 4, 0);
                var pinned = GCHandle.Alloc(bits, GCHandleType.Pinned);

                var bi = new BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                    biWidth = bitmap.PixelWidth,
                    biHeight = -bitmap.PixelHeight, // 负值 = 自上而下
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = 0
                };

                var ppvBits = IntPtr.Zero;
                hBitmap = CreateDIBSection(memDc, ref bi, 0, out ppvBits, IntPtr.Zero, 0);

                if (ppvBits != IntPtr.Zero)
                {
                    Marshal.Copy(bits, 0, ppvBits, bits.Length);
                }

                pinned.Free();

                SelectObject(memDc, hBitmap);

                var blend = new BLENDFUNCTION
                {
                    BlendOp = AC_SRC_OVER,
                    BlendFlags = 0,
                    SourceConstantAlpha = 255,
                    AlphaFormat = AC_SRC_ALPHA
                };

                var ptSrc = new POINT();
                var ptDest = new POINT { x = 0, y = 0 };
                var size = new SIZE { cx = bitmap.PixelWidth, cy = bitmap.PixelHeight };

                UpdateLayeredWindow(
                    hwnd, hdc, ref ptDest, ref size,
                    memDc, ref ptSrc, 0, ref blend, ULW_ALPHA);
            }
            finally
            {
                if (hBitmap != IntPtr.Zero) DeleteObject(hBitmap);
                DeleteDC(memDc);
                ReleaseDC(IntPtr.Zero, hdc);
            }
        }
    }

    private static Color ParseColor(string hex)
    {
        if (hex.StartsWith("#")) hex = hex[1..];

        if (hex.Length == 6)
        {
            return Color.FromRgb(
                Convert.ToByte(hex[..2], 16),
                Convert.ToByte(hex[2..4], 16),
                Convert.ToByte(hex[4..6], 16));
        }

        return Color.FromRgb(0x88, 0x88, 0x88); // 默认灰色
    }

    // Win32 P/Invoke for LayeredWindow
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_LAYERED = 0x00080000;
    private const int WS_EX_TOPMOST = 0x00000008;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int LWA_ALPHA = 0x00000002;
    private const int ULW_ALPHA = 0x00000002;
    private const byte AC_SRC_OVER = 0x00;
    private const byte AC_SRC_ALPHA = 0x01;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hObject);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER pbmi, uint usage,
        out IntPtr ppvBits, IntPtr hSection, uint offset);

    [DllImport("user32.dll")]
    private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst,
        ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, uint crKey, ref BLENDFUNCTION pblend, uint dwFlags);

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE
    {
        public int cx;
        public int cy;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BLENDFUNCTION
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }
}
