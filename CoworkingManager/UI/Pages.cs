using CoworkingManager.Data;
using CoworkingManager.Models;
using CoworkingManager.Services;

namespace CoworkingManager.UI;

/// <summary>Огляд: показники дня та карта просторів, побудована за даними БД.</summary>
public class OverviewPage : PageBase
{
    private readonly DateTimePicker _date = Ui.Date("dateMap");
    private readonly ComboBox _time = Ui.Combo("comboMapTime", Ui.Times());
    private readonly TableLayoutPanel _stats = new() { Dock = DockStyle.Top, Height = 104, ColumnCount = 4 };
    private readonly FlowLayoutPanel _map = new() { Dock = DockStyle.Fill, AutoScroll = true, Name = "panelMap" };

    public OverviewPage() : base("Огляд", "Стан коворкінгу та карта просторів. Натисніть на простір, щоб забронювати його.")
    {
        for (int i = 0; i < 4; i++) _stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        var now = DateTime.Now;
        _time.Text = $"{Math.Clamp(now.Hour, BookingService.OpenHour, BookingService.CloseHour - 1):00}:00";
        _date.ValueChanged += (_, _) => DrawMap();
        _map.Resize += (_, _) =>
        {
            foreach (var l in _map.Controls.OfType<Label>()) l.Width = _map.ClientSize.Width - 30;
        };
        _time.SelectedIndexChanged += (_, _) => DrawMap();
        var cap = Ui.Label("Карта станом на", 11, true);
        cap.Margin = new Padding(2, 9, 8, 0);
        _date.Margin = new Padding(0, 5, 8, 0);
        var row = Ui.Row(cap, _date, new InputFrame(_time, 88),
            Legend("вільно", Theme.Free), Legend("частково", Theme.Part), Legend("зайнято", Theme.Busy));
        Compose(_stats, row, _map);
    }

    private static Control Legend(string text, Color color)
    {
        var l = Ui.Label("  " + text + "  ", 9.5f);
        l.BackColor = color;
        l.Margin = new Padding(12, 9, 0, 0);
        l.Padding = new Padding(2);
        return l;
    }

    public override void Reload()
    {
        var today = BookingRepository.Find("", DateTime.Today, DateTime.Today.AddDays(1)).Count(b => !b.Cancelled);
        var subs = SubscriptionRepository.Find().Count(s => s.Status == "Активний");
        var income = ReportService.Monthly(DateTime.Today).Sum(r => r.Sum);
        _stats.Controls.Clear();
        foreach (var (caption, value) in new[]
        {
            ("Клієнтів у базі", ClientRepository.Find().Count.ToString()), ("Бронювань на сьогодні", today.ToString()),
            ("Активних абонементів", subs.ToString()), ("Дохід за місяць", $"{income:N0} грн")
        })
        {
            var card = new Card { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 6) };
            var c = Ui.Label(caption, 9.5f, false, Theme.Muted);
            c.Location = new Point(20, 16);
            var v = Ui.Label(value, 19, true, Theme.Accent);
            v.Location = new Point(16, 38);
            card.Controls.AddRange([c, v]);
            _stats.Controls.Add(card);
        }
        DrawMap();
    }

    /// <summary>Створює плитку для кожного простору з бази даних.</summary>
    private void DrawMap()
    {
        var at = Ui.At(_date, _time);
        ILookup<long, Booking> busy;
        using (var conn = Db.Open())
            busy = BookingRepository.Overlapping(conn, at, at.AddMinutes(30)).ToLookup(b => b.SpaceId);

        _map.SuspendLayout();
        while (_map.Controls.Count > 0) _map.Controls[0].Dispose();
        SpaceType? group = null;
        foreach (var s in SpaceRepository.Find())
        {
            if (group != s.Type)
            {
                // Заголовок на всю ширину сам переносить плитки на новий рядок.
                var head = Ui.Label(Names.Of(s.Type), 11, true, Theme.Muted);
                head.AutoSize = false;
                head.Size = new Size(_map.ClientSize.Width - 30, 24);
                head.Margin = new Padding(4, 6, 0, 0);
                _map.Controls.Add(head);
                group = s.Type;
            }
            int load = BookingService.PeakLoad(busy[s.Id], at, at.AddMinutes(30)), limit = BookingService.Limit(s);
            string state = s.Type == SpaceType.Flex ? $"вільно {limit - load} з {limit}"
                : load > 0 ? busy[s.Id].First().ClientName.Split(' ')[0] : "вільно";
            var tile = new RoundButton
            {
                Name = "tile" + s.Id, Text = $"{s.Name}\n{state}", Size = new Size(s.Type == SpaceType.Fix ? 124 : 214, 62),
                Fill = load == 0 ? Theme.Free : load < limit ? Theme.Part : Theme.Busy,
                ForeColor = Theme.Text, Margin = new Padding(4), Font = Theme.Font(9.5f, true)
            };
            tile.Click += (_, _) =>
            {
                // Для часу, що вже минув, форма сама запропонує найближчий.
                var b = new Booking { SpaceId = s.Id };
                if (at > DateTime.Now) (b.Start, b.End) = (at, at.AddHours(1));
                using var f = new BookingForm(b);
                if (f.ShowDialog(FindForm()) == DialogResult.OK) Reload();
            };
            _map.Controls.Add(tile);
        }
        _map.ResumeLayout();
    }
}

