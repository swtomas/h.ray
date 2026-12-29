partial class MainWindow
{
    internal static ContextMenuStrip Choose(Control anchor, string[] options, int current, Action<int> change)
    {
        var menu = new ContextMenuStrip { DropShadowEnabled = false, ShowImageMargin = false, BackColor = Theme.Surface, ForeColor = Color.White, Font = anchor.Font, Renderer = new TrayRenderer() };
        for (int i = 0; i < options.Length; i++)
        {
            int value = i;
            menu.Items.Add((i == current ? "✓  " : "     ") + options[i], null, (_, _) => change(value));
        }
        // The popup has its own window. Moving ScrollPage doesn't move that window.
        void Dismiss(object sender, EventArgs e) => menu.Close();
        var parents = new List<Control>();
        for (var c = anchor; c != null; c = c.Parent)
        {
            parents.Add(c);
            c.LocationChanged += Dismiss;
        }
        anchor.Disposed += Dismiss;
        menu.Closed += (_, _) =>
        {
            foreach (var c in parents) c.LocationChanged -= Dismiss;
            anchor.Disposed -= Dismiss;
            if (!anchor.IsDisposed) anchor.Invalidate();
            if (anchor.IsHandleCreated) anchor.BeginInvoke(menu.Dispose);
            else menu.Dispose();
        };
        if (anchor.FindForm()?.Opacity == 0) menu.Opacity = 0;
        menu.Show(anchor, 0, anchor.Height);
        return menu;
    }
    void Apply(bool restart = false)
    {
        if (preview) return;
        try { s.Save(); }
        catch (Exception e) { Diagnostics.Write("Save failed" + Diagnostics.Error(e)); MessageBox.Show("Не удалось записать настройки h.ray"); return; }
        if (restart) Restart();
    }
    void Restart()
    {
        if (!wanted) return;
        if (busy) { pendingRestart = true; revision++; return; }
        _ = Connect();
    }
    void SetMode(int value)
    {
        if (value == s.Mode) return;
        s.Mode = value; RefreshUI(); Apply(true);
    }
    void SaveRoutes(RoutePlan plan, GeoSources sources)
    {
        var old = (s.Routing, s.Apps, s.OnlyApps, s.Rules, s.Geo);
        // Changing a URL alone must not replace subscription routing with an empty plan.
        if (plan != null) (s.Routing, s.Apps, s.OnlyApps, s.Rules) = (plan, "", false, "[]");
        s.Geo = sources;
        if (preview) return;
        try { s.Save(); }
        catch
        {
            (s.Routing, s.Apps, s.OnlyApps, s.Rules, s.Geo) = old;
            throw;
        }
    }

    void Settings()
    {
        Sheet("Настройки", sheet =>
        {
            SettingsGroup p = null;
            void Section(string name)
            {
                p = new SettingsGroup(); sheet.Controls.Add(p);
                var label = Txt(name, 30); label.Font = Typography.Create(12, true); label.ForeColor = Color.White;
                label.Margin = new Padding(3, 1, 3, 4); p.Controls.Add(label);
            }
            CheckBox Check(string text, bool val, Action<bool> changed)
            {
                var x = new Switch { Width = 400, Height = 30, Checked = val, Text = text };
                x.CheckedChanged += (_, _) => changed(x.Checked); p.Controls.Add(x); return x;
            }

            Section("Приложение");
            Check("Передавать HWID", s.HW, v => { s.HW = v; Apply(); });
            CheckBox startup = null, hiddenStart = null;
            bool updating = false;
            void Startup(bool enabled, bool hidden)
            {
                if (updating) return;
                try
                {
                    if (!preview)
                    {
                        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
                        if (enabled) key.SetValue("h.ray", "\"" + Application.ExecutablePath + "\" --login");
                        else key.DeleteValue("h.ray", false);
                    }
                    s.Start = enabled; s.StartInTray = hidden; Apply();
                }
                catch (Exception e) { Diagnostics.Write("Autostart" + Diagnostics.Error(e)); MessageBox.Show("Windows не разрешила изменить автозапуск."); }
                // Keep the current page and the unsaved route draft.
                updating = true;
                startup.Checked = s.Start;
                hiddenStart.Checked = s.StartInTray;
                updating = false;
            }
            startup = Check("Запускать при входе в Windows", s.Start, v => Startup(v, v && s.StartInTray));
            hiddenStart = Check("Запускать в трее", s.StartInTray, v => Startup(v || s.Start, v));
            tips.SetToolTip(hiddenStart, "При входе в Windows подключиться к последнему серверу без показа окна");
            Check("Проверять обновления при запуске", s.CheckUpdates, v => { s.CheckUpdates = v; Apply(); });
            Check("Системные уведомления об обновлениях", s.NotifyUpdates, v => { s.NotifyUpdates = v; Apply(); });
            p.Controls.Add(Btn("Проверить обновления", () => _ = CheckUpdates(true)));
            Section("Соединение");
            mode = new ModeSelector(s.Mode, SetMode); p.Controls.Add(mode);
            Check("Подключаться к последнему серверу", s.Connect, v => { s.Connect = v; Apply(); });
            Check("Переходить к следующему при сбое", s.Switch, v => { s.Switch = v; Apply(); });
            Check("Kill Switch при переподключении TUN", s.Kill, v => { s.Kill = v; Apply(s.Mode != 1); });
            Section("Пинг");
            Check("Проверять при раскрытии подписки", s.PingOnOpen, v => { s.PingOnOpen = v; Apply(); });
            Check("Параллельный пинг", s.ParallelPing, v => { s.ParallelPing = v; Apply(); });
            Check("Keepalive-пинг", s.KeepAlive, v => { s.KeepAlive = v; Apply(); });
            p.Controls.Add(Txt("Показывает наиболее точный результат. Пинг идет по заранее установленному соединению.", 46));
            sheet.Controls.Add(new RouteEditor(RoutePlan.Draft(s), s.Geo, FitPage, SaveRoutes, () => { if (!preview) Restart(); }));
            Section("Диагностика");
            Check("Журнал диагностики", s.Logging, v => { s.Logging = v; Diagnostics.Set(v); Apply(); });
            p.Controls.Add(Btn("Открыть папку журнала", Diagnostics.Open));
        });
    }
}
