using System.Drawing.Drawing2D;

sealed class FeedCard : Panel
{
    readonly Feed item;
    readonly State state;
    readonly Dictionary<Server, (Image Flag, RichLabel Title, RichLabel Description)> labels = new(ReferenceEqualityComparer.Instance);
    readonly Font serverName = Typography.Create(11, true);
    const int Row = 56;
    int header, hover = -1;
    bool open;
    readonly Action<Server> select;
    readonly Font title = Typography.Create(13, true), small = Typography.Create(9);
    RichLabel description, heading;
    public FeedCard(Feed feed, State state, bool open, Action<bool> toggle, Action<Server> select, Func<Task> ping, Action refresh, Action remove)
    {
        DoubleBuffered = true; item = feed; this.state = state; this.open = open; this.select = select; Cursor = Cursors.Hand; Width = 400; Margin = new(3, 8, 3, 6);
        BackColor = Color.FromArgb(36, 36, 36);
        string note = string.IsNullOrWhiteSpace(item.Note) ? "Нет описания" : item.Note.Trim();
        Font = Typography.Create(10);
        void Fit()
        {
            description = new RichLabel(note, Font, Math.Max(60, Width - 40), true);
            heading = new RichLabel(item.Title, title, Width - 178);
            header = description.Height + 176;
            Height = header + (this.open ? item.Servers.Count * Row + 10 : 0);
        }
        int previousWidth = Width;
        SizeChanged += (_, _) => { if (Width != previousWidth) { previousWidth = Width; Fit(); } };
        Fit();
        Disposed += (_, _) =>
        {
            foreach (var label in labels.Values) label.Flag?.Dispose();
            labels.Clear();
            title.Dispose(); small.Dispose(); serverName.Dispose();
        };
        var arrow = new SoftButton { BackColor = BackColor, ForeColor = Color.White, Bounds = new(12, 14, 32, 32) };
        void UpdateArrow()
        {
            arrow.Glyph = this.open ? "collapse" : "expand";
            arrow.AccessibleName = this.open ? "Свернуть серверы" : "Раскрыть серверы";
            arrow.Invalidate();
        }
        arrow.Click += (_, _) =>
        {
            this.open = !this.open; hover = -1;
            UpdateArrow(); Fit(); toggle(this.open); Invalidate();
        };
        Controls.Add(arrow); UpdateArrow();
        SoftButton Tool(string glyph, string label, int right, Action click = null)
        {
            var b = new SoftButton { Glyph = glyph, AccessibleName = label, BackColor = BackColor, ForeColor = Color.Silver, Bounds = new(Width - right, 14, 32, 32), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            if (click != null) b.Click += (_, _) => click();
            Controls.Add(b);
            var tip = new ToolTip(); tip.SetToolTip(b, label); b.Disposed += (_, _) => tip.Dispose();
            return b;
        }
        var gauge = Tool("ping", "Измерить задержку серверов", 120);
        gauge.Click += async (_, _) =>
        {
            gauge.Enabled = false;
            try { await ping(); }
            finally { if (!gauge.IsDisposed) gauge.Enabled = true; }
        };
        Tool("refresh", "Обновить", 84, refresh); Tool("delete", "Удалить", 48, remove);
        AccessibleName = item.Title; TabStop = true;
    }
    int Hit(int y) => open && y >= header && y < header + Row * item.Servers.Count ? (y - header) / Row : -1;
    protected override void OnMouseMove(MouseEventArgs e)
    {
        int index = Hit(e.Y);
        if (index != hover) { hover = index; Invalidate(); }
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) select(item.Servers.ElementAtOrDefault(Hit(e.Y)));
        base.OnMouseClick(e);
    }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode is Keys.Space or Keys.Enter) select(null); base.OnKeyDown(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = new GraphicsPath(); path.AddRoundedRectangle(new Rectangle(1, 1, Width - 3, Height - 3), new Size(36, 36));
        bool active = state.Current() == item;
        using var bg = new SolidBrush(BackColor);
        g.FillPath(bg, path);
        if (Focused && ShowFocusCues) g.DrawPath(Pens.Gray, path);
        var muted = Color.FromArgb(174, 174, 174); var data = item.Details();
        const TextFormatFlags line = TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
        void Print(string t, Font font, int top, int width, Color color, bool right = false) => TextRenderer.DrawText(g, t, font, new Rectangle(18, top, width, 24), color, line | (right ? TextFormatFlags.Right : 0));
        heading.Draw(g, new Rectangle(48, 16, Width - 178, 26), Color.White);
        Print(data.Expiry, small, 41, Width - 36, muted);
        description.Draw(g, new Rectangle(20, 74, Width - 40, description.Height), Color.Gainsboro);
        int y = header - 88;
        Print("Трафик", small, y, 62, muted); Print(data.Traffic, small, y, Width - 36, Color.White, true);
        g.FillRectangle(Brushes.DimGray, 20, y + 30, Width - 40, 3);
        if (data.Fraction > 0) g.FillRectangle(Brushes.White, 20, y + 30, (float)((Width - 40) * data.Fraction), 3);
        Print($"Автообновление: {item.Hours} ч", small, y + 45, 230, muted);
        Print((Width < 320 ? "× " : "Серверов: ") + item.Servers.Count, small, y + 45, Width - 36, Color.Silver, true);
        if (!open) return;
        g.DrawLine(Pens.DimGray, 20, header - 4, Width - 20, header - 4);
        for (int i = Math.Max(0, (e.ClipRectangle.Top - header) / Row); i < item.Servers.Count; i++)
        {
            int top = header + i * Row;
            if (top >= e.ClipRectangle.Bottom) break;
            bool selected = active && i == state.S;
            if (selected || hover == i)
            {
                using var highlight = new SolidBrush(selected ? Color.FromArgb(65, 65, 65) : Theme.Surface);
                g.FillRoundedRectangle(highlight, new Rectangle(8, top + 1, Width - 16, Row - 2), new Size(14, 14));
            }
            DrawRow(g, item.Servers[i], top);
        }
    }

    void DrawRow(Graphics g, Server item, int y)
    {
        if (!labels.TryGetValue(item, out var label))
        {
            var (code, text) = Flags.Split(item.Name);
            labels[item] = label = (Flags.Load(code), new RichLabel(text, serverName, 0), new RichLabel(item.Info ?? "", small, 0));
        }
        int left = 14;
        if (label.Flag != null) { g.DrawImage(label.Flag, 13, y + 12, 32, 32); left = 52; }
        string ping = item.PingText;
        int right = Width - 14;
        int size = ping.Length == 0 ? 0 : TextRenderer.MeasureText(ping, small).Width;
        const TextFormatFlags f = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
        int available = right - size - left - 6;
        label.Title.Draw(g, new Rectangle(left + 2, y + 4, available, 25), Color.White);
        label.Description.Draw(g, new Rectangle(left + 2, y + 28, available, 21), Color.Silver);
        TextRenderer.DrawText(g, ping, small, new Rectangle(right - size, y, size, Row), Color.White, f);
    }
}