/// <summary>Список бронювань із пошуком за клієнтом, простором і періодом.</summary>
public class BookingsPage : PageBase
{
    private readonly TextBox _search = new() { Name = "textSearch", PlaceholderText = "Клієнт або простір" };
    private readonly DateTimePicker _from = Ui.Date("dateFrom"), _to = Ui.Date("dateTo");
    private readonly DataGridView _grid = Ui.Grid("gridBookings", ("Клієнт", 30), ("Простір", 25), ("Початок", 17), ("Кінець", 17), ("Тариф", 13), ("Сума, грн", 12), ("Стан", 14));

    public BookingsPage() : base("Бронювання", "Створення, зміна та скасування оренди місць, офісів і переговорних.")
    {
        _from.Value = DateTime.Today;
        _to.Value = DateTime.Today.AddDays(7);
        _search.TextChanged += (_, _) => Reload();
        _from.ValueChanged += (_, _) => Reload();
        _to.ValueChanged += (_, _) => Reload();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) Edit(); };
        _grid.CellFormatting += (_, e) =>
        {
            if (_grid.Rows[e.RowIndex].Tag is not Booking b || e.CellStyle is null) return;
            if (b.Cancelled) e.CellStyle.ForeColor = Theme.Muted;
            if (e.ColumnIndex == 6) e.CellStyle.ForeColor = b.Status switch { "Триває" => Theme.Accent, "Скасовано" => Theme.Danger, _ => Theme.Text };
        };
        _from.Margin = _to.Margin = new Padding(8, 5, 0, 0);
        var card = new Card { Dock = DockStyle.Fill };
        card.Controls.Add(_grid);
        Compose(Ui.Row(
                Ui.Button("buttonAdd", "Нове", "\uE710", (_, _) => Show(new Booking())),
                Ui.Soft("buttonFree", "Підібрати вільне", "\uE721", (_, _) => FindFree()),
                Ui.Soft("buttonEdit", "Змінити", "\uE70F", (_, _) => Edit()),
                Ui.Soft("buttonCancelBooking", "Скасувати", "\uE711", (_, _) => Cancel()),
                Ui.Soft("buttonDelete", "Видалити", "\uE74D", (_, _) => Delete())),
            Ui.Row(new InputFrame(_search, 280), _from, _to), card);
    }

    public override void Reload() => Ui.Fill(_grid,
        BookingRepository.Find(_search.Text, _from.Value.Date, _to.Value.Date.AddDays(1)),
        b => [b.ClientName, b.SpaceName, $"{b.Start:dd.MM.yyyy HH:mm}", $"{b.End:dd.MM.yyyy HH:mm}", Names.Of(b.Tariff), $"{b.Total:N2}", b.Status]);

    private void Show(Booking b)
    {
        using var f = new BookingForm(b);
        if (f.ShowDialog(FindForm()) == DialogResult.OK) Reload();
    }

    private void FindFree()
    {
        using var f = new FreeSpaceForm();
        if (f.ShowDialog(FindForm()) == DialogResult.OK) Show(f.Result);
    }

    private Booking Current() => Ui.Selected<Booking>(_grid) ?? throw new RuleException("Спочатку оберіть бронювання в таблиці.");

    private void Edit() => Msg.Try(() =>
    {
        var b = Current();
        if (b.Cancelled) throw new RuleException("Скасоване бронювання не можна змінити.");
        Show(b);
    });

    private void Cancel() => Msg.Try(() =>
    {
        var b = Current();
        if (b.Cancelled || b.End <= DateTime.Now) throw new RuleException("Скасувати можна лише чинне бронювання.");
        if (!Msg.Ask($"Скасувати бронювання «{b.SpaceName}» для клієнта {b.ClientName}?")) return;
        BookingRepository.Cancel(b.Id);
        Reload();
    });

    private void Delete() => Msg.Try(() =>
    {
        var b = Current();
        if (!Msg.Ask("Видалити бронювання з бази остаточно? Воно зникне і зі звітів.")) return;
        BookingRepository.Delete(b.Id);
        Reload();
    });
}

