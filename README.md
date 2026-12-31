<p align="center">
  <img src="docs/assets/icon.png" width="112" height="112" alt="PC Health Tool icon">
</p>

<h1 align="center">PC Health Tool</h1>

<p align="center"><b>Find out what's wrong with your Windows PC, then fix it safely.</b></p>

<p align="center"><b>English</b> · <a href="README.zh-CN.md">简体中文</a></p>

<p align="center">
  <a href="https://github.com/jaylimm/pc-health-tool/releases/latest"><img src="https://img.shields.io/github/v/release/jaylimm/pc-health-tool?style=flat&label=release&color=2F6B4F" alt="Latest release"></a>
  <a href="https://github.com/jaylimm/pc-health-tool/actions/workflows/release.yml"><img src="https://github.com/jaylimm/pc-health-tool/actions/workflows/release.yml/badge.svg?branch=main" alt="Build status"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-2F6B4F?style=flat" alt="Windows 10 and 11, x64">
  <img src="https://img.shields.io/badge/.NET-10-2F6B4F?style=flat" alt=".NET 10">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-2F6B4F?style=flat" alt="MIT license"></a>
</p>

<p align="center">
  <a href="#install">Install</a> · <a href="#features">Features</a> · <a href="#safety-and-privacy">Safety and Privacy</a> · <a href="#guides">Guides</a> · <a href="#development">Development</a>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/assets/home-dark.png">
    <img src="docs/assets/home-light.png" width="860" alt="The Home page, with a Check my PC button, a search box and topics to browse">
  </picture>
</p>

PC Health Tool checks for slow startup, Ethernet drops, outdated drivers, low storage and other common problems. **Scans only read.** Nothing changes until you click a fix and confirm it. No AI, no account, no telemetry.

## Install

