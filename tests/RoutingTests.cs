using System.Net.Sockets;

static class RoutingTests
{
    static void Check(J config)
    {
        using var test = Core.Run(config, true);
        test.WaitForExit();
        if (test.ExitCode != 0) throw new Exception("Xray rejected " + config["routing"]);
    }

    static void RuleFiles()
    {
        var empty = new RoutePlan([], RouteTarget.Vpn);
        var rules = RouteRule.Fields.Select(kv => new RouteRule(kv.Key, kv.Value, RouteTarget.Direct)).ToList();
        rules.Add(new("domain", "full:site.org", RouteTarget.Vpn));
        rules.Add(new("domain", "regexp:^Foo$,keyword:abc", RouteTarget.Block));
        rules.Add(new("attrs", "id=3,other=abc", RouteTarget.Direct));
        var plan = new RoutePlan(rules.ToArray(), RouteTarget.Block);
        string file = RouteFile.Export(plan);
        var read = RouteFile.Import(empty, new StringReader(file));
        if (read.Added.Length != rules.Count || read.Fallback != plan.Fallback ||
            !JsonNode.DeepEquals(plan.Compile(new J { ["outboundTag"] = "vpn" }, "d", "b"), new RoutePlan(read.Added, read.Fallback).Compile(new J { ["outboundTag"] = "vpn" }, "d", "b")))
            throw new Exception("Rules did not round-trip");
        var second = RouteFile.Import(plan, new StringReader(file));
        if (second.Added.Length != 0 || second.Skipped == 0) throw new Exception("Repeated import");

        var merge = RouteFile.Import(plan, new StringReader("""
            # Mix new values with existing ones
            rules:
              - DOMAIN-SUFFIX,EXAMPLE.ORG,new.org,new.org,DIRECT
              - IP-CIDR,192.0.2.1/32,DIRECT
              - PROCESS-NAME,chrome,DIRECT
              - GEOSITE,GOOGLE,VPN
              - GEOSITE,google,VPN
              - GEOIP,ru,REJECT
            """));
        if (merge.Skipped != 5 || merge.Added.Length != 3 || merge.Added[0].Value != "new.org" ||
            merge.Added[1].Target != RouteTarget.Vpn || merge.Fallback != RouteTarget.Block)
            throw new Exception("Merge and deduplication");
        foreach (var bad in new[] { "DST-PORT,65536,VPN", "WEBHOOK,test,DIRECT", "MATCH,VPN\nMATCH,DIRECT",
            "DOMAIN-SUFFIX,test.org,", "GEOIP,unknown-geoip,VPN", "NETWORK,,tcp,DIRECT", "# only comments" })
        {
            try { RouteFile.Import(empty, new StringReader(bad)); }
            catch (ArgumentException) { continue; }
            throw new Exception("Invalid import accepted");
        }
        var many = string.Join('\n', Enumerable.Range(1, RoutePlan.MaxRules + 1).Select(i => $"DST-PORT,{i},VPN"));
        try { RouteFile.Import(empty, new StringReader(many)); }
        catch (ArgumentException) { return; }
        throw new Exception("Import limit");
    }

