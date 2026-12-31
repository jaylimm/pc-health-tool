using PcHealthTool.Models;
using PcHealthTool.Services;

namespace PcHealthTool.Tests;

public class StartupManagerTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData(new byte[] { 0x02, 0, 0, 0 }, true)]
    [InlineData(new byte[] { 0x06, 0, 0, 0 }, true)]
    [InlineData(new byte[] { 0x03, 0, 0, 0 }, false)]
    [InlineData(new byte[] { 0x07, 0, 0, 0 }, false)]
    public void IsApprovedEnabled_ReadsTaskManagerFlag(byte[]? value, bool expected) =>
        Assert.Equal(expected, StartupManager.IsApprovedEnabled(value));

    [Fact]
    public void DisabledAndEnabledValues_RoundTrip()
    {
        Assert.False(StartupManager.IsApprovedEnabled(StartupManager.DisabledApprovedValue(DateTime.UtcNow)));
        Assert.True(StartupManager.IsApprovedEnabled(StartupManager.EnabledApprovedValue()));
    }

    [Theory]
    [InlineData("\"C:\\Program Files\\App\\app.exe\" --background", "C:\\Program Files\\App\\app.exe")]
    [InlineData("C:\\Program Files\\App\\app.exe -k netsvcs", "C:\\Program Files\\App\\app.exe")]
    [InlineData("C:\\Tools\\run.cmd /quiet", "C:\\Tools\\run.cmd")]
    [InlineData("C:\\Users\\me\\AppData\\Roaming\\Microsoft\\Windows\\Start Menu\\Programs\\Startup\\Ollama.lnk", "C:\\Users\\me\\AppData\\Roaming\\Microsoft\\Windows\\Start Menu\\Programs\\Startup\\Ollama.lnk")]
    [InlineData("C:\\Program Files\\My App\\tool.exe,1", "C:\\Program Files\\My App\\tool.exe")]
    [InlineData("", "")]
    public void ExtractExePath_HandlesQuotesAndArguments(string command, string expected) =>
        Assert.Equal(expected, StartupManager.ExtractExePath(command));
}

public class ProcessTests
{
    [Fact]
    public void CpuPercent_NormalizesByCoreCount() =>
        Assert.Equal(25, ProcessMonitor.CpuPercent(TimeSpan.FromSeconds(1).Ticks, TimeSpan.FromSeconds(1), 4), 3);

    [Fact]
    public void CpuPercent_IsZeroForFirstSampleAndClampedAt100()
    {
        Assert.Equal(0, ProcessMonitor.CpuPercent(1000, TimeSpan.Zero, 4));
        Assert.Equal(100, ProcessMonitor.CpuPercent(TimeSpan.FromSeconds(10).Ticks, TimeSpan.FromSeconds(1), 1));
    }

    [Theory]
    [InlineData("csrss", true)]
    [InlineData("LSASS", true)]
    [InlineData("MsMpEng", true)]
    [InlineData("Codex", false)]
    [InlineData("chrome", false)]
    public void ProtectedProcesses_BlockCriticalOnly(string name, bool isProtected) =>
        Assert.Equal(isProtected, ProtectedProcesses.Reason(name) is not null);

    [Fact]
    public void EndGroup_RefusesProtectedProcess()
    {
        var (ended, errors) = ProcessMonitor.EndGroup("csrss", [12345]);
        Assert.Equal(0, ended);
        Assert.Single(errors);
    }
}

public class NetworkTests
{
    [Theory]
    [InlineData("Energy-Efficient Ethernet", true)]
    [InlineData("Green Ethernet", true)]
    [InlineData("Advanced EEE", true)]
    [InlineData("Gigabit Lite", true)]
    [InlineData("Wake on Magic Packet", false)]
    [InlineData("Speed & Duplex", false)]
    public void IsPowerSavingSetting_MatchesKnownNames(string displayName, bool expected) =>
        Assert.Equal(expected, NetworkDiagnostics.IsPowerSavingSetting(displayName));

    [Fact]
    public void FindOffValue_PicksDisabledEntry()
    {
        var (value, display) = NetworkDiagnostics.FindOffValue(["Enabled", "Disabled"], ["1", "0"]);
        Assert.Equal("0", value);
        Assert.Equal("Disabled", display);
        Assert.Null(NetworkDiagnostics.FindOffValue(["Auto", "1 Gbps"], ["0", "6"]).value);
    }

