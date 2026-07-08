# Sprint 3 完成报告

**日期**: 2026-07-08  
**Sprint**: 3 — 翻译引擎集成  
**状态**: ✅ 代码已完成

## 新建文件

### Core 层（2 个）
| 文件 | 说明 |
|---|---|
| `Core/Translation/TranslationService.cs` | 翻译门面服务：引擎注册（按优先级排序）、自动切换、指数退避重试（最多 2 次，200ms 递增） |
| `Core/Caching/ICacheService.cs` | 翻译缓存接口：Get/Set/Count/EvictExpired/Clear |

### Infrastructure 层（3 个）
| 文件 | 说明 |
|---|---|
| `Infrastructure/Translation/DeepLTranslationEngine.cs` | DeepL API 封装（Free/Pro 双域名、FormUrlEncoded 请求体、语言代码规范化 EN-US/ZH、JSON 反序列化、Stopwatch 计时） |
| `Infrastructure/Translation/MicrosoftTranslatorEngine.cs` | MS Translator 封装（Azure 中国区节点免代理、Bearer Token 管理含 SemaphoreSlim 双重检查锁、语言代码规范化 zh-Hans/en、10 分钟 Token 有效期提前 1 分钟刷新） |
| `Infrastructure/Caching/CacheService.cs` | SQLite 缓存实现（SHA256 Key、INSERT OR REPLACE、last_accessed_at 跟踪、EvictExpired 批量淘汰） |

### Test 层（1 个）
| 文件 | 说明 |
|---|---|
| `Tests/Translation/CacheAndTranslationTests.cs` | 12 个测试：缓存 CRUD + TTL 淘汰 + 语言隔离 + TranslationService 引擎注册/降级/空文本 |

## 修改文件

| 文件 | 变更 |
|---|---|
| `App.xaml.cs` | 注册 TranslationService（工厂模式：读取配置 API Key → 创建 DeepL + MS Translator → RegisterEngine 双引擎）、注册 ICacheService、注册 IHttpClientFactory；添加 Microsoft.Extensions.Logging using |
| `ViewModels/MainViewModel.cs` | 注入 TranslationService，EngineSwitched 事件联动 UI，UpdateEngineStatus 方法，SwitchEngine 命令完善（运行时动态切换提示）|

## 翻译引擎架构

```
TranslationService (门面)
  ├── DeepLTranslationEngine (priority=10)
  │     └── DeepL API (api-free.deepl.com / api.deepl.com)
  └── MicrosoftTranslatorEngine (priority=5)
        └── Azure Translator (api.translator.azure.cn)
```

调用链：`TranslateAsync(text, from, to)`
→ 活跃引擎重试（最多 2 次，递增退避）
→ 失败则尝试下一个引擎
→ 全部失败返回 `[翻译失败]` 占位结果

## 缓存策略

- Key: `SHA256(原文|源语言|目标语言)`
- 每次读取更新 `last_accessed_at`
- TTL 默认 7 天，`EvictExpired(TimeSpan)` 可自定义
- `INSERT OR REPLACE` 保证写幂等

## TODO 标记（仍待后续 Sprint）

- `App.xaml.cs:119` — Sprint 5: 实现 ConfigManager
- API Key 目前从 `NullConfigManager` 读取空字符串（引擎 IsAvailable=false），需 Sprint 5 接入真实配置后生效
- `TrayService.cs` — 替换图标文件

## 下一步：Sprint 4

- OverlayWindow 透明覆盖层（WS_EX_TRANSPARENT + LayeredWindow 渲染）
- OverlayRenderer 翻译文本定位（根据 OCR Line Rect）
- HookService UIA 文本捕获
- DetectionScheduler 串联 Hook→OCR→翻译→渲染
- E2E：浏览器英文网页 → 中文翻译小字覆盖层