/// <summary>Календар зайнятості переговорних: колонки – кімнати, рядки – час.</summary>
public class CalendarPage : PageBase
{
    private readonly DateTimePicker _date = Ui.Date("dateCalendar");
    private readonly Label _dayName = Ui.Label("", 12, true);
    private readonly DataGridView _grid = Ui.Grid("gridCalendar");
    private readonly Card _card = new() { Dock = DockStyle.Fill };
    private List<Space> _rooms = [];

    public CalendarPage() : base("Календар переговорних", "Двічі клацніть вільну клітинку, щоб забронювати кімнату на цей час.")
    {
        _grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _grid.RowTemplate.Height = 26;
        _grid.CellBorderStyle = DataGridViewCellBorderStyle.Single;
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex > 0) Book(e.RowIndex, e.ColumnIndex); };
        _date.ValueChanged += (_, _) => Reload();
        _date.Margin = new Padding(0, 5, 10, 0);
        _dayName.Margin = new Padding(4, 8, 0, 0);
        _card.Controls.Add(_grid);
        Compose(Ui.Row(
            Ui.Soft("buttonPrevDay", "", "\uE76B", (_, _) => _date.Value = _date.Value.AddDays(-1)), _date,
            Ui.Soft("buttonNextDay", "", "\uE76C", (_, _) => _date.Value = _date.Value.AddDays(1)), _dayName), _card);
    }

    private DateTime TimeOf(int row) => _date.Value.Date.AddHours(BookingService.OpenHour).AddMinutes(30 * row);

    public override void Reload()
    {
        _rooms = SpaceRepository.Find("", SpaceType.Meeting);
        _dayName.Text = $"{_date.Value:dddd}";
        _grid.Columns.Clear();
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Час", FillWeight = 30, SortMode = DataGridViewColumnSortMode.NotSortable });
        foreach (var r in _rooms)
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = $"{r.Name}, місць: {r.Capacity}", SortMode = DataGridViewColumnSortMode.NotSortable });

        List<Booking> day;
        using (var conn = Db.Open())
            day = BookingRepository.Overlapping(conn, _date.Value.Date, _date.Value.Date.AddDays(1));
        for (int i = 0; i < (BookingService.CloseHour - BookingService.OpenHour) * 2; i++)
        {
            var t = TimeOf(i);
            var row = _grid.Rows[_grid.Rows.Add()];
            row.Cells[0].Value = $"{t:HH:mm}";
            for (int c = 0; c < _rooms.Count; c++)
            {
                var b = day.FirstOrDefault(x => x.SpaceId == _rooms[c].Id && x.Start < t.AddMinutes(30) && x.End > t);
                row.Cells[c + 1].Style.BackColor = b is null ? Theme.Card : Theme.Busy;
                row.Cells[c + 1].Tag = b;
                // Ім'я пишемо лише в першій клітинці бронювання.
                if (b is not null && (b.Start >= t || i == 0)) row.Cells[c + 1].Value = $"{b.ClientName.Split(' ')[0]}, {b.Start:HH:mm}–{b.End:HH:mm}";
            }
        }
        _grid.CurrentCell = null;
    }

    private void Book(int row, int col) => Msg.Try(() =>
    {
        if (_grid[col, row].Tag is Booking b) throw new RuleException($"Цей час зайнято: {b.ClientName}, {b.Start:HH:mm}–{b.End:HH:mm}.");
        using var f = new BookingForm(new Booking { SpaceId = _rooms[col - 1].Id, Start = TimeOf(row), End = TimeOf(row).AddMinutes(30) });
        if (f.ShowDialog(FindForm()) == DialogResult.OK) Reload();
    });
}

/// <summary>База клієнтів із фото та характеристикою.</summary>
public class ClientsPage : PageBase
{
    private readonly TextBox _search = new() { Name = "textSearch", PlaceholderText = "Прізвище, телефон або пошта" };
    private readonly DataGridView _grid = Ui.Grid("gridClients", ("Прізвище, ім'я, по батькові", 45), ("Телефон", 25), ("Пошта", 32));
    private readonly PictureBox _photo = new() { Name = "pictureClient", SizeMode = PictureBoxSizeMode.Zoom, Dock = DockStyle.Top, Height = 200, BackColor = Theme.Card };
    private readonly Label _info = Ui.Label("", 10.5f);