    [Theory]
    [InlineData("Hyper-V Virtual Ethernet Adapter", true)]
    [InlineData("Realtek PCIe GbE Family Controller", false)]
    [InlineData("Intel(R) Ethernet Connection (16) I219-LM", false)]
    public void LooksVirtual_ExcludesVirtualAdapters(string description, bool expected) =>
        Assert.Equal(expected, NetworkDiagnostics.LooksVirtual(description));

    private static PingStats Stats(int sent, int lost, long rtt)
    {
        var s = new PingStats();
        for (int i = 0; i < sent; i++) s.Add(i < lost ? null : rtt);
        return s;
    }

    [Fact]
    public void Verdict_BlamesLocalLinkWhenRouterLosesPackets() =>
        Assert.StartsWith("LOCAL problem", ConnectionQualityTester.Verdict(Stats(60, 5, 1), Stats(60, 5, 20)));

    [Fact]
    public void Verdict_BlamesProviderWhenOnlyInternetLosesPackets() =>
        Assert.Contains("beyond the router", ConnectionQualityTester.Verdict(Stats(60, 0, 1), Stats(60, 6, 20)));

    [Fact]
    public void Verdict_HealthyWhenNoLoss() =>
        Assert.StartsWith("Healthy", ConnectionQualityTester.Verdict(Stats(60, 0, 1), Stats(60, 0, 20)));

    [Fact]
    public void PingStats_ComputesLossAndJitter()
    {
        var s = new PingStats();
        s.Add(10); s.Add(30); s.Add(null); s.Add(20);
        Assert.Equal(25, s.LossPercent);
        Assert.Equal(15, s.JitterMs);
        Assert.Equal(30, s.MaxMs);
    }
}

public class DriverAndLogTests
{
    private static readonly DateTime Now = new(2026, 12, 10);

    [Fact]
    public void ClassifyAge_FlagsOldThirdPartyDriversOnly()
    {
        Assert.Equal("Old (important device)", DriverScanner.ClassifyAge(new DateTime(2020, 1, 1), "Realtek", keyDevice: true, Now));
        Assert.Equal("Old", DriverScanner.ClassifyAge(new DateTime(2020, 1, 1), "Realtek", keyDevice: false, Now));
        Assert.Equal("", DriverScanner.ClassifyAge(new DateTime(2006, 6, 21), "Microsoft", keyDevice: true, Now));
        Assert.Equal("", DriverScanner.ClassifyAge(new DateTime(1968, 7, 18), "INTEL", keyDevice: true, Now));
        Assert.Equal("", DriverScanner.ClassifyAge(new DateTime(2025, 1, 1), "Intel", keyDevice: true, Now));
    }

    [Fact]
    public void ParseCsvLine_HandlesQuotedCommasAndQuotes() =>
        Assert.Equal(["2026-12-10 10:00:00", "Ethernet", "No link (Down)", "was: \"Connected\", on battery"],
            EthernetDropLogger.ParseCsvLine("2026-12-10 10:00:00,Ethernet,No link (Down),\"was: \"\"Connected\"\", on battery\""));

    [Fact]
    public void ReportExporter_EncodesHtml()
    {
        var html = ReportExporter.BuildHtml([new Finding { Category = "Test", Title = "<script>x</script>" }], Now);
        Assert.DoesNotContain("<script>x</script>", html);
        Assert.Contains("&lt;script&gt;", html);
    }
}

public class ListFilterTests
{
    private static ProcessGroup Proc(string name, double cpu = 0) => new() { Name = name, CpuPercent = cpu };

    private static StartupItem Item(StartupSource source, bool enabled, string name = "App") =>
        new() { Source = source, Name = name, Enabled = enabled };

    [Theory]
    [InlineData(ProcessSort.CpuHighToLow, "CpuPercent", System.ComponentModel.ListSortDirection.Descending)]
    [InlineData(ProcessSort.CpuLowToHigh, "CpuPercent", System.ComponentModel.ListSortDirection.Ascending)]
    [InlineData(ProcessSort.MemoryHighToLow, "MemoryMb", System.ComponentModel.ListSortDirection.Descending)]
    [InlineData(ProcessSort.MemoryLowToHigh, "MemoryMb", System.ComponentModel.ListSortDirection.Ascending)]
    [InlineData(ProcessSort.NameZToA, "Name", System.ComponentModel.ListSortDirection.Descending)]
    public void ProcessSort_PrimaryKeyAndDirection(ProcessSort sort, string property, System.ComponentModel.ListSortDirection direction)
    {
        var first = ListFilters.ProcessSortDescriptions(sort)[0];
        Assert.Equal(property, first.PropertyName);
        Assert.Equal(direction, first.Direction);
    }

