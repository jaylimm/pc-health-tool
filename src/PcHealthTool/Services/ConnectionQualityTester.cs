using System.Net.NetworkInformation;

namespace PcHealthTool.Services;

public sealed class PingStats
{
    private readonly List<long> _rtts = [];
    public string Target { get; init; } = "";
    public int Sent { get; private set; }
    public int Lost { get; private set; }

    public void Add(long? rttMs)
    {
        Sent++;
        if (rttMs is null) Lost++;
        else _rtts.Add(rttMs.Value);
    }

    public double LossPercent => Sent == 0 ? 0 : Lost * 100.0 / Sent;
    public double AvgMs => _rtts.Count == 0 ? 0 : _rtts.Average();
    public long MaxMs => _rtts.Count == 0 ? 0 : _rtts.Max();

    /// <summary>Average change between consecutive replies.</summary>
    public double JitterMs => _rtts.Count < 2 ? 0 : _rtts.Zip(_rtts.Skip(1), (a, b) => Math.Abs(a - b)).Average();

    public string Summary => Sent == 0 ? "–" : L.F("{0}/{1} replies · loss {2:0.#}% · avg {3:0} ms · max {4} ms · jitter {5:0} ms", Sent - Lost, Sent, LossPercent, AvgMs, MaxMs, JitterMs);
}

public static class ConnectionQualityTester
{
    public const string InternetTarget = "1.1.1.1";

    public static async Task RunAsync(string gateway, TimeSpan duration, PingStats gatewayStats, PingStats internetStats, Action onTick, CancellationToken token)
    {
        using var gwPing = new Ping();
        using var netPing = new Ping();
        var end = DateTime.UtcNow + duration;
        while (DateTime.UtcNow < end && !token.IsCancellationRequested)
        {
            var started = DateTime.UtcNow;
            var gwTask = PingOnce(gwPing, gateway);
            var netTask = PingOnce(netPing, InternetTarget);
            gatewayStats.Add(await gwTask);
            internetStats.Add(await netTask);
            onTick();
            var wait = TimeSpan.FromSeconds(1) - (DateTime.UtcNow - started);
            if (wait > TimeSpan.Zero)
            {
                try { await Task.Delay(wait, token); }
                catch (OperationCanceledException) { break; }
            }
        }
    }

    private static async Task<long?> PingOnce(Ping ping, string host)
    {
        try
        {
            var reply = await ping.SendPingAsync(host, 1000);
            return reply.Status == IPStatus.Success ? reply.RoundtripTime : null;
        }
        catch
        {
            return null;
        }
    }

    public static string Verdict(PingStats gateway, PingStats internet)
    {
        if (gateway.Sent == 0) return L.T("No data yet.");
        if (gateway.LossPercent >= 2)
            return L.T("LOCAL problem: packets are lost between this PC and your router. Likely causes: cable or port, adapter power saving (EEE/Green Ethernet), or the Ethernet driver. Check the findings above.");
        if (gateway.AvgMs > 10 || gateway.JitterMs > 10)
            return L.T("LOCAL connection is slow or unstable to the router (normally under 2 ms on Ethernet). Check the cable, power saving and driver.");
        if (internet.LossPercent >= 2)
            return L.T("Your PC and router are fine, but packets are lost beyond the router: likely the modem/router WAN side or your internet provider. Restart the modem/router; contact your provider if it continues.");
        if (internet.AvgMs > 100 || internet.JitterMs > 30)
            return L.T("The connection works but the internet side is slow or unstable (high latency/jitter). Usually provider congestion or something on your network using bandwidth.");
        return L.T("Healthy: no packet loss and stable latency to both your router and the internet.");
    }
}
