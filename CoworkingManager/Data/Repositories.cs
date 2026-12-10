using CoworkingManager.Models;
using Microsoft.Data.Sqlite;

namespace CoworkingManager.Data;

/// <summary>Робота з таблицею клієнтів.</summary>
public static class ClientRepository
{
    public static List<Client> Find(string text = "")
    {
        using var conn = Db.Open();
        return conn.Query("""
            SELECT id, full_name, phone, email, note, photo FROM clients
            WHERE ulower(full_name) LIKE @q OR phone LIKE @q OR ulower(email) LIKE @q
            ORDER BY full_name
            """,
            r => new Client
            {
                Id = r.GetInt64(0), FullName = r.GetString(1), Phone = r.GetString(2),
                Email = r.GetString(3), Note = r.GetString(4),
                Photo = r.IsDBNull(5) ? null : (byte[])r[5]
            },
            ("@q", $"%{text.Trim().ToLowerInvariant()}%"));
    }

    public static bool PhoneTaken(string phone, long exceptId)
    {
        using var conn = Db.Open();
        return conn.Scalar<long>("SELECT COUNT(*) FROM clients WHERE phone=@p AND id<>@id",
            ("@p", phone), ("@id", exceptId)) > 0;
    }

    public static void Save(Client c)
    {
        using var conn = Db.Open();
        (string, object?)[] args =
        [
            ("@n", c.FullName), ("@p", c.Phone), ("@e", c.Email),
            ("@note", c.Note), ("@ph", c.Photo), ("@id", c.Id)
        ];
        if (c.Id == 0)
            c.Id = conn.Insert("INSERT INTO clients(full_name,phone,email,note,photo) VALUES(@n,@p,@e,@note,@ph)", args);
        else
            conn.Exec("UPDATE clients SET full_name=@n, phone=@p, email=@e, note=@note, photo=@ph WHERE id=@id", args);
    }

    /// <summary>Скільки бронювань і абонементів пов'язано з клієнтом.</summary>
    public static long Links(long id)
    {
        using var conn = Db.Open();
        return conn.Scalar<long>("""
            SELECT (SELECT COUNT(*) FROM bookings WHERE client_id=@id)
                 + (SELECT COUNT(*) FROM subscriptions WHERE client_id=@id)
            """, ("@id", id));
    }

    public static void Delete(long id)
    {
        using var conn = Db.Open();
        conn.Exec("DELETE FROM clients WHERE id=@id", ("@id", id));
    }
}

/// <summary>Робота з просторами та обладнанням.</summary>
public static class SpaceRepository
{
    public static List<Space> Find(string text = "", SpaceType? type = null)
    {
        using var conn = Db.Open();
        return conn.Query("""
            SELECT id, name, type, capacity, price_hour, price_day, price_month FROM spaces
            WHERE ulower(name) LIKE @q AND (@t IS NULL OR type=@t)
            ORDER BY type, name
            """,
            r => new Space
            {
                Id = r.GetInt64(0), Name = r.GetString(1), Type = (SpaceType)r.GetInt32(2),
                Capacity = r.GetInt32(3), PriceHour = r.GetDecimal(4),
                PriceDay = r.GetDecimal(5), PriceMonth = r.GetDecimal(6)
            },
            ("@q", $"%{text.Trim().ToLowerInvariant()}%"), ("@t", type));
    }

    public static void Save(Space s)
    {
        using var conn = Db.Open();
        (string, object?)[] args =
        [
            ("@n", s.Name), ("@t", s.Type), ("@c", s.Capacity), ("@h", s.PriceHour),
            ("@d", s.PriceDay), ("@m", s.PriceMonth), ("@id", s.Id)
        ];
        if (s.Id == 0)
            s.Id = conn.Insert("""
                INSERT INTO spaces(name,type,capacity,price_hour,price_day,price_month)
                VALUES(@n,@t,@c,@h,@d,@m)
                """, args);
        else
            conn.Exec("""
                UPDATE spaces SET name=@n, type=@t, capacity=@c,
                    price_hour=@h, price_day=@d, price_month=@m WHERE id=@id
                """, args);
    }

    public static long Links(long id)
    {
        using var conn = Db.Open();
        return conn.Scalar<long>("SELECT COUNT(*) FROM bookings WHERE space_id=@id", ("@id", id));
    }

    public static void Delete(long id)
    {
        using var conn = Db.Open();
        conn.Exec("DELETE FROM spaces WHERE id=@id", ("@id", id));
    }

    public static List<Equipment> Equipment()
    {
        using var conn = Db.Open();
        return conn.Query("SELECT id, name, price FROM equipment ORDER BY name",
            r => new Equipment { Id = r.GetInt64(0), Name = r.GetString(1), Price = r.GetDecimal(2) });
    }
}

/// <summary>Робота з бронюваннями.</summary>
public static class BookingRepository
{
    private const string Select = """
        SELECT b.id, b.client_id, b.space_id, c.full_name, s.name,
               b.start_at, b.end_at, b.tariff, b.total, b.cancelled
        FROM bookings b
        JOIN clients c ON c.id = b.client_id
        JOIN spaces  s ON s.id = b.space_id

        """;

    private static Booking Map(SqliteDataReader r) => new()
    {
        Id = r.GetInt64(0), ClientId = r.GetInt64(1), SpaceId = r.GetInt64(2),
        ClientName = r.GetString(3), SpaceName = r.GetString(4),
        Start = r.Date(5), End = r.Date(6), Tariff = (Tariff)r.GetInt32(7),
        Total = r.GetDecimal(8), Cancelled = r.GetInt32(9) == 1
    };

