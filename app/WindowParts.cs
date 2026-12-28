using System.Drawing.Drawing2D;

static class Badge
{
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
    public static Icon Create(Icon source)
    {
        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.DrawIcon(source, new Rectangle(0, 0, 32, 32));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.FillEllipse(Brushes.Black, 0, 12, 20, 20);
            using var green = new SolidBrush(Color.FromArgb(20, 178, 85));
            g.FillEllipse(green, 1, 13, 18, 18);
            using var tick = new Pen(Color.White, 2.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawLines(tick, new Point[] { new(5, 22), new(9, 26), new(15, 18) });
        }
        var handle = bitmap.GetHicon();
        try { using var icon = Icon.FromHandle(handle); return (Icon)icon.Clone(); }
        finally { DestroyIcon(handle); }
    }
}

// Parent clips the content. Keep native scroll bars out of the layout entirely.
sealed class ScrollPage : FlowLayoutPanel, IMessageFilter
{
    int wheel;
    public ScrollPage() { DoubleBuffered = true; Application.AddMessageFilter(this); }
    protected override void Dispose(bool disposing)
    {
        if (disposing) Application.RemoveMessageFilter(this);
        base.Dispose(disposing);
    }
    public void Fit()
    {
        PerformLayout();
        Height = Math.Max(Parent.Height, Controls.Cast<Control>().Max(c => c.Bottom + c.Margin.Bottom) + 4);
        MoveBy(0);
    }
    public void MoveBy(int pixels) => Top = Math.Clamp(Top - pixels, Math.Min(0, Parent.Height - Height), 0);
    public bool PreFilterMessage(ref Message msg)
    {
        if (!Visible || Parent == null || msg.Msg != 0x20A || !Parent.RectangleToScreen(Parent.ClientRectangle).Contains(MousePosition)) return false;
        if (FromHandle(msg.HWnd) is TextBox { Multiline: true } box && box.Focused && box.RectangleToScreen(box.ClientRectangle).Contains(MousePosition) && box.GetLineFromCharIndex(box.TextLength) > box.Height / box.Font.Height) return false;
        wheel += (short)(msg.WParam.ToInt64() >> 16) * 60;
        MoveBy(-wheel / 120); wheel %= 120; return true;
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys key)
    {
        if (key is Keys.PageUp or Keys.PageDown && FromHandle(msg.HWnd) is not TextBox { Multiline: true })
        {
            MoveBy((key == Keys.PageDown ? 1 : -1) * Parent.Height); return true;
        }
        return base.ProcessCmdKey(ref msg, key);
    }
    protected override void OnControlAdded(ControlEventArgs e)
    {
        base.OnControlAdded(e);
        void Reveal(object sender, EventArgs args)
        {
            var c = (Control)sender;
            if (c is FeedCard && c.Height > Parent.Height) return;
            int y = Parent.PointToClient(c.PointToScreen(Point.Empty)).Y;
            MoveBy(y < 0 ? y : Math.Max(0, y + c.Height - Parent.Height));
        }
        void Track(Control c)
        {
            if (c.TabStop) c.Enter += Reveal;
            foreach (Control child in c.Controls) Track(child);
            c.ControlAdded += (_, args) => Track(args.Control);
        }
        Track(e.Control);
    }
}
