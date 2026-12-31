<p align="center">
  <img src="docs/assets/icon.png" width="112" height="112" alt="PC Health Tool 图标">
</p>

<h1 align="center">PC Health Tool</h1>

<p align="center"><b>找出 Windows 电脑的问题，并安全地修复。</b></p>

<p align="center"><a href="README.md">English</a> · <b>简体中文</b></p>

<p align="center">
  <a href="https://github.com/jaylimm/pc-health-tool/releases/latest"><img src="https://img.shields.io/github/v/release/jaylimm/pc-health-tool?style=flat&label=release&color=2F6B4F" alt="最新版本"></a>
  <a href="https://github.com/jaylimm/pc-health-tool/actions/workflows/release.yml"><img src="https://github.com/jaylimm/pc-health-tool/actions/workflows/release.yml/badge.svg?branch=main" alt="构建状态"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-2F6B4F?style=flat" alt="Windows 10 和 11，x64">
  <img src="https://img.shields.io/badge/.NET-10-2F6B4F?style=flat" alt=".NET 10">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-2F6B4F?style=flat" alt="MIT 许可证"></a>
</p>

<p align="center">
  <a href="#安装">安装</a> · <a href="#功能">功能</a> · <a href="#安全与隐私">安全与隐私</a> · <a href="#使用指南">使用指南</a> · <a href="#开发">开发</a>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/assets/home-dark.png">
    <img src="docs/assets/home-light.png" width="860" alt="主页，包含“检查我的电脑”按钮、搜索框和主题（英文界面）">
  </picture>
</p>

PC Health Tool 可检查启动缓慢、以太网断线、驱动程序过旧、存储空间不足等常见问题。**扫描只读取信息。** 只有在你点击某项修复并确认后才会做出更改。无 AI，无需帐户，无遥测。

## 安装

