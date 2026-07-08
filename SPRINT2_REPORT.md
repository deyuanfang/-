# Sprint 2 完成报告

**日期**: 2026-07-08  
**Sprint**: 2 — OCR 检测 PoC  
**状态**: ✅ 代码已完成

## 新建文件

### Core 层（3 个）
| 文件 | 说明 |
|---|---|
| `Core/Detection/IOcrService.cs` | OCR 服务接口（RecognizeAsync + 可用语言列表） |
| `Core/Detection/CaptureRegion.cs` | 翻译区域数据模型（坐标、尺寸、状态、OCR/翻译缓存） |
| `Core/Detection/ILanguageDetector.cs` | 语言检测接口（Detect + GetConfidence） |

### Infrastructure 层（4 个）
| 文件 | 说明 |
|---|---|
| `Infrastructure/Detection/OcrService.cs` | Windows.Media.Ocr 封装，含 SoftwareBitmap 转换、语言提示切换引擎、性能计时 |
| `Infrastructure/Detection/ScreenCaptureService.cs` | GDI+ Graphics.CopyFromScreen 截图服务，含 Bitmap→Bytes 转换和计时 |
| `Infrastructure/Detection/LanguageDetector.cs` | 基于字符集分析的语言检测器（CJK Unicode Range 判定中文，阈值 15%） |
| `Infrastructure/Detection/RegionManager.cs` | 翻译区管理（ConcurrentDictionary + 增删改事件 + 文本缓存） |

### App 层（3 个）
| 文件 | 说明 |
|---|---|
| `Views/RegionSelector.xaml.cs` | 全屏半透明框选窗口（拖拽绘制 SelectionRect + ESC 取消 + RegionSelected 事件） |
| `Views/OnboardingWindow.xaml` + `.cs` | 首次引导窗口（3 步：语言方向 → 框选区域 → 完成，逐步式 UI） |

### Test 层（1 个）
| 文件 | 说明 |
|---|---|
| `Tests/Detection/LanguageDetectorTests.cs` | 语言检测器测试（英文/中文/混合/边界 case/空文本） |

## 修改文件

| 文件 | 变更 |
|---|---|
| `App.xaml.cs` | 注册 Sprint 2 服务（OcrService, ScreenCaptureService, LanguageDetector, RegionManager）+ 接通引导流程 + 注册 OnboardingWindow 和 RegionSelector |
| `ViewModels/MainViewModel.cs` | 实现 SelectRegion 命令（隐藏主窗口 → 打开框选 → 保存区域 → 恢复主窗口）|

## 端到端流程（可验证）

```
启动 App → 首次运行触发 OnboardingWindow
  → Step 1: 选择翻译方向（英→中 / 中→英）
  → Step 2: 全屏遮罩拖拽框选区域
  → Step 3: 显示完成页（快捷键提示）
  → 保存区域到 RegionManager + 配置标记 FirstRun=false
  → 回到主窗口，状态面板显示"X 个区域（Y 个活动）"

主窗口点「选择翻译区域」
  → 隐藏主窗口 → 打开 RegionSelector
  → 拖拽绿色虚线矩形 → 松开保存区域
  → 回到主窗口，RegionManager 更新
```

## 技术要点

- **OCR 引擎**: 首选 `zh-Hans` 中文引擎，不可用则回退系统用户语言引擎
- **图像格式**: Bitmap(BMP) → SoftwareBitmap(BGRA8 Premultiplied) — WinRT OCR 硬要求
- **语言检测**: 遍历字符判断 Unicode Range，CJK 区的字符被计为中文。15% 阈值平衡中英混合场景
- **线程安全**: RegionManager 使用 ConcurrentDictionary，支持多翻译区并发检测
- **性能**: ScreenCaptureService 提供计时方法，OcrService 内嵌 Stopwatch 日志

## TODO 标记（仍待后续 Sprint）

- `MainViewModel.cs:115` — Sprint 3: 引擎切换完善
- `TrayService.cs:22` — 替换图标
- `SettingsWindow.xaml` — Sprint 5: 标签页完善
- `MainWindow.xaml` 样式引用 — 需要定义 PrimaryButtonStyle / SecondaryButtonStyle 资源

## 下一步：Sprint 3

- 翻译引擎集成（DeepL API + ITranslationEngine 实现）
- TranslationService 引擎注册 + 优先级策略
- 翻译缓存（CacheService + SQLite）
- 端到端：OCR → 翻译 → 日志输出
