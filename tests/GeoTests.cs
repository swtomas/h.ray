using System.IO.Pipes;

static class GeoTests
{
    // Tiny protobuf lists keep the standard suite independent of the network.
    static byte[] List(string kind, params string[] categories)
    {
        byte[] entry = kind == "geosite"
            ? [8, 2, 18, 8, .. "test.org"u8]
            : [10, 4, 192, 0, 2, 0, 16, 24];
        var bytes = new List<byte>();
        foreach (var category in categories)
        {
            var name = Encoding.ASCII.GetBytes(category);
            bytes.AddRange([10, (byte)(name.Length + entry.Length + 4), 10, (byte)name.Length,
                .. name, 18, (byte)entry.Length, .. entry]);
        }
        return bytes.ToArray();
    }

    static string PathFor(string kind) => Path.Combine(GeoCategories.Current.Folder, kind + ".dat");
    public static void Prepare()
    {
        Directory.CreateDirectory(GeoCategories.Current.Folder);
        File.WriteAllBytes(PathFor("geosite"), List("geosite", "GOOGLE", "YOUTUBE"));
        File.WriteAllBytes(PathFor("geoip"), List("geoip", "PRIVATE", "RU"));
    }

    public static async Task Live()
    {
        var temp = Directory.CreateTempSubdirectory();
        try
        {
            GeoCategories.Current = new(temp.FullName);
            var state = new State();
            await GeoFiles.Ensure(state, default);
            var timestamp = File.GetLastWriteTimeUtc(PathFor("geoip"));
            File.Delete(PathFor("geosite"));
            await GeoFiles.Ensure(state, default);
            if (File.GetLastWriteTimeUtc(PathFor("geoip")) != timestamp) throw new Exception("Unneeded download");
            RoutingTests.Run();
            await Pipe();
        }
        finally { temp.Delete(true); }
    }

    static async Task Pipe()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var token = timeout.Token;
        var name = "hray-test-" + Guid.NewGuid().ToString("N");
        using var server = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
        await Task.WhenAll(server.WaitForConnectionAsync(token), client.ConnectAsync(token));
        var temp = Directory.CreateTempSubdirectory();
        try
        {
            var request = new Tunnel(33400, false, Routing: new([
                new("domain", "geosite:google", RouteTarget.Vpn), new("geoip", "private", RouteTarget.Direct)
            ], RouteTarget.Block));
            var receive = TunnelData.Receive(server, temp.FullName, token);
            await TunnelData.Send(client, request, token);
            var geo = new GeoCategories(temp.FullName);
            var config = Core.Tun(await receive, geo);
            using var test = Core.Run(config, true, geo: geo);
            await test.WaitForExitAsync(token);
            if (test.ExitCode != 0) throw new Exception("TUN geodata");
        }
        finally { temp.Delete(true); }
    }

    public static async Task Run()
    {
        await Pipe();
        var original = new GeoSources();
        var custom = original with { Geosite = "https://example.org/custom.dat" };
        var plan = new RoutePlan([new("geosite", "custom", RouteTarget.Block)], RouteTarget.Vpn);
        Task Fetch(string kind, string url, string path, CancellationToken token)
        {
            if (kind != "geosite" || url != custom.Geosite) throw new Exception("Unexpected download");
            return File.WriteAllBytesAsync(path, List(kind, "CUSTOM"), token);
        }
        try
        {
            await GeoFiles.Save(original, custom, plan, () => throw new IOException("rollback"), default, Fetch);
            throw new Exception("Save failure ignored");
        }
        catch (IOException e) when (e.Message == "rollback") { }
        if (!new GeoCategories(GeoCategories.Current.Folder).List("geosite").Contains("google"))
            throw new Exception("Rollback failed");

        try
        {
            await GeoFiles.Save(original, custom, new([], RouteTarget.Vpn), () => throw new Exception("Swapped databases saved"),
                default, (_, _, path, token) => File.WriteAllBytesAsync(path, List("geoip", "RU"), token));
            throw new Exception("Swapped databases accepted");
        }
        catch (InvalidDataException) { }
        bool committed = false;
        await GeoFiles.Save(original, custom, plan, () => committed = true, default, Fetch);
        if (!committed || !GeoCategories.Suggest("geosite", "cus").Contains("custom"))
            throw new Exception("Stale suggestions");
        try
        {
            await GeoFiles.Save(custom, original, new([], RouteTarget.Vpn), () => throw new Exception("Bad database saved"),
                default, (_, _, path, token) => File.WriteAllTextAsync(path, "bad", token));
            throw new Exception("Bad database accepted");
        }
        catch (InvalidDataException) { }
        if (!new GeoCategories(GeoCategories.Current.Folder).List("geosite").Contains("custom"))
            throw new Exception("Working database lost");
        Prepare();
        GeoCategories.Current = new(GeoCategories.Current.Folder);
    }
}
