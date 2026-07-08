using System.Windows;
using FlowTrans.App.Rendering;
using FlowTrans.Core.Detection;
using FlowTrans.Infrastructure.Detection;
using Hardcodet.Wpf.TaskbarNotification;
using Microsoft.Extensions.DependencyInjection;

namespace FlowTrans.App;

/// <summary>
/// 系统托盘服务：管理托盘图标和右键菜单
/// </summary>
public class TrayService
{
    private TaskbarIcon? _trayIcon;

    public void Initialize()
    {
        _trayIcon = new TaskbarIcon
        {
            // TODO: Sprint 5 - 替换为实际图标文件
            ToolTipText = "FlowTrans - 桌面实时翻译"
        };

        _trayIcon.TrayLeftMouseUp += OnTrayLeftClick;

        var contextMenu = new System.Windows.Controls.ContextMenu();

        var showItem = new System.Windows.Controls.MenuItem { Header = "显示主窗口" };
        showItem.Click += (s, e) => ShowMainWindow();

        var toggleItem = new System.Windows.Controls.MenuItem { Header = "启用翻译" };
        toggleItem.IsCheckable = true;
        toggleItem.IsChecked = false;
        toggleItem.Click += (s, e) =>
        {
            var overlayRenderer = GetOverlayRenderer();
            var scheduler = GetScheduler();

            if (toggleItem.IsChecked)
            {
                overlayRenderer?.Show();
                scheduler?.Start();
            }
            else
            {
                overlayRenderer?.Hide();
                scheduler?.Stop();
            }
        };

        var settingsItem = new System.Windows.Controls.MenuItem { Header = "设置" };
        settingsItem.Click += (s, e) =>
        {
            var settingsWindow = App.Current.Windows
                .OfType<Views.SettingsWindow>().FirstOrDefault()
                ?? App.Current.GetServiceProvider().GetRequiredService<Views.SettingsWindow>();
            settingsWindow.Owner = App.Current.Windows.OfType<Views.MainWindow>().FirstOrDefault();
            settingsWindow.ShowDialog();
        };

        var separator = new System.Windows.Controls.Separator();

        var exitItem = new System.Windows.Controls.MenuItem { Header = "退出" };
        exitItem.Click += (s, e) =>
        {
            _trayIcon?.Dispose();
            Application.Current.Shutdown();
        };

        contextMenu.Items.Add(showItem);
        contextMenu.Items.Add(toggleItem);
        contextMenu.Items.Add(separator);
        contextMenu.Items.Add(settingsItem);
        contextMenu.Items.Add(exitItem);

        _trayIcon.ContextMenu = contextMenu;
    }

    private void OnTrayLeftClick(object sender, RoutedEventArgs e)
    {
        ShowMainWindow();
    }

    private static void ShowMainWindow()
    {
        var mainWindow = Application.Current.Windows.OfType<Views.MainWindow>().FirstOrDefault();
        if (mainWindow != null)
        {
            mainWindow.Show();
            mainWindow.WindowState = WindowState.Normal;
            mainWindow.Activate();
        }
    }

    private static OverlayRenderer? GetOverlayRenderer()
    {
        var app = (App)Application.Current;
        return app.GetServiceProvider().GetService<OverlayRenderer>();
    }

    private static IDetectionScheduler? GetScheduler()
    {
        var app = (App)Application.Current;
        return app.GetServiceProvider().GetService<IDetectionScheduler>();
    }
}

/// <summary>
/// 扩展方法：从 App 实例获取 IServiceProvider
/// </summary>
public static class AppExtensions
{
    public static IServiceProvider GetServiceProvider(this App app)
    {
        var field = typeof(App).GetField("_serviceProvider",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        return (IServiceProvider)field!.GetValue(app)!;
    }
}
