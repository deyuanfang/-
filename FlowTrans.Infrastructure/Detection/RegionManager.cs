using System.Collections.Concurrent;
using FlowTrans.Core.Detection;

namespace FlowTrans.Infrastructure.Detection;

/// <summary>
/// 翻译区域管理器，维护用户框选的所有翻译区
/// </summary>
public class RegionManager
{
    private readonly ConcurrentDictionary<string, CaptureRegion> _regions = new();

    /// <summary>所有翻译区列表</summary>
    public IReadOnlyList<CaptureRegion> Regions => _regions.Values.ToList().AsReadOnly();

    /// <summary>已启用的翻译区数量</summary>
    public int ActiveCount => _regions.Values.Count(r => r.IsEnabled);

    /// <summary>区域变更事件</summary>
    public event EventHandler<CaptureRegion>? RegionAdded;
    public event EventHandler<CaptureRegion>? RegionRemoved;
    public event EventHandler? RegionsChanged;

    /// <summary>添加翻译区</summary>
    public CaptureRegion AddRegion(CaptureRegion region)
    {
        _regions[region.Id] = region;
        RegionAdded?.Invoke(this, region);
        RegionsChanged?.Invoke(this, EventArgs.Empty);
        return region;
    }

    /// <summary>移除翻译区</summary>
    public bool RemoveRegion(string regionId)
    {
        if (_regions.TryRemove(regionId, out var region))
        {
            RegionRemoved?.Invoke(this, region);
            RegionsChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }
        return false;
    }

    /// <summary>获取指定区域</summary>
    public CaptureRegion? GetRegion(string regionId) =>
        _regions.TryGetValue(regionId, out var region) ? region : null;

    /// <summary>更新区域 OCR 结果</summary>
    public void UpdateLastRecognizedText(string regionId, string text)
    {
        if (_regions.TryGetValue(regionId, out var region))
            region.LastRecognizedText = text;
    }

    /// <summary>更新区域翻译结果</summary>
    public void UpdateLastTranslatedText(string regionId, string text)
    {
        if (_regions.TryGetValue(regionId, out var region))
            region.LastTranslatedText = text;
    }

    /// <summary>清空所有区域</summary>
    public void Clear()
    {
        _regions.Clear();
        RegionsChanged?.Invoke(this, EventArgs.Empty);
    }
}
