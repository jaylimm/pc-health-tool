using System.ComponentModel;
using PcHealthTool.Models;

namespace PcHealthTool.Services;

public enum ProcessSort { CpuHighToLow, CpuLowToHigh, MemoryHighToLow, MemoryLowToHigh, NameAToZ, NameZToA, MostProcesses }

public enum ProcessShow { All, CanEnd, Protected, QuietList, UsingCpu }

public enum StatusFilter { All, Enabled, Disabled }

public enum StartupSort { TypeThenName, NameAToZ, NameZToA, EnabledFirst, DisabledFirst, Publisher }

public enum DriverShow { FlaggedOrImportant, FlaggedOnly, ImportantOnly, All }

public enum DriverSort { OldestFirst, NewestFirst, NameAToZ, Class, Provider }

public enum HistoryShow { All, CanUndo, Undone, CannotUndo }

/// <summary>Pure filter/sort rules for the list views, kept out of the UI so they can be tested.</summary>
public static class ListFilters
{
    public const double ActiveCpuThreshold = 0.5;

    public static SortDescription[] ProcessSortDescriptions(ProcessSort sort) => sort switch
    {
        ProcessSort.CpuLowToHigh => [Asc(nameof(ProcessGroup.CpuPercent)), Asc(nameof(ProcessGroup.MemoryMb))],
        ProcessSort.MemoryHighToLow => [Desc(nameof(ProcessGroup.MemoryMb)), Desc(nameof(ProcessGroup.CpuPercent))],
        ProcessSort.MemoryLowToHigh => [Asc(nameof(ProcessGroup.MemoryMb)), Asc(nameof(ProcessGroup.CpuPercent))],
        ProcessSort.NameAToZ => [Asc(nameof(ProcessGroup.Name))],
        ProcessSort.NameZToA => [Desc(nameof(ProcessGroup.Name))],
        ProcessSort.MostProcesses => [Desc(nameof(ProcessGroup.Count)), Desc(nameof(ProcessGroup.MemoryMb))],
        _ => [Desc(nameof(ProcessGroup.CpuPercent)), Desc(nameof(ProcessGroup.MemoryMb))],
    };

    public static bool ProcessMatches(ProcessGroup g, ProcessShow show, string query, IEnumerable<string> quietList, SafetyLevel? safety = null)
    {
        bool shown = show switch
        {
            ProcessShow.CanEnd => !g.IsProtected,
            ProcessShow.Protected => g.IsProtected,
            ProcessShow.QuietList => quietList.Contains(g.Name, StringComparer.OrdinalIgnoreCase),
            ProcessShow.UsingCpu => g.CpuPercent >= ActiveCpuThreshold,
            _ => true,
        };
        return shown && (safety is null || g.Safety.Level == safety) && TextMatches(query, g.Name, g.Description, g.Path);
    }

    public static SortDescription[] StartupSortDescriptions(StartupSort sort) => sort switch
    {
        StartupSort.NameAToZ => [Asc(nameof(StartupItem.Name))],
        StartupSort.NameZToA => [Desc(nameof(StartupItem.Name))],
        StartupSort.EnabledFirst => [Desc(nameof(StartupItem.Enabled)), Asc(nameof(StartupItem.Name))],
        StartupSort.DisabledFirst => [Asc(nameof(StartupItem.Enabled)), Asc(nameof(StartupItem.Name))],
        StartupSort.Publisher => [Asc(nameof(StartupItem.Publisher)), Asc(nameof(StartupItem.Name))],
        _ => [Asc(nameof(StartupItem.Source)), Asc(nameof(StartupItem.Name))],
    };

    public static bool StartupMatches(StartupItem item, StartupSource? source, StatusFilter status, string query, SafetyLevel? safety = null)
    {
        if (source is not null && item.Source != source) return false;
        if (status == StatusFilter.Enabled && !item.Enabled) return false;
        if (status == StatusFilter.Disabled && item.Enabled) return false;
        if (safety is not null && item.Safety.Level != safety) return false;
        return TextMatches(query, item.Name, item.Command, item.Publisher, item.Location);
    }

    public static IEnumerable<DriverInfo> FilterDrivers(IEnumerable<DriverInfo> drivers, DriverShow show, string? deviceClass, string query, DriverSort sort)
    {
        var filtered = drivers.Where(d => show switch
            {
                DriverShow.FlaggedOnly => d.Flag.Length > 0,
                DriverShow.ImportantOnly => d.IsKeyDevice,
                DriverShow.All => true,
                _ => d.Flag.Length > 0 || d.IsKeyDevice,
            })
            .Where(d => string.IsNullOrEmpty(deviceClass) || d.DeviceClass.Equals(deviceClass, StringComparison.OrdinalIgnoreCase))
            .Where(d => TextMatches(query, d.DeviceName, d.Provider, d.Version, d.DeviceClass));

        return sort switch
        {
            // Undated drivers and Windows placeholder dates (not real ages) go last in both date orders.
            DriverSort.NewestFirst => filtered.OrderBy(HasNoRealDate).ThenByDescending(d => d.Date),
            DriverSort.NameAToZ => filtered.OrderBy(d => d.DeviceName, StringComparer.OrdinalIgnoreCase),
            DriverSort.Class => filtered.OrderBy(d => d.DeviceClass, StringComparer.OrdinalIgnoreCase).ThenBy(d => d.DeviceName, StringComparer.OrdinalIgnoreCase),
            DriverSort.Provider => filtered.OrderBy(d => d.Provider, StringComparer.OrdinalIgnoreCase).ThenBy(d => d.DeviceName, StringComparer.OrdinalIgnoreCase),
            _ => filtered.OrderBy(HasNoRealDate).ThenBy(d => d.Date),
        };
    }

    private static bool HasNoRealDate(DriverInfo d) => d.Date is null || DriverScanner.IsPlaceholderDate(d.Date);

    public static bool HistoryMatches(ActionLogEntry e, HistoryShow show, string query)
    {
        bool shown = show switch
        {
            HistoryShow.CanUndo => e.CanUndo,
            HistoryShow.Undone => e.Undone,
            HistoryShow.CannotUndo => !e.Undone && e.UndoData.Count == 0,
            _ => true,
        };
        return shown && TextMatches(query, e.Description);
    }

    /// <summary>Null severity means "all".</summary>
    public static IEnumerable<Finding> FilterFindings(IEnumerable<Finding> findings, Severity? severity) =>
        severity is null ? findings : findings.Where(f => f.Severity == severity);

    public static bool TextMatches(string? query, params string?[] fields)
    {
        var q = query?.Trim() ?? "";
        return q.Length == 0 || fields.Any(f => f?.Contains(q, StringComparison.OrdinalIgnoreCase) == true);
    }

    private static SortDescription Asc(string p) => new(p, ListSortDirection.Ascending);
    private static SortDescription Desc(string p) => new(p, ListSortDirection.Descending);
}
