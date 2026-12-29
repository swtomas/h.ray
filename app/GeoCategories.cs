// Both Xray lists are protobuf messages with repeated entries (field 1).
// Index names and inspect a sample record. Xray can accept the wrong list type in -test mode.
sealed class GeoCategories(string directory)
{
    internal static GeoCategories Current = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "h.ray", "geo"));
    internal readonly string Folder = directory;
    readonly Lazy<string[]> sites = new(() => Load(directory, "geosite.dat"));
    readonly Lazy<string[]> ips = new(() => Load(directory, "geoip.dat"));

    static string[] Load(string folder, string file)
    {
        try
        {
            using var stream = File.OpenRead(Path.Combine(folder, file));
            using var input = new BinaryReader(stream);
            if (stream.Length > GeoFiles.Limit) throw new InvalidDataException();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool typed = false;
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
                if (!typed && stream.Position < end && input.Read7BitEncodedInt() == 18)
                {
                    int recordSize = input.Read7BitEncodedInt();
                    if (recordSize <= 0 || stream.Position + recordSize > end) throw new InvalidDataException();
                    // CIDR starts with bytes (1). Domain starts with its enum (1) or value (2).
                    int tag = input.Read7BitEncodedInt();
                    if (file == "geoip.dat" ? tag != 10 : tag is not (8 or 18))
                        throw new InvalidDataException();
                    typed = true;
                }
                stream.Position = end;
            }
            if (!typed) throw new InvalidDataException();
            return names.Order(StringComparer.Ordinal).ToArray();
        }
        catch (Exception e) when (e is IOException or InvalidDataException or FormatException or UnauthorizedAccessException)
        {
            Diagnostics.Write(file + Diagnostics.Error(e));
            return [];
        }
    }

    internal string[] List(string kind) => (kind == "geosite" ? sites : ips).Value;
    static string Normalize(string kind, string input)
    {
        var value = input.Trim().ToLowerInvariant();
        return value.StartsWith(kind + ":") ? value[(kind.Length + 1)..] : value;
    }

    public string Validate(string kind, string input)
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
        return Current.List(kind).Where(x => x.Contains(prefix, StringComparison.Ordinal))
            .OrderByDescending(x => x.StartsWith(prefix, StringComparison.Ordinal))
            .ThenBy(x => x.Length).Take(4).ToArray();
    }
}
