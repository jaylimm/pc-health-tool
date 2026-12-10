using System.Diagnostics.Eventing.Reader;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;
using Microsoft.Win32;
using PcHealthTool.Models;

namespace PcHealthTool.Services;

public sealed record BootRecord(DateTime Time, double TotalSec, double MainPathSec, double PostBootSec);

public sealed record SlowBootItem(DateTime Time, string Kind, string Name, double TotalSec, double DelaySec);

public static class HealthScanner
{
    public static async Task<List<Finding>> ScanAsync(IProgress<string> progress)
    {
        var findings = new List<Finding>();
        progress.Report("Checking storage…");
        findings.AddRange(await Task.Run(StorageFindings));
        progress.Report("Checking disk health…");
        findings.AddRange(await Task.Run(DiskHealthFindings));
        progress.Report("Measuring junk / temp files (can take a minute)…");
        findings.AddRange(await Task.Run(JunkFindings));
        progress.Report("Reading crash and error history…");
        findings.AddRange(await Task.Run(CrashFindings));
        progress.Report("Checking Windows Update…");
        findings.AddRange(await Task.Run(UpdateFindings));
        progress.Report("Checking startup settings…");
        findings.AddRange(await Task.Run(FastStartupFindings));
        progress.Report("Done.");
        return findings;
    }

    // ---------- Storage ----------

    private static IEnumerable<Finding> StorageFindings()
    {
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
        {
            double freePct = drive.AvailableFreeSpace * 100.0 / drive.TotalSize;
            var text = $"{Gb(drive.AvailableFreeSpace)} free of {Gb(drive.TotalSize)} ({freePct:0}% free)";
            var severity = freePct < 10 ? Severity.Critical : freePct < 20 ? Severity.Warning : Severity.Ok;
            yield return new Finding
            {
                Category = "Storage", Severity = severity, Title = $"Drive {drive.Name.TrimEnd('\\')} — {text}",
                Detail = severity == Severity.Ok ? "" : "Windows slows down and updates can fail when the system drive is almost full (keep at least 15–20% free).",
                FixSteps = severity == Severity.Ok ? [] :
                [
                    "Settings → System → Storage → Temporary files → review and remove.",
                    "Turn on Storage Sense (Settings → System → Storage) to clean automatically.",
                    "Uninstall apps you don't use: Settings → Apps → Installed apps (sort by size).",
                    "Move large videos/photos to an external drive or cloud storage.",
                ],
                FixRisk = RiskLevel.Low,
            };
        }
    }

    private static IEnumerable<Finding> DiskHealthFindings()
    {
        var findings = new List<Finding>();
        try
        {
            foreach (var disk in Wmi.Query(Wmi.Storage, "SELECT FriendlyName, MediaType, HealthStatus, Size, ObjectId FROM MSFT_PhysicalDisk"))
            {
                using (disk)
                {
                    var name = Wmi.Str(disk, "FriendlyName");
                    var media = Wmi.Get<ushort?>(disk, "MediaType") switch { 3 => "HDD", 4 => "SSD", 5 => "SCM", _ => "Disk" };
                    var health = Wmi.Get<ushort?>(disk, "HealthStatus");
                    var detail = new StringBuilder($"{media}, {Gb(Wmi.Get<ulong?>(disk, "Size") ?? 0)}.");
                    var reliability = ReadReliability(disk);
                    if (reliability is not null) detail.Append(' ').Append(reliability);
                    else if (!AdminHelper.IsAdmin) detail.Append(" Wear/temperature details need administrator.");

                    findings.Add(health switch
                    {
                        0 => new Finding { Category = "Disk health", Severity = Severity.Ok, Title = $"{name}: Healthy", Detail = detail.ToString() },
                        1 => new Finding { Category = "Disk health", Severity = Severity.Warning, Title = $"{name}: Warning", Detail = detail.ToString(), FixSteps = ["Back up important files now.", "Check the manufacturer's tool (e.g. Samsung Magician, Crucial Storage Executive, WD Dashboard).", "Plan to replace the drive."], FixRisk = RiskLevel.None },
                        2 => new Finding { Category = "Disk health", Severity = Severity.Critical, Title = $"{name}: UNHEALTHY", Detail = detail.ToString(), FixSteps = ["Back up your files immediately.", "Replace the drive — it may fail soon."], FixRisk = RiskLevel.None },
                        _ => new Finding { Category = "Disk health", Severity = Severity.Info, Title = $"{name}: health unknown", Detail = detail.ToString() },
                    });
                }
            }
        }
        catch (Exception ex)
        {
            findings.Add(new Finding { Category = "Disk health", Severity = Severity.Info, Title = "Couldn't read disk health", Detail = ex.Message });
        }
        return findings;
    }

