using System.Diagnostics;
using System.Text.RegularExpressions;

namespace PcHealthTool.Services;

/// <summary>Overall GPU use, measured the way Task Manager does: the busiest GPU engine across all apps.</summary>
public sealed partial class GpuMonitor
{
    private PerformanceCounterCategory? _category;
    private Dictionary<string, CounterSample> _previous = [];
    private bool _unavailable;

    public static string Names { get; } = LoadNames();

    /// <summary>Returns GPU use in percent, or null on the first call or when Windows has no GPU counters. Slow on the first call; run off the UI thread.</summary>
    public double? Sample()
    {
        if (_unavailable) return null;
        try
        {
            _category ??= new PerformanceCounterCategory("GPU Engine");
            var data = _category.ReadCategory()["Utilization Percentage"];
            if (data is null) return null;

            var current = new Dictionary<string, CounterSample>(data.Count);
            var values = new List<(string, double)>(data.Count);
            foreach (InstanceData instance in data.Values)
            {
                current[instance.InstanceName] = instance.Sample;
                if (_previous.TryGetValue(instance.InstanceName, out var old))
                    values.Add((instance.InstanceName, CounterSample.Calculate(old, instance.Sample)));
            }
            bool first = _previous.Count == 0;
            _previous = current;
            return first ? null : Aggregate(values);
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            _unavailable = true;
            return null;
        }
    }

    /// <summary>Adds up each engine's use across apps, then takes the busiest engine (0–100).</summary>
    public static double Aggregate(IEnumerable<(string Instance, double Percent)> values)
    {
        var engines = new Dictionary<string, double>();
        foreach (var (instance, percent) in values)
        {
            var m = EngineKey().Match(instance);
            if (!m.Success || double.IsNaN(percent)) continue;
            var key = m.Value;
            engines[key] = engines.GetValueOrDefault(key) + percent;
        }
        return engines.Count == 0 ? 0 : Math.Clamp(engines.Values.Max(), 0, 100);
    }

    private static string LoadNames()
    {
        try
        {
            var names = Wmi.Query(Wmi.Cimv2, "SELECT Name FROM Win32_VideoController")
                .Select(o => { using (o) return Wmi.Str(o, "Name"); })
                .Where(n => n.Length > 0).ToList();
            return names.Count > 0 ? string.Join(", ", names) : L.T("Graphics card");
        }
        catch
        {
            return L.T("Graphics card");
        }
    }

    // "pid_1234_luid_0x00000000_0x0002368B_phys_0_eng_0_engtype_3D" → "luid_0x00000000_0x0002368B_phys_0_eng_0"
    [GeneratedRegex(@"luid_0x[0-9a-fA-F]+_0x[0-9a-fA-F]+_phys_\d+_eng_\d+")]
    private static partial Regex EngineKey();
}
