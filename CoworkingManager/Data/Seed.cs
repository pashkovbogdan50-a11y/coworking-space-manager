using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using CoworkingManager.Models;
using Microsoft.Data.Sqlite;

namespace CoworkingManager.Data;

/// <summary>Демонстраційні дані для першого запуску. Усі люди вигадані.</summary>
public static class Seed
{
    private static readonly (string Name, string Email, string Note)[] People =
    [
        ("Андрієнко Марія Олегівна", "maria", "Графічна дизайнерка. Просить місце біля вікна."),
        ("Бондар Ілля Сергійович", "illia", "Розробник, працює переважно ввечері."),
        ("Василенко Дарина Ігорівна", "daryna", "Проводить розмовні клуби, потрібен фліпчарт."),
        ("Гнатюк Остап Романович", "ostap", "Орендує офіс для команди з чотирьох осіб."),
        ("Дорошенко Юлія Вікторівна", "yuliia", "Бухгалтерка. Потрібні документи щомісяця."),
        ("Жук Тарас Миколайович", "taras", "Часто бронює переговорну для співбесід."),
        ("Кравець Олена Павлівна", "olena", "Копірайтерка, віддає перевагу тихій зоні."),
        ("Лисенко Артем Денисович", "artem", "Студент, користується абонементом на 10 днів."),
        ("Мороз Софія Андріївна", "sofiia", "Організовує майстер-класи у вихідні."),
        ("Ткаченко Назар Юрійович", "nazar", "Керівник проєктів, дзвінки з 9:00 до 11:00."),
    ];

