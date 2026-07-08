using System.Windows;
using FlowTrans.App.ViewModels;

namespace FlowTrans.App.Views;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    /// <summary>
    /// 关闭窗口时隐藏到托盘而非退出
    /// </summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // 关闭窗口时隐藏到系统托盘
        e.Cancel = true;
        Hide();
    }
}
