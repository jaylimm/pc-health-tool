using System.Diagnostics;
using Microsoft.Win32;

namespace PcHealthTool.Services;

/// <summary>
/// Installs the single-file exe for the current user only (no admin): copies it to %LOCALAPPDATA%\Programs,
/// adds Start menu / desktop shortcuts and an entry in Settings → Apps so it can be uninstalled like any app.
/// </summary>
public static class AppInstaller
{
    public const string AppName = "PC Health Tool";
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\PcHealthTool";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string RunValue = "PcHealthTool";

    public static string InstallDir { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppName);
    public static string InstalledExe => Path.Combine(InstallDir, "PcHealthTool.exe");
    public static string StartMenuShortcut => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk");
    public static string DesktopShortcut => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk");

    public static string CurrentExe => Environment.ProcessPath ?? "";

    public static bool IsInstalled => File.Exists(InstalledExe);

    public static bool IsRunningInstalled => PathsEqual(CurrentExe, InstalledExe);

    public static bool HasDesktopShortcut => File.Exists(DesktopShortcut);

    /// <summary>Only the published single-file exe can be copied on its own; a dev build needs its DLLs next to it.</summary>
    public static bool CanInstallFromHere =>
        CurrentExe.Length > 0 && !File.Exists(Path.ChangeExtension(CurrentExe, ".dll"));

    public static bool PathsEqual(string a, string b) =>
        string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    /// <summary>Copies this exe into the install folder and creates shortcuts. Returns the installed exe path.</summary>
    public static string Install(bool desktopShortcut)
    {
        if (!CanInstallFromHere) throw new InvalidOperationException(L.T("Install from the published PcHealthTool.exe (this is a developer build)."));
        Directory.CreateDirectory(InstallDir);
        if (!IsRunningInstalled) File.Copy(CurrentExe, InstalledExe, overwrite: true);

        CreateShortcut(StartMenuShortcut, InstalledExe);
        if (desktopShortcut) CreateShortcut(DesktopShortcut, InstalledExe);

        using (var key = Registry.CurrentUser.CreateSubKey(UninstallKey, writable: true))
        {
            key.SetValue("DisplayName", AppName);
            key.SetValue("DisplayIcon", InstalledExe + ",0");
            key.SetValue("Publisher", "jaylimm");
            key.SetValue("InstallLocation", InstallDir);
            key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            key.SetValue("UninstallString", $"\"{InstalledExe}\" --uninstall");
            key.SetValue("URLInfoAbout", "https://github.com/jaylimm/pc-health-tool");
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
        RefreshRegistration();

        // "Start with Windows" should launch the installed copy, not the old download.
        using (var run = Registry.CurrentUser.OpenSubKey(RunKey, writable: true))
        {
            if (run?.GetValue(RunValue) is string)
                run.SetValue(RunValue, $"\"{InstalledExe}\" --tray");
        }
        return InstalledExe;
    }

    /// <summary>Updates the version and size shown in Settings → Apps (after an install or update).</summary>
    public static void RefreshRegistration(string? version = null)
    {
        using var key = Registry.CurrentUser.OpenSubKey(UninstallKey, writable: true);
        if (key is null || !File.Exists(InstalledExe)) return;
        key.SetValue("DisplayVersion", version ?? typeof(AppInstaller).Assembly.GetName().Version?.ToString(3) ?? "");
        key.SetValue("EstimatedSize", (int)(new FileInfo(InstalledExe).Length / 1024), RegistryValueKind.DWord);
    }

    public static void SetDesktopShortcut(bool on)
    {
        if (on) CreateShortcut(DesktopShortcut, IsInstalled ? InstalledExe : CurrentExe);
        else if (File.Exists(DesktopShortcut)) File.Delete(DesktopShortcut);
    }

    /// <summary>Removes shortcuts, the Apps entry and the auto-start entry, then deletes the install folder once this process exits.</summary>
    public static void Uninstall(bool deleteData)
    {
        foreach (var lnk in new[] { StartMenuShortcut, DesktopShortcut })
            if (File.Exists(lnk)) File.Delete(lnk);
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, throwOnMissingSubKey: false);
        using (var run = Registry.CurrentUser.OpenSubKey(RunKey, writable: true))
            run?.DeleteValue(RunValue, throwOnMissingValue: false);

        var targets = new List<string> { InstallDir };
        if (deleteData) targets.Add(AppPaths.DataDir);
        // The running exe can't delete itself, so a hidden PowerShell waits for this process to exit first.
        var removes = string.Join("; ", targets.Select(t => $"Remove-Item -LiteralPath '{t.Replace("'", "''")}' -Recurse -Force -ErrorAction SilentlyContinue"));
        var script = $"Wait-Process -Id {Environment.ProcessId} -Timeout 600 -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 500; {removes}";
        Process.Start(new ProcessStartInfo("powershell.exe")
        {
            ArgumentList = { "-NoProfile", "-NonInteractive", "-WindowStyle", "Hidden", "-Command", script },
            CreateNoWindow = true,
            UseShellExecute = false,
            WorkingDirectory = Path.GetTempPath(),
        });
    }

    private static void CreateShortcut(string lnkPath, string target)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException(L.T("Windows Script Host is not available."));
        dynamic shell = Activator.CreateInstance(shellType)!;
        try
        {
            dynamic link = shell.CreateShortcut(lnkPath);
            link.TargetPath = target;
            link.WorkingDirectory = Path.GetDirectoryName(target);
            link.IconLocation = target + ",0";
            link.Description = L.T("Diagnose Ethernet drops, drivers, startup apps and PC health");
            link.Save();
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
        }
    }
}
