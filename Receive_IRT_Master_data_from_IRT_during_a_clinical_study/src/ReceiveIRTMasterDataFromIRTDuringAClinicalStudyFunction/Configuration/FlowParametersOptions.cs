using System.ComponentModel.DataAnnotations;

namespace ReceiveIRTMasterDataFromIRTDuringAClinicalStudyFunction;

public sealed class FlowParametersOptions
{
    public const string Section = "FlowParameters";

    [Required]
    public string DataStoreName { get; set; } = "DATASTORE_NAME";

    [Required]
    public string ODataEndpoint { get; set; } = string.Empty;

    [Required]
    public string HttpEndpoint { get; set; } = "/irtMaster";

    [Required]
    public string CredentialName { get; set; } = string.Empty;

    [Required]
    public string UserRole { get; set; } = "ESBMessaging.send";
}
