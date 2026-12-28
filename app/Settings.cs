partial class MainWindow
{
    static void Choose(Control anchor, string[] options, int current, Action<int> change)
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false, BackColor = Color.FromArgb(43, 43, 43), ForeColor = Color.White, Font = anchor.Font };
        for (int i = 0; i < options.Length; i++)
        {
            int value = i;
            menu.Items.Add((i == current ? "✓  " : "     ") + options[i], null, (_, _) => change(value));
        }
        menu.Closed += (_, _) => { if (anchor.IsHandleCreated) anchor.BeginInvoke(menu.Dispose); else menu.Dispose(); };
        menu.Show(anchor, 0, anchor.Height);
    }
    void Apply(bool restart = false, bool typing = false)
    {
        if (preview) return;
        try { s.Save(); }
        catch (Exception e) { Diagnostics.Write("Save failed" + Diagnostics.Error(e)); MessageBox.Show("Не удалось записать настройки h.ray"); return; }
        if (!restart || !wanted) return;
        edits.Stop();
        if (typing) { edits.Start(); return; }
        Restart();
    }
    void Restart()
    {
        edits.Stop(); if (!wanted) return;
        if (busy) { pendingRestart = true; revision++; return; }
        _ = Connect();
    }
    Action showFilter;
    void SetMode(int value)
    {
        if (value == s.Mode) return;
        s.Mode = value; showFilter?.Invoke(); RefreshUI(); Apply(true);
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
            void Startup(bool enabled, bool hidden)
            {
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
                Settings();
            }
            Check("Запускать при входе в Windows", s.Start, v => Startup(v, v && s.StartInTray));
            var hiddenStart = Check("Запускать в трее", s.StartInTray, v => Startup(v || s.Start, v));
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
            Check("Проверять при открытии списка", s.PingOnOpen, v => { s.PingOnOpen = v; Apply(); });
            Check("Параллельный пинг", s.ParallelPing, v => { s.ParallelPing = v; Apply(); });
            Check("Keepalive-пинг", s.KeepAlive, v => { s.KeepAlive = v; Apply(); });
            p.Controls.Add(Txt("Показывает наиболее точный результат. Пинг идет по заранее установленному соединению.", 46));
            Section("Маршрутизация");
            p.Controls.Add(Txt("Приложения · имена через запятую", 28));
            var heading = p.Controls[^1];
            var appField = new InputField(s.Apps, "chrome.exe, Discord.exe, Telegram.exe");
            var apps = appField.Editor;
            apps.AccessibleName = "Имена процессов через запятую"; p.Controls.Add(appField);
            var proxyHint = Txt("Для маршрутизации по приложениям выберите TUN или TUN + прокси.", 46); p.Controls.Add(proxyHint);
            string[] choices = ["Без VPN только для выбранных", "VPN только для выбранных"];
            SoftButton policy = null;
            policy = Btn(choices[s.OnlyApps ? 1 : 0] + "   ▾", () => Choose(policy, choices, s.OnlyApps ? 1 : 0, i =>
            {
                s.OnlyApps = i == 1; policy.Text = choices[i] + "   ▾"; Apply(Core.Names(s.Apps).Length > 0);
            }));
            p.Controls.Add(policy);
            var error = Txt("", 26); error.ForeColor = Color.Salmon; p.Controls.Add(error);
            apps.TextChanged += (_, _) =>
            {
                var parts = apps.Text.Split([',', '\r', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                bool invalid = parts.Any(n => Core.Names(n).Length == 0);
                error.Text = invalid ? "Укажите имена файлов без пути" : "";
                error.Visible = invalid; FitPage();
                if (!invalid) { s.Apps = apps.Text.ReplaceLineEndings(","); Apply(true, true); }
            };
            showFilter = () =>
            {
                if (sheet.IsDisposed) return;
                heading.Visible = appField.Visible = policy.Visible = s.Mode != 1;
                proxyHint.Visible = s.Mode == 1;
                error.Visible = s.Mode != 1 && error.Text.Length > 0; FitPage();
            };
            sheet.Disposed += (_, _) => showFilter = null;
            showFilter();
            p.Controls.Add(Txt("Правила Xray · JSON", 28));
            var rules = Box(s.Rules, 175); p.Controls.Add(rules);
            var status = Txt("", 38); status.Visible = false; p.Controls.Add(status);
            rules.TextChanged += (_, _) =>
            {
                var raw = string.IsNullOrWhiteSpace(rules.Text) ? "[]" : rules.Text;
                try
                {
                    var json = JsonNode.Parse(raw);
                    if ((json as A ?? (json as J)?["rules"] as A) is not A arr || arr.Any(x => x is not J || x["outboundTag"] == null && x["balancerTag"] == null)) throw new JsonException();
                }
                catch (JsonException) { status.Text = "Проверьте JSON и outboundTag или balancerTag. Пока действуют предыдущие правила."; status.Visible = true; FitPage(); return; }
                status.Visible = false; FitPage();
                s.Rules = raw; Apply(true, true);
            };
            Section("Диагностика");
            Check("Журнал диагностики", s.Logging, v => { s.Logging = v; Diagnostics.Set(v); Apply(); });
            p.Controls.Add(Btn("Открыть папку журнала", Diagnostics.Open));
        });
    }
}
