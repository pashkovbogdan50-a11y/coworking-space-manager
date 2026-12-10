using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using CoworkingManager.Data;
using CoworkingManager.Models;
using CoworkingManager.Services;

namespace CoworkingManager.UI;

/// <summary>Базове діалогове вікно з кнопками «Зберегти» і «Скасувати».</summary>
public abstract class DialogBase : Form
{
    protected DialogBase(string name, string title, int width, int height, string okText = "Зберегти")
    {
        Name = name;
        Text = title;
        ClientSize = new Size(width, height);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Back;
        var head = Ui.Label(title, 15, true);
        head.Location = new Point(22, 16);
        Controls.Add(head);

        var ok = Ui.Button("buttonSave", okText, "\uE73E", (_, _) => { if (Msg.Try(Save)) DialogResult = DialogResult.OK; });
        ok.Location = new Point(width - ok.Width - 24, height - 56);
        var cancel = Ui.Soft("buttonCancel", "Скасувати", "", (_, _) => DialogResult = DialogResult.Cancel);
        cancel.Location = new Point(ok.Left - cancel.Width - 10, ok.Top);
        Controls.AddRange([cancel, ok]);
        CancelButton = cancel;
    }

    /// <summary>Перевіряє та зберігає дані; у разі помилки кидає RuleException.</summary>
    protected abstract void Save();

    /// <summary>Розміщує підпис і поле введення під ним.</summary>
    protected void Field(string caption, Control input, int x, int y, int width, int height = 34)
    {
        var l = Ui.Label(caption, 9, true, Theme.Muted);
        l.Location = new Point(x, y);
        Controls.Add(l);
        if (input is DateTimePicker or CheckedListBox)
        {
            input.SetBounds(x, y + 22, width, height);
            Controls.Add(input);
        }
        else Controls.Add(new InputFrame(input, width, height) { Location = new Point(x, y + 20) });
    }
}

/// <summary>Картка клієнта з фото та характеристикою.</summary>
public class ClientForm : DialogBase
{
    private readonly Client _c;
    private readonly TextBox _name = new() { Name = "textName", MaxLength = 100 };
    private readonly TextBox _phone = new() { Name = "textPhone", MaxLength = 20 };
    private readonly TextBox _email = new() { Name = "textEmail", MaxLength = 100 };
    private readonly RichTextBox _note = new() { Name = "richNote", Multiline = true };
    private readonly PictureBox _photo = new() { Name = "pictureClient", SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Hex("#E6E1D5") };
    private byte[]? _data;

    public ClientForm(Client c) : base("clientForm", c.Id == 0 ? "Новий клієнт" : "Редагування клієнта", 640, 440)
    {
        _c = c;
        (_name.Text, _phone.Text, _email.Text, _note.Text) = (c.FullName, c.Phone, c.Email, c.Note);
        if (c.Id == 0) _phone.Text = "+380";
        _data = c.Photo;
        _photo.Image = Ui.ToImage(_data);
        _photo.SetBounds(24, 66, 190, 190);
        var load = Ui.Soft("buttonPhoto", "Обрати фото", "\uE722", (_, _) => ChoosePhoto());
        load.SetBounds(24, 266, 190, 36);
        var clear = Ui.Soft("buttonClearPhoto", "Прибрати фото", "\uE74D", (_, _) => { _data = null; _photo.Image = null; });
        clear.SetBounds(24, 308, 190, 36);
        Controls.AddRange([_photo, load, clear]);
        Field("Прізвище, ім'я, по батькові", _name, 238, 62, 378);
        Field("Телефон", _phone, 238, 124, 180);
        Field("Електронна пошта", _email, 432, 124, 184);
        Field("Характеристика", _note, 238, 186, 378, 156);
        ActiveControl = _name;
    }

    private void ChoosePhoto()
    {
        using var d = new OpenFileDialog { Title = "Фото клієнта", Filter = "Зображення|*.jpg;*.jpeg;*.png;*.bmp" };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        Msg.Try(() =>
        {
            _data = Shrink(d.FileName);
            _photo.Image = Ui.ToImage(_data);
        });
    }

