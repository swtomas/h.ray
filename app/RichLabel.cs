using System.Globalization;

sealed class RichLabel
{
    record struct Run(string Text, Font Face, int Width, int Line);
    readonly List<Run> runs = new();
    readonly int lineHeight;
    public int Height { get; }
    static readonly Font emoji = new("Segoe UI Emoji", 11);
    const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
    public RichLabel(string text, Font font, int width, bool wrap = false)
    {
        lineHeight = Math.Max(emoji.Height, font.Height + 4);
        int x = 0, line = 0;
        int Measure(string value, Font face) => TextRenderer.MeasureText(value, face, Size.Empty, flags).Width;
        void Add(string word, Font face)
        {
            if (word.Length == 0) return;
            int size = Measure(word, face);
            if (wrap && x > 0 && x + size > width) { line++; x = 0; if (word == " ") return; }
            if (wrap && size > width && face == font)
            {
                var chars = StringInfo.GetTextElementEnumerator(word);
                while (chars.MoveNext())
                {
                    var part = chars.GetTextElement(); int w = Measure(part, face);
                    if (x + w > width) { line++; x = 0; }
                    runs.Add(new(part, face, w, line)); x += w;
                }
                return;
            }
            runs.Add(new(word, face, size, line)); x += size;
        }
        var elements = StringInfo.GetTextElementEnumerator(text.Replace("\r", ""));
        var buffer = new StringBuilder();
        void Flush() { if (buffer.Length > 0) { Add(buffer.ToString(), font); buffer.Clear(); } }
        while (elements.MoveNext())
        {
            var part = elements.GetTextElement();
            if (wrap && part == "\n") { Flush(); line++; x = 0; continue; }
            if (wrap && part == " ") { Flush(); Add(part, font); continue; }
            if (part.Contains('\uFE0F') || Rune.TryGetRuneAt(part, 0, out var rune) && rune.Value is >= 0x1f000 and <= 0x1faff or >= 0x2600 and <= 0x27bf)
            {
                Flush();
                Add(part, emoji);
            }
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
            TextRenderer.DrawText(g, run.Text, run.Face, new Rectangle(x, y, Math.Min(available, run.Width), Height == lineHeight ? bounds.Height : lineHeight), color, flags | TextFormatFlags.EndEllipsis);
            x += run.Width;
        }
    }
}
