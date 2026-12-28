using static Theme;
using System.ServiceProcess;
partial class MainWindow : Form
{
    readonly State s;
    readonly HomeCanvas home;
    readonly Icon normal, connected;
    readonly Link link = new();
    ModeSelector mode;
    readonly Stopwatch uptime = new();
    readonly System.Windows.Forms.Timer clockTick = new() { Interval = 250 };
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e); int dark = 1; DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
    }
    public static string Duration(TimeSpan t) => (t.TotalHours >= 1 ? $"{(int)t.TotalHours:00}:" : "") + $"{t.Minutes:00}:{t.Seconds:00}";
    void UpdatePower()
    {
        if (uptime.IsRunning) status.Text = Duration(uptime.Elapsed);
        string label = uptime.IsRunning ? "Подключено" : wanted ? "Подключение..." : "Подключиться";
        home.SetPower(label);
        var icon = uptime.IsRunning ? connected : normal;
        if (Icon != icon) Icon = tray.Icon = icon;
    }
    readonly Panel stage = new() { Dock = DockStyle.Fill };
    readonly List<SoftButton> nav = new();
    ScrollPage page;
    readonly Label status = new() { ForeColor = Color.FromArgb(172, 172, 172), TextAlign = ContentAlignment.MiddleCenter, AutoEllipsis = true };
    readonly ToolTip tips = new();
    NotifyIcon tray;
    bool wanted, busy, quit;
    int revision;
    DateTime retry;
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Contains("--service")) { ServiceBase.Run(new Agent()); return; }
        if (args.Contains("--profiles")) { Tests.Profiles(); return; }
        if (args.Contains("--preview")) { Preview(); return; }
        if (args.Contains("--offline")) { Tests.Offline(); return; }
        if (args.Contains("--test")) { Tests.Run(); return; }
        bool login = args.Contains("--login");
        using var restore = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\h.ray-restore");
        using var single = new Mutex(true, @"Local\h.ray-main", out var first); if (!first) { if (!login) restore.Set(); return; }
        ApplicationConfiguration.Initialize();
        try
        {
            Proxy.Reset();
            using var window = new MainWindow();
            using var shutdown = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\h.ray-exit-" + Environment.ProcessId);
            window.clockTick.Tick += (_, _) =>
            {
                if (shutdown.WaitOne(0)) { window.quit = true; window.Close(); return; }
                if (restore.WaitOne(0)) window.Restore();
            };
            window.FormClosed += (_, _) => Application.ExitThread();
            window.BeginStartup(login);
            Application.Run();
        }
        catch (Exception e) { MessageBox.Show(e.Message, "h.ray"); }
    }
    static SoftButton Btn(string title, Action click, int width = 400, bool primary = false)
    {
        var b = new SoftButton { Text = title, Width = width, Height = 44, BackColor = primary ? Color.White : Color.FromArgb(42, 42, 42), ForeColor = primary ? Bg : Color.White, AutoEllipsis = true };
        b.Click += (_, _) => click(); return b;
    }
    static Label Txt(string text, int h = 32) => new() { Text = text, Width = 400, Height = h, ForeColor = Color.Silver, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false };
    void Highlight(int index)
    {
        for (int i = 0; i < nav.Count; i++)
        {
            nav[i].Active = i == index; nav[i].ForeColor = i == index ? Color.White : Color.Silver;
            nav[i].BackColor = Color.FromArgb(43, 43, 43); nav[i].Invalidate();
        }
    }
    void Home()
    {
        home.Slide(false, true);
        page?.Dispose(); page = null; home.Visible = true; Highlight(1); RefreshUI();
    }
    public MainWindow(State demo = null)
    {
        preview = demo != null; s = demo ?? State.Read(); home = new(s);
        normal = Icon = Icon.ExtractAssociatedIcon(Path.Combine(AppContext.BaseDirectory, "h.ray.exe")) ?? (Icon)SystemIcons.Application.Clone();
        connected = Badge.Create(normal);
        Disposed += (_, _) => { normal.Dispose(); connected.Dispose(); };
        if (demo == null) Diagnostics.Set(s.Logging);
        Text = "h.ray"; Font = Typography.Create(10); BackColor = Bg; ForeColor = Color.White; StartPosition = FormStartPosition.CenterScreen;
        Size = new(1024, 760); MinimumSize = new(300, 460); AutoScaleMode = AutoScaleMode.Dpi;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 10), ColumnCount = 1, RowCount = 3 };
        Controls.Add(layout);
        foreach (var n in new[] { 46, 0, 56 }) layout.RowStyles.Add(new(n == 0 ? SizeType.Percent : SizeType.Absolute, n == 0 ? 100 : n));
        var top = new Panel { Dock = DockStyle.Fill, Margin = new Padding(15, 3, 15, 3) }; layout.Controls.Add(top);
        var logo = Txt("h.ray", 42); logo.Font = Typography.Create(20, true); logo.ForeColor = Color.White;
        var version = Txt(Updates.Current.Replace("-beta.", " Beta ")); version.ForeColor = Color.FromArgb(172, 172, 172);
        top.Controls.AddRange([logo, version, status]);
        status.TextAlign = ContentAlignment.MiddleRight;
        void LayoutHeader()
        {
            logo.Bounds = new(0, 0, logo.PreferredWidth, top.Height);
            version.Bounds = new(logo.Right, LogicalToDeviceUnits(4), version.PreferredWidth, top.Height);
            status.Bounds = new(version.Right, 0, Math.Max(1, top.Width - version.Right), top.Height);
        }
        top.Resize += (_, _) => LayoutHeader(); LayoutHeader();
        stage.Margin = Padding.Empty;
        layout.Controls.Add(stage); stage.Controls.Add(home);
        stage.Resize += (_, _) => FitPage();
        home.Toggle += Toggle; home.OpenFeed += Feeds; home.SelectServer += SelectServer;
        home.Measure += () => _ = Measure(); home.Opened += () => _ = MeasureAfterOpen();
        clockTick.Tick += (_, _) => UpdatePower(); clockTick.Start();
        if (!preview) StartSampling();
        Disposed += (_, _) => clockTick.Dispose();
        var bottom = new Bubble { Size = new(174, 46) };
        nav.AddRange([Btn("", Feeds), Btn("", Home), Btn("", Settings)]);
        string[] names = ["Подписки", "Главная", "Настройки"];
        for (int i = 0; i < 3; i++)
        {
            var b = nav[i]; b.Navigation = i; b.Bounds = new(5 + i * 55, 5, 54, 36); b.AccessibleName = names[i]; tips.SetToolTip(b, names[i]); bottom.Controls.Add(b);
        }
        layout.Controls.Add(bottom); Highlight(1);
        var menu = new ContextMenuStrip { ShowImageMargin = false, BackColor = Color.FromArgb(49, 49, 49), ForeColor = Color.White, Font = Font, Renderer = new TrayRenderer(), Padding = new Padding(4) };
        menu.Items.Add("Показать окно", null, (_, _) => Restore());
        var toggleItem = menu.Items.Add("Подключить", null, (_, _) => { if (!wanted && s.Selected() == null) Restore(); Toggle(); });
        menu.Opening += (_, _) => { toggleItem.Text = wanted ? "Отключить" : "Подключить"; toggleItem.Enabled = wanted || !busy; };
        menu.Items.Add("Выход", null, (_, _) => { quit = true; Close(); });
        int labelWidth = menu.Items.Cast<ToolStripItem>().Select(item => item.Text).Append("Отключить")
            .Max(text => TextRenderer.MeasureText(text, Font).Width);
        var itemSize = new Size(labelWidth + LogicalToDeviceUnits(20), LogicalToDeviceUnits(32));
        menu.AutoSize = false;
        menu.Size = new(itemSize.Width + menu.Padding.Horizontal, itemSize.Height * menu.Items.Count + menu.Padding.Vertical);
        foreach (ToolStripItem item in menu.Items)
        {
            item.AutoSize = false;
            item.Size = itemSize;
        }
        Disposed += (_, _) => { tips.Dispose(); menu.Dispose(); };
        tray = new() { Icon = Icon, Text = "h.ray", Visible = true, ContextMenuStrip = menu }; tray.DoubleClick += (_, _) => Restore();
        Disposed += (_, _) => { lifetime.Cancel(); lifetime.Dispose(); };
        tray.BalloonTipClicked += (_, _) => { Restore(); if (updatePanel != null) Home(); };
        FormClosing += (_, e) => { if (!quit && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); return; } wanted = false; revision++; link.Close(); tray.Dispose(); };
        RefreshUI();
        var watch = new System.Windows.Forms.Timer { Interval = 5000 }; int count = 0;
        watch.Tick += async (_, _) =>
        {
            if (busy) return;
            watch.Stop();
            try
            {
                if (wanted && DateTime.UtcNow >= retry && (link.Broken || ++count % 6 == 0 && !await link.Healthy()) && wanted && !busy)
                {
                    if (s.Switch && s.Current()?.Servers.Count > 1) { s.S = (s.S + 1) % s.Current().Servers.Count; s.Save(); RefreshUI(); }
                    await Connect(true);
                }
                if (!wanted && DateTime.UtcNow - located > TimeSpan.FromMinutes(5)) Locate();
                var expired = s.Feeds.FirstOrDefault(x => DateTime.UtcNow > x.Updated.AddHours(x.Hours));
                if (expired != null && !busy && page == null && !home.Expanded) { expired.Updated = DateTime.UtcNow; await Import(expired.Url, true); }
            }
            finally { watch.Start(); }
        }; Disposed += (_, _) => watch.Dispose(); if (!preview) watch.Start();
    }
    void BeginStartup(bool login)
    {
        bool hidden = login && s.StartInTray;
        if (!hidden) Show();
        _ = Handle;
        BeginInvoke(async () =>
        {
            if (preview || IsDisposed) return;
            if (s.CheckUpdates) _ = CheckUpdates(false);
            Locate();
            if ((hidden || s.Connect) && s.Selected() != null) await Connect();
            else await PingSelected();
        });
    }
    async Task PingSelected()
    {
        var current = s.Selected(); if (current == null || wanted) return;
        await MeasureServer(current);
        SavePings();
    }
    async Task MeasureServer(Server server)
    {
        if (server.Measuring) return;
        server.Measuring = true; RefreshUI();
        try { await link.Ping(s, server); }
        finally { server.Measuring = false; if (!IsDisposed) RefreshUI(); }
    }
    void SavePings()
    {
        if (preview || IsDisposed) return;
        try { s.Save(); }
        catch (Exception e) { Diagnostics.Write("Save pings" + Diagnostics.Error(e)); }
    }
    void Restore() { Show(); WindowState = FormWindowState.Normal; Activate(); }
    void RefreshUI() { home.Invalidate(); if (mode != null && !mode.IsDisposed) mode.Selected = s.Mode; }
    void Toggle()
    {
        if (home.Expanded) home.Slide(false);
        if (wanted) { Disconnect(); return; }
        if (busy) return;
        if (s.Selected() == null) { Feeds(); return; }
        _ = Connect();
    }
    TrafficMeter directMeter = new();
    void StartSampling()
    {
        var sample = new System.Windows.Forms.Timer { Interval = 1000 };
        sample.Tick += async (_, _) =>
        {
            if (!home.Visible || WindowState == FormWindowState.Minimized || wanted && !uptime.IsRunning) return;
            sample.Stop();
            int id = revision;
            var meter = uptime.IsRunning ? link.Traffic : directMeter;
            (Traffic? Direct, Traffic? Vpn) rates = default;
            try { rates = await Task.Run(meter.Sample); }
            catch (Exception) { /* A missing adapter or stopped Xray leaves the readings unavailable. */ }
            if (IsDisposed) return;
            if (id == revision) home.SetRates(rates.Direct, rates.Vpn);
            sample.Start();
        };
        Disposed += (_, _) => sample.Dispose();
        sample.Start();
    }

    Task<PublicAddress> origin;
    DateTime located;
    async void Locate()
    {
        if (preview || origin?.IsCompleted == false) return;
        located = DateTime.UtcNow; origin = Link.DirectAddress();
        var address = await origin; if (!IsDisposed) home.SetDirect(address);
    }
    void Disconnect()
    {
        pendingRestart = false; wanted = false; revision++;
        ResetConnection();
        directMeter = new(); link.Close(); Locate();
    }
    void ResetConnection()
    {
        uptime.Reset(); UpdatePower();
        home.SetExit(null); home.SetRates(null, null);
        status.Text = ""; tips.SetToolTip(status, null);
    }
    async Task Connect(bool reconnect = false)
    {
        if (busy || s.Selected() == null) return;
        if (!wanted && (origin == null || DateTime.UtcNow - located > TimeSpan.FromMinutes(1) || origin.IsCompletedSuccessfully && origin.Result == null)) Locate();
        int id = ++revision; busy = wanted = true;
        ResetConnection();
        try
        {
            link.Close(reconnect && s.Kill && link.Nic != null && link.CanKeep);
            if (origin != null) await origin;
            if (id != revision) return;
            await link.Start(s, s.Selected());
            if (id != revision) { link.Close(); return; }
            SavePings(); RefreshUI(); uptime.Restart(); UpdatePower();
            _ = ShowExit(id);
        }
        catch (Exception e)
        {
            if (id != revision) { link.Close(); return; }
            Diagnostics.Write("Connection failed" + Diagnostics.Error(e));
            link.Close(s.Kill && link.CanKeep); uptime.Reset(); UpdatePower(); retry = DateTime.UtcNow.AddSeconds(10);
            if (e is ServiceUnavailable) { wanted = false; pendingRestart = false; UpdatePower(); }
            status.Text = e is System.TimeoutException ? "Тайм-аут подключения" : e.Message;
            tips.SetToolTip(status, status.Text);
        }
        finally { busy = false; if (pendingRestart && wanted && !IsDisposed) { pendingRestart = false; _ = Connect(); } }
    }
    async Task ShowExit(int id)
    {
        var address = await link.ExitAddress();
        if (!IsDisposed && id == revision) home.SetExit(address);
    }
    void FitPage()
    {
        if (page == null || page.IsDisposed) return;
        page.Width = Math.Min(530, stage.Width - 12);
        int fieldWidth = Math.Max(150, page.Width - 12);
        void FitChildren(Control container, int width)
        {
            foreach (Control child in container.Controls)
            {
                child.Width = width;
                if (child is SettingsGroup group)
                {
                    FitChildren(group, width - group.Padding.Horizontal - 6);
                    group.PerformLayout();
                    group.Height = group.Controls.Cast<Control>().Where(c => c.Visible)
                     .Select(c => c.Bottom + c.Margin.Bottom).DefaultIfEmpty(0).Max() + group.Padding.Bottom;
                }
                if (child is Switch toggle) child.Height = Math.Max(30, TextRenderer.MeasureText(toggle.Text, toggle.Font, new Size(width - 50, 0), TextFormatFlags.WordBreak).Height + 6);
                if (child is Label label && label.Height >= 38 && label.Font.Size < 14) label.Height = width < 320 ? 66 : 46;
            }
        }
        FitChildren(page, fieldWidth);
        page.Left = (stage.Width - page.Width) / 2;
        page.Fit();
    }
    void Sheet(string title, Action<FlowLayoutPanel> fill)
    {
        home.Slide(false, true); page?.Dispose(); home.Visible = false;
        Highlight(title == "Настройки" ? 2 : title == "Подписки" ? 0 : 1);
        var p = page = new ScrollPage { Anchor = AnchorStyles.Top | AnchorStyles.Left, FlowDirection = FlowDirection.TopDown, WrapContents = false, Width = 428, Height = stage.Height, Left = (stage.Width - 428) / 2 };
        stage.Controls.Add(p);
        var h = Txt(title, 45); h.ForeColor = Color.White; h.Font = Typography.Create(16, true); p.Controls.Add(h);
        fill(p); FitPage();
    }
    async Task<bool> Import(string url, bool silent = false)
    {
        try
        {
            var f = await Feed.Load(url, s.HW);
            int i = s.Feeds.FindIndex(x => x.Url == f.Url);
            if (i < 0) { s.Feeds.Add(f); if (s.Feeds.Count == 1) { s.F = s.S = 0; } }
            else
            {
                var previous = s.Feeds[i];
                f.RestorePings(previous);
                int last = i == s.F ? s.S : previous.LastServer;
                var old = previous.Servers.ElementAtOrDefault(last);
                f.LastServer = f.Servers.FindIndex(x => x.Name == old?.Name);
                if (f.LastServer < 0 && s.Switch) f.LastServer = 0;
                s.Feeds[i] = f;
                if (s.F == i)
                {
                    s.S = f.LastServer;
                    if (s.S < 0) { Disconnect(); tray.ShowBalloonTip(5000, "h.ray", "Выбранный сервер исчез из подписки", ToolTipIcon.Warning); }
                }
            }
            s.Save(); RefreshUI(); if (i == s.F && wanted) await Connect(); else if (!silent && s.Current() == f) _ = PingSelected();
            return true;
        }
        catch (Exception e)
        {
            if (!silent) MessageBox.Show(this, e is JsonException ? "Ожидается подписка Xray JSON" : e.Message, "Подписка");
            return false;
        }
    }
    void Feeds()
    {
        Sheet("Подписки", p =>
        {
            InputField field = null;
            async void Submit(string url, bool clear)
            {
                if (!p.Enabled) return;
                p.Enabled = false;
                bool success = await Import(url);
                if (p.IsDisposed) return;
                p.Enabled = true;
                if (success)
                {
                    if (clear) field.Editor.Clear();
                    Draw();
                }
                else if (clear) field.Editor.Focus();
            }
            field = new InputField("", "Ссылка на подписку", () => Submit(field.Editor.Text, true));
            field.Editor.AccessibleName = "Ссылка на подписку";
            p.Controls.Add(field);
            void Draw()
            {
                while (p.Controls.Count > 2) p.Controls[2].Dispose();
                foreach (var item in s.Feeds)
                {
                    var card = new FeedCard(item, s.Current() == item, () =>
                    {
                        int i = s.Feeds.IndexOf(item);
                        if (busy || i < 0) return;
                        if (s.F != i)
                        {
                            s.ChooseFeed(i); s.Save();
                            if (wanted) { if (s.Selected() == null) Disconnect(); else _ = Connect(); }
                        }
                        Home();
                    }, () => Submit(item.Url, false), () =>
                    {
                        int i = s.Feeds.IndexOf(item);
                        if (i < 0 || busy) return;
                        if (MessageBox.Show("Удалить подписку?", "h.ray", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                        bool active = s.F == i; if (active) Disconnect(); else if (s.F > i) s.F--;
                        s.Feeds.Remove(item); if (active) { s.F = 0; s.S = s.Current()?.LastServer ?? 0; }
                        s.Save(); Draw();
                    });
                    p.Controls.Add(card);
                }
                FitPage();
            }
            Draw();
        });
    }
    void SelectServer(Server x)
    {
        if (busy) return;
        bool changed = s.Selected() != x;
        s.S = s.Current().Servers.IndexOf(x); if (!preview) s.Save();
        RefreshUI(); home.Slide(false);
        if (changed && wanted) _ = Connect(); else if (!preview && string.IsNullOrEmpty(x.Ping)) _ = PingSelected();
    }
    bool measuring;
    async Task MeasureAfterOpen()
    {
        if (preview || !s.PingOnOpen) return;
        await Task.Delay(300);
        if (!IsDisposed && home.Expanded && s.PingOnOpen && s.Current() != null) await Measure();
    }
    async Task Measure()
    {
        if (measuring || preview || s.Current() is not { } feed) return;
        measuring = true; home.Measuring(true);
        try
        {
            var queue = new Queue<Server>(feed.Servers);
            async Task Worker()
            {
                while (!IsDisposed && home.Expanded && feed == s.Current() && queue.TryDequeue(out var item))
                {
                    await MeasureServer(item);
                }
            }
            await Task.WhenAll(Enumerable.Range(0, s.ParallelPing ? 4 : 1).Select(_ => Worker()));
        }
        finally { SavePings(); measuring = false; if (!IsDisposed) home.Measuring(false); }
    }
    readonly bool preview;
    bool pendingRestart;
}