    /// <summary>Зменшує фото до 480 пікселів, щоб не збільшувати базу даних.</summary>
    private static byte[] Shrink(string path)
    {
        try
        {
            using var src = Image.FromFile(path);
            double k = Math.Min(1, 480.0 / Math.Max(src.Width, src.Height));
            using var bmp = new Bitmap(Math.Max(1, (int)(src.Width * k)), Math.Max(1, (int)(src.Height * k)));
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(src, 0, 0, bmp.Width, bmp.Height);
            }
            using var ms = new MemoryStream();
            bmp.Save(ms, ImageFormat.Jpeg);
            return ms.ToArray();
        }
        catch (Exception ex) when (ex is OutOfMemoryException or ArgumentException or IOException)
        {
            throw new RuleException("Файл не є зображенням або пошкоджений.");
        }
    }

    protected override void Save() => ClientService.Save(new Client
    {
        Id = _c.Id, FullName = _name.Text, Phone = _phone.Text, Email = _email.Text, Note = _note.Text.Trim(), Photo = _data
    });
}

/// <summary>Параметри простору та ціни.</summary>
public class SpaceForm : DialogBase
{
    private readonly Space _s;
    private readonly TextBox _name = new() { Name = "textSpaceName", MaxLength = 60 };
    private readonly ComboBox _type = Ui.Combo("comboType", Enum.GetValues<SpaceType>().Select(t => (object)Names.Of(t)));
    private readonly NumericUpDown _cap = Num("numCapacity", 1, 200);
    private readonly NumericUpDown _hour = Num("numHour", 0, 100000), _day = Num("numDay", 0, 100000), _month = Num("numMonth", 0, 1000000);

    private static NumericUpDown Num(string name, int min, int max) => new() { Name = name, Minimum = min, Maximum = max, BorderStyle = BorderStyle.None };

    public SpaceForm(Space s) : base("spaceForm", s.Id == 0 ? "Новий простір" : "Редагування простору", 500, 340)
    {
        _s = s;
        _name.Text = s.Name;
        _type.SelectedIndex = (int)s.Type;
        (_cap.Value, _hour.Value, _day.Value, _month.Value) = (s.Capacity, s.PriceHour, s.PriceDay, s.PriceMonth);
        Field("Назва", _name, 24, 62, 452);
        Field("Тип простору", _type, 24, 126, 300);
        Field("Кількість місць", _cap, 340, 126, 136);
        Field("Ціна за годину, грн", _hour, 24, 190, 140);
        Field("Ціна за день, грн", _day, 180, 190, 140);
        Field("Ціна за місяць, грн", _month, 336, 190, 140);
        var hint = Ui.Label("Ціна 0 означає, що тариф для простору недоступний.", 9, false, Theme.Muted);
        hint.Location = new Point(24, 250);
        Controls.Add(hint);
        ActiveControl = _name;
    }

    protected override void Save() => SpaceService.Save(new Space
    {
        Id = _s.Id, Name = _name.Text, Type = (SpaceType)_type.SelectedIndex, Capacity = (int)_cap.Value,
        PriceHour = _hour.Value, PriceDay = _day.Value, PriceMonth = _month.Value
    });
}

/// <summary>Створення та редагування бронювання з розрахунком вартості.</summary>
public class BookingForm : DialogBase
{
    private readonly Booking _b;
    private readonly ComboBox _client = Ui.Combo("comboClient", ClientRepository.Find());
    private readonly ComboBox _space = Ui.Combo("comboSpace", SpaceRepository.Find());
    private readonly ComboBox _tariff = Ui.Combo("comboTariff", []);
    private readonly DateTimePicker _date = Ui.Date("dateStart");
    private readonly ComboBox _from = Ui.Combo("comboFrom", Ui.Times()), _to = Ui.Combo("comboTo", Ui.Times());
    private readonly NumericUpDown _count = new() { Name = "numCount", Minimum = 1, Maximum = 60, BorderStyle = BorderStyle.None };
    private readonly CheckedListBox _equipment = new() { Name = "checkedEquipment", CheckOnClick = true, BorderStyle = BorderStyle.None, BackColor = Theme.Back, Font = Theme.Font() };
    private readonly Label _total = Ui.Label("", 17, true, Theme.Accent);

