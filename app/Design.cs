using System.Drawing.Drawing2D;
static class Theme
{
    public static readonly Color Bg = Color.FromArgb(25, 25, 25);
    public static void DrawArrow(Graphics g, int x, int y, int direction, Color color)
    {
        using var pen = new Pen(color, 1.8f)
            { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLine(pen, x, y - 6, x, y + 6);
        g.DrawLines(pen, new Point[] { new(x - 5, y + direction), new(x, y + direction * 6), new(x + 5, y + direction) });
    }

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
                case "import":
                case "export":
                case "power":
                    g.ResetTransform();
                    int xCenter = (Width - TextRenderer.MeasureText(Text, Font).Width) / 2 - 9;
                    int yCenter = Height / 2;
                    if (Glyph == "power")
                    {
                        g.DrawArc(pen, xCenter - 7, yCenter - 7, 14, 14, -60, 300);
                        g.DrawLine(pen, xCenter, yCenter - 8, xCenter, yCenter - 1);
                    }
                    else Theme.DrawArrow(g, xCenter, yCenter, Glyph == "import" ? 1 : -1, fg);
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
