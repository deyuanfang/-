using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

namespace FlowTrans.Infrastructure.Resources;

/// <summary>
/// 生成应用图标的工具类。
/// 在没有设计资源时，程序化生成一个带有 "FT" 文字的简易图标。
/// </summary>
public static class IconGenerator
{
    /// <summary>
    /// 生成 FlowTrans 应用图标（256x256 PNG 带 "FT" 文字）
    /// </summary>
    public static byte[] GenerateIconPng(int size = 256)
    {
        using var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);

        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = TextRenderingHint.AntiAlias;

        // 背景：深蓝渐变
        using var brush = new LinearGradientBrush(
            new Point(0, 0), new Point(size, size),
            Color.FromArgb(26, 82, 118), Color.FromArgb(52, 152, 219));
        graphics.FillEllipse(brush, 4, 4, size - 8, size - 8);

        // 白色边框圆
        using var pen = new Pen(Color.FromArgb(100, 255, 255, 255), 2);
        graphics.DrawEllipse(pen, 12, 12, size - 24, size - 24);

        // "FT" 文字
        var font = new Font("Arial", size * 0.32f, FontStyle.Bold, GraphicsUnit.Pixel);
        var textSize = graphics.MeasureString("FT", font);
        var textX = (size - textSize.Width) / 2;
        var textY = (size - textSize.Height) / 2;

        using var textBrush = new SolidBrush(Color.White);
        graphics.DrawString("FT", font, textBrush, textX, textY);

        using var ms = new MemoryStream();
        bitmap.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    /// <summary>
    /// 生成托盘图标（16x16 像素）
    /// </summary>
    public static byte[] GenerateTrayIconPng()
    {
        using var bitmap = new Bitmap(16, 16, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        using var brush = new SolidBrush(Color.FromArgb(52, 152, 219));
        graphics.FillEllipse(brush, 0, 0, 15, 15);

        var font = new Font("Arial", 8, FontStyle.Bold, GraphicsUnit.Pixel);
        using var textBrush = new SolidBrush(Color.White);
        graphics.DrawString("F", font, textBrush, 3, 2);

        using var ms = new MemoryStream();
        bitmap.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    /// <summary>
    /// 保存图标到指定路径
    /// </summary>
    public static void SaveIconToFile(string dir)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, "app.png"), GenerateIconPng(256));
        File.WriteAllBytes(Path.Combine(dir, "app_16.png"), GenerateTrayIconPng());
        File.WriteAllBytes(Path.Combine(dir, "app_32.png"), GenerateIconPng(32));
        File.WriteAllBytes(Path.Combine(dir, "app_48.png"), GenerateIconPng(48));
        File.WriteAllBytes(Path.Combine(dir, "app_256.png"), GenerateIconPng(256));
    }
}