    private static string? ReadReliability(System.Management.ManagementObject disk)
    {
        if (!AdminHelper.IsAdmin) return null;
        try
        {
            var counters = disk.GetRelated("MSFT_StorageReliabilityCounter").Cast<System.Management.ManagementObject>().FirstOrDefault();
            if (counters is null) return null;
            using (counters)
            {
                var parts = new List<string>();
                if (Wmi.Get<byte?>(counters, "Wear") is { } wear) parts.Add($"Wear: {wear}%");
                if (Wmi.Get<ushort?>(counters, "Temperature") is { } temp and > 0) parts.Add($"Temperature: {temp}°C");
                if (Wmi.Get<uint?>(counters, "PowerOnHours") is { } hours) parts.Add($"Powered on: {hours:N0} h");
                if (Wmi.Get<ulong?>(counters, "ReadErrorsUncorrected") is { } errors and > 0) parts.Add($"Uncorrected read errors: {errors}");
                return parts.Count == 0 ? null : string.Join(" · ", parts) + ".";
            }
        }
        catch
        {
            return null;
        }
    }

    // ---------- Junk / temp (measure only) ----------

    public static List<(string Name, string Path, long Bytes)> MeasureJunk()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var locations = new (string Name, string Path)[]
        {
            ("Your temp files", Path.GetTempPath()),
            ("Windows temp files", Path.Combine(win, "Temp")),
            ("Windows Update download cache", Path.Combine(win, "SoftwareDistribution", "Download")),
            ("App crash dumps", Path.Combine(local, "CrashDumps")),
            ("Windows crash dumps", Path.Combine(win, "Minidump")),
            ("Windows error reports", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft", "Windows", "WER")),
            ("Edge cache", Path.Combine(local, "Microsoft", "Edge", "User Data", "Default", "Cache")),
            ("Chrome cache", Path.Combine(local, "Google", "Chrome", "User Data", "Default", "Cache")),
            ("Thumbnail cache", Path.Combine(local, "Microsoft", "Windows", "Explorer")),
        };
        var results = locations.Select(l => (l.Name, l.Path, Bytes: FolderSize(l.Path))).Where(r => r.Bytes > 0).ToList();
        var recycle = RecycleBinSize();
        if (recycle > 0) results.Add(("Recycle Bin", "Recycle Bin", recycle));
        var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        var oldInstallers = OldInstallersSize(downloads);
        if (oldInstallers > 0) results.Add(("Old installers in Downloads (>30 days)", downloads, oldInstallers));
        return results.OrderByDescending(r => r.Bytes).ToList();
    }

    private static IEnumerable<Finding> JunkFindings()
    {
        var junk = MeasureJunk();
        long total = junk.Sum(j => j.Bytes);
        var severity = total > 20L * 1024 * 1024 * 1024 ? Severity.Warning : Severity.Info;
        yield return new Finding
        {
            Category = "Junk files", Severity = severity, Title = $"{Gb(total)} of temporary / cache files",
            Detail = string.Join(Environment.NewLine, junk.Select(j => $"• {j.Name}: {Gb(j.Bytes)}")) +
                     Environment.NewLine + "Nothing was deleted. Caches refill over time; cleaning frees space but rarely makes a PC faster.",
            FixSteps =
            [
                "Settings → System → Storage → Temporary files → tick what you want → Remove files (safest built-in way).",
                "Or run Disk Cleanup (cleanmgr) → \"Clean up system files\" for Windows Update leftovers.",
                "Empty the Recycle Bin after checking nothing important is inside.",
                "Review old installers in Downloads by hand.",
            ],
            FixRisk = RiskLevel.Low,
        };
    }

