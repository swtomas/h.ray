using System.Globalization;
using System.IO.Compression;

// GDI TextRenderer produces monochrome symbols. Lay out emoji as inline images.
sealed class RichLabel
{
    record struct Run(string Text, Image Icon, int Width, int Line);
    readonly List<Run> runs = new();
    readonly Font font;
    readonly int lineHeight;
    public int Height { get; }
    static readonly ZipArchive icons = LoadIcons();
    static ZipArchive LoadIcons()
    {
        try { return ZipFile.OpenRead(Path.Combine(AppContext.BaseDirectory, "emoji", "fluent.dat")); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { return null; }
    }
    static readonly Dictionary<string, Bitmap> images = new();
    static readonly string custom = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "h.ray", "emoji");
    static readonly bool hasCustom = Directory.Exists(custom);
    static Image Emoji(string element)
    {
        var key = string.Join("-", element.EnumerateRunes().Where(r => r.Value != 0xfe0f).Select(r => r.Value.ToString("x"))) + ".png";
        if (images.TryGetValue(key, out var icon)) return icon;
        string local = Path.Combine(custom, key);
        var entry = icons?.GetEntry(key);
        string flag = Path.Combine(AppContext.BaseDirectory, "flags", key);
        try
        {
            using var stream = hasCustom && File.Exists(local) ? File.OpenRead(local) : entry?.Open() ?? (File.Exists(flag) ? File.OpenRead(flag) : null);
            if (stream == null) return null;
            using var image = Image.FromStream(stream);
            return images[key] = new Bitmap(image);
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { return null; }
    }
    const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.PreserveGraphicsTranslateTransform | TextFormatFlags.PreserveGraphicsClipping;
    public RichLabel(string text, Font font, int width, bool wrap = false)
    {
        this.font = font; lineHeight = font.Height + 4;
        int x = 0, line = 0;
        int Measure(string value) => TextRenderer.MeasureText(value, font, Size.Empty, flags).Width;
        void Add(string word, Image image = null)
        {
            if (word.Length == 0) return;
            int size = image == null ? Measure(word) : lineHeight;
            if (wrap && x > 0 && x + size > width) { line++; x = 0; if (word == " ") return; }
            if (wrap && size > width && image == null)
            {
                var chars = StringInfo.GetTextElementEnumerator(word);
                while (chars.MoveNext())
                {
                    var part = chars.GetTextElement(); int w = Measure(part);
                    if (x + w > width) { line++; x = 0; }
                    runs.Add(new(part, null, w, line)); x += w;
                }
                return;
            }
            runs.Add(new(word, image, size, line)); x += size;
        }
        var elements = StringInfo.GetTextElementEnumerator(text.Replace("\r", ""));
        var buffer = new StringBuilder();
        void Flush() { if (buffer.Length > 0) { Add(buffer.ToString()); buffer.Clear(); } }
        while (elements.MoveNext())
        {
            var part = elements.GetTextElement();
            if (wrap && part == "\n") { Flush(); line++; x = 0; continue; }
            if (wrap && part == " ") { Flush(); Add(part); continue; }
            if ((part.Length > 1 || part[0] is >= '\u2000' and <= '\u32ff' or '©' or '®') && Emoji(part) is { } icon) { Flush(); Add(part, icon); }
            else buffer.Append(part);
        }
        Flush(); Height = (line + 1) * lineHeight;
    }
    public void Draw(Graphics g, Rectangle bounds, Color color)
    {
        int x = bounds.X, line = 0;
        foreach (var run in runs)
        {
            if (line != run.Line) { line = run.Line; x = bounds.X; }
            int y = bounds.Y + line * lineHeight;
            int available = bounds.Right - x;
            if (available <= 0) break;
            if (run.Icon != null)
            {
                if (available >= lineHeight) g.DrawImage(run.Icon, x, y + (bounds.Height == Height ? 0 : (bounds.Height - lineHeight) / 2), lineHeight, lineHeight);
            }
            else TextRenderer.DrawText(g, run.Text, font, new Rectangle(x, y, Math.Min(available, run.Width), Height == lineHeight ? bounds.Height : lineHeight), color, flags | TextFormatFlags.EndEllipsis);
            x += run.Width;
        }
    }
}
