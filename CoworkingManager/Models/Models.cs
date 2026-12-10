namespace CoworkingManager.Models;

/// <summary>Тип простору, який можна орендувати.</summary>
public enum SpaceType { Flex, Fix, Office, Meeting }

/// <summary>Спосіб оплати оренди.</summary>
public enum Tariff { Hour, Day, Month }

public class Client
{
    public long Id { get; set; }
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Note { get; set; } = "";      // характеристика резидента
    public byte[]? Photo { get; set; }          // фото у форматі BLOB
    public override string ToString() => FullName;
}

public class Space
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public SpaceType Type { get; set; }
    public int Capacity { get; set; } = 1;
    public decimal PriceHour { get; set; }
    public decimal PriceDay { get; set; }
    public decimal PriceMonth { get; set; }
    public override string ToString() => $"{Name} (місць: {Capacity})";

    /// <summary>Ціна за одиницю тарифу; 0 означає, що тариф недоступний.</summary>
    public decimal PriceFor(Tariff t) => t switch
    {
        Tariff.Hour => PriceHour,
        Tariff.Day => PriceDay,
        _ => PriceMonth
    };
}

public class Equipment
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public override string ToString() => $"{Name} (+{Price:0} грн)";
}

public class Booking
{
    public long Id { get; set; }
    public long ClientId { get; set; }
    public long SpaceId { get; set; }
    public string ClientName { get; set; } = "";
    public string SpaceName { get; set; } = "";
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
    public Tariff Tariff { get; set; }
    public decimal Total { get; set; }
    public bool Cancelled { get; set; }
    public List<long> EquipmentIds { get; set; } = new();

    public string Status => Cancelled ? "Скасовано"
        : End <= DateTime.Now ? "Завершено"
        : Start <= DateTime.Now ? "Триває" : "Заплановано";
}

public class Plan
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public int? VisitLimit { get; set; }        // null – без обмеження
    public int Days { get; set; }
    public decimal Price { get; set; }
    public override string ToString() => $"{Name} – {Price:0} грн";
}

public class Subscription
{
    public long Id { get; set; }
    public long ClientId { get; set; }
    public string ClientName { get; set; } = "";
    public string PlanName { get; set; } = "";
    public DateTime Start { get; set; }
    public DateTime End { get; set; }           // останній день дії
    public int? VisitLimit { get; set; }
    public int Used { get; set; }
    public decimal Price { get; set; }

    public string Left => VisitLimit is null ? "без обмежень" : $"{VisitLimit - Used} з {VisitLimit}";
    public string Status => DateTime.Today > End ? "Прострочений"
        : VisitLimit is not null && Used >= VisitLimit ? "Вичерпаний" : "Активний";
}

/// <summary>Рядок фінансового звіту за місяць.</summary>
public record ReportRow(string Zone, int Count, decimal Sum);

/// <summary>Помилка бізнес-правила: її текст показується користувачу.</summary>
public class RuleException(string message) : Exception(message);

public static class Names
{
    public static string Of(SpaceType t) => t switch
    {
        SpaceType.Flex => "Flex-зона",
        SpaceType.Fix => "Fix-стіл",
        SpaceType.Office => "Приватний офіс",
        _ => "Переговорна"
    };

    public static string Of(Tariff t) => t switch
    {
        Tariff.Hour => "Погодинний",
        Tariff.Day => "Денний",
        _ => "Місячний"
    };
}
