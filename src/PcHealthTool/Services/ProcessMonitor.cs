using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using PcHealthTool.Models;

namespace PcHealthTool.Services;

public sealed class ProcessGroup : ObservableObject
{
    private int _count;
    private double _cpu;
    private double _memoryMb;
    private string _description = "";
    private string _path = "";
    private System.Windows.Media.ImageSource? _icon;

    public required string Name { get; init; }
    public List<int> Pids { get; set; } = [];

    public int Count { get => _count; set => Set(ref _count, value); }
    public double CpuPercent { get => _cpu; set => Set(ref _cpu, value); }
    public double MemoryMb { get => _memoryMb; set => Set(ref _memoryMb, value); }
    public string Description { get => _description; set { if (Set(ref _description, value)) OnPropertyChanged(nameof(Safety)); } }
    public string Path { get => _path; set { if (Set(ref _path, value)) OnPropertyChanged(nameof(Safety)); } }
    public System.Windows.Media.ImageSource? Icon { get => _icon; set => Set(ref _icon, value); }

    public string? ProtectedReason => ProtectedProcesses.Reason(Name);
    public bool IsProtected => ProtectedReason is not null;
    public string ProtectedText => IsProtected ? L.T("Protected") : "";
    public SafetyInfo Safety => SafetyAdvisor.ForProcess(Name, Description, Path, ProtectedReason);
}

public sealed record ProcessGroupSample(string Name, int Count, double CpuPercent, double MemoryMb, List<int> Pids, string Path, string Description);

public sealed record SystemUsage(double CpuPercent, double MemoryUsedGb, double MemoryTotalGb)
{
    public double MemoryPercent => MemoryTotalGb <= 0 ? 0 : MemoryUsedGb / MemoryTotalGb * 100;
}

public static class ProtectedProcesses
{
    private static readonly Dictionary<string, string> Reasons = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Idle"] = L.T("Windows kernel"),
        ["System"] = L.T("Windows kernel"),
        ["Registry"] = L.T("Windows kernel"),
        ["Secure System"] = L.T("Windows kernel"),
        ["Memory Compression"] = L.T("Windows memory manager"),
        ["smss"] = L.T("Windows session manager"),
        ["csrss"] = L.T("Critical Windows process (ending it crashes the PC)"),
        ["wininit"] = L.T("Critical Windows process (ending it crashes the PC)"),
        ["winlogon"] = L.T("Critical Windows process (signs you out)"),
        ["services"] = L.T("Windows service controller"),
        ["lsass"] = L.T("Windows security/login (ending it restarts the PC)"),
        ["LsaIso"] = L.T("Windows credential guard"),
        ["svchost"] = L.T("Hosts Windows services (use the Startup tab to manage services instead)"),
        ["dwm"] = L.T("Draws your desktop and windows"),
        ["fontdrvhost"] = L.T("Windows font driver"),
        ["sihost"] = L.T("Windows shell infrastructure"),
        ["ctfmon"] = L.T("Keyboard and text input"),
        ["audiodg"] = L.T("Windows audio engine"),
        ["MsMpEng"] = L.T("Microsoft Defender antivirus"),
        ["NisSrv"] = L.T("Microsoft Defender network protection"),
        ["MpDefenderCoreService"] = L.T("Microsoft Defender antivirus"),
        ["SecurityHealthService"] = L.T("Windows Security"),
        ["SgrmBroker"] = L.T("Windows System Guard"),
        ["spoolsv"] = L.T("Windows printing"),
        ["WUDFHost"] = L.T("Hardware driver host"),
        ["PcHealthTool"] = L.T("This app"),
    };

    public static string? Reason(string processName) => Reasons.GetValueOrDefault(processName);
}

public sealed class ProcessMonitor
{
    private readonly Dictionary<int, long> _prevCpuTicks = [];
    private readonly Dictionary<int, string> _pathCache = [];
    private readonly Dictionary<string, string> _descriptionCache = new(StringComparer.OrdinalIgnoreCase);
    private long _prevTimestamp;
    private long _prevIdle, _prevKernel, _prevUser;

    public static double CpuPercent(long cpuTicksDelta, TimeSpan elapsed, int processorCount)
    {
        if (elapsed <= TimeSpan.Zero || processorCount <= 0 || cpuTicksDelta <= 0) return 0;
        var pct = cpuTicksDelta / (double)(elapsed.Ticks * processorCount) * 100;
        return Math.Clamp(pct, 0, 100);
    }

