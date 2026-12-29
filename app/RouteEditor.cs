using System.Drawing.Drawing2D;

// A draft lives only in this control. Checkmarks, moves and deletes never mutate State.
sealed class RouteEditor : Panel
{
    internal static readonly string[] Actions = ["Через VPN", "Напрямую", "Блокировать"];
    internal readonly List<RouteRow> Rows = [];
    readonly Label title = new() { Text = "Маршрутизация", Font = Typography.Create(12, true), TextAlign = ContentAlignment.MiddleLeft };
    readonly Label order = new() { Text = "Срабатывает первое подходящее правило.", ForeColor = Color.Silver };
    readonly SoftButton edit = new() { Glyph = "edit", BackColor = Color.FromArgb(52, 52, 52), AccessibleName = "Редактировать правила" };
    readonly SoftButton add = new() { Glyph = "plus", BackColor = Color.White, ForeColor = Theme.Bg, AccessibleName = "Добавить правило" };
    readonly Label outside = new() { Text = "Вне правил", TextAlign = ContentAlignment.MiddleLeft };
    readonly SoftButton fallback = new() { AccessibleName = "Вне правил" };
    readonly SoftButton save = new() { Text = "Сохранить", BackColor = Color.White, ForeColor = Theme.Bg };
    readonly SoftButton import = new() { Text = "Импорт", Glyph = "import", BackColor = Theme.Surface };
    readonly SoftButton export = new() { Text = "Экспорт", Glyph = "export", BackColor = Theme.Surface };
    readonly Label status = new() { TextAlign = ContentAlignment.MiddleCenter, UseMnemonic = false };
    readonly Action fitPage;
    readonly Action<RoutePlan, GeoSources> commit;
    readonly Action restart;
    readonly CancellationTokenSource lifetime = new();
    readonly InputField site, ip;
    readonly Label siteLabel = new() { Text = "geosite", TextAlign = ContentAlignment.MiddleLeft };
    readonly Label ipLabel = new() { Text = "geoip", TextAlign = ContentAlignment.MiddleLeft };
    GeoSources sources;
    GeoSources DraftSources => new(site.Editor.Text.Trim(), ip.Editor.Text.Trim());
    readonly System.Windows.Forms.Timer scroll = new() { Interval = 35 };
    RouteRow dragging;
    int grabY;
    RoutePlan saved;
    RouteTarget target;
    bool editing, arranging;

    internal static void ShowChoice(SoftButton button, string value, bool editing)
    {
        button.Text = value + (editing ? "  ▾" : "");
        button.TabStop = editing;
        button.Cursor = editing ? Cursors.Hand : Cursors.Default;
        button.BackColor = editing ? Color.FromArgb(57, 57, 57) : button.Parent.BackColor;
    }

    internal RoutePlan Draft => new(Rows.Select(r => r.Rule).ToArray(), target);
    bool RulesChanged => target != saved.Fallback || !Rows.Select(r => r.Rule).SequenceEqual(saved.Rules);
    bool HasChanges => RulesChanged || DraftSources != sources;
    bool CanSave => editing && (HasChanges || GeoFiles.Kinds.Any(GeoFiles.Missing));

    public RouteEditor(RoutePlan plan, GeoSources sources, Action fit, Action<RoutePlan, GeoSources> commit, Action restart)
    {
        DoubleBuffered = true;
        fitPage = fit;
        this.commit = commit;
        this.restart = restart;
        this.sources = sources;
        InputField Source(Label label, string value)
        {
            var field = new InputField(value, "https://…");
            field.Editor.AccessibleName = label.Text;
            field.Editor.ReadOnly = true;
            field.Editor.ForeColor = Color.Silver;
            field.Editor.Font = Typography.Create(9);
            field.Editor.TabStop = false;
            field.Editor.TextChanged += (_, _) => Changed();
            Controls.AddRange([label, field]);
            return field;
        }
        site = Source(siteLabel, sources.Geosite);
        ip = Source(ipLabel, sources.Geoip);
        Width = 480;
        BackColor = Color.FromArgb(34, 34, 34);
        Margin = new(3, 6, 3, 6);
        Controls.AddRange([title, edit, add, order, outside, fallback, save, import, export, status]);
        foreach (var rule in plan.Rules) Insert(rule);
        target = plan.Fallback;
        saved = Draft;
        ShowChoice(fallback, Actions[(int)target], editing);
        fallback.Click += (_, _) =>
        {
            if (editing) MainWindow.Choose(fallback, Actions, (int)target, i => SetFallback((RouteTarget)i));
        };
        add.Click += (_, _) => AddRule();
        edit.Click += (_, _) => Edit(!editing);
        save.Click += async (_, _) => await Save();
        import.Click += (_, _) => ImportFile();
        export.Click += (_, _) => ExportFile();
        scroll.Tick += (_, _) => MoveDrag();
        Disposed += (_, _) => { lifetime.Cancel(); lifetime.Dispose(); scroll.Dispose(); };
        Resize += (_, _) => Arrange();
        Arrange();
    }

