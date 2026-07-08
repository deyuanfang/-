using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FlowTrans.App.Views;
using FlowTrans.Core.Configuration;
using FlowTrans.Core.Detection;
using FlowTrans.Core.Translation;
using FlowTrans.Infrastructure.Detection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FlowTrans.App.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly IConfigManager _configManager;
    private readonly IServiceProvider _serviceProvider;
    private readonly RegionManager _regionManager;
    private readonly TranslationService _translationService;
    private readonly ILogger<MainViewModel> _logger;

    [ObservableProperty]
    private string engineStatus = "未配置";

    [ObservableProperty]
    private string regionStatus = "未选择区域";

    [ObservableProperty]
    private string statusText = "就绪";

    public MainViewModel(
        IConfigManager configManager,
        IServiceProvider serviceProvider,
        RegionManager regionManager,
        TranslationService translationService,
        ILogger<MainViewModel> logger)
    {
        _configManager = configManager;
        _serviceProvider = serviceProvider;
        _regionManager = regionManager;
        _translationService = translationService;
        _logger = logger;

        _regionManager.RegionsChanged += (_, _) => UpdateRegionStatus();
        _translationService.EngineSwitched += (_, name) => UpdateEngineStatus(name);

        UpdateEngineStatus(_translationService.ActiveEngine?.DisplayName ?? "未配置");
    }

    private void UpdateRegionStatus()
    {
        var count = _regionManager.Regions.Count;
        var active = _regionManager.ActiveCount;

        RegionStatus = count == 0
            ? "未选择区域"
            : $"{count} 个区域（{active} 个活动）";
    }

    private void UpdateEngineStatus(string engineName)
    {
        EngineStatus = engineName;
    }

    [RelayCommand]
    private void SelectRegion()
    {
        _logger.LogInformation("Region selection started");

        // 隐藏主窗口，让用户看到全屏
        var mainWindow = App.Current.Windows.OfType<MainWindow>().FirstOrDefault();
        mainWindow?.Hide();

        var selector = _serviceProvider.GetRequiredService<RegionSelector>();
        selector.RegionSelected += OnRegionSelected;
        selector.Closed += (_, _) =>
        {
            // 关闭后恢复主窗口
            selector.RegionSelected -= OnRegionSelected;
            mainWindow?.Show();
        };

        selector.Show();
    }

    private void OnRegionSelected(object? sender, System.Windows.Rect rect)
    {
        var region = new CaptureRegion
        {
            Name = $"翻译区 {_regionManager.Regions.Count + 1}",
            X = (int)rect.X,
            Y = (int)rect.Y,
            Width = (int)rect.Width,
            Height = (int)rect.Height
        };

        _regionManager.AddRegion(region);
        StatusText = $"已添加翻译区: {region.Name} ({region.Width}x{region.Height})";

        _logger.LogInformation("Region added: {Id} at ({X},{Y}) {W}x{H}",
            region.Id, region.X, region.Y, region.Width, region.Height);
    }

    [RelayCommand]
    private void SwitchEngine()
    {
        var config = _configManager.CurrentConfig;
        var newEngineName = config.PreferredEngine == "DeepL"
            ? "MicrosoftTranslator"
            : "DeepL";

        _configManager.UpdateAsync(c =>
        {
            c.PreferredEngine = newEngineName;
        });

        // 找到对应引擎并切换
        var targetEngine = _translationService.Engines
            .FirstOrDefault(e => e.Name == newEngineName);

        if (targetEngine != null && targetEngine.IsAvailable)
        {
            // 重新注册让 TranslationService 更新活跃引擎
            _logger.LogInformation("Switching engine to {Engine}", newEngineName);
            StatusText = $"翻译引擎已切换为 {targetEngine.DisplayName}";
        }
        else
        {
            StatusText = $"引擎 {newEngineName} 不可用（请配置 API Key）";
        }
    }

    [RelayCommand]
    private void OpenSettings()
    {
        var settingsWindow = _serviceProvider.GetRequiredService<SettingsWindow>();
        settingsWindow.Owner = App.Current.Windows.OfType<MainWindow>().FirstOrDefault();
        settingsWindow.ShowDialog();
    }
}