    public List<ProcessGroupSample> Sample()
    {
        var now = Stopwatch.GetTimestamp();
        var elapsed = _prevTimestamp == 0 ? TimeSpan.Zero : Stopwatch.GetElapsedTime(_prevTimestamp, now);
        _prevTimestamp = now;

        var groups = new Dictionary<string, (int count, double cpu, long mem, List<int> pids, string path)>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<int>();

        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                int pid = p.Id;
                seen.Add(pid);
                string name = p.ProcessName;
                long mem = 0;
                try { mem = p.WorkingSet64; } catch { /* exited */ }

                double cpu = 0;
                var (ticks, path) = QueryProcess(pid);
                if (ticks >= 0)
                {
                    if (_prevCpuTicks.TryGetValue(pid, out var prev) && elapsed > TimeSpan.Zero)
                        cpu = CpuPercent(ticks - prev, elapsed, Environment.ProcessorCount);
                    _prevCpuTicks[pid] = ticks;
                }

                if (!groups.TryGetValue(name, out var g)) g = (0, 0, 0, [], "");
                g.pids.Add(pid);
                groups[name] = (g.count + 1, g.cpu + cpu, g.mem + mem, g.pids, string.IsNullOrEmpty(g.path) ? path : g.path);
            }
        }

        foreach (var stale in _prevCpuTicks.Keys.Where(k => !seen.Contains(k)).ToList())
        {
            _prevCpuTicks.Remove(stale);
            _pathCache.Remove(stale);
        }

        return groups.Select(kv => new ProcessGroupSample(
            kv.Key, kv.Value.count, Math.Min(100, kv.Value.cpu), kv.Value.mem / 1024d / 1024d,
            kv.Value.pids, kv.Value.path, Describe(kv.Value.path))).ToList();
    }

    public SystemUsage SampleSystem()
    {
        double cpu = 0;
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            long i = idle.ToLong(), k = kernel.ToLong(), u = user.ToLong();
            if (_prevKernel != 0)
            {
                long total = (k - _prevKernel) + (u - _prevUser);
                long idleDelta = i - _prevIdle;
                if (total > 0) cpu = Math.Clamp((total - idleDelta) * 100.0 / total, 0, 100);
            }
            (_prevIdle, _prevKernel, _prevUser) = (i, k, u);
        }

        var mem = new MemoryStatusEx { dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        GlobalMemoryStatusEx(ref mem);
        double totalGb = mem.ullTotalPhys / 1024d / 1024 / 1024;
        double usedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / 1024d / 1024 / 1024;
        return new SystemUsage(cpu, usedGb, totalGb);
    }

    /// <summary>Ends every process in the group. Returns (ended, failed messages).</summary>
    public static (int ended, List<string> errors) EndGroup(string name, IEnumerable<int> pids)
    {
        if (ProtectedProcesses.Reason(name) is { } reason)
            return (0, [L.F("{0} is protected: {1}", name, reason)]);

        int ended = 0;
        var errors = new List<string>();
        foreach (var pid in pids)
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                if (!string.Equals(p.ProcessName, name, StringComparison.OrdinalIgnoreCase)) continue;
                p.Kill();
                ended++;
            }
            catch (ArgumentException)
            {
                // Already exited.
            }
            catch (Exception ex)
            {
                errors.Add($"PID {pid}: {ex.Message}");
            }
        }
        if (ended > 0) ActionLog.Add(ActionKind.EndTask, L.F("Ended {0} process(es) of {1}", ended, name));
        return (ended, errors);
    }

    private (long ticks, string path) QueryProcess(int pid)
    {
        if (pid == 0) return (-1, "");
        var handle = OpenProcess(ProcessQueryLimitedInformation, false, pid);
        if (handle == IntPtr.Zero) return (-1, _pathCache.GetValueOrDefault(pid, ""));
        try
        {
            long ticks = -1;
            if (GetProcessTimes(handle, out _, out _, out var kernel, out var user))
                ticks = kernel.ToLong() + user.ToLong();

            if (!_pathCache.TryGetValue(pid, out var path))
            {
                var sb = new StringBuilder(1024);
                int size = sb.Capacity;
                path = QueryFullProcessImageName(handle, 0, sb, ref size) ? sb.ToString() : "";
                _pathCache[pid] = path;
            }
            return (ticks, path);
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    private string Describe(string path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        if (_descriptionCache.TryGetValue(path, out var d)) return d;
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            d = string.Join(" · ", new[] { info.FileDescription, info.CompanyName }.Where(s => !string.IsNullOrWhiteSpace(s)));
        }
        catch
        {
            d = "";
        }
        _descriptionCache[path] = d;
        return d;
    }

    private const uint ProcessQueryLimitedInformation = 0x1000;

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint Low;
        public uint High;
        public readonly long ToLong() => ((long)High << 32) | Low;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessTimes(IntPtr handle, out FileTime creation, out FileTime exit, out FileTime kernel, out FileTime user);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(IntPtr handle, int flags, StringBuilder name, ref int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
}
