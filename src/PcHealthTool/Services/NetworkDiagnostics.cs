using System.Diagnostics.Eventing.Reader;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using PcHealthTool.Models;

namespace PcHealthTool.Services;

public sealed class AdapterInfo
{
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string Id { get; init; } = "";
    public string PnpDeviceId { get; init; } = "";
    public string ServiceName { get; init; } = "";
    public bool IsEthernet { get; init; }
    public bool IsWifi { get; init; }
    public bool Enabled { get; init; }
    public string Status { get; init; } = "";
    public long SpeedMbps { get; init; }
    public string IPv4 { get; init; } = "";
    public string Gateway { get; init; } = "";
    public string Dns { get; init; } = "";
    public string DriverVersion { get; init; } = "";
    public DateTime? DriverDate { get; init; }

    public string SpeedText => SpeedMbps <= 0 ? "" : SpeedMbps >= 1000 ? $"{SpeedMbps / 1000.0:0.#} Gbps" : $"{SpeedMbps} Mbps";
    public string TypeText => IsEthernet ? L.T("Ethernet") : IsWifi ? "Wi-Fi" : L.T("Other");
    public string DriverText => DriverDate is null ? DriverVersion : $"{DriverVersion} ({DriverDate:yyyy-MM-dd})";

    /// <summary>Status for display; <see cref="Status"/> stays English because code compares it.</summary>
    public string StatusText => Status switch
    {
        "Disabled / disconnected" => L.T("Disabled / disconnected"),
        "Connecting" => L.T("Connecting"),
        "Connected" => L.T("Connected"),
        "Disconnecting" => L.T("Disconnecting"),
        "Hardware not present" => L.T("Hardware not present"),
        "Hardware disabled" => L.T("Hardware disabled"),
        "Hardware malfunction" => L.T("Hardware malfunction"),
        "Cable unplugged" => L.T("Cable unplugged"),
        "Authenticating" => L.T("Authenticating"),
        "Authentication succeeded" => L.T("Authentication succeeded"),
        "Authentication failed" => L.T("Authentication failed"),
        "Invalid address" => L.T("Invalid address"),
        "Credentials required" => L.T("Credentials required"),
        "Disabled" => L.T("Disabled"),
        _ when Status.StartsWith("Status ", StringComparison.Ordinal) => L.F("Status {0}", Status["Status ".Length..]),
        _ => Status,
    };
}

public sealed record LinkEvent(DateTime Time, string Source, int EventId, string Message);

public sealed record AdvancedProperty(string Adapter, string DisplayName, string Keyword, string CurrentDisplay, string CurrentValue, string? OffValue, string? OffDisplay);

public static partial class NetworkDiagnostics
{
    private static readonly string[] VirtualHints =
        ["Hyper-V", "VMware", "VirtualBox", "TAP-", "WAN Miniport", "Bluetooth", "Loopback", "Npcap", "Wintun", "WireGuard", "Tailscale", "ZeroTier", "Fortinet", "Cisco AnyConnect", "GlobalProtect", "Virtual", "vEthernet"];

    // Display-name hints for adapter settings that save power by slowing down or switching off the link.
    private static readonly string[] PowerSavingHints =
        ["Energy Efficient", "Energy-Efficient", "EEE", "Green Ethernet", "Power Saving", "Gigabit Lite", "Ultra Low Power", "Selective Suspend", "Link Speed Battery Saver", "System Idle Power Saver", "Reduce Speed On Power Down", "Auto Disable Gigabit", "Idle Power"];

    public static bool LooksVirtual(string description) => VirtualHints.Any(h => description.Contains(h, StringComparison.OrdinalIgnoreCase));

    public static bool IsPowerSavingSetting(string displayName) =>
        PowerSavingHints.Any(h => displayName.Contains(h, StringComparison.OrdinalIgnoreCase)) &&
        !displayName.Contains("Wake", StringComparison.OrdinalIgnoreCase);

