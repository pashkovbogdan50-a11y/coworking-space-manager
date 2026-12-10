using ClosedXML.Excel;
using CoworkingManager.Data;
using CoworkingManager.Models;

namespace CoworkingManager.Services;

/// <summary>Фінансовий звіт за місяць та його експорт в Excel.</summary>
public static class ReportService
{
    /// <summary>Доходи за зонами. Бронювання належить до місяця, у якому воно починається.</summary>
    public static List<ReportRow> Monthly(DateTime month)
    {
        var from = new DateTime(month.Year, month.Month, 1);
        (string, object?)[] args = [("@f", from), ("@t", from.AddMonths(1))];
        using var conn = Db.Open();

        // Вартість обладнання відокремлюємо від вартості оренди.
        var byType = conn.Query("""
            SELECT s.type, COUNT(*),
                   SUM(b.total - COALESCE((SELECT SUM(price) FROM booking_equipment WHERE booking_id = b.id), 0))
            FROM bookings b JOIN spaces s ON s.id = b.space_id
            WHERE b.cancelled = 0 AND b.start_at >= @f AND b.start_at < @t
            GROUP BY s.type
            """, r => (Type: (SpaceType)r.GetInt32(0), Count: r.GetInt32(1), Sum: r.GetDecimal(2)), args);

        var rows = Enum.GetValues<SpaceType>().Select(t =>
        {
            var x = byType.FirstOrDefault(v => v.Type == t);
            return new ReportRow(Names.Of(t), x.Count, x.Sum);
        }).ToList();

        rows.AddRange(conn.Query("""
            SELECT COUNT(*), COALESCE(SUM(e.price), 0)
            FROM booking_equipment e JOIN bookings b ON b.id = e.booking_id
            WHERE b.cancelled = 0 AND b.start_at >= @f AND b.start_at < @t
            """, r => new ReportRow("Обладнання", r.GetInt32(0), r.GetDecimal(1)), args));
        rows.AddRange(conn.Query("""
            SELECT COUNT(*), COALESCE(SUM(price), 0) FROM subscriptions
            WHERE start_on >= @f AND start_on < @t
            """, r => new ReportRow("Абонементи", r.GetInt32(0), r.GetDecimal(1)), args));
        return rows;
    }

    public static void Export(DateTime month, string path)
    {
        var rows = Monthly(month);
        using var book = new XLWorkbook();
        var ws = book.AddWorksheet("Доходи");
        ws.Cell("A1").Value = $"Фінансовий звіт коворкінгу за {month:MM.yyyy}";
        ws.Range("A1:D1").Merge().Style.Font.SetBold().Font.SetFontSize(14);
        string[] head = ["Зона", "Кількість", "Дохід, грн", "Частка"];
        for (int i = 0; i < head.Length; i++) ws.Cell(3, i + 1).Value = head[i];
        Header(ws.Range("A3:D3"));

        int first = 4, last = first + rows.Count - 1, total = last + 1;
        decimal max = rows.Max(r => r.Sum);
        for (int i = 0; i < rows.Count; i++)
        {
            int n = first + i;
            ws.Cell(n, 1).Value = rows[i].Zone;
            ws.Cell(n, 2).Value = rows[i].Count;
            ws.Cell(n, 3).Value = rows[i].Sum;
            ws.Cell(n, 4).FormulaA1 = $"IF(C${total}=0,0,C{n}/C${total})";
            if (max > 0 && rows[i].Sum == max)      // найприбутковіша зона
                ws.Range(n, 1, n, 4).Style.Fill.BackgroundColor = XLColor.FromHtml("#CFE8DC");
        }
        ws.Cell(total, 1).Value = "Разом";
        ws.Cell(total, 3).FormulaA1 = $"SUM(C{first}:C{last})";
        ws.Cell(total, 4).FormulaA1 = $"SUM(D{first}:D{last})";
        ws.Range(total, 1, total, 4).Style.Font.SetBold();
        ws.Range(first, 3, total, 3).Style.NumberFormat.Format = "#,##0.00";
        ws.Range(first, 4, total, 4).Style.NumberFormat.Format = "0.0%";
        Border(ws.Range(3, 1, total, 4));
        ws.Column(1).Width = 22;
        ws.Columns(2, 4).Width = 15;

        var from = new DateTime(month.Year, month.Month, 1);
        var list = BookingRepository.Find("", from, from.AddMonths(1))
            .Where(b => !b.Cancelled && b.Start >= from).OrderBy(b => b.Start).ToList();
        var ws2 = book.AddWorksheet("Бронювання");
        head = ["Клієнт", "Простір", "Початок", "Кінець", "Тариф", "Сума, грн"];
        for (int i = 0; i < head.Length; i++) ws2.Cell(1, i + 1).Value = head[i];
        Header(ws2.Range("A1:F1"));
        for (int i = 0; i < list.Count; i++)
        {
            var b = list[i];
            ws2.Cell(i + 2, 1).Value = b.ClientName;
            ws2.Cell(i + 2, 2).Value = b.SpaceName;
            ws2.Cell(i + 2, 3).Value = b.Start;
            ws2.Cell(i + 2, 4).Value = b.End;
            ws2.Cell(i + 2, 5).Value = Names.Of(b.Tariff);
            ws2.Cell(i + 2, 6).Value = b.Total;
        }
        ws2.Range(2, 3, list.Count + 2, 4).Style.DateFormat.Format = "dd.mm.yyyy hh:mm";
        ws2.Range(2, 6, list.Count + 2, 6).Style.NumberFormat.Format = "#,##0.00";
        Border(ws2.Range(1, 1, list.Count + 1, 6));
        ws2.SheetView.FreezeRows(1);
        ws2.Columns(1, 2).Width = 30;
        ws2.Columns(3, 6).Width = 18;
        book.SaveAs(path);
    }

    private static void Header(IXLRange r)
    {
        r.Style.Fill.BackgroundColor = XLColor.FromHtml("#1F3B36");
        r.Style.Font.SetFontColor(XLColor.White).Font.SetBold();
    }

    private static void Border(IXLRange r)
    {
        r.Style.Border.SetInsideBorder(XLBorderStyleValues.Thin);
        r.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin);
    }
}