    [Fact]
    public void ProcessMatches_ByQuietListCpuAndSafety()
    {
        string[] quiet = ["copilot"];
        Assert.True(ListFilters.ProcessMatches(Proc("csrss"), ProcessShow.All, "", quiet, SafetyLevel.Locked));
        Assert.False(ListFilters.ProcessMatches(Proc("chrome"), ProcessShow.All, "", quiet, SafetyLevel.Locked));
        Assert.True(ListFilters.ProcessMatches(Proc("Copilot"), ProcessShow.QuietList, "", quiet));
        Assert.False(ListFilters.ProcessMatches(Proc("chrome"), ProcessShow.QuietList, "", quiet));
        Assert.False(ListFilters.ProcessMatches(Proc("chrome", 0.2), ProcessShow.UsingCpu, "", quiet));
        Assert.True(ListFilters.ProcessMatches(Proc("chrome", 3), ProcessShow.UsingCpu, "CHR", quiet));
        Assert.False(ListFilters.ProcessMatches(Proc("chrome", 3), ProcessShow.All, "teams", quiet));
    }

    [Fact]
    public void StartupMatches_CombinesTypeAndStatus()
    {
        var task = Item(StartupSource.ScheduledTask, enabled: false);
        Assert.True(ListFilters.StartupMatches(task, StartupSource.ScheduledTask, StatusFilter.Disabled, ""));
        Assert.False(ListFilters.StartupMatches(task, StartupSource.ScheduledTask, StatusFilter.Enabled, ""));
        Assert.False(ListFilters.StartupMatches(task, StartupSource.Service, StatusFilter.All, ""));
        Assert.True(ListFilters.StartupMatches(task, null, StatusFilter.All, "app"));
    }

    [Fact]
    public void FilterDrivers_ShowClassAndDateSortWithUndatedAndPlaceholderLast()
    {
        DriverInfo[] drivers =
        [
            new() { DeviceName = "Old NIC", DeviceClass = "NET", Date = new DateTime(2018, 1, 1), Flag = "Old", IsKeyDevice = true },
            new() { DeviceName = "New NIC", DeviceClass = "Net", Date = new DateTime(2025, 1, 1), IsKeyDevice = true },
            new() { DeviceName = "Mouse", DeviceClass = "MOUSE", Date = null },
            new() { DeviceName = "Keyboard", DeviceClass = "KEYBOARD", Date = new DateTime(2020, 1, 1) },
            new() { DeviceName = "Inbox", DeviceClass = "USB", Date = new DateTime(2006, 6, 21) },
        ];

        Assert.Equal(["Old NIC"], ListFilters.FilterDrivers(drivers, DriverShow.FlaggedOnly, null, "", DriverSort.OldestFirst).Select(d => d.DeviceName));
        Assert.Equal(["New NIC", "Old NIC"], ListFilters.FilterDrivers(drivers, DriverShow.All, "Network", "", DriverSort.NewestFirst).Select(d => d.DeviceName));
        Assert.Equal(["Old NIC", "Keyboard", "New NIC"], ListFilters.FilterDrivers(drivers, DriverShow.All, null, "", DriverSort.OldestFirst).Take(3).Select(d => d.DeviceName));
        Assert.Equal(["New NIC", "Keyboard", "Old NIC"], ListFilters.FilterDrivers(drivers, DriverShow.All, null, "", DriverSort.NewestFirst).Take(3).Select(d => d.DeviceName));
    }

    [Fact]
    public void HistoryMatches_ByUndoState()
    {
        var undoable = new ActionLogEntry { Description = "Disabled Teams", UndoData = new() { ["k"] = "v" } };
        var undone = new ActionLogEntry { Description = "Disabled Zoom", UndoData = new() { ["k"] = "v" }, Undone = true };
        var ended = new ActionLogEntry { Description = "Ended Codex" };

        Assert.True(ListFilters.HistoryMatches(undoable, HistoryShow.CanUndo, ""));
        Assert.False(ListFilters.HistoryMatches(undone, HistoryShow.CanUndo, ""));
        Assert.True(ListFilters.HistoryMatches(undone, HistoryShow.Undone, "zoom"));
        Assert.True(ListFilters.HistoryMatches(ended, HistoryShow.CannotUndo, ""));
        Assert.False(ListFilters.HistoryMatches(undone, HistoryShow.CannotUndo, ""));
    }

