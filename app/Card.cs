using static System.Math;
using static Theme;

sealed partial class HomeCanvas : Control
{
    const int Row = 56;
    readonly SoftButton power = new()
    {
        Glyph = "power", Text = "Подключиться", Font = Typography.Create(11, true),
        BackColor = Color.White, ForeColor = Bg
    };
    readonly Dictionary<string, (Image Flag, RichLabel Title)> labels = new();
    readonly Dictionary<string, RichLabel> descriptions = new();
    readonly Font title = Typography.Create(11, true), small = Typography.Create(9);

    public event Action Toggle;
    public HomeCanvas()
    {
        DoubleBuffered = true; ResizeRedraw = true; BackColor = Bg;
        frames.Tick += (_, _) => Invalidate(FlagBounds);
        VisibleChanged += (_, _) => { if (!Visible) { frames.Stop(); pointer = null; } };
        Controls.Add(power);
        power.Click += (_, _) => Toggle?.Invoke();
        Resize += (_, _) =>
        {
            int w = Max(1, Min(272, Width - 36));
            power.Bounds = new((Width - w) / 2, Height - 54, w, 44);
        };
    }
    public void SetPower(string text) => power.Text = text;
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Aim(FlagBounds.Contains(e.Location) ? e.Location : null);
    }
    protected override void OnMouseLeave(EventArgs e) { Aim(null); base.OnMouseLeave(e); }
    internal void DrawRow(Graphics g, Server item, int y, int w)
    {
        string name = item.Name;
        if (!labels.TryGetValue(name, out var label))
        {
            if (labels.Count >= 512) ClearLabels();
            var (code, text) = Flags.Split(name);
            labels[name] = label = (Flags.Load(code), new RichLabel(text, title, 0));
        }
        int left = 14;
        if (label.Flag != null) { g.DrawImage(label.Flag, 13, y + 12, 32, 32); left = 52; }
        string ping = item.PingText;
        int right = w - 14;
        int size = ping.Length == 0 ? 0 : TextRenderer.MeasureText(ping, small).Width;
        const TextFormatFlags f = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.PreserveGraphicsTranslateTransform | TextFormatFlags.PreserveGraphicsClipping;
        int available = right - size - left - 6;
        label.Title.Draw(g, new Rectangle(left + 2, y + 4, available, 25), Color.White);
        if (item.Info is { Length: > 0 } info)
        {
            if (!descriptions.TryGetValue(info, out var description))
                descriptions[info] = description = new RichLabel(info, small, 0);
            description.Draw(g, new Rectangle(left + 2, y + 28, available, 21), Color.Silver);
        }
        TextRenderer.DrawText(g, ping, small, new Rectangle(right - size, y, size, Row), Color.White, f);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width >= 54) DrawDashboard(e.Graphics, e.ClipRectangle);
    }
    void ClearLabels() { foreach (var pair in labels.Values) pair.Flag?.Dispose(); labels.Clear(); descriptions.Clear(); }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { frames.Dispose(); directFlag?.Dispose(); exitFlag?.Dispose(); title.Dispose(); small.Dispose(); ClearLabels(); }
        base.Dispose(disposing);
    }
}
