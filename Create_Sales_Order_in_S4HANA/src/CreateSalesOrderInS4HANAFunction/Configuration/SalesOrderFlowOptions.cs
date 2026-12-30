using System.ComponentModel.DataAnnotations;

namespace CreateSalesOrderInS4HANAFunction;

public sealed class SalesOrderFlowOptions
{
    public const string Section = "SalesOrderFlow";

    [Required]
    [Url]
    public string S4HanaSalesOrderAddress { get; set; } = "https://erp.ai2dev.com/sap/opu/odata/sap/API_SALES_ORDER_SRV";

    [Required]
    public string SalesOrganization { get; set; } = "1000";

    [Required]
    public string DistributionChannel { get; set; } = "10";

    [Required]
    public string Division { get; set; } = "00";
}