    public ClientsPage() : base("Клієнти", "База резидентів коворкінгу з фото для впізнавання на вході.")
    {
        _search.TextChanged += (_, _) => Reload();
        _grid.SelectionChanged += (_, _) => ShowCard();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) Edit(); };
        _info.AutoSize = false;
        _info.Dock = DockStyle.Fill;
        _info.Padding = new Padding(0, 12, 0, 0);
        _info.TextAlign = ContentAlignment.TopCenter;
        var list = new Card { Dock = DockStyle.Fill };
        list.Controls.Add(_grid);
        var side = new Card { Dock = DockStyle.Right, Width = 270 };
        side.Controls.AddRange([_info, _photo]);
        var body = new Panel { Dock = DockStyle.Fill };
        body.Controls.AddRange([list, side]);
        Compose(Ui.Row(
            Ui.Button("buttonAdd", "Додати", "\uE710", (_, _) => Show(new Client())),
            Ui.Soft("buttonEdit", "Змінити", "\uE70F", (_, _) => Edit()),
            Ui.Soft("buttonDelete", "Видалити", "\uE74D", (_, _) => Delete()),
            new InputFrame(_search, 300, 38)), body);
    }

    public override void Reload()
    {
        Ui.Fill(_grid, ClientRepository.Find(_search.Text), c => [c.FullName, c.Phone, c.Email]);
        ShowCard();
    }

    private void ShowCard()
    {
        var c = Ui.Selected<Client>(_grid);
        _photo.Image?.Dispose();
        _photo.Image = Ui.ToImage(c?.Photo);
        _info.Text = c is null ? "Оберіть клієнта в таблиці" : $"{c.FullName}\n{c.Phone}\n\n{c.Note}";
    }

    private void Show(Client c)
    {
        using var f = new ClientForm(c);
        if (f.ShowDialog(FindForm()) == DialogResult.OK) Reload();
    }

    private Client Current() => Ui.Selected<Client>(_grid) ?? throw new RuleException("Спочатку оберіть клієнта в таблиці.");

    private void Edit() => Msg.Try(() => Show(Current()));

    private void Delete() => Msg.Try(() =>
    {
        var c = Current();
        if (!Msg.Ask($"Видалити клієнта {c.FullName}?")) return;
        ClientService.Delete(c);
        Reload();
    });
}

/// <summary>Довідник просторів і цін.</summary>
public class SpacesPage : PageBase
{
    private readonly TextBox _search = new() { Name = "textSearch", PlaceholderText = "Назва простору" };
    private readonly ComboBox _type = Ui.Combo("comboTypeFilter", Enum.GetValues<SpaceType>().Select(t => (object)Names.Of(t)).Prepend("Усі типи"));
    private readonly DataGridView _grid = Ui.Grid("gridSpaces", ("Назва", 35), ("Тип", 22), ("Місць", 12), ("Година, грн", 15), ("День, грн", 15), ("Місяць, грн", 15));

    public SpacesPage() : base("Простори", "Робочі місця, офіси та переговорні, які здаються в оренду.")
    {
        _search.TextChanged += (_, _) => Reload();
        _type.SelectedIndexChanged += (_, _) => Reload();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) Edit(); };
        var card = new Card { Dock = DockStyle.Fill };
        card.Controls.Add(_grid);
        Compose(Ui.Row(
            Ui.Button("buttonAdd", "Додати", "\uE710", (_, _) => Show(new Space())),
            Ui.Soft("buttonEdit", "Змінити", "\uE70F", (_, _) => Edit()),
            Ui.Soft("buttonDelete", "Видалити", "\uE74D", (_, _) => Delete()),
            new InputFrame(_search, 240, 38), new InputFrame(_type, 170, 38)), card);
    }

    public override void Reload()
    {
        static string Price(decimal p) => p > 0 ? $"{p:N0}" : "–";
        Ui.Fill(_grid, SpaceRepository.Find(_search.Text, _type.SelectedIndex > 0 ? (SpaceType)(_type.SelectedIndex - 1) : null),
            s => [s.Name, Names.Of(s.Type), s.Capacity, Price(s.PriceHour), Price(s.PriceDay), Price(s.PriceMonth)]);
    }

    private void Show(Space s)
    {
        using var f = new SpaceForm(s);
        if (f.ShowDialog(FindForm()) == DialogResult.OK) Reload();
    }

    private Space Current() => Ui.Selected<Space>(_grid) ?? throw new RuleException("Спочатку оберіть простір у таблиці.");

    private void Edit() => Msg.Try(() => Show(Current()));

    private void Delete() => Msg.Try(() =>
    {
        var s = Current();
        if (!Msg.Ask($"Видалити простір «{s.Name}»?")) return;
        SpaceService.Delete(s);
        Reload();
    });
}

