using System.Drawing.Drawing2D;
using CoworkingManager.Services;

namespace CoworkingManager.UI;

/// <summary>Палітра застосунку. Тему обирає користувач у налаштуваннях.</summary>
public static class Theme
{
    public static readonly Dictionary<string, (string Side, string Accent)> All = new()
    {
        ["Ліс"] = ("#1F3B36", "#2F7D6B"),
        ["Глина"] = ("#40291F", "#B5603A"),
        ["Море"] = ("#1E2F47", "#3A6EA5"),
    };

    private static (string Side, string Accent) Now =>
        All.TryGetValue(AppSettings.Current.Theme, out var t) ? t : All["Ліс"];

    public static Color Side => Hex(Now.Side);
    public static Color Accent => Hex(Now.Accent);
    public static readonly Color Back = Hex("#F3F0E9"), Card = Color.White, Text = Hex("#27302E"),
        Muted = Hex("#77817D"), Line = Hex("#DDD8CC"), Danger = Hex("#B8473A"),
        Free = Hex("#DCEFE5"), Part = Hex("#FBEBC8"), Busy = Hex("#F5D5CE");

    public static Color Hex(string s) => ColorTranslator.FromHtml(s);
    public static Font Font(float size = 10f, bool bold = false) => new(bold ? "Segoe UI Semibold" : "Segoe UI", size);

    public static GraphicsPath Round(RectangleF r, float radius)
    {
        float d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

/// <summary>Заокруглена кнопка з піктограмою.</summary>
public class RoundButton : Button
{
    public Color Fill = Theme.Accent;
    public string Glyph = "";         // символ шрифту Segoe MDL2 Assets
    public bool LeftAlign;
    private bool _hover;

    public RoundButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        ForeColor = Color.White;
        Font = Theme.Font(10, true);
        Cursor = Cursors.Hand;
        Height = 38;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Back);
        var fill = !Enabled ? Theme.Line : _hover ? ControlPaint.Light(Fill, 0.15f) : Fill;
        using var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 9);
        using (var b = new SolidBrush(fill)) g.FillPath(b, path);
        if (Focused && ShowFocusCues)
            using (var pen = new Pen(ForeColor)) g.DrawPath(pen, path);

        using var icon = new Font("Segoe MDL2 Assets", 11);
        var textSize = TextRenderer.MeasureText(Text, Font);
        int iconWidth = Glyph == "" ? 0 : 26;
        int x = LeftAlign ? 16 : (Width - textSize.Width - iconWidth) / 2;
        if (Glyph != "")
            TextRenderer.DrawText(g, Glyph, icon, new Rectangle(x, 1, 24, Height), ForeColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(x + iconWidth, (Height - textSize.Height) / 2, textSize.Width + 4, textSize.Height), ForeColor,
            TextFormatFlags.HorizontalCenter);
    }
}

/// <summary>Біла картка із заокругленими кутами та м'якою тінню.</summary>
public class Card : Panel
{
    public Color Fill = Theme.Card;

    public Card()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Theme.Card;
        Padding = new Padding(16);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Back);
        for (int i = 4; i >= 1; i--)
            using (var shadow = Theme.Round(new RectangleF(4 - i, 5 - i, Width - 9 + 2 * i, Height - 9 + 2 * i), 13))
            using (var b = new SolidBrush(Color.FromArgb(9, 40, 35, 20))) g.FillPath(b, shadow);
        using var path = Theme.Round(new RectangleF(4, 3, Width - 9, Height - 9), 12);
        using var brush = new SolidBrush(Fill);
        g.FillPath(brush, path);
    }
}

/// <summary>Заокруглена рамка для полів введення.</summary>
public class InputFrame : Panel
{
    private readonly Control _inner;

    public InputFrame(Control inner, int width, int height = 34)
    {
        _inner = inner;
        Size = new Size(width, height);
        BackColor = Color.White;
        DoubleBuffered = true;
        ResizeRedraw = true;
        inner.Font = Theme.Font();
        inner.BackColor = Color.White;
        if (inner is TextBoxBase t) t.BorderStyle = BorderStyle.None;
        if (inner is ComboBox c) c.FlatStyle = FlatStyle.Flat;
        Controls.Add(inner);
        inner.GotFocus += (_, _) => Invalidate();
        inner.LostFocus += (_, _) => Invalidate();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_inner is null) return;
        bool multi = _inner is TextBoxBase { Multiline: true };
        int pad = _inner is ComboBox ? 4 : 9;
        _inner.SetBounds(pad, multi ? 7 : (Height - _inner.Height) / 2, Width - pad * 2, multi ? Height - 14 : _inner.Height);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent?.BackColor ?? Theme.Card);
        using var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 8);
        e.Graphics.FillPath(Brushes.White, path);
        using var pen = new Pen(_inner.Focused ? Theme.Accent : Theme.Line, _inner.Focused ? 1.6f : 1f);
        e.Graphics.DrawPath(pen, path);
    }
}

/// <summary>Фабрика стандартних елементів, щоб усі вікна мали однаковий вигляд.</summary>
public static class Ui
{
    public static Label Label(string text, float size = 10, bool bold = false, Color? color = null) => new()
    {
        Text = text, AutoSize = true, Font = Theme.Font(size, bold),
        ForeColor = color ?? Theme.Text, BackColor = Color.Transparent, UseMnemonic = false
    };

    public static RoundButton Button(string name, string text, string glyph, EventHandler click, Color? fill = null)
    {
        var b = new RoundButton { Name = name, Text = text, Glyph = glyph, Margin = new Padding(0, 0, 10, 0) };
        if (fill is not null) b.Fill = fill.Value;
        b.Width = TextRenderer.MeasureText(text, b.Font).Width + (glyph == "" ? 32 : 56);
        b.Click += click;
        return b;
    }

