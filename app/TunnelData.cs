// The service runs as LocalSystem. Send data, never a path for the service to open.
// Both ends derive the same fixed filenames from the typed routing rules.
static class TunnelData
{
    internal const string Pipe = "hray-v2";

    static IEnumerable<string> Required(Tunnel tunnel)
    {
        if (tunnel.Routing == null) yield break;
        foreach (var kind in GeoFiles.Kinds)
            if (tunnel.Routing.Rules.Any(r => r.Kind == kind ||
                r.Kind is "ip" or "domain" or "sourceIP" or "localIP" &&
                r.Values().Any(v => v.StartsWith(kind + ":", StringComparison.OrdinalIgnoreCase))))
                yield return kind + ".dat";
    }

    internal static async Task Send(Stream pipe, Tunnel tunnel, CancellationToken token)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(tunnel);
        await pipe.WriteAsync(BitConverter.GetBytes(json.Length), token);
        await pipe.WriteAsync(json, token);
        foreach (var file in Required(tunnel))
        {
            await using var input = File.OpenRead(Path.Combine(GeoCategories.Current.Folder, file));
            if (input.Length is <= 0 or > GeoFiles.Limit) throw new InvalidDataException(file);
            await pipe.WriteAsync(BitConverter.GetBytes((int)input.Length), token);
            await input.CopyToAsync(pipe, token);
        }
    }

    internal static async Task<Tunnel> Receive(Stream pipe, string folder, CancellationToken token)
    {
        async Task<int> Size(int max)
        {
            var bytes = new byte[4];
            await pipe.ReadExactlyAsync(bytes, token);
            var length = BitConverter.ToInt32(bytes);
            return length > 0 && length <= max ? length : throw new InvalidDataException();
        }

        var json = new byte[await Size(32 * 1024 * 1024)];
        await pipe.ReadExactlyAsync(json, token);
        var tunnel = JsonSerializer.Deserialize<Tunnel>(json);
        foreach (var file in Required(tunnel))
        {
            var remaining = await Size(GeoFiles.Limit);
            await using var output = new FileStream(Path.Combine(folder, file), FileMode.CreateNew, FileAccess.Write);
            var buffer = new byte[81920];
            while (remaining > 0)
            {
                int count = Math.Min(remaining, buffer.Length);
                await pipe.ReadExactlyAsync(buffer.AsMemory(0, count), token);
                await output.WriteAsync(buffer.AsMemory(0, count), token);
                remaining -= count;
            }
        }
        return tunnel;
    }
}
