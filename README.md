# FlowTrans - 桌面实时翻译软件

## 项目简介
Windows 桌面端实时翻译软件，自动检测屏幕上显示内容的语言，并将文本翻译为用户指定的目标语言。

## 技术栈
- **UI 框架**: WPF (.NET 8)
- **MVVM**: CommunityToolkit.Mvvm
- **DI**: Microsoft.Extensions.DependencyInjection
- **OCR**: Windows.Media.Ocr
- **翻译**: DeepL API / Microsoft Translator API
- **数据库**: SQLite (Microsoft.Data.Sqlite)
- **打包**: WiX Toolset v4
- **测试**: xUnit.net

## 项目结构
```
FlowTrans/
├── FlowTrans.App/                  # WPF 主工程（启动项）
├── FlowTrans.Core/                 # 领域服务层
├── FlowTrans.Infrastructure/       # 基础设施层
├── FlowTrans.Tests/                # 单元测试
├── FlowTrans.Installer/            # WiX 安装工程
└── .github/workflows/              # CI/CD
```

## 环境要求
- Windows 10 21H2+ / Windows 11
- .NET 8.0 SDK
- Visual Studio 2022 Community 或 JetBrains Rider

## 快速开始
```bash
git clone <repo-url>
cd FlowTrans
dotnet restore
dotnet build
dotnet run --project FlowTrans.App
```
