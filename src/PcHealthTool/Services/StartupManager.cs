using System.Diagnostics;
using Microsoft.Win32;
using PcHealthTool.Models;

namespace PcHealthTool.Services;

public enum StartupSource { Registry, StartupFolder, StoreApp, ScheduledTask, Service }

public sealed class StartupItem : ObservableObject
{
    private bool _enabled;
    private string _state = "";

    public required StartupSource Source { get; init; }
    public required string Name { get; init; }
    public string Command { get; init; } = "";
    public string Location { get; init; } = "";

    /// <summary>File to take the icon from (e.g. a shortcut's target). Empty = derive it from <see cref="Command"/>.</summary>
    public string IconPath { get; init; } = "";
    public string Scope { get; init; } = "";
    public string Publisher { get; init; } = "";
    public bool IsMicrosoft { get; init; }
    public bool NeedsAdmin { get; init; }
    public bool IsLocked { get; init; }

    // Data needed to change the item.
    public string Hive { get; init; } = "";
    public string ApprovedKey { get; init; } = "";
    public string ValueName { get; init; } = "";
    public string StoreKey { get; init; } = "";
    public string TaskPath { get; init; } = "";
    public string ServiceName { get; init; } = "";

    public bool Enabled { get => _enabled; set { if (Set(ref _enabled, value)) OnPropertyChanged(nameof(EnabledText)); } }
    public string State { get => _state; set { if (Set(ref _state, value)) OnPropertyChanged(nameof(EnabledText)); } }

    private System.Windows.Media.ImageSource? _icon;
    public System.Windows.Media.ImageSource? Icon { get => _icon; set => Set(ref _icon, value); }

    private SafetyInfo? _safety;
    public SafetyInfo Safety => _safety ??= SafetyAdvisor.ForStartupItem(this);

    public string EnabledText => Source == StartupSource.Service ? State : (Enabled ? L.T("Enabled") : L.T("Disabled")) + (string.IsNullOrEmpty(State) ? "" : $" ({State})");

    public string SourceText => Source switch
    {
        StartupSource.Registry => L.T("Startup app (registry)"),
        StartupSource.StartupFolder => L.T("Startup folder"),
        StartupSource.StoreApp => L.T("Store app startup"),
        StartupSource.ScheduledTask => L.T("Scheduled task"),
        _ => L.T("Service"),
    };
}

