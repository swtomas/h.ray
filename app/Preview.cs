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
        if (f.Font.Name != "Onest") throw new Exception("Onest font unavailable");
        f.ShowInTaskbar = false; f.Opacity = 0; f.Show(); Save("small"); f.globe.CheckDrag();
        var trayMenu = f.tray.ContextMenuStrip;
        trayMenu.PerformLayout();
        using (var b = new Bitmap(trayMenu.Width, trayMenu.Height)) { trayMenu.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size)); b.Save("app/obj/tray.png"); }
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
        var currentPage = f.page;
        f.SetMode(0); Save("tun-settings");
        var field = f.page.Controls.OfType<SettingsGroup>().SelectMany(g => g.Controls.OfType<InputField>()).Single();
        int originalHeight = field.Height;
        field.Editor.Text = string.Join(", ", Enumerable.Range(1, 28).Select(n => $"process{n}.exe"));
        if (field.Height <= originalHeight || state.Apps != field.Editor.Text) throw new Exception("App list did not grow");
        f.page.MoveBy(field.Parent.Top - 8); Save("apps");
        field.Editor.Clear();
        if (field.Height != originalHeight) throw new Exception("App list did not shrink");
        f.page.MoveBy(-2000);
        if (f.page != currentPage || state.Mode != 0 || f.mode.Selected != 0 || f.wanted) throw new Exception("Mode selector");
        f.SetMode(1);
        var inputs = f.page.Controls.OfType<SettingsGroup>().SelectMany(g => g.Controls.OfType<TextBox>()).ToList();
        inputs[0].Text = "[";
        if (state.Rules != "[]") throw new Exception("Settings validation");
        inputs[0].Text = """[{"domain":["example.org"],"outboundTag":"direct"}]""";
        if (state.Rules != inputs[0].Text) throw new Exception("Settings update");
        if (Diagnostics.Classify("Failed to open Wintun secret.example").Contains("secret")) throw new Exception("Log filter");
        f.Feeds(); Save("feeds"); f.Size = new(300, 500); Save("feeds-narrow"); f.Size = original;
        state.Feeds[0].Servers[0] = new Server("🇷🇺 Россия", "YouTube без рекламы", new J()) { Ping = "75 мс" };
        f.Home(); f.uptime.Start(); f.UpdatePower(); f.globe.FocusCountry("RU", 37, 55, (-74, 40));
        f.OfferUpdate("1.1"); Save("update"); f.updatePanel.Dispose();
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