    public static void Fill(SqliteConnection conn)
    {
        using var tx = conn.BeginTransaction();
        var rnd = new Random(24);

        for (int i = 0; i < People.Length; i++)
            conn.Insert("INSERT INTO clients(full_name,phone,email,note,photo) VALUES(@n,@p,@e,@t,@f)",
                ("@n", People[i].Name), ("@p", $"+38050000{i + 1:0000}"),
                ("@e", People[i].Email + "@example.com"), ("@t", People[i].Note),
                ("@f", Avatar(People[i].Name, i)));

        void AddSpace(string name, SpaceType t, int cap, int h, int d, int m) =>
            conn.Insert("INSERT INTO spaces(name,type,capacity,price_hour,price_day,price_month) VALUES(@n,@t,@c,@h,@d,@m)",
                ("@n", name), ("@t", t), ("@c", cap), ("@h", h), ("@d", d), ("@m", m));
        AddSpace("Відкрита зала", SpaceType.Flex, 12, 60, 320, 0);          // 1
        AddSpace("Тиха зона", SpaceType.Flex, 6, 75, 400, 0);               // 2
        for (int i = 1; i <= 6; i++) AddSpace($"Стіл F-{i}", SpaceType.Fix, 1, 0, 420, 5200);   // 3–8
        AddSpace("Офіс «Дуб»", SpaceType.Office, 4, 0, 1500, 18000);        // 9
        AddSpace("Офіс «Клен»", SpaceType.Office, 6, 0, 2100, 25000);       // 10
        AddSpace("Переговорна «Київ»", SpaceType.Meeting, 10, 350, 2400, 0);// 11
        AddSpace("Переговорна «Конотоп»", SpaceType.Meeting, 6, 250, 1700, 0);
        AddSpace("Переговорна «Львів»", SpaceType.Meeting, 4, 180, 1200, 0);

        foreach (var (n, p) in new[] { ("Проєктор", 150), ("Фліпчарт", 80), ("Вебкамера", 100), ("Маркерна дошка", 60) })
            conn.Insert("INSERT INTO equipment(name,price) VALUES(@n,@p)", ("@n", n), ("@p", p));

        void AddPlan(string n, int? limit, int days, int price) =>
            conn.Insert("INSERT INTO plans(name,visit_limit,days,price) VALUES(@n,@l,@d,@p)",
                ("@n", n), ("@l", limit), ("@d", days), ("@p", price));
        AddPlan("5 днів на місяць", 5, 30, 1400);
        AddPlan("10 днів на місяць", 10, 30, 2500);
        AddPlan("Безліміт на місяць", null, 30, 4600);

        void Book(long client, long space, DateTime s, DateTime e, Tariff t, decimal sum, long? eq = null)
        {
            var id = conn.Insert("INSERT INTO bookings(client_id,space_id,start_at,end_at,tariff,total) VALUES(@c,@s,@f,@e,@t,@m)",
                ("@c", client), ("@s", space), ("@f", s), ("@e", e), ("@t", t), ("@m", sum));
            if (eq is not null)
                conn.Exec("INSERT INTO booking_equipment SELECT @b, id, price FROM equipment WHERE id=@e", ("@b", id), ("@e", eq));
        }

        var today = DateTime.Today;
        decimal[] roomPrice = [350, 250, 180], eqPrice = [150, 80, 100, 60];
        for (int day = -35; day <= 10; day++)
        {
            var date = today.AddDays(day);
            for (int room = 0; room < 3; room++)                 // переговорні: погодинно, без накладок
                for (int h = 9 + rnd.Next(3); h < 19; h += 2 + rnd.Next(5))
                {
                    int len = 1 + rnd.Next(2);
                    long? eq = rnd.Next(3) == 0 ? rnd.Next(1, 5) : null;
                    Book(rnd.Next(1, 10), 11 + room, date.AddHours(h), date.AddHours(h + len), Tariff.Hour,
                        roomPrice[room] * len + (eq is null ? 0 : eqPrice[eq.Value - 1]), eq);
                }
            for (int k = rnd.Next(2, 6); k > 0; k--)              // денна оренда Flex-місць
            {
                bool quiet = rnd.Next(3) == 0;
                Book(rnd.Next(1, 10), quiet ? 2 : 1, date.AddHours(8), date.AddHours(22), Tariff.Day, quiet ? 400 : 320);
            }
        }
        for (int i = 0; i < 4; i++)                               // місячна оренда столів
            Book(i + 1, 3 + i, today.AddDays(-6 + i).AddHours(8), today.AddDays(-7 + i).AddMonths(1).AddHours(22), Tariff.Month, 5200);
        Book(4, 9, today.AddDays(-9).AddHours(8), today.AddDays(-10).AddMonths(1).AddHours(22), Tariff.Month, 18000);

        void Sub(long client, long plan, int startDay, int visits, decimal price)
        {
            var s = today.AddDays(startDay);
            var id = conn.Insert("INSERT INTO subscriptions(client_id,plan_id,start_on,end_on,price) VALUES(@c,@p,@f,@e,@m)",
                ("@c", client), ("@p", plan), ("@f", s), ("@e", s.AddDays(29)), ("@m", price));
            for (int i = 0; i < visits; i++)
                conn.Exec("INSERT INTO visits(subscription_id,visited_on) VALUES(@s,@d)", ("@s", id), ("@d", s.AddDays(i)));
        }
        Sub(8, 2, -8, 4, 2500);      // активний
        Sub(7, 1, -9, 5, 1400);      // вичерпаний
        Sub(2, 3, -5, 5, 4600);      // безліміт
        Sub(9, 2, -45, 7, 2500);     // прострочений
        Sub(5, 1, -2, 1, 1400);      // активний
        tx.Commit();
    }

    /// <summary>Малює умовне фото: ініціали на кольоровому тлі.</summary>
    private static byte[] Avatar(string name, int index)
    {
        Color[] colors = [Color.SeaGreen, Color.Peru, Color.SteelBlue, Color.IndianRed, Color.DarkSlateGray];
        using var bmp = new Bitmap(320, 320);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            var c = colors[index % colors.Length];
            using var back = new LinearGradientBrush(new Rectangle(0, 0, 320, 320), ControlPaint.Light(c, 0.5f), c, 60f);
            g.FillRectangle(back, 0, 0, 320, 320);
            var parts = name.Split(' ');
            using var font = new Font("Segoe UI Semibold", 84);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString($"{parts[1][0]}{parts[0][0]}", font, Brushes.White, new RectangleF(0, 0, 320, 320), sf);
        }
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Jpeg);
        return ms.ToArray();
    }
}
