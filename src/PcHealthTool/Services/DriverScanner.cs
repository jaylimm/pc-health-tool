using PcHealthTool.Models;

namespace PcHealthTool.Services;

public sealed class DriverInfo
{
    public string DeviceName { get; init; } = "";
    public string DeviceClass { get; init; } = "";
    public string Version { get; init; } = "";
    public DateTime? Date { get; init; }
    public string Provider { get; init; } = "";
    public string InfName { get; init; } = "";
    public bool IsKeyDevice { get; init; }
    public string Flag { get; init; } = "";

    public string DateText => Date?.ToString("yyyy-MM-dd") ?? "";
    public string Category => DriverCategories.For(DeviceClass);
    public string AgeText => Date is { } d ? $"{(DateTime.Now - d).TotalDays / 365.25:0.0} yrs" : "";
}

public sealed record ProblemDevice(string Name, string DeviceClass, int ErrorCode, string Meaning);

public sealed record DriverUpdate(string Title, string Device, string Manufacturer, string DriverClass, DateTime? Date);

public static class DriverScanner
{
    // Device classes where outdated drivers commonly cause crashes, disconnects or poor performance.
    // SYSTEM is excluded: it's mostly chipset INF entries that rarely need updating.
    private static readonly HashSet<string> KeyClasses = new(StringComparer.OrdinalIgnoreCase)
    { "NET", "DISPLAY", "MEDIA", "BLUETOOTH", "SCSIADAPTER", "HDC", "USB", "CAMERA", "IMAGE", "BIOMETRIC", "FIRMWARE" };

    // Placeholder dates used on purpose by Intel chipset INFs and Windows inbox drivers.
    private static readonly DateTime[] PlaceholderDates = [new(1968, 7, 18), new(2006, 6, 21)];

    public static bool IsPlaceholderDate(DateTime? date) => date is { } d && PlaceholderDates.Contains(d.Date);

    public static readonly int OldAfterYears = 3;

    public static List<DriverInfo> ScanDrivers()
    {
        var list = new List<DriverInfo>();
        foreach (var d in Wmi.Query(Wmi.Cimv2, "SELECT DeviceName, DeviceClass, DriverVersion, DriverDate, DriverProviderName, InfName FROM Win32_PnPSignedDriver"))
        {
            using (d)
            {
                var name = Wmi.Str(d, "DeviceName");
                if (string.IsNullOrWhiteSpace(name)) continue;
                var provider = Wmi.Str(d, "DriverProviderName");
                var cls = Wmi.Str(d, "DeviceClass");
                var date = Wmi.Date(d, "DriverDate");
                bool key = KeyClasses.Contains(cls) && !NetworkDiagnostics.LooksVirtual(name);
                list.Add(new DriverInfo
                {
                    DeviceName = name,
                    DeviceClass = cls,
                    Version = Wmi.Str(d, "DriverVersion"),
                    Date = date,
                    Provider = provider,
                    InfName = Wmi.Str(d, "InfName"),
                    IsKeyDevice = key,
                    Flag = ClassifyAge(date, provider, key, DateTime.Now),
                });
            }
        }
        return list.OrderByDescending(d => d.Flag.Length > 0).ThenByDescending(d => d.IsKeyDevice).ThenBy(d => d.Date).ToList();
    }

    /// <summary>
    /// Flags third-party drivers older than <see cref="OldAfterYears"/> years. Microsoft drivers and placeholder
    /// dates (1968-07-18, 2006-06-21) are deliberately old-looking, so they are not flagged.
    /// </summary>
    public static string ClassifyAge(DateTime? date, string provider, bool keyDevice, DateTime now)
    {
        if (date is null || provider.Contains("Microsoft", StringComparison.OrdinalIgnoreCase)) return "";
        if (PlaceholderDates.Contains(date.Value.Date)) return "";
        if (date.Value >= now.AddYears(-OldAfterYears)) return "";
        return keyDevice ? "Old (important device)" : "Old";
    }

