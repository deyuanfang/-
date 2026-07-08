using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Concurrent;

namespace FlowTrans.Infrastructure.Detection;

/// <summary>
/// 截图 Bitmap 对象池，减少频繁 GC。
/// 超过 5 秒未使用的 Bitmap 自动释放。
/// </summary>
public class BitmapPool : IDisposable
{
    private readonly ConcurrentBag<PooledBitmap> _pool = new();
    private readonly int _maxPoolSize;
    private readonly Timer _cleanupTimer;
    private bool _disposed;

    public BitmapPool(int maxPoolSize = 8)
    {
        _maxPoolSize = maxPoolSize;
        _cleanupTimer = new Timer(CleanupExpired, null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
    }

    /// <summary>
    /// 从池中获取或创建 Bitmap
    /// </summary>
    public Bitmap Rent(int width, int height)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(BitmapPool));

        while (_pool.TryTake(out var pooled))
        {
            if (pooled.Bitmap.Width == width && pooled.Bitmap.Height == height)
            {
                pooled.LastUsed = DateTime.UtcNow;
                return pooled.Bitmap;
            }
            pooled.Bitmap.Dispose();
        }

        return new Bitmap(width, height, PixelFormat.Format32bppArgb);
    }

    /// <summary>
    /// 归还 Bitmap 到池中
    /// </summary>
    public void Return(Bitmap bitmap)
    {
        if (_disposed)
        {
            bitmap.Dispose();
            return;
        }

        if (_pool.Count >= _maxPoolSize)
        {
            bitmap.Dispose();
            return;
        }

        _pool.Add(new PooledBitmap(bitmap));
    }

    private void CleanupExpired(object? _)
    {
        var cutoff = DateTime.UtcNow.AddSeconds(-5);
        var retained = new List<PooledBitmap>();

        while (_pool.TryTake(out var pooled))
        {
            if (pooled.LastUsed > cutoff)
                retained.Add(pooled);
            else
                pooled.Bitmap.Dispose();
        }

        foreach (var item in retained)
            _pool.Add(item);
    }

    public void Dispose()
    {
        _disposed = true;
        _cleanupTimer.Dispose();
        while (_pool.TryTake(out var pooled))
            pooled.Bitmap.Dispose();
    }

    private class PooledBitmap
    {
        public Bitmap Bitmap { get; }
        public DateTime LastUsed { get; set; } = DateTime.UtcNow;

        public PooledBitmap(Bitmap bitmap) => Bitmap = bitmap;
    }
}
