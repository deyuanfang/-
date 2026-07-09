using System.Windows;
using FlowTrans.Core.Caching;
using FlowTrans.Core.Configuration;
using FlowTrans.Infrastructure.SystemIntegration;

namespace FlowTrans.App.Views;

public partial class SettingsWindow : Window
{
    private readonly IConfigManager _configManager;
    private readonly ICacheService _cacheService;
    private readonly SystemIntegrationService _systemService;
    private AppConfig _originalConfig;

    public SettingsWindow(
        IConfigManager configManager,
        ICacheService cacheService,
        SystemIntegrationService systemService)
    {
        InitializeComponent();

        _configManager = configManager;
        _cacheService = cacheService;
        _systemService = systemService;

        _originalConfig = CloneConfig(configManager.CurrentConfig);

        LoadCurrentSettings();
    }

    private void LoadCurrentSettings()
    {
        var config = _configManager.CurrentConfig;

        // 引擎标签页
        DeepLApiKeyBox.Text = string.IsNullOrEmpty(config.DeepLApiKey) ? "" : new string('*', 16);
        MsApiKeyBox.Text = string.IsNullOrEmpty(config.MsTranslatorApiKey) ? "" : new string('*', 16);
        MsRegionBox.Text = config.MsTranslatorRegion;
        CacheCountText.Text = $"缓存条目: {_cacheService.Count}";

        // 显示标签页
        FontSizeSlider.Value = config.TranslationFontSize;
        FontColorBox.Text = config.TranslationFontColor;
        OpacitySlider.Value = config.OverlayOpacity;
        ShowBackgroundCheck.IsChecked = config.ShowBackground;

        // 快捷键标签页
        HotkeyToggleTranslation.Text = config.HotkeyToggleTranslation;
        HotkeySwitchEngine.Text = config.HotkeySwitchEngine;
        HotkeyReselectRegion.Text = config.HotkeyReselectRegion;

        // 系统标签页
        AutoStartCheck.IsChecked = _systemService.IsAutoStartEnabled();
        FirstRunCheck.IsChecked = config.FirstRun;

        VersionText.Text = $"版本: {SystemIntegrationService.GetVersion()}";
    }

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        ApplyAndSave();
        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        // 恢复原始配置
        _ = _configManager.UpdateAsync(c =>
        {
            c.DeepLApiKey = _originalConfig.DeepLApiKey;
            c.MsTranslatorApiKey = _originalConfig.MsTranslatorApiKey;
            c.MsTranslatorRegion = _originalConfig.MsTranslatorRegion;
            c.TranslationFontSize = _originalConfig.TranslationFontSize;
            c.TranslationFontColor = _originalConfig.TranslationFontColor;
            c.OverlayOpacity = _originalConfig.OverlayOpacity;
            c.ShowBackground = _originalConfig.ShowBackground;
            c.HotkeyToggleTranslation = _originalConfig.HotkeyToggleTranslation;
            c.HotkeySwitchEngine = _originalConfig.HotkeySwitchEngine;
            c.HotkeyReselectRegion = _originalConfig.HotkeyReselectRegion;
            c.AutoStart = _originalConfig.AutoStart;
            c.FirstRun = _originalConfig.FirstRun;
        });

        DialogResult = false;
        Close();
    }

    private void ApplyAndSave()
    {
        var deepLKey = DeepLApiKeyBox.Text;
        var msKey = MsApiKeyBox.Text;

        _ = _configManager.UpdateAsync(c =>
        {
            // 引擎（仅当用户实际输入了新 API Key 时才更新，否则保留原值）
            if (deepLKey.Length > 0 && !deepLKey.All(ch => ch == '*'))
                c.DeepLApiKey = deepLKey;
            if (msKey.Length > 0 && !msKey.All(ch => ch == '*'))
                c.MsTranslatorApiKey = msKey;
            c.MsTranslatorRegion = MsRegionBox.Text;

            // 显示
            c.TranslationFontSize = FontSizeSlider.Value;
            c.TranslationFontColor = FontColorBox.Text;
            c.OverlayOpacity = OpacitySlider.Value;
            c.ShowBackground = ShowBackgroundCheck.IsChecked == true;

            // 快捷键
            c.HotkeyToggleTranslation = HotkeyToggleTranslation.Text;
            c.HotkeySwitchEngine = HotkeySwitchEngine.Text;
            c.HotkeyReselectRegion = HotkeyReselectRegion.Text;

            // 系统
            c.AutoStart = AutoStartCheck.IsChecked == true;
            c.FirstRun = FirstRunCheck.IsChecked == true;
        });

        // 更新开机自启
        _systemService.SetAutoStart(AutoStartCheck.IsChecked == true);
    }

    private void OnClearCacheClick(object sender, RoutedEventArgs e)
    {
        _cacheService.Clear();
        CacheCountText.Text = $"缓存条目: {_cacheService.Count}";
    }

    private static AppConfig CloneConfig(AppConfig source) => new()
    {
        DeepLApiKey = source.DeepLApiKey,
        MsTranslatorApiKey = source.MsTranslatorApiKey,
        MsTranslatorRegion = source.MsTranslatorRegion,
        SourceLanguage = source.SourceLanguage,
        TargetLanguage = source.TargetLanguage,
        PreferredEngine = source.PreferredEngine,
        DetectionIntervalMs = source.DetectionIntervalMs,
        IdleDetectionIntervalMs = source.IdleDetectionIntervalMs,
        UseHookFirst = source.UseHookFirst,
        TranslationFontSize = source.TranslationFontSize,
        TranslationFontColor = source.TranslationFontColor,
        OverlayOpacity = source.OverlayOpacity,
        ShowBackground = source.ShowBackground,
        HotkeyToggleTranslation = source.HotkeyToggleTranslation,
        HotkeySwitchEngine = source.HotkeySwitchEngine,
        HotkeyReselectRegion = source.HotkeyReselectRegion,
        AutoStart = source.AutoStart,
        FirstRun = source.FirstRun
    };
}
