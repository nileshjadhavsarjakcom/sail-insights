using System.Text.Json;
using ClosedXML.Excel;
using SAIL.Insights.Api.Domain;

namespace SAIL.Insights.Api.Services;

public static class ExcelExportService
{
    public static byte[] Build(string title, QueryResult result, string exportedBy)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(SafeSheetName(title));

        sheet.Cell(1, 1).Value = title;
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 14;
        sheet.Cell(2, 1).Value = $"Exported by {exportedBy} on {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC";
        if (result.Security.RowFilters.Count > 0)
            sheet.Cell(3, 1).Value = "Data restricted to: " + string.Join("; ", result.Security.RowFilters);

        const int headerRow = 5;
        for (var c = 0; c < result.Columns.Count; c++)
        {
            var cell = sheet.Cell(headerRow, c + 1);
            cell.Value = result.Columns[c].Label;
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#E8EEF7");
        }

        for (var r = 0; r < result.Rows.Count; r++)
        {
            var row = result.Rows[r];
            for (var c = 0; c < result.Columns.Count; c++)
            {
                var column = result.Columns[c];
                var cell = sheet.Cell(headerRow + 1 + r, c + 1);
                cell.Value = ToCellValue(row.GetValueOrDefault(column.Key));
                cell.Style.NumberFormat.Format = column.Format switch
                {
                    "currency" => "#,##0.00",
                    "percent" => "0.00\"%\"",
                    _ when column.Kind == "measure" => "#,##0.##",
                    _ => cell.Style.NumberFormat.Format,
                };
            }
        }

        if (result.Columns.Count > 0)
            sheet.Range(headerRow, 1, headerRow + result.Rows.Count, result.Columns.Count).SetAutoFilter();
        sheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static XLCellValue ToCellValue(object? value) => value switch
    {
        null => Blank.Value,
        JsonElement { ValueKind: JsonValueKind.Number } e => e.GetDecimal(),
        JsonElement { ValueKind: JsonValueKind.String } e => e.GetString(),
        JsonElement { ValueKind: JsonValueKind.Null } => Blank.Value,
        JsonElement e => e.ToString(),
        decimal d => d,
        int i => i,
        long l => l,
        double d => d,
        _ => value.ToString(),
    };

    private static string SafeSheetName(string title)
    {
        var invalid = new[] { '\\', '/', '?', '*', '[', ']', ':' };
        var name = new string(title.Where(ch => !invalid.Contains(ch)).ToArray()).Trim();
        if (name.Length == 0) name = "Report";
        return name.Length > 31 ? name[..31] : name;
    }
}
