using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;

namespace PcHealthTool.Services;

/// <summary>
/// Optional update check against GitHub Releases. Only runs when the user turns it on (or clicks "Check now"),
/// and only asks GitHub which release is the latest; nothing about the PC is sent.
/// </summary>
public static class UpdateChecker
{
    public const string Repo = "jaylimm/pc-health-tool";
    public const string AssetName = "PcHealthTool.exe";
    public const string ReleasesPage = $"https://github.com/{Repo}/releases";
    private const string LatestApi = $"https://api.github.com/repos/{Repo}/releases/latest";

    public static readonly TimeSpan CheckInterval = TimeSpan.FromDays(1);

    public sealed record UpdateInfo(Version Version, string Tag, string PageUrl, string? DownloadUrl, long Size);

    public static Version CurrentVersion { get; } = Normalize(typeof(UpdateChecker).Assembly.GetName().Version ?? new Version(0, 0, 0));

    public static string UpdateDir => Path.Combine(Path.GetTempPath(), "PcHealthTool-update");

    /// <summary>"v0.7.0" / "0.7" / "V1.2.3" → version with 3 parts; null when the tag isn't a version.</summary>
    public static Version? ParseTag(string? tag)
    {
        var text = tag?.Trim().TrimStart('v', 'V') ?? "";
        var plus = text.IndexOfAny(['+', '-']);
        if (plus >= 0) text = text[..plus];
        return Version.TryParse(text, out var v) ? Normalize(v) : null;
    }

    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

    /// <summary>Reads GitHub's "latest release" JSON. Returns null if it has no version tag.</summary>
    public static UpdateInfo? ParseRelease(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
        if (ParseTag(tag) is not { } version) return null;
        var page = root.TryGetProperty("html_url", out var h) ? h.GetString() ?? ReleasesPage : ReleasesPage;
        string? url = null;
        long size = 0;
        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var a in assets.EnumerateArray())
            {
                if (!string.Equals(a.GetProperty("name").GetString(), AssetName, StringComparison.OrdinalIgnoreCase)) continue;
                var candidate = a.GetProperty("browser_download_url").GetString();
                // Only accept downloads served by GitHub over HTTPS for this repository.
                if (candidate is not null && candidate.StartsWith($"https://github.com/{Repo}/releases/download/", StringComparison.OrdinalIgnoreCase))
                {
                    url = candidate;
                    size = a.TryGetProperty("size", out var s) ? s.GetInt64() : 0;
                }
            }
        }
        return new UpdateInfo(version, tag!, page, url, size);
    }

    public static bool IsNewer(UpdateInfo info) => info.Version > CurrentVersion;

    private static HttpClient CreateClient(TimeSpan timeout)
    {
        var http = new HttpClient { Timeout = timeout };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("PcHealthTool", CurrentVersion.ToString()));
        return http;
    }

    /// <summary>Asks GitHub for the latest release. Returns null when there is none.</summary>
    public static async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        using var http = CreateClient(TimeSpan.FromSeconds(20));
        using var request = new HttpRequestMessage(HttpMethod.Get, LatestApi);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using var response = await http.SendAsync(request, ct);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        var info = ParseRelease(await response.Content.ReadAsStringAsync(ct));
        AppSettings.Current.LastUpdateCheck = DateTime.Now;
        AppSettings.Current.Save();
        return info;
    }

    public static bool CheckIsDue(AppSettings s, DateTime now) =>
        s.CheckForUpdates && (s.LastUpdateCheck is not { } last || now - last >= CheckInterval || last > now);

    /// <summary>Downloads the release exe to a temp folder and checks it is a newer PC Health Tool.</summary>
    public static async Task<string> DownloadAsync(UpdateInfo info, IProgress<double>? progress, CancellationToken ct = default)
    {
        if (info.DownloadUrl is null) throw new InvalidOperationException(L.T("This release has no PcHealthTool.exe to download."));
        Directory.CreateDirectory(UpdateDir);
        var target = Path.Combine(UpdateDir, AssetName);
        var part = target + ".part";

        using var http = CreateClient(TimeSpan.FromMinutes(15));
        using (var response = await http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength ?? info.Size;
            await using var source = await response.Content.ReadAsStreamAsync(ct);
            await using var file = File.Create(part);
            var buffer = new byte[81920];
            long done = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, ct)) > 0)
            {
                await file.WriteAsync(buffer.AsMemory(0, read), ct);
                done += read;
                if (total > 0) progress?.Report((double)done / total);
            }
        }

        if (info.Size > 0 && new FileInfo(part).Length != info.Size)
            throw new InvalidDataException(L.T("The download is incomplete. Please try again."));
        var details = FileVersionInfo.GetVersionInfo(part);
        if (details.ProductName != "PC Health Tool" || ParseTag(details.ProductVersion) is not { } got || got < info.Version)
            throw new InvalidDataException(L.T("The downloaded file isn't the expected PC Health Tool version, so it wasn't used."));

        File.Move(part, target, overwrite: true);
        return target;
    }

    /// <summary>
    /// Starts a temporary copy of this exe that replaces this one with the download after it closes.
    /// The copy runs this version's code, so updating works whatever the new version contains.
    /// </summary>
    public static void StartUpdate(string downloadedExe)
    {
        var updater = Path.Combine(UpdateDir, "PcHealthTool-updater.exe");
        File.Copy(AppInstaller.CurrentExe, updater, overwrite: true);
        Process.Start(new ProcessStartInfo(updater)
        {
            ArgumentList = { "--apply-update", Environment.ProcessId.ToString(), AppInstaller.CurrentExe, downloadedExe },
            UseShellExecute = false,
        });
    }

    /// <summary>
    /// Runs in the temporary updater: waits for the old copy to exit, copies the new exe over it and starts it.
    /// Returns an error message, or null on success.
    /// </summary>
    public static string? ApplyUpdate(int oldProcessId, string targetExe, string newExe)
    {
        try
        {
            using (var old = Process.GetProcessById(oldProcessId)) old.WaitForExit(60_000);
        }
        catch (ArgumentException) { /* already exited */ }

        Exception? last = null;
        for (var attempt = 0; attempt < 20; attempt++)
        {
            try
            {
                File.Copy(newExe, targetExe, overwrite: true);
                last = null;
                break;
            }
            catch (IOException ex) { last = ex; Thread.Sleep(500); }
            catch (UnauthorizedAccessException ex) { last = ex; Thread.Sleep(500); }
        }
        if (last is not null)
        {
            // Leave the user with the version they had.
            Process.Start(new ProcessStartInfo(targetExe) { UseShellExecute = true });
            return last.Message;
        }

        if (AppInstaller.PathsEqual(targetExe, AppInstaller.InstalledExe))
            AppInstaller.RefreshRegistration(ParseTag(FileVersionInfo.GetVersionInfo(targetExe).ProductVersion)?.ToString());
        Process.Start(new ProcessStartInfo(targetExe, "--updated") { UseShellExecute = true });
        return null;
    }

    /// <summary>Removes the downloaded copy once the updated app is running.</summary>
    public static void CleanUp()
    {
        try { if (Directory.Exists(UpdateDir)) Directory.Delete(UpdateDir, recursive: true); }
        catch (Exception) { /* still in use; next start tries again */ }
    }
}