    void Insert(RouteRule rule)
    {
        var row = new RouteRow(this, rule);
        Rows.Add(row);
        Controls.Add(row);
    }

    internal void AddRule()
    {
        if (Rows.Count >= RoutePlan.MaxRules) { Message($"Достигнут предел в {RoutePlan.MaxRules} правил", true); return; }
        Insert(new("domain", "", RouteTarget.Vpn));
        Edit(true);
        Rows[^1].Value.Focus();
        Reveal(Rows[^1]);
    }

    internal void Edit(bool enabled)
    {
        if (dragging != null) Drag(null);
        editing = enabled;
        status.ForeColor = Color.Silver;
        status.Text = !editing && HasChanges ? "Есть несохранённые изменения" : "";
        edit.Glyph = editing ? "done" : "edit";
        edit.AccessibleName = editing ? "Завершить редактирование" : "Редактировать правила";
        edit.Invalidate();
        ShowChoice(fallback, Actions[(int)target], editing);
        foreach (var field in new[] { site, ip })
        {
            field.Editor.ReadOnly = !editing;
            field.Editor.TabStop = editing;
            field.Editor.ForeColor = editing ? Color.White : Color.Silver;
            if (!editing) field.Editor.Select(0, 0);
        }
        foreach (var row in Rows) row.Edit(editing);
        Reflow();
    }

    internal void SetFallback(RouteTarget value)
    {
        target = value;
        ShowChoice(fallback, Actions[(int)target], editing);
        Changed();
    }

    internal void Remove(RouteRow row)
    {
        Rows.Remove(row);
        row.Dispose();
        Changed();
    }

    internal void MoveRow(RouteRow row, int to)
    {
        int from = Rows.IndexOf(row);
        if (from < 0 || from == to || to < 0 || to >= Rows.Count) return;
        Rows.RemoveAt(from);
        Rows.Insert(to, row);
        Changed();
    }

    internal void Drag(RouteRow row, int offset = 0)
    {
        if (dragging == row) return;
        dragging = row;
        grabY = offset;
        scroll.Enabled = row != null;
        row?.BringToFront();
        Arrange();
        Invalidate(true);
    }

    void MoveDrag()
    {
        if (dragging == null || Parent is not ScrollPage page) return;
        var viewport = page.Parent;
        int y = viewport.PointToClient(MousePosition).Y;
        if (y < 32) page.MoveBy(-14);
        if (y > viewport.Height - 32) page.MoveBy(14);
        DragTo(PointToClient(MousePosition).Y);
    }

    internal void DragTo(int y)
    {
        if (dragging == null) return;
        int slot = order.Bottom + 8, to = 0;
        int top = Math.Clamp(y - grabY, slot, Math.Max(slot, outside.Top - 9 - dragging.Height));
        // Compare adjacent insertion positions without counting the moving row's gap.
        foreach (var other in Rows)
        {
            if (other == dragging) continue;
            int step = other.Height + 9;
            if (top < slot + step / 2) break;
            slot += step;
            to++;
        }
        dragging.Top = top;
        MoveRow(dragging, to);
    }

    internal void Changed()
    {
        status.Text = "";
        Reflow();
    }

    internal void Reflow()
    {
        if (arranging || Parent == null || IsDisposed) return;
        Arrange();
        fitPage();
    }

    internal void Reveal(Control c)
    {
        if (Parent is not ScrollPage page || page.Parent == null) return;
        var viewport = page.Parent;
        int y = viewport.PointToClient(c.PointToScreen(Point.Empty)).Y;
        page.MoveBy(y < 0 ? y - 6 : Math.Max(0, y + c.Height + 6 - viewport.Height));
    }