**[Download PcHealthTool.exe](https://github.com/jaylimm/pc-health-tool/releases/latest/download/PcHealthTool.exe)** · [All releases](https://github.com/jaylimm/pc-health-tool/releases)

1. Run the exe. .NET is bundled, so there is nothing else to install.
2. Optional: click **Install** in the banner to add the app to the Start menu and desktop. It installs for your account only and needs no admin rights. You can then delete the download.
3. On **Home**, click **Check my PC**, or type a problem such as "no sound".

> [!NOTE]
> The exe isn't code-signed, so SmartScreen may warn you. Click **More info → Run anyway**.

Some fixes need admin rights. Click **Restart as administrator** at the bottom of the sidebar when you need them.

## Features

| Page | What it does |
|---|---|
| **Home** | Checks the whole PC with one button. Or type a problem in your own words, in English or Chinese, and go to the right page in the app or in Windows. Not sure what to type? Browse by topic. |
| **Processes** | Shows live CPU and memory per app, plus total CPU, GPU and RAM. End one task, or several at once with **Quiet mode**. |
| **Startup & Background** | Lists startup apps, Store apps, scheduled tasks and services, and lets you disable them. |
| **Network** | Diagnoses Ethernet and Wi-Fi, tests connection quality and logs Ethernet drops in the background. |
| **Drivers** | Flags problem devices and old drivers, and asks Windows Update for newer ones. |
| **Health Check** | Checks storage, disk health, junk files, crashes, Windows Update, boot time and system files. Exports an HTML report. |
| **Change History** | Lists every change the app has made, with undo. |
| **Settings** | Themes (or make your own), fonts, text size, and English or Simplified Chinese. |

<details>
<summary><b>More screenshots</b>: Network, Drivers, Health Check, Change History, Settings</summary>

<br>

**Network**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/network-dark.png">
  <img src="docs/assets/network-light.png" width="760" alt="The Network page before a diagnosis">
</picture>

**Drivers**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/drivers-dark.png">
  <img src="docs/assets/drivers-light.png" width="760" alt="The Drivers page before a scan">
</picture>

**Health Check**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/health-dark.png">
  <img src="docs/assets/health-light.png" width="760" alt="The Health Check page before a scan">
</picture>

**Change History**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/history-dark.png">
  <img src="docs/assets/history-light.png" width="760" alt="The Change History page with no changes yet">
</picture>

**Settings**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/settings-dark.png">
  <img src="docs/assets/settings-light.png" width="760" alt="The Settings page showing the theme gallery">
</picture>

</details>

## Safety and Privacy

- **You decide.** Every fix shows its risk and asks first. Every change is logged, and most can be undone.
- **Hands off your files and drivers.** The app never installs drivers or deletes your files. It points you to official driver sources and Windows Storage Sense.
- **Safety labels.** Each process and startup item is marked **Safe**, **Caution**, **Avoid** or **Locked**. Hover over a label to see why. Critical Windows processes, security software and Microsoft services are always protected.
- **Your data stays on your PC.** The app only goes online for the network checks you run, the Windows Update driver check you click, and update checks.

Labels come from keyword rules in [SafetyAdvisor.cs](src/PcHealthTool/Services/SafetyAdvisor.cs), so treat them as guidance.

<details>
<summary><b>Risk, undo and admin rights for each action</b></summary>

<br>

| Action | Risk | Undo | Admin |
|---|---|---|---|
| End task / Quiet mode | Low: unsaved work in that app is lost | Reopen the app | Only for other users' processes |
| Disable startup app or Startup-folder item | Low | Yes | Only for "All users" items |
| Disable Store app startup | Low | Yes | No |
| Disable scheduled task | Low–Medium | Yes | Sometimes |
| Set service to Manual | Medium. Microsoft services are blocked. | Yes | Yes |
| Disable adapter power saving / Energy Efficient Ethernet | Low: the network drops for about 5 s | Yes | Yes |
| Re-enable adapter, renew IP, flush DNS | Low | — | Mostly |

</details>

<details>
<summary><b>Where your data is stored</b></summary>

<br>

Everything is in `%LOCALAPPDATA%\PcHealthTool\`. HTML reports go to your Documents folder.

| File | Contents |
|---|---|
| `settings.json` | Preferences |
| `actions.json` | Change history |
| `ethernet-log.csv` | Logged Ethernet drops |
| `error.log` | Unexpected errors |

</details>

## Guides

<details>
<summary><b>Fix Ethernet that keeps dropping</b></summary>

<br>

1. Open **Network**, click **Run network diagnosis**, then apply the power-saving fixes it finds.
2. Update the Ethernet driver from your laptop maker or chip vendor (Realtek, Intel).
3. Turn on **Log Ethernet drops in the background**. Each entry records the time, whether the PC had just woken from sleep, and whether it was on battery.
4. When a drop happens, run the **Connection quality test**:

| Packet loss | Where the problem is |
|---|---|
| To the router | Your side: cable, port, adapter or driver |
| Only to the internet | Router, modem or internet provider |

</details>

<details>
<summary><b>Update or uninstall the app</b></summary>

<br>

Automatic checks are off by default. Turn on **Settings → App → Check for updates automatically** to ask GitHub for a new release each time the app opens and every 6 hours while it runs, or click **Check now** to check once. Nothing about your PC is sent.

When a new version is out, click **Download & update** in the banner. The app replaces itself and reopens, keeping your settings and history. You can also run a newer exe and click **Update installed app**.

To uninstall, open Windows **Settings → Apps** and remove PC Health Tool.

</details>

<details>
<summary><b>Keyboard shortcuts and command-line options</b></summary>

<br>

| Shortcut | Action |
|---|---|
| `Ctrl+1` … `Ctrl+8` | Switch page |
| `Ctrl+,` | Settings |
| `Ctrl+F` | Search |
| `F5` / `Ctrl+R` | Refresh or run the scan |
| `Ctrl +` / `Ctrl −` / `Ctrl+0` | Text size |

| Option | Effect |
|---|---|
| `--tray` | Start hidden in the system tray |
| `--uninstall` | Remove the app |

</details>

## Development

A C# / WPF app. You need Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/jaylimm/pc-health-tool.git
cd pc-health-tool
dotnet build
dotnet test
dotnet run --project src\PcHealthTool
```

<details>
<summary><b>Project layout</b></summary>

<br>

```text
src/PcHealthTool/
  Localization/  UI translations (zh-CN.*.json, keyed by the English text)
  Services/      scanning, actions, settings, themes
  Views/         one WPF page per sidebar item
  Models/        findings and fix definitions
tests/PcHealthTool.Tests/   unit tests
```

</details>

<details>
<summary><b>Build the single-file exe</b></summary>

<br>

```powershell
dotnet publish src\PcHealthTool\PcHealthTool.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```

</details>

<details>
<summary><b>Teach the Home search a new word or problem</b></summary>

<br>

The search uses no AI and works offline. It matches what people type against the keywords in [ProblemCatalog.cs](src/PcHealthTool/Services/ProblemCatalog.cs), and allows for small typos. If a search finds the wrong thing, add the missing word to `Strong` (names the problem) or `Weak` (related), in English or Chinese. Then add the search to `ProblemSearchTests.cs`.

</details>

<details>
<summary><b>Add or fix a translation</b></summary>

<br>

Edit the matching `Localization\zh-CN.*.json` file. In code, wrap visible text in `L.T("…")`, or `L.F("… {0}", value)` when it includes values. Text written in XAML is translated automatically. `dotnet test` fails if any visible text has no translation.

</details>

<details>
<summary><b>Release a new version</b></summary>

<br>

Raise `<Version>` in [PcHealthTool.csproj](src/PcHealthTool/PcHealthTool.csproj) (for example `0.7.0` → `0.8.0`) and push to `main`. GitHub Actions ([release.yml](.github/workflows/release.yml)) builds, tests, publishes `PcHealthTool.exe` and creates the `v0.8.0` release with notes from the commits. Pushes that don't change the version only build and test.

</details>

## License

[MIT](LICENSE). You can use, change and share this app, as long as you keep the copyright notice. It comes with no warranty.
