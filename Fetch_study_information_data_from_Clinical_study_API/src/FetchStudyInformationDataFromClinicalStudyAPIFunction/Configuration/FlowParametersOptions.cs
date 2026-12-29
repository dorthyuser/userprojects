using System.ComponentModel.DataAnnotations;

namespace FetchStudyInformationDataFromClinicalStudyAPIFunction;

public sealed class FlowParametersOptions
{
    public const string Section = "FlowParameters";

    [Required]
    public string ODataEndpoint { get; set; } = null!;

    [Required]
    public string DatastoreName { get; set; } = "DATASTORE_NAME";

    public string CredentialName { get; set; } = string.Empty;

    [Required]
    public string CredentialNameMaterial { get; set; } = null!;

    [Required]
    public string ApiResourcePath { get; set; } = null!;

    [Required]
    public string UserRole { get; set; } = "ESBMessaging.send";

    [Required]
    public string HttpEndpoint { get; set; } = "/Study/Fetch";
}