    [Fact]
    public void FilterFindings_NullSeverityMeansAll()
    {
        Finding[] findings = [new() { Category = "A", Title = "x", Severity = Severity.Warning }, new() { Category = "A", Title = "y", Severity = Severity.Ok }];
        Assert.Equal(2, ListFilters.FilterFindings(findings, null).Count());
        Assert.Equal("x", Assert.Single(ListFilters.FilterFindings(findings, Severity.Warning)).Title);
    }
}

public class SafetyAdvisorTests
{
    [Theory]
    [InlineData("csrss", "", "", SafetyLevel.Locked)]
    [InlineData("MsMpEng", "", "", SafetyLevel.Locked)]
    [InlineData("it-agent", "it-agent · Proofpoint", "C:\\Program Files\\x.exe", SafetyLevel.Avoid)]
    [InlineData("explorer", "Windows Explorer", "C:\\Windows\\explorer.exe", SafetyLevel.Caution)]
    [InlineData("PanGPA", "GlobalProtect · Palo Alto Networks", "C:\\Program Files\\x.exe", SafetyLevel.Caution)]
    [InlineData("RtkAudUService64", "Realtek Audio Universal Service · Realtek", "C:\\Program Files\\x.exe", SafetyLevel.Caution)]
    [InlineData("chrome", "Google Chrome · Google LLC", "C:\\Program Files\\Google\\chrome.exe", SafetyLevel.Safe)]
    [InlineData("idea64", "IntelliJ IDEA · JetBrains", "C:\\Program Files\\idea64.exe", SafetyLevel.Safe)]
    public void ForProcess_LabelsByKind(string name, string description, string path, SafetyLevel expected) =>
        Assert.Equal(expected, SafetyAdvisor.ForProcess(name, description, path, ProtectedProcesses.Reason(name)).Level);

    [Fact]
    public void ForProcess_WindowsFolderIsCaution()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "someapp.exe");
        Assert.Equal(SafetyLevel.Caution, SafetyAdvisor.ForProcess("someapp", "", path, null).Level);
    }

    [Theory]
    [InlineData(StartupSource.Registry, "Spotify", "Spotify AB", false, false, SafetyLevel.Safe)]
    [InlineData(StartupSource.Registry, "SecurityHealth", "Microsoft Corporation", true, false, SafetyLevel.Avoid)]
    [InlineData(StartupSource.Registry, "GlobalProtect", "Palo Alto Networks", false, false, SafetyLevel.Caution)]
    [InlineData(StartupSource.ScheduledTask, "GoogleUpdateTaskMachineUA", "Google LLC", false, false, SafetyLevel.Caution)]
    [InlineData(StartupSource.ScheduledTask, "Scheduled Start", "Microsoft Corporation", true, false, SafetyLevel.Avoid)]
    [InlineData(StartupSource.Service, "Some Service", "Vendor", false, false, SafetyLevel.Caution)]
    [InlineData(StartupSource.Service, "Windows Update", "Microsoft Corporation", true, true, SafetyLevel.Locked)]
    public void ForStartupItem_LabelsByKind(StartupSource source, string name, string publisher, bool isMicrosoft, bool isLocked, SafetyLevel expected)
    {
        var item = new StartupItem { Source = source, Name = name, Publisher = publisher, IsMicrosoft = isMicrosoft, IsLocked = isLocked };
        Assert.Equal(expected, SafetyAdvisor.ForStartupItem(item).Level);
    }

    [Fact]
    public void SafetyFilter_MatchesLevel()
    {
        var item = new StartupItem { Source = StartupSource.Registry, Name = "Spotify", Publisher = "Spotify AB", Enabled = true };
        Assert.True(ListFilters.StartupMatches(item, null, StatusFilter.All, "", SafetyLevel.Safe));
        Assert.False(ListFilters.StartupMatches(item, null, StatusFilter.All, "", SafetyLevel.Avoid));
    }
}

public class ThemeAndCategoryTests
{
    [Fact]
    public void EveryThemeDefinesEveryKey_AndIdsAreUnique()
    {
        Assert.Equal(ThemeManager.All.Count, ThemeManager.All.Select(t => t.Id).Distinct().Count());
        foreach (var theme in ThemeManager.All)
            Assert.All(ThemeManager.Keys, key => Assert.True(theme.Colors.ContainsKey(key), $"{theme.Id} is missing {key}"));
        Assert.Contains(ThemeManager.All, t => t.Id == ThemeManager.DefaultLightId && !t.IsDark);
        Assert.Contains(ThemeManager.All, t => t.Id == ThemeManager.DefaultDarkId && t.IsDark);
    }

