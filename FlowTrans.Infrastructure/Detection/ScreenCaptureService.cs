using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using FlowTrans.Core.Detection;

namespace FlowTrans.Infrastructure.Detection;

/// <summary>
/// 屏幕截图服务，使用 GDI+ Graphics.CopyFromScreen
/// </summary>
public class ScreenCaptureService
{
    /// <summary>
    /// 截取屏幕指定区域
    /// </summary>
    public Bitmap CaptureRegion(CaptureRegion region)
    {
        var rect = region.ToRectangle();
        return CaptureRect(rect);
    }

    /// <summary>
    /// 截取屏幕矩形区域
    /// </summary>
    public Bitmap CaptureRect(Rectangle rect)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
            throw new ArgumentException($"Invalid capture rectangle: {rect}");

        var bitmap = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.CopyFromScreen(rect.X, rect.Y, 0, 0, rect.Size, CopyPixelOperation.SourceCopy);
        return bitmap;
    }

    /// <summary>
    /// 将 Bitmap 转换为字节数组，供 OCR 引擎使用
    /// </summary>
    public byte[] BitmapToBytes(Bitmap bitmap)
    {
        using var stream = new MemoryStream();
        // 使用 BMP 格式保持无损
        bitmap.Save(stream, ImageFormat.Bmp);
        return stream.ToArray();
    }

    /// <summary>
    /// 性能计数器：测量截图耗时
    /// </summary>
    public (Bitmap bitmap, long elapsedMs) CaptureRegionWithTiming(CaptureRegion region)
    {
        var sw = Stopwatch.StartNew();
        var bitmap = CaptureRegion(region);
        sw.Stop();
        return (bitmap, sw.ElapsedMilliseconds);
    }
}
