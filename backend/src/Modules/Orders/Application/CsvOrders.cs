using System.Globalization;
using Microsoft.VisualBasic.FileIO;
using SmartRetailAI.BuildingBlocks.Domain;

namespace SmartRetailAI.Modules.Orders.Application;

internal static class CsvOrders
{
    internal record Row(string Channel, string Reference, string Sku, int Quantity, decimal Price);

    public static IReadOnlyList<Row> Parse(string csv)
    {
        if (string.IsNullOrWhiteSpace(csv)) throw new BusinessRuleException("Tệp CSV trống.");
        using var parser = new TextFieldParser(new StringReader(csv.TrimStart('\uFEFF')));
        parser.SetDelimiters(",");
        var rows = new List<Row>();
        try
        {
            if (!(parser.ReadFields() ?? []).SequenceEqual(new[] { "channel", "external_ref", "sku", "quantity", "unit_price" }))
                throw new BusinessRuleException("Tiêu đề CSV cần là channel,external_ref,sku,quantity,unit_price.");
            while (!parser.EndOfData)
            {
                var number = parser.LineNumber;
                var f = parser.ReadFields();
                if (f is not { Length: 5 } || string.IsNullOrWhiteSpace(f[1]) || string.IsNullOrWhiteSpace(f[2]) ||
                    !int.TryParse(f[3], out var qty) || !decimal.TryParse(f[4], NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out var price))
                    throw new BusinessRuleException($"Dữ liệu không hợp lệ ở dòng {number}.");
                rows.Add(new(f[0].ToLowerInvariant(), f[1], f[2], qty, price));
            }
        }
        catch (MalformedLineException) { throw new BusinessRuleException($"Sai định dạng CSV ở dòng {parser.ErrorLineNumber}."); }
        if (rows.Count == 0) throw new BusinessRuleException("CSV chưa có dòng hàng.");
        return rows;
    }
}
