partial class MainWindow
{
    static void Preview()
    {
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
        using var f = new MainWindow(state);
        void Save(string name)
        {
            f.CreateControl(); f.PerformLayout();
            using var bitmap = new Bitmap(f.Width, f.Height); f.DrawToBitmap(bitmap, new Rectangle(Point.Empty, f.Size));
            bitmap.Save("app/obj/" + name + ".png");
        }
        using var heading = Typography.Create(12, true);
        if (f.Font.Name != "Nunito Medium" || heading.Name != "Nunito" || !heading.Bold)
            throw new Exception($"Missing Nunito fonts ({f.Font.Name}, {heading.Name})");
        f.ShowInTaskbar = false; f.Opacity = 0; f.Show(); Save("small"); f.globe.CheckDrag();
        var trayMenu = f.tray.ContextMenuStrip;
        trayMenu.Opacity = 0;
        trayMenu.Show(f, 0, 0);
        trayMenu.PerformLayout();
        using (var b = new Bitmap(trayMenu.Width, trayMenu.Height)) { trayMenu.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size)); b.Save("app/obj/tray.png"); }
        if (trayMenu.Width >= f.LogicalToDeviceUnits(180) || trayMenu.Items[^1].Bounds.Bottom > trayMenu.Height)
            throw new Exception("Tray menu size");
        trayMenu.Close();
        static void Pump(int ms) { var watch = Stopwatch.StartNew(); while (watch.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); } }
        f.globe.Slide(true); Pump(300); Save("short");
        f.globe.Slide(false, true);
        for (int i = 0; i < 6; i++) state.Feeds[0].Servers.Add(new Server("🇩🇪 Германия " + (i + 1), "vless · xhttp · tls", new J()) { Ping = "52 мс" });
        f.globe.Slide(true); Pump(125); Save("opening"); Pump(205); Save("servers");
        for (int n = 0; n < 8; n++) f.globe.Wheel(new HandledMouseEventArgs(MouseButtons.None, 0, 20, 20, -120));
        if (!f.globe.AtBottom) throw new Exception("Wheel scrolling failed");
        Save("scrolled");
        f.Settings(); Save("settings");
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
        CheckSave(false);
        routes.Edit(true);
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
        routes.Drag(geo);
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
        f.SetMode(1);
        if (Diagnostics.Classify("Failed to open Wintun secret.example").Contains("secret")) throw new Exception("Log filter");
        f.Feeds(); Save("feeds"); f.Size = new(300, 500); Save("feeds-narrow"); f.Size = original;
        state.Feeds[0].Servers[0] = new Server("🇷🇺 Россия", "YouTube без рекламы", new J()) { Ping = "75 мс" };
        f.Home(); f.uptime.Start(); f.UpdatePower(); f.globe.FocusCountry("RU", 37, 55, (-74, 40));
        f.OfferUpdate("1.2"); Save("update"); f.updatePanel.Dispose();
        var timing = new List<double>();
        using (var b = new Bitmap(f.globe.Width, f.globe.Height))
        {
            var frame = Stopwatch.StartNew();
            for (int i = 0; i < 125; i++)
            {
                long start = Stopwatch.GetTimestamp();
                f.globe.DrawToBitmap(b, f.globe.ClientRectangle);
                timing.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                Thread.Sleep(Math.Max(0, (int)((i + 1) * 16 - frame.Elapsed.TotalMilliseconds)));
            }
            timing.Sort(); Console.WriteLine($"Render ms p50={timing[62]:F2} p95={timing[118]:F2} max={timing[^1]:F2}");
        }
        f.UpdatePower(); if (f.tray.Icon != f.connected || f.Icon != f.connected) throw new Exception("Badge"); Save("connected"); f.globe.CheckDrag(); Pump(860); f.globe.Hold(); Pump(330); Save("holding"); state.Feeds[0].Servers[0] = new Server("🇯🇵 Япония", "vless · tls", new J()) { Ping = "95 мс" }; f.RefreshUI(); f.globe.FocusCountry("JP", 139, 35, (37, 55));
        var clock = Stopwatch.StartNew(); while (clock.ElapsedMilliseconds < 2750) { Application.DoEvents(); Thread.Sleep(16); }
        Save("region"); state.Feeds[0].Servers[0] = new Server("🇸🇪 Швеция", "vless · xhttp · tls", new J()) { Ping = "48 мс" }; f.RefreshUI(); f.globe.FocusCountry("SE", 18, 59, (37, 55)); Thread.Sleep(2700); Save("sweden"); f.globe.Reset(); f.uptime.Reset(); f.UpdatePower(); Thread.Sleep(480); Save("reverse"); Thread.Sleep(2200); Save("returned"); if (f.tray.Icon != f.normal || f.Icon != f.normal) throw new Exception("Badge reset"); f.Size = new(1063, 582); Save("wide"); f.tray.Dispose();
    }
}