    public static void Run()
    {
        RuleFiles();
        var old = new State
        {
            Apps = "chrome.exe",
            OnlyApps = true,
            Rules = """[{"domain":["geosite:google"],"outboundTag":"direct"}]"""
        };
        var migrated = RoutePlan.Draft(old);
        if (migrated.Rules[0].Kind != "process" || migrated.Rules[1].Kind != "geosite" ||
            migrated.Fallback != RouteTarget.Direct) throw new Exception("Migrating rules");

        foreach (var (kind, value) in new[]{("geosite","not-a-real-category"),("geoip","bad-category"),
            ("ip","10.0.0.0/33"),("domain","https://example.org"),("port","99-2"),("process",""),
            ("network","bad"),("webhook","invalid")})
        {
            try { new RouteRule(kind, value, RouteTarget.Block).Condition(); }
            catch (ArgumentException) { continue; }
            throw new Exception("Invalid rule accepted: " + kind);
        }
        if (!GeoCategories.Suggest("geosite", "goog").Contains("google") ||
           !GeoCategories.Suggest("geoip", "priv").Contains("private")) throw new Exception("Geo suggestions");

        var server = Feed.Parse("""[{"outbounds":[{"protocol":"socks","tag":"proxy","settings":{"address":"127.0.0.1","port":8888}}],"routing":{"rules":[{"network":"tcp,udp","outboundTag":"proxy"}]}}]""").Single();
        RouteRule[] rules = [
            new("geosite","Google",RouteTarget.Direct),
            new("process","chrome.exe, Discord.exe",RouteTarget.Vpn),
            new("geoip","private",RouteTarget.Block)
        ];
        foreach (var fallback in Enum.GetValues<RouteTarget>())
        {
            var state = new State { Mode = 2, Routing = new(rules, fallback) };
            var (main, tun) = Core.Build(state, server, 33400, "Ethernet");
            var adapter = Core.Tun(JsonSerializer.Deserialize<Tunnel>(JsonSerializer.Serialize(tun)));
            var http = main["routing"]["rules"].AsArray();
            var tap = adapter["routing"]["rules"].AsArray();
            if (http.Count != 5 || tap.Count != 4 || http[0]["inboundTag"].AsArray().Count != 2 ||
                http[1]["domain"][0].ToString() != "geosite:google" ||
                http[2]["process"][0].ToString() != "chrome" || tap[1]["outboundTag"].ToString() != "s0" ||
                tap[2]["ip"][0].ToString() != "geoip:private" || tap[2]["outboundTag"].ToString() != "block" ||
                tap[3]["network"].ToString() != "tcp,udp" ||
                tap[3]["outboundTag"].ToString() != new[] { "s0", "bypass", "block" }[(int)fallback] ||
                http[4]["outboundTag"].ToString() != new[] { "proxy", "hr-direct", "hr-block" }[(int)fallback])
                throw new Exception("Rule order, tags or fallback");
            Check(main);
            Check(adapter);
        }
        var all = RouteRule.Fields.Select(kv => new RouteRule(kv.Key, kv.Value, RouteTarget.Direct)).ToArray();
        if (!RouteRule.Fields.Keys.SequenceEqual(["domain", "ip", "geosite", "geoip", "process", "port", "network", "protocol"]))
            throw new Exception("Unexpected rule choices");
        var previous = new RouteRule("user", "user@example.org", RouteTarget.Direct);
        if (previous.Condition()["user"][0].ToString() != previous.Value) throw new Exception("Legacy rule lost");
        Check(Core.Tun(new(33400, false, Routing: new(all, RouteTarget.Vpn))));
        var balanced = migrated.Compile(new J { ["balancerTag"] = "pool" }, "direct", "block");
        if (balanced[0]["balancerTag"].ToString() != "pool" || balanced[0]["outboundTag"] != null)
            throw new Exception("Balancer lost");
    }

    public static void Loopback()
    {
        using var local = new TcpListener(IPAddress.Loopback, 0);
        local.Start();
        using var self = Process.GetCurrentProcess();
        var server = Feed.Parse("""[{"outbounds":[{"protocol":"blackhole","tag":"proxy"}]}]""").Single();
        var process = new RouteRule("process", self.ProcessName + ".exe", RouteTarget.Direct);
        var ip = new RouteRule("ip", "127.0.0.1", RouteTarget.Block);
        void Probe(RouteRule[] rules, bool allowed)
        {
            int port = Random.Shared.Next(40000, 48000);
            var (config, _) = Core.Build(new State { Mode = 1, Routing = new(rules, RouteTarget.Block) }, server, port, null);
            var child = Core.Run(config);
            try
            {
                Task.Run(() => Core.Ready(child, port - 2)).WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
                using var socket = new TcpClient("127.0.0.1", port - 1);
                var stream = socket.GetStream();
                stream.Write(Encoding.ASCII.GetBytes($"CONNECT {local.LocalEndpoint} HTTP/1.1\r\nHost: {local.LocalEndpoint}\r\n\r\n"));
                bool connected = SpinWait.SpinUntil(local.Pending, allowed ? 4000 : 1000);
                if (connected != allowed) throw new Exception("HTTP process/first match: expected " + allowed);
                if (connected) local.AcceptTcpClient().Dispose();
            }
            finally { Core.Stop(child); }
        }
        Probe([process, ip], true);
        Probe([ip, process], false);
        Probe([], false);
    }
}