    /// <summary>Світла кнопка другорядної дії.</summary>
    public static RoundButton Soft(string name, string text, string glyph, EventHandler click)
    {
        var b = Button(name, text, glyph, click, Theme.Hex("#E6E1D5"));
        b.ForeColor = Theme.Text;
        return b;
    }

    public static ComboBox Combo(string name, IEnumerable<object> items)
    {
        var c = new ComboBox { Name = name, DropDownStyle = ComboBoxStyle.DropDownList, MaxDropDownItems = 14 };
        c.Items.AddRange(items.ToArray());
        if (c.Items.Count > 0) c.SelectedIndex = 0;
        return c;
    }

    public static DateTimePicker Date(string name, string format = "dd.MM.yyyy", int width = 130) => new()
    {
        Name = name, Format = DateTimePickerFormat.Custom, CustomFormat = format, Width = width, Font = Theme.Font(11)
    };

    /// <summary>Час роботи коворкінгу з кроком 30 хвилин.</summary>
    public static IEnumerable<object> Times()
    {
        for (int m = BookingService.OpenHour * 60; m <= BookingService.CloseHour * 60; m += 30)
            yield return $"{m / 60:00}:{m % 60:00}";
    }

    public static DateTime At(DateTimePicker date, ComboBox time) => date.Value.Date + TimeSpan.Parse(time.Text);

    public static FlowLayoutPanel Row(params Control[] items)
    {
        var p = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 50, WrapContents = false, BackColor = Theme.Back, Padding = new Padding(4, 4, 0, 0) };
        p.Controls.AddRange(items);
        return p;
    }

    public static DataGridView Grid(string name, params (string Title, int Weight)[] columns)
    {
        var g = new DataGridView
        {
            Name = name, Dock = DockStyle.Fill, ReadOnly = true, MultiSelect = false, RowHeadersVisible = false,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, BorderStyle = BorderStyle.None,
            BackgroundColor = Theme.Card, GridColor = Theme.Hex("#ECE8DE"), EnableHeadersVisualStyles = false,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None, ColumnHeadersHeight = 38,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, Font = Theme.Font()
        };
        g.RowTemplate.Height = 34;
        g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Theme.Card, ForeColor = Theme.Muted, Font = Theme.Font(9.5f, true),
            SelectionBackColor = Theme.Card, SelectionForeColor = Theme.Muted
        };
        g.DefaultCellStyle.ForeColor = Theme.Text;
        g.DefaultCellStyle.SelectionBackColor = ControlPaint.Light(Theme.Accent, 1.45f);
        g.DefaultCellStyle.SelectionForeColor = Theme.Text;
        foreach (var (title, weight) in columns)
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = title, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable });
        return g;
    }

    /// <summary>Заповнює таблицю; сам об'єкт зберігається у властивості Tag рядка.</summary>
    public static void Fill<T>(DataGridView grid, IEnumerable<T> items, Func<T, object[]> cells)
    {
        grid.Rows.Clear();
        foreach (var item in items) grid.Rows[grid.Rows.Add(cells(item))].Tag = item;
        grid.ClearSelection();
        grid.CurrentCell = null;
    }

    public static T? Selected<T>(DataGridView grid) where T : class
        => grid.SelectedRows.Count > 0 ? grid.SelectedRows[0].Tag as T : null;

    public static Image? ToImage(byte[]? data)
    {
        if (data is null) return null;
        using var ms = new MemoryStream(data);
        using var img = Image.FromStream(ms);
        return new Bitmap(img);
    }
}

/// <summary>Вікна повідомлень у стилі застосунку.</summary>
public static class Msg
{
    public static void Info(string text) => Show("Готово", text, Theme.Accent, false);
    public static void Warn(string text) => Show("Увага", text, Theme.Danger, false);
    public static bool Ask(string text) => Show("Підтвердження", text, Theme.Danger, true);

    /// <summary>Виконує дію і показує попередження, якщо порушено бізнес-правило.</summary>
    public static bool Try(Action action)
    {
        try { action(); return true; }
        catch (Models.RuleException ex) { Warn(ex.Message); return false; }
    }

    private static bool Show(string title, string text, Color color, bool ask)
    {
        using var f = new Form
        {
            Name = "messageForm", Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
            ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent, BackColor = Theme.Back
        };
        var head = Ui.Label(title, 14, true, color);
        head.Location = new Point(24, 20);
        var body = Ui.Label(text, 10.5f);
        body.Name = "messageText";
        body.MaximumSize = new Size(380, 0);
        body.Location = new Point(26, 58);
        f.Controls.AddRange([head, body]);
        f.ClientSize = new Size(430, body.PreferredHeight + 130);
        var ok = Ui.Button("messageOk", ask ? "Так" : "Зрозуміло", "", (_, _) => f.DialogResult = DialogResult.OK, color);
        ok.Location = new Point(f.ClientSize.Width - ok.Width - 24, f.ClientSize.Height - 56);
        f.Controls.Add(ok);
        f.AcceptButton = ok;
        if (ask)
        {
            var no = Ui.Soft("messageNo", "Ні", "", (_, _) => f.DialogResult = DialogResult.Cancel);
            no.Location = new Point(ok.Left - no.Width - 10, ok.Top);
            f.Controls.Add(no);
            f.CancelButton = no;
        }
        return f.ShowDialog(Form.ActiveForm) == DialogResult.OK;
    }
}