public static class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedRoot = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
    private const string StoreAppRoot = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData";

    private static readonly Dictionary<string, string> CompanyCache = new(StringComparer.OrdinalIgnoreCase);

    public static List<StartupItem> Scan(bool includeMicrosoft)
    {
        var items = new List<StartupItem>();
        Try(() => items.AddRange(ScanRegistry()));
        Try(() => items.AddRange(ScanStartupFolders()));
        Try(() => items.AddRange(ScanStoreApps()));
        Try(() => items.AddRange(ScanScheduledTasks(includeMicrosoft)));
        Try(() => items.AddRange(ScanServices(includeMicrosoft)));
        return items;
    }

    private static void Try(Action action)
    {
        try { action(); }
        catch (Exception ex) { Debug.WriteLine(ex); }
    }

    // ---------- Registry Run keys & Startup folders (same mechanism Task Manager uses) ----------

    private static IEnumerable<StartupItem> ScanRegistry()
    {
        var locations = new[]
        {
            (Hive: RegistryHive.CurrentUser, View: RegistryView.Registry64, Approved: "Run", Scope: "This user"),
            (Hive: RegistryHive.LocalMachine, View: RegistryView.Registry64, Approved: "Run", Scope: "All users"),
            (Hive: RegistryHive.LocalMachine, View: RegistryView.Registry32, Approved: "Run32", Scope: "All users (32-bit)"),
        };
        foreach (var loc in locations)
        {
            using var baseKey = RegistryKey.OpenBaseKey(loc.Hive, loc.View);
            using var run = baseKey.OpenSubKey(RunKey);
            if (run is null) continue;
            foreach (var valueName in run.GetValueNames())
            {
                if (string.IsNullOrEmpty(valueName)) continue;
                var command = run.GetValue(valueName)?.ToString() ?? "";
                var hive = loc.Hive == RegistryHive.CurrentUser ? "HKCU" : "HKLM";
                var company = CompanyOf(ExtractExePath(command));
                yield return new StartupItem
                {
                    Source = StartupSource.Registry,
                    Name = valueName,
                    Command = command,
                    Location = $@"{hive}\{RunKey}" + (loc.View == RegistryView.Registry32 ? " (32-bit)" : ""),
                    Scope = loc.Scope,
                    Publisher = company,
                    IsMicrosoft = IsMicrosoftCompany(company),
                    NeedsAdmin = hive == "HKLM",
                    Hive = hive,
                    ApprovedKey = ApprovedRoot + loc.Approved,
                    ValueName = valueName,
                    Enabled = IsApprovedEnabled(ReadApproved(hive, ApprovedRoot + loc.Approved, valueName)),
                };
            }
        }
    }

    private static IEnumerable<StartupItem> ScanStartupFolders()
    {
        var folders = new[]
        {
            (Path: Environment.GetFolderPath(Environment.SpecialFolder.Startup), Hive: "HKCU", Scope: "This user"),
            (Path: Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), Hive: "HKLM", Scope: "All users"),
        };
        foreach (var folder in folders)
        {
            if (string.IsNullOrEmpty(folder.Path) || !Directory.Exists(folder.Path)) continue;
            foreach (var file in Directory.EnumerateFiles(folder.Path))
            {
                var fileName = Path.GetFileName(file);
                if (fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                var (target, args, iconFile) = ResolveShortcut(file);
                var company = CompanyOf(target);
                yield return new StartupItem
                {
                    Source = StartupSource.StartupFolder,
                    Name = Path.GetFileNameWithoutExtension(file),
                    Command = target.Length > 0 ? $"\"{target}\"{(args.Length > 0 ? " " + args : "")}" : file,
                    Location = file,
                    Scope = folder.Scope,
                    Publisher = company,
                    IsMicrosoft = IsMicrosoftCompany(company),
                    IconPath = File.Exists(iconFile) ? iconFile : target.Length > 0 ? target : file,
                    NeedsAdmin = folder.Hive == "HKLM",
                    Hive = folder.Hive,
                    ApprovedKey = ApprovedRoot + "StartupFolder",
                    ValueName = fileName,
                    Enabled = IsApprovedEnabled(ReadApproved(folder.Hive, ApprovedRoot + "StartupFolder", fileName)),
                };
            }
        }
    }

    /// <summary>StartupApproved values: missing or even first byte = enabled, odd first byte = disabled.</summary>
    public static bool IsApprovedEnabled(byte[]? value) => value is null || value.Length == 0 || (value[0] & 1) == 0;

    public static byte[] DisabledApprovedValue(DateTime utcNow)
    {
        var bytes = new byte[12];
        bytes[0] = 0x03;
        BitConverter.GetBytes(utcNow.ToFileTimeUtc()).CopyTo(bytes, 4);
        return bytes;
    }

    public static byte[] EnabledApprovedValue() => [0x02, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];

    private static RegistryKey HiveKey(string hive) =>
        RegistryKey.OpenBaseKey(hive == "HKCU" ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, RegistryView.Registry64);

    private static byte[]? ReadApproved(string hive, string key, string valueName)
    {
        using var root = HiveKey(hive);
        using var k = root.OpenSubKey(key);
        return k?.GetValue(valueName) as byte[];
    }

    public static string SetRegistryItemEnabled(StartupItem item, bool enabled)
    {
        if (item.NeedsAdmin) AdminHelper.RequireAdmin();
        var previous = ReadApproved(item.Hive, item.ApprovedKey, item.ValueName);
        using (var root = HiveKey(item.Hive))
        using (var k = root.CreateSubKey(item.ApprovedKey, writable: true))
        {
            k.SetValue(item.ValueName, enabled ? EnabledApprovedValue() : DisabledApprovedValue(DateTime.UtcNow), RegistryValueKind.Binary);
        }
        item.Enabled = enabled;
        ActionLog.Add(ActionKind.RegistryStartup, enabled ? L.F("Enabled startup app \"{0}\"", item.Name) : L.F("Disabled startup app \"{0}\"", item.Name), new()
        {
            ["hive"] = item.Hive,
            ["key"] = item.ApprovedKey,
            ["value"] = item.ValueName,
            ["previous"] = previous is null ? "" : Convert.ToBase64String(previous),
        });
        return enabled ? L.F("\"{0}\" will start when you sign in.", item.Name) : L.F("\"{0}\" will no longer start when you sign in.", item.Name);
    }

    public static string RestoreApprovedValue(string hive, string key, string valueName, string previousBase64)
    {
        if (hive == "HKLM") AdminHelper.RequireAdmin();
        using var root = HiveKey(hive);
        using var k = root.CreateSubKey(key, writable: true);
        if (string.IsNullOrEmpty(previousBase64)) k.DeleteValue(valueName, throwOnMissingValue: false);
        else k.SetValue(valueName, Convert.FromBase64String(previousBase64), RegistryValueKind.Binary);
        return L.F("Restored startup setting for \"{0}\".", valueName);
    }

    // ---------- Store / packaged apps (e.g. Microsoft Copilot) ----------

    private static IEnumerable<StartupItem> ScanStoreApps()
    {
        using var root = Registry.CurrentUser.OpenSubKey(StoreAppRoot);
        if (root is null) yield break;
        foreach (var family in root.GetSubKeyNames())
        {
            using var familyKey = root.OpenSubKey(family);
            if (familyKey is null) continue;
            foreach (var taskId in familyKey.GetSubKeyNames())
            {
                using var taskKey = familyKey.OpenSubKey(taskId);
                if (taskKey?.GetValue("State") is not int state) continue;
                var appName = family.Split('_')[0];
                yield return new StartupItem
                {
                    Source = StartupSource.StoreApp,
                    Name = appName,
                    Command = $"{family} ({taskId})",
                    Location = $@"HKCU\{StoreAppRoot}\{family}\{taskId}",
                    Scope = "This user",
                    Publisher = appName.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase) ? "Microsoft" : "",
                    StoreKey = $@"{StoreAppRoot}\{family}\{taskId}",
                    Enabled = state is 2 or 4,
                    IsLocked = state is 3 or 4,
                    State = state switch { 1 => L.T("turned off by you"), 3 => L.T("blocked by policy"), 4 => L.T("forced by policy"), 0 => L.T("off"), _ => "" },
                };
            }
        }
    }

    public static string SetStoreAppState(string storeKey, int state, bool log = true)
    {
        using var k = Registry.CurrentUser.OpenSubKey(storeKey, writable: true)
            ?? throw new InvalidOperationException(L.T("The app's startup entry no longer exists."));
        var previous = k.GetValue("State") is int p ? p : 0;
        k.SetValue("State", state, RegistryValueKind.DWord);
        if (log)
        {
            ActionLog.Add(ActionKind.StoreAppStartup, state == 2 ? L.F("Enabled store app startup {0}", storeKey.Split('\\')[^2]) : L.F("Disabled store app startup {0}", storeKey.Split('\\')[^2]),
                new() { ["key"] = storeKey, ["previous"] = previous.ToString() });
        }
        return L.T("Store app startup setting changed. Takes effect next time you sign in.");
    }

    // ---------- Scheduled tasks ----------

    private static readonly Dictionary<int, string> TriggerNames = new()
    {
        [0] = L.T("On event"), [1] = L.T("One time"), [2] = L.T("Daily"), [3] = L.T("Weekly"), [4] = L.T("Monthly"), [5] = L.T("Monthly"),
        [6] = L.T("When idle"), [7] = L.T("When created"), [8] = L.T("At startup"), [9] = L.T("At sign-in"), [11] = L.T("On lock/unlock"),
    };

    private static IEnumerable<StartupItem> ScanScheduledTasks(bool includeMicrosoft)
    {
        var results = new List<StartupItem>();
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        service.Connect();
        WalkFolder(service.GetFolder("\\"), includeMicrosoft, results);
        return results;
    }

    private static void WalkFolder(dynamic folder, bool includeMicrosoft, List<StartupItem> results)
    {
        string folderPath = folder.Path;
        bool isMicrosoftFolder = folderPath.StartsWith(@"\Microsoft", StringComparison.OrdinalIgnoreCase);
        if (isMicrosoftFolder && !includeMicrosoft) return;

        dynamic tasks = folder.GetTasks(1);
        int count = tasks.Count;
        for (int i = 1; i <= count; i++)
        {
            try
            {
                dynamic task = tasks.Item(i);
                dynamic def = task.Definition;
                var command = "";
                dynamic actions = def.Actions;
                for (int a = 1; a <= (int)actions.Count; a++)
                {
                    dynamic action = actions.Item(a);
                    if ((int)action.Type == 0)
                    {
                        command = $"{action.Path} {action.Arguments}".Trim();
                        break;
                    }
                }
                var triggers = new List<string>();
                dynamic trigs = def.Triggers;
                for (int t = 1; t <= (int)trigs.Count; t++)
                    triggers.Add(TriggerNames.GetValueOrDefault((int)trigs.Item(t).Type, L.T("Other")));

                var company = CompanyOf(ExtractExePath(Environment.ExpandEnvironmentVariables(command)));
                string author = def.RegistrationInfo.Author ?? "";
                results.Add(new StartupItem
                {
                    Source = StartupSource.ScheduledTask,
                    Name = (string)task.Name,
                    Command = command,
                    Location = (string)task.Path,
                    Scope = "Task Scheduler",
                    Publisher = string.IsNullOrEmpty(company) ? author : company,
                    IsMicrosoft = isMicrosoftFolder || IsMicrosoftCompany(company),
                    TaskPath = (string)task.Path,
                    Enabled = (bool)task.Enabled,
                    State = triggers.Count == 0 ? L.T("no trigger") : string.Join(L.T(", "), triggers.Distinct()),
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        dynamic subFolders = folder.GetFolders(0);
        int subCount = subFolders.Count;
        for (int i = 1; i <= subCount; i++)
            WalkFolder(subFolders.Item(i), includeMicrosoft, results);
    }

    public static string SetTaskEnabled(string taskPath, bool enabled, bool log = true)
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        service.Connect();
        dynamic task = service.GetFolder("\\").GetTask(taskPath);
        bool previous = task.Enabled;
        try
        {
            task.Enabled = enabled;
        }
        catch (UnauthorizedAccessException)
        {
            throw new InvalidOperationException(L.T("Windows denied the change. This task belongs to the system — click \"Restart as administrator\" and try again."));
        }
        if (log)
        {
            ActionLog.Add(ActionKind.ScheduledTask, enabled ? L.F("Enabled scheduled task {0}", taskPath) : L.F("Disabled scheduled task {0}", taskPath),
                new() { ["path"] = taskPath, ["previous"] = previous.ToString() });
        }
        return enabled ? L.T("Scheduled task enabled.") : L.T("Scheduled task disabled.");
    }

    // ---------- Services ----------

    private static IEnumerable<StartupItem> ScanServices(bool includeMicrosoft)
    {
        foreach (var svc in Wmi.Query(Wmi.Cimv2, "SELECT Name, DisplayName, PathName, StartMode, State, Description FROM Win32_Service"))
        {
            using (svc)
            {
                var path = Wmi.Str(svc, "PathName");
                var company = CompanyOf(ExtractExePath(path));
                bool isMs = IsMicrosoftCompany(company) || path.Contains(@"\Windows\", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(company);
                if (isMs && !includeMicrosoft) continue;
                var mode = Wmi.Str(svc, "StartMode");
                yield return new StartupItem
                {
                    Source = StartupSource.Service,
                    Name = Wmi.Str(svc, "DisplayName"),
                    Command = path,
                    Location = Wmi.Str(svc, "Description"),
                    Scope = "Windows service",
                    Publisher = company,
                    IsMicrosoft = isMs,
                    NeedsAdmin = true,
                    IsLocked = isMs,
                    ServiceName = Wmi.Str(svc, "Name"),
                    Enabled = mode is "Auto" or "Boot" or "System",
                    State = $"{StartModeLabel(mode == "Auto" ? "Automatic" : mode)} · {ServiceStateLabel(Wmi.Str(svc, "State"))}",
                };
            }
        }
    }

    public static string ChangeServiceStartMode(string serviceName, string mode, bool log = true)
    {
        AdminHelper.RequireAdmin();
        using var svc = Wmi.Query(Wmi.Cimv2, $"SELECT Name, StartMode FROM Win32_Service WHERE Name='{Wmi.Escape(serviceName)}'").FirstOrDefault()
            ?? throw new InvalidOperationException(L.T("Service not found."));
        var previous = Wmi.Str(svc, "StartMode") switch { "Auto" => "Automatic", var m => m };
        var code = Convert.ToInt32(svc.InvokeMethod("ChangeStartMode", [mode]));
        if (code != 0) throw new InvalidOperationException(L.F("Windows refused the change (error code {0}).", code));
        if (log)
        {
            ActionLog.Add(ActionKind.ServiceStartType, L.F("Changed service {0} from {1} to {2}", serviceName, StartModeLabel(previous), StartModeLabel(mode)),
                new() { ["name"] = serviceName, ["previous"] = previous });
        }
        return L.F("Service set to {0}. It won't start by itself after the next restart (apps can still start it when needed).", StartModeLabel(mode));
    }

    /// <summary>Display label for a WMI start mode; the English value is still what is passed to WMI and stored for undo.</summary>
    private static string StartModeLabel(string mode) => mode switch
    {
        "Automatic" => L.T("Automatic"),
        "Manual" => L.T("Manual"),
        "Disabled" => L.T("Disabled"),
        _ => mode,
    };

    private static string ServiceStateLabel(string state) => state switch
    {
        "Running" => L.T("Running"),
        "Stopped" => L.T("Stopped"),
        "Paused" => L.T("Paused"),
        "Start Pending" => L.T("Start Pending"),
        "Stop Pending" => L.T("Stop Pending"),
        _ => state,
    };

    // ---------- Helpers ----------

    /// <summary>Gets the executable path from a command line such as "\"C:\x\a.exe\" --flag" or "C:\x\a.exe -k".</summary>
    public static string ExtractExePath(string command)
    {
        if (string.IsNullOrWhiteSpace(command)) return "";
        var cmd = Environment.ExpandEnvironmentVariables(command.Trim());
        if (cmd.StartsWith('"'))
        {
            var end = cmd.IndexOf('"', 1);
            return end > 1 ? cmd[1..end] : cmd.Trim('"');
        }
        // Unquoted paths can contain spaces ("...\Start Menu\...\App.lnk"), so look for a known file extension first.
        foreach (var ext in RunnableExtensions)
        {
            var i = cmd.IndexOf(ext, StringComparison.OrdinalIgnoreCase);
            var after = i + ext.Length;
            if (i > 0 && (after == cmd.Length || cmd[after] is ' ' or '"')) return cmd[..after];
        }
        var exe = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exe > 0) return cmd[..(exe + 4)];
        var space = cmd.IndexOf(' ');
        return space > 0 ? cmd[..space] : cmd;
    }

    private static readonly string[] RunnableExtensions = [".exe", ".lnk", ".cmd", ".bat", ".com", ".vbs", ".ps1"];

    /// <summary>
    /// Reads a .lnk shortcut's target, arguments and custom icon file (if it sets one).
    /// Returns empty strings for other files or broken shortcuts.
    /// </summary>
    public static (string Target, string Arguments, string IconFile) ResolveShortcut(string path)
    {
        if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return ("", "", "");
        try
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            dynamic link = shell.CreateShortcut(path);
            return ((string)link.TargetPath ?? "", (string)link.Arguments ?? "", IconFileFromLocation((string)link.IconLocation ?? ""));
        }
        catch
        {
            return ("", "", "");
        }
    }

    /// <summary>
    /// Turns a shortcut IconLocation such as "C:\app\app.ico,0" into a file we can load. Only the first icon in a
    /// file is supported, so locations pointing at a later icon (",3") are ignored and the target's icon is used.
    /// </summary>
    public static string IconFileFromLocation(string iconLocation)
    {
        if (string.IsNullOrWhiteSpace(iconLocation)) return "";
        var comma = iconLocation.LastIndexOf(',');
        var file = comma >= 0 ? iconLocation[..comma] : iconLocation;
        var index = comma >= 0 && int.TryParse(iconLocation[(comma + 1)..], out var i) ? i : 0;
        file = Environment.ExpandEnvironmentVariables(file.Trim().Trim('"'));
        return file.Length > 0 && index == 0 ? file : "";
    }

    public static bool IsMicrosoftCompany(string company) => company.Contains("Microsoft", StringComparison.OrdinalIgnoreCase);

    private static string CompanyOf(string exePath)
    {
        if (string.IsNullOrEmpty(exePath)) return "";
        lock (CompanyCache)
        {
            if (CompanyCache.TryGetValue(exePath, out var cached)) return cached;
        }
        var company = "";
        try
        {
            if (File.Exists(exePath)) company = FileVersionInfo.GetVersionInfo(exePath).CompanyName ?? "";
        }
        catch { /* unreadable file */ }
        lock (CompanyCache) CompanyCache[exePath] = company;
        return company;
    }
}
