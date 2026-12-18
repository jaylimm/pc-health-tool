using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using PcHealthTool.Models;

namespace PcHealthTool.Services;

public enum ActionKind
{
    EndTask,
    RegistryStartup,
    StoreAppStartup,
    ScheduledTask,
    ServiceStartType,
    AdapterPowerManagement,
    AdapterAdvancedProperty,
    AdapterEnable,
    FlushDns,
    RenewIp,
}

public sealed class ActionLogEntry : ObservableObject
{
    private bool _undone;

    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime Time { get; set; } = DateTime.Now;
    public ActionKind Kind { get; set; }
    public string Description { get; set; } = "";
    public Dictionary<string, string> UndoData { get; set; } = [];

    public bool Undone
    {
        get => _undone;
        set
        {
            if (Set(ref _undone, value))
            {
                OnPropertyChanged(nameof(CanUndo));
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    [JsonIgnore] public bool CanUndo => !Undone && UndoData.Count > 0;
    [JsonIgnore] public string StatusText => Undone ? L.T("Undone") : UndoData.Count > 0 ? L.T("Can undo") : L.T("Cannot be undone");
}

/// <summary>Every change the app makes is recorded here so it can be reviewed and, where possible, undone.</summary>
public static class ActionLog
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public static ObservableCollection<ActionLogEntry> Entries { get; } = Load();

    private static ObservableCollection<ActionLogEntry> Load()
    {
        try
        {
            if (File.Exists(AppPaths.ActionLogFile))
                return JsonSerializer.Deserialize<ObservableCollection<ActionLogEntry>>(File.ReadAllText(AppPaths.ActionLogFile), JsonOptions) ?? [];
        }
        catch
        {
            // A corrupt log starts fresh rather than blocking the app.
        }
        return [];
    }

    public static void Add(ActionKind kind, string description, Dictionary<string, string>? undoData = null)
    {
        var entry = new ActionLogEntry { Kind = kind, Description = description, UndoData = undoData ?? [] };
        OnUi(() =>
        {
            Entries.Insert(0, entry);
            Save();
        });
    }

    public static void Save()
    {
        try { File.WriteAllText(AppPaths.ActionLogFile, JsonSerializer.Serialize(Entries, JsonOptions)); }
        catch { /* logging must never crash the app */ }
    }

    public static async Task<string> UndoAsync(ActionLogEntry entry)
    {
        if (!entry.CanUndo) return L.T("This action cannot be undone.");
        var d = entry.UndoData;
        string result = entry.Kind switch
        {
            ActionKind.RegistryStartup => StartupManager.RestoreApprovedValue(d["hive"], d["key"], d["value"], d["previous"]),
            ActionKind.StoreAppStartup => StartupManager.SetStoreAppState(d["key"], int.Parse(d["previous"]), log: false),
            ActionKind.ScheduledTask => await Task.Run(() => StartupManager.SetTaskEnabled(d["path"], bool.Parse(d["previous"]), log: false)),
            ActionKind.ServiceStartType => await Task.Run(() => StartupManager.ChangeServiceStartMode(d["name"], d["previous"], log: false)),
            ActionKind.AdapterPowerManagement => await Task.Run(() => NetworkDiagnostics.SetAllowPowerOff(d["instance"], bool.Parse(d["previous"]), log: false)),
            ActionKind.AdapterAdvancedProperty => await NetworkDiagnostics.SetAdvancedPropertyAsync(d["adapter"], d["keyword"], d["previous"], d["display"], log: false),
            _ => L.T("This action cannot be undone."),
        };
        entry.Undone = true;
        Save();
        return result;
    }

    private static void OnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess()) action();
        else dispatcher.Invoke(action);
    }
}
