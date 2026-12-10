using CoworkingManager.Services;

namespace CoworkingManager.UI;

/// <summary>Базовий клас сторінки: заголовок і вміст.</summary>
public abstract class PageBase : UserControl
{
    protected PageBase(string title, string hint)
    {
        Dock = DockStyle.Fill;
        BackColor = Theme.Back;
        Padding = new Padding(22, 14, 18, 14);
        var head = new Panel { Dock = DockStyle.Top, Height = 66 };
        var t = Ui.Label(title, 19, true);
        t.Location = new Point(2, 0);
        var h = Ui.Label(hint, 10, false, Theme.Muted);
        h.Location = new Point(5, 38);
        head.Controls.AddRange([t, h]);
        Header = head;
    }

    protected Panel Header { get; }

    /// <summary>Додає елементи зверху вниз; останній заповнює вільне місце.</summary>
    protected void Compose(params Control[] parts)
    {
        for (int i = parts.Length - 1; i >= 0; i--) Controls.Add(parts[i]);
        Controls.Add(Header);
    }

    /// <summary>Оновлює дані на сторінці.</summary>
    public abstract void Reload();
}

/// <summary>Головне вікно: бокове меню та область сторінок.</summary>
public class MainForm : Form
{
    public static readonly (string Title, string Glyph, string Name, Func<PageBase> Create)[] Pages =
    [
        ("Огляд", "\uE80F", "navOverview", () => new OverviewPage()),
        ("Бронювання", "\uE787", "navBookings", () => new BookingsPage()),
        ("Календар", "\uE8BF", "navCalendar", () => new CalendarPage()),
        ("Клієнти", "\uE716", "navClients", () => new ClientsPage()),
        ("Простори", "\uE707", "navSpaces", () => new SpacesPage()),
        ("Абонементи", "\uE8EC", "navSubscriptions", () => new SubscriptionsPage()),
        ("Звіт", "\uE9D9", "navReport", () => new ReportPage()),
        ("Налаштування", "\uE713", "navSettings", () => new SettingsPage()),
    ];

    private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = Theme.Back };
    private readonly Panel _side = new() { Dock = DockStyle.Left, Width = 216, Padding = new Padding(12, 18, 12, 12) };
    private string _page = "";

    public MainForm()
    {
        var s = AppSettings.Current;
        Name = "mainForm";
        Text = "Coworking Space Manager";
        MinimumSize = new Size(1120, 680);
        Size = new Size(s.Width, s.Height);
        StartPosition = FormStartPosition.CenterScreen;
        if (s.Maximized) WindowState = FormWindowState.Maximized;
        Controls.Add(_content);
        Controls.Add(_side);
        Open(s.StartPage);
    }

    /// <summary>Відкриває сторінку та перебудовує меню з урахуванням теми.</summary>
    public void Open(string title)
    {
        var page = Pages.FirstOrDefault(p => p.Title == title);
        if (page.Create is null) page = Pages[0];
        _page = page.Title;
        BuildMenu();
        var old = _content.Controls.Cast<Control>().ToArray();
        var view = page.Create();
        _content.Controls.Add(view);
        view.BringToFront();
        foreach (var c in old) c.Dispose();
        view.Reload();
    }

    private void BuildMenu()
    {
        if (_side.Controls.Count == 0)
        {
            foreach (var p in Pages.Reverse())
            {
                var b = new RoundButton { Name = p.Name, Text = p.Title, Glyph = p.Glyph, LeftAlign = true, Dock = DockStyle.Top, Height = 42 };
                b.Click += (_, _) => Open(p.Title);
                _side.Controls.Add(b);
            }
            var logo = Ui.Label("coworking\nspace manager", 15, true, Color.White);
            logo.AutoSize = false;
            logo.Dock = DockStyle.Top;
            logo.Height = 82;
            logo.Padding = new Padding(8, 0, 0, 0);
            _side.Controls.Add(logo);
        }
        _side.BackColor = Theme.Side;
        foreach (var b in _side.Controls.OfType<RoundButton>())
        {
            b.Fill = b.Text == _page ? Theme.Accent : Theme.Side;
            b.Invalidate();
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        var s = AppSettings.Current;
        s.Maximized = WindowState == FormWindowState.Maximized;
        var size = WindowState == FormWindowState.Normal ? Size : RestoreBounds.Size;
        (s.Width, s.Height) = (size.Width, size.Height);
        s.Save();
        base.OnFormClosing(e);
    }
}
