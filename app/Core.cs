using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.IO.Pipes;
using System.Security.Principal;
using System.ServiceProcess;

record Tunnel(int Port, bool Kill, bool Logging = false, RoutePlan Routing = null);
class Core
{
    public static JsonNode Node(object o) => JsonSerializer.SerializeToNode(o);
    static readonly object Sniffing = new { enabled = true, destOverride = new[] { "http", "tls", "quic" }, routeOnly = true };
    public static J Tun(Tunnel t, GeoCategories geo = null)
    {
        if (t.Port < 1024 || t.Port > 65000) throw new Exception();
        var outs = new A { Node(new { protocol = "socks", tag = "s0", settings = new { address = "127.0.0.1", port = t.Port } }) };
        var config = (J)Node(new { inbounds = new[] { new { protocol = "tun", tag = "tun", settings = new { name = "h.ray", gateway = new[] { "172.28.255.1/30", "fd26:1::1/126" }, dns = new[] { "1.1.1.1", "8.8.8.8" }, autoSystemRoutingTable = new[] { "0.0.0.0/0", "::/0" }, autoOutboundsInterface = "auto", autoSystemWfpBlockLeak = t.Kill ? new[] { "all" } : new[] { "dns", "misconfigtun" } } } }, outbounds = outs });
        if (t.Routing is { } plan)
        {
            config["outbounds"].AsArray().Add(Node(new { protocol = "freedom", tag = "bypass" }));
            config["outbounds"].AsArray().Add(Node(new { protocol = "blackhole", tag = "block" }));
            config["inbounds"][0]["sniffing"] = Node(Sniffing);
            var rules = plan.Compile(new J { ["outboundTag"] = "s0" }, "bypass", "block", geo);
            config["routing"] = new J { ["rules"] = rules };
        }
        return config;
    }
    [DllImport("iphlpapi.dll")] static extern int GetBestInterface(uint ip, out uint index);
    public static string Adapter()
    {
        var error = GetBestInterface(0x01010101, out uint id);
        if (error != 0) throw new System.ComponentModel.Win32Exception(error);
        return NetworkInterface.GetAllNetworkInterfaces().First(x => x.Supports(NetworkInterfaceComponent.IPv4) && x.GetIPProperties().GetIPv4Properties()?.Index == id).Name;
    }
    public static (J, Tunnel) Build(State s, Server server, int port, string nic, bool probe = false)
    {
        J c = (J)server.Config.DeepClone();
        c["log"] = Node(new { loglevel = "warning" });
        c.Remove("api"); c.Remove("metrics"); c.Remove("reverse");
        var outs = (A)c["outbounds"];
        foreach (var o in outs)
        {
            if (o["settings"] is not J settings || (settings["vnext"] ?? settings["servers"]) is not A endpoints) continue;
            if (o["protocol"]?.ToString() is not ("vless" or "vmess" or "socks" or "http" or "trojan" or "shadowsocks")) continue;
            if (endpoints.Count != 1 || endpoints[0] is not J endpoint) throw new Exception("Xray требует один адрес на outbound");
            settings.Remove("servers"); settings.Remove("vnext");
            foreach (var kv in endpoint) if (kv.Key != "users") settings[kv.Key] = kv.Value?.DeepClone();
            if (endpoint["users"] is A users)
            {
                if (users.Count > 1) throw new Exception("Xray требует одного пользователя");
                if (users.FirstOrDefault() is J user) foreach (var kv in user) settings[kv.Key] = kv.Value?.DeepClone();
            }
        }
        var plan = probe ? null : s.Routing;
        string UniqueTag(string basis)
        {
            string name = basis;
            for (int n = 1; outs.Any(o => o["tag"]?.ToString() == name); n++) name = basis + "-" + n;
            return name;
        }
        var primary = outs.FirstOrDefault(x => x["tag"]?.ToString() == "proxy") ?? outs[0];
        if (plan != null && primary["protocol"]?.ToString() is ("freedom" or "blackhole" or "dns") && primary["tag"]?.ToString() != "proxy")
            primary = outs.FirstOrDefault(x => x["protocol"]?.ToString() is not ("freedom" or "blackhole" or "dns")) ?? primary;
        primary["tag"] ??= UniqueTag("hr-main");
        string proxy = primary["tag"].ToString();
        // A subscription's freedom outbound may redirect traffic or use a detour.
        var direct = plan != null ? null : outs.FirstOrDefault(x => x["protocol"]?.ToString() == "freedom");
        if (direct == null) { direct = Node(new { protocol = "freedom" }); outs.Add(direct); }
        direct["tag"] ??= UniqueTag("hr-direct");

        if (nic != null) foreach (var o in outs)
        {
            if (o["protocol"]?.ToString() == "blackhole") continue;
            o["streamSettings"] ??= new J(); o["streamSettings"]["sockopt"] ??= new J();
            o["streamSettings"]["sockopt"]["interface"] = nic;
        }
        var original = c["inbounds"] as A;
        var ins = new A(); c["inbounds"] = ins;

        void Add(string tag, int p, string type = "socks")
        {
            var src = original?.FirstOrDefault(x => x["protocol"]?.ToString() == type);
            var a = Node(new { tag, listen = "127.0.0.1", port = p, protocol = type, settings = new { udp = true }, sniffing = Sniffing });
            if (plan == null && src?["sniffing"] != null) a["sniffing"] = src["sniffing"].DeepClone();
            ins.Add(a);
        }
        string Tag(string protocol) => plan != null ? protocol : original?.FirstOrDefault(x => x["protocol"]?.ToString() == protocol)?["tag"]?.ToString() ?? protocol;
        Add(Tag("socks"), port); Add(Tag("http"), port - 1, "http"); Add("hr-check", port - 2, "http");
        var check = Node(new { inboundTag = new[] { "hr-check" }, outboundTag = proxy });
        var balancer = (c["routing"]?["rules"] as A)?.LastOrDefault(r => r["balancerTag"] != null && r["domain"] == null && r["ip"] == null && r["port"] == null);
        if (balancer != null && outs.All(o => o["tag"]?.ToString() != "proxy"))
        {
            check.AsObject().Remove("outboundTag"); check["balancerTag"] = balancer["balancerTag"].DeepClone();
        }
        var rules = new A { check };
        c["routing"] ??= new J();
        var apps = probe || plan != null || s.Mode == 1 ? null : RoutePlan.Applications(s);
        var tunnel = plan ?? apps;
        if (plan != null)
        {
            // The TUN instance already decided which packets reach SOCKS. Do not
            // rematch them as traffic from xray.exe or apply the default a second time.
            if (s.Mode != 1) check["inboundTag"].AsArray().Add(Tag("socks"));
            var block = UniqueTag("hr-block");
            outs.Add(Node(new { protocol = "blackhole", tag = block }));
            rules = plan.Compile(check.AsObject(), direct["tag"].ToString(), block);
            rules.Insert(0, check.DeepClone());
            c["routing"].AsObject().Remove("script");
            c["routing"]["domainStrategy"] = "AsIs";
        }
        else
        {
            if (apps != null && s.Mode == 2)
            {
                var legacy = apps.Compile(check.AsObject(), direct["tag"].ToString(), "");
                foreach (var item in legacy)
                {
                    item["inboundTag"] = new A(Tag("http"));
                    rules.Add(item.DeepClone());
                }
            }
            if (!probe) foreach (var x in RoutePlan.LegacyRules(s)) rules.Add(x.DeepClone());
            if (c["routing"]["rules"] is A old) foreach (var x in old.OfType<J>()) rules.Add(x.DeepClone());
        }
        c["routing"]["rules"] = rules;
        return (c, new(port, s.Kill, s.Logging, tunnel));
    }
    public static Process Run(J c, bool test = false, Action<string> report = null, GeoCategories geo = null)
    {
        var dir = AppContext.BaseDirectory;
        var start = new ProcessStartInfo(Path.Combine(dir, "xray.exe"), "run " + (test ? "-test " : "") + "-c stdin: -format json") { WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardInputEncoding = new UTF8Encoding(false) };
        start.Environment["XRAY_LOCATION_ASSET"] = (geo ?? GeoCategories.Current).Folder;
        var p = Process.Start(start);
        if (report != null)
        {
            int lines = 0;
            void Output(object _, DataReceivedEventArgs e)
            {
                if (e.Data == null || Volatile.Read(ref lines) >= 25) return;
                string text = e.Data;
                if (!text.Contains("[Warning]") && !text.Contains("[Error]") && !text.Contains("fail", StringComparison.OrdinalIgnoreCase) && !text.Contains("panic")) return;
                string reason = Diagnostics.Classify(text);
                if (reason != "" && Interlocked.Increment(ref lines) <= 25) report("Xray: " + reason);
            }
            p.OutputDataReceived += Output; p.ErrorDataReceived += Output;
        }
        p.BeginOutputReadLine(); p.BeginErrorReadLine();
        try { Jobs.Track(p); p.StandardInput.Write(c.ToJsonString()); p.StandardInput.Close(); return p; } catch { Stop(p); throw; }
    }
    public static void Stop(Process p) { if (p == null) return; try { if (!p.HasExited) { p.Kill(true); p.WaitForExit(3000); } } finally { p.Dispose(); } }
    public static async Task Ready(Process p, int port)
    {
        for (int i = 0; i < 80 && !p.HasExited; i++)
        {
            await Task.Delay(80);
            try { using var client = new TcpClient(); await client.ConnectAsync(IPAddress.Loopback, port); if (!p.HasExited) return; } catch (SocketException) { }
        }
        if (p.HasExited) { p.WaitForExit(); Diagnostics.Write("Xray ended during startup, exit=" + p.ExitCode); }
        throw new Exception("Xray не запустился. Проверьте конфигурацию и порты.");
    }
    public static async Task<NamedPipeClientStream> Open(Tunnel t)
    {
        var pipe = new NamedPipeClientStream(".", TunnelData.Pipe, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
        try
        {
            Diagnostics.Inspect(); Diagnostics.Write("TUN: connecting to " + TunnelData.Pipe);
            await pipe.ConnectAsync(4000);
            Diagnostics.Write("TUN: pipe connected; sending parameters");
            using var sendTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await TunnelData.Send(pipe, t, sendTimeout.Token);
            var data = new byte[1];
            Diagnostics.Write("TUN: waiting for adapter");
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            if (await pipe.ReadAsync(data, timeout.Token) != 1) throw new IOException("Служба закрыла канал TUN");
            if (data[0] != 1)
            {
                using var reader = new StreamReader(pipe);
                var detail = await reader.ReadLineAsync(timeout.Token);
                if (t.Logging && detail != null) Diagnostics.Write("TUN service: " + detail);
                throw new Exception("Не удалось создать TUN. Проверьте журнал диагностики.");
            }
            Diagnostics.Write("TUN: adapter ready");
            return pipe;
        }
        catch { pipe.Dispose(); throw; }
    }
}
class Agent : ServiceBase
{
    CancellationTokenSource stop = new();
    Process tun;
    public Agent() { ServiceName = "hray"; }
    protected override void OnStart(string[] args)
    {
        _ = Task.Run(async () =>
        {
            try { await Serve(); }
            catch (Exception) { if (!stop.IsCancellationRequested) Environment.Exit(1); }
        });
    }
    protected override void OnStop() { stop.Cancel(); try { tun?.Kill(); } catch { } }
    async Task Serve()
    {
        var acl = new PipeSecurity();
        acl.AddAccessRule(new(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null), PipeAccessRights.ReadWrite, System.Security.AccessControl.AccessControlType.Allow));
        acl.AddAccessRule(new(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));
        while (!stop.IsCancellationRequested)
        {
            DirectoryInfo assets = null;
            try
            {
                using var pipe = NamedPipeServerStreamAcl.Create(TunnelData.Pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, acl);
                await pipe.WaitForConnectionAsync(stop.Token);
                assets = Directory.CreateTempSubdirectory("hray-");
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                timeout.CancelAfter(TimeSpan.FromSeconds(15));
                var request = await TunnelData.Receive(pipe, assets.FullName, timeout.Token);
                var geo = new GeoCategories(assets.FullName);
                using var reader = new StreamReader(pipe);
                var notes = new System.Collections.Concurrent.ConcurrentQueue<string>();
                string stage = "config";
                try
                {
                    var config = Core.Tun(request, geo);
                    stage = "starting xray"; tun = Core.Run(config, report: request.Logging ? notes.Enqueue : null, geo: geo);
                    stage = "waiting for adapter";
                    for (int i = 0; i < 50 && !tun.HasExited; i++)
                    {
                        await Task.Delay(120, stop.Token);
                        if (NetworkInterface.GetAllNetworkInterfaces().Any(x => x.Name == "h.ray" && x.OperationalStatus == OperationalStatus.Up)) break;
                    }
                    if (tun.HasExited || !NetworkInterface.GetAllNetworkInterfaces().Any(x => x.Name == "h.ray" && x.OperationalStatus == OperationalStatus.Up))
                    {
                        if (tun.HasExited) { tun.WaitForExit(); stage += " exit=" + tun.ExitCode; }
                        else stage += " timeout";
                        throw new IOException();
                    }
                }
                catch (Exception e)
                {
                    var failure = request.Logging ? stage + Diagnostics.Error(e) + " " + string.Join(" | ", notes.Take(8)) : "";
                    await pipe.WriteAsync(Encoding.UTF8.GetBytes("\0" + failure + "\n"), stop.Token);
                    continue;
                }
                await pipe.WriteAsync(new byte[] { 1 });
                var finished = tun.WaitForExitAsync(stop.Token);
                if (await Task.WhenAny(reader.ReadLineAsync(stop.Token).AsTask(), finished) == finished && request.Logging && !stop.IsCancellationRequested)
                    await pipe.WriteAsync(Encoding.UTF8.GetBytes($"exit={tun.ExitCode} " + string.Join(" | ", notes.TakeLast(6)) + "\n"));
            }
            catch { await Task.Delay(250); }
            finally
            {
                try { Core.Stop(tun); } catch (InvalidOperationException) { }
                tun = null;
                try { assets?.Delete(true); } catch (IOException) { }
            }
        }
    }
}
