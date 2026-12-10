using Microsoft.Data.Sqlite;

namespace CoworkingManager.Data;

/// <summary>Підключення до бази даних SQLite та створення її структури.</summary>
public static class Db
{
    public const string DateFormat = "yyyy-MM-dd HH:mm";

    /// <summary>Папка з даними поруч із програмою.</summary>
    public static string Folder { get; } = Path.Combine(AppContext.BaseDirectory, "data");
    public static string FilePath { get; } = Path.Combine(Folder, "coworking.db");

    /// <summary>Відкриває з'єднання. Викликати лише через using.</summary>
    public static SqliteConnection Open()
    {
        var conn = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = FilePath,
            ForeignKeys = true
        }.ToString());
        conn.Open();
        // Вбудований LIKE у SQLite ігнорує регістр лише для латиниці,
        // тому для пошуку кирилицею додаємо власну функцію.
        conn.CreateFunction("ulower", (string? s) => s?.ToLowerInvariant());
        return conn;
    }

    /// <summary>Створює таблиці під час першого запуску і додає демонстраційні дані.</summary>
    public static void Init()
    {
        Directory.CreateDirectory(Folder);
        using var conn = Open();
        conn.Exec(Schema);
        if (conn.Scalar<long>("SELECT COUNT(*) FROM spaces") == 0) Seed.Fill(conn);
    }

    private const string Schema = """
        CREATE TABLE IF NOT EXISTS clients (
            id         INTEGER PRIMARY KEY AUTOINCREMENT,
            full_name  TEXT NOT NULL,
            phone      TEXT NOT NULL UNIQUE,
            email      TEXT NOT NULL DEFAULT '',
            note       TEXT NOT NULL DEFAULT '',
            photo      BLOB
        );
        CREATE TABLE IF NOT EXISTS spaces (
            id          INTEGER PRIMARY KEY AUTOINCREMENT,
            name        TEXT NOT NULL UNIQUE,
            type        INTEGER NOT NULL,
            capacity    INTEGER NOT NULL CHECK (capacity > 0),
            price_hour  REAL NOT NULL DEFAULT 0,
            price_day   REAL NOT NULL DEFAULT 0,
            price_month REAL NOT NULL DEFAULT 0
        );
        CREATE TABLE IF NOT EXISTS equipment (
            id    INTEGER PRIMARY KEY AUTOINCREMENT,
            name  TEXT NOT NULL UNIQUE,
            price REAL NOT NULL
        );
        CREATE TABLE IF NOT EXISTS bookings (
            id        INTEGER PRIMARY KEY AUTOINCREMENT,
            client_id INTEGER NOT NULL REFERENCES clients(id),
            space_id  INTEGER NOT NULL REFERENCES spaces(id),
            start_at  TEXT NOT NULL,
            end_at    TEXT NOT NULL,
            tariff    INTEGER NOT NULL,
            total     REAL NOT NULL,
            cancelled INTEGER NOT NULL DEFAULT 0,
            CHECK (end_at > start_at)
        );
        CREATE INDEX IF NOT EXISTS ix_bookings ON bookings(space_id, start_at, end_at);
        CREATE TABLE IF NOT EXISTS booking_equipment (
            booking_id   INTEGER NOT NULL REFERENCES bookings(id) ON DELETE CASCADE,
            equipment_id INTEGER NOT NULL REFERENCES equipment(id),
            price        REAL NOT NULL,
            PRIMARY KEY (booking_id, equipment_id)
        );
        CREATE TABLE IF NOT EXISTS plans (
            id          INTEGER PRIMARY KEY AUTOINCREMENT,
            name        TEXT NOT NULL UNIQUE,
            visit_limit INTEGER,
            days        INTEGER NOT NULL,
            price       REAL NOT NULL
        );
        CREATE TABLE IF NOT EXISTS subscriptions (
            id        INTEGER PRIMARY KEY AUTOINCREMENT,
            client_id INTEGER NOT NULL REFERENCES clients(id),
            plan_id   INTEGER NOT NULL REFERENCES plans(id),
            start_on  TEXT NOT NULL,
            end_on    TEXT NOT NULL,
            price     REAL NOT NULL
        );
        CREATE TABLE IF NOT EXISTS visits (
            id              INTEGER PRIMARY KEY AUTOINCREMENT,
            subscription_id INTEGER NOT NULL REFERENCES subscriptions(id) ON DELETE CASCADE,
            visited_on      TEXT NOT NULL,
            UNIQUE (subscription_id, visited_on)
        );
        """;
}

/// <summary>Короткі методи для запитів із параметрами.</summary>
public static class SqlExtensions
{
    private static SqliteCommand Command(SqliteConnection conn, string sql, (string, object?)[] args)
    {
        var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in args)
            cmd.Parameters.AddWithValue(name, value switch
            {
                null => DBNull.Value,
                DateTime d => d.ToString(Db.DateFormat),
                decimal m => (double)m,
                Enum e => Convert.ToInt32(e),
                _ => value
            });
        return cmd;
    }

    public static int Exec(this SqliteConnection conn, string sql, params (string, object?)[] args)
    {
        using var cmd = Command(conn, sql, args);
        return cmd.ExecuteNonQuery();
    }

    public static T Scalar<T>(this SqliteConnection conn, string sql, params (string, object?)[] args)
    {
        using var cmd = Command(conn, sql, args);
        return (T)Convert.ChangeType(cmd.ExecuteScalar()!, typeof(T));
    }

    public static long Insert(this SqliteConnection conn, string sql, params (string, object?)[] args)
        => conn.Scalar<long>(sql + "; SELECT last_insert_rowid();", args);

    public static List<T> Query<T>(this SqliteConnection conn, string sql,
        Func<SqliteDataReader, T> map, params (string, object?)[] args)
    {
        using var cmd = Command(conn, sql, args);
        using var reader = cmd.ExecuteReader();
        var list = new List<T>();
        while (reader.Read()) list.Add(map(reader));
        return list;
    }

    public static DateTime Date(this SqliteDataReader r, int i)
        => DateTime.ParseExact(r.GetString(i), Db.DateFormat, null);
}
