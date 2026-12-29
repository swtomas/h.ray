record GeoSources(
    string Geosite = "https://github.com/v2fly/domain-list-community/releases/latest/download/dlc.dat",
    string Geoip = "https://github.com/v2fly/geoip/releases/latest/download/geoip.dat")
{
    public string this[string kind] => kind == "geosite" ? Geosite : Geoip;
}

static class GeoFiles
{
    internal const int Limit = 64 * 1024 * 1024;
    internal static readonly string[] Kinds = ["geosite", "geoip"];
    static readonly SemaphoreSlim gate = new(1);
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(60), MaxResponseContentBufferSize = Limit };

    internal static bool Missing(string kind) => !File.Exists(Path.Combine(GeoCategories.Current.Folder, kind + ".dat"))
        || GeoCategories.Current.List(kind).Length == 0;

    static async Task Fetch(string kind, string url, string path, CancellationToken token)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.UserInfo != "")
            throw new ArgumentException($"Укажите HTTPS-ссылку для {kind}.");
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.UserAgent.ParseAdd("h.ray/" + Updates.Current);
            using var response = await http.SendAsync(request, token);
            response.EnsureSuccessStatusCode();
            await using var output = File.Create(path);
            await response.Content.CopyToAsync(output, token);
        }
        catch (Exception e) when (!token.IsCancellationRequested)
        {
            throw new InvalidDataException($"Не удалось скачать {kind}. Проверьте ссылку и подключение.", e);
        }
    }

    // Startup repairs the files independently, so one unavailable source cannot block the other.
    internal static async Task Ensure(State state, CancellationToken token)
    {
        await gate.WaitAsync(token);
        try
        {
            var errors = new List<string>();
            foreach (var kind in Kinds)
            {
                if (!Missing(kind)) continue;
                try { await Stage([kind], state.Geo, null, null, token, Fetch); }
                catch (Exception e) when (!token.IsCancellationRequested)
                {
                    Diagnostics.Write(kind + Diagnostics.Error(e));
                    errors.Add(kind);
                }
            }
            if (errors.Count != 0) throw new InvalidDataException("Не удалось загрузить " + string.Join(" и ", errors));
        }
        finally { gate.Release(); }
    }

    internal static async Task Save(GeoSources old, GeoSources next, RoutePlan plan, Action commit,
        CancellationToken token, Func<string, string, string, CancellationToken, Task> fetch = null)
    {
        await gate.WaitAsync(token);
        try
        {
            var changes = Kinds.Where(k => old[k] != next[k] || Missing(k)).ToArray();
            if (changes.Length == 0)
            {
                await Check(plan, GeoCategories.Current, [], token);
                token.ThrowIfCancellationRequested();
                commit();
            }
            else await Stage(changes, next, plan, commit, token, fetch ?? Fetch);
        }
        finally { gate.Release(); }
    }

    static async Task Stage(string[] changes, GeoSources sources, RoutePlan plan, Action commit,
        CancellationToken token, Func<string, string, string, CancellationToken, Task> fetch)
    {
        var folder = GeoCategories.Current.Folder;
        var stage = Directory.CreateDirectory(Path.Combine(folder, Guid.NewGuid().ToString("N")));
        try
        {
            foreach (var kind in Kinds)
            {
                var file = kind + ".dat";
                var path = Path.Combine(stage.FullName, file);
                if (changes.Contains(kind)) await fetch(kind, sources[kind], path, token);
                else if (plan != null && File.Exists(Path.Combine(folder, file)))
                    File.Copy(Path.Combine(folder, file), path);
            }
            await Check(plan, new(stage.FullName), changes, token);
            token.ThrowIfCancellationRequested();

            var installed = new Stack<string>();
            try
            {
                foreach (var kind in changes)
                {
                    var path = Path.Combine(folder, kind + ".dat");
                    var source = Path.Combine(stage.FullName, kind + ".dat");
                    if (File.Exists(path)) File.Replace(source, path, source + ".bak");
                    else File.Move(source, path);
                    installed.Push(kind);
                }
                commit?.Invoke();
            }
            catch
            {
                foreach (var kind in installed)
                {
                    var path = Path.Combine(folder, kind + ".dat");
                    var backup = Path.Combine(stage.FullName, kind + ".dat.bak");
                    if (File.Exists(backup)) File.Move(backup, path, true);
                    else File.Delete(path);
                }
                throw;
            }
            GeoCategories.Current = new(folder);
        }
        finally
        {
            try { stage.Delete(true); }
            catch (Exception e) { Diagnostics.Write("Geo cleanup" + Diagnostics.Error(e)); }
        }
    }

    // Ask Xray to load a category even if the user's rules do not reference the new file yet.
    static async Task Check(RoutePlan plan, GeoCategories geo, string[] changes, CancellationToken token)
    {
        var config = Core.Tun(new(33400, false, Routing: plan ?? new([], RouteTarget.Vpn)), geo);
        foreach (var kind in changes)
        {
            var name = geo.List(kind).FirstOrDefault();
            if (name == null) throw new InvalidDataException($"Некорректный файл {kind}.dat");
            var rule = new RouteRule(kind, name, RouteTarget.Vpn).Condition(geo);
            rule["outboundTag"] = "s0";
            config["routing"]["rules"].AsArray().Insert(0, rule);
        }
        using var test = Core.Run(config, true, geo: geo);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try { await test.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { if (!test.HasExited) test.Kill(); throw; }
        if (test.ExitCode != 0) throw new InvalidDataException("Xray отклонил правила или базы. Проверьте значения и категории.");
    }
}
