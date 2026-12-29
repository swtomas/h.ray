partial class MainWindow
{
    internal static void Preview()
    {
        Directory.CreateDirectory("tests/output");
        ApplicationConfiguration.Initialize();
        var state = new State();
        state.Feeds.Add(new Feed { Title = "⚡ h.ray  /  Premium", Note = "🌍 Доступ к серверам в Европе и России.\nПодключение до пяти устройств. 🚀", Usage = "download=53687091200; total=107374182400; expire=1816941600", Hours = 6, Servers = [new Server("🇸🇪 Швеция", "Стокгольм · основной сервер", new J()) { Ping = "48 мс" }, new Server("🇳🇱 Нидерланды", "vless · xhttp · tls", new J()) { Ping = "76 мс" }] });
        using (var hidden = new MainWindow(new State { Start = true, StartInTray = true }))
        {
            hidden.BeginStartup(true); Application.DoEvents();
            if (hidden.Visible || !hidden.tray.Visible) throw new Exception("Tray startup");
            hidden.Opacity = 0; hidden.ShowInTaskbar = false; hidden.Restore();
            if (!hidden.Visible) throw new Exception("Tray restore");
            hidden.tray.Dispose();
        }
        var measured = new List<Server>();
        using var f = new MainWindow(state, (_, server) =>
        {
            measured.Add(server);
            return Task.CompletedTask;
        });
        void Save(string name)
        {
            f.CreateControl(); f.PerformLayout();
            using var bitmap = new Bitmap(f.Width, f.Height); f.DrawToBitmap(bitmap, new Rectangle(Point.Empty, f.Size));
            bitmap.Save("tests/output/" + name + ".png");
        }
        using var heading = Typography.Create(12, true);
        if (f.Font.Name != "Segoe UI" || heading.Name != "Segoe UI Semibold")
            throw new Exception($"Missing fonts ({f.Font.Name}, {heading.Name})");
        f.home.SetDirect(new("192.0.2.33", "DE"));
        f.home.SetRates(new(281000, 37000), null);
        f.ShowInTaskbar = false; f.Opacity = 0; f.Show(); Pump(1400); Save("small");
        var card = f.subscriptions.Controls.OfType<FeedCard>().Single();
        var arrow = card.Controls.OfType<SoftButton>().Single(b => b.Glyph == "collapse");
        int expandedHeight = card.Height;
        arrow.PerformClick();
        if (card.Height >= expandedHeight || state.S != 0) throw new Exception("Collapse subscription");
        Save("collapsed");
        arrow.PerformClick();
        if (card.Height != expandedHeight || f.left.Width + 12 != f.stage.Width / 2) throw new Exception("Subscription layout");
        var trayMenu = f.tray.ContextMenuStrip;
        trayMenu.Opacity = 0;
        trayMenu.Show(f, 0, 0);
        trayMenu.PerformLayout();
        using (var b = new Bitmap(trayMenu.Width, trayMenu.Height)) { trayMenu.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size)); b.Save("tests/output/tray.png"); }
        if (trayMenu.Width >= f.LogicalToDeviceUnits(180) || trayMenu.Items[^1].Bounds.Bottom > trayMenu.Height)
            throw new Exception("Tray menu size");
        trayMenu.Close();
        static void Pump(int ms) { var watch = Stopwatch.StartNew(); while (watch.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); } }
        for (int i = 0; i < 6; i++) state.Feeds[0].Servers.Add(new Server("🇩🇪 Германия " + (i + 1), "vless · xhttp · tls", new J()) { Ping = "52 мс" });
        f.redrawFeeds();
        var tools = f.subscriptions.Controls.OfType<FeedCard>().Single().Controls.OfType<SoftButton>();
        var gauge = tools.Single(b => b.Glyph == "ping");
        if (gauge.Right > tools.Single(b => b.Glyph == "refresh").Left) throw new Exception("Ping control");
        tools.Single(b => b.Glyph == "collapse").PerformClick();
        gauge.PerformClick();
        if (!measured.SequenceEqual(state.Feeds[0].Servers)) throw new Exception("Ping collapsed subscription");
        tools.Single(b => b.Glyph == "expand").PerformClick();
        Save("servers");
        f.settings.PerformClick();
        var logo = f.settings.Parent.Controls.OfType<Label>().Single(x => x.Text == "h.ray");
        typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(logo, [EventArgs.Empty]);
        if (f.page != null || !f.home.Visible) throw new Exception("Logo navigation");
        f.settings.PerformClick(); Save("settings");
        var original = f.Size;
        f.Size = new(300, 500); f.page.MoveBy(2000); Save("settings-bottom");
        if (f.page.Top >= 0 || f.page.Bottom != f.stage.Height) throw new Exception("Settings scroll failed");
        f.Size = original;
        f.SetMode(0); Save("tun-settings");
        var routes = f.page.Controls.OfType<RouteEditor>().Single();
        var save = routes.Controls.OfType<SoftButton>().Single(b => b.Text == "Сохранить");
        void CheckSave(bool visible)
        {
            if (save.Visible != visible) throw new Exception($"Save visibility should be {visible}");
        }
        f.page.MoveBy(routes.Top - 8);
        Save("routing-empty");
        var fields = routes.Controls.OfType<InputField>().Select(x => x.Editor).ToArray();
        if (fields.Length != 2 || fields.Any(x => !x.ReadOnly || x.Text != state.Geo[x.AccessibleName]))
            throw new Exception("Geo source defaults");
        CheckSave(false);
        routes.Edit(true);
        if (fields.Any(x => x.ReadOnly)) throw new Exception("Geo source editing");
        fields[0].Text = "http://example.org/bad.dat";
        CheckSave(true);
        routes.Save().GetAwaiter().GetResult();
        if (state.Geo != new GeoSources() || state.Routing != null) throw new Exception("Invalid source saved");
        fields[0].Text = state.Geo.Geosite;
        CheckSave(false);
        routes.SetFallback(RouteTarget.Block);
        CheckSave(true);
        routes.SetFallback(RouteTarget.Vpn);
        CheckSave(false);
        routes.AddRule();
        CheckSave(true);
        routes.Remove(routes.Rows.Single());
        CheckSave(false);
        routes.AddRule();
        var row = routes.Rows.Single();
        var selector = row.Controls.OfType<SoftButton>().Single(b => b.AccessibleName == "Тип правила");
        var popup = Choose(selector, RouteRule.Fields.Keys.ToArray(), 0, _ => { });
        if (!popup.Visible || f.page.Top >= 0) throw new Exception("Unable to open rule menu");
        f.page.MoveBy(-60);
        if (popup.Visible) throw new Exception("Rule menu left behind on scroll");
        Pump(10);
        row.SetKind("process");
        int originalHeight = row.Value.Height;
        row.Value.Text = string.Join(", ", Enumerable.Range(1, 28).Select(n => $"process{n}.exe"));
        if (row.Value.Height <= originalHeight || state.Routing != null) throw new Exception("Draft leaked");
        var last = row.Value.GetPositionFromCharIndex(row.Value.TextLength - 1);
        if (last.Y + row.Value.Font.Height > row.Value.ClientSize.Height) throw new Exception("Last line clipped");
        f.page.MoveBy(routes.Top + f.page.Top - 8); Save("apps");
        row.Value.Text = "chrome.exe\r\nDiscord.exe\r\nTelegram.exe";
        last = row.Value.GetPositionFromCharIndex(row.Value.TextLength - 1);
        if (last.Y + row.Value.Font.Height > row.Value.ClientSize.Height || row.Rule.Condition()["process"].AsArray().Count != 3)
            throw new Exception("Last process missing");
        row.Value.Text = "chrome.exe, Discord.exe";
        if (row.Value.Height != originalHeight) throw new Exception("App list did not shrink");
        row.SetTarget(RouteTarget.Direct);
        routes.AddRule();
        var geo = routes.Rows[1];
        geo.SetKind("geosite");
        geo.Value.Text = "goo";
        if (geo.ValidateInput()) throw new Exception("Invalid category");
        f.page.MoveBy(routes.Top + f.page.Top - 8); Save("suggestions");
        routes.Save().GetAwaiter().GetResult();
        if (state.Routing != null) throw new Exception("Invalid category saved");
        geo.Controls.OfType<SoftButton>().Single(b => b.Text == "google").PerformClick();
        if (geo.Value.Text != "google" || !geo.ValidateInput()) throw new Exception("Category completion");
        int top = geo.Top;
        routes.Drag(geo, 20);
        routes.DragTo(top - 10);
        if (geo.Top != top - 30 || routes.Rows[1] != geo || routes.Controls.GetChildIndex(geo) != 0)
            throw new Exception("Drag offset or stacking");
        Save("drag");
        routes.DragTo(row.Top + 2);
        routes.Drag(null);
        routes.AddRule();
        routes.Remove(routes.Rows[^1]);
        if (routes.Draft.Rules[0].Kind != "geosite" || routes.Draft.Rules.Length != 2) throw new Exception("Reorder");
        f.page.MoveBy(routes.Top + f.page.Top - 8); Save("routing");
        f.Size = new(300, 550); f.page.MoveBy(routes.Top + f.page.Top - 8); Save("routing-narrow");
        f.Size = original;
        routes.Edit(false);
        CheckSave(false);
        routes.Save().GetAwaiter().GetResult();
        if (state.Routing != null) throw new Exception("Checkmark must not save");
        routes.Edit(true);
        CheckSave(true);
        var saving = routes.Save();
        while (!saving.IsCompleted) Pump(10);
        saving.GetAwaiter().GetResult();
        if (state.Routing?.Rules.Length != 2) throw new Exception("Save rules");
        CheckSave(false);
        routes.Edit(true);
        CheckSave(false);
        routes.MoveRow(row, 0);
        CheckSave(true);
        routes.MoveRow(row, 1);
        CheckSave(false);
        row.SetTarget(RouteTarget.Block);
        CheckSave(true);
        row.SetTarget(RouteTarget.Direct);
        CheckSave(false);
        geo.Value.Text = "youtube";
        CheckSave(true);
        geo.Value.Text = "google";
        CheckSave(false);
        geo.SetKind("domain");
        CheckSave(true);
        geo.SetKind("geosite");
        CheckSave(false);
        routes.Remove(geo);
        CheckSave(true);
        if (state.Routing.Rules.Length != 2) throw new Exception("Saved rules mutated");
        f.Settings();
        routes = f.page.Controls.OfType<RouteEditor>().Single();
        if (routes.Rows.Count != 2) throw new Exception("Discard draft");
        f.page.MoveBy(routes.Top - 8); Save("routing-saved");
        var before = routes.Draft;
        try { routes.ImportRules(new StringReader("DOMAIN,ok.org,VPN\nBAD,foo,VPN")); throw new Exception("Invalid import accepted"); }
        catch (ArgumentException) { }
        if (!routes.Draft.Rules.SequenceEqual(before.Rules)) throw new Exception("Partial import");
        string file = "GEOSITE,google,VPN\nDOMAIN-SUFFIX,example.org,DIRECT\nMATCH,REJECT";
        routes.ImportRules(new StringReader(file));
        routes.ImportRules(new StringReader(file));
        if (routes.Draft.Rules.Length != 3 || routes.Draft.Fallback != RouteTarget.Block || state.Routing.Rules.Length != 2)
            throw new Exception("Draft import");
        Save("imported");
        f.SetMode(1);
        if (Diagnostics.Classify("Failed to open Wintun secret.example").Contains("secret")) throw new Exception("Log filter");
        f.settings.PerformClick();
        if (f.page != null || !f.home.Visible) throw new Exception("Back from settings");
        f.Feeds(); Save("feeds"); f.Size = new(300, 500); Save("feeds-narrow"); f.Size = original;
        state.Feeds[0].Servers[0] = new Server("🇷🇺 Россия", "YouTube без рекламы", new J()) { Ping = "75 мс" };
        f.Home(); f.uptime.Start(); f.UpdatePower(); f.home.SetExit(new("203.0.113.24", "RU"));
        f.home.SetRates(new(4500000, 80000), new(18517000, 1850000));
        f.OfferUpdate("1.2"); Save("update"); f.updatePanel.Dispose();
        var timing = new List<double>();
        using (var b = new Bitmap(f.home.Width, f.home.Height))
        {
            var frame = Stopwatch.StartNew();
            for (int i = 0; i < 125; i++)
            {
                long start = Stopwatch.GetTimestamp();
                f.home.DrawToBitmap(b, f.home.ClientRectangle);
                timing.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                Thread.Sleep(Math.Max(0, (int)((i + 1) * 16 - frame.Elapsed.TotalMilliseconds)));
            }
            timing.Sort(); Console.WriteLine($"Render ms p50={timing[62]:F2} p95={timing[118]:F2} max={timing[^1]:F2}");
        }
        f.UpdatePower(); if (f.tray.Icon != f.connected || f.Icon != f.connected) throw new Exception("Badge"); Save("connected");
        var power = f.home.Controls.OfType<SoftButton>().Single();
        if (!power.Text.StartsWith("Подключено • ") || power.Width != 316) throw new Exception("Connection button");
        f.home.PendingExit(); Pump(100); Save("pending");
        f.home.SetExit(new("203.0.113.25", "RU")); Pump(100); Save("same");
        f.home.Aim(new Point(f.home.Width / 2, f.home.Height / 6));
        Pump(420); Save("repel");
        f.home.Aim(null); Pump(1100); Save("return");
        state.Feeds[0].Servers[0] = new Server("🇯🇵 Япония", "vless · tls", new J()) { Ping = "95 мс" };
        f.home.SetExit(new("2001:db8:1200:2::8", "JP"));
        Pump(570); Save("wave");
        Pump(850); Save("region");
        f.Size = new(300, 460); Save("minimum");
        f.Size = new(1063, 582); Save("wide");
        f.home.SetExit(null); f.uptime.Reset(); f.UpdatePower();
        f.home.SetStatus(""); Pump(320); Save("collapse"); Pump(520); Save("disconnected");
        if (f.tray.Icon != f.normal || f.Icon != f.normal) throw new Exception("Badge reset");
        f.OfferUpdate("1.2");
        f.quit = true;
        f.FormClosed += (_, _) => Application.ExitThread();
        f.BeginInvoke(f.Close);
        Application.Run();
        if (!f.IsDisposed) throw new Exception("Update shutdown");
    }
}
