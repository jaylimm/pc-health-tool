# PC Health Tool

[English](README.md) | **简体中文**

一款 Windows 10/11 桌面应用（C# / WPF，.NET 10），用于诊断常见的电脑问题并安全地修复。

**先报告，后修复；无 AI，无遥测。** 扫描只读取信息。只有在你点击某项修复并确认后才会做出更改；每项更改都会记录下来，大多数可以撤销。应用唯一的网络流量是你主动运行的 ping 和连接检查，以及你开启后的更新检查。

## 功能

| 页面 | 作用 |
|---|---|
| **进程** | 实时显示每个应用的 CPU 和内存占用，以及整体 CPU、GPU 和内存使用率。可以逐个结束任务，也可以用 **安静模式** 一次结束多个应用。 |
| **启动与后台** | 列出启动应用、启动文件夹项目、Microsoft Store 应用（如 Copilot）、计划任务和服务，并可将其禁用。 |
| **网络** | 诊断以太网和 Wi-Fi 问题，包括会导致随机断线的节能设置。还提供连接质量测试和后台以太网断线记录。 |
| **驱动程序** | 标出有问题的设备和过旧的驱动程序，并通过 Windows 更新检查驱动程序更新。 |
| **健康检查** | 存储空间、磁盘健康、垃圾文件大小、崩溃记录、Windows 更新、启动时间和系统文件检查。可导出 HTML 报告。 |
| **更改记录** | 应用做过的每项更改，可撤销。 |

每个进程和启动项都有安全标签（**安全**、**谨慎**、**避免**、**已锁定**），鼠标悬停在标签上可查看原因。标签来自 [SafetyAdvisor.cs](src/PcHealthTool/Services/SafetyAdvisor.cs) 中的关键字规则，仅供参考。关键的 Windows 进程、安全软件和 Microsoft 服务始终受保护。

可在 **设置** 中更改主题、字体、文字大小和语言（English 或简体中文，并可选择中文字体）。默认跟随 Windows 显示语言。

## 开始使用

**[下载 PcHealthTool.exe](https://github.com/jaylimm/pc-health-tool/releases/latest/download/PcHealthTool.exe)**（Windows 10/11 x64），或查看所有[版本](https://github.com/jaylimm/pc-health-tool/releases)。

1. 运行 `PcHealthTool.exe`。已内置 .NET，无需另外安装任何东西。
2. 点击横幅中的 **安装**。应用会被添加到开始菜单、桌面和 **设置 → 应用** 中，仅为当前帐户安装，不需要管理员权限。之后可以删除下载的 exe。
3. 需要管理员权限的操作（服务、网络适配器设置、`DISM`/`sfc`），请点击侧边栏底部的 **以管理员身份重新启动**。

> 该 exe 没有代码签名，SmartScreen 可能会发出警告。点击 **更多信息 → 仍要运行** 即可。

**更新。** 打开 **设置 → 应用 → 自动检查更新** 后，应用每天向 GitHub 查询一次最新版本（不会发送任何关于你电脑的信息）。有新版本时会显示横幅，点击 **下载并更新** 即可：应用会下载新版本、关闭、替换自身并重新打开，保留你的设置和记录。此功能默认关闭；点击 **立即检查** 可手动检查一次。也可以运行新版本的 exe，然后点击 **更新已安装的应用**。

命令行参数：`--tray` 启动后隐藏在系统托盘，`--uninstall` 卸载应用。

### 键盘快捷键

| 快捷键 | 作用 |
|---|---|
| `Ctrl+1` … `Ctrl+7` | 切换页面 |
| `Ctrl+,` | 设置 |
| `Ctrl+F` | 搜索 |
| `F5` / `Ctrl+R` | 刷新或运行扫描 |
| `Ctrl +` / `Ctrl −` / `Ctrl+0` | 文字大小 |

## 操作与风险

| 操作 | 风险 | 撤销 | 管理员 |
|---|---|---|---|
| 结束任务 / 安静模式 | 低：该应用中未保存的内容会丢失 | 重新打开应用 | 仅结束其他用户的进程时需要 |
| 禁用启动应用或启动文件夹项目 | 低 | 可以 | 仅“所有用户”项目需要 |
| 禁用 Microsoft Store 应用自启动 | 低 | 可以 | 否 |
| 禁用计划任务 | 低–中 | 可以 | 有时需要 |
| 将服务设为手动 | 中。Microsoft 服务不可更改。 | 可以 | 是 |
| 关闭网络适配器节能 / 节能以太网 | 低：网络会断开约 5 秒 | 可以 | 是 |
| 重新启用适配器、续订 IP、刷新 DNS | 低 | — | 大多需要 |

应用从不安装驱动程序，也从不删除文件。它会引导你前往官方驱动程序来源和 Windows 存储感知。

## 排查以太网断线

1. **网络 → 运行网络诊断**，然后应用它找到的节能相关修复。
2. 从笔记本电脑厂商或芯片厂商（Realtek、Intel）处更新以太网驱动程序。
3. 打开 **在后台记录以太网断线**。每次断线都会记录时间、电脑是否刚从睡眠中唤醒，以及是否在使用电池。
4. 发生断线时运行 **连接质量测试**。到路由器有丢包，说明是本地问题（网线、网口、适配器或驱动程序）；只有到互联网有丢包，则问题在路由器、调制解调器或网络服务商。

## 数据

所有数据都保存在 `%LOCALAPPDATA%\PcHealthTool\`：

| 文件 | 内容 |
|---|---|
| `settings.json` | 偏好设置 |
| `actions.json` | 更改记录 |
| `ethernet-log.csv` | 以太网断线记录 |
| `error.log` | 意外错误 |

HTML 报告保存在“文档”文件夹中。

## 从源代码构建

需要 [.NET 10 SDK](https://dotnet.microsoft.com/download)。

```powershell
dotnet build
dotnet test
dotnet publish src\PcHealthTool\PcHealthTool.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```

```
src/PcHealthTool/
  Localization/  界面翻译（zh-CN.*.json，以英文原文为键）
  Services/      扫描、操作、设置、主题
  Views/         每个侧边栏项目对应一个 WPF 页面
  Models/        检查结果和修复定义
tests/PcHealthTool.Tests/   单元测试
```

### 发布新版本

GitHub Actions（[release.yml](.github/workflows/release.yml)）会对每次推送到 `main` 的代码进行构建和测试。要发布新版本，只需提高 [PcHealthTool.csproj](src/PcHealthTool/PcHealthTool.csproj) 中的 `<Version>`（例如 `0.7.0` → `0.8.0`）并推送。工作流会自动生成 `PcHealthTool.exe`，并根据提交记录创建 `v0.8.0` 版本。开启了自动检查更新的应用会在一天内提示更新。没有修改版本号的推送只会构建和测试。
