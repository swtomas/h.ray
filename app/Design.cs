using System.Drawing.Drawing2D;
static class Theme
{
    public static readonly Color Bg = Color.FromArgb(25, 25, 25);
    public static readonly Color Surface = Color.FromArgb(43, 43, 43);
}

class SoftButton : Button
{
    public string Glyph = "";
    bool over;
    public SoftButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.Opaque | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        UseVisualStyleBackColor = false;
        Cursor = Cursors.Hand; UseMnemonic = false; Font = Typography.Create(10, true);
    }
    protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = new GraphicsPath();
        if (Glyph == "plus")
        {
            if (Parent is InputField) g.Clear(Parent.Parent.BackColor);
            path.AddLine(0, 0, Width - 15, 0);
            path.AddArc(Width - 29, 0, 28, 28, 270, 90);
            path.AddArc(Width - 29, Height - 29, 28, 28, 0, 90);
            path.AddLine(Width - 15, Height - 1, 0, Height - 1);
            path.CloseFigure();
        }
        else if (Glyph is "edit" or "done")
        {
            path.AddArc(0, 0, 28, 28, 180, 90);
            path.AddLine(14, 0, Width, 0);
            path.AddLine(Width, 0, Width, Height - 1);
            path.AddArc(0, Height - 29, 28, 28, 90, 90);
            path.CloseFigure();
        }
        else path.AddRoundedRectangle(new Rectangle(0, 0, Width - 1, Height - 1), Glyph == "power" ? new Size(26, 26) : new Size(12, 12));
        Color bg = BackColor;
        if (over && Enabled) bg = bg == Color.White ? Color.FromArgb(229, 229, 229) : Color.FromArgb(61, 61, 61);
        using var brush = new SolidBrush(bg); g.FillPath(brush, path);
        Color fg = Enabled ? ForeColor : Color.Gray;
        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis;
        if (Glyph != "")
        {
            using var pen = new Pen(fg, 1.75f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.TranslateTransform(Width / 2f, Height / 2f);
            switch (Glyph)
            {
                case "expand":
                case "collapse":
                    int sign = Glyph == "expand" ? 1 : -1;
                    using (var triangle = new SolidBrush(fg))
                        g.FillPolygon(triangle, new Point[] { new(-6, -3 * sign), new(6, -3 * sign), new(0, 4 * sign) });
                    break;
                case "plus":
                    g.DrawLine(pen, -8, 0, 8, 0); g.DrawLine(pen, 0, -8, 0, 8); break;
                case "edit":
                    g.DrawPolygon(pen, new Point[] { new(-8, 8), new(-7, 3), new(4, -8), new(8, -4), new(-3, 7) });
                    g.DrawLine(pen, 1, -5, 5, -1); break;
                case "done":
                    g.DrawLines(pen, new Point[] { new(-8, 0), new(-2, 6), new(8, -6) }); break;
                case "grip":
                    using (var dots = new SolidBrush(fg))
                        for (int y = -6; y <= 6; y += 6)
                            for (int x = -3; x <= 3; x += 6)
                                g.FillEllipse(dots, x - 1.5f, y - 1.5f, 3, 3);
                    break;
                case "power":
                    g.ResetTransform();
                    int xCenter = (Width - TextRenderer.MeasureText(Text, Font).Width) / 2 - 9;
                    int yCenter = Height / 2;
                    g.DrawArc(pen, xCenter - 7, yCenter - 7, 14, 14, -60, 300);
                    g.DrawLine(pen, xCenter, yCenter - 8, xCenter, yCenter - 1);
                    TextRenderer.DrawText(g, Text, Font, new Rectangle(24, 0, Width - 24, Height), fg, flags);
                    break;
                case "ping":
                    g.DrawArc(pen, -9, -7, 18, 18, 150, 240);
                    g.DrawLine(pen, -8, 6, 8, 6);
                    g.DrawLine(pen, 0, 2, 4, -3);
                    g.DrawLine(pen, 0, -7, 0, -5);
                    g.DrawLine(pen, -7, -3, -5, -2);
                    g.DrawLine(pen, 7, -3, 5, -2);
                    g.DrawEllipse(pen, -1, 1, 2, 2);
                    break;
                case "refresh":
                    g.DrawArc(pen, -8, -8, 16, 16, 0, 311);
                    g.DrawLines(pen, new Point[] { new(0, -5), new(6, -5), new(6, -11) }); break;
                case "delete":
                    g.DrawLine(pen, -9, -6, 9, -6);
                    g.DrawLines(pen, new Point[] { new(-3, -6), new(-2, -9), new(2, -9), new(3, -6) });
                    g.DrawLines(pen, new Point[] { new(-7, -5), new(-6, 7), new(-4, 9), new(4, 9), new(6, 7), new(7, -5) });
                    g.DrawLine(pen, -2, -2, -2, 5); g.DrawLine(pen, 2, -2, 2, 5); break;
            }
            g.ResetTransform();
        }
        else TextRenderer.DrawText(g, Text, Font, ClientRectangle, fg, flags);
        if (Focused && ShowFocusCues && Width > 10 && Height > 10)
        {
            using var focus = new Pen(Color.FromArgb(150, fg));
            g.DrawRoundedRectangle(focus, new Rectangle(3, 3, Width - 7, Height - 7), new Size(8, 8));
        }
    }
}
class FeedCard : Panel
{
    readonly Feed item;
    readonly State state;
    readonly HomeCanvas home;
    const int Row = 56;
    int header, hover = -1;
    bool open;
    readonly Action<Server> select;
    readonly string note;
    readonly Font title = Typography.Create(13, true), small = Typography.Create(9);
    RichLabel description, heading;
    public FeedCard(Feed feed, State state, HomeCanvas home, bool open, Action<bool> toggle, Action<Server> select, Func<Task> ping, Action refresh, Action remove)
    {
        DoubleBuffered = true; item = feed; this.state = state; this.home = home; this.open = open; this.select = select; Cursor = Cursors.Hand; Width = 400; Margin = new(3, 8, 3, 6);
        BackColor = Color.FromArgb(36, 36, 36);
        note = string.IsNullOrWhiteSpace(item.Note) ? "Нет описания" : item.Note.Trim();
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
        Disposed += (_, _) => { title.Dispose(); small.Dispose(); };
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
            home.DrawRow(g, item.Servers[i], top, Width);
        }
    }
}
class Switch : CheckBox
{
    public Switch() { DoubleBuffered = true; Cursor = Cursors.Hand; }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width - 50, Height), Enabled ? Color.Gainsboro : Color.Gray, TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
        int y = Height / 2 - 10;
        using var p = new GraphicsPath(); p.AddRoundedRectangle(new Rectangle(Width - 40, y, 38, 20), new Size(10, 10));
        g.FillPath(Checked ? Brushes.White : Brushes.DimGray, p);
        g.FillEllipse(Checked ? Brushes.Black : Brushes.White, Width - (Checked ? 19 : 37), y + 3, 14, 14);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, ClientRectangle);
    }
}
sealed class TrayRenderer : ToolStripProfessionalRenderer
{
    public TrayRenderer() { RoundedEdges = false; }
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(e.ToolStrip.BackColor);
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) => e.Graphics.DrawRectangle(Pens.DimGray, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (e.Item.Selected) e.Graphics.FillRectangle(Brushes.DimGray, 2, 1, e.Item.Width - 4, e.Item.Height - 2);
    }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Color.White : Color.Gray; base.OnRenderItemText(e);
    }
}