    private static long FolderSize(string path)
    {
        if (!Directory.Exists(path)) return 0;
        long total = 0;
        try
        {
            var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
            foreach (var file in new DirectoryInfo(path).EnumerateFiles("*", options))
            {
                try { total += file.Length; } catch { /* vanished */ }
            }
        }
        catch { /* inaccessible */ }
        return total;
    }

    private static long OldInstallersSize(string downloads)
    {
        if (!Directory.Exists(downloads)) return 0;
        var cutoff = DateTime.Now.AddDays(-30);
        try
        {
            return new DirectoryInfo(downloads).EnumerateFiles("*", new EnumerationOptions { IgnoreInaccessible = true })
                .Where(f => (f.Extension.Equals(".exe", StringComparison.OrdinalIgnoreCase) || f.Extension.Equals(".msi", StringComparison.OrdinalIgnoreCase)) && f.LastWriteTime < cutoff)
                .Sum(f => f.Length);
        }
        catch
        {
            return 0;
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct ShQueryRbInfo
    {
        public int cbSize;
        public long i64Size;
        public long i64NumItems;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHQueryRecycleBin(string? rootPath, ref ShQueryRbInfo info);

    private static long RecycleBinSize()
    {
        var info = new ShQueryRbInfo { cbSize = Marshal.SizeOf<ShQueryRbInfo>() };
        return SHQueryRecycleBin(null, ref info) == 0 ? info.i64Size : 0;
    }

    // ---------- Crash & error history ----------

    private static IEnumerable<Finding> CrashFindings()
    {
        const string cat = "Crashes & errors";
        var findings = new List<Finding>();
        const int days = 30;

        var bsod = CountEvents("System", days, "Microsoft-Windows-WER-SystemErrorReporting", [1001]);
        var unexpected = CountEvents("System", days, "Microsoft-Windows-Kernel-Power", [41]);
        var diskErrors = CountEvents("System", days, null, [7, 51, 153], ["disk", "stornvme", "storahci", "iaStorAC", "iaStorVD"]);
        var appCrashes = TopAppCrashes(days);

        if (bsod > 0)
        {
            findings.Add(new Finding
            {
                Category = cat, Severity = Severity.Critical, Title = $"{bsod} blue screen crash(es) in the last {days} days",
                FixSteps = ["Open Reliability Monitor (Start → \"View reliability history\") to see the dates and the faulting driver.", "Update chipset, graphics, network and storage drivers (Drivers tab).", "Run the system file check below.", "If crashes continue, test memory with Windows Memory Diagnostic (mdsched)."],
                FixRisk = RiskLevel.Medium, FixNeedsAdmin = true,
            });
        }
        if (unexpected > 0)
        {
            findings.Add(new Finding
            {
                Category = cat, Severity = Severity.Warning, Title = $"{unexpected} unexpected shutdown(s) in the last {days} days",
                Detail = "The PC restarted without shutting down properly (crash, power loss, holding the power button, or battery drained).",
                FixSteps = ["If you didn't force it off, check Reliability Monitor for matching crashes.", "Check overheating: clean vents, use on a hard surface.", "Check the battery report: powercfg /batteryreport."],
            });
        }
        if (diskErrors > 0)
        {
            findings.Add(new Finding
            {
                Category = cat, Severity = Severity.Critical, Title = $"{diskErrors} disk/storage error(s) in the last {days} days",
                Detail = "Bad block, I/O or controller reset errors can mean a failing drive or loose connection.",
                FixSteps = ["Back up important files now.", "Check the Disk health finding above.", "Run: chkdsk C: /scan (read-only scan, admin)."],
                FixRisk = RiskLevel.Low, FixNeedsAdmin = true,
            });
        }
        if (appCrashes.Count > 0)
        {
            findings.Add(new Finding
            {
                Category = cat, Severity = appCrashes.Sum(a => a.count) > 10 ? Severity.Warning : Severity.Info,
                Title = $"{appCrashes.Sum(a => a.count)} app crash(es) in the last {days} days",
                Detail = string.Join(Environment.NewLine, appCrashes.Take(8).Select(a => $"• {a.app}: {a.count}×")),
                FixSteps = ["Update or reinstall the apps that crash most.", "If many different apps crash, run the system file check below and test memory (mdsched)."],
                FixRisk = RiskLevel.Low,
            });
        }
        if (findings.Count == 0)
            findings.Add(new Finding { Category = cat, Severity = Severity.Ok, Title = $"No crashes or disk errors in the last {days} days" });
        return findings;
    }

    private static int CountEvents(string log, int days, string? provider, int[] ids, string[]? providers = null)
    {
        var ms = (long)TimeSpan.FromDays(days).TotalMilliseconds;
        var idFilter = string.Join(" or ", ids.Select(i => $"EventID={i}"));
        var all = providers ?? (provider is null ? [] : [provider]);
        var providerFilter = all.Length == 0 ? "" : $"Provider[{string.Join(" or ", all.Select(p => $"@Name='{p}'"))}] and ";
        var xpath = $"*[System[{providerFilter}({idFilter}) and TimeCreated[timediff(@SystemTime) <= {ms}]]]";
        try
        {
            using var reader = new EventLogReader(new EventLogQuery(log, PathType.LogName, xpath));
            int count = 0;
            for (var e = reader.ReadEvent(); e is not null; e = reader.ReadEvent())
            {
                e.Dispose();
                count++;
            }
            return count;
        }
        catch
        {
            return 0;
        }
    }

    private static List<(string app, int count)> TopAppCrashes(int days)
    {
        var ms = (long)TimeSpan.FromDays(days).TotalMilliseconds;
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var xpath = $"*[System[Provider[@Name='Application Error' or @Name='Application Hang'] and (EventID=1000 or EventID=1002) and TimeCreated[timediff(@SystemTime) <= {ms}]]]";
            using var reader = new EventLogReader(new EventLogQuery("Application", PathType.LogName, xpath));
            for (var e = reader.ReadEvent(); e is not null; e = reader.ReadEvent())
            {
                using (e)
                {
                    var app = e.Properties.Count > 0 ? e.Properties[0].Value?.ToString() ?? "?" : "?";
                    counts[app] = counts.GetValueOrDefault(app) + 1;
                }
            }
        }
        catch { /* log unavailable */ }
        return counts.OrderByDescending(kv => kv.Value).Select(kv => (kv.Key, kv.Value)).ToList();
    }

    // ---------- Windows Update & system ----------

    private static IEnumerable<Finding> UpdateFindings()
    {
        const string cat = "Windows Update";
        var findings = new List<Finding>();
        if (IsRebootPending())
        {
            findings.Add(new Finding { Category = cat, Severity = Severity.Warning, Title = "A restart is pending to finish installing updates", Detail = "Pending updates can make Windows slow or unstable until you restart.", FixSteps = ["Save your work and restart (use Restart, not Shut down)."], FixRisk = RiskLevel.None });
        }

        DateTime? lastUpdate = null;
        try
        {
            foreach (var qfe in Wmi.Query(Wmi.Cimv2, "SELECT InstalledOn FROM Win32_QuickFixEngineering"))
            {
                using (qfe)
                {
                    if (DateTime.TryParse(Wmi.Str(qfe, "InstalledOn"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d) && (lastUpdate is null || d > lastUpdate))
                        lastUpdate = d;
                }
            }
        }
        catch { /* not available */ }

        if (lastUpdate is { } lu && lu < DateTime.Now.AddDays(-60))
        {
            findings.Add(new Finding { Category = cat, Severity = Severity.Warning, Title = $"Last Windows update installed {lu:yyyy-MM-dd}", Detail = "Windows hasn't installed an update in over 60 days. You may be missing security and driver fixes.", FixSteps = ["Settings → Windows Update → Check for updates.", "If updates fail repeatedly, run the system file check below."], FixRisk = RiskLevel.Low });
        }
        else if (lastUpdate is { } ok)
        {
            findings.Add(new Finding { Category = cat, Severity = Severity.Ok, Title = $"Windows updates are recent (last: {ok:yyyy-MM-dd})" });
        }
        return findings;
    }

    public static bool IsRebootPending()
    {
        using var lm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        if (lm.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired") is { } a) { a.Dispose(); return true; }
        if (lm.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending") is { } b) { b.Dispose(); return true; }
        return false;
    }

    private static IEnumerable<Finding> FastStartupFindings()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Power");
        if (key?.GetValue("HiberbootEnabled") is int enabled && enabled == 1)
        {
            yield return new Finding
            {
                Category = "Startup", Severity = Severity.Info, Title = "Fast Startup is on",
                Detail = "\"Shut down\" doesn't fully restart Windows — drivers and the system session are restored from disk. This can keep a misbehaving network driver or background app in a bad state, and makes uptime look longer than it is.",
                FixSteps = ["Use Restart (not Shut down) when troubleshooting.", "To turn it off: Control Panel → Power Options → Choose what the power buttons do → Change settings that are currently unavailable → untick \"Turn on fast startup\"."],
                FixRisk = RiskLevel.Low, FixNeedsAdmin = true,
            };
        }
    }

    // ---------- Boot time ----------

    public static (List<BootRecord> boots, List<SlowBootItem> slow, string? error) ReadBootReport(int maxBoots = 10)
    {
        var boots = new List<BootRecord>();
        var slow = new List<SlowBootItem>();
        try
        {
            var query = new EventLogQuery("Microsoft-Windows-Diagnostics-Performance/Operational", PathType.LogName,
                "*[System[(EventID=100 or EventID=101 or EventID=102 or EventID=103 or EventID=109)]]") { ReverseDirection = true };
            using var reader = new EventLogReader(query);
            for (var e = reader.ReadEvent(); e is not null && boots.Count < maxBoots; e = reader.ReadEvent())
            {
                using (e)
                {
                    var data = EventData(e);
                    var time = e.TimeCreated ?? DateTime.MinValue;
                    if (e.Id == 100)
                    {
                        boots.Add(new BootRecord(time, Ms(data, "BootTime"), Ms(data, "MainPathBootTime"), Ms(data, "BootPostBootTime")));
                    }
                    else if (slow.Count < 50)
                    {
                        var kind = e.Id switch { 101 => "App", 102 => "Driver", 103 => "Service", _ => "Device" };
                        var name = data.GetValueOrDefault("FriendlyName") is { Length: > 0 } f ? f : data.GetValueOrDefault("Name") ?? "?";
                        slow.Add(new SlowBootItem(time, kind, name, Ms(data, "TotalTime"), Ms(data, "DegradationTime")));
                    }
                }
            }
            return (boots, slow, null);
        }
        catch (UnauthorizedAccessException)
        {
            return (boots, slow, "Boot timing is stored in a protected log. Click \"Restart as administrator\" to see it.");
        }
        catch (Exception ex)
        {
            return (boots, slow, ex.Message);
        }
    }

    private static Dictionary<string, string> EventData(EventRecord e)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var xml = XDocument.Parse(e.ToXml());
            foreach (var d in xml.Descendants().Where(x => x.Name.LocalName == "Data"))
            {
                var name = d.Attribute("Name")?.Value;
                if (name is not null) dict[name] = d.Value;
            }
        }
        catch { /* malformed event */ }
        return dict;
    }

    private static double Ms(Dictionary<string, string> data, string key) =>
        double.TryParse(data.GetValueOrDefault(key), out var ms) ? Math.Round(ms / 1000.0, 1) : 0;

    // ---------- System file checks (admin) ----------

    public static async Task<string> RunDismCheckAsync()
    {
        AdminHelper.RequireAdmin();
        var r = await CommandRunner.RunAsync("dism.exe", "/Online /Cleanup-Image /CheckHealth", timeout: TimeSpan.FromMinutes(10));
        return r.Combined;
    }

    public static async Task<string> RunSfcVerifyAsync()
    {
        AdminHelper.RequireAdmin();
        // sfc writes UTF-16 output when redirected.
        var r = await CommandRunner.RunAsync("sfc.exe", "/verifyonly", Encoding.Unicode, TimeSpan.FromMinutes(45));
        return r.Combined.Replace("\0", "");
    }

    public static string Gb(long bytes) => bytes >= 1L << 30 ? $"{bytes / (double)(1L << 30):0.0} GB" : $"{bytes / (double)(1L << 20):0} MB";
    public static string Gb(ulong bytes) => Gb((long)bytes);
}
