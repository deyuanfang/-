namespace FlowTrans.Core.Configuration;

/// <summary>
/// 配置管理服务接口
/// </summary>
public interface IConfigManager
{
    /// <summary>当前配置</summary>
    AppConfig CurrentConfig { get; }

    /// <summary>加载配置</summary>
    Task LoadAsync();

    /// <summary>保存配置</summary>
    Task SaveAsync();

    /// <summary>更新配置项</summary>
    Task UpdateAsync(Action<AppConfig> update);

    /// <summary>配置变更事件</summary>
    event EventHandler<AppConfig>? ConfigChanged;
}
