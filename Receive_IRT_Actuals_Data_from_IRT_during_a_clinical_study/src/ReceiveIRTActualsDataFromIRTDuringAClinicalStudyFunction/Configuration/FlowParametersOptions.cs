using System.ComponentModel.DataAnnotations;

namespace ReceiveIRTActualsDataFromIRTDuringAClinicalStudyFunction;

public sealed class FlowParametersOptions
{
    public const string Section = "FlowParameters";

    [Required]
    public string CloudIrtaActualEndpoint { get; init; } = string.Empty;

    [Required]
    public string DataStoreName { get; init; } = "DATASTORE_NAME";

    [Required]
    public string HttpEndpoint { get; init; } = "/irtactual";

    [Required]
    public string CredentialName { get; init; } = string.Empty;

    [Required]
    public string UserRole { get; init; } = "ESBMessaging.send";
}