**[下载 PcHealthTool.exe](https://github.com/jaylimm/pc-health-tool/releases/latest/download/PcHealthTool.exe)** · [所有版本](https://github.com/jaylimm/pc-health-tool/releases)

1. 运行该 exe。已内置 .NET，无需另外安装任何东西。
2. 可选：点击横幅中的 **安装**，将应用添加到开始菜单和桌面。仅为当前帐户安装，不需要管理员权限。之后可以删除下载的文件。
3. 在 **主页** 点击 **检查我的电脑**，或输入问题，例如“没有声音”。

> [!NOTE]
> 该 exe 没有代码签名，SmartScreen 可能会发出警告。点击 **更多信息 → 仍要运行** 即可。

部分修复需要管理员权限。需要时，点击侧边栏底部的 **以管理员身份重新启动**。

## 功能

| 页面 | 作用 |
|---|---|
| **主页** | 一键检查整台电脑。也可以用自己的话输入问题（中文或英文），直接转到应用或 Windows 中的对应页面。不知道输入什么？可以按主题浏览。 |
| **进程** | 实时显示每个应用的 CPU 和内存占用，以及整体 CPU、GPU 和内存使用率。可逐个结束任务，也可用 **安静模式** 一次结束多个。 |
| **启动与后台** | 列出启动应用、Microsoft Store 应用、计划任务和服务，并可将其禁用。 |
| **网络** | 诊断以太网和 Wi-Fi，测试连接质量，并在后台记录以太网断线。 |
| **驱动程序** | 标出有问题的设备和过旧的驱动程序，并向 Windows 更新查询新版本。 |
| **健康检查** | 检查存储空间、磁盘健康、垃圾文件、崩溃记录、Windows 更新、启动时间和系统文件。可导出 HTML 报告。 |
| **更改记录** | 列出应用做过的每项更改，可撤销。 |
| **设置** | 主题（也可自己制作）、字体、文字大小，以及 English 或简体中文。 |

<details>
<summary><b>更多截图</b>：网络、驱动程序、健康检查、更改记录、设置（英文界面）</summary>

<br>

**网络**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/network-dark.png">
  <img src="docs/assets/network-light.png" width="760" alt="诊断前的网络页面">
</picture>

**驱动程序**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/drivers-dark.png">
  <img src="docs/assets/drivers-light.png" width="760" alt="扫描前的驱动程序页面">
</picture>

**健康检查**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/health-dark.png">
  <img src="docs/assets/health-light.png" width="760" alt="扫描前的健康检查页面">
</picture>

**更改记录**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/history-dark.png">
  <img src="docs/assets/history-light.png" width="760" alt="尚无更改的更改记录页面">
</picture>

**设置**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/settings-dark.png">
  <img src="docs/assets/settings-light.png" width="760" alt="显示主题库的设置页面">
</picture>

</details>

## 安全与隐私

- **由你决定。** 每项修复都会先说明风险并征求确认。每项更改都会记录下来，大多数可以撤销。
- **不动你的文件和驱动程序。** 应用从不安装驱动程序，也从不删除你的文件。它会引导你前往官方驱动程序来源和 Windows 存储感知。
- **安全标签。** 每个进程和启动项都标有 **安全**、**谨慎**、**避免** 或 **已锁定**，鼠标悬停可查看原因。关键的 Windows 进程、安全软件和 Microsoft 服务始终受保护。
- **数据留在你的电脑上。** 应用仅在以下情况联网：你运行的网络检查、你点击的 Windows 更新驱动程序检查，以及应用更新检查。

标签来自 [SafetyAdvisor.cs](src/PcHealthTool/Services/SafetyAdvisor.cs) 中的关键字规则，仅供参考。

<details>
<summary><b>各项操作的风险、撤销方式和管理员权限</b></summary>

<br>

| 操作 | 风险 | 撤销 | 管理员 |
|---|---|---|---|
| 结束任务 / 安静模式 | 低：该应用中未保存的内容会丢失 | 重新打开应用 | 仅结束其他用户的进程时需要 |
| 禁用启动应用或启动文件夹项目 | 低 | 可以 | 仅“所有用户”项目需要 |
| 禁用 Microsoft Store 应用自启动 | 低 | 可以 | 否 |
| 禁用计划任务 | 低–中 | 可以 | 有时需要 |
| 将服务设为手动 | 中。Microsoft 服务不可更改。 | 可以 | 是 |
| 关闭网络适配器节能 / 节能以太网 | 低：网络会断开约 5 秒 | 可以 | 是 |
| 重新启用适配器、续订 IP、刷新 DNS | 低 | — | 大多需要 |

</details>

<details>
<summary><b>数据保存位置</b></summary>

<br>

所有数据都保存在 `%LOCALAPPDATA%\PcHealthTool\`。HTML 报告保存在“文档”文件夹中。

| 文件 | 内容 |
|---|---|
| `settings.json` | 偏好设置 |
| `actions.json` | 更改记录 |
| `ethernet-log.csv` | 以太网断线记录 |
| `error.log` | 意外错误 |

</details>

## 使用指南

<details>
<summary><b>解决以太网反复断线</b></summary>

<br>

1. 打开 **网络**，点击 **运行网络诊断**，然后应用它找到的节能相关修复。
2. 从笔记本电脑厂商或芯片厂商（Realtek、Intel）处更新以太网驱动程序。
3. 打开 **在后台记录以太网断线**。每条记录都包含时间、电脑是否刚从睡眠中唤醒，以及是否在使用电池。
4. 发生断线时，运行 **连接质量测试**：

| 丢包位置 | 问题所在 |
|---|---|
| 到路由器 | 本地：网线、网口、适配器或驱动程序 |
| 仅到互联网 | 路由器、调制解调器或网络服务商 |

</details>

<details>
<summary><b>更新或卸载应用</b></summary>

<br>

自动检查默认关闭。打开 **设置 → 应用 → 自动检查更新** 后，每次打开应用时以及运行期间每 6 小时会向 GitHub 查询新版本；也可以点击 **立即检查** 手动检查一次。不会发送任何关于你电脑的信息。

有新版本时，点击横幅中的 **下载并更新**。应用会替换自身并重新打开，保留你的设置和记录。也可以运行新版本的 exe，然后点击 **更新已安装的应用**。

要卸载，请打开 Windows **设置 → 应用**，然后移除 PC Health Tool。

</details>

<details>
<summary><b>键盘快捷键和命令行参数</b></summary>

<br>

| 快捷键 | 作用 |
|---|---|
| `Ctrl+1` … `Ctrl+8` | 切换页面 |
| `Ctrl+,` | 设置 |
| `Ctrl+F` | 搜索 |
| `F5` / `Ctrl+R` | 刷新或运行扫描 |
| `Ctrl +` / `Ctrl −` / `Ctrl+0` | 文字大小 |

| 参数 | 作用 |
|---|---|
| `--tray` | 启动后隐藏在系统托盘 |
| `--uninstall` | 卸载应用 |

</details>

## 开发

C# / WPF 应用。需要 Windows 和 [.NET 10 SDK](https://dotnet.microsoft.com/download)。

```powershell
git clone https://github.com/jaylimm/pc-health-tool.git
cd pc-health-tool
dotnet build
dotnet test
dotnet run --project src\PcHealthTool
```

<details>
<summary><b>项目结构</b></summary>

<br>

```text
src/PcHealthTool/
  Localization/  界面翻译（zh-CN.*.json，以英文原文为键）
  Services/      扫描、操作、设置、主题
  Views/         每个侧边栏项目对应一个 WPF 页面
  Models/        检查结果和修复定义
tests/PcHealthTool.Tests/   单元测试
```

</details>

<details>
<summary><b>生成单文件 exe</b></summary>

<br>

```powershell
dotnet publish src\PcHealthTool\PcHealthTool.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```

</details>

<details>
<summary><b>为主页搜索添加新词或新问题</b></summary>

<br>

搜索不使用 AI，可离线工作。它将用户输入的内容与 [ProblemCatalog.cs](src/PcHealthTool/Services/ProblemCatalog.cs) 中的关键词匹配，并允许小的拼写错误。如果搜索结果不对，请将缺少的词加入 `Strong`（直接说明问题）或 `Weak`（相关词），中英文均可，然后将该搜索添加到 `ProblemSearchTests.cs`。

</details>

<details>
<summary><b>添加或修正翻译</b></summary>

<br>

编辑对应的 `Localization\zh-CN.*.json` 文件。在代码中，用 `L.T("…")` 包裹可见文本；包含变量时使用 `L.F("… {0}", value)`。XAML 中的文本会自动翻译。如果有可见文本缺少翻译，`dotnet test` 会失败。

</details>

<details>
<summary><b>发布新版本</b></summary>

<br>

提高 [PcHealthTool.csproj](src/PcHealthTool/PcHealthTool.csproj) 中的 `<Version>`（例如 `0.7.0` → `0.8.0`）并推送到 `main`。GitHub Actions（[release.yml](.github/workflows/release.yml)）会构建、测试、生成 `PcHealthTool.exe`，并根据提交记录创建 `v0.8.0` 版本。没有修改版本号的推送只会构建和测试。

</details>

## 许可证

[MIT](LICENSE)。你可以使用、修改和分享本应用，但需保留版权声明。本应用不提供任何担保。