    [Fact]
    public void Find_FallsBackToDefaultTheme() => Assert.Equal(ThemeManager.DefaultLightId, ThemeManager.Find("no-such-theme").Id);

    [Fact]
    public void Mix_BlendsChannels()
    {
        var c = ThemeManager.Mix(System.Windows.Media.Color.FromRgb(0, 100, 200), System.Windows.Media.Color.FromRgb(100, 200, 0), 0.5);
        Assert.Equal((50, 150, 100), (c.R, c.G, c.B));
    }

    [Theory]
    [InlineData("#2F6B4F", true)]
    [InlineData("2f6b4f", true)]
    [InlineData(" #fff ", true)]
    [InlineData("#2F6B4", false)]
    [InlineData("green", false)]
    [InlineData("#GGGGGG", false)]
    [InlineData("", false)]
    public void TryParseColor_AcceptsHexOnly(string text, bool ok) => Assert.Equal(ok, ThemeManager.TryParseColor(text, out _));

    [Fact]
    public void CustomTheme_RoundTripsBaseColours_AndDetectsDark()
    {
        var data = ThemeManager.ToCustom(ThemeManager.Find("matcha-night"), "Mine");
        Assert.StartsWith(ThemeManager.CustomIdPrefix, data.Id);

        var theme = ThemeManager.FromCustom(data);
        Assert.True(theme.IsDark);
        Assert.True(theme.IsCustom);
        Assert.Equal("Mine", theme.Name);
        Assert.All(ThemeManager.Keys, key => Assert.True(theme.Colors.ContainsKey(key), key));
        Assert.Equal(data.Accent, ThemeManager.ToHex(theme.Colors["Accent"]));

        data.Content = "#FFFFFF";
        data.Accent = "not a colour";
        var light = ThemeManager.FromCustom(data);
        Assert.False(light.IsDark);
        Assert.Equal(ThemeManager.ToHex(ThemeManager.Find(ThemeManager.DefaultLightId).Colors["Accent"]), ThemeManager.ToHex(light.Colors["Accent"]));
    }

    [Fact]
    public void Gpu_SumsEachEngineAcrossApps_AndTakesTheBusiest()
    {
        var values = new[]
        {
            ("pid_100_luid_0x00000000_0x0002368B_phys_0_eng_0_engtype_3D", 30.0),
            ("pid_200_luid_0x00000000_0x0002368B_phys_0_eng_0_engtype_3D", 25.0),
            ("pid_100_luid_0x00000000_0x0002368B_phys_0_eng_2_engtype_Copy", 40.0),
            ("pid_300_luid_0x00000000_0x0002368B_phys_0_eng_0_engtype_3D", double.NaN),
            ("not a gpu instance", 99.0),
        };
        Assert.Equal(55, GpuMonitor.Aggregate(values));
        Assert.Equal(100, GpuMonitor.Aggregate([("pid_1_luid_0x0_0x1_phys_0_eng_0_engtype_3D", 70.0), ("pid_2_luid_0x0_0x1_phys_0_eng_0_engtype_3D", 60.0)]));
        Assert.Equal(0, GpuMonitor.Aggregate([]));
    }

    [Fact]
    public void Fonts_OnlyOfferInstalled_AndFallBackToDefault()
    {
        var available = FontManager.Filter(FontManager.Candidates, FontManager.DefaultFont, ["Arial", "verdana"]);
        Assert.Equal([FontManager.DefaultFont, "Arial", "Verdana"], available.Select(f => f.Name));
        string[] installed = ["Segoe UI", "Verdana", "My Own Font"];
        Assert.Equal("Verdana", FontManager.Resolve("VERDANA", FontManager.DefaultFont, installed));
        Assert.Equal("My Own Font", FontManager.Resolve("My Own Font", FontManager.DefaultFont, installed));
        Assert.Equal(FontManager.DefaultFont, FontManager.Resolve("Aptos", FontManager.DefaultFont, installed));
        Assert.Equal(FontManager.DefaultFont, FontManager.Resolve(null, FontManager.DefaultFont, installed));
    }