/// <summary>Абонементи та реєстрація входу.</summary>
public class SubscriptionsPage : PageBase
{
    private readonly TextBox _search = new() { Name = "textSearch", PlaceholderText = "Прізвище клієнта" };
    private readonly DataGridView _grid = Ui.Grid("gridSubscriptions", ("Клієнт", 34), ("План", 24), ("Діє з", 14), ("Діє до", 14), ("Залишок візитів", 18), ("Стан", 16));

    public SubscriptionsPage() : base("Абонементи", "Продаж абонементів і контроль доступу за кількістю візитів.")
    {
        _search.TextChanged += (_, _) => Reload();
        _grid.CellFormatting += (_, e) =>
        {
            if (_grid.Rows[e.RowIndex].Tag is not Subscription s || e.CellStyle is null) return;
            e.CellStyle.BackColor = s.Status switch { "Прострочений" => Theme.Busy, "Вичерпаний" => Theme.Part, _ => Theme.Card };
        };
        var card = new Card { Dock = DockStyle.Fill };
        card.Controls.Add(_grid);
        Compose(Ui.Row(
            Ui.Button("buttonVisit", "Зареєструвати вхід", "\uE73E", (_, _) => Visit()),
            Ui.Soft("buttonAdd", "Продати абонемент", "\uE710", (_, _) => Sell()),
            Ui.Soft("buttonDelete", "Видалити", "\uE74D", (_, _) => Delete()),
            new InputFrame(_search, 240, 38)), card);
    }

    public override void Reload() => Ui.Fill(_grid, SubscriptionRepository.Find(_search.Text),
        s => [s.ClientName, s.PlanName, $"{s.Start:dd.MM.yyyy}", $"{s.End:dd.MM.yyyy}", s.Left, s.Status]);

    private Subscription Current() => Ui.Selected<Subscription>(_grid) ?? throw new RuleException("Спочатку оберіть абонемент у таблиці.");

    private void Visit() => Msg.Try(() =>
    {
        var text = SubscriptionService.RegisterVisit(Current());
        Reload();
        Msg.Info(text);
    });

    private void Sell()
    {
        using var f = new SubscriptionForm();
        if (f.ShowDialog(FindForm()) == DialogResult.OK) Reload();
    }

    private void Delete() => Msg.Try(() =>
    {
        var s = Current();
        if (!Msg.Ask($"Видалити абонемент клієнта {s.ClientName} разом з історією візитів?")) return;
        SubscriptionRepository.Delete(s.Id);
        Reload();
    });
}

/// <summary>Фінансовий звіт за місяць.</summary>
public class ReportPage : PageBase
{
    // Назви місяців беремо з культури uk-UA: DateTimePicker показує їх мовою Windows.
    private readonly ComboBox _month = Ui.Combo("comboMonth", Enumerable.Range(0, 24)
        .Select(i => (object)$"{DateTime.Today.AddMonths(-i):MMMM yyyy}"));
    private readonly DataGridView _grid = Ui.Grid("gridReport", ("Зона", 30), ("Кількість", 14), ("Дохід, грн", 18), ("Частка", 12));
    private readonly Panel _chart = new() { Dock = DockStyle.Fill, BackColor = Theme.Card };
    private List<ReportRow> _rows = [];

    public ReportPage() : base("Фінансовий звіт", "Доходи за місяць у розрізі зон. Найприбутковішу зону виділено кольором.")
    {
        _month.SelectedIndexChanged += (_, _) => Reload();
        _chart.Paint += (_, e) => DrawChart(e.Graphics);
        _chart.Resize += (_, _) => _chart.Invalidate();
        var table = new Card { Dock = DockStyle.Top, Height = 324 };
        table.Controls.Add(_grid);
        var chart = new Card { Dock = DockStyle.Fill };
        chart.Controls.Add(_chart);
        Compose(Ui.Row(new InputFrame(_month, 190, 38), Ui.Button("buttonExport", "Експорт в Excel", "\uE74E", (_, _) => Export())), table, chart);
    }

