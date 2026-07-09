using System;
using System.IO;
using System.Net.Http;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using IHttpClientFactory = System.Net.Http.IHttpClientFactory;
using FlowTrans.App.Rendering;
using FlowTrans.App.Views;
using FlowTrans.App.ViewModels;
using FlowTrans.Core.Caching;
using FlowTrans.Core.Configuration;
using FlowTrans.Core.Detection;
using FlowTrans.Core.Translation;
using FlowTrans.Infrastructure.Caching;
using FlowTrans.Infrastructure.Configuration;
using FlowTrans.Infrastructure.Data;
using FlowTrans.Infrastructure.Detection;
using FlowTrans.Infrastructure.Input;
using FlowTrans.Infrastructure.SystemIntegration;
using FlowTrans.Infrastructure.Translation;
using Serilog;

namespace FlowTrans.App;

public partial class App : Application
{
    private IServiceProvider? _serviceProvider;
    private MainWindow? _mainWindow;
    private OverlayRenderer? _overlayRenderer;
    private DetectionScheduler? _scheduler;
    private HotkeyManager? _hotkeyManager;

    /// <summary>
    /// 公开 IServiceProvider，供 TrayService 等其他组件使用，避免反射。
    /// </summary>
    public IServiceProvider GetServiceProvider() => _serviceProvider!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ConfigureLogging();
        _serviceProvider = ConfigureServices();

        Log.Information("FlowTrans starting...");

        // Sprint 5: 配置管理器（替换 NullConfigManager）
        var configManager = _serviceProvider.GetRequiredService<IConfigManager>();

        // Sprint 5: 开机自启检查（静默启动时隐藏主窗口）
        var args = Environment.GetCommandLineArgs();
        var isSilent = args.Contains("--autostart") || args.Contains("--minimized");
        var showMainWindow = !isSilent;

        // Sprint 2: 首次运行显示引导页
        if (configManager.CurrentConfig.FirstRun)
        {
            ShowOnboarding(showMainWindow);
        }

        // Sprint 4: 启动检测调度器和覆盖层
        var ds = _serviceProvider.GetRequiredService<IDetectionScheduler>();
        _scheduler = (DetectionScheduler)ds;
        _overlayRenderer = _serviceProvider.GetRequiredService<OverlayRenderer>();
        _overlayRenderer.Subscribe(ds);

        // Sprint 5: 注册全局快捷键
        _hotkeyManager = _serviceProvider.GetRequiredService<HotkeyManager>();
        RegisterHotkeys(_hotkeyManager, configManager.CurrentConfig);
        _hotkeyManager.Start();

        // 如果有翻译区域且有引擎可用，启动调度器
        var regionManager = _serviceProvider.GetRequiredService<RegionManager>();
        var transService = _serviceProvider.GetRequiredService<TranslationService>();
        if (regionManager.Regions.Count > 0 && transService.ActiveEngine?.IsAvailable == true)
        {
            _scheduler.Start();
            _overlayRenderer.Show();
        }

        _mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
        if (showMainWindow)
            _mainWindow.Show();

