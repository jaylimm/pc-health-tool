# PC Health Tool

A Windows desktop app (C# / WPF, .NET 10) for checking your PC's health and fixing common problems safely:

- **Processes**: live CPU/RAM per app (overall CPU, GPU and memory use are always shown top right), one-click **End task**, and a **Quiet mode** list that ends several apps at once. Sort by CPU or memory (high to low or low to high), name or process count. Filter to apps you can end, protected Windows processes, your Quiet mode list, or apps using CPU right now, and by safety label.
- **Startup & background**: finds everything that launches apps on its own (startup apps, Startup folder, Store apps such as Copilot, scheduled tasks, services) and lets you disable them. It lists things *set to start automatically*, not running processes (those are on the Processes page). Windows' own scheduled tasks and services are hidden unless you tick **Include Microsoft / Windows**, and they're Locked. Disabling a service sets it to Manual, so apps can still start it when they need it. Filter by type (each type shows its item count), status (enabled/disabled) and safety, and sort by name, status or publisher.
- **Network**: diagnoses Ethernet/Wi-Fi problems, including Ethernet power-saving settings that cause random disconnects. Also has a connection quality test and a background **Ethernet drop logger**.
- **Drivers**: flags problem devices and old drivers, and asks Windows Update for driver updates. Filter installed drivers by flagged/important/all and by category (sound, display, network, peripherals and more), search them, and sort by date, name, category or provider.
- **Health check**: storage, disk health, junk file sizes, crashes, Windows Update status, boot time, system file checks, and an HTML report export.
- **Change history**: search past changes and filter by whether they can be undone.

Findings on the Network, Drivers and Health check pages can be filtered by severity (Critical, Warning, Info, OK). Use the sidebar on the left to switch pages.

**Safety labels.** Every process and startup item shows a badge; hover over it to see why:

| Badge | Meaning | Examples |
|---|---|---|
| **Safe** | Fine to end or disable; you only lose unsaved work or automatic launch. | Chrome, Spotify, OneDrive, Teams |
| **Caution** | May break a feature until you restart or re-enable it. | VPN clients, audio/touchpad/graphics helpers, updaters, Windows components, third-party services |
| **Avoid** | Security software or a Windows maintenance component; leave it alone. | Antivirus, device management, Windows scheduled tasks |
| **Locked** | Protected; the app won't change it. | Critical Windows processes, Microsoft services, policy-controlled items |

The labels come from simple keyword rules ([SafetyAdvisor.cs](src/PcHealthTool/Services/SafetyAdvisor.cs)), so treat them as guidance. The confirmation dialog repeats the label and reason, and asks with a stronger warning for Caution and Avoid items.

**App icons.** Processes and startup items show each app's own icon, read at runtime from the `.exe` on the PC running the tool. Nothing is bundled, so it works the same on any PC. For Startup-folder shortcuts the tool follows the `.lnk` to its target and uses the shortcut's own icon file when it has one (Ollama uses `app.ico`). A placeholder icon appears when there's no file to read: Store apps, and system or other users' processes whose path Windows hides from a non-admin app.

**Drivers by category.** Installed drivers can be filtered by category (Sound & audio, Display & graphics, Network, Bluetooth, Input & peripherals, USB & ports, Storage, Camera, Printers, Battery, Security & sign-in, System & chipset, Software components). The categories come from Windows' device class ([DriverCategories.cs](src/PcHealthTool/Services/DriverCategories.cs)).

**Hover help.** Every button, filter and switch explains what it does when you hover over it, including buttons that are currently disabled. Tips are dark text on a white box in every theme. You can turn this off in Settings.

## Settings and shortcuts

**Settings** (last item in the sidebar) has:

- **Theme**: 27 built-in themes in four groups, light and dark: Calm & natural (Matcha & Washi is the default), Office, Programmer classics (Solarized, GitHub, Catppuccin, Dracula, Nord, Tokyo Night…) and Accessibility (high contrast). Filter the gallery by group or by Light/Dark. Colours change instantly.
- **Create my own theme**: starts from the current theme's colours. Change six base colours (sidebar, page background, cards, text, secondary text, accent) with a colour picker or hex codes; the app previews live and works out the in-between shades and whether the theme is light or dark. Saved themes appear under **My themes**, where you can edit or delete them.
- **Font**: Segoe UI (default) or another readable font installed on the PC (Segoe UI Variable, Aptos, Calibri, Arial, Verdana, Tahoma, Trebuchet MS, Bahnschrift, Corbel, Candara, Georgia, Sitka Text, Microsoft YaHei UI).
- **Text size**: 90–140%, which scales the whole window. Text stays sharp at every size, and the app is per-monitor DPI aware, so it isn't blurry on high-DPI laptop screens.
- **Follow Windows light or dark mode**: switches between Matcha & Washi and Matcha Night automatically.
- **Show help when hovering**: turns the explanations on or off.
- **App**: install PC Health Tool as an app, add or remove the desktop shortcut, or uninstall (see [Run it](#run-it)).

| Shortcut | Action |
|---|---|
| `Ctrl+1` … `Ctrl+7` | Go to a page in sidebar order |
| `Ctrl+,` | Open Settings |
| `Ctrl+F` | Search on the current page |
| `F5` or `Ctrl+R` | Refresh or run the scan on the current page (on laptops F5 may need the Fn key) |
| `Ctrl +` / `Ctrl −` / `Ctrl+0` | Bigger / smaller / reset text size |

Each shortcut shows a short message at the bottom of the window, also when there's nothing to do (for example `Ctrl+F` on a page without a search box).

Unexpected errors are written to `%LOCALAPPDATA%\PcHealthTool\error.log`.

**Report-first, no AI, no telemetry.** Scans only read. Nothing changes until you click a fix and confirm it. Every change is logged in **Change history**, and most can be undone there. The app makes no network calls except pings and the connectivity checks you run.

## Run it

Copy `publish\PcHealthTool.exe` to any Windows 10/11 x64 PC and double-click it. .NET is bundled in the file.

**Install it as an app (recommended).** The first time, a banner offers **Install** (or use **Settings → App → Install as an app**). This copies the exe to `%LOCALAPPDATA%\Programs\PC Health Tool`, adds it to the Start menu and the desktop, and lists it in Windows **Settings → Apps** so it can be uninstalled like any app. It installs for your account only and doesn't need administrator rights. Afterwards you can delete the downloaded exe. To update, run a newer `PcHealthTool.exe` and click **Update installed app** in Settings. Uninstalling asks whether to keep your settings and logs.

Opening the app again while it's already running (for example from the tray) brings the existing window to the front. On small screens it opens maximized, and it remembers its size.

- Windows SmartScreen may warn because the file isn't code-signed. Click **More info → Run anyway**.
- It starts as a normal user. Click **Restart as administrator** (bottom of the sidebar) for actions that need admin: services, adapter settings, renewing the IP address, boot report, disk wear, `DISM`/`sfc` checks.
- Command-line options: `--tray` starts it hidden in the system tray ("Start with Windows" uses this); `--uninstall` removes the installed app.

## What each action does, and its risk

| Action | Risk | Undo | Admin |
|---|---|---|---|
| End task / Quiet mode | Low (unsaved work in that app is lost) | Reopen the app | No* |
| Disable startup app / Startup folder item | Low (same mechanism as Task Manager) | Yes | Only for "All users" items |
| Disable Store app startup (e.g. Copilot) | Low | Yes | No |
| Disable scheduled task | Low–Medium (an updater may stop updating) | Yes | Sometimes |
| Set service to Manual | Medium (VPN, antivirus or hardware tools may misbehave). Microsoft services are blocked. | Yes | Yes |
| Stop Windows turning off the network adapter | Low | Yes | Yes |
| Turn off Energy Efficient / Green Ethernet | Low (Ethernet drops for ~5 s while the adapter resets) | Yes | Yes |
| Re-enable adapter, Renew IP | Low (brief disconnect) | — | Yes |
| Flush DNS | Low | — | No |

\* Ending other users' or system processes needs admin. Critical Windows and security processes (`csrss`, `lsass`, `svchost`, Defender, …) are always protected.

Drivers are **never installed automatically**; the app shows where to get them safely. Junk files are **only measured, never deleted**; the app points you to Windows Storage Sense / Disk Cleanup.

## Troubleshooting Ethernet that keeps disconnecting

1. **Network → Run network diagnosis.** Apply the power-saving fixes it finds ("Allow the computer to turn off this device", Energy Efficient Ethernet, Green Ethernet, Gigabit Lite, …).
2. Update the Ethernet driver from your laptop maker or chip maker (Realtek/Intel). Avoid third-party "driver updater" apps.
3. Turn on **Log Ethernet drops in the background** (optionally **Start with Windows**). Leave it running for a few days. Each drop records the time, whether the PC had just woken from sleep, and whether it was on battery.
4. Run the **Connection quality test** when it happens. Packet loss to the router means a local problem (cable, port, adapter, driver). Loss only to the internet means the router/modem or your provider.

## Data stored

All data stays in `%LOCALAPPDATA%\PcHealthTool\`: `settings.json` (theme, your own themes, font, text size, window size, Quiet mode list…), `actions.json` (change history), `ethernet-log.csv`, and `error.log` if something goes wrong. HTML reports are saved to your Documents folder.

## Build from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet build
dotnet test
# Standalone single-file exe -> publish\PcHealthTool.exe
dotnet publish src\PcHealthTool\PcHealthTool.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```

## Project layout

```
src/PcHealthTool/
  Services/   scanning + actions (ProcessMonitor, StartupManager, NetworkDiagnostics, ConnectionQualityTester,
              EthernetDropLogger, DriverScanner, HealthScanner, ActionLog, ReportExporter)
  Views/      one WPF UserControl per tab + shared FindingsList
  Models/     Finding (severity, fix steps, risk, optional one-click action)
tests/PcHealthTool.Tests/   unit tests for the decision logic
```
