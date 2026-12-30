using System.ComponentModel.DataAnnotations;

namespace CustomerOrdersFromS4HANAFunction;

public sealed class FlowParametersOptions
{
    public const string Section = "FlowParameters";

    [Required]
    [Url]
    public string S4HanaSalesOrderAddress { get; set; } = "https://erp.ai2dev.com/sap/opu/odata/sap/API_SALES_ORDER_SRV";

    [Required]
    public string S4HanaCredential { get; set; } = "S4HANA_CPI_SERVICE";
}
