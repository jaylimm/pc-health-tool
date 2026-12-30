using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using PcHealthTool.Models;
using PcHealthTool.Services;

namespace PcHealthTool.Views;

internal static class Ui
{
    public static bool Confirm(string title, string message, RiskLevel risk = RiskLevel.Low) =>
        MessageBox.Show(message + Environment.NewLine + Environment.NewLine + L.F("Risk: {0}. Continue?", Finding.RiskText(risk)), title,
            MessageBoxButton.YesNo, risk >= RiskLevel.Medium ? MessageBoxImage.Warning : MessageBoxImage.Question) == MessageBoxResult.Yes;

    /// <summary>Asks before opening a Windows tool that can do damage. "No" is the default answer.</summary>
    public static bool ConfirmRiskyTool(string name, string warning) =>
        MessageBox.Show(warning + Environment.NewLine + Environment.NewLine + L.T("Only continue if you know exactly what you want to change. Open it anyway?"),
            L.F("Open {0}?", name), MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

    public static void Info(string message, string title = "PC Health Tool") =>
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public static void Error(string message, string? title = null) =>
        MessageBox.Show(message, title ?? L.T("Couldn't complete the action"), MessageBoxButton.OK, MessageBoxImage.Warning);

    /// <summary>Checks admin rights and offers to restart elevated if they're missing. Returns true when allowed to continue.</summary>
    public static bool EnsureAdmin(string what)
    {
        if (AdminHelper.IsAdmin) return true;
        var answer = MessageBox.Show(L.F("{0} needs administrator rights.{1}{1}Restart PC Health Tool as administrator now?", what, Environment.NewLine),
            L.T("Administrator needed"), MessageBoxButton.YesNo, MessageBoxImage.Information);
        if (answer == MessageBoxResult.Yes && AdminHelper.RestartAsAdmin()) Application.Current.Shutdown();
        return false;
    }

    public static async Task<bool> RunAsync(Func<Task<string>> action)
    {
        try
        {
            var message = await action();
            if (!string.IsNullOrWhiteSpace(message)) Info(message, L.T("Done"));
            return true;
        }
        catch (Exception ex)
        {
            Error(ex.Message);
            return false;
        }
    }

    public static void Open(string target)
    {
        const int cancelledByUser = 1223;
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
        catch (Win32Exception ex) when (ex.NativeErrorCode == cancelledByUser) { /* said no to the administrator prompt */ }
        catch (Exception ex) { Error(ex.Message); }
    }
}

/// <summary>Latest findings from each page that scans, used by Home and the HTML report export.</summary>
internal static class FindingsStore
{
    private static readonly SortedDictionary<AppPage, IReadOnlyList<Finding>> Latest = [];

    public static event Action<AppPage>? Changed;

    public static void Set(AppPage page, IReadOnlyList<Finding> findings)
    {
        foreach (var f in findings) f.Page = page;
        Latest[page] = findings;
        Changed?.Invoke(page);
    }

    public static IReadOnlyList<Finding> For(AppPage page) => Latest.GetValueOrDefault(page) ?? [];

    public static List<Finding> All() => Latest.Values.SelectMany(f => f).ToList();
}
