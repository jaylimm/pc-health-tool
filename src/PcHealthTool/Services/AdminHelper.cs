using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using System.Text;

namespace PcHealthTool.Services;

public static class AdminHelper
{
    public static bool IsAdmin { get; } = CheckAdmin();

    private static bool CheckAdmin()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    /// <summary>Relaunches the app elevated. Returns false if the user cancelled the UAC prompt.</summary>
    public static bool RestartAsAdmin()
    {
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--restarted") { UseShellExecute = true, Verb = "runas" });
            return true;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    public static void RequireAdmin()
    {
        if (!IsAdmin)
            throw new InvalidOperationException(L.T("This action needs administrator rights. Click \"Restart as administrator\" at the top of the window."));
    }
}

public sealed record CommandResult(int ExitCode, string Output, string Error)
{
    public string Combined => string.IsNullOrWhiteSpace(Error) ? Output.Trim() : (Output + Environment.NewLine + Error).Trim();
}

public static class CommandRunner
{
    public static async Task<CommandResult> RunAsync(string fileName, string arguments, Encoding? outputEncoding = null, TimeSpan? timeout = null)
    {
        var psi = new ProcessStartInfo(fileName, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        if (outputEncoding is not null)
        {
            psi.StandardOutputEncoding = outputEncoding;
            psi.StandardErrorEncoding = outputEncoding;
        }

        using var process = Process.Start(psi) ?? throw new InvalidOperationException($"Could not start {fileName}");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var cts = new CancellationTokenSource(timeout ?? TimeSpan.FromMinutes(5));
        try
        {
            await process.WaitForExitAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(true); } catch { /* already exited */ }
            throw new TimeoutException($"{fileName} did not finish in time.");
        }
        return new CommandResult(process.ExitCode, await stdout, await stderr);
    }

    /// <summary>Runs a script in Windows PowerShell 5.1, which is present on every Windows 10/11 PC.</summary>
    public static Task<CommandResult> RunPowerShellAsync(string script, TimeSpan? timeout = null)
    {
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes("$ErrorActionPreference='Stop'; " + script));
        return RunAsync("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {encoded}", timeout: timeout);
    }

    public static string PsQuote(string value) => "'" + value.Replace("'", "''") + "'";
}
