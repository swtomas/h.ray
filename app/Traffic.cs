using System.Net.NetworkInformation;

record PublicAddress(string Ip, string Code);
readonly record struct Traffic(double Down, double Up)
{
    public Traffic Excluding(Traffic part) => new(Math.Max(0, Down - part.Down), Math.Max(0, Up - part.Up));
    public Traffic RateSince(Traffic baseline, double seconds)
    {
        var delta = Excluding(baseline);
        return new(delta.Down / seconds, delta.Up / seconds);
    }
}

sealed class TrafficMeter
{
    static readonly HttpClient local = new(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromMilliseconds(850), MaxResponseContentBufferSize = 1024 * 1024
    };
    readonly string nic, url;
    readonly HashSet<string> proxyTags;
    (long Time, string Id, Traffic Total, Traffic Vpn)? previous;

    public TrafficMeter() { }
    TrafficMeter(string nic, int port, HashSet<string> tags)
    {
        this.nic = nic;
        url = $"http://127.0.0.1:{port}/debug/vars";
        proxyTags = tags;
    }

    // Only the active Xray instance publishes counters, never a latency probe.
    public static TrafficMeter Enable(J config, int port, string nic)
    {
        config["metrics"] = Core.Node(new { listen = $"127.0.0.1:{port}" });
        config["stats"] = new J();
        config["policy"] ??= new J();
        var policy = config["policy"];
        policy["system"] ??= new J();
        policy["system"]["statsOutboundDownlink"] = true;
        policy["system"]["statsOutboundUplink"] = true;
        var tags = config["outbounds"].AsArray()
            .Where(o => o["protocol"]?.ToString() is not ("freedom" or "blackhole" or "dns" or "loopback"))
            .Select(o => o["tag"]?.ToString()).Where(t => !string.IsNullOrEmpty(t)).ToHashSet();
        return new(nic, port, tags);
    }

    internal async Task<Traffic> ProxyCounters()
    {
        var json = await local.GetStringAsync(url).ConfigureAwait(false);
        var counters = JsonNode.Parse(json)["stats"]["outbound"].AsObject();
        long down = 0, up = 0;
        foreach (var tag in proxyTags)
        {
            if (counters[tag] is not J item) continue;
            down += (long?)item["downlink"] ?? 0;
            up += (long?)item["uplink"] ?? 0;
        }
        return new(down, up);
    }

    public async Task<(Traffic? Direct, Traffic? Vpn)> Sample()
    {
        var vpn = url == null ? default : await ProxyCounters().ConfigureAwait(false);
        string name = nic ?? Core.Adapter();
        var adapter = NetworkInterface.GetAllNetworkInterfaces().First(x => x.Name == name);
        var stats = adapter.GetIPStatistics();
        Traffic total = new(stats.BytesReceived, stats.BytesSent);
        var now = Stopwatch.GetTimestamp();
        var last = previous;
        previous = (now, adapter.Id, total, vpn);
        if (last is not { } baseline || baseline.Id != adapter.Id) return default;
        double seconds = Stopwatch.GetElapsedTime(baseline.Time, now).TotalSeconds;
        var proxied = vpn.RateSince(baseline.Vpn, seconds);
        // Adapter bytes include encapsulation as well as traffic outside the system proxy.
        var direct = total.RateSince(baseline.Total, seconds).Excluding(proxied);
        return (direct, url == null ? null : proxied);
    }
}
