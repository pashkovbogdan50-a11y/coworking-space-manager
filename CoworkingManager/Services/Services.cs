using System.Text.RegularExpressions;
using CoworkingManager.Data;
using CoworkingManager.Models;

namespace CoworkingManager.Services;

/// <summary>Правила для карток клієнтів.</summary>
public static class ClientService
{
    public static void Save(Client c)
    {
        c.FullName = Regex.Replace(c.FullName.Trim(), @"\s+", " ");
        c.Phone = Regex.Replace(c.Phone, @"[\s\-()]", "");
        c.Email = c.Email.Trim();
        if (c.FullName.Length == 0) throw new RuleException("Вкажіть прізвище та ім'я клієнта.");
        if (!Regex.IsMatch(c.FullName, @"^[\p{L}'’\-]+( [\p{L}'’\-]+)+$"))
            throw new RuleException("Прізвище та ім'я мають складатися щонайменше з двох слів без цифр.");
        if (!Regex.IsMatch(c.Phone, @"^\+380\d{9}$"))
            throw new RuleException("Телефон має бути у форматі +380XXXXXXXXX.");
        if (c.Email.Length > 0 && !Regex.IsMatch(c.Email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            throw new RuleException("Електронна пошта вказана з помилкою.");
        if (ClientRepository.PhoneTaken(c.Phone, c.Id))
            throw new RuleException("Клієнт із таким номером телефону вже є в базі.");
        ClientRepository.Save(c);
    }

    public static void Delete(Client c)
    {
        long links = ClientRepository.Links(c.Id);
        if (links > 0)
            throw new RuleException($"Клієнта не можна видалити: з ним пов'язано записів – {links} (бронювання та абонементи).");
        ClientRepository.Delete(c.Id);
    }
}

/// <summary>Правила для просторів.</summary>
public static class SpaceService
{
    public static void Save(Space s)
    {
        s.Name = s.Name.Trim();
        if (s.Name.Length == 0) throw new RuleException("Вкажіть назву простору.");
        if (s.PriceHour == 0 && s.PriceDay == 0 && s.PriceMonth == 0)
            throw new RuleException("Вкажіть ціну хоча б для одного тарифу.");
        if (SpaceRepository.Find().Any(x => x.Id != s.Id && x.Name.Equals(s.Name, StringComparison.CurrentCultureIgnoreCase)))
            throw new RuleException("Простір із такою назвою вже існує.");
        SpaceRepository.Save(s);
    }

    public static void Delete(Space s)
    {
        long links = SpaceRepository.Links(s.Id);
        if (links > 0)
            throw new RuleException($"Простір не можна видалити: для нього є бронювання ({links}).");
        SpaceRepository.Delete(s.Id);
    }
}

/// <summary>Бронювання: розрахунок вартості та контроль накладок.</summary>
public static class BookingService
{
    public const int OpenHour = 8, CloseHour = 22;

    /// <summary>Обчислює межі оренди для денного та місячного тарифів.</summary>
    public static (DateTime Start, DateTime End) Period(Tariff tariff, DateTime date, int count)
    {
        var last = tariff == Tariff.Day ? date.Date.AddDays(count - 1) : date.Date.AddMonths(count).AddDays(-1);
        return (date.Date.AddHours(OpenHour), last.AddHours(CloseHour));
    }

    /// <summary>Вартість = ціна тарифу × кількість одиниць + обладнання.</summary>
    public static decimal Calculate(Space space, Tariff tariff, DateTime start, DateTime end,
        int count, IEnumerable<Equipment> equipment)
    {
        decimal units = tariff == Tariff.Hour ? (decimal)(end - start).TotalHours : count;
        return Math.Round(space.PriceFor(tariff) * Math.Max(units, 0) + equipment.Sum(e => e.Price), 2);
    }

    /// <summary>Найбільша кількість одночасних бронювань у проміжку [from; to).</summary>
    public static int PeakLoad(IEnumerable<Booking> bookings, DateTime from, DateTime to)
    {
        var events = new List<(DateTime Time, int Delta)>();
        foreach (var b in bookings.Where(b => b.Start < to && b.End > from))
        {
            events.Add((b.Start < from ? from : b.Start, +1));
            events.Add((b.End, -1));
        }
        int now = 0, peak = 0;
        // За однакового часу спершу враховуємо звільнення місця (−1), потім зайняття (+1).
        foreach (var e in events.OrderBy(e => e.Time).ThenBy(e => e.Delta))
        {
            now += e.Delta;
            peak = Math.Max(peak, now);
        }
        return peak;
    }

    /// <summary>Скільки паралельних бронювань дозволяє простір.</summary>
    public static int Limit(Space s) => s.Type == SpaceType.Flex ? s.Capacity : 1;

    public static void Save(Booking b, Space space)
    {
        if (b.End <= b.Start) throw new RuleException("Час завершення має бути пізнішим за час початку.");
        if (space.PriceFor(b.Tariff) == 0) throw new RuleException("Для цього простору обраний тариф недоступний.");
        var minStart = b.Tariff == Tariff.Hour ? DateTime.Now : DateTime.Today;
        if (b.Id == 0 && b.Start < minStart) throw new RuleException("Не можна створити бронювання на час, що вже минув.");

        // Перевірка і запис виконуються в одній транзакції.
        using var conn = Db.Open();
        using var tx = conn.BeginTransaction();
        var others = BookingRepository.Overlapping(conn, b.Start, b.End, space.Id, b.Id);
        if (PeakLoad(others, b.Start, b.End) >= Limit(space))
            throw new RuleException(space.Type == SpaceType.Flex
                ? $"У просторі «{space.Name}» немає вільних місць на цей час."
                : $"Простір уже заброньовано: {others[0].ClientName}, {others[0].Start:dd.MM HH:mm} – {others[0].End:dd.MM HH:mm}.");
        BookingRepository.Save(conn, b);
        tx.Commit();
    }

    /// <summary>Підбір вільних просторів за типом, місткістю та часом.</summary>
    public static List<Space> FindFree(SpaceType type, int minCapacity, DateTime start, DateTime end)
    {
        if (end <= start) throw new RuleException("Час завершення має бути пізнішим за час початку.");
        using var conn = Db.Open();
        var busy = BookingRepository.Overlapping(conn, start, end).ToLookup(b => b.SpaceId);
        return SpaceRepository.Find("", type)
            .Where(s => s.Capacity >= minCapacity && PeakLoad(busy[s.Id], start, end) < Limit(s))
            .OrderBy(s => s.Capacity).ToList();
    }
}

/// <summary>Абонементи: продаж і контроль доступу.</summary>
public static class SubscriptionService
{
    public static void Sell(Client client, Plan plan, DateTime start)
    {
        var end = start.Date.AddDays(plan.Days - 1);
        if (SubscriptionRepository.Find().Any(s => s.ClientId == client.Id && s.Status == "Активний"
                && s.Start <= end && s.End >= start.Date))
            throw new RuleException("У клієнта вже є активний абонемент на цей період.");
        SubscriptionRepository.Add(client.Id, plan, start);
    }

    /// <summary>Реєструє вхід. Протягом одного дня візит списується лише раз.</summary>
    public static string RegisterVisit(Subscription s)
    {
        if (DateTime.Today < s.Start) throw new RuleException($"Доступ заборонено: абонемент починає діяти {s.Start:dd.MM.yyyy}.");
        if (DateTime.Today > s.End) throw new RuleException($"Доступ заборонено: термін дії абонемента закінчився {s.End:dd.MM.yyyy}.");
        if (s.Status == "Вичерпаний") throw new RuleException("Доступ заборонено: ліміт візитів вичерпано.");
        return SubscriptionRepository.AddVisit(s.Id, DateTime.Today)
            ? $"Вхід дозволено. {s.ClientName}: візит зараховано."
            : "Вхід дозволено. Сьогоднішній візит уже зараховано, повторно він не списується.";
    }
}