    /// <summary>Пошук за клієнтом або простором у межах періоду.</summary>
    public static List<Booking> Find(string text, DateTime from, DateTime to)
    {
        using var conn = Db.Open();
        return conn.Query(Select + """
            WHERE (ulower(c.full_name) LIKE @q OR ulower(s.name) LIKE @q)
              AND b.start_at < @to AND b.end_at > @from
            ORDER BY b.start_at DESC
            """, Map,
            ("@q", $"%{text.Trim().ToLowerInvariant()}%"), ("@from", from), ("@to", to));
    }

    /// <summary>Чинні бронювання, що перетинаються з проміжком часу.</summary>
    public static List<Booking> Overlapping(SqliteConnection conn, DateTime start, DateTime end,
        long? spaceId = null, long exceptId = 0)
        => conn.Query(Select + """
            WHERE b.cancelled = 0 AND b.id <> @except
              AND (@space IS NULL OR b.space_id = @space)
              AND b.start_at < @end AND b.end_at > @start
            ORDER BY b.start_at
            """, Map,
            ("@except", exceptId), ("@space", spaceId), ("@start", start), ("@end", end));

    public static List<long> EquipmentOf(long bookingId)
    {
        using var conn = Db.Open();
        return conn.Query("SELECT equipment_id FROM booking_equipment WHERE booking_id=@id",
            r => r.GetInt64(0), ("@id", bookingId));
    }

    public static void Save(SqliteConnection conn, Booking b)
    {
        (string, object?)[] args =
        [
            ("@c", b.ClientId), ("@s", b.SpaceId), ("@from", b.Start), ("@to", b.End),
            ("@t", b.Tariff), ("@sum", b.Total), ("@id", b.Id)
        ];
        if (b.Id == 0)
            b.Id = conn.Insert("""
                INSERT INTO bookings(client_id,space_id,start_at,end_at,tariff,total)
                VALUES(@c,@s,@from,@to,@t,@sum)
                """, args);
        else
            conn.Exec("""
                UPDATE bookings SET client_id=@c, space_id=@s, start_at=@from,
                    end_at=@to, tariff=@t, total=@sum WHERE id=@id
                """, args);

        conn.Exec("DELETE FROM booking_equipment WHERE booking_id=@id", ("@id", b.Id));
        foreach (var eq in b.EquipmentIds)
            conn.Exec("""
                INSERT INTO booking_equipment(booking_id,equipment_id,price)
                SELECT @b, id, price FROM equipment WHERE id=@e
                """, ("@b", b.Id), ("@e", eq));
    }

    public static void Cancel(long id)
    {
        using var conn = Db.Open();
        conn.Exec("UPDATE bookings SET cancelled=1 WHERE id=@id", ("@id", id));
    }

    public static void Delete(long id)
    {
        using var conn = Db.Open();
        conn.Exec("DELETE FROM bookings WHERE id=@id", ("@id", id));
    }
}

/// <summary>Робота з абонементами та відвідуваннями.</summary>
public static class SubscriptionRepository
{
    public static List<Plan> Plans()
    {
        using var conn = Db.Open();
        return conn.Query("SELECT id, name, visit_limit, days, price FROM plans ORDER BY price",
            r => new Plan
            {
                Id = r.GetInt64(0), Name = r.GetString(1),
                VisitLimit = r.IsDBNull(2) ? null : r.GetInt32(2),
                Days = r.GetInt32(3), Price = r.GetDecimal(4)
            });
    }

    public static List<Subscription> Find(string text = "")
    {
        using var conn = Db.Open();
        return conn.Query("""
            SELECT s.id, s.client_id, c.full_name, p.name, s.start_on, s.end_on, p.visit_limit,
                   (SELECT COUNT(*) FROM visits v WHERE v.subscription_id = s.id), s.price
            FROM subscriptions s
            JOIN clients c ON c.id = s.client_id
            JOIN plans   p ON p.id = s.plan_id
            WHERE ulower(c.full_name) LIKE @q
            ORDER BY s.end_on DESC, c.full_name
            """,
            r => new Subscription
            {
                Id = r.GetInt64(0), ClientId = r.GetInt64(1), ClientName = r.GetString(2),
                PlanName = r.GetString(3), Start = r.Date(4), End = r.Date(5),
                VisitLimit = r.IsDBNull(6) ? null : r.GetInt32(6),
                Used = r.GetInt32(7), Price = r.GetDecimal(8)
            },
            ("@q", $"%{text.Trim().ToLowerInvariant()}%"));
    }

    public static void Add(long clientId, Plan plan, DateTime start)
    {
        using var conn = Db.Open();
        conn.Insert("""
            INSERT INTO subscriptions(client_id,plan_id,start_on,end_on,price)
            VALUES(@c,@p,@from,@to,@sum)
            """, ("@c", clientId), ("@p", plan.Id), ("@from", start.Date),
            ("@to", start.Date.AddDays(plan.Days - 1)), ("@sum", plan.Price));
    }

    /// <summary>Фіксує візит за день. Повертає false, якщо цього дня візит уже є.</summary>
    public static bool AddVisit(long subscriptionId, DateTime day)
    {
        using var conn = Db.Open();
        return conn.Exec("INSERT OR IGNORE INTO visits(subscription_id,visited_on) VALUES(@s,@d)",
            ("@s", subscriptionId), ("@d", day.Date)) == 1;
    }

    public static void Delete(long id)
    {
        using var conn = Db.Open();
        conn.Exec("DELETE FROM subscriptions WHERE id=@id", ("@id", id));
    }
}
