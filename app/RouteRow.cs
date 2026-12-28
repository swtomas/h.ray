using System.Drawing.Drawing2D;

sealed class RouteRow : Panel
{
    static readonly string[] kinds = RouteRule.Fields.Keys.ToArray();
    static readonly string[] labels = kinds.Select(k => k == "ip" ? "IP" : k).ToArray();
    readonly RouteEditor owner;
    readonly InputField field;
    readonly SoftButton type = new() { AccessibleName = "Тип правила" };
    readonly SoftButton action = new() { AccessibleName = "Действие" };
    readonly SoftButton grip = new() { Glyph = "grip", Cursor = Cursors.SizeNS, AccessibleName = "Переместить правило" };
    readonly SoftButton remove = new() { Glyph = "delete", AccessibleName = "Удалить правило" };
    readonly Label error = new() { ForeColor = Color.Salmon, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft };
    readonly SoftButton[] choices = new SoftButton[4];
    readonly ToolTip tips = new();
    string kind;
    RouteTarget target;
    bool editing;
    int suggestions;
    internal TextBox Value => this.field.Editor;
    internal RouteRule Rule => new(kind, Value.Text, target);
    bool IsGeo => kind is "geoip" or "geosite";

    internal RouteRow(RouteEditor owner, RouteRule rule)
    {
        this.owner = owner;
        DoubleBuffered = true;
        BackColor = Color.FromArgb(43, 43, 43);
        kind = rule.Kind;
        target = rule.Target;
        field = new InputField(rule.Value, RouteRule.Fields.GetValueOrDefault(kind, ""));
        Value.AccessibleName = "Значения правила";
        Controls.AddRange([grip, type, action, remove, field, error]);
        grip.BackColor = remove.BackColor = BackColor;
        grip.ForeColor = remove.ForeColor = Color.Silver;
        tips.SetToolTip(grip, "Перетащите или используйте Alt + ↑ / ↓");
        tips.SetToolTip(remove, "Удалить правило");
        Disposed += (_, _) => tips.Dispose();
        for (int i = 0; i < choices.Length; i++)
        {
            var button = choices[i] = new SoftButton { Visible = false, Font = Typography.Create(9), BackColor = Color.FromArgb(56, 56, 56) };
            button.Click += (_, _) => Complete(button.Text);
            Controls.Add(button);
        }
        type.Click += (_, _) =>
        {
            if (!editing) return;
            MainWindow.Choose(type, labels, Array.IndexOf(kinds, kind), i => SetKind(kinds[i]));
        };
        action.Click += (_, _) =>
        {
            if (!editing) return;
            MainWindow.Choose(action, RouteEditor.Actions, (int)target, i => SetTarget((RouteTarget)i));
        };
        grip.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            grip.Capture = true;
            owner.Drag(this);
        };
        grip.MouseMove += (_, e) =>
        {
            if (grip.Capture) owner.DragTo(owner.PointToClient(grip.PointToScreen(e.Location)).Y);
        };
        grip.MouseCaptureChanged += (_, _) => { if (!grip.Capture) owner.Drag(null); };
        grip.MouseUp += (_, _) => owner.Drag(null);
        remove.Click += (_, _) => owner.Remove(this);
        Value.TextChanged += (_, _) =>
        {
            ValidateInput();
            Suggest();
            owner.Changed();
            if (Value.Focused) RevealCaret();
        };
        Value.GotFocus += (_, _) => { Suggest(); owner.Reflow(); };
        Value.Leave += (_, _) =>
        {
            if (!IsHandleCreated || suggestions == 0) return;
            BeginInvoke(() =>
            {
                if (IsDisposed || Value.Focused || choices.Any(c => c.Focused)) return;
                suggestions = 0;
                owner.Reflow();
            });
        };
        Value.KeyDown += (_, e) =>
        {
            if (suggestions == 0) return;
            if (e.KeyCode == Keys.Down) { choices[0].Focus(); e.SuppressKeyPress = true; }
            if (e.KeyCode == Keys.Escape) { suggestions = 0; owner.Reflow(); e.SuppressKeyPress = true; }
        };
        Edit(false);
        if (Value.Text.Length > 0) ValidateInput();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys key)
    {
        if (editing && (key == (Keys.Alt | Keys.Up) || key == (Keys.Alt | Keys.Down)))
        {
            owner.MoveRow(this, owner.Rows.IndexOf(this) + (key.HasFlag(Keys.Down) ? 1 : -1));
            owner.Reveal(this);
            return true;
        }
        return base.ProcessCmdKey(ref msg, key);
    }

    void RevealCaret()
    {
        if (owner.Parent is not ScrollPage page || page.Parent == null) return;
        var caret = Value.GetPositionFromCharIndex(Value.SelectionStart);
        int y = page.Parent.PointToClient(Value.PointToScreen(caret)).Y;
        int bottom = y + Value.Font.Height + 15;
        if (y < 0 || bottom > page.Parent.Height) page.MoveBy(y < 0 ? y - 10 : bottom - page.Parent.Height);
    }

    internal void Edit(bool enabled)
    {
        editing = enabled;
        grip.Visible = remove.Visible = enabled;
        Value.ReadOnly = !enabled;
        Value.TabStop = enabled;
        type.TabStop = action.TabStop = enabled;
        type.Cursor = action.Cursor = enabled ? Cursors.Hand : Cursors.Default;
        type.BackColor = action.BackColor = enabled ? Color.FromArgb(57, 57, 57) : BackColor;
        type.Text = (kind == "ip" ? "IP" : kind) + (enabled ? "  ▾" : "");
        action.Text = enabled ? RouteEditor.Choice(target) : RouteEditor.Actions[(int)target];
        if (!enabled) suggestions = 0;
    }

    internal void SetKind(string value)
    {
        kind = value;
        Value.PlaceholderText = RouteRule.Fields[kind];
        Edit(editing);
        ValidateInput();
        Value.Focus();
        Suggest();
        owner.Changed();
    }

    internal void SetTarget(RouteTarget value)
    {
        target = value;
        Edit(editing);
        owner.Changed();
    }

    internal bool ValidateInput()
    {
        try
        {
            Rule.Condition();
            error.Text = "";
            return true;
        }
        catch (ArgumentException e)
        {
            error.Text = e.Message;
            return false;
        }
    }

    (int start, int end) Token()
    {
        var text = Value.Text;
        int start = Value.SelectionStart, end = start;
        while (start > 0 && text[start - 1] is not (',' or '\n' or '\r')) start--;
        while (end < text.Length && text[end] is not (',' or '\n' or '\r')) end++;
        while (start < end && char.IsWhiteSpace(text[start])) start++;
        return (start, end);
    }

    void Suggest()
    {
        suggestions = 0;
        if (!editing || !IsGeo || !Value.Focused) return;
        var (start, end) = Token();
        string query = Value.Text[start..end].Trim();
        if (query == "" || error.Text == "") return;
        foreach (var name in GeoCategories.Suggest(kind, query))
        {
            var button = choices[suggestions++];
            button.Text = name;
            tips.SetToolTip(button, name);
        }
    }

    void Complete(string name)
    {
        var (start, end) = Token();
        Value.Select(start, end - start);
        var prefix = Value.Text[start..end].StartsWith('!') ? "!" : "";
        Value.SelectedText = prefix + name;
        Value.Focus();
        suggestions = 0;
        owner.Reflow();
    }

    internal void Arrange(int width)
    {
        Width = width;
        int left = editing ? 38 : 10, selectorWidth = width - left * 2;
        bool stacked = selectorWidth < 282;
        int right = stacked ? selectorWidth : Math.Min(174, selectorWidth / 2 + 14);
        grip.Bounds = new(3, 8, 32, 36);
        remove.Bounds = new(width - 35, 8, 32, 36);
        type.Bounds = new(left, 8, stacked ? selectorWidth : selectorWidth - right - 6, 36);
        action.Bounds = new(width - left - right, stacked ? 48 : 8, right, 36);
        field.Location = new(8, action.Bottom + 7);
        field.Width = width - 16;
        int y = field.Bottom + 3;
        int columns = width < 360 ? 2 : 4;
        int slot = (width - 16) / Math.Min(columns, Math.Max(1, suggestions));
        for (int i = 0; i < choices.Length; i++)
        {
            var button = choices[i];
            button.Visible = i < suggestions;
            if (button.Visible) button.Bounds = new(8 + i % columns * slot, y + i / columns * 32, slot - 3, 30);
        }
        y += (suggestions + columns - 1) / columns * 32;
        error.Bounds = new(14, y, width - 28, error.Text.Length == 0 ? 0 :
            TextRenderer.MeasureText(error.Text, Font, new Size(width - 28, 0), TextFormatFlags.WordBreak).Height + 5);
        Height = error.Bottom + 6;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var fill = new SolidBrush(BackColor);
        var bounds = new Rectangle(1, 1, Width - 3, Height - 3);
        g.FillRoundedRectangle(fill, bounds, new Size(24, 24));
        if (grip.Capture) g.DrawRoundedRectangle(Pens.Silver, bounds, new Size(24, 24));
    }
}
