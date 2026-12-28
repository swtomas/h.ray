using System.Drawing.Drawing2D;
using static System.Math;

using static Theme;

sealed partial class HomeCanvas : Control
{
    const int Row = 56, CapHeight = 44, Header = 35, Closed = 106;
    readonly System.Windows.Forms.Timer motion = new() { Interval = 15 };
    readonly Stopwatch elapsed = new();
    readonly Dictionary<string, (Image Flag, RichLabel Title)> labels = new();
    readonly Dictionary<string, RichLabel> descriptions = new();
    readonly Font title = Typography.Create(11, true), small = Typography.Create(9), symbol = new("Segoe MDL2 Assets", 12);
    readonly ToolTip hint = new();
    readonly State state;
    double amount, from;
    int offset, wheel, hover = -10, pressed = -10;
    bool measuring;
    string power = "Подключиться";
    public bool Expanded { get; private set; }
    public event Action Toggle, OpenFeed, Opened, Measure;
    public event Action<Server> SelectServer;

    List<Server> Items => state.Current()?.Servers;
    int Count => Items?.Count ?? 0;
    int VisibleRows => Min(Count, Max(1, (Height - 16 - CapHeight - Header) / Row));
    int Full => Max(Closed, CapHeight + Header + Row * VisibleRows + 8);
    int Limit => Max(0, Count * Row - (Full - CapHeight - Header - 8));
    public bool AtBottom => offset == Limit;
    Rectangle Area
    {
        get
        {
            int w = Max(1, Min(316, Width - 24)), h = Closed + (int)Round((Full - Closed) * amount);
            return new((Width - w) / 2, Height - h - 5, w, h);
        }
    }
    public HomeCanvas(State state)
    {
        DoubleBuffered = true; ResizeRedraw = true; BackColor = Bg;
        this.state = state;
        frames.Tick += (_, _) => Invalidate(FlagBounds);
        VisibleChanged += (_, _) => { if (!Visible) { frames.Stop(); pointer = null; } };
        Dock = DockStyle.Fill; TabStop = true; AccessibleName = "Подключение и серверы";
        motion.Tick += (_, _) =>
        {
            double t = Min(1, elapsed.Elapsed.TotalMilliseconds / 280);
            amount = from + ((Expanded ? 1 : 0) - from) * t * t * (3 - 2 * t);
            if (t >= 1) motion.Stop();
            Invalidate();
        };
    }
    public void SetPower(string text)
    {
        if (power == text) return;
        power = text; Invalidate(Area);
    }
    public void Slide(bool open, bool instant = false)
    {
        if (open && Count == 0) { OpenFeed?.Invoke(); return; }
        if (open && !Expanded) { offset = Clamp((state.S - VisibleRows / 2) * Row, 0, Limit); Focus(); Opened?.Invoke(); }
        if (open) Aim(null);
        Expanded = open; from = amount; hover = -10; hint.RemoveAll();
        if (instant) { motion.Stop(); amount = open ? 1 : 0; Invalidate(); return; }
        elapsed.Restart(); motion.Start();
    }
    public void Measuring(bool value) { measuring = value; Invalidate(Area); }
    public void Scroll(int delta) { hover = -10; hint.RemoveAll(); offset = Clamp(offset + delta, 0, Limit); Invalidate(Area); }
    public void Wheel(MouseEventArgs e)
    {
        if (!Expanded) return;
        wheel += e.Delta * Row; Scroll(-wheel / 120); wheel %= 120;
    }
    protected override void OnMouseWheel(MouseEventArgs e) => Wheel(e);
    protected override bool ProcessCmdKey(ref Message msg, Keys key)
    {
        if (Expanded && Count > 0)
        {
            if (key is Keys.Up or Keys.Down)
            {
                int index = hover >= 0 ? hover : state.S;
                hover = Clamp(index + (key == Keys.Down ? 1 : -1), 0, Max(0, Count - 1));
                offset = Clamp(offset, (hover + 1 - VisibleRows) * Row, hover * Row); Invalidate(Area); return true;
            }
            if (key == Keys.Enter && hover >= 0 && hover < Count) { SelectServer?.Invoke(Items[hover]); return true; }
            int step = key switch { Keys.PageUp => -VisibleRows * Row, Keys.PageDown => VisibleRows * Row, _ => 0 };
            if (step != 0) { Scroll(step); return true; }
            if (key == Keys.Escape) { Slide(false); return true; }
        }
        else if (key == Keys.Down) { Slide(true); return true; }
        if (key == Keys.Space) { Toggle?.Invoke(); return true; }
        return base.ProcessCmdKey(ref msg, key);
    }
    int Hit(Point pt)
    {
        var box = Area;
        if (!box.Contains(pt)) return -10;
        int y = pt.Y - box.Top;
        if (motion.Enabled) return -5;
        if (y < CapHeight) return -1;
        if (!Expanded) return -2;
        if (y < CapHeight + Header) return pt.X >= box.Right - 40 ? -3 : -4;
        int index = (y - CapHeight - Header + offset) / Row;
        return index < Count && pt.Y < box.Bottom - 7 ? index : -5;
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus(); pressed = Hit(e.Location);
        if (pressed != -10) return;
        if (Expanded && Count > 0) { Slide(false); return; }
        base.OnMouseDown(e);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        int hit = Hit(e.Location);
        if (hit != pressed || e.Button != MouseButtons.Left) return;
        switch (hit)
        {
            case -1: Toggle?.Invoke(); break;
            case -2: Slide(true); break;
            case -3: Slide(false); break;
            case -4: if (!measuring) Measure?.Invoke(); break;
            case >= 0: SelectServer?.Invoke(Items[hit]); break;
        }
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Aim(FlagBounds.Contains(e.Location) && !Area.Contains(e.Location) ? e.Location : null);
        int hit = Hit(e.Location);
        if (hit == hover) return;
        hover = hit; Cursor = hit == -10 ? Cursors.Default : Cursors.Hand;
        var item = hit >= 0 ? Items[hit] : hit == -2 ? state.Selected() : null;
        hint.SetToolTip(this, item == null ? null : item.Name + " · " + item.Info);
        Invalidate(Area);
    }
    protected override void OnMouseLeave(EventArgs e) { Aim(null); hover = -10; Cursor = Cursors.Default; Invalidate(Area); base.OnMouseLeave(e); }
    void DrawRow(Graphics g, Server item, int y, int w, bool list)
    {
        string name = item?.Name ?? "Выбрать сервер";
        if (!labels.TryGetValue(name, out var label))
        {
            if (labels.Count >= 512) ClearLabels();
            var (code, text) = Flags.Split(name);
            labels[name] = label = (Flags.Load(code), new RichLabel(text, title, 0));
        }
        int left = 14;
        if (label.Flag != null) { g.DrawImage(label.Flag, 13, y + 12, 32, 32); left = 52; }
        string ping = item?.PingText ?? "";
        int right = w - (list ? 14 : 32);
        int size = ping.Length == 0 ? 0 : TextRenderer.MeasureText(ping, small).Width;
        const TextFormatFlags f = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.PreserveGraphicsTranslateTransform | TextFormatFlags.PreserveGraphicsClipping;
        int available = right - size - left - 6;
        label.Title.Draw(g, new Rectangle(left + 2, y + (item == null ? 15 : 4), available, 25), Color.White);
        if (item?.Info is { Length: > 0 } info)
        {
            if (!descriptions.TryGetValue(info, out var description))
                descriptions[info] = description = new RichLabel(info, small, 0);
            description.Draw(g, new Rectangle(left + 2, y + 28, available, 21), Color.Silver);
        }
        TextRenderer.DrawText(g, ping, small, new Rectangle(right - size, y, size, Row), Color.White, f);
        if (!list) TextRenderer.DrawText(g, "›", title, new Rectangle(w - 24, y, 20, Row), Color.Silver, f);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics; var box = Area; int w = box.Width, h = box.Height;
        if (w < 30) return;
        DrawDashboard(g, e.ClipRectangle);
        if (!box.IntersectsWith(e.ClipRectangle)) return;
        var saved = g.Save(); g.TranslateTransform(box.Left, box.Top); g.SmoothingMode = SmoothingMode.AntiAlias;
        using var bubble = new GraphicsPath();
        bubble.AddRoundedRectangle(new Rectangle(0, 0, w - 1, h - 1), new Size(26, 26));
        using var gray = new SolidBrush(Surface); g.FillPath(gray, bubble);
        using var cap = new GraphicsPath();
        cap.AddArc(0, 0, 26, 26, 180, 90); cap.AddArc(w - 27, 0, 26, 26, 270, 90); cap.AddLine(w - 1, CapHeight, 0, CapHeight); cap.CloseFigure();
        g.FillPath(hover == -1 ? Brushes.Gainsboro : Brushes.White, cap);
        const TextFormatFlags center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsTranslateTransform | TextFormatFlags.PreserveGraphicsClipping;
        int width = TextRenderer.MeasureText(power, title).Width;
        TextRenderer.DrawText(g, "\uE7E8", symbol, new Rectangle((w - width) / 2 - 24, 0, 24, CapHeight), Bg, center);
        TextRenderer.DrawText(g, power, title, new Rectangle(24, 0, w - 24, CapHeight), Bg, center);
        if (amount <= 0 || Count == 0) DrawRow(g, state.Selected(), CapHeight + 2, w, false);
        else
        {
            g.SetClip(new Rectangle(2, CapHeight, w - 4, h - CapHeight - 7));
            int start = CapHeight;
            int tone = (int)(43 + 149 * Clamp((amount - .32) * 1.8, 0, 1));
            var textColor = Color.FromArgb(tone, tone, tone);
            TextRenderer.DrawText(g, measuring ? "Проверка…" : "Измерить задержку", Font, new Rectangle(0, start, w, Header), hover == -4 ? Color.White : textColor, center);
            TextRenderer.DrawText(g, "×", title, new Rectangle(w - 40, start, 40, Header), textColor, center);
            start += (int)Round(Header * Min(1, amount * 3));
            g.SetClip(new Rectangle(2, start, w - 4, h - start - 7));
            offset = Clamp(offset, 0, Limit);
            for (int i = offset / Row; i < Count; i++)
            {
                int y = start + i * Row - offset;
                if (y >= h - 7) break;
                if (i == state.S || i == hover)
                {
                    using var highlight = new SolidBrush(Color.FromArgb(i == state.S ? 65 : 53, i == state.S ? 65 : 53, i == state.S ? 65 : 53));
                    using var region = new GraphicsPath(); region.AddRoundedRectangle(new Rectangle(5, y + 1, w - 11, Row - 2), new Size(14, 14));
                    g.FillPath(highlight, region);
                }
                DrawRow(g, Items[i], y, w, true);
            }
        }
        g.Restore(saved);
    }
    void ClearLabels() { foreach (var pair in labels.Values) pair.Flag?.Dispose(); labels.Clear(); descriptions.Clear(); }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { frames.Dispose(); directFlag?.Dispose(); exitFlag?.Dispose(); motion.Dispose(); title.Dispose(); small.Dispose(); symbol.Dispose(); hint.Dispose(); ClearLabels(); }
        base.Dispose(disposing);
    }
}