        // 初始化系统托盘
        var trayService = _serviceProvider.GetRequiredService<TrayService>();
        trayService.Initialize();
    }

    /// <summary>
    /// 显示首次使用引导流程（3 步：选方向 → 框区域 → 完成）
    /// </summary>
    private void ShowOnboarding(bool showMainWindowAfter)
    {
        var onboarding = new OnboardingWindow();
        var result = onboarding.ShowDialog();

        if (result == true)
        {
            var config = _serviceProvider!.GetRequiredService<IConfigManager>();
            _ = config.UpdateAsync(c =>
            {
                c.FirstRun = false;
                c.SourceLanguage = onboarding.SelectedSourceLang;
                c.TargetLanguage = onboarding.SelectedTargetLang;
            });

            // 如果用户框选了区域，保存到 RegionManager
            if (onboarding.SelectedRegion.HasValue)
            {
                var regionManager = _serviceProvider!.GetRequiredService<RegionManager>();
                var r = onboarding.SelectedRegion.Value;
                regionManager.AddRegion(new CaptureRegion
                {
                    Name = "默认翻译区",
                    X = (int)r.X,
                    Y = (int)r.Y,
                    Width = (int)r.Width,
                    Height = (int)r.Height
                });
            }

            Log.Information("Onboarding completed. Source={Src}, Target={Tgt}, HasRegion={HasR}",
                onboarding.SelectedSourceLang, onboarding.SelectedTargetLang,
                onboarding.SelectedRegion.HasValue);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _scheduler?.Stop();
        _hotkeyManager?.Stop();
        Log.Information("FlowTrans shutting down...");
        Log.CloseAndFlush();
        base.OnExit(e);
    }

    /// <summary>
    /// 注册全局快捷键
    /// </summary>
    private void RegisterHotkeys(HotkeyManager hotkeyManager, AppConfig config)
    {
        hotkeyManager.Register(config.HotkeyToggleTranslation, () =>
        {
            _overlayRenderer?.Toggle();
        });

        hotkeyManager.Register(config.HotkeySwitchEngine, () =>
        {
            var vm = _serviceProvider!.GetRequiredService<ViewModels.MainViewModel>();
            vm.SwitchEngineCommand.Execute(null);
        });

        hotkeyManager.Register(config.HotkeyReselectRegion, () =>
        {
            var vm = _serviceProvider!.GetRequiredService<ViewModels.MainViewModel>();
            vm.SelectRegionCommand.Execute(null);
        });

        Log.Information("Hotkeys registered: {Toggle}, {Switch}, {Reselect}",
            config.HotkeyToggleTranslation,
            config.HotkeySwitchEngine,
            config.HotkeyReselectRegion);
    }

    private static void ConfigureLogging()
    {
        var logPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FlowTrans", "logs", "flowtrans-.log");

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.Console()
            .WriteTo.File(logPath, rollingInterval: RollingInterval.Day)
            .CreateLogger();
    }

    private static IServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        // === 基础设施 ===
        var dbPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FlowTrans", "flowtrans.db");
        services.AddSingleton(new DatabaseManager(dbPath));

        // === 配置 ===
        services.AddSingleton<IConfigManager, ConfigManager>();

        // === 窗口 ===
        services.AddSingleton<MainWindow>();
        services.AddTransient<SettingsWindow>();
        services.AddTransient<OnboardingWindow>();
        services.AddTransient<RegionSelector>();

        // === ViewModels ===
        services.AddTransient<MainViewModel>();
        services.AddTransient<SettingsViewModel>();

        // === 服务 ===
        // Sprint 2: OCR 检测链路
        services.AddSingleton<RegionManager>();
        services.AddSingleton<ScreenCaptureService>();
        services.AddSingleton<IOcrService, OcrService>();
        services.AddSingleton<ILanguageDetector, LanguageDetector>();

        // Sprint 3: 翻译引擎 + 缓存
        services.AddSingleton<ICacheService, CacheService>();

        // HTTP 客户端（引擎各自注册）
        services.AddHttpClient("DeepL", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
        });
        services.AddHttpClient("MsTranslator", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
        });

        // TranslationService 注册引擎
        services.AddSingleton<TranslationService>(sp =>
        {
            var config = sp.GetRequiredService<IConfigManager>().CurrentConfig;
            var factory = sp.GetRequiredService<IHttpClientFactory>();
            var loggerFactory = sp.GetRequiredService<ILoggerFactory>();

            var deepLClient = factory.CreateClient("DeepL");
            var deepLEngine = new DeepLTranslationEngine(
                deepLClient, config.DeepLApiKey, isPro: false,
                loggerFactory.CreateLogger<DeepLTranslationEngine>());

            var msClient = factory.CreateClient("MsTranslator");
            var msEngine = new MicrosoftTranslatorEngine(
                msClient, config.MsTranslatorApiKey, config.MsTranslatorRegion,
                loggerFactory.CreateLogger<MicrosoftTranslatorEngine>());

            var ts = new TranslationService(loggerFactory.CreateLogger<TranslationService>());
            ts.RegisterEngine(deepLEngine, priority: 10);
            ts.RegisterEngine(msEngine, priority: 5);
            return ts;
        });

        // Sprint 4: Hook 检测 + 调度器 + 覆盖层渲染
        services.AddSingleton<ITextCapture, UiaTextCapture>();
        services.AddSingleton<ITextCapture, MsaaTextCapture>();
        services.AddSingleton<IDetectionScheduler, DetectionScheduler>();
        services.AddSingleton<OverlayWindow>();
        services.AddSingleton<OverlayRenderer>();

        // Sprint 5: 快捷键 + 系统集成
        services.AddSingleton<HotkeyManager>();
        services.AddSingleton<SystemIntegrationService>();

        services.AddSingleton<TrayService>();

        return services.BuildServiceProvider();
    }
}
