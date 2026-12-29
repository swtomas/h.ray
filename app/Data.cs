global using System.Text;
global using System.Text.Json;
global using System.Text.Json.Nodes;
global using System.Diagnostics;
global using System.Security.Cryptography;
global using Microsoft.Win32;
global using System.Runtime.InteropServices;
global using System.Net;
global using J = System.Text.Json.Nodes.JsonObject;
global using A = System.Text.Json.Nodes.JsonArray;

record Server(string Name, string Info, J Config)
{
    public string Ping = "";
    [System.Text.Json.Serialization.JsonIgnore] public bool Measuring;
    [System.Text.Json.Serialization.JsonIgnore] public string PingText => Measuring ? "…" : Ping ?? "";
}
class Feed
{
    public string Url = "", Title = "", Note = "", Usage = "";
    public int Hours = 12;
    public DateTime Updated;
    public int LastServer;
    public List<Server> Servers = new();
    static string Decode(string x)
    {
        try { return x.StartsWith("base64:", StringComparison.OrdinalIgnoreCase) ? Encoding.UTF8.GetString(Convert.FromBase64String(x[7..])) : x; } catch { return x; }
    }
    public (string Expiry, string Traffic, double Fraction) Details()
    {
        var values = new Dictionary<string, long>();
        foreach (var pair in Usage.Split(';'))
        {
            var parts = pair.Split('=', 2, StringSplitOptions.TrimEntries);
            if (parts.Length == 2 && long.TryParse(parts[1], out long v)) values[parts[0]] = v;
        }
        long exp = values.GetValueOrDefault("expire");
        string expiry = exp > 0 && exp < 253402300800 ? "До " + DateTimeOffset.FromUnixTimeSeconds(exp).ToLocalTime().ToString("dd.MM.yyyy  ·  HH:mm") : exp == 0 && values.ContainsKey("expire") ? "Бессрочно" : "Срок не указан";
        double used = (double)values.GetValueOrDefault("download") + values.GetValueOrDefault("upload");
        long total = values.GetValueOrDefault("total");
        string Size(double n) => n >= 1073741824 ? $"{n / 1073741824:0.##} ГиБ" : $"{n / 1048576:0.#} МиБ";
        string limit = total > 0 ? Size(total) : values.ContainsKey("total") ? "Без лимита" : "Лимит не указан";
        return (expiry, values.Count == 0 ? limit : Size(used) + "  /  " + limit, total > 0 ? Math.Clamp(used / total, 0, 1) : -1);
    }
    public static async Task<Feed> Load(string url, bool hw)
    {
        if (string.IsNullOrWhiteSpace(url)) throw new ArgumentException("Введите ссылку на подписку.");
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) || uri.Host.Length == 0)
            throw new ArgumentException("Проверьте ссылку на подписку.");
        if (uri.Scheme != "https") throw new Exception("Требуется HTTPS");
        using var client = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(16), MaxResponseContentBufferSize = 8388608 };
        var h = client.DefaultRequestHeaders;
        h.TryAddWithoutValidation("User-Agent", "Happ/4.8.17/Windows/h.ray"); h.Add("Accept", "application/json, */*;q=0.5");
        h.Add("x-device-os", "Windows"); h.Add("x-ver-os", Environment.OSVersion.Version.ToString()); h.Add("x-device-model", "Windows x64");
        if (hw) h.Add("x-hwid", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("h.ray/" + Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography", "MachineGuid", "")))).ToLowerInvariant());
        var pref = new UriBuilder(uri) { Path = uri.AbsolutePath.TrimEnd('/') + "/json" }.Uri;
        foreach (var u in uri.AbsolutePath.TrimEnd('/').EndsWith("/json") ? new[] { uri } : new[] { pref, uri })
        {
            using var r = await client.GetAsync(u);
            if (!r.IsSuccessStatusCode && u != uri) continue;
            r.EnsureSuccessStatusCode();
            string Header(string k) => r.Headers.TryGetValues(k, out var v) ? Decode(v.First()) : "";
            var f = new Feed { Url = uri.AbsoluteUri, Title = Header("profile-title"), Note = Header("announce"), Usage = Header("subscription-userinfo"), Updated = DateTime.UtcNow };
            if (f.Title == "") f.Title = uri.Host;
            if (int.TryParse(Header("profile-update-interval"), out int n)) f.Hours = Math.Clamp(n, 1, 720);
            try { f.Servers = Parse(await r.Content.ReadAsStringAsync()); }
            catch (JsonException) when (u != uri) { continue; }
            return f;
        }
        throw new Exception("Нет конфигурации Xray");
    }
    public void RestorePings(Feed previous)
    {
        var results = previous.Servers.Where(x => x.Ping.Length > 0 && x.Ping != "…").ToLookup(x => x.Name);
        foreach (var server in Servers)
        {
            var matches = results[server.Name];
            var old = matches.FirstOrDefault(x => JsonNode.DeepEquals(x.Config, server.Config));
            if (old != null) server.Ping = old.Ping;
        }
    }
    public static List<Server> Parse(string body)
    {
        body = body.Trim().TrimStart('\uFEFF');
        if (!body.StartsWith('[') && !body.StartsWith('{')) try { body = Encoding.UTF8.GetString(Convert.FromBase64String(body)); } catch { }
        var node = JsonNode.Parse(body);
        var list = new List<Server>();
        foreach (var c in (node as A ?? new A(node)).OfType<J>())
        {
            if (c["outbounds"] is not A outs || outs.Count == 0) continue;
            var name = (c["remarks"] ?? c["remark"] ?? c["name"])?.ToString() ?? "Сервер " + (list.Count + 1);
            var outbound = outs.FirstOrDefault(o => o["tag"]?.ToString() == "proxy") ?? outs[0];
            var lines = name.Split('\n', 2, StringSplitOptions.TrimEntries); name = lines[0];
            var info = new[] { (c["meta"] as J)?["serverDescription"], (c["meta"] as J)?["description"], c["description"], c["serverDescription"], c["server_description"], c["comment"], (c["metadata"] as J)?["description"], outbound["description"] }
             .Select(v => Decode(v?.ToString() ?? "").Trim()).FirstOrDefault(v => v.Length > 0);
            if (string.IsNullOrWhiteSpace(info)) info = lines.ElementAtOrDefault(1);
            if (string.IsNullOrWhiteSpace(info)) info = string.Join(" · ", new[] { outbound["protocol"], outbound["streamSettings"]?["network"], outbound["streamSettings"]?["security"] }.Where(v => !string.IsNullOrWhiteSpace(v?.ToString())));
            list.Add(new(name, info, c));
        }
        if (list.Count == 0) throw new JsonException("Нужна подписка в формате Xray JSON");
        return list;
    }
}
class State
{
    public List<Feed> Feeds = new();
    public int F, S, Mode = 1;
    public bool CheckUpdates = true, NotifyUpdates = true;
    public bool Logging, HW = true, Start, StartInTray, Connect, Kill, Switch;
    public RoutePlan Routing;
    public GeoSources Geo = new();
    // Compatibility with subscriptions and settings saved before 1.1.
    public string Rules = "[]", Apps = "";
    public bool OnlyApps, PingOnOpen, ParallelPing = true, KeepAlive = true;
    public Feed Current() => Feeds.ElementAtOrDefault(F);
    public Server Selected() => Current()?.Servers.ElementAtOrDefault(S);
    static string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "h.ray", "state.bin");
    static JsonSerializerOptions fmt = new() { IncludeFields = true };
    public void ChooseFeed(int index)
    {
        if (Current() is { } previous) previous.LastServer = S;
        F = index; S = Current()?.LastServer ?? 0;
    }
    public void Save()
    {
        if (Current() is { } current) current.LastServer = S;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path + ".tmp", ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(this, fmt), null, DataProtectionScope.CurrentUser));
        File.Move(path + ".tmp", path, true);
    }
    public static State Read()
    {
        if (!File.Exists(path)) return new();
        var state = JsonSerializer.Deserialize<State>(ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser), fmt);
        foreach (var server in state.Feeds.SelectMany(x => x.Servers))
            if (server.Ping is null or "…") server.Ping = "";
        return state;
    }
}
