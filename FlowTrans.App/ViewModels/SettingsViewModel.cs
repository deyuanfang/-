using CommunityToolkit.Mvvm.ComponentModel;

namespace FlowTrans.App.ViewModels;

/// <summary>
/// 设置面板 ViewModel，Sprint 5 实现完整功能
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    // TODO: Sprint 5 - 绑定设置面板所有控件
    [ObservableProperty]
    private string sourceLanguage = "auto";

    [ObservableProperty]
    private string targetLanguage = "zh";
}
