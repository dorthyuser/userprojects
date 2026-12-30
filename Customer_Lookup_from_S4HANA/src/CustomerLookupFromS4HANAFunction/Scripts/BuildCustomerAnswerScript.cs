using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Xml.Linq;

namespace CustomerLookupFromS4HANAFunction;

public static class BuildCustomerAnswerScript
{
    public static void ProcessData(CpiExchange message)
    {
        var partner = XDocument.Parse(message.Body).Root?
            .Elements().Where(e => e.Name.LocalName == "A_BusinessPartnerType").FirstOrDefault();

        var customer = partner?
            .Elements().Where(e => e.Name.LocalName == "to_Customer").Elements()
            .Where(e => e.Name.LocalName == "A_CustomerType").FirstOrDefault();

        var address = partner?
            .Elements().Where(e => e.Name.LocalName == "to_BusinessPartnerAddress").Elements()
            .Where(e => e.Name.LocalName == "A_BusinessPartnerAddressType").FirstOrDefault();

        var status = "ACTIVE";
        if (!string.IsNullOrEmpty(string.Concat(customer?
                .Elements().Where(e => e.Name.LocalName == "OrderIsBlockedForCustomer")
                .Select(e => e.Value) ?? Enumerable.Empty<string>())))
        {
            status = "ORDER_BLOCKED";
        }
        else if (!string.IsNullOrEmpty(string.Concat(customer?
                     .Elements().Where(e => e.Name.LocalName == "DeliveryIsBlocked")
                     .Select(e => e.Value) ?? Enumerable.Empty<string>())))
        {
            status = "DELIVERY_BLOCKED";
        }

        var salesAreas = customer?
            .Elements().Where(e => e.Name.LocalName == "to_CustomerSalesArea").Elements()
            .Where(e => e.Name.LocalName == "A_CustomerSalesAreaType")
            .Select(area => (object?)new OrderedDictionary<string, object?>
            {
                ["salesOrganization"] = string.Concat(area.Elements().Where(e => e.Name.LocalName == "SalesOrganization").Select(e => e.Value)),
                ["distributionChannel"] = string.Concat(area.Elements().Where(e => e.Name.LocalName == "DistributionChannel").Select(e => e.Value)),
                ["division"] = string.Concat(area.Elements().Where(e => e.Name.LocalName == "Division").Select(e => e.Value)),
                ["currency"] = string.Concat(area.Elements().Where(e => e.Name.LocalName == "Currency").Select(e => e.Value))
            })
            .ToList() ?? new List<object?>();

        var answer = new OrderedDictionary<string, object?>
        {
            ["customerNumber"] = string.Concat(partner?.Elements().Where(e => e.Name.LocalName == "BusinessPartner").Select(e => e.Value) ?? Enumerable.Empty<string>()),
            ["name"] = JavaCompat.ReplaceAll(
                string.Concat(partner?.Elements().Where(e => e.Name.LocalName == "BusinessPartnerFullName").Select(e => e.Value) ?? Enumerable.Empty<string>()),
                "\\s+",
                " ").Trim(),
            ["status"] = status,
            ["address"] = new OrderedDictionary<string, object?>
            {
                ["street"] = string.Concat(address?.Elements().Where(e => e.Name.LocalName == "StreetName").Select(e => e.Value) ?? Enumerable.Empty<string>()),
                ["postalCode"] = string.Concat(address?.Elements().Where(e => e.Name.LocalName == "PostalCode").Select(e => e.Value) ?? Enumerable.Empty<string>()),
                ["city"] = string.Concat(address?.Elements().Where(e => e.Name.LocalName == "CityName").Select(e => e.Value) ?? Enumerable.Empty<string>()),
                ["country"] = string.Concat(address?.Elements().Where(e => e.Name.LocalName == "Country").Select(e => e.Value) ?? Enumerable.Empty<string>())
            },
            ["salesAreas"] = salesAreas
        };

        message.Body = CpiJson.ToJson(answer);
        message.Headers["Content-Type"] = "application/json";
    }
}
