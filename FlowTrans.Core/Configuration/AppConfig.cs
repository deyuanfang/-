namespace FlowTrans.Core.Configuration;

/// <summary>
/// 应用配置数据模型
/// </summary>
public class AppConfig
{
    // === 翻译设置 ===
    public string SourceLanguage { get; set; } = "auto";
    public string TargetLanguage { get; set; } = "zh";
    public string PreferredEngine { get; set; } = "DeepL";

    // === 引擎配置 ===
    public string DeepLApiKey { get; set; } = string.Empty;
    public string MsTranslatorApiKey { get; set; } = string.Empty;
    public string MsTranslatorRegion { get; set; } = "chinaeast2";

    // === 检测设置 ===
    public int DetectionIntervalMs { get; set; } = 500;
    public int IdleDetectionIntervalMs { get; set; } = 2000;
    public bool UseHookFirst { get; set; } = true;

    // === 显示设置 ===
    public double TranslationFontSize { get; set; } = 14;
    public string TranslationFontColor { get; set; } = "#888888";
    public double OverlayOpacity { get; set; } = 0.85;
    public bool ShowBackground { get; set; } = false;

    // === 快捷键 ===
    public string HotkeyToggleTranslation { get; set; } = "Ctrl+Shift+T";
    public string HotkeySwitchEngine { get; set; } = "Ctrl+Shift+F";
    public string HotkeyReselectRegion { get; set; } = "Ctrl+Shift+R";

    // === 系统 ===
    public bool AutoStart { get; set; } = false;
    public bool FirstRun { get; set; } = true;

    /// <summary>创建默认配置</summary>
    public static AppConfig CreateDefault() => new();
}
