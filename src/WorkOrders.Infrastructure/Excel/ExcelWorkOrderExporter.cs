using ClosedXML.Excel;
using WorkOrders.Application.WorkOrders;
using WorkOrders.Domain;

namespace WorkOrders.Infrastructure.Excel;

internal sealed class ExcelWorkOrderExporter : IWorkOrderExporter
{
    private const string DayFormat = "yyyy-mm-dd";
    private const string MinuteFormat = "yyyy-mm-dd hh:mm";
    private const string AmountFormat = "#,##0.00";

    /// <summary>
    /// The widths are fixed. Fitting them to the text needs to measure fonts,
    /// and a server may have none installed.
    /// </summary>
    private static readonly (string Header, double Width, string? Format)[] Columns =
    [
        ("Number", 12, null),
        ("Title", 45, null),
        ("Customer", 30, null),
        ("Technician", 22, null),
        ("Priority", 10, null),
        ("Status", 18, null),
        ("Due date", 12, DayFormat),
        ("Created", 17, MinuteFormat),
        ("Completed", 17, MinuteFormat),
        ("Labour (EUR)", 14, AmountFormat),
        ("Parts (EUR)", 14, AmountFormat),
        ("Total (EUR)", 14, AmountFormat),
    ];

    public byte[] Write(IReadOnlyList<WorkOrderExportRow> rows)
    {
        using var book = new XLWorkbook();
        var sheet = book.AddWorksheet("Work orders");

        for (var index = 0; index < Columns.Length; index++)
        {
            var (header, width, format) = Columns[index];
            var column = sheet.Column(index + 1);
            column.Width = width;
            if (format is not null)
            {
                column.Style.NumberFormat.Format = format;
            }

            sheet.Cell(1, index + 1).Value = header;
        }

        for (var index = 0; index < rows.Count; index++)
        {
            Write(sheet.Row(index + 2), rows[index]);
        }

        sheet.Row(1).Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(1);
        sheet.Range(1, 1, rows.Count + 1, Columns.Length).SetAutoFilter();

        using var file = new MemoryStream();
        book.SaveAs(file);
        return file.ToArray();
    }

    private static void Write(IXLRow row, WorkOrderExportRow order)
    {
        row.Cell(1).Value = order.Number;
        row.Cell(2).Value = Text(order.Title);
        row.Cell(3).Value = Text(order.CustomerName);
        row.Cell(4).Value = order.TechnicianName is null ? Blank.Value : Text(order.TechnicianName);
        row.Cell(5).Value = Label(order.Priority);
        row.Cell(6).Value = Label(order.Status);
        row.Cell(7).Value = Moment(order.DueDate?.ToDateTime(TimeOnly.MinValue));
        row.Cell(8).Value = order.CreatedAt;
        row.Cell(9).Value = Moment(order.CompletedAt);
        row.Cell(10).Value = order.LabourTotal;
        row.Cell(11).Value = order.PartsTotal;
        row.Cell(12).Value = order.Total;
    }

    /// <summary>
    /// A text the users typed. Given as a string it is stored as text, never as a formula, also when it
    /// starts with = + - or @. Two things need help:
    /// the library reads a first apostrophe as Excel's "this is text" sign and drops it, so a second one
    /// is put in front to keep the first. And control characters can't be in the file, so they are left out,
    /// together with U+FFFE and U+FFFF, which the file format refuses too.
    /// </summary>
    private static XLCellValue Text(string value)
    {
        var text = string.Concat(value.Where(CanBeInTheFile));
        return text.StartsWith('\'') ? "'" + text : text;
    }

    private static bool CanBeInTheFile(char character) =>
        !char.IsControl(character) && character is not ('\uFFFE' or '\uFFFF');

    private static XLCellValue Moment(DateTime? value) => value is { } moment ? moment : Blank.Value;

    /// <summary>WaitingForParts becomes "Waiting for parts", as the app shows it.</summary>
    private static string Label<TEnum>(TEnum value)
        where TEnum : struct, Enum
    {
        var name = value.ToString();
        return string.Concat(name.Select((letter, index) =>
            index > 0 && char.IsUpper(letter) ? " " + char.ToLowerInvariant(letter) : letter.ToString()));
    }
}
