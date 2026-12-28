// UTF-8. Each line is a block: TYPE,value[,value...],ACTION. MATCH is optional on import.
static class RouteFile
{
    const int MaxBytes = 16 * 1024 * 1024;
    static readonly Dictionary<string, string> names = new()
    {
        ["domain"] = "DOMAIN-SUFFIX", ["ip"] = "IP-CIDR", ["process"] = "PROCESS-NAME",
        ["geosite"] = "GEOSITE", ["geoip"] = "GEOIP", ["port"] = "DST-PORT",
        ["network"] = "NETWORK", ["protocol"] = "PROTOCOL",
        ["sourceIP"] = "SRC-IP-CIDR", ["sourcePort"] = "SRC-PORT", ["localIP"] = "LOCAL-IP",
        ["localPort"] = "LOCAL-PORT", ["inboundTag"] = "INBOUND-TAG", ["user"] = "USER",
        ["vlessRoute"] = "VLESS-ROUTE", ["attrs"] = "ATTRS"
    };
    static readonly Dictionary<string, string> kinds = names.ToDictionary(x => x.Value, x => x.Key);
    static string ActionName(RouteTarget target) => target == RouteTarget.Block ? "REJECT" : target.ToString().ToUpperInvariant();
    static RouteTarget Action(string value) => value.ToUpperInvariant() switch
    {
        "VPN" => RouteTarget.Vpn, "DIRECT" => RouteTarget.Direct, "REJECT" or "BLOCK" => RouteTarget.Block,
        _ => throw new ArgumentException("Ожидается VPN, DIRECT или REJECT")
    };

    public static string Export(RoutePlan plan)
    {
        var output = new StringBuilder().AppendLine("# h.ray 1");
        foreach (var rule in plan.Rules)
        {
            rule.Condition();
            var parts = rule.Values();
            string type = names[rule.Kind];
            if (rule.Kind == "domain")
            {
                if (parts.All(p => p.StartsWith("full:", StringComparison.Ordinal)))
                {
                    type = "DOMAIN";
                    parts = parts.Select(p => p[5..]).ToArray();
                }
                else if (parts.Any(p => p.Contains(':'))) type = "XRAY-DOMAIN";
            }
            output.Append(type).Append(',').AppendJoin(',', parts).Append(',').AppendLine(ActionName(rule.Target));
        }
        return output.Append("MATCH,").AppendLine(ActionName(plan.Fallback)).ToString();
    }

    // Most fields match any one of their values. Attributes form one compound condition.
    static string Key(RouteTarget target, string field, string value)
    {
        if (field == "domain" && (value.StartsWith("domain:") || value.StartsWith("full:")))
            value = value.ToLowerInvariant();
        if (field is "ip" or "localIP" or "sourceIP")
        {
            var pair = value.Split('/');
            if (IPAddress.TryParse(pair[0], out var address))
                value = address + "/" + (pair.Length == 1 ? address.GetAddressBytes().Length * 8 : int.Parse(pair[1]));
        }
        return $"{target}:{field}:{value}";
    }

    public static (RouteRule[] Added, RouteTarget Fallback, int Skipped) Import(RoutePlan draft, TextReader input)
    {
        var seen = new HashSet<string>();
        var added = new List<RouteRule>();
        RouteTarget? fallback = null;
        int line = 0, skipped = 0;
        string[] Unique(RouteRule rule)
        {
            if (rule.Kind == "attrs")
            {
                var attrs = rule.Condition()["attrs"].AsObject().OrderBy(x => x.Key, StringComparer.Ordinal);
                return seen.Add(Key(rule.Target, "attrs", JsonSerializer.Serialize(attrs))) ? [rule.Value] : [];
            }
            var (field, raw, normalized) = rule.Normalize();
            return raw.Where((v, i) => seen.Add(Key(rule.Target, field, normalized[i]))).ToArray();
        }
        foreach (var rule in draft.Rules)
        {
            try { Unique(rule); }
            catch (ArgumentException) { /* Leave incomplete edits in the draft. */ }
        }
        while (input.ReadLine() is { } raw)
        {
            line++;
            string text = raw.Trim();
            if (text == "" || text.StartsWith('#') || text == "rules:") continue;
            if (text.StartsWith("- ")) text = text[2..].TrimStart();
            try
            {
                if (text.Length > 16500 || text.Contains('\0')) throw new ArgumentException("Некорректная длина или символы");
                if (fallback != null) throw new ArgumentException("MATCH должен идти последним");
                var parts = text.Split(',', StringSplitOptions.TrimEntries);
                string type = parts[0].ToUpperInvariant();
                if (type == "MATCH" && parts.Length == 2) { fallback = Action(parts[1]); continue; }
                if (parts.Length < 3 || parts.Any(string.IsNullOrEmpty))
                    throw new ArgumentException("Укажите тип, значение и действие через запятую");
                string kind = type switch
                {
                    "DOMAIN" or "XRAY-DOMAIN" or "DOMAIN-KEYWORD" or "DOMAIN-REGEX" => "domain",
                    "IP-CIDR6" => "ip",
                    _ => kinds.GetValueOrDefault(type) ?? throw new ArgumentException("Неизвестный тип правила")
                };
                string prefix = type switch { "DOMAIN" => "full:", "DOMAIN-KEYWORD" => "keyword:", "DOMAIN-REGEX" => "regexp:", _ => "" };
                var values = parts[1..^1];
                var rule = new RouteRule(kind, string.Join(",", values.Select(v => prefix + v)), Action(parts[^1]));
                var fresh = Unique(rule);
                skipped += (kind == "attrs" ? 1 : values.Length) - fresh.Length;
                if (fresh.Length == 0) continue;
                if (added.Count + draft.Rules.Length >= RoutePlan.MaxRules)
                    throw new ArgumentException($"Превышен предел в {RoutePlan.MaxRules} правил");
                added.Add(rule with { Value = string.Join(",", fresh) });
            }
            catch (ArgumentException e) { throw new ArgumentException($"Строка {line}. {e.Message}", e); }
        }
        if (added.Count == 0 && skipped == 0 && fallback == null) throw new ArgumentException("В файле нет правил");
        return (added.ToArray(), fallback ?? draft.Fallback, skipped);
    }

    public static StreamReader Open(string path)
    {
        if (new FileInfo(path).Length > MaxBytes) throw new ArgumentException("Файл больше 16 МБ");
        return new StreamReader(path, new UTF8Encoding(false, true));
    }
}