sealed class ModeSelector : Panel
{
    readonly SoftButton[] buttons = new SoftButton[3];
    int selected;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int Selected
    {
        get => selected;
        set
        {
            selected = value;
            for (int i = 0; i < 3; i++)
            {
                buttons[i].BackColor = i == value ? Color.White : BackColor;
                buttons[i].ForeColor = i == value ? Theme.Bg : Color.Gainsboro;
                buttons[i].AccessibleDescription = i == value ? "Выбрано" : "";
            }
        }
    }
    public ModeSelector(int selected, Action<int> change)
    {
        DoubleBuffered = true; Height = 46; BackColor = Color.FromArgb(43, 43, 43);
        string[] names = ["TUN", "Прокси", "TUN + прокси"];
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            var b = buttons[i] = new SoftButton { Text = names[i], AccessibleName = names[i] };
            b.Click += (_, _) => change(index); Controls.Add(b);
        }
        Selected = selected;
        Resize += (_, _) => Arrange(); Arrange();
    }
    void Arrange()
    {
        buttons[2].Text = Width < 355 ? "Оба" : "TUN + прокси";
        for (int i = 0; i < 3; i++)
        {
            int left = (Width - 8) * i / 3, right = (Width - 8) * (i + 1) / 3;
            buttons[i].Bounds = new Rectangle(left + 4, 4, right - left, Height - 8);
        }
        using var outline = new GraphicsPath();
        outline.AddRoundedRectangle(ClientRectangle, new Size(18, 18));
        var previous = Region; Region = new Region(outline); previous?.Dispose();
    }
}
