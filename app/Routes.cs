using System.Text.Json.Serialization;

[JsonConverter(typeof(JsonStringEnumConverter<RouteTarget>))]
enum RouteTarget { Vpn, Direct, Block }

record RouteRule(string Kind, string Value, RouteTarget Target)
{
    public static readonly Dictionary<string, string> Fields = new()
    {
        ["domain"] = "example.org, full:api.example.org",
        ["ip"] = "192.0.2.1, 10.0.0.0/8, ::1",
        ["geosite"] = "google, youtube",
        ["geoip"] = "ru, private",
        ["process"] = "chrome.exe, Discord.exe",
        ["port"] = "80, 443, 8000-8100",
        ["network"] = "tcp, udp",
        ["protocol"] = "http, tls, quic, bittorrent"
    };

    // Keep existing Beta 1 rules usable without offering those fields for new rules.
    internal static bool Supported(string kind) => kind != null && (Fields.ContainsKey(kind) ||
        kind is "sourceIP" or "sourcePort" or "localIP" or "localPort" or "inboundTag" or "user" or "vlessRoute" or "attrs");

    static string Address(string value)
    {
        var parts = value.Split('/');
        if (parts.Length > 2 || !IPAddress.TryParse(parts[0], out var ip) ||
            (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && parts[0].Split('.').Length != 4) ||
            parts.Length == 2 && (!int.TryParse(parts[1], out int bits) || bits < 0 || bits > ip.GetAddressBytes().Length * 8))
            throw new ArgumentException("Укажите IP-адрес или подсеть в формате CIDR");
        return value;
    }

    static string Domain(string value, GeoCategories geo)
    {
        if (value.StartsWith("geosite:", StringComparison.OrdinalIgnoreCase))
            return geo.Validate("geosite", value);
        var parts = value.Split(':', 2);
        if (parts.Length == 2 && parts[0] is ("regexp" or "keyword" or "dotless") && parts[1] != "") return value;
        if ((parts.Length == 2 && parts[0] is not ("domain" or "full")) || Uri.CheckHostName(parts[^1]) != UriHostNameType.Dns)
            throw new ArgumentException("Укажите домен без https:// и пути");
        return parts.Length == 1 ? "domain:" + value : value;
    }

