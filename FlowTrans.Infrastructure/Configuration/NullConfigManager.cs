using FlowTrans.Core.Configuration;

namespace FlowTrans.Infrastructure.Configuration;

/// <summary>
/// 空配置管理器，用于 Sprint 1-4 阶段占位。
/// Sprint 5 将替换为完整的基于 SQLite 的实现。
/// </summary>
public class NullConfigManager : IConfigManager
{
    public AppConfig CurrentConfig { get; } = AppConfig.CreateDefault();

    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveAsync() => Task.CompletedTask;
    public Task UpdateAsync(Action<AppConfig> update)
    {
        update(CurrentConfig);
        ConfigChanged?.Invoke(this, CurrentConfig);
        return Task.CompletedTask;
    }

    public event EventHandler<AppConfig>? ConfigChanged;
}
