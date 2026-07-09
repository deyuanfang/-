using Microsoft.Win32;
using Microsoft.Extensions.Logging;
using System.Reflection;

namespace FlowTrans.Infrastructure.SystemIntegration;

/// <summary>
/// 系统集成服务：开机自启、自动更新检查
/// </summary>
public class SystemIntegrationService
{
    private readonly ILogger<SystemIntegrationService> _logger;
    private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "FlowTrans";

    public SystemIntegrationService(ILogger<SystemIntegrationService> logger)
    {
        _logger = logger;
    }

    /// <summary>是否已设置开机自启</summary>
    public bool IsAutoStartEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            var value = key?.GetValue(AppName) as string;
            return !string.IsNullOrEmpty(value);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read auto-start registry key");
            return false;
        }
    }

    /// <summary>设置开机自启</summary>
    public bool EnableAutoStart()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key == null) return false;

            var exePath = Environment.ProcessPath ?? Assembly.GetExecutingAssembly().Location;
            key.SetValue(AppName, $"\"{exePath}\" --autostart");
            _logger.LogInformation("Auto-start enabled: {Path}", exePath);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to enable auto-start");
            return false;
        }
    }

    /// <summary>取消开机自启</summary>
    public bool DisableAutoStart()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key == null) return false;

            key.DeleteValue(AppName, throwOnMissingValue: false);
            _logger.LogInformation("Auto-start disabled");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to disable auto-start");
            return false;
        }
    }

    /// <summary>设置/取消开机自启</summary>
    public void SetAutoStart(bool enabled)
    {
        if (enabled)
            EnableAutoStart();
        else
            DisableAutoStart();
    }

    /// <summary>获取当前版本号</summary>
    public static string GetVersion() =>
        Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion ?? "1.0.0";
}