    static string ProcessName(string value)
    {
        string name = value.Replace('\\', '/');
        if (!name.Contains('/') && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        if (name.Length == 0 || name.IndexOfAny(['*', '?', '"', '<', '>', '|']) >= 0)
            throw new ArgumentException("Проверьте имя процесса");
        return name;
    }

    static string Range(string value)
    {
        var bounds = value.Split('-');
        if (bounds.Length > 2 || !ushort.TryParse(bounds[0], out var start) ||
            !ushort.TryParse(bounds[^1], out var end) || start > end)
            throw new ArgumentException("Укажите число от 0 до 65535 или диапазон");
        return start == end ? start.ToString() : $"{start}-{end}";
    }

    static J Attributes(string[] entries)
    {
        var attrs = new J();
        foreach (var part in entries)
        {
            var pair = part.Split('=', 2, StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || pair[0] == "" || pair[1] == "" || attrs.ContainsKey(pair[0]))
                throw new ArgumentException("Укажите атрибуты в формате имя=значение");
            attrs[pair[0]] = pair[1];
        }
        return attrs;
    }

    internal string[] Values() => Value.Split([',', '\r', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    internal (string Field, string[] Raw, string[] Normalized) Normalize(GeoCategories geo = null)
    {
        geo ??= GeoCategories.Current;
        if (Kind == "Xray") throw new ArgumentException("Перенесите старое правило в блоки или удалите его");
        if (!Enum.IsDefined(Target) || !Supported(Kind) || Value == null || Value.Length > 16384)
            throw new ArgumentException("Проверьте тип и длину правила");
        var values = Values();
        if (values.Length == 0) throw new ArgumentException("Введите значение");
        var field = Kind switch { "geosite" => "domain", "geoip" => "ip", _ => Kind };
        string ConvertValue(string v) => Kind switch
        {
            "geoip" or "geosite" => geo.Validate(Kind, v),
            "domain" => Domain(v, geo),
            "ip" or "sourceIP" or "localIP" => v.StartsWith("geoip:", StringComparison.OrdinalIgnoreCase)
                ? geo.Validate("geoip", v) : Address(v),
            "port" or "localPort" or "sourcePort" or "vlessRoute" => Range(v),
            "process" => ProcessName(v),
            "network" => v.ToLowerInvariant() is "tcp" or "udp" ? v.ToLowerInvariant() : throw new ArgumentException("Выберите tcp или udp"),
            "protocol" => v.ToLowerInvariant() is "http" or "tls" or "quic" or "bittorrent" ? v.ToLowerInvariant() : throw new ArgumentException("Допустимы http, tls, quic и bittorrent"),
            _ => v
        };
        return (field, values, values.Select(ConvertValue).ToArray());
    }

    // Only these typed conditions may cross into the privileged TUN configuration.
    public J Condition(GeoCategories geo = null)
    {
        var (field, _, normalized) = Normalize(geo);
        var parts = normalized.Distinct().ToArray();
        JsonNode content = field switch
        {
            "attrs" => Attributes(parts),
            "port" or "localPort" or "sourcePort" or "vlessRoute" or "network" => string.Join(',', parts),
            _ => Core.Node(parts)
        };
        return new J { [field] = content };
    }
}

record RoutePlan(RouteRule[] Rules, RouteTarget Fallback)
{
    public const int MaxRules = 256;

    public A Compile(J vpn, string direct, string block, GeoCategories geo = null)
    {
        if (Rules.Length > MaxRules || !Enum.IsDefined(Fallback)) throw new ArgumentException("Проверьте список правил");
        var result = new A();
        void Append(J condition, RouteTarget target)
        {
            if (target == RouteTarget.Vpn && vpn["balancerTag"] != null)
                condition["balancerTag"] = vpn["balancerTag"].DeepClone();
            else condition["outboundTag"] = target switch
            {
                RouteTarget.Direct => direct,
                RouteTarget.Block => block,
                _ => vpn["outboundTag"].ToString()
            };
            result.Add(condition);
        }
        foreach (var rule in Rules) Append(rule.Condition(geo), rule.Target);
        Append(new J { ["network"] = "tcp,udp" }, Fallback);
        return result;
    }

    // The old JSON and application list remain active until an explicit save.
    public static RoutePlan Applications(State state)
    {
        if (string.IsNullOrWhiteSpace(state.Apps)) return null;
        var match = state.OnlyApps ? RouteTarget.Vpn : RouteTarget.Direct;
        var other = state.OnlyApps ? RouteTarget.Direct : RouteTarget.Vpn;
        return new([new("process", state.Apps, match)], other);
    }

    public static IEnumerable<J> LegacyRules(State state)
    {
        var json = JsonNode.Parse(state.Rules);
        return (json as A ?? json["rules"].AsArray()).OfType<J>();
    }

    public static RoutePlan Draft(State state)
    {
        if (state.Routing != null) return state.Routing;
        var apps = Applications(state);
        var rules = new List<RouteRule>(apps?.Rules ?? []);
        foreach (var old in LegacyRules(state))
        {
            var target = old["outboundTag"]?.ToString() switch
            {
                "direct" or "bypass" or "hr-direct" => RouteTarget.Direct,
                "block" or "blackhole" or "blocked" => RouteTarget.Block,
                "proxy" or "hr-main" => RouteTarget.Vpn,
                _ => (RouteTarget?)null
            };
            var fields = old.Where(x => x.Key is not ("type" or "outboundTag")).ToArray();
            if (target == null || fields.Length != 1 || !RouteRule.Supported(fields[0].Key))
            {
                rules.Add(new("Xray", old.ToJsonString(), RouteTarget.Vpn));
                continue;
            }
            var (field, value) = fields[0];
            string[] entries = value is A list ? list.Select(x => x?.ToString() ?? "").ToArray() : [value?.ToString() ?? ""];
            if (field == "domain")
                entries = entries.Select(x => x.Contains(':') ? x : "keyword:" + x).ToArray();
            if (value is J attrs) entries = attrs.Select(x => $"{x.Key}={x.Value}").ToArray();
            string geo = field == "domain" ? "geosite" : "geoip";
            if (field is "domain" or "ip" && entries.All(x => x.StartsWith(geo + ":")))
            {
                field = geo;
                entries = entries.Select(x => x[(geo.Length + 1)..]).ToArray();
            }
            rules.Add(new(field, string.Join(", ", entries), target.Value));
        }
        return new(rules.ToArray(), apps?.Fallback ?? RouteTarget.Vpn);
    }
}
