# PC Health Tool

**English** | [简体中文](README.zh-CN.md)

A Windows 10/11 desktop app (C# / WPF, .NET 10) for diagnosing common PC problems and fixing them safely.

**Report-first, no AI, no telemetry.** Scans are read-only. Nothing changes until you click a fix and confirm it, every change is logged, and most can be undone. The only network traffic is the pings and connectivity checks you run, plus the update check if you turn it on.

## Features

| Page | What it does |
|---|---|
| **Processes** | Live CPU and memory per app, with overall CPU, GPU and RAM use. End tasks one at a time, or several at once with **Quiet mode**. |
| **Startup & background** | Lists startup apps, Startup-folder items, Store apps (e.g. Copilot), scheduled tasks and services, and lets you disable them. |
| **Network** | Diagnoses Ethernet and Wi-Fi problems, including power-saving settings that cause random disconnects. Includes a connection quality test and a background Ethernet drop logger. |
| **Drivers** | Flags problem devices and outdated drivers, and checks Windows Update for driver updates. |
| **Health check** | Storage, disk health, junk file sizes, crashes, Windows Update, boot time and system file checks. Exports an HTML report. |
| **Change history** | Every change the app has made, with undo. |

Every process and startup item has a safety label (**Safe**, **Caution**, **Avoid**, **Locked**). Hover over a label to see the reason. Labels come from keyword rules in [SafetyAdvisor.cs](src/PcHealthTool/Services/SafetyAdvisor.cs), so treat them as guidance. Critical Windows processes, security software and Microsoft services are always protected.

Themes, fonts, text size and language (English or Simplified Chinese, with a choice of Chinese fonts) can be changed in **Settings**.

## Getting started

**[Download PcHealthTool.exe](https://github.com/jaylimm/pc-health-tool/releases/latest/download/PcHealthTool.exe)** (Windows 10/11 x64), or see all [releases](https://github.com/jaylimm/pc-health-tool/releases).

1. Run `PcHealthTool.exe`. .NET is bundled, so nothing else needs to be installed.
2. Click **Install** in the banner. This adds the app to the Start menu, the desktop and **Settings → Apps** for your account only, and doesn't need admin rights. You can then delete the downloaded exe.
3. For admin-only actions (services, adapter settings, `DISM`/`sfc`), click **Restart as administrator** at the bottom of the sidebar.

> The exe isn't code-signed, so SmartScreen may warn you. Click **More info → Run anyway**.

**Updates.** Turn on **Settings → App → Check for updates automatically** and the app asks GitHub once a day for the latest release (nothing about your PC is sent). When a newer version is out, a banner offers **Download & update**: the app downloads it, closes, replaces itself and reopens, keeping your settings and history. It's off by default; **Check now** checks once. You can also run a newer exe and click **Update installed app**.

Command-line options: `--tray` starts the app hidden in the tray, and `--uninstall` removes it.

### Keyboard shortcuts

| Shortcut | Action |
|---|---|
| `Ctrl+1` … `Ctrl+7` | Switch page |
| `Ctrl+,` | Settings |
| `Ctrl+F` | Search |
| `F5` / `Ctrl+R` | Refresh or run the scan |
| `Ctrl +` / `Ctrl −` / `Ctrl+0` | Text size |

## Actions and risk

| Action | Risk | Undo | Admin |
|---|---|---|---|
| End task / Quiet mode | Low: unsaved work in that app is lost | Reopen the app | Only for other users' processes |
| Disable startup app or Startup-folder item | Low | Yes | Only for "All users" items |
| Disable Store app startup | Low | Yes | No |
| Disable scheduled task | Low–Medium | Yes | Sometimes |
| Set service to Manual | Medium. Microsoft services are blocked. | Yes | Yes |
| Disable adapter power saving / Energy Efficient Ethernet | Low: the network drops for about 5 s | Yes | Yes |
| Re-enable adapter, renew IP, flush DNS | Low | — | Mostly |

The app never installs drivers or deletes files. It points you to official driver sources and to Windows Storage Sense.

## Troubleshooting Ethernet drops

1. **Network → Run network diagnosis**, then apply the power-saving fixes it finds.
2. Update the Ethernet driver from your laptop maker or chip vendor (Realtek, Intel).
3. Turn on **Log Ethernet drops in the background**. Each drop records the time, whether the PC had just woken from sleep, and whether it was on battery.
4. Run the **Connection quality test** when a drop happens. Packet loss to the router means a local problem (cable, port, adapter or driver). Loss only to the internet points to the router, modem or your provider.

## Data

All data is stored in `%LOCALAPPDATA%\PcHealthTool\`:

| File | Contents |
|---|---|
| `settings.json` | Preferences |
| `actions.json` | Change history |
| `ethernet-log.csv` | Logged Ethernet drops |
| `error.log` | Unexpected errors |

HTML reports are saved to your Documents folder.

## Build from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet build
dotnet test
dotnet publish src\PcHealthTool\PcHealthTool.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```

```
src/PcHealthTool/
  Localization/  UI translations (zh-CN.*.json, keyed by the English text)
  Services/      scanning, actions, settings, themes
  Views/         one WPF page per sidebar item
  Models/        findings and fix definitions
tests/PcHealthTool.Tests/   unit tests
```

To add or fix a translation, edit the matching `Localization\zh-CN.*.json` file. In code, wrap visible text in `L.T("…")`, or `L.F("… {0}", value)` when it includes values; text written in XAML is translated automatically. `dotnet test` fails if any visible text has no translation.

### Releasing

GitHub Actions ([release.yml](.github/workflows/release.yml)) builds and tests every push to `main`. To ship a new version, raise `<Version>` in [PcHealthTool.csproj](src/PcHealthTool/PcHealthTool.csproj) (for example `0.7.0` → `0.8.0`) and push. The workflow then publishes `PcHealthTool.exe` and creates the `v0.8.0` release with notes from the commits. Installed apps with update checks on offer it within a day. Pushes that don't change the version only build and test.
