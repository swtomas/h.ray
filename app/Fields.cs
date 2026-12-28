using System.Drawing.Drawing2D;

sealed class InputField : Panel
{
    public readonly TextBox Editor;
    readonly bool multiline;
    readonly SoftButton add;
    public InputField(string value, string placeholder, Action submit = null)
    {
        multiline = submit == null;
        DoubleBuffered = true; BackColor = Color.FromArgb(42, 42, 42); Margin = new(3, 5, 3, 10);
        Editor = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = BackColor,
            ForeColor = Color.White,
            Font = Typography.Create(10),
            Text = value,
            PlaceholderText = placeholder,
            Multiline = multiline,
            WordWrap = multiline,
            MaxLength = multiline ? 2048 : 32767
        };
        Controls.Add(Editor);
        Editor.Enter += (_, _) => Invalidate();
        Editor.Leave += (_, _) => Invalidate();
        if (submit != null)
        {
            add = new SoftButton { Glyph = "plus", BackColor = Color.White, ForeColor = Globe.Bg, AccessibleName = "Добавить подписку" };
            add.Click += (_, _) => submit();
            Editor.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; submit(); } };
            Controls.Add(add);
        }
        Editor.TextChanged += (_, _) => Arrange();
        Editor.HandleCreated += (_, _) => Arrange();
        Resize += (_, _) => Arrange();
        Click += (_, _) => Editor.Focus();
        Arrange();
    }
    void Arrange()
    {
        Editor.Width = Math.Max(30, Width - (add == null ? 32 : 76));
        int lines = multiline && Editor.IsHandleCreated ? Editor.GetLineFromCharIndex(Editor.TextLength) + 1 : 1;
        int height = Editor.Font.Height * lines + 3;
        Height = Math.Max(50, height + 26);
        if (multiline) Editor.Height = height;
        Editor.Location = new(16, (Height - Editor.Height) / 2);
        if (add != null) add.Bounds = new(Width - 55, 1, 54, Height - 2);
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = new GraphicsPath();
        path.AddRoundedRectangle(new Rectangle(1, 1, Width - 3, Height - 3), new Size(28, 28));
        using var fill = new SolidBrush(BackColor);
        using var border = new Pen(ContainsFocus ? Color.FromArgb(94, 94, 94) : Color.FromArgb(60, 60, 60));
        g.FillPath(fill, path); g.DrawPath(border, path);
    }
}

// A fixed-width vertical group. The parent page owns scrolling.
sealed class SettingsGroup : FlowLayoutPanel
{
    public SettingsGroup()
    {
        DoubleBuffered = true; WrapContents = false; FlowDirection = FlowDirection.TopDown;
        BackColor = Color.FromArgb(34, 34, 34); Padding = new(14, 10, 14, 12); Margin = new(3, 6, 3, 6);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = new GraphicsPath();
        path.AddRoundedRectangle(new Rectangle(0, 0, Width - 1, Height - 1), new Size(20, 20));
        using var fill = new SolidBrush(BackColor); g.FillPath(fill, path);
    }
}
