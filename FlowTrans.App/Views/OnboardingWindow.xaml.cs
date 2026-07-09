using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace FlowTrans.App.Views;

/// <summary>
/// 首次使用引导窗口，3 步流程：选方向 → 框区域 → 完成
/// </summary>
public partial class OnboardingWindow : Window
{
    private int _step = 1;

    /// <summary>配置结果：源语言</summary>
    public string SelectedSourceLang { get; private set; } = "en";

    /// <summary>配置结果：目标语言</summary>
    public string SelectedTargetLang { get; private set; } = "zh";

    /// <summary>选中的翻译区域</summary>
    public Rect? SelectedRegion { get; private set; }

    /// <summary>用户跳过了引导</summary>
    public bool WasSkipped { get; private set; }

    public OnboardingWindow()
    {
        InitializeComponent();
        DataContext = this;
        UpdateStep();
    }

    private void UpdateStep()
    {
        StepTitle = _step switch
        {
            1 => "第 1 步，共 3 步",
            2 => "第 2 步，共 3 步",
            3 => "第 3 步，共 3 步",
            _ => ""
        };

        Step1Panel.Visibility = _step == 1 ? Visibility.Visible : Visibility.Collapsed;
        Step2Panel.Visibility = _step == 2 ? Visibility.Visible : Visibility.Collapsed;
        Step3Panel.Visibility = _step == 3 ? Visibility.Visible : Visibility.Collapsed;

        PrevButton.Visibility = _step > 1 ? Visibility.Visible : Visibility.Collapsed;
        NextButton.Content = _step == 3 ? "完成" : "下一步";
        SkipButton.Visibility = _step == 3 ? Visibility.Collapsed : Visibility.Visible;

        // 更新步骤指示器
        Dot1.Fill = GetDotBrush(1);
        Dot2.Fill = GetDotBrush(2);
        Dot3.Fill = GetDotBrush(3);
    }

    private Brush GetDotBrush(int step) =>
        _step >= step
            ? new SolidColorBrush(Color.FromRgb(52, 152, 219))
            : new SolidColorBrush(Color.FromRgb(221, 221, 221));

    private static readonly DependencyProperty StepTitleProperty =
        DependencyProperty.Register(nameof(StepTitle), typeof(string),
            typeof(OnboardingWindow));

    private string StepTitle
    {
        get => (string)GetValue(StepTitleProperty);
        set => SetValue(StepTitleProperty, value);
    }

    private void OnPrevClick(object sender, RoutedEventArgs e)
    {
        if (_step > 1)
        {
            _step--;
            UpdateStep();
        }
    }

    private void OnNextClick(object sender, RoutedEventArgs e)
    {
        if (_step == 1)
        {
            // 保存语言方向
            if (EnToZh.IsChecked == true)
            {
                SelectedSourceLang = "en";
                SelectedTargetLang = "zh";
            }
            else
            {
                SelectedSourceLang = "zh";
                SelectedTargetLang = "en";
            }

            _step = 2;
            UpdateStep();
        }
        else if (_step == 2)
        {
            // 打开框选窗口
            var selector = new RegionSelector();
            selector.RegionSelected += (s, rect) =>
            {
                SelectedRegion = rect;
                Dispatcher.Invoke(() =>
                {
                    _step = 3;
                    UpdateStep();
                });
            };
            selector.ShowDialog();

            // 如果用户取消了框选，停留在步骤 2
            if (SelectedRegion == null)
                return;
        }
        else if (_step == 3)
        {
            // 完成
            DialogResult = true;
            Close();
        }
    }

    private void OnSkipClick(object sender, RoutedEventArgs e)
    {
        WasSkipped = true;
        DialogResult = true;
        Close();
    }
}