    public BookingForm(Booking b) : base("bookingForm", b.Id == 0 ? "Нове бронювання" : "Редагування бронювання", 560, 470)
    {
        _b = b;
        Field("Клієнт", _client, 24, 62, 512);
        Field("Простір", _space, 24, 126, 330);
        Field("Тариф", _tariff, 370, 126, 166);
        Field("Дата початку", _date, 24, 190, 140);
        Field("Початок", _from, 180, 190, 100);
        Field("Кінець", _to, 296, 190, 100);
        Field("Днів / місяців", _count, 412, 190, 124);
        Field("Додаткове обладнання", _equipment, 24, 256, 300, 96);
        var cap = Ui.Label("До сплати", 9, true, Theme.Muted);
        cap.Location = new Point(370, 256);
        _total.Name = "labelTotal";
        _total.Location = new Point(366, 276);
        Controls.AddRange([cap, _total]);

        foreach (var e in SpaceRepository.Equipment()) _equipment.Items.Add(e);
        Select(_client, (Client c) => c.Id == b.ClientId);
        Select(_space, (Space s) => s.Id == b.SpaceId);
        _space.SelectedIndexChanged += (_, _) => FillTariffs();
        _tariff.SelectedIndexChanged += (_, _) => Recalculate();
        foreach (var c in new[] { _from, _to }) c.SelectedIndexChanged += (_, _) => Recalculate();
        _date.ValueChanged += (_, _) => Recalculate();
        _count.ValueChanged += (_, _) => Recalculate();
        // ItemCheck виникає до зміни позначки, тому перерахунок відкладаємо.
        _equipment.ItemCheck += (_, _) => { if (IsHandleCreated) BeginInvoke(Recalculate); };

        var start = b.Start == default ? DateTime.Now.AddHours(1) : b.Start;
        if (b.Start == default && start.Hour >= BookingService.CloseHour) start = start.Date.AddDays(1).AddHours(BookingService.OpenHour);
        _date.Value = start;
        _from.Text = $"{Math.Clamp(start.Hour, 8, 21):00}:{(start.Minute >= 30 ? 30 : 0):00}";
        _to.Text = b.End == default ? $"{Math.Clamp(start.Hour, 8, 21) + 1:00}:00" : $"{b.End:HH:mm}";
        FillTariffs();
        if (b.Id == 0) return;
        _tariff.SelectedItem = Names.Of(b.Tariff);
        if (b.Tariff == Tariff.Day) _count.Value = (b.End.Date - b.Start.Date).Days + 1;
        if (b.Tariff == Tariff.Month)
        {
            var e = b.End.Date.AddDays(1);
            _count.Value = Math.Max(1, (e.Year - b.Start.Year) * 12 + e.Month - b.Start.Month);
        }
        var used = BookingRepository.EquipmentOf(b.Id);
        for (int i = 0; i < _equipment.Items.Count; i++)
            _equipment.SetItemChecked(i, used.Contains(((Equipment)_equipment.Items[i]).Id));
        Recalculate();
    }

    private static void Select<T>(ComboBox box, Func<T, bool> match)
    {
        var item = box.Items.Cast<T>().FirstOrDefault(match);
        if (item is not null) box.SelectedItem = item;
    }

    private Space CurrentSpace => (Space)_space.SelectedItem!;
    private Tariff CurrentTariff => Enum.GetValues<Tariff>().First(t => Names.Of(t) == _tariff.Text);

    /// <summary>Показує лише ті тарифи, для яких у простору задано ціну.</summary>
    private void FillTariffs()
    {
        var old = _tariff.Text;
        _tariff.Items.Clear();
        foreach (var t in Enum.GetValues<Tariff>().Where(t => CurrentSpace.PriceFor(t) > 0)) _tariff.Items.Add(Names.Of(t));
        _tariff.SelectedIndex = Math.Max(0, _tariff.Items.IndexOf(old));
    }

    private (DateTime Start, DateTime End) Range() => CurrentTariff == Tariff.Hour
        ? (Ui.At(_date, _from), Ui.At(_date, _to))
        : BookingService.Period(CurrentTariff, _date.Value, (int)_count.Value);

    private void Recalculate()
    {
        if (_tariff.Text == "" || _from.Text == "" || _to.Text == "") return;
        bool hourly = CurrentTariff == Tariff.Hour;
        _from.Enabled = _to.Enabled = hourly;
        _count.Enabled = !hourly;
        var (start, end) = Range();
        _b.Total = BookingService.Calculate(CurrentSpace, CurrentTariff, start, end, (int)_count.Value,
            _equipment.CheckedItems.Cast<Equipment>());
        _total.Text = $"{_b.Total:N2} грн";
    }