    void Arrange()
    {
        if (arranging) return;
        arranging = true;
        try
        {
            int pad = Width < 320 ? 9 : 16;
            int w = Width - pad * 2;
            int buttons = w < 260 ? 39 : 46;
            edit.Bounds = new(pad + w - 2 * buttons, 12, buttons, 38);
            add.Bounds = new(edit.Right, 12, buttons, 38);
            title.Bounds = new(pad, 12, w - 2 * buttons, 38);
            order.Bounds = new(pad + 1, 55, w - 2, TextRenderer.MeasureText(order.Text, Font, new Size(w - 2, 0), TextFormatFlags.WordBreak).Height + 4);
            int y = order.Bottom + 8;
            foreach (var row in Rows)
            {
                row.Location = new(pad, row == dragging ? row.Top : y);
                row.Arrange(w);
                y += row.Height + 9;
            }
            int actionWidth = Math.Min(170, w - 95);
            outside.Bounds = new(pad + 4, y, w - actionWidth - 4, 40);
            fallback.Bounds = new(pad + w - actionWidth, y, actionWidth, 40);
            int labelWidth = TextRenderer.MeasureText("geosite", Font).Width + 14;
            void PlaceSource(Label label, InputField field, int top)
            {
                field.Width = w - labelWidth;
                field.Location = new(pad + labelWidth, top);
                label.Bounds = new(pad + 4, top, labelWidth - 4, field.Height);
            }
            PlaceSource(siteLabel, site, fallback.Bottom + 8);
            PlaceSource(ipLabel, ip, site.Bottom + 4);
            bool showSave = CanSave;
            save.Visible = showSave;
            if (showSave) save.Bounds = new(pad, ip.Bottom + 14, w, 44);
            int bottom = showSave ? save.Bottom : ip.Bottom;
            import.Bounds = new(pad, bottom + 12, (w - 10) / 2, 42);
            export.Bounds = new(import.Right + 10, import.Top, pad + w - import.Right - 10, 42);
            status.Bounds = new(pad, import.Bottom + 4, w, status.Text == "" ? 0 : Math.Max(30, TextRenderer.MeasureText(status.Text, Font, new Size(w, 0), TextFormatFlags.WordBreak).Height + 6));
            Height = status.Bottom + 11;
        }
        finally { arranging = false; }
    }

    void Message(string text, bool error)
    {
        status.ForeColor = error ? Color.Salmon : Color.Silver;
        status.Text = text;
        Reflow();
        Reveal(status);
    }

    const string FileFilter = "Правила h.ray (*.rules)|*.rules|Текстовые файлы (*.txt)|*.txt|Все файлы (*.*)|*.*";

    void ImportFile()
    {
        using var dialog = new OpenFileDialog { Filter = FileFilter, Title = "Импорт правил" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            using var input = RouteFile.Open(dialog.FileName);
            ImportRules(input);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Message("Ошибка импорта. " + e.Message, true);
        }
    }

    internal void ImportRules(TextReader input)
    {
        var result = RouteFile.Import(Draft, input);
        bool changed = result.Added.Length != 0 || target != result.Fallback;
        if (changed)
        {
            SuspendLayout();
            try
            {
                foreach (var rule in result.Added) Insert(rule);
                target = result.Fallback;
                Edit(true);
            }
            finally { ResumeLayout(); }
        }
        string summary = $"Добавлено правил — {result.Added.Length}. Пропущено дублей — {result.Skipped}.";
        Message(summary + (changed ? " Проверьте и сохраните изменения." : ""), false);
    }

    void ExportFile()
    {
        try
        {
            string text = RouteFile.Export(Draft);
            using var dialog = new SaveFileDialog { Filter = FileFilter, Title = "Экспорт правил", FileName = "h.ray.rules", DefaultExt = "rules" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            File.WriteAllText(dialog.FileName, text);
            Message("Правила экспортированы", false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Message("Ошибка экспорта. " + e.Message, true);
        }
    }

    internal async Task Save()
    {
        if (!Enabled || !CanSave) return;
        var next = DraftSources;
        bool download = next != sources || GeoFiles.Kinds.Any(GeoFiles.Missing);
        foreach (var row in Rows)
        {
            if (download || row.ValidateInput()) continue;
            Edit(true);
            row.Value.Focus();
            Reveal(row);
            return;
        }
        var plan = Draft;
        Enabled = false;
        bool rulesChanged = RulesChanged;
        save.Text = download ? "Загрузка и проверка…" : "Проверка…";
        try
        {
            await GeoFiles.Save(sources, next, plan, () => commit(rulesChanged ? plan : null, next), lifetime.Token);
            if (IsDisposed) return;
            sources = next;
            saved = plan;
            restart();
            foreach (var row in Rows) row.ValidateInput();
            Edit(false);
            Message("Настройки маршрутизации сохранены", false);
        }
        catch (Exception e)
        {
            Diagnostics.Write("Save routes" + Diagnostics.Error(e));
            if (!IsDisposed) Message(e is InvalidDataException or ArgumentException ? e.Message :
                "Не удалось сохранить изменения. Сохранены прежние настройки.", true);
        }
        finally
        {
            if (!IsDisposed) { Enabled = true; save.Text = "Сохранить"; }
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var fill = new SolidBrush(BackColor);
        g.FillRoundedRectangle(fill, new Rectangle(0, 0, Width - 1, Height - 1), new Size(20, 20));
    }
}
