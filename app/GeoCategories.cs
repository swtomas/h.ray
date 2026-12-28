// Both Xray lists are protobuf messages with repeated entries (field 1).
// Read only the identifier in each entry, skipping the large IP/domain payload.
static class GeoCategories
{
    static readonly Lazy<string[]> sites = new(() => Load("geosite.dat"));
    static readonly Lazy<string[]> ips = new(() => Load("geoip.dat"));

    static string[] Load(string file)
    {
        try
        {
            using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, file));
            using var input = new BinaryReader(stream);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (stream.Position < stream.Length)
            {
                if (input.Read7BitEncodedInt() != 10) throw new InvalidDataException();
                int size = input.Read7BitEncodedInt();
                long end = stream.Position + size;
                if (size <= 0 || end > stream.Length || input.Read7BitEncodedInt() != 10)
                    throw new InvalidDataException();
                int length = input.Read7BitEncodedInt();
                if (length <= 0 || length > 256 || stream.Position + length > end)
                    throw new InvalidDataException();
                names.Add(Encoding.UTF8.GetString(input.ReadBytes(length)).ToLowerInvariant());
                stream.Position = end;
            }
            return names.Order(StringComparer.Ordinal).ToArray();
        }
        catch (Exception e) when (e is IOException or InvalidDataException or FormatException or UnauthorizedAccessException)
        {
            Diagnostics.Write(file + Diagnostics.Error(e));
            return [];
        }
    }

    static string[] List(string kind) => (kind == "geosite" ? sites : ips).Value;
    public static string Normalize(string kind, string input)
    {
        var value = input.Trim().ToLowerInvariant();
        return value.StartsWith(kind + ":") ? value[(kind.Length + 1)..] : value;
    }

    public static string Validate(string kind, string input)
    {
        string value = Normalize(kind, input);
        var name = kind == "geosite" ? value.Split('@')[0] : value.StartsWith('!') ? value[1..] : value;
        var list = List(kind);
        if (list.Length == 0) throw new ArgumentException($"Не удалось прочитать {kind}.dat");
        if (Array.BinarySearch(list, name, StringComparer.Ordinal) < 0)
            throw new ArgumentException($"В {kind}.dat нет категории «{name}»");
        return kind + ":" + value;
    }

    public static string[] Suggest(string kind, string input)
    {
        var prefix = Normalize(kind, input).TrimStart('!');
        return List(kind).Where(x => x.Contains(prefix, StringComparison.Ordinal))
            .OrderByDescending(x => x.StartsWith(prefix, StringComparison.Ordinal))
            .ThenBy(x => x.Length).Take(4).ToArray();
    }
}
