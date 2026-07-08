using FlowTrans.App.Rendering;
using FlowTrans.Core.Configuration;
using FlowTrans.Core.Detection;
using FlowTrans.Core.Rendering;
using FlowTrans.Infrastructure.Detection;
using Microsoft.Extensions.Logging;

namespace FlowTrans.App.Rendering;

/// <summary>
/// 覆盖层渲染管理器：监听 DetectionScheduler 的翻译结果，
/// 转换为 OverlayWindow 的渲染更新。
/// </summary>
public class OverlayRenderer
{
    private readonly OverlayWindow _overlayWindow;
    private readonly IConfigManager _configManager;
    private readonly RegionManager _regionManager;
    private readonly ILogger<OverlayRenderer> _logger;

    private bool _enabled;

    public bool IsVisible => _enabled;

    public OverlayRenderer(
        OverlayWindow overlayWindow,
        IConfigManager configManager,
        RegionManager regionManager,
        ILogger<OverlayRenderer> logger)
    {
        _overlayWindow = overlayWindow;
        _configManager = configManager;
        _regionManager = regionManager;
        _logger = logger;
    }

    /// <summary>
    /// 订阅 DetectionScheduler 的 TranslationReady 事件
    /// </summary>
    public void Subscribe(IDetectionScheduler scheduler)
    {
        scheduler.TranslationReady += OnTranslationReady;
    }

    /// <summary>
    /// 取消订阅
    /// </summary>
    public void Unsubscribe(IDetectionScheduler scheduler)
    {
        scheduler.TranslationReady -= OnTranslationReady;
    }

    /// <summary>显示覆盖层</summary>
    public void Show()
    {
        _enabled = true;
        _overlayWindow.ShowOverlay();
        _logger.LogInformation("Overlay shown");
    }

    /// <summary>隐藏覆盖层</summary>
    public void Hide()
    {
        _enabled = false;
        _overlayWindow.HideOverlay();
        _logger.LogInformation("Overlay hidden");
    }

    /// <summary>切换显示/隐藏</summary>
    public void Toggle()
    {
        if (_enabled)
            Hide();
        else
            Show();
    }

    private void OnTranslationReady(object? sender, DetectionResult detectionResult)
    {
        if (!_enabled) return;

        var config = _configManager.CurrentConfig;
        var region = _regionManager.GetRegion(detectionResult.RegionId);

        var renderArgs = new RenderUpdateEventArgs
        {
            Lines = detectionResult.Lines,
            TranslatedText = detectionResult.TranslatedText,
            SourceText = detectionResult.SourceText,
            Region = region,
            FontSize = config.TranslationFontSize,
            FontColor = config.TranslationFontColor,
            Opacity = config.OverlayOpacity
        };

        _logger.LogDebug("Rendering: {Source} → {Translated} ({Cache})",
            detectionResult.SourceText[..Math.Min(30, detectionResult.SourceText.Length)],
            detectionResult.TranslatedText[..Math.Min(30, detectionResult.TranslatedText.Length)],
            detectionResult.FromCache ? "hit" : "miss");

        // 在主线程上更新 UI
        App.Current.Dispatcher.Invoke(() =>
        {
            _overlayWindow.UpdateContent(renderArgs);
        });
    }
}