    [Theory]
    [InlineData("MEDIA", "Sound & audio")]
    [InlineData("AudioEndpoint", "Sound & audio")]
    [InlineData("HIDClass", "Input & peripherals")]
    [InlineData("NET", "Network")]
    [InlineData("SoftwareComponent", "Software components")]
    [InlineData("SomethingNew", "Other")]
    [InlineData("", "Other")]
    public void DriverCategories_MapClasses(string deviceClass, string expected) =>
        Assert.Equal(expected, DriverCategories.For(deviceClass));
}
public class ShortcutIconTests
{
    [Theory]
    [InlineData("C:\\Apps\\Ollama\\app.ico,0", "C:\\Apps\\Ollama\\app.ico")]
    [InlineData("C:\\Apps\\tool.exe", "C:\\Apps\\tool.exe")]
    [InlineData("C:\\Windows\\System32\\shell32.dll,3", "")]
    [InlineData(",0", "")]
    [InlineData("", "")]
    public void IconFileFromLocation_UsesFirstIconOnly(string location, string expected) =>
        Assert.Equal(expected, StartupManager.IconFileFromLocation(location));
}
public class UpdateCheckerTests
{
    [Theory]
    [InlineData("v0.7.0", "0.7.0")]
    [InlineData("V1.2", "1.2.0")]
    [InlineData("0.6.0+6d470f0d075c", "0.6.0")]
    [InlineData("v2.0.1-beta", "2.0.1")]
    [InlineData("latest", null)]
    [InlineData("", null)]
    public void ParseTag_ReadsReleaseAndFileVersions(string tag, string? expected) =>
        Assert.Equal(expected, UpdateChecker.ParseTag(tag)?.ToString());

    private const string Release = """
        {"tag_name":"v9.1.0","html_url":"https://github.com/jaylimm/pc-health-tool/releases/tag/v9.1.0",
         "assets":[{"name":"notes.txt","browser_download_url":"https://github.com/jaylimm/pc-health-tool/releases/download/v9.1.0/notes.txt","size":5},
                   {"name":"PcHealthTool.exe","browser_download_url":"https://github.com/jaylimm/pc-health-tool/releases/download/v9.1.0/PcHealthTool.exe","size":123}]}
        """;

    [Fact]
    public void ParseRelease_FindsTheExeAndVersion()
    {
        var info = UpdateChecker.ParseRelease(Release)!;
        Assert.Equal(new Version(9, 1, 0), info.Version);
        Assert.EndsWith("/v9.1.0/PcHealthTool.exe", info.DownloadUrl);
        Assert.Equal(123, info.Size);
        Assert.True(UpdateChecker.IsNewer(info));
    }

    [Fact]
    public void ParseRelease_IgnoresDownloadsFromOtherSites()
    {
        var info = UpdateChecker.ParseRelease(Release.Replace("https://github.com/jaylimm/pc-health-tool/releases/download/v9.1.0/PcHealthTool.exe", "https://example.com/PcHealthTool.exe"))!;
        Assert.Null(info.DownloadUrl);
    }

    [Fact]
    public void ParseRelease_WithoutVersionTag_IsNull() =>
        Assert.Null(UpdateChecker.ParseRelease("""{"tag_name":"nightly","assets":[]}"""));

    [Theory]
    [InlineData(false, null, false)]
    [InlineData(true, null, true)]
    [InlineData(true, -2.0, false)]
    [InlineData(true, -7.0, true)]
    [InlineData(true, 5.0, true)] // clock moved back: check again
    public void CheckIsDue_WhenTheAppOpensAndEverySixHours(bool enabled, double? hoursSinceLast, bool expected)
    {
        var now = new DateTime(2026, 12, 18, 12, 0, 0);
        Assert.Equal(expected, UpdateChecker.CheckIsDue(enabled, hoursSinceLast is { } h ? now.AddHours(h) : null, now));
    }

    [Fact]
    public void ParseReleaseAddress_FindsTheVersionAndDownload()
    {
        var info = UpdateChecker.ParseReleaseAddress("https://github.com/jaylimm/pc-health-tool/releases/tag/v9.1.0")!;
        Assert.Equal(new Version(9, 1, 0), info.Version);
        Assert.Equal("https://github.com/jaylimm/pc-health-tool/releases/download/v9.1.0/PcHealthTool.exe", info.DownloadUrl);
    }

    [Theory]
    [InlineData("https://github.com/jaylimm/pc-health-tool/releases")] // no release yet
    [InlineData("https://example.com/jaylimm/pc-health-tool/releases/tag/v9.1.0")]
    public void ParseReleaseAddress_IgnoresOtherPages(string address) => Assert.Null(UpdateChecker.ParseReleaseAddress(address));
}