    public static List<AdapterInfo> GetAdapters()
    {
        var interfaces = NetworkInterface.GetAllNetworkInterfaces().ToDictionary(n => n.Id, StringComparer.OrdinalIgnoreCase);
        var drivers = new Dictionary<string, (string version, DateTime? date)>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var d in Wmi.Query(Wmi.Cimv2, "SELECT DeviceID, DriverVersion, DriverDate FROM Win32_PnPSignedDriver WHERE DeviceClass='NET'"))
                using (d) drivers[Wmi.Str(d, "DeviceID")] = (Wmi.Str(d, "DriverVersion"), Wmi.Date(d, "DriverDate"));
        }
        catch { /* driver info is optional */ }

        var result = new List<AdapterInfo>();
        foreach (var a in Wmi.Query(Wmi.Cimv2, "SELECT Name, NetConnectionID, GUID, PNPDeviceID, ServiceName, NetEnabled, NetConnectionStatus, AdapterTypeID, PhysicalAdapter FROM Win32_NetworkAdapter WHERE PhysicalAdapter=TRUE"))
        {
            using (a)
            {
                var description = Wmi.Str(a, "Name");
                var connectionId = Wmi.Str(a, "NetConnectionID");
                if (string.IsNullOrEmpty(connectionId) || LooksVirtual(description)) continue;

                var guid = Wmi.Str(a, "GUID");
                interfaces.TryGetValue(guid, out var ni);
                bool isWifi = ni?.NetworkInterfaceType == NetworkInterfaceType.Wireless80211
                    || description.Contains("Wi-Fi", StringComparison.OrdinalIgnoreCase)
                    || description.Contains("Wireless", StringComparison.OrdinalIgnoreCase)
                    || description.Contains("WLAN", StringComparison.OrdinalIgnoreCase)
                    || description.Contains("802.11", StringComparison.OrdinalIgnoreCase);
                bool isEthernet = !isWifi && (ni?.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet || Wmi.Get<ushort?>(a, "AdapterTypeID") == 0);

                var props = ni?.GetIPProperties();
                var pnp = Wmi.Str(a, "PNPDeviceID");
                drivers.TryGetValue(pnp, out var drv);
                result.Add(new AdapterInfo
                {
                    Name = connectionId,
                    Description = description,
                    Id = guid,
                    PnpDeviceId = pnp,
                    ServiceName = Wmi.Str(a, "ServiceName"),
                    IsEthernet = isEthernet,
                    IsWifi = isWifi,
                    Enabled = Wmi.Get<bool?>(a, "NetEnabled") ?? false,
                    Status = ConnectionStatusText(Wmi.Get<ushort?>(a, "NetConnectionStatus")),
                    SpeedMbps = ni is { OperationalStatus: OperationalStatus.Up } ? ni.Speed / 1_000_000 : 0,
                    IPv4 = string.Join(", ", props?.UnicastAddresses.Where(u => u.Address.AddressFamily == AddressFamily.InterNetwork).Select(u => u.Address.ToString()) ?? []),
                    Gateway = string.Join(", ", props?.GatewayAddresses.Where(g => g.Address.AddressFamily == AddressFamily.InterNetwork).Select(g => g.Address.ToString()) ?? []),
                    Dns = string.Join(", ", props?.DnsAddresses.Where(x => x.AddressFamily == AddressFamily.InterNetwork).Select(x => x.ToString()) ?? []),
                    DriverVersion = drv.version ?? "",
                    DriverDate = drv.date,
                });
            }
        }
        return result;
    }

    private static string ConnectionStatusText(ushort? status) => status switch
    {
        0 => "Disabled / disconnected",
        1 => "Connecting",
        2 => "Connected",
        3 => "Disconnecting",
        4 => "Hardware not present",
        5 => "Hardware disabled",
        6 => "Hardware malfunction",
        7 => "Cable unplugged",
        8 => "Authenticating",
        9 => "Authentication succeeded",
        10 => "Authentication failed",
        11 => "Invalid address",
        12 => "Credentials required",
        null => "Disabled",
        _ => $"Status {status}",
    };

    // ---------- Full diagnosis ----------

    public static async Task<(List<AdapterInfo> adapters, List<Finding> findings, List<LinkEvent> events)> DiagnoseAsync()
    {
        var cat = L.T("Network");
        var findings = new List<Finding>();
        var adapters = await Task.Run(GetAdapters);
        var ethernet = adapters.Where(a => a.IsEthernet).ToList();
        var active = adapters.FirstOrDefault(a => a.Status == "Connected" && !string.IsNullOrEmpty(a.Gateway));

        if (ethernet.Count == 0)
        {
            findings.Add(new Finding { Category = cat, Severity = Severity.Info, Title = L.T("No built-in Ethernet adapter found"), Detail = L.T("Only Wi-Fi or virtual adapters were detected. If you expected one, check Device Manager → Network adapters.") });
        }

        foreach (var eth in ethernet)
        {
            if (!eth.Enabled && eth.Status != "Cable unplugged")
            {
                findings.Add(new Finding
                {
                    Category = cat, Severity = Severity.Critical, Title = L.F("\"{0}\" adapter is disabled", eth.Name),
                    Detail = L.F("{0} is turned off in Windows. This matches the symptom \"Ethernet keeps disabling\".", eth.Description),
                    FixSteps = [L.T("Click the button below to turn it back on, or: Settings → Network & internet → Advanced network settings → Enable."), L.T("Then check the power-saving results on the Network page. They are the usual reason it switches off.")],
                    FixRisk = RiskLevel.Low, FixNeedsAdmin = true,
                    Action = new FindingAction { Label = L.T("Re-enable adapter"), NeedsAdmin = true, Execute = () => Task.Run(() => EnableAdapter(eth.Id, eth.Name)) },
                });
            }
            else if (eth.Status == "Cable unplugged")
            {
                findings.Add(new Finding
                {
                    Category = cat, Severity = Severity.Warning, Title = L.F("\"{0}\": cable unplugged / no link", eth.Name),
                    Detail = L.T("Windows sees no link signal. If the cable is plugged in, the cable, the laptop port, or the router/switch port may be faulty."),
                    FixSteps = [L.T("Re-seat the cable at both ends (you should hear a click)."), L.T("Try a different cable and a different router port."), L.T("If the link lights on the port stay off with a known-good cable, the port or adapter may be faulty.")],
                    FixRisk = RiskLevel.None,
                });
            }
            else if (eth.SpeedMbps is > 0 and < 1000)
            {
                findings.Add(new Finding
                {
                    Category = cat, Severity = Severity.Warning, Title = L.F("\"{0}\" linked at only {1}", eth.Name, eth.SpeedText),
                    Detail = L.T("Most laptops and routers support 1 Gbps. A lower link speed often means a damaged/old cable (Cat5) or a power-saving mode — both are linked to random disconnects."),
                    FixSteps = [L.T("Try a Cat5e or Cat6 cable."), L.T("Disable Green Ethernet / Energy Efficient Ethernet (see the Network page)."), L.T("Ignore this if your router/switch only supports 100 Mbps.")],
                    FixRisk = RiskLevel.None,
                });
            }

            findings.AddRange(await Task.Run(() => PowerManagementFindings(eth)));

            if (eth.DriverDate is { } date && date < DateTime.Now.AddYears(-2))
            {
                findings.Add(new Finding
                {
                    Category = cat, Severity = Severity.Warning, Title = L.F("Ethernet driver is from {0:yyyy-MM-dd}", date),
                    Detail = L.F("{0}, driver {1}. Old network drivers (especially Realtek) are a common cause of random disconnects.", eth.Description, eth.DriverVersion),
                    FixSteps = [L.T("Check the Drivers tab → \"Check Windows Update for drivers\"."), L.T("Better: download the latest LAN driver from your laptop maker's support page (search your model + \"LAN driver\")."), L.T("Or from the chip maker: Realtek (realtek.com → PCIe GBE Family Controller) / Intel (Intel Driver & Support Assistant)."), L.T("Restart after installing.")],
                    FixRisk = RiskLevel.Medium, FixNeedsAdmin = true,
                });
            }
        }

        if (adapters.FirstOrDefault(a => a.IPv4.Split(", ").Any(ip => ip.StartsWith("169.254."))) is { } apipa)
        {
            findings.Add(new Finding
            {
                Category = cat, Severity = Severity.Critical, Title = L.F("\"{0}\" has no valid IP address (169.254.x.x)", apipa.Name),
                Detail = L.T("The adapter could not get an address from your router (DHCP failed)."),
                FixSteps = [L.T("On the Network page, click \"Renew IP address\"."), L.T("Restart the router."), L.T("Check the cable/port.")],
                FixRisk = RiskLevel.Low, FixNeedsAdmin = true,
                Action = new FindingAction { Label = L.T("Renew IP address"), NeedsAdmin = true, ConfirmText = L.T("Your connection drops for a few seconds."), Execute = RenewIpAsync },
            });
        }

        if (active is null)
        {
            findings.Add(new Finding { Category = cat, Severity = Severity.Critical, Title = L.T("No connected network with a router (gateway)"), Detail = L.T("None of the adapters is connected to a network right now."), FixSteps = [L.T("Plug in the Ethernet cable or connect to Wi-Fi, then run the diagnosis again.")] });
        }
        else
        {
            findings.AddRange(await ConnectivityFindingsAsync(active));
        }

        if (GetProxy() is { } proxy)
        {
            findings.Add(new Finding { Category = cat, Severity = Severity.Info, Title = L.T("A proxy server is configured"), Detail = L.F("Proxy: {0}. A wrong or unreachable proxy makes websites fail even when the network is fine.", proxy), FixSteps = [L.T("If you don't use a proxy: Settings → Network & internet → Proxy → turn off \"Use a proxy server\".")], FixRisk = RiskLevel.Low });
        }

        var events = await Task.Run(() => GetLinkEvents(ethernet, days: 14));
        var drops = events.Count(e => e.Message.Contains("disconnect", StringComparison.OrdinalIgnoreCase) || e.Message.Contains("link is down", StringComparison.OrdinalIgnoreCase) || e.Message.Contains("reset", StringComparison.OrdinalIgnoreCase));
        if (drops > 0)
        {
            findings.Add(new Finding
            {
                Category = cat, Severity = Severity.Warning, Title = L.F("{0} Ethernet disconnect/reset events in the last 14 days", drops),
                Detail = L.T("See the event history on the Network page for exact times. If they happen while you're actively using the PC (not after sleep), the cause is usually power saving (EEE/Green Ethernet), the driver, or the cable."),
                FixSteps = [L.T("Apply the power-saving fixes on the Network page."), L.T("Update the Ethernet driver."), L.T("Turn on the Ethernet drop logger to capture future drops with more detail."), L.T("If drops continue with power saving off and a new driver, swap the cable and router port.")],
                FixRisk = RiskLevel.Low,
            });
        }

        if (findings.All(f => f.Severity is Severity.Ok or Severity.Info))
            findings.Insert(0, new Finding { Category = cat, Severity = Severity.Ok, Title = L.T("No network problems found right now") });

        return (adapters, findings, events);
    }

    private static async Task<List<Finding>> ConnectivityFindingsAsync(AdapterInfo active)
    {
        var cat = L.T("Network");
        var findings = new List<Finding>();
        var gateway = active.Gateway.Split(", ")[0];

        var gw = await PingManyAsync(gateway, 4);
        if (gw.received == 0)
        {
            findings.Add(new Finding { Category = cat, Severity = Severity.Critical, Title = L.F("Router ({0}) does not respond", gateway), Detail = L.T("Your PC can't reach your own router. This is a local problem (cable, adapter, driver, or router)."), FixSteps = [L.T("Restart the router."), L.T("Check the cable and try another port."), L.T("Run the Connection quality test.")], FixRisk = RiskLevel.None });
        }
        else if (gw.received < 4)
        {
            findings.Add(new Finding { Category = cat, Severity = Severity.Warning, Title = L.F("Router ({0}) dropped {1} of 4 pings", gateway, 4 - gw.received), Detail = L.T("Packet loss to your own router points to the local connection (cable, power saving, driver)."), FixSteps = [L.T("Run the Connection quality test for a longer measurement.")] });
        }

        bool dnsOk;
        try
        {
            dnsOk = (await Dns.GetHostAddressesAsync("www.microsoft.com")).Length > 0;
        }
        catch
        {
            dnsOk = false;
        }
        if (!dnsOk)
        {
            findings.Add(new Finding
            {
                Category = cat, Severity = Severity.Critical, Title = L.T("Website names can't be resolved (DNS failure)"),
                Detail = L.F("DNS servers in use: {0}.", active.Dns),
                FixSteps = [L.T("On the Network page, click \"Flush DNS cache\"."), L.T("Restart the router."), L.T("Optionally set DNS to 1.1.1.1 / 8.8.8.8: Settings → Network & internet → your adapter → DNS server assignment → Edit.")],
                FixRisk = RiskLevel.Low,
                Action = new FindingAction { Label = L.T("Flush DNS cache"), Execute = FlushDnsAsync },
            });
        }

        var internet = await PingManyAsync("1.1.1.1", 4);
        bool httpOk = await CheckInternetAsync();
        if (internet.received == 0 && !httpOk)
        {
            findings.Add(new Finding { Category = cat, Severity = Severity.Critical, Title = L.T("No internet access"), Detail = L.T("Your router responds but the internet does not. The problem is likely the router/modem or your internet provider."), FixSteps = [L.T("Restart the modem and router (unplug for 30 seconds)."), L.T("Check your provider's outage page."), L.T("If only this PC is affected, try \"Renew IP address\" and \"Flush DNS\".")] });
        }
        else if (internet.avgMs > 150)
        {
            findings.Add(new Finding { Category = cat, Severity = Severity.Warning, Title = L.F("High internet latency ({0:0} ms)", internet.avgMs), Detail = L.T("Normal is under ~50 ms. High latency feels like lag in calls and games."), FixSteps = [L.T("Check if something is downloading/uploading (Processes tab, Windows Update, OneDrive)."), L.T("Run the Connection quality test to see whether the delay starts at your router or beyond.")] });
        }
        return findings;
    }

    // ---------- Adapter power saving ----------

    private static List<Finding> PowerManagementFindings(AdapterInfo eth)
    {
        var cat = L.T("Network");
        var findings = new List<Finding>();

        var (allowed, instance, error) = GetAllowPowerOff(eth.PnpDeviceId);
        if (allowed == true)
        {
            findings.Add(new Finding
            {
                Category = cat, Severity = Severity.Warning, Title = L.F("Windows may turn off \"{0}\" to save power", eth.Name),
                Detail = L.T("\"Allow the computer to turn off this device to save power\" is ON. Windows can switch the adapter off when it thinks it's idle — a classic cause of Ethernet randomly disconnecting."),
                FixSteps = [L.T("Click the button below, or: Device Manager → Network adapters → your Ethernet adapter → Properties → Power Management → untick \"Allow the computer to turn off this device to save power\".")],
                FixRisk = RiskLevel.Low, FixNeedsAdmin = true,
                Action = new FindingAction { Label = L.T("Stop Windows turning it off"), NeedsAdmin = true, Execute = () => Task.Run(() => SetAllowPowerOff(instance!, false)) },
            });
        }
        else if (allowed is null && error is not null)
        {
            findings.Add(new Finding { Category = cat, Severity = Severity.Info, Title = L.T("Couldn't read the adapter's power-saving setting"), Detail = L.F("{0} Run as administrator to check it.", error) });
        }

        foreach (var prop in GetPowerSavingProperties(eth.Name).Where(p => p.OffValue is not null && p.CurrentValue != p.OffValue))
        {
            findings.Add(new Finding
            {
                Category = cat, Severity = Severity.Warning, Title = L.F("\"{0}\" is {1}", prop.DisplayName, prop.CurrentDisplay),
                Detail = L.T("This adapter power-saving feature lowers or turns off the link when traffic is low. It is a well-known cause of Ethernet dropping randomly while in use."),
                FixSteps = [L.F("Click the button below, or: Device Manager → Network adapters → {0} → Properties → Advanced → \"{1}\" → {2}.", eth.Description, prop.DisplayName, prop.OffDisplay)],
                FixRisk = RiskLevel.Low, FixNeedsAdmin = true,
                Action = new FindingAction
                {
                    Label = L.F("Set to {0}", prop.OffDisplay), NeedsAdmin = true,
                    ConfirmText = L.T("The adapter restarts and Ethernet drops for about 5 seconds."),
                    Execute = () => SetAdvancedPropertyAsync(prop.Adapter, prop.Keyword, prop.OffValue!, prop.DisplayName, previousValue: prop.CurrentValue),
                },
            });
        }
        return findings;
    }

    public static (bool? allowed, string? instance, string? error) GetAllowPowerOff(string pnpDeviceId)
    {
        try
        {
            foreach (var mo in Wmi.Query(Wmi.WmiRoot, "SELECT InstanceName, Enable FROM MSPower_DeviceEnable"))
            {
                using (mo)
                {
                    var instance = Wmi.Str(mo, "InstanceName");
                    if (instance.StartsWith(pnpDeviceId, StringComparison.OrdinalIgnoreCase))
                        return (Wmi.Get<bool?>(mo, "Enable"), instance, null);
                }
            }
            return (null, null, null);
        }
        catch (Exception ex)
        {
            return (null, null, ex.Message);
        }
    }

    public static string SetAllowPowerOff(string instanceName, bool allow, bool log = true)
    {
        AdminHelper.RequireAdmin();
        using var mo = Wmi.Query(Wmi.WmiRoot, $"SELECT * FROM MSPower_DeviceEnable WHERE InstanceName='{Wmi.Escape(instanceName)}'").FirstOrDefault()
            ?? throw new InvalidOperationException(L.T("Adapter power setting not found."));
        var previous = Wmi.Get<bool?>(mo, "Enable") ?? true;
        mo["Enable"] = allow;
        mo.Put();
        if (log)
        {
            ActionLog.Add(ActionKind.AdapterPowerManagement, allow ? L.T("Allowed Windows turning off network adapter to save power") : L.T("Stopped Windows turning off network adapter to save power"),
                new() { ["instance"] = instanceName, ["previous"] = previous.ToString() });
        }
        return allow ? L.T("Windows may turn off the adapter to save power again.") : L.T("Windows will no longer turn off the adapter to save power.");
    }

    public static List<AdvancedProperty> GetPowerSavingProperties(string adapterName)
    {
        var list = new List<AdvancedProperty>();
        try
        {
            foreach (var mo in Wmi.Query(Wmi.StandardCimv2, $"SELECT Name, DisplayName, DisplayValue, RegistryKeyword, RegistryValue, ValidDisplayValues, ValidRegistryValues FROM MSFT_NetAdapterAdvancedPropertySettingData WHERE Name='{Wmi.Escape(adapterName)}'"))
            {
                using (mo)
                {
                    var display = Wmi.Str(mo, "DisplayName");
                    if (!IsPowerSavingSetting(display)) continue;
                    var current = (Wmi.Get<string[]>(mo, "RegistryValue") ?? []).FirstOrDefault() ?? "";
                    var validDisplay = Wmi.Get<string[]>(mo, "ValidDisplayValues") ?? [];
                    var validValues = Wmi.Get<string[]>(mo, "ValidRegistryValues") ?? [];
                    var (offValue, offDisplay) = FindOffValue(validDisplay, validValues);
                    list.Add(new AdvancedProperty(adapterName, display, Wmi.Str(mo, "RegistryKeyword"), Wmi.Str(mo, "DisplayValue"), current, offValue, offDisplay));
                }
            }
        }
        catch { /* not supported by this driver */ }
        return list;
    }

    public static (string? value, string? display) FindOffValue(IReadOnlyList<string> displayValues, IReadOnlyList<string> registryValues)
    {
        for (int i = 0; i < Math.Min(displayValues.Count, registryValues.Count); i++)
        {
            var d = displayValues[i];
            if (d.Equals("Disabled", StringComparison.OrdinalIgnoreCase) || d.Equals("Off", StringComparison.OrdinalIgnoreCase) || d.Equals("Disable", StringComparison.OrdinalIgnoreCase))
                return (registryValues[i], d);
        }
        return (null, null);
    }

    public static async Task<string> SetAdvancedPropertyAsync(string adapter, string keyword, string value, string displayName, bool log = true, string? previousValue = null)
    {
        AdminHelper.RequireAdmin();
        var result = await CommandRunner.RunPowerShellAsync(
            $"Set-NetAdapterAdvancedProperty -Name {CommandRunner.PsQuote(adapter)} -RegistryKeyword {CommandRunner.PsQuote(keyword)} -RegistryValue {CommandRunner.PsQuote(value)} -NoRestart:$false");
        if (result.ExitCode != 0) throw new InvalidOperationException(result.Combined);
        if (log)
        {
            ActionLog.Add(ActionKind.AdapterAdvancedProperty, L.F("Changed \"{0}\" on {1}", displayName, adapter),
                new() { ["adapter"] = adapter, ["keyword"] = keyword, ["previous"] = previousValue ?? "", ["display"] = displayName });
        }
        return L.F("\"{0}\" updated. Ethernet may take a few seconds to reconnect.", displayName);
    }

    public static string EnableAdapter(string guid, string name)
    {
        AdminHelper.RequireAdmin();
        using var mo = Wmi.Query(Wmi.Cimv2, $"SELECT * FROM Win32_NetworkAdapter WHERE GUID='{Wmi.Escape(guid)}'").FirstOrDefault()
            ?? throw new InvalidOperationException(L.T("Adapter not found."));
        var code = Convert.ToInt32(mo.InvokeMethod("Enable", null));
        if (code != 0) throw new InvalidOperationException(L.F("Windows could not enable the adapter (code {0}).", code));
        ActionLog.Add(ActionKind.AdapterEnable, L.F("Re-enabled network adapter {0}", name));
        return L.F("\"{0}\" enabled.", name);
    }

    public static async Task<string> FlushDnsAsync()
    {
        var r = await CommandRunner.RunAsync("ipconfig.exe", "/flushdns");
        if (r.ExitCode != 0) throw new InvalidOperationException(r.Combined);
        ActionLog.Add(ActionKind.FlushDns, L.T("Flushed DNS cache"));
        return L.T("DNS cache cleared.");
    }

    public static async Task<string> RenewIpAsync()
    {
        AdminHelper.RequireAdmin();
        var r = await CommandRunner.RunAsync("ipconfig.exe", "/renew", timeout: TimeSpan.FromMinutes(2));
        ActionLog.Add(ActionKind.RenewIp, L.T("Renewed IP address"));
        if (r.ExitCode != 0) throw new InvalidOperationException(r.Combined);
        return L.T("IP address renewed.");
    }

    // ---------- Event history ----------

    public static List<LinkEvent> GetLinkEvents(IEnumerable<AdapterInfo> adapters, int days)
    {
        var providers = adapters.Select(a => a.ServiceName).Where(s => !string.IsNullOrEmpty(s))
            .Concat(["Microsoft-Windows-NDIS", "NDIS"]).Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(p => $"@Name='{p}'");
        var ms = (long)TimeSpan.FromDays(days).TotalMilliseconds;
        var xpath = $"*[System[Provider[{string.Join(" or ", providers)}] and TimeCreated[timediff(@SystemTime) <= {ms}]]]";
        var list = new List<LinkEvent>();
        try
        {
            using var reader = new EventLogReader(new EventLogQuery("System", PathType.LogName, xpath) { ReverseDirection = true });
            for (var e = reader.ReadEvent(); e is not null && list.Count < 300; e = reader.ReadEvent())
            {
                using (e)
                {
                    string message;
                    try { message = e.FormatDescription() ?? ""; }
                    catch { message = ""; }
                    list.Add(new LinkEvent(e.TimeCreated ?? DateTime.MinValue, e.ProviderName, e.Id, FirstLine(message)));
                }
            }
        }
        catch (Exception ex)
        {
            list.Add(new LinkEvent(DateTime.Now, "PC Health Tool", 0, L.F("Could not read the event log: {0}", ex.Message)));
        }
        return list;
    }

    private static string FirstLine(string s) => WhitespaceRegex().Replace(s.Split('\n')[0], " ").Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    // ---------- Helpers ----------

    public static async Task<(int received, double avgMs)> PingManyAsync(string host, int count)
    {
        using var ping = new Ping();
        int received = 0;
        long total = 0;
        for (int i = 0; i < count; i++)
        {
            try
            {
                var reply = await ping.SendPingAsync(host, 1000);
                if (reply.Status == IPStatus.Success)
                {
                    received++;
                    total += reply.RoundtripTime;
                }
            }
            catch { /* counts as lost */ }
        }
        return (received, received == 0 ? 0 : total / (double)received);
    }

    private static async Task<bool> CheckInternetAsync()
    {
        try
        {
            // Windows' own connectivity-check endpoint.
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var text = await http.GetStringAsync("http://www.msftconnecttest.com/connecttest.txt");
            return text.Contains("Microsoft Connect Test");
        }
        catch
        {
            return false;
        }
    }

    private static string? GetProxy()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings");
        if (key?.GetValue("ProxyEnable") is int enabled && enabled == 1)
            return key.GetValue("ProxyServer")?.ToString() ?? L.T("(unknown)");
        return null;
    }
}