    protected override void Save()
    {
        if (_client.SelectedItem is not Client client) throw new RuleException("Спочатку додайте клієнта.");
        Recalculate();
        var (start, end) = Range();
        BookingService.Save(new Booking
        {
            Id = _b.Id, ClientId = client.Id, SpaceId = CurrentSpace.Id, Start = start, End = end,
            Tariff = CurrentTariff, Total = _b.Total,
            EquipmentIds = _equipment.CheckedItems.Cast<Equipment>().Select(e => e.Id).ToList()
        }, CurrentSpace);
    }
}

/// <summary>Підбір вільного простору за часом і місткістю.</summary>
public class FreeSpaceForm : DialogBase
{
    private readonly ComboBox _type = Ui.Combo("comboFreeType", Enum.GetValues<SpaceType>().Select(t => (object)Names.Of(t)));
    private readonly DateTimePicker _date = Ui.Date("dateFree");
    private readonly ComboBox _from = Ui.Combo("comboFreeFrom", Ui.Times()), _to = Ui.Combo("comboFreeTo", Ui.Times());
    private readonly NumericUpDown _cap = new() { Name = "numFreeCapacity", Minimum = 1, Maximum = 200, BorderStyle = BorderStyle.None };
    private readonly DataGridView _grid = Ui.Grid("gridFree", ("Простір", 50), ("Місць", 15), ("Ціна за годину", 25), ("Ціна за день", 25));

    /// <summary>Заготовка бронювання для обраного простору.</summary>
    public Booking Result { get; private set; } = new();

    public FreeSpaceForm() : base("freeSpaceForm", "Підбір вільного простору", 680, 470, "Забронювати")
    {
        _type.SelectedIndex = (int)SpaceType.Meeting;
        _date.Value = DateTime.Today.AddDays(1);
        (_from.Text, _to.Text) = ("14:00", "16:00");
        Field("Тип простору", _type, 24, 62, 160);
        Field("Дата", _date, 198, 62, 126);
        Field("Початок", _from, 338, 62, 84);
        Field("Кінець", _to, 434, 62, 84);
        Field("Місць від", _cap, 530, 62, 70);
        var find = Ui.Button("buttonFind", "", "\uE721", (_, _) => Search());
        find.SetBounds(612, 82, 44, 34);
        var card = new Card { Bounds = new Rectangle(20, 130, 640, 270), Padding = new Padding(14, 10, 16, 16) };
        card.Controls.Add(_grid);
        Controls.AddRange([find, card]);
        Load += (_, _) => Search();
    }

    private void Search() => Msg.Try(() =>
    {
        var list = BookingService.FindFree((SpaceType)_type.SelectedIndex, (int)_cap.Value, Ui.At(_date, _from), Ui.At(_date, _to));
        Ui.Fill(_grid, list, s => [s.Name, s.Capacity, s.PriceHour > 0 ? $"{s.PriceHour:N0} грн" : "–", s.PriceDay > 0 ? $"{s.PriceDay:N0} грн" : "–"]);
    });

    protected override void Save()
    {
        var s = Ui.Selected<Space>(_grid) ?? throw new RuleException("Оберіть простір у таблиці.");
        Result = new Booking { SpaceId = s.Id, Start = Ui.At(_date, _from), End = Ui.At(_date, _to) };
    }
}

/// <summary>Продаж абонемента.</summary>
public class SubscriptionForm : DialogBase
{
    private readonly ComboBox _client = Ui.Combo("comboSubClient", ClientRepository.Find());
    private readonly ComboBox _plan = Ui.Combo("comboPlan", SubscriptionRepository.Plans());
    private readonly DateTimePicker _date = Ui.Date("dateSub");

    public SubscriptionForm() : base("subscriptionForm", "Продаж абонемента", 460, 310, "Оформити")
    {
        Field("Клієнт", _client, 24, 62, 412);
        Field("План", _plan, 24, 126, 260);
        Field("Початок дії", _date, 300, 126, 136);
        _date.MinDate = DateTime.Today;
        var hint = Ui.Label("Абонемент діє 30 днів від обраної дати.", 9, false, Theme.Muted);
        hint.Location = new Point(24, 192);
        Controls.Add(hint);
    }

    protected override void Save()
    {
        if (_client.SelectedItem is not Client c) throw new RuleException("Спочатку додайте клієнта.");
        SubscriptionService.Sell(c, (Plan)_plan.SelectedItem!, _date.Value);
    }
}
