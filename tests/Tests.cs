class Tests
{
    public static void Profiles()
    {
        var profiles = Feed.Parse(Console.In.ReadToEnd());
        var state = new State(); var link = new Link();
        foreach (var server in profiles)
        {
            using var test = Core.Run(Core.Build(state, server, 33400, null).Item1, true);
            test.WaitForExit();
            if (test.ExitCode != 0) { Console.WriteLine("Config rejected"); continue; }
            link.Ping(state, server).GetAwaiter().GetResult();
            Console.WriteLine($"OK {server.Ping} · description={server.Config["meta"]?["serverDescription"] != null && server.Info == server.Config["meta"]["serverDescription"].ToString()}");
        }
    }
    sealed class Probe : HttpMessageHandler
    {
        public int Count;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Count++; return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
        }
    }
    static void TestSubscriptions()
    {
        try { Feed.Load("  ", false).GetAwaiter().GetResult(); throw new Exception("Empty subscription accepted"); }
        catch (ArgumentException e) when (e.Message == "Введите ссылку на подписку.") { }
        const string body = """[{"remarks":"No hosts found","outbounds":[{"protocol":"freedom"}]}]""";
        var previous = new Feed { Servers = Feed.Parse(body) };
        var server = previous.Servers.Single();
        if (server.PingText != "") throw new Exception("Missing ping");
        server.Ping = "42 мс"; server.Measuring = true;
        var options = new JsonSerializerOptions { IncludeFields = true };
        var restored = JsonSerializer.Deserialize<Feed>(JsonSerializer.Serialize(previous, options), options);
        var refreshed = new Feed { Servers = Feed.Parse(body) };
        refreshed.RestorePings(restored);
        if (restored.Servers.Single().Measuring || refreshed.Servers.Single().PingText != "42 мс") throw new Exception("Ping persistence");
        var (main, tunnel) = Core.Build(new State { Mode = 1, Apps = "chrome.exe" }, server, 33400, null);
        if (tunnel.Routing != null || main["routing"]["rules"].AsArray().Any(rule => rule["process"] != null)) throw new Exception("System proxy process filter");
    }
    public static void Offline()
    {
        if (Link.ParseAddress("""{"success":false}""") != null || Link.ParseAddress("""{"ip":"bad"}""") != null ||
            Link.ParseAddress("""{"ip":"2001:db8::1","country":"SE"}""") != new PublicAddress("2001:db8::1", "SE") ||
            Link.ParseAddress("""{"ip":"192.0.2.1","country_code":"de"}""") != new PublicAddress("192.0.2.1", "DE"))
            throw new Exception("Public address");
        if (new Traffic(5020, 100).RateSince(new(20, 200), 2) != new Traffic(2500, 0) ||
            HomeCanvas.Speed(1048576) != "1 МБ/с" || HomeCanvas.Speed(null) != "—") throw new Exception("Traffic rates");
        if (Updates.Number("1.10") <= Updates.Number("1.9") || Updates.Number("1.0") != Updates.Number("1.0.0")) throw new Exception("Version order");
        if (Updates.IsNewer("1.0", Updates.Current) || Updates.IsNewer("1.0.2", "1.1-beta.2") ||
            !Updates.IsNewer("1.1", "1.1-beta.2") || Updates.IsNewer("1.1", "1.1.0"))
            throw new Exception("Stable update for beta");
        byte[] sample = [1, 2, 3];
        var release = JsonSerializer.Serialize(new { tag_name = "v1.1", assets = new[] { new { name = "h.ray-Setup-x64.exe", size = 3, digest = "sha256:" + Convert.ToHexString(SHA256.HashData(sample)), browser_download_url = "https://github.com/swtomas/h.ray/releases/download/v1.1/h.ray-Setup-x64.exe" } } });
        var asset = Updates.ReadAsset("1.1", release);
        try { Updates.ReadAsset("1.2", release); throw new Exception("Wrong tag"); } catch (InvalidDataException) { }
        void Copy(byte[] bytes) => Updates.CopyVerified(new MemoryStream(bytes), Stream.Null, asset, new Progress<int>(), default).GetAwaiter().GetResult();
        Copy(sample);
        foreach (var bad in new byte[][] { [1, 2], [1, 2, 4], [1, 2, 3, 4] })
        {
            try { Copy(bad); throw new Exception("Invalid download accepted"); } catch (InvalidDataException) { }
        }
        TestSubscriptions();
        RoutingTests.Run();
        GeoTests.Run().GetAwaiter().GetResult();
        var memory = new State { Feeds = [new Feed(), new Feed()], S = 2 };
        if (memory.PingOnOpen) throw new Exception("Ping default");
        memory.ChooseFeed(1); memory.S = 3; memory.ChooseFeed(0);
        if (memory.S != 2) throw new Exception("First feed");
        memory.ChooseFeed(1); if (memory.S != 3) throw new Exception("Second feed");
        foreach (bool warm in new[] { true, false })
        {
            var handler = new Probe(); using var client = new HttpClient(handler);
            Link.Measure(client, warm).GetAwaiter().GetResult();
            if (handler.Count != (warm ? 2 : 1)) throw new Exception("Ping warmup");
        }
        int calls = 0;
        var states = new Queue<System.ServiceProcess.ServiceControllerStatus>([System.ServiceProcess.ServiceControllerStatus.Stopped, System.ServiceProcess.ServiceControllerStatus.StartPending, System.ServiceProcess.ServiceControllerStatus.Running]);
        ServiceGuard.WaitReady(states.Dequeue, () => { calls++; return Task.CompletedTask; }, CancellationToken.None).GetAwaiter().GetResult();
        ServiceGuard.WaitReady(() => System.ServiceProcess.ServiceControllerStatus.Running, () => throw new Exception("Duplicate start"), CancellationToken.None).GetAwaiter().GetResult();
        if (calls != 1) throw new Exception("Recovery");

        var server = Feed.Parse("""[{"outbounds":[{"protocol":"vless","settings":{"address":"node.example"},"streamSettings":{"security":"tls","tlsSettings":{"serverName":"sni.example"}}},{"protocol":"hysteria","settings":{"address":"node.example"},"streamSettings":{"security":"tls"}}]}]""").Single();
        var state = new State { Rules = """[{"domain":["example.org"],"outboundTag":"hr-main"}]""" };
        var (main, tunnel) = Core.Build(state, server, 33400, "Ethernet");
        foreach (bool only in new[] { true, false })
        {
            var filterState = new State { Mode = 2, Apps = "chrome.exe, Discord, chrome", OnlyApps = only };
            var (local, request) = Core.Build(filterState, Feed.Parse("""[{"outbounds":[{"protocol":"socks","tag":"proxy","settings":{"address":"127.0.0.1","port":8888}}]}]""").Single(), 33400, "Ethernet");
            var adapter = Core.Tun(request);
            if (adapter["routing"]["rules"][0]["process"].AsArray().Count != 2 ||
               adapter["routing"]["rules"][0]["outboundTag"].ToString() != (only ? "s0" : "bypass") ||
               local["routing"]["rules"][1]["process"][0].ToString() != "chrome") throw new Exception("Process policy");
            foreach (var cfg in new[] { local, adapter })
            {
                using var test = Core.Run(cfg, true); test.WaitForExit(); if (test.ExitCode != 0) throw new Exception("Process config");
            }
        }
        int count = 0;
        Link.PrepareEndpoints(main, new(), host => { count++; return Task.FromResult(new[] { IPAddress.Parse("192.0.2.1") }); }).GetAwaiter().GetResult();
        var outs = main["outbounds"];
        if (count != 1 || outs[0]["settings"]["address"].ToString() != "192.0.2.1" || outs[0]["streamSettings"]["tlsSettings"]["serverName"].ToString() != "sni.example" || outs[1]["streamSettings"]["tlsSettings"]["serverName"].ToString() != "node.example" || server.Config["outbounds"][0]["settings"]["address"].ToString() != "node.example") throw new Exception("Bootstrap");
        if (Core.Tun(tunnel)["outbounds"].AsArray().Count != 1 || main["routing"]["rules"].AsArray().Count != 2) throw new Exception("Routing");
    }
    public static void Run()
    {
        Offline();
        RoutingTests.Loopback();
        if (MainWindow.Duration(TimeSpan.FromSeconds(3599)) != "59:59" || MainWindow.Duration(TimeSpan.FromSeconds(3600)) != "01:00:00") throw new Exception("Timer");
        var described = Feed.Parse("""[{"remarks":"RU","meta":{"serverDescription":"YouTube без рекламы"},"outbounds":[{"protocol":"vless"}]}]""").Single();
        if (described.Info != "YouTube без рекламы") throw new Exception("Server description");
        if (Flags.Split("🇩🇪 Test") != ("DE", "Test")) throw new Exception("Country code");
        var legacy = Feed.Parse("""[{"remarks":"Legacy","outbounds":[{"protocol":"vless","streamSettings":{"security":"tls","tlsSettings":{"serverName":"example.org"}},"settings":{"vnext":[{"address":"example.org","port":443,"users":[{"id":"d342223c-110b-4d5b-ab29-b7cf5085d971","encryption":"none"}]}]}}]}]""").Single();
        using (var check = Core.Run(Core.Build(new State(), legacy, 33400, null).Item1, true)) { check.WaitForExit(); if (check.ExitCode != 0) throw new Exception("Legacy VLESS"); }
        var server = Feed.Parse("""[{"remarks":"🇩🇪 Test","description":"Example","outbounds":[{"protocol":"freedom","tag":"proxy"}]}]""").Single();
        if (server.Info != "Example" || Flags.Split(server.Name).Item2 != "Test") throw new Exception("Feed");
        var info = Feed.Parse("""[{"remarks":"A","description":"  ","outbounds":[{"protocol":"vless","streamSettings":{"network":"xhttp","security":"tls"}}]},{"remarks":"B","metadata":{"description":"Example"},"outbounds":[{"protocol":"freedom"}]}]""");
        if (info[0].Info != "vless · xhttp · tls" || info[1].Info != "Example") throw new Exception("Card details");
        var state = new State { Rules = """[{"domain":["example.org"],"outboundTag":"proxy"}]""" };
        var (main, tun) = Core.Build(state, server, 33400, "Ethernet");
        foreach (var config in new[] { main, Core.Tun(tun), Core.Tun(tun with { Kill = true }) })
        {
            using var test = Core.Run(config, true); test.WaitForExit(); if (test.ExitCode != 0) throw new Exception(config.ToJsonString());
        }
        // Send the check through a loopback SOCKS hop, then directly to the test listener.
        var hop = Feed.Parse("""[{"outbounds":[{"protocol":"socks","tag":"proxy","settings":{"address":"127.0.0.1","port":33400}},{"protocol":"freedom","tag":"direct"}],"routing":{"rules":[{"inboundTag":["socks"],"outboundTag":"direct"}]}}]""").Single();
        var configWithStats = Core.Build(new State(), hop, 33400, null).Item1;
        var meter = TrafficMeter.Enable(configWithStats, 33397, null);
        var p = Core.Run(configWithStats);
        try
        {
            Task.Run(() => Core.Ready(p, 33398)).WaitAsync(TimeSpan.FromSeconds(12)).GetAwaiter().GetResult();
            var local = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0); local.Start();
            var accept = local.AcceptTcpClientAsync();
            using var sock = new System.Net.Sockets.TcpClient("127.0.0.1", 33398);
            var stream = sock.GetStream(); stream.ReadTimeout = 4000;
            stream.Write(Encoding.ASCII.GetBytes($"CONNECT {local.LocalEndpoint} HTTP/1.1\r\nHost: {local.LocalEndpoint}\r\n\r\n"));
            using var reader = new StreamReader(stream, Encoding.ASCII);
            if (!reader.ReadLine().Contains("200") || !accept.Wait(5000)) throw new Exception("Proxy");
            while (reader.ReadLine() is { Length: > 0 }) { }
            using var peer = accept.Result;
            using var remote = peer.GetStream();
            remote.ReadTimeout = 4000;
            stream.Write(new byte[512]);
            remote.ReadExactly(new byte[512]);
            remote.Write("ok\r\n"u8);
            if (reader.ReadLine() != "ok") throw new Exception("Loopback reply");
            var counters = meter.ProxyCounters().GetAwaiter().GetResult();
            if (counters.Up < 512 || counters.Down < 4) throw new Exception($"Missing proxy traffic: {counters}");
            local.Stop();
        }
        finally { Core.Stop(p); }
    }
}