    public static List<ProblemDevice> ScanProblemDevices()
    {
        var list = new List<ProblemDevice>();
        foreach (var d in Wmi.Query(Wmi.Cimv2, "SELECT Name, PNPClass, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0"))
        {
            using (d)
            {
                var code = Convert.ToInt32(Wmi.Get<uint?>(d, "ConfigManagerErrorCode") ?? 0);
                if (code == 45) continue; // not currently connected — normal for unplugged devices
                list.Add(new ProblemDevice(Wmi.Str(d, "Name") is { Length: > 0 } n ? n : "(unknown device)", Wmi.Str(d, "PNPClass"), code, ErrorMeaning(code)));
            }
        }
        return list;
    }

    public static string ErrorMeaning(int code) => code switch
    {
        1 or 3 or 18 => "Driver problem — reinstall or update the driver",
        10 => "Device cannot start — usually a driver problem",
        12 => "Not enough free resources",
        14 => "Restart required",
        19 or 39 => "Driver/registry configuration is damaged — reinstall the driver",
        21 or 47 => "Windows is removing the device",
        22 => "Device is disabled",
        24 => "Device not present or not working",
        28 => "Driver not installed",
        31 => "Driver failed to load",
        32 => "Driver service is disabled",
        43 => "Device reported a problem and was stopped (driver or hardware fault)",
        48 => "Driver blocked — known to be incompatible",
        52 => "Driver signature cannot be verified",
        _ => $"Device Manager error code {code}",
    };

    /// <summary>Asks Windows Update which driver updates are available. Read-only — nothing is installed.</summary>
    public static List<DriverUpdate> SearchWindowsUpdate()
    {
        var list = new List<DriverUpdate>();
        dynamic session = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.Session")!)!;
        dynamic searcher = session.CreateUpdateSearcher();
        dynamic result = searcher.Search("IsInstalled=0 and Type='Driver' and IsHidden=0");
        dynamic updates = result.Updates;
        int count = updates.Count;
        for (int i = 0; i < count; i++)
        {
            dynamic u = updates.Item(i);
            DateTime? date = null;
            try { date = (DateTime)u.DriverVerDate; } catch { /* not provided */ }
            list.Add(new DriverUpdate((string)u.Title, (string)(u.DriverModel ?? ""), (string)(u.DriverManufacturer ?? ""), (string)(u.DriverClass ?? ""), date));
        }
        return list;
    }

    public static List<Finding> ToFindings(List<DriverInfo> drivers, List<ProblemDevice> problems)
    {
        const string cat = "Drivers";
        var findings = new List<Finding>();
        foreach (var p in problems)
        {
            findings.Add(new Finding
            {
                Category = cat,
                Severity = p.ErrorCode == 22 ? Severity.Info : Severity.Warning,
                Title = $"{p.Name}: {p.Meaning}",
                Detail = $"Class: {p.DeviceClass}. Device Manager error code {p.ErrorCode}.",
                FixSteps = p.ErrorCode == 22
                    ? ["If you didn't disable it on purpose: Device Manager → right-click the device → Enable device."]
                    : ["Click \"Check Windows Update for drivers\" in this tab.", "Or download the driver from your laptop maker's support page.", "Device Manager → right-click the device → Uninstall device → restart (Windows reinstalls it)."],
                FixRisk = RiskLevel.Medium, FixNeedsAdmin = true,
            });
        }

        var oldKey = drivers.Where(d => d.Flag == "Old (important device)").ToList();
        if (oldKey.Count > 0)
        {
            findings.Add(new Finding
            {
                Category = cat, Severity = Severity.Warning,
                Title = $"{oldKey.Count} important device driver(s) older than {OldAfterYears} years",
                Detail = string.Join(Environment.NewLine, oldKey.Take(10).Select(d => $"• {d.DeviceName} — {d.Version} ({d.DateText})")),
                FixSteps =
                [
                    "Use your laptop maker's official tool or support page (Lenovo Vantage, Dell SupportAssist, HP Support Assistant, ASUS MyASUS).",
                    "For graphics: NVIDIA App / AMD Adrenalin / Intel Driver & Support Assistant.",
                    "Avoid third-party \"driver updater\" apps — many bundle adware.",
                    "Create a restore point before updating; restart after each driver install.",
                ],
                FixRisk = RiskLevel.Medium, FixNeedsAdmin = true,
            });
        }

        if (findings.Count == 0)
            findings.Add(new Finding { Category = cat, Severity = Severity.Ok, Title = "No problem devices or outdated important drivers found" });
        return findings;
    }
}
