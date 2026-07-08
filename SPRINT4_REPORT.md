# Sprint 4 完成报告

**日期**: 2026-07-08  
**Sprint**: 4 — 覆盖层渲染 + Hook 检测 + 调度器  
**状态**: ✅ 代码已完成（端到端闭环打通）

## 新建文件（9 个）

### Core 层（2 个）
| 文件 | 说明 |
|---|---|
| `Detection/IDetectionScheduler.cs` | 检测调度器接口（Start/Stop/Pause + TranslationReady 事件），含 DetectionState 状态机和 DetectionResult 数据模型 |
| `Rendering/RenderUpdateEventArgs.cs` | 渲染更新参数（原文行坐标、翻译文本、区域信息、样式配置） |

### Infrastructure 层（3 个）
| 文件 | 说明 |
|---|---|
| `Detection/UiaTextCapture.cs` | UIA Hook 实现：WindowFromPoint → GetFocus → WM_GETTEXT → ChildWindowFromPoint 多层捕获 |
| `Detection/MsaaTextCapture.cs` | MSAA 降级实现：AccessibleObjectFromPoint → GetWindowText，覆盖遗留 WinForms 应用 |
| `Detection/DetectionScheduler.cs` | **核心调度器**：Timer 驱动 → Hook(优先)→OCR(降级)→去重→语言检测→翻译(缓存优先)→TranslationReady 事件。含状态机防重入、动态频率调整 |

### App 层（2 个）
| 文件 | 说明 |
|---|---|
| `Rendering/OverlayWindow.cs` | **透明覆盖层窗口**：WS_EX_TRANSPARENT+LAYERED+TOPMOST+NOACTIVATE 四标志，FormattedText→DrawingVisual→RenderTargetBitmap→UpdateLayeredWindow 完整管线，颜色/位置/边界/透明度全可配置 |
| `Rendering/OverlayRenderer.cs` | 渲染管理器：订阅 DetectionScheduler.TranslationReady → 转换 RenderUpdateEventArgs → Dispatcher.Invoke 更新 OverlayWindow |

### Test 层（2 个）
| 文件 | 说明 |
|---|---|
| `Detection/DetectionSchedulerTests.cs` | 调度器单元测试（Start/Stop/Pause/事件订阅） |
| `Integration/OcrToTranslationPipelineTests.cs` | 集成测试（语言检测→区域管理→缓存链路） |

## 修改文件（2 个）

| 文件 | 变更 |
|---|---|
| `App.xaml.cs` | 注册 Hook(UIA+MSAA)、DetectionScheduler、OverlayWindow、OverlayRenderer；启动时自动初始化调度器和覆盖层；退出时 Stop 调度器 |
| `TrayService.cs` | 实现"启用翻译"开关（调度器 Start/Stop + 覆盖层 Show/Hide）；实现"设置"菜单项（打开 SettingsWindow）；添加 AppExtensions 扩展方法 |

## 端到端数据流

```
Timer(500ms) → DetectionScheduler.OnTimerTick()
  ├── [Hook] UiaTextCapture → MSAA → 失败
  └── [OCR]  ScreenCapture.CaptureRegion() → OcrService.RecognizeAsync()
       └── [去重] 对比 LastRecognizedText → 变化
            └── [语言] LanguageDetector.Detect() → "en"/"zh"
                 └── [缓存] CacheService.Get() → 命中/未命中
                      ├─ 命中: 直接返回
                      └─ 未命中: TranslationService.TranslateAsync(引擎降级)
                           └── CacheService.Set()
                                └── TranslationReady 事件
                                     └── OverlayRenderer.OnTranslationReady()
                                          └── Dispatcher.Invoke → OverlayWindow.UpdateContent()
                                               └── UpdateLayeredWindow(逐像素 Alpha 合成)
```

## 关键技术实现

- **覆盖层穿透**: WS_EX_TRANSPARENT 实现鼠标事件完全穿透到下层应用，用户仍可正常浏览/点击
- **LayeredWindow 渲染**: DrawingVisual→RenderTargetBitmap→CreateDIBSection→UpdateLayeredWindow，完整 GDI+ 管线
- **防重入**: DetectionScheduler 使用 lock + TrySetState 防止并发检测，避免覆盖层闪烁
- **调度器状态机**: Idle→Detecting→Translating→Rendering→Idle 五态循环

## TODO（后续 Sprint）

- `App.xaml.cs:119` — Sprint 5: 实现 ConfigManager
- `TrayService.cs:18` — 替换图标
- `MainWindow.xaml` — PrimaryButtonStyle/SecondaryButtonStyle 资源定义
- `App.xaml.cs:53` — Sprint 5: 开机自启 + HotkeyManager
- OverlayWindow 未在 App.xaml.cs 中显式打开（由 OverlayRenderer.Show() 控制），入口逻辑已在 OnStartup 中

## 下一步：Sprint 5

- 设置面板（标签页：引擎/显示/快捷键/关于）
- ConfigManager（SQLite 存储 + 热重载）
- HotkeyManager（WH_KEYBOARD_LL 全局快捷键）
- 开机自启（注册表 Run 键）
- Squirrel.Windows 自动更新集成
- 首次引导页完善
