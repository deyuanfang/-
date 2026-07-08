using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace FlowTrans.App.Views;

/// <summary>
/// 全屏半透明框选窗口，用于选择 OCR 翻译区域。
/// 用户在全屏遮罩上拖拽绘制矩形区域。
/// </summary>
public partial class RegionSelector : Window
{
    private Point _startPoint;
    private bool _isDragging;
    private Rectangle? _selectionRect;
    private readonly Canvas _canvas;

    /// <summary>用户选择完成事件</summary>
    public event EventHandler<Rect>? RegionSelected;

    public RegionSelector()
    {
        // 全屏无边框半透明窗口
        WindowStyle = WindowStyle.None;
        WindowState = WindowState.Maximized;
        AllowsTransparency = true;
        Topmost = true;
        ShowInTaskbar = false;
        Background = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)); // 暗色遮罩
        Cursor = Cursors.Cross;

        _canvas = new Canvas();
        Content = _canvas;

        // 提示文字
        var hint = new TextBlock
        {
            Text = "拖拽鼠标选择翻译区域\n按 ESC 取消",
            FontSize = 18,
            FontFamily = new FontFamily("Microsoft YaHei"),
            Foreground = new SolidColorBrush(Color.FromRgb(200, 200, 200)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        Canvas.SetLeft(hint, SystemParameters.PrimaryScreenWidth / 2 - 120);
        Canvas.SetTop(hint, SystemParameters.PrimaryScreenHeight / 2 - 60);
        _canvas.Children.Add(hint);

        MouseLeftButtonDown += OnMouseDown;
        MouseMove += OnMouseMove;
        MouseLeftButtonUp += OnMouseUp;
        KeyDown += OnKeyDown;
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        _startPoint = e.GetPosition(this);
        _isDragging = true;
        CaptureMouse();

        // 清除提示文字
        if (_canvas.Children.Count > 0 && _canvas.Children[0] is TextBlock)
            _canvas.Children.Clear();

        // 移除旧矩形
        if (_selectionRect != null)
            _canvas.Children.Remove(_selectionRect);

        _selectionRect = new Rectangle
        {
            Stroke = new SolidColorBrush(Color.FromRgb(52, 152, 219)),
            StrokeThickness = 2,
            Fill = new SolidColorBrush(Color.FromArgb(30, 52, 152, 219)),
            StrokeDashArray = new DoubleCollection { 4, 2 }
        };
        _canvas.Children.Add(_selectionRect);
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging || _selectionRect == null) return;

        var currentPoint = e.GetPosition(this);
        var x = Math.Min(_startPoint.X, currentPoint.X);
        var y = Math.Min(_startPoint.Y, currentPoint.Y);
        var w = Math.Abs(currentPoint.X - _startPoint.X);
        var h = Math.Abs(currentPoint.Y - _startPoint.Y);

        Canvas.SetLeft(_selectionRect, x);
        Canvas.SetTop(_selectionRect, y);
        _selectionRect.Width = w;
        _selectionRect.Height = h;
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        _isDragging = false;
        ReleaseMouseCapture();

        var endPoint = e.GetPosition(this);
        var x = Math.Min(_startPoint.X, endPoint.X);
        var y = Math.Min(_startPoint.Y, endPoint.Y);
        var w = Math.Abs(endPoint.X - _startPoint.X);
        var h = Math.Abs(endPoint.Y - _startPoint.Y);

        // 最小区域 50x20 像素
        if (w >= 50 && h >= 20)
        {
            var rect = new Rect(x, y, w, h);
            RegionSelected?.Invoke(this, rect);
        }

        Close();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
            Close();
    }
}
