using PcHealthTool.Services;

namespace PcHealthTool.Models;

/// <summary>The app's pages, in sidebar order.</summary>
public enum AppPage { Home, Processes, Startup, Network, Drivers, Health, History, Settings }

public static class AppPages
{
    public static string Title(this AppPage page) => page switch
    {
        AppPage.Home => L.T("Home"),
        AppPage.Processes => L.T("Processes"),
        AppPage.Startup => L.T("Startup & background"),
        AppPage.Network => L.T("Network"),
        AppPage.Drivers => L.T("Drivers"),
        AppPage.Health => L.T("Health check"),
        AppPage.History => L.T("Change history"),
        AppPage.Settings => L.T("Settings"),
        _ => throw new ArgumentOutOfRangeException(nameof(page)),
    };

    public static string Subtitle(this AppPage page) => page switch
    {
        AppPage.Home => L.T("Find a problem, or let the app look for one."),
        AppPage.Processes => L.T("Live view of running apps — sort, filter and end the ones you don't need."),
        AppPage.Startup => L.T("Everything that launches apps without you opening them."),
        AppPage.Network => L.T("Diagnose Ethernet drops, test connection quality and log disconnects."),
        AppPage.Drivers => L.T("Find device problems and outdated drivers. Nothing is installed automatically."),
        AppPage.Health => L.T("Read-only checks of storage, disks, crashes, updates and boot time."),
        AppPage.History => L.T("Every change this app made, with undo."),
        AppPage.Settings => L.T("Appearance, text size and behaviour."),
        _ => throw new ArgumentOutOfRangeException(nameof(page)),
    };
}
