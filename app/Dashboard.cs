using System.Drawing.Drawing2D;
using static System.Math;

sealed partial class HomeCanvas
{
    readonly ParticleFlag flag = new();
    readonly System.Windows.Forms.Timer frames = new() { Interval = 15 };
    Point? pointer;
    string country, status = "";
    public void SetStatus(string value)
    {
        if (value == status) return;
        status = value;
        Invalidate(PanelBounds);
    }
    PublicAddress direct, exit;
    Bitmap directFlag, exitFlag;
    Traffic? directRate, vpnRate;

    // Keep the dashboard anchored while the server list slides over it.
    int PanelBottom => Height - Closed - 15;
    Rectangle FlagBounds => new(0, 0, Width, Max(0, Min((int)(Height * .37), PanelBottom - 172)));
    Rectangle PanelBounds
    {
        get
        {
            int height = Min(300, PanelBottom - FlagBounds.Bottom - 6);
            return new(Area.X, PanelBottom - height, Area.Width, height);
        }
    }

    internal void Aim(Point? point)
    {
        if (point == pointer) return;
        pointer = point;
        Invalidate(FlagBounds);
    }
    public void PendingExit()
    {
        exit = null;
        exitFlag?.Dispose();
        exitFlag = null;
        Invalidate(PanelBounds);
    }
    public void SetExit(PublicAddress address)
    {
        PendingExit();
        exit = address;
        exitFlag = Flags.Load(address?.Code);
        country = exitFlag == null ? null : address.Code;
        Invalidate();
    }
    public void SetDirect(PublicAddress address)
    {
        direct = address;
        directFlag?.Dispose();
        directFlag = Flags.Load(direct?.Code);
        Invalidate();
    }
    public void SetRates(Traffic? plain, Traffic? vpn)
    {
        directRate = plain;
        vpnRate = vpn;
        Invalidate(PanelBounds);
    }

    internal static string Speed(double? value) => value switch
    {
        null => "—",
        < 1024 => $"{value:0} Б/с",
        < 1048576 => $"{value / 1024:0.#} КБ/с",
        < 1073741824 => $"{value / 1048576:0.#} МБ/с",
        _ => $"{value / 1073741824:0.#} ГБ/с"
    };

    void DrawDashboard(Graphics g, Rectangle clip)
    {
        var zone = FlagBounds;
        if (zone.Height > 0 && clip.IntersectsWith(zone))
        {
            flag.Prepare(zone.Size, country);
            flag.Draw(g, pointer);
            frames.Enabled = Visible && flag.Moving;
        }
        var box = PanelBounds;
        if (box.Height < 80 || !clip.IntersectsWith(box)) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var fill = new SolidBrush(Theme.Surface);
        g.FillRoundedRectangle(fill, new Rectangle(box.Left, box.Top, box.Width - 1, box.Height - 1), new Size(26, 26));
        int left = box.Left + 16, right = box.Right - 16, width = right - left;
        int footer = Clamp(box.Height / 6, 32, 46);
        int ipRow = Max(28, (int)((box.Height - footer) * .21));
        int rateRow = (box.Height - footer - 2 * ipRow) / 2;
        bool compact = box.Height < 205 || width < 255;
        const TextFormatFlags line = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        using var border = new Pen(Color.FromArgb(65, 65, 65));
        void Divider(int y) => g.DrawLine(border, left, y, right, y);
        void Address(int y, string label, PublicAddress address, Bitmap icon)
        {
            var font = compact ? small : Font;
            string ip = address?.Ip ?? "—";
            int iconWidth = icon == null ? 0 : compact ? 24 : 30;
            int Measure(string text, Font face) => TextRenderer.MeasureText(g, text, face, Size.Empty,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width + 2;
            int valueWidth = Measure(ip, font);
            bool stacked = valueWidth + iconWidth + Measure(label, font) + 6 > width;
            if (stacked) valueWidth = Measure(ip, small);
            int h = stacked ? ipRow / 2 : ipRow;
            TextRenderer.DrawText(g, label, stacked ? small : font, new Rectangle(left, y, width, h), Color.Silver, line);
            if (stacked) y += h;
            int start = Max(left, right - valueWidth - iconWidth);
            if (icon != null)
            {
                int size = Min(iconWidth - 5, h + 2);
                g.DrawImage(icon, start, y + (h - size) / 2, size, size);
            }
            int available = right - start - iconWidth;
            using var fitted = valueWidth > available ? new Font(small.FontFamily, small.Size * available / valueWidth) : null;
            TextRenderer.DrawText(g, ip, fitted ?? (stacked ? small : font), new Rectangle(start + iconWidth, y, available, h),
                Color.White, line | TextFormatFlags.Right);
        }

        void Rates(int y, string label, Traffic? rate)
        {
            int h = rateRow / 2;
            TextRenderer.DrawText(g, label, compact ? small : Font, new Rectangle(left, y + 1, width, h), Color.Silver, line);
            void Value(int x, double? speed, int direction)
            {
                int mid = y + h + h / 2 - (compact ? 1 : 3);
                using var arrow = new Pen(direction > 0 ? Color.FromArgb(117, 204, 255) : Color.FromArgb(126, 223, 186), 1.8f)
                    { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                g.DrawLine(arrow, x + 7, mid - 6, x + 7, mid + 6);
                g.DrawLines(arrow, new Point[] { new(x + 2, mid + direction), new(x + 7, mid + direction * 6), new(x + 12, mid + direction) });
                TextRenderer.DrawText(g, Speed(speed), compact ? small : title, new Rectangle(x + 21, mid - h / 2, width / 2 - 21, h), Color.White, line);
            }
            Value(left, rate?.Down, 1);
            Value(left + width / 2 + 5, rate?.Up, -1);
        }

        int y = box.Top;
        Address(y, "IP через VPN", exit, exitFlag);
        Divider(y += ipRow);
        Address(y, "Реальный IP", direct, directFlag);
        Divider(y += ipRow);
        Rates(y, "Скорость через VPN", vpnRate);
        Divider(y += rateRow);
        Rates(y, "Скорость напрямую", directRate);
        Divider(y += rateRow);
        TextRenderer.DrawText(g, status == "" ? "00:00" : status, status.Length > 10 ? small : title,
            new Rectangle(left, y, width, footer), status == "" ? Color.Silver : Color.White, line | TextFormatFlags.HorizontalCenter);
    }
}
