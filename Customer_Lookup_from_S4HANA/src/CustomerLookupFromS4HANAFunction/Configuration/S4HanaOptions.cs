using System.ComponentModel.DataAnnotations;

namespace CustomerLookupFromS4HANAFunction;

public sealed class S4HanaOptions
{
    public const string Section = "S4HanaOptions";

    [Required]
    [Url]
    public string BusinessPartnerAddress { get; set; } = "https://erp.ai2dev.com/sap/opu/odata/sap/API_BUSINESS_PARTNER";

    [Required]
    public string CredentialName { get; set; } = "S4HANA_CPI_SERVICE";
}
