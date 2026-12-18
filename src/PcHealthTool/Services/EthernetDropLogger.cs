using System.Net.NetworkInformation;
using Microsoft.Win32;

namespace PcHealthTool.Services;

/// <summary>One logged link change. Event/Details stay English (CSV file, tray matching); use EventText/DetailsText for display.</summary>
public sealed record DropLogEntry(DateTime Time, string Adapter, string Event, string Details)
{
    public string EventText => DisplayEvent(Event);

    public string DetailsText
    {
        get
        {
            if (Details == "initial state") return L.T("initial state");
            if (Details.StartsWith("was: ", StringComparison.Ordinal))
            {
                var parts = Details["was: ".Length..].Split(" · ");
                if (parts.Length == 3) return L.F("was: {0} · {1} · {2}", DisplayEvent(parts[0]), DisplayDetail(parts[1]), DisplayDetail(parts[2]));
            }
            return Details;
        }
    }

    private static string DisplayEvent(string e) => e switch
    {
        "Logger started" => L.T("Logger started"),
        "Logger stopped" => L.T("Logger stopped"),
        "PC woke from sleep" => L.T("PC woke from sleep"),
        "PC going to sleep" => L.T("PC going to sleep"),
        "Adapter disabled" => L.T("Adapter disabled"),
        "Auto re-enabled" => L.T("Auto re-enabled"),
        "Auto re-enable failed" => L.T("Auto re-enable failed"),
        "Logger error" => L.T("Logger error"),
        _ when e.StartsWith("Connected ", StringComparison.Ordinal) && e.EndsWith(" Mbps", StringComparison.Ordinal) => L.F("Connected {0} Mbps", e["Connected ".Length..^" Mbps".Length]),
        _ when e.StartsWith("No link (", StringComparison.Ordinal) && e.EndsWith(')') => L.F("No link ({0})", e["No link (".Length..^1]),
        _ => e,
    };

    private static string DisplayDetail(string d) => d switch
    {
        "within 2 min of waking from sleep" => L.T("within 2 min of waking from sleep"),
        "while PC was in use" => L.T("while PC was in use"),
        "on battery" => L.T("on battery"),
        "plugged in" => L.T("plugged in"),
        _ => d,
    };
}

/// <summary>Watches the Ethernet adapter(s) in the background and records every link change to a CSV file.</summary>
public sealed class EthernetDropLogger : IDisposable
{
    private readonly Dictionary<string, (string name, string state)> _tracked = new(StringComparer.OrdinalIgnoreCase);
    private System.Threading.Timer? _timer;
    private DateTime _lastAdapterRefresh = DateTime.MinValue;
    private DateTime _lastResume = DateTime.MinValue;
    private int _busy;
    private static readonly object FileLock = new();

    public event Action<DropLogEntry>? Logged;
    public bool IsRunning => _timer is not null;

    public void Start()
    {
        if (_timer is not null) return;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        _tracked.Clear();
        _lastAdapterRefresh = DateTime.MinValue;
        Write(new DropLogEntry(DateTime.Now, "-", "Logger started", ""));
        _timer = new System.Threading.Timer(_ => Poll(), null, TimeSpan.Zero, TimeSpan.FromSeconds(2));
    }

    public void Stop()
    {
        if (_timer is null) return;
        _timer.Dispose();
        _timer = null;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        Write(new DropLogEntry(DateTime.Now, "-", "Logger stopped", ""));
    }

    public void Dispose() => Stop();

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            _lastResume = DateTime.Now;
            Write(new DropLogEntry(DateTime.Now, "-", "PC woke from sleep", ""));
        }
        else if (e.Mode == PowerModes.Suspend)
        {
            Write(new DropLogEntry(DateTime.Now, "-", "PC going to sleep", ""));
        }
    }

    private void Poll()
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        try
        {
            if (DateTime.Now - _lastAdapterRefresh > TimeSpan.FromMinutes(1))
            {
                _lastAdapterRefresh = DateTime.Now;
                foreach (var a in NetworkDiagnostics.GetAdapters().Where(a => a.IsEthernet))
                {
                    if (!_tracked.ContainsKey(a.Id))
                        _tracked[a.Id] = (a.Name, "");
                }
            }

            var interfaces = NetworkInterface.GetAllNetworkInterfaces().ToDictionary(n => n.Id, StringComparer.OrdinalIgnoreCase);
            foreach (var (id, (name, previous)) in _tracked.ToList())
            {
                var state = interfaces.TryGetValue(id, out var ni)
                    ? ni.OperationalStatus == OperationalStatus.Up ? $"Connected {ni.Speed / 1_000_000} Mbps" : $"No link ({ni.OperationalStatus})"
                    : "Adapter disabled";
                if (state == previous) continue;
                _tracked[id] = (name, state);

                var wake = DateTime.Now - _lastResume < TimeSpan.FromMinutes(2) ? "within 2 min of waking from sleep" : "while PC was in use";
                var power = PowerSourceText();
                var details = string.IsNullOrEmpty(previous) ? "initial state" : $"was: {previous} · {wake} · {power}";
                Write(new DropLogEntry(DateTime.Now, name, state, details));

                if (state == "Adapter disabled" && !string.IsNullOrEmpty(previous) && AppSettings.Current.AutoReEnableAdapter && AdminHelper.IsAdmin)
                {
                    try
                    {
                        NetworkDiagnostics.EnableAdapter(id, name);
                        Write(new DropLogEntry(DateTime.Now, name, "Auto re-enabled", ""));
                    }
                    catch (Exception ex)
                    {
                        Write(new DropLogEntry(DateTime.Now, name, "Auto re-enable failed", ex.Message));
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Write(new DropLogEntry(DateTime.Now, "-", "Logger error", ex.Message));
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private static string PowerSourceText()
    {
        var status = System.Windows.Forms.SystemInformation.PowerStatus;
        return status.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline ? "on battery" : "plugged in";
    }

    private void Write(DropLogEntry entry)
    {
        try
        {
            lock (FileLock)
            {
                bool newFile = !File.Exists(AppPaths.EthernetLogFile);
                using var writer = File.AppendText(AppPaths.EthernetLogFile);
                if (newFile) writer.WriteLine("Time,Adapter,Event,Details");
                writer.WriteLine(string.Join(",", new[] { entry.Time.ToString("yyyy-MM-dd HH:mm:ss"), entry.Adapter, entry.Event, entry.Details }.Select(Csv)));
            }
        }
        catch { /* never crash the background logger */ }
        Logged?.Invoke(entry);
    }

    private static string Csv(string value) => value.Contains(',') || value.Contains('"') ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;

    public static List<DropLogEntry> ReadRecent(int max)
    {
        var list = new List<DropLogEntry>();
        if (!File.Exists(AppPaths.EthernetLogFile)) return list;
        try
        {
            foreach (var line in File.ReadLines(AppPaths.EthernetLogFile).Skip(1).Reverse().Take(max))
            {
                var parts = ParseCsvLine(line);
                if (parts.Count >= 4 && DateTime.TryParse(parts[0], out var t))
                    list.Add(new DropLogEntry(t, parts[1], parts[2], parts[3]));
            }
        }
        catch { /* unreadable log */ }
        return list;
    }

    public static List<string> ParseCsvLine(string line)
    {
        var result = new List<string>();
        var current = new System.Text.StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { current.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else current.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { result.Add(current.ToString()); current.Clear(); }
            else current.Append(c);
        }
        result.Add(current.ToString());
        return result;
    }
}
