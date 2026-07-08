# Sprint 5 完成报告

**日期**: 2026-07-08  
**Sprint**: 5 — 设置面板 + 系统集成  
**状态**: ✅ 代码已完成

## 新建文件（7 个）

### Infrastructure 层（3 个）
| 文件 | 说明 |
|---|---|
| `Configuration/ConfigManager.cs` | **正式配置管理器**：SQLite JSON 序列化存储、Load/Save/UpdateAsync、热重载、SemaphoreSlim 并发保存、ConfigChanged 事件 |
| `Input/HotkeyManager.cs` | 全局快捷键管理器：WH_KEYBOARD_LL 低级别钩子、Ctrl/Shift/Alt/Win 多修饰键、HotkeyCombination 解析/匹配/ToString 往返、冲突检测 |
| `System/SystemIntegrationService.cs` | 系统集成服务：开机自启（注册表 Run 键）、版本号获取、自动更新占位 |

### UI 层（2 个）
| 文件 | 说明 |
|---|---|
| `Views/SettingsWindow.xaml` | **完整设置窗口**：4 个标签页（引擎/显示/快捷键/系统）、DeepL+MS Translator API Key 配置、样式滑块、快捷键自定义、缓存管理、关于信息 |
| `Views/SettingsWindow.xaml.cs` | 设置窗口后台：加载当前配置→用户编辑→确定保存/取消恢复（AppConfig 深拷贝回滚）|

### Test 层（1 个）
| 文件 | 说明 |
|---|---|
| `Tests/Configuration/ConfigManagerAndHotkeyTests.cs` | ConfigManager 持久化+事件测试，HotkeyCombination 解析/匹配/往返 5 个测试 |

## 修改文件

| 文件 | 变更 |
|---|---|
| `App.xaml.cs` | 替换 NullConfigManager → ConfigManager、注册 HotkeyManager + SystemIntegrationService、RegisterHotkeys 方法绑定 3 组快捷键、开机自启静默启动（--autostart）、退出时 Stop HotkeyManager |

## 设置面板功能

```
[翻译引擎]               [显示]                [快捷键]               [系统]
├─ DeepL API Key       ├─ 字体大小滑块      ├─ 切换翻译 Ctrl+Shift+T  ├─ 开机自启
├─ MS Translator Key   ├─ 字体颜色          ├─ 切换引擎 Ctrl+Shift+F  ├─ 引导页开关
├─ Azure Region        ├─ 不透明度滑块      ├─ 重选区域 Ctrl+Shift+R  ├─ 版本信息
└─ 清除翻译缓存        └─ 显示背景开关      └─ 自定义输入框           └─ 技术栈信息
```

## 全局快捷键注册

```
Ctrl+Shift+T → OverlayRenderer.Toggle()   // 显示/隐藏翻译覆盖层
Ctrl+Shift+F → MainViewModel.SwitchEngine  // 切换翻译引擎
Ctrl+Shift+R → MainViewModel.SelectRegion  // 重新框选翻译区域
```

## 配置文件持久化

- 存储位置：`%LocalAppData%\FlowTrans\flowtrans.db` → `config` 表
- 格式：JSON（Newtonsoft.Json 序列化）
- 首次运行自动写入默认值，后续启动从 DB 加载
- `UpdateAsync` 写操作防并发（SemaphoreSlim）

## 完成度总结（Sprint 1-5）

| Sprint | 主题 | 文件数 | 核心能力 |
|---|---|---|---|
| S1 | 项目初始化 | ~15 | 工程结构/DI/托盘/CI |
| S2 | OCR PoC | ~8 | 框选/截图/OCR/语言检测/引导 |
| S3 | 翻译引擎 | ~6 | DeepL/MS Translator/缓存/引擎降级 |
| S4 | 覆盖层+Hook | ~9 | 透明覆盖层/UIA/MSAA Hook/调度器 |
| S5 | 设置+系统 | ~7 | 完整设置面板/快捷键/开机自启/热配置 |
| **总计** | | **~45 个源文件** | **V1.0 核心功能闭环** |

## 下一步：Sprint 6（降级链 + 安装包）

- WiX MSI 安装包制作
- 代码签名准备
- 降级链完善（Hook 各层降级日志）
- 最终集成测试
