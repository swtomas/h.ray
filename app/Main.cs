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
        string label = uptime.IsRunning ? $"Подключено • {Duration(uptime.Elapsed)}" : wanted ? "Подключение..." : "Подключиться";
        home.SetPower(label);
        var icon = uptime.IsRunning ? connected : normal;
        if (Icon != icon) Icon = tray.Icon = icon;
    }
    readonly Panel stage = new() { Dock = DockStyle.Fill };
    readonly Panel left = new();
    readonly SoftButton settings = new() { Text = "Настройки", BackColor = Theme.Surface };
    readonly ScrollPage subscriptions = new() { FlowDirection = FlowDirection.TopDown, WrapContents = false };
    readonly HashSet<string> expanded = new();
    Action redrawFeeds;
    ScrollPage page;
    readonly ToolTip tips = new();
    NotifyIcon tray;
    bool wanted, busy, quit;
    int revision;
    DateTime retry;
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Contains("--service")) { ServiceBase.Run(new Agent()); return; }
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
    static SoftButton Btn(string title, Action click, bool primary = false)
    {
        var b = new SoftButton { Text = title, Width = 400, Height = 44, BackColor = primary ? Color.White : Color.FromArgb(42, 42, 42), ForeColor = primary ? Bg : Color.White, AutoEllipsis = true };
        b.Click += (_, _) => click(); return b;
    }
    static Label Txt(string text, int h = 32) => new() { Text = text, Width = 400, Height = h, ForeColor = Color.Silver, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false };
    void Home()
    {
        SwapPage(() =>
        {
            page?.Dispose(); page = null;
            left.Visible = home.Visible = true;
            settings.Text = "Настройки";
            LayoutStage(); RefreshUI();
        });
    }
    void LayoutStage()
    {
        int half = stage.Width / 2;
        left.Bounds = new(12, 0, half - 12, stage.Height);
        home.Bounds = new(half, 0, stage.Width - half, stage.Height);
        subscriptions.Width = left.Width;
        foreach (Control child in subscriptions.Controls) child.Width = Math.Max(1, left.Width - 10);
        if (subscriptions.Controls.Count > 0) subscriptions.Fit();
        FitPage();
    }
    readonly Func<State, Server, Task> ping;
    public MainWindow(State demo = null, Func<State, Server, Task> probe = null)
    {
        ping = probe ?? link.Ping;
        preview = demo != null; s = demo ?? State.Read(); home = new();
        normal = Icon = Icon.ExtractAssociatedIcon(Path.Combine(AppContext.BaseDirectory, "h.ray.exe")) ?? (Icon)SystemIcons.Application.Clone();
        connected = Badge.Create(normal);
        Disposed += (_, _) => { normal.Dispose(); connected.Dispose(); };
        if (demo == null) Diagnostics.Set(s.Logging);
        Text = "h.ray"; Font = Typography.Create(10); BackColor = Bg; ForeColor = Color.White; StartPosition = FormStartPosition.CenterScreen;
        Size = new(1024, 760); MinimumSize = new(680, 540); AutoScaleMode = AutoScaleMode.Dpi;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 10), ColumnCount = 1, RowCount = 2 };
        Controls.Add(layout);
        foreach (var n in new[] { 46, 0 }) layout.RowStyles.Add(new(n == 0 ? SizeType.Percent : SizeType.Absolute, n == 0 ? 100 : n));
        var top = new Panel { Dock = DockStyle.Fill, Margin = new Padding(15, 3, 15, 3) }; layout.Controls.Add(top);
        var logo = Txt("h.ray", 42); logo.Font = Typography.Create(20, true); logo.ForeColor = Color.White;
        var version = Txt(Updates.Current.Replace("-beta.", " Beta ")); version.ForeColor = Color.FromArgb(172, 172, 172);
        logo.Cursor = Cursors.Hand;
        logo.Click += (_, _) => { if (page != null) Home(); };
        top.Controls.AddRange([logo, version, settings]);
        settings.Click += (_, _) => { if (page == null) Settings(); else Home(); };
        void LayoutHeader()
        {
            logo.Bounds = new(0, 0, logo.PreferredWidth, top.Height);
            version.Bounds = new(logo.Right, LogicalToDeviceUnits(4), version.PreferredWidth, top.Height);
            int w = LogicalToDeviceUnits(128);
            settings.Bounds = new(top.Width - w, 0, w, top.Height);
        }
        top.Resize += (_, _) => LayoutHeader(); LayoutHeader();
        stage.Margin = Padding.Empty;
        layout.Controls.Add(stage); stage.Controls.AddRange([left, home]);
        left.Controls.Add(subscriptions);
        stage.Resize += (_, _) => LayoutStage();
        home.Toggle += Toggle;
        clockTick.Tick += (_, _) => UpdatePower(); clockTick.Start();
        if (!preview) StartSampling();
        Disposed += (_, _) => clockTick.Dispose();
        if (s.Current() is { } current) expanded.Add(current.Url);
        BuildSubscriptions();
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
        tray.BalloonTipClicked += (_, _) => { Restore(); if (updatePanel != null) Home(); };
        FormClosing += (_, e) => { if (!quit && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); return; } wanted = false; revision++; if (!preview) link.Close(); tray.Dispose(); };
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
                if (IsDisposed || quit) return;
                if (!wanted && DateTime.UtcNow - located > TimeSpan.FromMinutes(5)) Locate();
                var expired = s.Feeds.FirstOrDefault(x => DateTime.UtcNow > x.Updated.AddHours(x.Hours));
                if (expired != null && !busy && page == null && subscriptions.Enabled) { expired.Updated = DateTime.UtcNow; await Import(expired.Url, true); }
            }
            finally { if (!IsDisposed && !quit) watch.Start(); }
        }; Disposed += (_, _) => watch.Dispose(); if (!preview) watch.Start();
    }
    protected override void Dispose(bool disposing)
    {
        // Close() and the owning using statement can both dispose the form.
        if (disposing && !IsDisposed && !Disposing)
        {
            lifetime.Cancel();
            lifetime.Dispose();
        }
        base.Dispose(disposing);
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
            else
            {
                await EnsureGeo();
                if (!IsDisposed && !quit) await PingSelected();
            }
        });
    }
    async Task EnsureGeo()
    {
        try { await GeoFiles.Ensure(s, lifetime.Token); }
        catch (OperationCanceledException) when (IsDisposed || quit) { return; }
        catch (Exception e)
        {
            if (!IsDisposed && !quit)
                tray.ShowBalloonTip(5000, "h.ray", e.Message + ". Проверьте ссылки в настройках маршрутизации.", ToolTipIcon.Warning);
        }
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
        try { await ping(s, server); }
        finally { server.Measuring = false; if (!IsDisposed) RefreshUI(); }
    }
    void SavePings()
    {
        if (preview || IsDisposed) return;
        try { s.Save(); }
        catch (Exception e) { Diagnostics.Write("Save pings" + Diagnostics.Error(e)); }
    }
    void Restore() { Show(); WindowState = FormWindowState.Normal; Activate(); }
    void RefreshUI() { home.Invalidate(); subscriptions.Invalidate(true); if (mode != null && !mode.IsDisposed) mode.SetSelected(s.Mode); }
    void Toggle()
    {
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
        ResetConnection(); home.SetExit(null);
        directMeter = new(); link.Close(); Locate();
    }
    void ResetConnection()
    {
        uptime.Reset(); UpdatePower();
        home.PendingExit(); home.SetRates(null, null);
        home.SetStatus(""); tips.SetToolTip(home, null);
    }
    async Task Connect(bool reconnect = false)
    {
        if (busy || s.Selected() == null) return;
        if (!wanted && (origin == null || DateTime.UtcNow - located > TimeSpan.FromMinutes(1) || origin.IsCompletedSuccessfully && origin.Result == null)) Locate();
        int id = ++revision; busy = wanted = true;
        ResetConnection();
        try
        {
            await EnsureGeo();
            if (id != revision) return;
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
            home.SetExit(null);
            tips.SetToolTip(home, e.Message);
            home.SetStatus(e is System.TimeoutException ? "Тайм-аут подключения" : e.Message);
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
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);
    void SwapPage(Action change)
    {
        const int WM_SETREDRAW = 0x000B;
        bool freeze = stage.Visible && stage.IsHandleCreated;
        if (freeze) SendMessage(stage.Handle, WM_SETREDRAW, 0, 0);
        try { change(); }
        finally
        {
            if (freeze) SendMessage(stage.Handle, WM_SETREDRAW, 1, 0);
            stage.Invalidate(true);
        }
    }
    void Sheet(string title, Action<FlowLayoutPanel> fill)
    {
        var next = new ScrollPage { FlowDirection = FlowDirection.TopDown, WrapContents = false, Width = 530 };
        next.SuspendLayout();
        var h = Txt(title, 45); h.ForeColor = Color.White; h.Font = Typography.Create(16, true);
        next.Controls.Add(h);
        fill(next);
        SwapPage(() =>
        {
            page?.Dispose();
            page = next;
            stage.Controls.Add(next);
            next.ResumeLayout(false);
            FitPage();
            left.Visible = home.Visible = false;
            settings.Text = "Назад";
        });
    }
    async Task<bool> Import(string url, bool silent = false)
    {
        try
        {
            var f = await Feed.Load(url, s.HW);
            if (IsDisposed || quit) return false;
            int i = s.Feeds.FindIndex(x => x.Url == f.Url);
            if (i < 0) { s.Feeds.Add(f); if (s.Feeds.Count == 1) { s.F = s.S = 0; expanded.Add(f.Url); } }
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
            s.Save(); redrawFeeds(); RefreshUI(); if (i == s.F && wanted) await Connect(); else if (!silent && s.Current() == f) _ = PingSelected();
            return true;
        }
        catch (Exception e)
        {
            if (!silent && !IsDisposed && !quit) MessageBox.Show(this, e is JsonException ? "Ожидается подписка Xray JSON" : e.Message, "Подписка");
            return false;
        }
    }
    void Feeds()
    {
        Home();
        subscriptions.MoveBy(-subscriptions.Height);
        subscriptions.Controls.OfType<InputField>().First().Editor.Focus();
    }
    void BuildSubscriptions()
    {
        var p = subscriptions;
        InputField field = null;
        async void Submit(string url, bool clear)
        {
            if (!p.Enabled) return;
            p.Enabled = false;
            bool success = await Import(url);
            if (p.IsDisposed) return;
            p.Enabled = true;
            if (success && clear) field.Editor.Clear();
            if (!success && clear) field.Editor.Focus();
        }
        field = new InputField("", "Ссылка на подписку", () => Submit(field.Editor.Text, true));
        field.Editor.AccessibleName = "Ссылка на подписку";
        p.Controls.Add(field);
        void Draw()
        {
            while (p.Controls.Count > 1) p.Controls[1].Dispose();
            foreach (var item in s.Feeds)
            {
                var card = new FeedCard(item, s, expanded.Contains(item.Url), open =>
                {
                    if (open) expanded.Add(item.Url); else expanded.Remove(item.Url);
                    LayoutStage();
                    if (open && s.PingOnOpen && !preview) _ = Measure(item);
                }, server =>
                {
                    int i = s.Feeds.IndexOf(item);
                    if (busy || i < 0) return;
                    var old = s.Selected();
                    if (s.F != i) s.ChooseFeed(i);
                    if (server != null) s.S = item.Servers.IndexOf(server);
                    if (!preview) s.Save();
                    RefreshUI();
                    if (wanted && old != s.Selected())
                    {
                        if (s.Selected() == null) Disconnect(); else _ = Connect();
                    }
                    else if (!preview && !wanted && s.Selected()?.Ping == "") _ = PingSelected();
                }, () => Measure(item), () => Submit(item.Url, false), () =>
                {
                    int i = s.Feeds.IndexOf(item);
                    if (i < 0 || busy) return;
                    if (MessageBox.Show("Удалить подписку?", "h.ray", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                    bool active = s.F == i; if (active) Disconnect(); else if (s.F > i) s.F--;
                    expanded.Remove(item.Url); s.Feeds.Remove(item); if (active) { s.F = 0; s.S = s.Current()?.LastServer ?? 0; }
                    s.Save(); Draw();
                });
                p.Controls.Add(card);
            }
            LayoutStage(); RefreshUI();
        }
        redrawFeeds = Draw;
        Draw();
    }
    readonly HashSet<Feed> measuring = new();
    async Task Measure(Feed feed)
    {
        if (!measuring.Add(feed)) return;
        try
        {
            var queue = new Queue<Server>(feed.Servers);
            async Task Worker()
            {
                while (!IsDisposed && !quit && s.Feeds.Contains(feed) && queue.TryDequeue(out var item))
                {
                    await MeasureServer(item);
                }
            }
            await Task.WhenAll(Enumerable.Range(0, s.ParallelPing ? 4 : 1).Select(_ => Worker()));
        }
        finally { SavePings(); measuring.Remove(feed); }
    }
    readonly bool preview;
    bool pendingRestart;
}
