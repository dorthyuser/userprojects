using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;

namespace CreateSalesOrderInS4HANAFunction;

public static class BuildOrderConfirmationScript
{
    public static void ProcessData(CpiExchange message)
    {
        var root = XDocument.Parse(message.Body).Root;
        var order = root?.Elements().FirstOrDefault(e => e.Name.LocalName == "A_SalesOrderType");

        var items = order?
            .Elements().Where(e => e.Name.LocalName == "to_Item").Elements().Where(e => e.Name.LocalName == "A_SalesOrderItemType")
            .Select(item =>
            {
                var scheduleLine = item.Elements().Where(e => e.Name.LocalName == "to_ScheduleLine").Elements().FirstOrDefault(e => e.Name.LocalName == "A_SalesOrderScheduleLineType");
                return (object?)new OrderedDictionary<string, object?>
                {
                    ["sku"] = string.Concat(item.Elements().Where(e => e.Name.LocalName == "Material").Select(e => e.Value)),
                    ["description"] = string.Concat(item.Elements().Where(e => e.Name.LocalName == "SalesOrderItemText").Select(e => e.Value)),
                    ["ordered"] = ParseBigDecimalInt(string.Concat(item.Elements().Where(e => e.Name.LocalName == "RequestedQuantity").Select(e => e.Value))),
                    ["confirmed"] = ParseBigDecimalInt(string.Concat((scheduleLine?.Elements().Where(e => e.Name.LocalName == "ConfdOrderQtyByMatlAvailCheck") ?? Enumerable.Empty<XElement>()).Select(e => e.Value)))
                };
            })
            .ToList() ?? new List<object?>();

        var status = "CREATED";
        if (string.Concat((order?.Elements().Where(e => e.Name.LocalName == "TotalCreditCheckStatus") ?? Enumerable.Empty<XElement>()).Select(e => e.Value)) == "B")
        {
            status = "CREDIT_BLOCK";
        }
        else if (!string.IsNullOrEmpty(string.Concat((order?.Elements().Where(e => e.Name.LocalName == "DeliveryBlockReason") ?? Enumerable.Empty<XElement>()).Select(e => e.Value))))
        {
            status = "DELIVERY_BLOCK";
        }
        else if (items.Any(item =>
        {
            var dictionary = (OrderedDictionary<string, object?>)item!;
            var confirmed = dictionary.TryGetValue("confirmed", out var confirmedValue) ? confirmedValue : null;
            var ordered = dictionary.TryGetValue("ordered", out var orderedValue) ? orderedValue : null;
            return Convert.ToInt32(confirmed, CultureInfo.InvariantCulture) < Convert.ToInt32(ordered, CultureInfo.InvariantCulture);
        }))
        {
            status = "PARTIALLY_CONFIRMED";
        }

        var confirmation = new OrderedDictionary<string, object?>
        {
            ["orderNumber"] = message.Property("webOrderNumber"),
            ["salesOrder"] = string.Concat((order?.Elements().Where(e => e.Name.LocalName == "SalesOrder") ?? Enumerable.Empty<XElement>()).Select(e => e.Value)),
            ["status"] = status,
            ["netAmount"] = ParseBigDecimalDecimal(string.Concat((order?.Elements().Where(e => e.Name.LocalName == "TotalNetAmount") ?? Enumerable.Empty<XElement>()).Select(e => e.Value))),
            ["currency"] = string.Concat((order?.Elements().Where(e => e.Name.LocalName == "TransactionCurrency") ?? Enumerable.Empty<XElement>()).Select(e => e.Value)),
            ["items"] = items
        };

        message.Body = CpiJson.ToJson(confirmation);
        message.Headers["Content-Type"] = "application/json";
    }

    private static int ParseBigDecimalInt(string text)
    {
        return decimal.ToInt32(decimal.Parse(text, CultureInfo.InvariantCulture));
    }

    private static decimal ParseBigDecimalDecimal(string text)
    {
        return decimal.Parse(text, CultureInfo.InvariantCulture);
    }
}