    private DateTime Month => DateTime.Today.AddMonths(-_month.SelectedIndex);

    public override void Reload()
    {
        _rows = ReportService.Monthly(Month);
        decimal sum = _rows.Sum(r => r.Sum), max = _rows.Max(r => r.Sum);
        Ui.Fill(_grid, _rows, r => [r.Zone, r.Count, $"{r.Sum:N2}", sum == 0 ? "–" : $"{r.Sum / sum:P1}"]);
        foreach (DataGridViewRow row in _grid.Rows)
            if (max > 0 && ((ReportRow)row.Tag!).Sum == max) row.DefaultCellStyle.BackColor = Theme.Free;
        var total = _grid.Rows[_grid.Rows.Add("Разом", "", $"{sum:N2}", "")];
        total.DefaultCellStyle.Font = Theme.Font(10.5f, true);
        _grid.CurrentCell = null;    // додавання рядка знову виділяє перший запис
        _chart.Invalidate();
    }

    private void DrawChart(Graphics g)
    {
        decimal max = _rows.Count == 0 ? 0 : _rows.Max(r => r.Sum);
        if (max == 0) { TextRenderer.DrawText(g, "За цей місяць доходів немає", Theme.Font(11), new Point(4, 4), Theme.Muted); return; }
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        float step = Math.Min(34, _chart.Height / (float)_rows.Count);
        using var font = Theme.Font(9.5f);
        for (int i = 0; i < _rows.Count; i++)
        {
            var r = _rows[i];
            int y = (int)(i * step);
            TextRenderer.DrawText(g, r.Zone, font, new Point(0, y + 2), Theme.Text);
            float w = Math.Max(8, (float)(r.Sum / max) * (_chart.Width - 250));
            using var path = Theme.Round(new RectangleF(130, y + 3, w, step - 10), 4);
            using var brush = new SolidBrush(r.Sum == max ? Theme.Accent : ControlPaint.Light(Theme.Accent, 0.9f));
            g.FillPath(brush, path);
            TextRenderer.DrawText(g, $"{r.Sum:N0} грн", font, new Point((int)(138 + w), y + 2), Theme.Muted);
        }
    }

    private void Export()
    {
        using var d = new SaveFileDialog { Title = "Зберегти звіт", Filter = "Книга Excel|*.xlsx", FileName = $"Звіт_{Month:yyyy-MM}.xlsx" };
        if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
        Msg.Try(() =>
        {
            try { ReportService.Export(Month, d.FileName); }
            catch (IOException) { throw new RuleException("Не вдалося записати файл. Закрийте його в Excel і повторіть спробу."); }
            Msg.Info("Звіт збережено:\n" + d.FileName);
        });
    }
}

/// <summary>Налаштування вигляду застосунку.</summary>
public class SettingsPage : PageBase
{
    private readonly ComboBox _start = Ui.Combo("comboStartPage", MainForm.Pages.Select(p => (object)p.Title));

    public SettingsPage() : base("Налаштування", "Зміни застосовуються одразу і зберігаються до наступного запуску.")
    {
        var card = new Card { Dock = DockStyle.Top, Height = 250 };
        var t1 = Ui.Label("Колірна тема", 11, true);
        t1.Location = new Point(24, 22);
        card.Controls.Add(t1);
        int x = 24;
        foreach (var (name, colors) in Theme.All)
        {
            var b = new RoundButton
            {
                Name = "theme" + x, Text = name, Fill = Theme.Hex(colors.Accent), Bounds = new Rectangle(x, 54, 140, 52),
                Glyph = name == AppSettings.Current.Theme ? "\uE73E" : ""
            };
            b.Click += (_, _) =>
            {
                AppSettings.Current.Theme = name;
                AppSettings.Current.Save();
                ((MainForm)FindForm()!).Open("Налаштування");
            };
            card.Controls.Add(b);
            x += 152;
        }
        var t2 = Ui.Label("Сторінка після запуску", 11, true);
        t2.Location = new Point(24, 132);
        _start.Text = AppSettings.Current.StartPage;
        _start.SelectedIndexChanged += (_, _) => { AppSettings.Current.StartPage = _start.Text; AppSettings.Current.Save(); };
        card.Controls.AddRange([t2, new InputFrame(_start, 292) { Location = new Point(24, 162) }]);
        Compose(card, new Panel { Dock = DockStyle.Fill });
    }

    public override void Reload() { }
}
