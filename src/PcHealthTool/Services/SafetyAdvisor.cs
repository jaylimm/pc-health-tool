using PcHealthTool.Models;

namespace PcHealthTool.Services;

public enum SafetyLevel { Safe, Caution, Avoid, Locked }

/// <summary>How risky it is to end/disable something, with a plain-language reason.</summary>
public sealed record SafetyInfo(SafetyLevel Level, string Reason)
{
    public string Label => Level switch
    {
        SafetyLevel.Safe => L.T("Safe"),
        SafetyLevel.Caution => L.T("Caution"),
        SafetyLevel.Avoid => L.T("Avoid"),
        _ => L.T("Locked"),
    };

    public string Foreground => Level switch
    {
        SafetyLevel.Safe => "#2F6B4F",
        SafetyLevel.Caution => "#8A5A00",
        SafetyLevel.Avoid => "#A1302A",
        _ => "#6B6658",
    };

    public string Background => Level switch
    {
        SafetyLevel.Safe => "#DCEBE1",
        SafetyLevel.Caution => "#FBEFD5",
        SafetyLevel.Avoid => "#F9DEDC",
        _ => "#ECE9E1",
    };

    public RiskLevel Risk => Level switch
    {
        SafetyLevel.Safe => RiskLevel.Low,
        SafetyLevel.Caution => RiskLevel.Medium,
        _ => RiskLevel.High,
    };
}

/// <summary>
/// Keyword rules that label processes and startup items as Safe / Caution / Avoid / Locked.
/// They're deliberately conservative: when unsure, an item gets a warning rather than "Safe".
/// </summary>
public static class SafetyAdvisor
{
    private static readonly string[] SecurityKeywords =
    [
        "defender", "antivirus", "anti-virus", "antimalware", "securityhealth", "windows security", "crowdstrike", "csfalcon",
        "sentinelone", "sentinel agent", "sophos", "mcafee", "norton", "symantec", "kaspersky", "avast", "avg ", "bitdefender",
        "eset spol", "ekrn", "malwarebytes", "trend micro", "carbon black", "cylance", "webroot", "proofpoint", "bigfix", "tanium", "intune",
    ];

    private static readonly string[] VpnKeywords =
    [
        "vpn", "globalprotect", "pangp", "anyconnect", "cisco secure", "zscaler", "forticlient", "wireguard", "openvpn", "nordvpn",
        "expressvpn", "tailscale",
    ];

    // Laptop/hardware makers whose helpers often control hotkeys, audio, touchpad, battery or graphics.
    private static readonly string[] HardwareKeywords =
    [
        "realtek", "nvidia", "advanced micro devices", "amd software", "radeon", "intel corporation", "intel(r)", "synaptics", "elan microelectronics", "elantech", "dolby", "waves audio", "maxxaudio",
        "conexant", "logitech", "lenovo", "dell inc", "dell technologies", "hp inc", "hewlett", "asustek", "acer incorporated", "micro-star", "razer", "bluetooth", "audio",
        "touchpad", "thunderbolt", "rtkaud", "igfx", "nahimic",
    ];

    public static SafetyInfo ForProcess(string name, string description, string path, string? protectedReason)
    {
        if (protectedReason is not null) return new(SafetyLevel.Locked, L.F("Protected: {0}.", protectedReason));
        var text = $"{name} {description} {path}";
        if (ContainsAny(text, SecurityKeywords))
            return new(SafetyLevel.Avoid, L.T("Security or device-management software. Ending it can leave the PC unprotected, and it usually restarts itself."));
        if (name.Equals("explorer", StringComparison.OrdinalIgnoreCase))
            return new(SafetyLevel.Caution, L.T("Runs the taskbar, Start menu and desktop. They disappear for a moment until Windows restarts it."));
        if (ContainsAny(text, VpnKeywords))
            return new(SafetyLevel.Caution, L.T("VPN software. Ending it can disconnect you from work or private networks."));
        if (IsWindowsPath(path))
            return new(SafetyLevel.Caution, L.T("Part of Windows. Usually harmless to end, but a Windows feature may stop working until you sign in again."));
        if (ContainsAny(text, HardwareKeywords))
            return new(SafetyLevel.Caution, L.T("Hardware or driver helper. Hotkeys, audio, touchpad or graphics features may stop working until restart."));
        return new(SafetyLevel.Safe, L.T("Ending it just closes the app. Unsaved work in it is lost."));
    }

    public static SafetyInfo ForStartupItem(StartupItem item)
    {
        if (item.IsLocked)
            return new(SafetyLevel.Locked, item.Source == StartupSource.Service
                ? L.T("Microsoft/Windows service. Protected and can't be changed here.")
                : L.T("Controlled by a policy. Can't be changed here."));

        var text = $"{item.Name} {item.Publisher} {item.Command}";
        if (ContainsAny(text, SecurityKeywords))
            return new(SafetyLevel.Avoid, L.T("Security or device-management software. Disabling it can leave the PC unprotected or break work access."));
        if (item.IsMicrosoft && item.Source is StartupSource.ScheduledTask or StartupSource.Service)
            return new(SafetyLevel.Avoid, L.T("Windows maintenance component. Disabling it can stop updates, backups or repairs."));
        if (ContainsAny(text, VpnKeywords))
            return new(SafetyLevel.Caution, L.T("VPN software. It won't connect automatically; you'll have to start it yourself."));
        if (ContainsAny(text, HardwareKeywords))
            return new(SafetyLevel.Caution, L.T("Hardware or driver helper. Hotkeys, audio, touchpad, battery or graphics features may stop working."));
        if (item.Source == StartupSource.Service)
            return new(SafetyLevel.Caution, L.T("Other apps may depend on this service. Setting it to Manual is usually fine; they can still start it."));
        if (item.Source == StartupSource.ScheduledTask && text.Contains("update", StringComparison.OrdinalIgnoreCase))
            return new(SafetyLevel.Caution, L.T("Updater. The app will stop updating itself, which can leave security fixes uninstalled."));
        return new(SafetyLevel.Safe, L.T("Only stops it starting automatically. You can still open it yourself."));
    }

    private static bool ContainsAny(string text, string[] keywords) =>
        keywords.Any(k => text.Contains(k, StringComparison.OrdinalIgnoreCase));

    private static bool IsWindowsPath(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        var windir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        return path.StartsWith(windir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}
